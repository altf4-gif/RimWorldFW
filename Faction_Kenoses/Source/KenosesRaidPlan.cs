using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;

namespace Kenoses
{
    public sealed class KenosesRaidPlan
    {
        public IncidentParms parms;
        public int baseId;
        public List<int> modifiers = new List<int>();
        public float originalPoints;
        public float pointsFactor = 1f;
        public bool wantsNight;
        public bool deferredToNight;
        public bool extrasApplied;
        public bool reinforcedArmor; // both #13 and #14 rolled -> #14 kept as reinforced armored raid
        public bool mergedStrike;    // #6 + #15 merged into a single strike
        public bool vehicleRaidTriggered;
        public bool strikeDone;
        public RaidStrategyDef strategy;
        // Preset arrival mode (quest/incident) stashed while a night raid (#12) waits for nightfall.
        public PawnsArrivalModeDef deferredArrivalMode;

        public bool Has(int modifierId)
        {
            return modifiers.Contains(modifierId);
        }

        public void AddModifier(int modifierId)
        {
            if (!modifiers.Contains(modifierId))
            {
                modifiers.Add(modifierId);
            }
        }

        public override string ToString()
        {
            return "KenosesRaid(base=" + baseId + ", mods=[" + string.Join(",", modifiers.ConvertAll(m => m.ToString()).ToArray()) + "], night=" + wantsNight + ", pts=" + originalPoints.ToString("F0") + ")";
        }
    }

    public static class KenosesRaids
    {
        public static readonly ConditionalWeakTable<IncidentParms, KenosesRaidPlan> Plans = new ConditionalWeakTable<IncidentParms, KenosesRaidPlan>();

        private static readonly int[] BaseIds = { 1, 2, 3, 4, 10 };
        private static readonly float[] BaseWeights = { 20f, 25f, 25f, 15f, 15f };

        private static readonly int[] ModifierIds = { 5, 6, 7, 8, 9, 11, 12, 13, 14, 15 };
        private static readonly float[] ModifierWeights = { 12f, 10f, 12f, 10f, 10f, 8f, 12f, 10f, 6f, 5f };

        private static readonly int[] ModifierCounts = { 2, 3, 4, 5 };
        private static readonly float[] ModifierCountWeights = { 35f, 30f, 20f, 15f };

        public static bool IsKenoses(Faction faction)
        {
            return faction != null && faction.def != null && faction.def.defName == KenosesConstants.FactionDefName;
        }

        public static bool IsHeavyModifier(int id)
        {
            return id == KenosesConstants.ModRocket || id == KenosesConstants.ModMotorized
                || id == KenosesConstants.ModArmored || id == KenosesConstants.ModMissileStrike;
        }

        public static bool IsNight(Map map)
        {
            int hour = GenLocalDate.HourOfDay(map);
            return hour >= 21 || hour < 5;
        }

        public static bool TryGetPlan(IncidentParms parms, out KenosesRaidPlan plan)
        {
            plan = null;
            return parms != null && Plans.TryGetValue(parms, out plan);
        }

        /// <summary>
        /// #12 makes the raid happen at night, and boosts the chance of #8 and #9 by 1.5x.
        /// Heavy modifiers become more likely as raid points grow.
        /// </summary>
        private static float WeightOfModifier(int id, bool nightInSubset, float points)
        {
            float w = 0f;
            for (int i = 0; i < ModifierIds.Length; i++)
            {
                if (ModifierIds[i] == id)
                {
                    w = ModifierWeights[i];
                    break;
                }
            }
            if (IsHeavyModifier(id))
            {
                // 1x at 0 points, ~1.8x at 800, capped at 3.5x.
                w *= 1f + Mathf.Clamp(points / 1000f, 0f, 2.5f);
            }
            if (nightInSubset && (id == KenosesConstants.ModSapper || id == KenosesConstants.ModMarksman))
            {
                w *= 1.5f;
            }
            return w;
        }

