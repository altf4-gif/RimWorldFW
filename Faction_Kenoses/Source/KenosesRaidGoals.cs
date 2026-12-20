using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace Kenoses
{
    /// <summary>Raid objective driven by the raid's size trait (Infantry multiplier grade).</summary>
    public enum KenosesRaidGoalKind
    {
        /// <summary>Обычный / средний рейд: vanilla assault (kill, break in, opportunistic steal/kidnap).</summary>
        Normal,
        /// <summary>Малый рейд: «порушить» — break in and destroy colony buildings, no kidnapping/stealing.</summary>
        Destroy,
        /// <summary>Большой рейд: «убить либо украсть» — hunt colonists and steal valuables.</summary>
        KillOrSteal,
        /// <summary>Вархаммер: fanatical assault, never retreats until 70–80% of the raiders are killed/downed.</summary>
        Warhammer
    }

    /// <summary>
    /// Raid-goal system (round 7):
    ///  * Small raid (VerySmall / Small infantry grade) → destroy colony structures.
    ///  * Large raid (Many / VeryMany / SpecOps) → kill colonists or steal valuables.
    ///  * Warhammer (any category at Warhammer grade) → fight to the death; no retreat until
    ///    a random 70–80% of the raid is killed/downed, then the whole raid leaves.
    /// </summary>
    public static class KenosesRaidGoals
    {
        public sealed class RaidState
        {
            public KenosesRaidGoalKind kind;
            public Faction faction;
            public KenosesRaidPlan plan;
            public int startTick;
            public float lossThreshold;
            public int peakAlive;
            public bool retreatOrdered;
        }

        private static readonly Dictionary<int, RaidState> statesByMap = new Dictionary<int, RaidState>();
        private static readonly ConditionalWeakTable<Lord, RaidState> lordStates = new ConditionalWeakTable<Lord, RaidState>();
        private static readonly Dictionary<int, int> aliveCacheTick = new Dictionary<int, int>();
        private static readonly Dictionary<int, int> aliveCacheValue = new Dictionary<int, int>();

        private static readonly HashSet<string> knownKenosesVehicles = new HashSet<string>
        {
            "VVE_Prowler", "VVE_BangBus", "VVE_Snatcher", "VVE_Tango", "VVE_Roadrunner", "VVE_Charley",
            "VVE_Wisent", "VVE_Highwayman", "VVE_Roadkill", "VVE_Bulldog", "VVE_Badger", "VVE_Paladin",
            "VVE_Marshal", "VVE_Hermano", "VVE_Springbok", "VVE_Dirtbike", "VVE_Traveller", "VVE_Mule",
            "VVE_Wagon", "VVE_BigRig", "VVE_Nomad", "VVE_Lightning", "VVE_Bunsen", "VVE_Trawler",
            "VVE_Dinghy", "VVE_Scytheman", "VVE_Goliath", "VVE_Mosquito", "VVE_Louie", "VVE_Cherokee",
            "VVE_Warbird", "VVE_Smuggler", "VVE_Frog", "VVE_Toad", "VVE_Udar", "VVE_Burya",
            "JAHV_Avenger", "JAHV_Conquistador", "JASV_Warchief", "JASV_Superchief", "SCWintermute",
            "HID_Navistar_M2HB", "HID_98Forester", "HID_98ForesterArmed", "HID_21F150Lariat", "HMV_A",
            "SV_CVNinety"
        };

        public static bool IsKnownKenosesVehicle(string defName)
        {
            return !string.IsNullOrEmpty(defName) && knownKenosesVehicles.Contains(defName);
        }

        private static int Now
        {
            get { return Find.TickManager != null ? Find.TickManager.TicksGame : 0; }
        }

        // ------------------------------------------------------------------ goal from plan

        public static string GradeKey(int cat, int grade)
        {
            try
            {
                if (grade < 0 || KenosesMultipliers.All == null || cat < 0 || cat >= KenosesMultipliers.All.Length)
                {
                    return null;
                }
                KenosesMultiplierDef def = KenosesMultipliers.All[cat];
                if (def == null || def.gradeKeys == null || grade >= def.gradeKeys.Length)
                {
                    return null;
                }
                return def.gradeKeys[grade];
            }
            catch
            {
                return null;
            }
        }

        public static bool PlanHasGrade(KenosesRaidPlan plan, string gradeKey)
        {
            if (plan == null || gradeKey == null)
            {
                return false;
            }
            for (int cat = 0; cat < KenosesMultipliers.Count; cat++)
            {
                if (GradeKey(cat, plan.GetMultiplierGrade(cat)) == gradeKey)
                {
                    return true;
                }
            }
            return false;
        }

        public static KenosesRaidGoalKind GoalFor(KenosesRaidPlan plan)
        {
            if (plan == null)
            {
                return KenosesRaidGoalKind.Normal;
            }
            // Warhammer anywhere makes the whole raid fanatical.
            if (PlanHasGrade(plan, "Warhammer"))
            {
                return KenosesRaidGoalKind.Warhammer;
            }
            string size = GradeKey(KenosesMultipliers.Infantry, plan.GetMultiplierGrade(KenosesMultipliers.Infantry));
            switch (size)
            {
                case "VerySmall":
                case "Small":
                    return KenosesRaidGoalKind.Destroy;
                case "Many":
                case "VeryMany":
                case "SpecOps":
                    return KenosesRaidGoalKind.KillOrSteal;
                default:
                    return KenosesRaidGoalKind.Normal;
            }
        }

        public static string GoalLabel(KenosesRaidGoalKind kind)
        {
            switch (kind)
            {
                case KenosesRaidGoalKind.Destroy:
                    return "Destroy (small raid)";
                case KenosesRaidGoalKind.KillOrSteal:
                    return "KillOrSteal (large raid)";
                case KenosesRaidGoalKind.Warhammer:
                    return "Warhammer (no retreat until 70-80% losses)";
                default:
                    return "Normal";
            }
        }

        // ------------------------------------------------------------------ registration

        public static RaidState RegisterRaid(KenosesRaidPlan plan, Map map, Faction faction)
        {
            if (plan == null || map == null || faction == null)
            {
                return null;
            }
            KenosesRaidGoalKind kind = GoalFor(plan);
            int now = Now;
            int key = map.uniqueID;
            RaidState st;
            if (statesByMap.TryGetValue(key, out st) && st != null && st.plan == plan && now - st.startTick <= 10)
            {
                st.kind = kind;
                return st;
            }
            st = new RaidState();
            st.kind = kind;
            st.faction = faction;
            st.plan = plan;
            st.startTick = now;
            st.lossThreshold = Rand.Range(0.70f, 0.80f);
            st.peakAlive = 0;
            st.retreatOrdered = false;
            statesByMap[key] = st;
            aliveCacheTick.Remove(key);
            aliveCacheValue.Remove(key);
            Log.Message("[Kenoses] Raid goal: " + GoalLabel(kind) + " (map " + map.uniqueID + ", threshold " + st.lossThreshold.ToString("0.00") + ")");
            return st;
        }

        public static void ApplyParms(KenosesRaidGoalKind kind, IncidentParms parms)
        {
            if (parms == null)
            {
                return;
            }
            switch (kind)
            {
                case KenosesRaidGoalKind.Destroy:
                    parms.canKidnap = false;
                    parms.canSteal = false;
                    parms.canTimeoutOrFlee = true;
                    break;
                case KenosesRaidGoalKind.KillOrSteal:
                    parms.canKidnap = true;
                    parms.canSteal = true;
                    parms.canTimeoutOrFlee = true;
                    break;
                case KenosesRaidGoalKind.Warhammer:
                    // No timeout, no steal/kidnap sub-lords leaving the map early.
                    parms.canKidnap = false;
                    parms.canSteal = false;
                    parms.canTimeoutOrFlee = false;
                    break;
            }
        }

        public static RaidState GetState(Map map, Faction faction)
        {
            if (map == null || faction == null)
            {
                return null;
            }
            RaidState st;
            if (statesByMap.TryGetValue(map.uniqueID, out st) && st != null)
            {
                if (st.faction == faction)
                {
                    return st;
                }
            }
            return null;
        }

        public static KenosesRaidGoalKind GoalForMap(Map map, Faction faction)
        {
            RaidState st = GetState(map, faction);
            return st != null ? st.kind : KenosesRaidGoalKind.Normal;
        }

        /// <summary>Creates the assault lord job with flags matching the active map goal.</summary>
        public static bool IsRaidRetreating(Map map, Faction faction)
        {
            if (map == null || faction == null)
            {
                return false;
            }
            try
            {
                RaidState st = GetState(map, faction);
                if (st != null && st.retreatOrdered)
                {
                    return true;
                }
                if (map.lordManager != null && map.lordManager.lords != null)
                {
                    List<Lord> lords = map.lordManager.lords;
                    for (int i = 0; i < lords.Count; i++)
                    {
                        Lord l = lords[i];
                        if (l == null || l.faction != faction || l.CurLordToil == null)
                        {
                            continue;
                        }
                        if (l.CurLordToil is LordToil_ExitMap)
                        {
                            return true;
                        }
                        string tn = l.CurLordToil.GetType().Name;
                        if (!string.IsNullOrEmpty(tn) && tn.IndexOf("ExitMap", StringComparison.Ordinal) >= 0)
                        {
                            return true;
                        }
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        public static LordJob_AssaultColony CreateAssaultJob(Faction faction, Map map)
        {
            KenosesRaidGoalKind kind = GoalForMap(map, faction);
            switch (kind)
            {
                case KenosesRaidGoalKind.Destroy:
                    // canKidnap=false, canTimeoutOrFlee=true, sappers=false, avoidSmart=false,
                    // canSteal=false, breachers=false, opportunisticWeapons=false
                    return new LordJob_AssaultColony(faction, false, true, false, false, false, false, false);
                case KenosesRaidGoalKind.Warhammer:
                    // Never leave by timeout / colony damage; no steal/kidnap sub-lords.
                    return new LordJob_AssaultColony(faction, false, false, false, false, false, false, false);
                default:
                    return new LordJob_AssaultColony(faction, true, true, false, false, true, false, false);
            }
        }

        // ------------------------------------------------------------------ lord binding

        private static RaidState StateForLord(Lord lord)
        {
            if (lord == null)
            {
                return null;
            }
            RaidState st;
            if (lordStates.TryGetValue(lord, out st) && st != null)
            {
                if (!KenosesRaids.IsKenoses(lord.faction) || st.faction != lord.faction)
                {
                    return null;
                }
                return st;
            }
            Map map = lord.Map;
            if (map == null)
            {
                return null;
            }
            st = GetState(map, lord.faction);
            if (st == null)
            {
                return null;
            }
            if (Now - st.startTick > 120000)
            {
                return null;
            }
            lordStates.Add(lord, st);
            return st;
        }

        public static bool TryGetLordState(Lord lord, out RaidState state)
        {
            state = StateForLord(lord);
            return state != null;
        }

        public static bool IsWarhammerLord(Lord lord)
        {
            RaidState st = StateForLord(lord);
            return st != null && st.kind == KenosesRaidGoalKind.Warhammer;
        }

        public static bool HasRetreatOrder(Lord lord)
        {
            RaidState st = StateForLord(lord);
            return st != null && st.retreatOrdered;
        }

        /// <summary>Gate used by the VRF exit patches: normal raids may retreat after the grace period,
        /// Warhammer raids only after the 70–80% casualty threshold has been reached.</summary>
        public static bool IsVrfExitAllowed(Lord lord, int graceTicks)
        {
            RaidState st = StateForLord(lord);
            if (st != null && st.kind == KenosesRaidGoalKind.Warhammer)
            {
                return st.retreatOrdered;
            }
            return KenosesVrfPatches.LordAgeTicks(lord) >= graceTicks;
        }

        // ------------------------------------------------------------------ duty overrides

        public static void Install(Harmony harmony)
        {
            if (harmony == null)
            {
                return;
            }
            try
            {
                MethodInfo assaultDuties = typeof(LordToil_AssaultColony).GetMethod("UpdateAllDuties", BindingFlags.Public | BindingFlags.Instance);
                if (assaultDuties != null)
                {
                    harmony.Patch(assaultDuties, prefix: new HarmonyMethod(typeof(KenosesRaidGoals).GetMethod(nameof(Prefix_AssaultColonyDuties), BindingFlags.Public | BindingFlags.Static)));
                }
                PatchDutyPostfix(harmony, typeof(LordToil_AssaultColonySappers));
                Type breaching = AccessTools.TypeByName("RimWorld.LordToil_AssaultColonyBreaching");
                if (breaching != null)
                {
                    PatchDutyPostfix(harmony, breaching);
                }
                MethodInfo lordTick = typeof(Lord).GetMethod("LordTick", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
                if (lordTick != null)
                {
                    harmony.Patch(lordTick, postfix: new HarmonyMethod(typeof(KenosesRaidGoals).GetMethod(nameof(Postfix_LordTick), BindingFlags.Public | BindingFlags.Static)));
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[Kenoses] Raid goal patches skipped: " + (ex.InnerException ?? ex).Message);
            }
        }

        private static void PatchDutyPostfix(Harmony harmony, Type toilType)
        {
            MethodInfo m = toilType.GetMethod("UpdateAllDuties", BindingFlags.Public | BindingFlags.Instance);
            if (m != null)
            {
                harmony.Patch(m, postfix: new HarmonyMethod(typeof(KenosesRaidGoals).GetMethod(nameof(Postfix_OverrideAssaultDuty), BindingFlags.Public | BindingFlags.Static)));
            }
        }

        private static Lord LordOfToil(object toil)
        {
            try
            {
                return Traverse.Create(toil).Field("lord").GetValue<Lord>();
            }
            catch
            {
                return null;
            }
        }

        private static DutyDef DutyFor(RaidState st)
        {
            if (st == null)
            {
                return null;
            }
            if (st.kind == KenosesRaidGoalKind.Destroy)
            {
                return DefDatabase<DutyDef>.GetNamedSilentFail("KN_Duty_Destroy");
            }
            if (st.kind == KenosesRaidGoalKind.KillOrSteal)
            {
                return DefDatabase<DutyDef>.GetNamedSilentFail("KN_Duty_KillOrSteal");
            }
            return null;
        }

        /// <summary>Replaces LordToil_AssaultColony.UpdateAllDuties for Destroy/KillOrSteal Kenoses raids:
        /// assigns the goal duty (destroy buildings first / hunt colonists) instead of stock AssaultColony.</summary>
        public static bool Prefix_AssaultColonyDuties(object __instance)
        {
            try
            {
                Lord lord = LordOfToil(__instance);
                RaidState st = StateForLord(lord);
                DutyDef def = DutyFor(st);
                if (def == null)
                {
                    return true;
                }
                List<Pawn> pawns = lord.ownedPawns;
                if (pawns == null)
                {
                    return false;
                }
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn pawn = pawns[i];
                    if (pawn == null || pawn.Dead || pawn.mindState == null)
                    {
                        continue;
                    }
                    if (pawn.mindState.duty != null && pawn.mindState.duty.def == def)
                    {
                        continue;
                    }
                    pawn.mindState.duty = new PawnDuty(def);
                    try
                    {
                        if (pawn.jobs != null)
                        {
                            pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
                        }
                    }
                    catch
                    {
                    }
                }
                return false;
            }
            catch
            {
                return true;
            }
        }

        /// <summary>Sapper / breaching toils: only the escort/assault pawns (stock AssaultColony duty) are
        /// switched to the goal duty; dedicated sappers keep their Sapper duty.</summary>
        public static void Postfix_OverrideAssaultDuty(object __instance)
        {
            try
            {
                Lord lord = LordOfToil(__instance);
                RaidState st = StateForLord(lord);
                DutyDef def = DutyFor(st);
                if (def == null)
                {
                    return;
                }
                List<Pawn> pawns = lord.ownedPawns;
                if (pawns == null)
                {
                    return;
                }
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn pawn = pawns[i];
                    if (pawn == null || pawn.Dead || pawn.mindState == null || pawn.mindState.duty == null || pawn.mindState.duty.def == null)
                    {
                        continue;
                    }
                    if (pawn.mindState.duty.def.defName == "AssaultColony")
                    {
                        pawn.mindState.duty = new PawnDuty(def);
                    }
                }
            }
            catch
            {
            }
        }

        // ------------------------------------------------------------------ warhammer watchdog

        public static void Postfix_LordTick(Lord __instance)
        {
            try
            {
                int now = Now;
                if (now <= 0 || now % 30 != 0)
                {
                    return;
                }
                RaidState st = StateForLord(__instance);
                if (st == null || st.kind != KenosesRaidGoalKind.Warhammer)
                {
                    return;
                }
                Map map = __instance.Map;
                if (map == null)
                {
                    return;
                }
                if (st.retreatOrdered)
                {
                    ForceExit(__instance, st);
                    return;
                }
                int alive = CountAlive(map, st.faction);
                if (alive > st.peakAlive)
                {
                    st.peakAlive = alive;
                }
                if (st.peakAlive <= 0)
                {
                    return;
                }
                float lostFraction = 1f - (alive / (float)st.peakAlive);
                if (lostFraction >= st.lossThreshold)
                {
                    st.retreatOrdered = true;
                    Log.Message("[Kenoses] Warhammer raid retreat ordered: " + alive + "/" + st.peakAlive + " raiders left (" + (lostFraction * 100f).ToString("0") + "% casualties, threshold " + (st.lossThreshold * 100f).ToString("0") + "%).");
                    List<Lord> lords = map.lordManager != null ? map.lordManager.lords : null;
                    if (lords != null)
                    {
                        for (int i = 0; i < lords.Count; i++)
                        {
                            Lord l = lords[i];
                            if (l != null && l.faction == st.faction && KenosesRaids.IsKenoses(l.faction))
                            {
                                ForceExit(l, st);
                            }
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private static int CountAlive(Map map, Faction faction)
        {
            int key = map.uniqueID;
            int now = Now;
            int cached;
            if (aliveCacheTick.TryGetValue(key, out cached) && cached == now && aliveCacheValue.TryGetValue(key, out cached))
            {
                return cached;
            }
            int alive = 0;
            try
            {
                List<Pawn> spawned = map.mapPawns.SpawnedPawnsInFaction(faction);
                for (int i = 0; i < spawned.Count; i++)
                {
                    Pawn p = spawned[i];
                    if (p == null || p.Dead)
                    {
                        continue;
                    }
                    if (KenosesVehiclePools.IsVehiclePawn(p))
                    {
                        List<Pawn> aboard = KenosesReflection.GetHoverAircraftAboard(p);
                        for (int j = 0; j < aboard.Count; j++)
                        {
                            Pawn c = aboard[j];
                            if (c != null && !c.Dead && !c.Downed)
                            {
                                alive++;
                            }
                        }
                        continue;
                    }
                    if (p.Downed)
                    {
                        continue;
                    }
                    alive++;
                }
            }
            catch
            {
            }
            aliveCacheTick[key] = now;
            aliveCacheValue[key] = alive;
            return alive;
        }

        private static void ForceExit(Lord lord, RaidState st)
        {
            if (lord == null)
            {
                return;
            }
            try
            {
                LordJob job = lord.LordJob;
                if (job == null || lord.Graph == null || lord.CurLordToil == null)
                {
                    return;
                }
                string jobType = job.GetType().FullName;
                List<LordToil> toils = lord.Graph.lordToils;
                if (toils == null)
                {
                    return;
                }
                LordToil target = null;
                if (jobType == "VehicleRaidFramework.LordJob_VehicleRaid")
                {
                    for (int i = 0; i < toils.Count; i++)
                    {
                        if (toils[i] != null && toils[i].GetType().FullName == "VehicleRaidFramework.LordToil_VehicleExitMap")
                        {
                            target = toils[i];
                            break;
                        }
                    }
                }
                else
                {
                    for (int i = 0; i < toils.Count; i++)
                    {
                        LordToil t = toils[i];
                        if (t == null)
                        {
                            continue;
                        }
                        if (t is LordToil_ExitMap || t.GetType().Name.IndexOf("ExitMap", StringComparison.Ordinal) >= 0)
                        {
                            target = t;
                            break;
                        }
                    }
                }
                if (target != null && lord.CurLordToil != target)
                {
                    lord.GotoToil(target);
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Warhammer retreat failed: " + (ex.InnerException ?? ex).Message, 0x4B524731);
            }
        }
    }
}
