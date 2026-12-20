using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace Kenoses
{
    /// <summary>
    /// Prefix on the enemy raid strategy resolution: builds and applies the Kenoses raid plan
    /// (base kind(s) + modifiers) instead of letting vanilla roll a random strategy.
    /// </summary>
    [HarmonyPatch(typeof(IncidentWorker_RaidEnemy), "ResolveRaidStrategy")]
    public static class Patch_KenosesResolveRaidStrategy
    {
        private static bool Prefix(IncidentParms parms, PawnGroupKindDef groupKind)
        {
            try
            {
                if (parms == null || !(parms.target is Map map))
                {
                    return true;
                }
                if (!KenosesRaids.IsKenoses(parms.faction))
                {
                    return true;
                }
                KenosesWorldComp comp = Find.World != null ? Find.World.GetComponent<KenosesWorldComp>() : null;
                KenosesRaidPlan plan;
                if (!KenosesRaids.TryGetPlan(parms, out plan))
                {
                    plan = KenosesRaids.Create(parms, map, parms.faction, comp);
                    KenosesRaids.Plans.Add(parms, plan);
                    try
                    {
                        KenosesShamanEvents.TryTriggerRandom(plan, map, comp);
                    }
                    catch (System.Exception ex)
                    {
                        Log.WarningOnce("[Kenoses] Random shaman event failed: " + ex.Message, 0x4B534852);
                    }
                    // Base raid kind adjusts the points budget.
                    parms.points = Mathf.Max(1f, parms.points * plan.pointsFactor);
                    // Kenoses never retreat and do not shy away from a fight.
                    parms.raidNeverFleeIndividual = true;
                    // Respect a strategy that was already forced by the incident/quest; otherwise pick our own.
                    RaidStrategyDef presetStrategy = parms.raidStrategy;
                    plan.strategy = presetStrategy != null ? presetStrategy : KenosesRaids.PickStrategy(plan, parms, groupKind);
                    parms.raidStrategy = plan.strategy;
                    KenosesRaidGoals.RaidState goalState = KenosesRaidGoals.RegisterRaid(plan, map, parms.faction);
                    if (goalState != null)
                    {
                        KenosesRaidGoals.ApplyParms(goalState.kind, parms);
                    }
                    if (plan.wantsNight && !KenosesRaids.IsNight(map) && comp != null)
                    {
                        plan.deferredToNight = true;
                        // TryGenerateRaidInfo only runs TryResolveRaidArriveMode when raidArrivalMode is null.
                        // A preset arrival mode (quest/incident) would let the raid spawn during the day, so
                        // stash it, clear it to trigger the abort, and restore it when re-executed at night.
                        if (parms.raidArrivalMode != null)
                        {
                            plan.deferredArrivalMode = parms.raidArrivalMode;
                            parms.raidArrivalMode = null;
                        }
                        comp.EnqueueDeferredRaid(parms, plan);
                    }
                    else
                    {
                        TryDeferForBarrage(parms, plan, map, comp);
                    }
                    Log.Message("[Kenoses] Raid plan for " + parms.faction.Name + ": " + plan
                        + ", strategy=" + (plan.strategy != null ? plan.strategy.defName : "null")
                        + ", points=" + parms.points.ToString("F0")
                        + ", deferredToNight=" + plan.deferredToNight
                        + ", barrage=" + plan.barragePhasePending);
                }
                else
                {
                    if (plan.strategy == null)
                    {
                        plan.strategy = KenosesRaids.PickStrategy(plan, parms, groupKind);
                    }
                    parms.raidStrategy = plan.strategy;
                    KenosesRaidGoals.RaidState goalState = KenosesRaidGoals.RegisterRaid(plan, map, parms.faction);
                    if (goalState != null)
                    {
                        KenosesRaidGoals.ApplyParms(goalState.kind, parms);
                    }
                    if (!plan.deferredToNight)
                    {
                        TryDeferForBarrage(parms, plan, map, comp);
                    }
                }
                if (parms.raidStrategy == null)
                {
                    parms.raidStrategy = RaidStrategyDefOf.ImmediateAttack;
                }
                return false;
            }
            catch (System.Exception ex)
            {
                Log.Error("[Kenoses] ResolveRaidStrategy prefix failed, falling back to vanilla strategy: " + ex);
                return true;
            }
        }

        /// <summary>
        /// Barrage-first plans (#6, #15, #26 and base 16 artillery) shell the colony first and launch
        /// the ground assault only after the last shell has landed plus a short pause (15-30 s).
        /// </summary>
        private static void TryDeferForBarrage(IncidentParms parms, KenosesRaidPlan plan, Map map, KenosesWorldComp comp)
        {
            if (comp == null || plan == null || parms == null || map == null)
            {
                return;
            }
            if (plan.assaultPhase || plan.barrageStarted || plan.barragePhasePending)
            {
                return;
            }
            if (!KenosesRaids.NeedsBarrageFirst(plan))
            {
                return;
            }
            int delay = KenosesRaidExecutor.StartBarragePhase(map, parms.faction, comp, plan);
            plan.barragePhasePending = true;
            plan.deferredToNight = false;
            plan.deferredArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn;
            parms.raidArrivalMode = null;
            comp.EnqueueBarrageRaid(parms, plan, GenTicks.TicksAbs + delay);
            Log.Message("[Kenoses] Barrage phase started for " + plan + "; ground assault in " + delay + " ticks");
        }
    }

    /// <summary>
    /// Deferred raids (night #12 or the opening bombardment) abort arrival mode resolution so the raid
    /// does not spawn yet; KenosesWorldComp re-executes the same IncidentParms when it is time.
    /// </summary>
    [HarmonyPatch(typeof(IncidentWorker_Raid), "TryResolveRaidArriveMode")]
    public static class Patch_KenosesResolveArriveMode
    {
        private static bool Prefix(IncidentParms parms, ref bool __result)
        {
            if (parms == null)
            {
                return true;
            }
            KenosesRaidPlan plan;
            if (KenosesRaids.TryGetPlan(parms, out plan))
            {
                if (plan.deferredToNight || plan.barragePhasePending)
                {
                    __result = false;
                    return false;
                }
                // Kenoses raids always walk in on foot from a random map edge: never center drop,
                // edge drop, emerge from water or any other arrival mode rolled by vanilla.
                plan.deferredArrivalMode = null;
                parms.raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn;
                __result = true;
                return false;
            }
            return true;
        }
    }

    /// <summary>
    /// After the main raid force has been generated and arrived, add the plan's specialised squads,
    /// the vehicle groups and (when not already done by the barrage phase) fire the strike.
    /// </summary>
    [HarmonyPatch(typeof(IncidentWorker_Raid), "TryGenerateRaidInfo")]
    public static class Patch_KenosesGenerateRaidInfo
    {
        private static void Postfix(IncidentParms parms, ref List<Pawn> pawns, bool debugTest, bool __result)
        {
            if (!__result || debugTest || parms == null || pawns == null)
            {
                return;
            }
            if (!KenosesRaids.IsKenoses(parms.faction))
            {
                // A deferred raid may have been re-resolved to another faction (e.g. peace was made);
                // never apply Kenoses extras to a non-Kenoses raid.
                return;
            }
            KenosesRaidPlan plan;
            if (!KenosesRaids.TryGetPlan(parms, out plan))
            {
                return;
            }
            if (plan.extrasApplied)
            {
                return;
            }
            Map map = parms.target as Map;
            if (map == null)
            {
                return;
            }
            plan.extrasApplied = true;
            try
            {
                KenosesRaidExecutor.ApplyExtras(plan, parms, pawns, map);
            }
            catch (System.Exception ex)
            {
                Log.Error("[Kenoses] Applying raid extras failed: " + ex);
            }
        }
    }

    public static class KenosesRaidExecutor
    {
        // ------------------------------------------------------------------ opening barrage

        /// <summary>
        /// Starts the bombardment phase for #6/#15/#26 and the artillery base. Schedules all salvos
        /// and returns how many ticks the WorldComponent should wait before launching the ground assault
        /// (last shell + a 15-30 second pause).
        /// </summary>
        public static int StartBarragePhase(Map map, Faction faction, KenosesWorldComp comp, KenosesRaidPlan plan)
        {
            if (map == null || comp == null || plan == null)
            {
                return 0;
            }
            plan.barrageStarted = true;
            plan.barragePhasePending = true;
            plan.strikeDone = true;
            int now = GenTicks.TicksAbs;
            int latestEnd = now;
            bool oil = KenosesMultipliers.IsOilSpill(plan);
            const int MaxTotalShells = 140;
            int budget = oil ? 100000 : MaxTotalShells;
            int initial = Rand.RangeInclusive(45, 60);
            int salvoInterval = Rand.RangeInclusive(5, 8);

            // #15 missile-artillery strike: IRBM when available, otherwise a heavy scripted barrage.
            if (plan.Has(KenosesConstants.ModMissileStrike))
            {
                comp.SetStrikeUsed(map);
                bool launched = KenosesReflection.TryLaunchIrbmStrike(faction, map);
                if (launched)
                {
                    latestEnd = Mathf.Max(latestEnd, now + 320);
                }
                else
                {
                    int repeats = Mathf.Clamp(KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.SalvoRepeats), 1, 8);
                    int perSalvo = Mathf.Clamp(KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.RocketsPerSalvo) * (plan.mergedStrike ? 2 : 1), 4, 30);
                    int end = ScheduleSalvos(comp, map, repeats, perSalvo, plan.mergedStrike ? 4.8f : 4.2f, plan.mergedStrike ? 85 : 75, initial, salvoInterval, ref budget);
                    latestEnd = Mathf.Max(latestEnd, end);
                }
            }

            // #6 rocket salvo, #26 RSZO salvo and base 16 artillery preparation.
            bool rocket = plan.Has(KenosesConstants.ModRocket);
            bool rszo = plan.Has(KenosesConstants.ModRocketSalvo);
            bool artillery = plan.HasBase(KenosesConstants.BaseArtillery);
            if (rocket || rszo || artillery)
            {
                int repeats = 1;
                int perSalvo = 0;
                int damage = 65;
                float radius = 3.6f;
                if (oil)
                {
                    // "We found oil!" grade: 100-250 rockets in total, fired in fast salvos of ~12.
                    int total = Mathf.Clamp(KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.RocketsPerSalvo), 100, 250);
                    int chunks = Mathf.CeilToInt(total / 12f);
                    perSalvo = Mathf.CeilToInt(total / (float)chunks);
                    repeats = chunks;
                    damage = Mathf.Max(damage, 70);
                    radius = Mathf.Max(radius, 4.0f);
                    budget = 100000;
                }
                else
                {
                    if (rszo)
                    {
                        int launchers = Mathf.Clamp(KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.RocketArtillery), 1, 24);
                        int rounds = Mathf.Clamp(KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.RocketsPerSalvo), 1, 16);
                        perSalvo += launchers * rounds;
                        repeats = Mathf.Max(repeats, Mathf.Clamp(KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.SalvoRepeats), 1, 8));
                        damage = 80;
                        radius = 4.2f;
                    }
                    if (rocket)
                    {
                        int rounds = Mathf.Clamp(KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.RocketsPerSalvo), 1, 16);
                        perSalvo += Mathf.Max(4, rounds);
                        repeats = Mathf.Max(repeats, Mathf.Clamp(KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.SalvoRepeats), 1, 8));
                        damage = Mathf.Max(damage, 65);
                        radius = Mathf.Max(radius, 3.8f);
                    }
                    if (artillery)
                    {
                        int guns = Mathf.Clamp(KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Artillery), 1, 15);
                        perSalvo += Mathf.Max(3, guns * 2);
                        damage = Mathf.Max(damage, 60);
                        radius = Mathf.Max(radius, 3.4f);
                    }
                    perSalvo = Mathf.Clamp(perSalvo, 1, 36);
                }
                int end = ScheduleSalvos(comp, map, repeats, perSalvo, radius, damage, initial, salvoInterval, ref budget);
                latestEnd = Mathf.Max(latestEnd, end);
            }

            SendBarrageWarning(map);
            int pause = Rand.RangeInclusive(60, 120); // 2.4-4.8 seconds after the last shell
            int totalWait = Mathf.Max(1, latestEnd - now) + pause;
            // Safety cap: the ground assault never waits longer than 15 seconds for ordinary raids
            // (20-25 s for the "We found oil!" salvo).
            int cap = oil ? 625 : 375;
            return Mathf.Clamp(totalWait, 60, cap);
        }

        private static int ScheduleSalvos(KenosesWorldComp comp, Map map, int repeats, int shellsPerSalvo, float radius, int damage, int initialDelay, int interval, ref int budget)
        {
            int cursor = initialDelay;
            int end = GenTicks.TicksAbs + initialDelay;
            for (int s = 0; s < repeats && budget > 0; s++)
            {
                int shells = Mathf.Min(shellsPerSalvo, budget);
                if (shells <= 0)
                {
                    break;
                }
                int endTick = comp.ScheduleBarrageTimed(map, shells, radius, damage, cursor, interval);
                budget -= shells;
                end = Mathf.Max(end, endTick);
                cursor = Mathf.Max(1, endTick - GenTicks.TicksAbs) + Mathf.Max(15, interval * 3);
                if (s + 1 < repeats)
                {
                    cursor += 0;
                }
            }
            return end;
        }

        private static void SendBarrageWarning(Map map)
        {
            try
            {
                if (map == null || Find.LetterStack == null)
                {
                    return;
                }
                string label = "KN_BarrageWarningLabel".Translate().ToString();
                string text = "KN_BarrageWarningText".Translate().ToString();
                Find.LetterStack.ReceiveLetter(label, text, LetterDefOf.ThreatBig, map.Parent);
            }
            catch (System.Exception ex)
            {
                Log.WarningOnce("[Kenoses] Could not send barrage warning letter: " + ex.Message, 0x4B4E4257);
            }
        }

        // ------------------------------------------------------------------ ground assault extras

        public static void ApplyExtras(KenosesRaidPlan plan, IncidentParms parms, List<Pawn> pawns, Map map)
        {
            if (plan == null || parms == null || pawns == null || map == null)
            {
                return;
            }
            Faction faction = parms.faction;
            KenosesRaidGoals.RaidState goalState = KenosesRaidGoals.RegisterRaid(plan, map, faction);
            if (goalState != null)
            {
                KenosesRaidGoals.ApplyParms(goalState.kind, parms);
            }

            // Anchor: first spawned member of the main raid group, otherwise the raid spawn center.
            IntVec3 anchor = IntVec3.Invalid;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p != null && p.Spawned && p.Map == map)
                {
                    anchor = p.Position;
                    break;
                }
            }
            if (!anchor.IsValid && parms.spawnCenter.IsValid)
            {
                anchor = parms.spawnCenter;
            }
            if (!anchor.IsValid)
            {
                KenosesStrikeTargets.TryFindAnchorCell(map, out anchor);
            }
            if (!anchor.IsValid)
            {
                anchor = map.Center;
            }
            parms.spawnCenter = anchor;
            parms.spawnRotation = KenosesStrikeTargets.FacingToColony(map, anchor);

            // 1) Infantry multiplier: bring the regular infantry up to the rolled pawn count.
            int targetInfantry = Mathf.Clamp(KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Infantry), 1, 240);
            int existingInfantry = 0;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p != null && !KenosesVehiclePools.IsVehiclePawn(p))
                {
                    existingInfantry++;
                }
            }
            int addInfantry = targetInfantry - existingInfantry;
            if (addInfantry > 0)
            {
                SpawnInfantry(pawns, parms, map, anchor, "KN_Legionary", Mathf.Min(addInfantry, 200), 16f, true);
            }

            // 2) Vehicle groups (VVE vehicles via Vehicle Framework + VRF lord).
            List<Pawn> allVehicles = new List<Pawn>();
            int armorCount = 0;
            if (plan.HasBase(KenosesConstants.BaseTanks))
            {
                armorCount += KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Armor);
            }
            if (plan.Has(KenosesConstants.ModArmored))
            {
                armorCount += KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Armor);
            }
            if (plan.reinforcedArmor)
            {
                armorCount += 1;
            }
            if (plan.HasBase(KenosesConstants.BaseTanks) && plan.HasBase(KenosesConstants.BaseMgBarrage))
            {
                // Machine-gun support tank(s) for the combined tank + machine-gun barrage raid.
                armorCount += 1;
            }
            if (armorCount > 0)
            {
                string[] tankExtras = plan.Has(KenosesConstants.ModFlamethrower) ? new[] { "VVE_Bunsen" } : null;
                armorCount = Mathf.Clamp(armorCount, 1, 40);
                SpawnVehiclePool(plan, KenosesMultipliers.Armor, faction, map, anchor, allVehicles, KenosesVehiclePool.Tank, armorCount, tankExtras, false);
            }
            if (plan.Has(KenosesConstants.ModMotorized))
            {
                int moto = Mathf.Clamp(KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Moto), 1, 30);
                SpawnVehiclePool(plan, KenosesMultipliers.Moto, faction, map, anchor, allVehicles, KenosesVehiclePool.Moto, moto, null, false);
            }
            if (plan.HasBase(KenosesConstants.BaseHelicopters))
            {
                int heli = Mathf.Clamp(KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Helicopters), 1, 20);
                try
                {
                    KenosesAirSupport.LaunchHelicopters(plan, faction, map, anchor, heli);
                }
                catch (System.Exception ex)
                {
                    Log.WarningOnce("[Kenoses] Helicopter launch failed: " + ex.Message, 0x4B48454C);
                }
            }
            if (plan.HasBase(KenosesConstants.BaseTyapLyap))
            {
                int tyap = Mathf.Clamp(KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.TyapLyap), 1, 40);
                SpawnVehiclePool(plan, KenosesMultipliers.TyapLyap, faction, map, anchor, allVehicles, KenosesVehiclePool.TyapLyap, tyap, null, false);
            }
            if (plan.HasBase(KenosesConstants.BaseArtillery))
            {
                int guns = Mathf.Clamp(KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Artillery), 1, 20);
                SpawnVehiclePool(plan, KenosesMultipliers.Artillery, faction, map, anchor, allVehicles, KenosesVehiclePool.Artillery, guns, null, false);
                TryPlaceArtilleryFortifications(map, anchor);
            }
            if (plan.Has(KenosesConstants.ModWater))
            {
                int boats = Mathf.Clamp(KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Boats), 1, 20);
                try
                {
                    KenosesBoats.Launch(plan, faction, map, anchor, boats);
                }
                catch (System.Exception ex)
                {
                    Log.WarningOnce("[Kenoses] Boat launch failed: " + ex.Message, 0x4B424F41);
                }
            }
            if (plan.Has(KenosesConstants.ModDesant))
            {
                int aircraft = Mathf.Clamp(KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Desant), 1, 24);
                try
                {
                    KenosesAirSupport.LaunchPlanes(plan, faction, map, aircraft);
                }
                catch (System.Exception ex)
                {
                    Log.WarningOnce("[Kenoses] Plane launch failed: " + ex.Message, 0x4B504C4E);
                }
            }
            if (plan.Has(KenosesConstants.ModRocketSalvo))
            {
                int launchers = Mathf.Clamp(KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.RocketArtillery), 1, 20);
                SpawnVehiclePool(plan, KenosesMultipliers.RocketArtillery, faction, map, anchor, allVehicles, KenosesVehiclePool.RocketSalvo, launchers, null, false);
            }
            if (allVehicles.Count > 0)
            {
                KenosesVehiclePainter.PaintAll(allVehicles);
                plan.vehicleRaidTriggered = true;
                if (!KenosesReflection.TryCreateVrfLord(faction, map, allVehicles, 30000))
                {
                    // Fall back to the main raid lord if VRF's vehicle lord could not be created.
                    for (int i = 0; i < allVehicles.Count; i++)
                    {
                        Pawn vehicle = allVehicles[i];
                        if (vehicle == null)
                        {
                            continue;
                        }
                        pawns.Add(vehicle);
                        if (parms.pawnGroups != null)
                        {
                            parms.pawnGroups[vehicle] = 0;
                        }
                    }
                }
                KenosesVehiclePainter.PaintAll(allVehicles);
            }

            // 3) Specialised infantry squads (base kinds + multiplier-driven specialists).
            List<KeyValuePair<PawnKindDef, int>> extraSquads = new List<KeyValuePair<PawnKindDef, int>>();
            int fallbackVehicles;
            KenosesRaids.BuildExtraSquads(plan, plan.originalPoints, extraSquads, out fallbackVehicles);
            int spawnedExtras = 0;
            for (int i = 0; i < extraSquads.Count; i++)
            {
                PawnKindDef kind = extraSquads[i].Key;
                int count = extraSquads[i].Value;
                if (kind == null || count <= 0)
                {
                    continue;
                }
                spawnedExtras += SpawnInfantry(pawns, parms, map, anchor, kind.defName, count, 10f, false);
            }

            // 3b) New raid specials: flamethrower arson (#5), chem (#27), EMP (#28), foothold base (#20), beasts (#29).
            try
            {
                if (plan.Has(KenosesConstants.ModFlamethrower))
                {
                    KenosesArson.Enable(map, 5 * 60000);
                }
            }
            catch (System.Exception ex)
            {
                Log.WarningOnce("[Kenoses] Arson enable failed: " + ex.Message, 0x4B415253);
            }
            KenosesWorldComp hazardComp = Find.World != null ? Find.World.GetComponent<KenosesWorldComp>() : null;
            try
            {
                if (plan.Has(KenosesConstants.ModChem))
                {
                    KenosesHazards.ApplyChem(map, hazardComp);
                }
            }
            catch (System.Exception ex)
            {
                Log.WarningOnce("[Kenoses] Chem special failed: " + ex.Message, 0x4B434853);
            }
            try
            {
                if (plan.Has(KenosesConstants.ModEMP))
                {
                    KenosesHazards.ApplyEmp(map, hazardComp);
                }
            }
            catch (System.Exception ex)
            {
                Log.WarningOnce("[Kenoses] EMP special failed: " + ex.Message, 0x4B454D53);
            }
            try
            {
                if (plan.HasBase(KenosesConstants.BaseFoothold))
                {
                    KenosesFoothold.TryEstablish(plan, faction, map, anchor);
                }
            }
            catch (System.Exception ex)
            {
                Log.WarningOnce("[Kenoses] Foothold special failed: " + ex.Message, 0x4B464853);
            }
            try
            {
                if (plan.Has(KenosesConstants.ModBeasts))
                {
                    KenosesBeasts.Spawn(plan, faction, map, anchor);
                }
            }
            catch (System.Exception ex)
            {
                Log.WarningOnce("[Kenoses] Beasts special failed: " + ex.Message, 0x4B425353);
            }
            try
            {
                if (plan.HasBase(KenosesConstants.BaseHobo))
                {
                    KenosesHobo.Spawn(plan, faction, map, anchor, pawns, parms);
                }
            }
            catch (System.Exception ex)
            {
                Log.WarningOnce("[Kenoses] Hobo raid failed: " + ex.Message, 0x4B484F42);
            }
            try
            {
                if (plan.Has(KenosesConstants.ModMarksman))
                {
                    KenosesMarksmanDrop.Drop(plan, faction, map, anchor);
                }
            }
            catch (System.Exception ex)
            {
                Log.WarningOnce("[Kenoses] Sniper drop failed: " + ex.Message, 0x4B534E49);
            }

            // 4) Rocket barrage (#6) / missile-artillery strike (#15): only when the barrage-first phase
            // did not run (e.g. no WorldComp in a test map).
            if (!plan.strikeDone && (plan.Has(KenosesConstants.ModRocket) || plan.Has(KenosesConstants.ModMissileStrike) || plan.Has(KenosesConstants.ModRocketSalvo)))
            {
                plan.strikeDone = true;
                KenosesWorldComp comp = Find.World != null ? Find.World.GetComponent<KenosesWorldComp>() : null;
                if (comp != null)
                {
                    int now = GenTicks.TicksAbs;
                    if (plan.Has(KenosesConstants.ModMissileStrike))
                    {
                        comp.SetStrikeUsed(map);
                        bool launched = KenosesReflection.TryLaunchIrbmStrike(parms.faction, map);
                        if (!launched)
                        {
                            int shells = plan.mergedStrike ? 14 : 9;
                            float radius = plan.mergedStrike ? 4.6f : 4f;
                            comp.ScheduleBarrage(map, shells, radius, 80, 180);
                        }
                    }
                    else if (plan.Has(KenosesConstants.ModRocketSalvo))
                    {
                        comp.ScheduleBarrage(map, 10, 4f, 80, 160);
                    }
                    else if (plan.Has(KenosesConstants.ModRocket))
                    {
                        comp.ScheduleBarrage(map, 7, 3.8f, 65, 200);
                    }
                }
            }

            // 4b) Chemical protection (#27): gas masks and tox packs for every Kenoses pawn except hobos.
            if (plan.Has(KenosesConstants.ModChem))
            {
                KenosesGear.MarkChemMap(map, true);
                KenosesGear.ApplyToMap(map, faction);
                try
                {
                    KenosesHazards.ApplyChemTrails(pawns);
                }
                catch (System.Exception ex)
                {
                    Log.WarningOnce("[Kenoses] Chem trail assignment failed: " + ex.Message, 0x4B435452);
                }
            }
            // 4c) Massive raids (#10) and hobo raids (#21): raiders never flee individually;
            // the hobo crowd (and its raid) attacks the colony relentlessly — no time-out, no
            // kidnapping/stealing detours, no give-up retreat.
            if (KenosesDestruction.IsMassiveRaid(plan) || plan.Has(KenosesConstants.BaseHobo))
            {
                parms.raidNeverFleeIndividual = true;
            }
            if (plan.Has(KenosesConstants.BaseHobo))
            {
                parms.canTimeoutOrFlee = false;
                parms.canKidnap = false;
                parms.canSteal = false;
            }

            // 5) Air coordinator: hold the ground troops briefly while helicopters/planes arrive and
            // repaint late-spawned vehicles for a few seconds.
            try
            {
                SpawnAirCoordinator(plan, parms, map, anchor, pawns, allVehicles.Count > 0);
            }
            catch (System.Exception ex)
            {
                Log.WarningOnce("[Kenoses] Air coordinator failed: " + ex.Message, 0x4B414952);
            }

            Log.Message("[Kenoses] Raid extras: vehicles=" + plan.vehicleRaidTriggered + " (" + allVehicles.Count + "), extraPawns=" + spawnedExtras
                + ", strikeDone=" + plan.strikeDone + " for " + plan);
        }

        private static void SpawnAirCoordinator(KenosesRaidPlan plan, IncidentParms parms, Map map, IntVec3 anchor, List<Pawn> pawns, bool hasVehicles)
        {
            if (plan == null || parms == null || map == null)
            {
                return;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("KenosesAirMarker");
            if (def == null)
            {
                return;
            }
            bool air = plan.HasBase(KenosesConstants.BaseHelicopters) || plan.Has(KenosesConstants.ModDesant);
            int hold = air ? Rand.RangeInclusive(150, 210) : 0;
            int repaint = (air || hasVehicles) ? 200 : 0;
            if (hold <= 0 && repaint <= 0)
            {
                return;
            }
            IntVec3 cell = anchor.IsValid ? anchor : map.Center;
            if (!cell.InBounds(map))
            {
                cell = map.Center;
            }
            Thing t = GenSpawn.Spawn(def, cell, map, WipeMode.Vanish);
            KenosesAirCoordinator c = t as KenosesAirCoordinator;
            if (c != null)
            {
                c.Configure(parms.faction, hold, repaint, pawns);
            }
        }

        /// <summary>
        /// Emergency ground-phase spawn used when a deferred raid cannot be re-executed through the
        /// vanilla IncidentWorker (for example after a save/load with a changed arrival mode).
        /// </summary>
        public static void SpawnFallback(KenosesRaidPlan plan, IncidentParms parms, Map map)
        {
            if (plan == null || parms == null || map == null)
            {
                return;
            }
            plan.assaultPhase = true;
            plan.barragePhasePending = false;
            plan.deferredToNight = false;
            if (parms.faction == null)
            {
                parms.faction = KenosesWorldUtility.KenosesFaction;
            }
            Faction faction = parms.faction;
            if (faction == null)
            {
                return;
            }
            IntVec3 anchor;
            if (!KenosesStrikeTargets.TryFindAnchorCell(map, out anchor))
            {
                anchor = map.Center;
            }
            parms.spawnCenter = anchor;
            parms.raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn;
            List<Pawn> fallbackPawns = new List<Pawn>();
            int count = Mathf.Clamp(KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Infantry), 2, 60);
            SpawnInfantry(fallbackPawns, parms, map, anchor, "KN_Legionary", count, 16f, true);
            if (fallbackPawns.Count > 0)
            {
                try
                {
                    LordJob_AssaultColony job = KenosesRaidGoals.CreateAssaultJob(faction, map);
                    LordMaker.MakeNewLord(faction, job, map, fallbackPawns);
                }
                catch
                {
                }
            }
            if (!plan.extrasApplied)
            {
                plan.extrasApplied = true;
                ApplyExtras(plan, parms, fallbackPawns, map);
            }
            Log.Message("[Kenoses] Fallback ground phase spawned " + fallbackPawns.Count + " pawns for " + plan);
        }

        private static void SpawnVehiclePool(KenosesRaidPlan plan, int cat, Faction faction, Map map, IntVec3 anchor, List<Pawn> allVehicles, KenosesVehiclePool pool, int count, string[] extraDefs, bool preferWater)
        {
            if (count <= 0)
            {
                return;
            }
            List<string> picked = KenosesVehiclePools.PickForPlan(map, plan, pool, count, cat, extraDefs);
            if (picked == null || picked.Count == 0)
            {
                picked = KenosesVehiclePools.Pick(pool, count, extraDefs);
            }
            if (picked.Count == 0)
            {
                return;
            }
            string[] defs = picked.ToArray();
            List<Pawn> vehicles;
            if (KenosesReflection.TrySpawnVehicles(faction, map, anchor, defs, defs.Length, true, out vehicles, preferWater))
            {
                for (int i = 0; i < vehicles.Count; i++)
                {
                    if (vehicles[i] != null)
                    {
                        KenosesVehiclePainter.Paint(vehicles[i]);
                        allVehicles.Add(vehicles[i]);
                    }
                }
            }
        }

        private static int SpawnInfantry(List<Pawn> pawns, IncidentParms parms, Map map, IntVec3 anchor, string kindDefName, int count, float radius, bool mixConscripts)
        {
            if (count <= 0)
            {
                return 0;
            }
            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(kindDefName);
            if (kind == null)
            {
                return 0;
            }
            PawnKindDef conscript = mixConscripts ? DefDatabase<PawnKindDef>.GetNamedSilentFail("KN_Conscript") : null;
            int spawned = 0;
            for (int n = 0; n < count; n++)
            {
                try
                {
                    PawnKindDef chosen = (conscript != null && (n % 3 == 2)) ? conscript : kind;
                    PawnGenerationRequest request = new PawnGenerationRequest(
                        chosen,
                        parms.faction,
                        PawnGenerationContext.NonPlayer,
                        tile: map.Tile,
                        forceGenerateNewPawn: true,
                        mustBeCapableOfViolence: true);
                    Pawn pawn = PawnGenerator.GeneratePawn(request);
                    if (pawn == null)
                    {
                        continue;
                    }
                    IntVec3 cell;
                    if (!CellFinder.TryRandomClosewalkCellNear(anchor, map, Mathf.Max(4, (int)radius), out cell, c => c.InBounds(map) && c.Walkable(map)))
                    {
                        cell = anchor.IsValid && anchor.InBounds(map) ? anchor : map.Center;
                    }
                    if (GenSpawn.Spawn(pawn, cell, map, parms.spawnRotation) != pawn)
                    {
                        pawn.Destroy(DestroyMode.Vanish);
                        continue;
                    }
                    pawns.Add(pawn);
                    if (parms.pawnGroups != null)
                    {
                        parms.pawnGroups[pawn] = 0;
                    }
                    spawned++;
                }
                catch (System.Exception ex)
                {
                    Log.WarningOnce("[Kenoses] Failed to spawn extra squad pawn " + kindDefName + ": " + ex.Message, 0x4B4E5252);
                }
            }
            return spawned;
        }

        private static void TryPlaceArtilleryFortifications(Map map, IntVec3 anchor)
        {
            try
            {
                ThingDef barricade = DefDatabase<ThingDef>.GetNamedSilentFail("Barricade");
                if (barricade == null)
                {
                    barricade = DefDatabase<ThingDef>.GetNamedSilentFail("Sandbags");
                }
                if (barricade == null)
                {
                    return;
                }
                int placed = 0;
                for (int i = 0; i < 24 && placed < 8; i++)
                {
                    IntVec3 cell;
                    if (!CellFinder.TryFindRandomCellNear(anchor, map, 8, c => c.InBounds(map) && c.Walkable(map) && c.GetEdifice(map) == null, out cell))
                    {
                        continue;
                    }
                    ThingDef stuff = barricade.MadeFromStuff ? GenStuff.DefaultStuffFor(barricade) : null;
                    Thing t = GenSpawn.Spawn(ThingMaker.MakeThing(barricade, stuff), cell, map);
                    if (t != null)
                    {
                        placed++;
                    }
                }
            }
            catch (System.Exception ex)
            {
                Log.WarningOnce("[Kenoses] Artillery fortifications failed: " + ex.Message, 0x4B4E4654);
            }
        }
    }
}