        private static bool ModifierEligible(int id, float points, Map map, Faction faction, KenosesWorldComp worldComp)
        {
            switch (id)
            {
                case KenosesConstants.ModArmored:
                    return points >= KenosesConstants.ArmoredRaidMinPoints;
                case KenosesConstants.ModMissileStrike:
                    return worldComp != null && worldComp.HasMissileSilo(faction) && worldComp.CanStrike(map);
                default:
                    return true;
            }
        }

        private static float PickWeight(int id, float baseWeight, float points, bool modifierWeight)
        {
            if (!modifierWeight)
            {
                return baseWeight;
            }
            return WeightOfModifier(id, false, points) * baseWeight;
        }

        private static int PickWeighted(int[] ids, float[] weights, System.Predicate<int> allowed, float points, bool modifierWeight)
        {
            float total = 0f;
            for (int i = 0; i < ids.Length; i++)
            {
                if (allowed != null && !allowed(ids[i]))
                {
                    continue;
                }
                total += PickWeight(ids[i], weights[i], points, modifierWeight);
            }
            if (total <= 0f)
            {
                return -1;
            }
            float roll = Rand.Value * total;
            int last = -1;
            for (int i = 0; i < ids.Length; i++)
            {
                if (allowed != null && !allowed(ids[i]))
                {
                    continue;
                }
                last = ids[i];
                roll -= PickWeight(ids[i], weights[i], points, modifierWeight);
                if (roll <= 0f)
                {
                    return ids[i];
                }
            }
            return last;
        }

        /// <summary>
        /// Order-independent modifier selection: every subset of eligible modifiers of the wanted size
        /// (at most 2 heavy modifiers) is weighted by the product of its modifier weights. The #12 night
        /// bonus applies to #8 and #9 inside the same subset, regardless of roll order.
        /// </summary>
        private static void PickModifierSubset(KenosesRaidPlan plan, int wantedCount, float points, Map map, Faction faction, KenosesWorldComp worldComp)
        {
            List<int> eligible = new List<int>();
            for (int i = 0; i < ModifierIds.Length; i++)
            {
                if (ModifierEligible(ModifierIds[i], points, map, faction, worldComp))
                {
                    eligible.Add(ModifierIds[i]);
                }
            }
            int maxSize = Mathf.Min(wantedCount, eligible.Count);
            for (int size = maxSize; size >= 1; size--)
            {
                int n = eligible.Count;
                int combinations = 1 << n;
                int[] masks = new int[combinations];
                float[] weights = new float[combinations];
                int count = 0;
                float total = 0f;
                for (int mask = 1; mask < combinations; mask++)
                {
                    int bits = 0;
                    for (int b = mask; b != 0; b &= b - 1)
                    {
                        bits++;
                    }
                    if (bits != size)
                    {
                        continue;
                    }
                    bool hasNight = false;
                    int heavy = 0;
                    for (int i = 0; i < n; i++)
                    {
                        if ((mask & (1 << i)) == 0)
                        {
                            continue;
                        }
                        int id = eligible[i];
                        if (id == KenosesConstants.ModNight)
                        {
                            hasNight = true;
                        }
                        if (IsHeavyModifier(id))
                        {
                            heavy++;
                        }
                    }
                    if (heavy > 2)
                    {
                        continue;
                    }
                    float w = 1f;
                    for (int i = 0; i < n; i++)
                    {
                        if ((mask & (1 << i)) != 0)
                        {
                            w *= WeightOfModifier(eligible[i], hasNight, points);
                        }
                    }
                    if (w <= 0f)
                    {
                        continue;
                    }
                    masks[count] = mask;
                    weights[count] = w;
                    total += w;
                    count++;
                }
                if (count == 0 || total <= 0f)
                {
                    continue;
                }
                float roll = Rand.Value * total;
                int chosen = masks[count - 1];
                for (int c = 0; c < count; c++)
                {
                    roll -= weights[c];
                    if (roll <= 0f)
                    {
                        chosen = masks[c];
                        break;
                    }
                }
                plan.modifiers.Clear();
                for (int i = 0; i < n; i++)
                {
                    if ((chosen & (1 << i)) != 0)
                    {
                        plan.AddModifier(eligible[i]);
                    }
                }
                return;
            }
        }

        public static KenosesRaidPlan Create(IncidentParms parms, Map map, Faction faction, KenosesWorldComp worldComp)
        {
            KenosesRaidPlan plan = new KenosesRaidPlan();
            plan.parms = parms;
            plan.originalPoints = parms.points;

            plan.baseId = PickWeighted(BaseIds, BaseWeights, null, plan.originalPoints, false);
            if (plan.baseId <= 0)
            {
                plan.baseId = KenosesConstants.BaseLineAssault;
            }

            int wantedCount = PickWeighted(ModifierCounts, ModifierCountWeights, null, plan.originalPoints, false);
            if (wantedCount <= 0)
            {
                wantedCount = 2;
            }

            PickModifierSubset(plan, wantedCount, plan.originalPoints, map, faction, worldComp);
            FinalizePlan(plan);
            return plan;
        }

        /// <summary>
        /// Applies rule normalization shared by natural rolls and the debug/test menu:
        /// #13 + #14 mutual exclusion (keep #14 as reinforced armor), night and merged-strike flags
        /// and the base kind points factor.
        /// </summary>
        private static void FinalizePlan(KenosesRaidPlan plan)
        {
            // #13 + #14 are mutually exclusive: if both rolled, keep #14 as a reinforced armored raid.
            if (plan.Has(KenosesConstants.ModMotorized) && plan.Has(KenosesConstants.ModArmored))
            {
                plan.modifiers.Remove(KenosesConstants.ModMotorized);
                plan.reinforcedArmor = true;
            }
            plan.wantsNight = plan.Has(KenosesConstants.ModNight);
            plan.mergedStrike = plan.Has(KenosesConstants.ModRocket) && plan.Has(KenosesConstants.ModMissileStrike);

            switch (plan.baseId)
            {
                case KenosesConstants.BaseProbe:
                    plan.pointsFactor = 0.65f;
                    break;
                case KenosesConstants.BaseMobilization:
                    plan.pointsFactor = 1.12f;
                    break;
                case KenosesConstants.BaseMgBarrage:
                    plan.pointsFactor = 0.95f;
                    break;
                default:
                    plan.pointsFactor = 1f;
                    break;
            }
        }

        public static bool IsKnownBase(int id)
        {
            return BaseIdsContains(id);
        }

        private static bool BaseIdsContains(int id)
        {
            for (int i = 0; i < BaseIds.Length; i++)
            {
                if (BaseIds[i] == id)
                {
                    return true;
                }
            }
            return false;
        }

        public static bool IsKnownModifier(int id)
        {
            for (int i = 0; i < ModifierIds.Length; i++)
            {
                if (ModifierIds[i] == id)
                {
                    return true;
                }
            }
            return false;
        }

        public static float BaseWeightOf(int id)
        {
            for (int i = 0; i < BaseIds.Length; i++)
            {
                if (BaseIds[i] == id)
                {
                    return BaseWeights[i];
                }
            }
            return 0f;
        }

        public static float ModifierWeightOf(int id)
        {
            for (int i = 0; i < ModifierIds.Length; i++)
            {
                if (ModifierIds[i] == id)
                {
                    return ModifierWeights[i];
                }
            }
            return 0f;
        }

        /// <summary>
        /// Debug/test menu: builds a plan from explicitly chosen base kind and modifiers using the
        /// same normalization as a natural roll. Does not touch IncidentParms.
        /// </summary>
        public static KenosesRaidPlan BuildForcedPlan(int baseId, IEnumerable<int> modifierIds, float points, bool allowNightDeferral)
        {
            KenosesRaidPlan plan = new KenosesRaidPlan();
            plan.originalPoints = Mathf.Max(1f, points);
            plan.baseId = IsKnownBase(baseId) ? baseId : KenosesConstants.BaseLineAssault;
            if (modifierIds != null)
            {
                List<int> chosen = new List<int>();
                foreach (int id in modifierIds)
                {
                    if (IsKnownModifier(id) && !chosen.Contains(id))
                    {
                        chosen.Add(id);
                    }
                }
                chosen.Sort();
                for (int i = 0; i < chosen.Count; i++)
                {
                    plan.AddModifier(chosen[i]);
                }
            }
            FinalizePlan(plan);
            if (!allowNightDeferral)
            {
                // Keep modifier #12 in the plan (squads etc.), but do not wait for nightfall.
                plan.wantsNight = false;
            }
            return plan;
        }

        /// <summary>
        /// Debug/test menu: launches an enemy raid of the Kenoses faction against targetMap with the
        /// chosen base kind and modifiers. Returns false with a machine-readable reason code in error:
        /// NO_MAP, NO_FACTION, INELIGIBLE_ARMORED, INELIGIBLE_STRIKE, EXCEPTION.
        /// When deferredToNight is true the raid was queued in KenosesWorldComp and will run at night.
        /// </summary>
        public static bool TryLaunchDebugRaid(Map targetMap, int baseId, IEnumerable<int> modifierIds, float points, bool forceIneligible, bool allowNightDeferral, out string error, out bool deferredToNight)
        {
            error = null;
            deferredToNight = false;
            if (targetMap == null)
            {
                error = "NO_MAP";
                return false;
            }
            Faction faction = KenosesWorldUtility.KenosesFaction;
            if (faction == null)
            {
                error = "NO_FACTION";
                return false;
            }
            List<int> mods = new List<int>();
            if (modifierIds != null)
            {
                foreach (int id in modifierIds)
                {
                    if (IsKnownModifier(id) && !mods.Contains(id))
                    {
                        mods.Add(id);
                    }
                }
            }
            KenosesWorldComp comp = Find.World != null ? Find.World.GetComponent<KenosesWorldComp>() : null;
            if (!forceIneligible)
            {
                if (mods.Contains(KenosesConstants.ModArmored) && points < KenosesConstants.ArmoredRaidMinPoints)
                {
                    error = "INELIGIBLE_ARMORED";
                    return false;
                }
                if (mods.Contains(KenosesConstants.ModMissileStrike))
                {
                    if (comp == null || !comp.HasMissileSilo(faction) || !comp.CanStrike(targetMap))
                    {
                        error = "INELIGIBLE_STRIKE";
                        return false;
                    }
                }
            }
            try
            {
                // A raid launched for another faction would not get the Kenoses plan, so make sure
                // the faction is hostile to the player (forced flag bypasses relation checks only partially).
                if (!faction.HostileTo(Faction.OfPlayer))
                {
                    faction.SetRelationDirect(Faction.OfPlayer, FactionRelationKind.Hostile, false);
                }

                IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, targetMap);
                parms.target = targetMap;
                parms.faction = faction;
                parms.forced = true;
                parms.points = Mathf.Max(1f, points);
                parms.raidStrategy = null;
                parms.raidArrivalMode = null;
                parms.raidNeverFleeIndividual = true;
                parms.spawnCenter = IntVec3.Invalid;

                KenosesRaidPlan plan = BuildForcedPlan(baseId, mods, points, allowNightDeferral);
                plan.parms = parms;
                return LaunchDebugPlan(targetMap, faction, comp, parms, plan, out error, out deferredToNight);
            }
            catch (System.Exception ex)
            {
                error = "EXCEPTION";
                Log.Error("[Kenoses] Debug raid launch failed: " + ex);
                return false;
            }
        }

        /// <summary>
        /// Debug/test menu: rolls a plan by the natural rules (base weights, modifier count/weights,
        /// heavy cap, eligibility, #13/#14 rule) and launches it against targetMap.
        /// </summary>
        public static bool TryLaunchRandomRaid(Map targetMap, float points, out string error, out bool deferredToNight)
        {
            return TryLaunchRandomRaid(targetMap, points, true, out error, out deferredToNight);
        }

        public static bool TryLaunchRandomRaid(Map targetMap, float points, bool allowNightDeferral, out string error, out bool deferredToNight)
        {
            error = null;
            deferredToNight = false;
            if (targetMap == null)
            {
                error = "NO_MAP";
                return false;
            }
            Faction faction = KenosesWorldUtility.KenosesFaction;
            if (faction == null)
            {
                error = "NO_FACTION";
                return false;
            }
            KenosesWorldComp comp = Find.World != null ? Find.World.GetComponent<KenosesWorldComp>() : null;
            try
            {
                if (!faction.HostileTo(Faction.OfPlayer))
                {
                    faction.SetRelationDirect(Faction.OfPlayer, FactionRelationKind.Hostile, false);
                }
                IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, targetMap);
                parms.target = targetMap;
                parms.faction = faction;
                parms.forced = true;
                parms.points = Mathf.Max(1f, points);
                parms.raidStrategy = null;
                parms.raidArrivalMode = null;
                parms.raidNeverFleeIndividual = true;
                parms.spawnCenter = IntVec3.Invalid;

                KenosesRaidPlan plan = Create(parms, targetMap, faction, comp);
                if (!allowNightDeferral)
                {
                    plan.wantsNight = false;
                }
                plan.parms = parms;
                return LaunchDebugPlan(targetMap, faction, comp, parms, plan, out error, out deferredToNight);
            }
            catch (System.Exception ex)
            {
                error = "EXCEPTION";
                Log.Error("[Kenoses] Debug random raid launch failed: " + ex);
                return false;
            }
        }

        private static bool LaunchDebugPlan(Map targetMap, Faction faction, KenosesWorldComp comp, IncidentParms parms, KenosesRaidPlan plan, out string error, out bool deferredToNight)
        {
            error = null;
            deferredToNight = false;
            // Same points adjustment the ResolveRaidStrategy prefix applies to a freshly created plan.
            plan.originalPoints = parms.points;
            parms.points = Mathf.Max(1f, parms.points * plan.pointsFactor);
            plan.parms = parms;
            plan.extrasApplied = false;
            plan.deferredToNight = false;
            Plans.Remove(parms);
            Plans.Add(parms, plan);

            if (plan.wantsNight && !IsNight(targetMap) && comp != null)
            {
                plan.deferredToNight = true;
                comp.EnqueueDeferredRaid(parms, plan);
                deferredToNight = true;
                return true;
            }
            IncidentDef raidDef = IncidentDefOf.RaidEnemy;
            if (raidDef == null || raidDef.Worker == null)
            {
                error = "NO_INCIDENT";
                return false;
            }
            raidDef.Worker.TryExecute(parms);
            return true;
        }

        public static RaidStrategyDef PickStrategy(KenosesRaidPlan plan, IncidentParms parms, PawnGroupKindDef groupKind)
        {
            if (plan.Has(KenosesConstants.ModSapper))
            {
                RaidStrategyDef sappers = DefDatabase<RaidStrategyDef>.GetNamedSilentFail("ImmediateAttackSappers");
                if (sappers != null && StrategyUsable(sappers, parms, groupKind))
                {
                    return sappers;
                }
            }
            if (plan.baseId == KenosesConstants.BaseProbe)
            {
                RaidStrategyDef smart = DefDatabase<RaidStrategyDef>.GetNamedSilentFail("ImmediateAttackSmart");
                if (smart != null && StrategyUsable(smart, parms, groupKind))
                {
                    return smart;
                }
            }
            return RaidStrategyDefOf.ImmediateAttack;
        }

        private static bool StrategyUsable(RaidStrategyDef def, IncidentParms parms, PawnGroupKindDef groupKind)
        {
            try
            {
                if (def.Worker == null || !def.Worker.CanUseWith(parms, groupKind))
                {
                    return false;
                }
                // A preset arrival mode (quest/incident) is not validated by vanilla, so make sure
                // the chosen strategy actually supports it (e.g. sappers cannot CenterDrop).
                if (parms != null && parms.raidArrivalMode != null
                    && (def.arriveModes == null || !def.arriveModes.Contains(parms.raidArrivalMode)))
                {
                    return false;
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Extra specialised squads added on top of the regular raid force.
        /// Counts scale mildly with raid points.
        /// </summary>
        public static void BuildExtraSquads(KenosesRaidPlan plan, float points, List<KeyValuePair<PawnKindDef, int>> result, out int fallbackVehicleVehicles)
        {
            fallbackVehicleVehicles = 0;
            switch (plan.baseId)
            {
                case KenosesConstants.BaseMobilization:
                    Add(result, "KN_Conscript", Scale(4, points));
                    break;
                case KenosesConstants.BaseLineAssault:
                    Add(result, "KN_Legionary", Scale(3, points));
                    break;
                case KenosesConstants.BaseMgBarrage:
                    Add(result, "KN_Heavy", Scale(3, points));
                    break;
                case KenosesConstants.BaseAssimilation:
                    Add(result, "KN_Assimilator", Scale(4, points));
                    break;
            }

            if (plan.Has(KenosesConstants.ModFlamethrower))
            {
                Add(result, "KN_Flamethrower", Scale(2, points));
            }
            if (plan.Has(KenosesConstants.ModRocket))
            {
                Add(result, "KN_Rocket", Scale(2, points));
            }
            if (plan.Has(KenosesConstants.ModGrenadier))
            {
                Add(result, "KN_Grenadier", Scale(2, points));
            }
            if (plan.Has(KenosesConstants.ModSapper))
            {
                Add(result, "KN_Sapper", Scale(2, points));
            }
            if (plan.Has(KenosesConstants.ModMarksman))
            {
                Add(result, "KN_Marksman", Scale(2, points));
            }
            if (plan.Has(KenosesConstants.ModOfficerGuard))
            {
                Add(result, "KN_Officer", 1);
                Add(result, "KN_Heavy", Scale(2, points));
            }
            if (plan.Has(KenosesConstants.ModMissileStrike))
            {
                // Ground wave supporting the rocket-artillery strike.
                Add(result, "KN_Conscript", Scale(3, points));
            }

            // Vehicle modifiers: if the VRF armored division could not be spawned, fall back to extra infantry.
            bool armoredFallbackNeeded = false;
            if (plan.Has(KenosesConstants.ModArmored) && !plan.vehicleRaidTriggered)
            {
                armoredFallbackNeeded = true;
                fallbackVehicleVehicles += plan.reinforcedArmor ? 3 : 2;
                Add(result, "KN_Heavy", Scale(plan.reinforcedArmor ? 4 : 3, points));
                Add(result, "KN_Legionary", Scale(plan.reinforcedArmor ? 4 : 3, points));
            }
            if (plan.Has(KenosesConstants.ModMotorized) && !plan.vehicleRaidTriggered && !plan.Has(KenosesConstants.ModArmored))
            {
                armoredFallbackNeeded = true;
                fallbackVehicleVehicles += 1;
                Add(result, "KN_Legionary", Scale(4, points));
                Add(result, "KN_Heavy", Scale(2, points));
            }
            if (armoredFallbackNeeded)
            {
                // Counts were already added above; flag tells the caller to try the raw vehicle spawn fallback.
                fallbackVehicleVehicles = Mathf.Max(1, fallbackVehicleVehicles);
            }
        }

        private static int Scale(int baseCount, float points)
        {
            float factor = Mathf.Clamp(points / 500f, 0.6f, 2.2f);
            return Mathf.Clamp(Mathf.RoundToInt(baseCount * factor), 1, 12);
        }

        private static void Add(List<KeyValuePair<PawnKindDef, int>> result, string defName, int count)
        {
            if (count <= 0)
            {
                return;
            }
            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(defName);
            if (kind == null)
            {
                return;
            }
            result.Add(new KeyValuePair<PawnKindDef, int>(kind, count));
        }
    }
}
