using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace Kenoses
{
    public sealed class KenosesRaidPlan
    {
        public IncidentParms parms;
        public List<int> baseIds = new List<int>();
        public List<int> modifiers = new List<int>();
        public List<int> multiplierGrades = new List<int>();
        public List<int> rolledCounts = new List<int>();
        public float originalPoints;
        public float pointsFactor = 1f;
        public bool wantsNight;
        public bool deferredToNight;
        public bool extrasApplied;
        public bool reinforcedArmor; // both #13 and #14 rolled -> #14 kept as reinforced armored raid
        public bool mergedStrike;    // #6 + #15 merged into a single strike
        public bool vehicleRaidTriggered;
        public bool strikeDone;
        public bool barrageStarted;
        public bool barragePhasePending;
        public bool assaultPhase;
        public RaidStrategyDef strategy;
        // Preset arrival mode (quest/incident) stashed while a night raid (#12) waits for nightfall.
        public PawnsArrivalModeDef deferredArrivalMode;

        public int baseId
        {
            get { return baseIds.Count > 0 ? baseIds[0] : KenosesConstants.BaseLineAssault; }
        }

        public int GetMultiplierGrade(int cat)
        {
            if (multiplierGrades == null || cat < 0 || cat >= multiplierGrades.Count)
            {
                return -1;
            }
            return multiplierGrades[cat];
        }

        public bool HasBase(int id)
        {
            return baseIds != null && baseIds.Contains(id);
        }

        public void AddBase(int id)
        {
            if (!baseIds.Contains(id))
            {
                baseIds.Add(id);
            }
        }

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
            return "KenosesRaid(bases=[" + string.Join(",", baseIds.ConvertAll(b => b.ToString()).ToArray())
                + "], mods=[" + string.Join(",", modifiers.ConvertAll(m => m.ToString()).ToArray())
                + "], night=" + wantsNight + ", pts=" + originalPoints.ToString("F0") + ")";
        }
    }

    public static class KenosesRaids
    {
        public static readonly ConditionalWeakTable<IncidentParms, KenosesRaidPlan> Plans = new ConditionalWeakTable<IncidentParms, KenosesRaidPlan>();

        private static readonly int[] BaseIds = { 1, 2, 3, 4, 10, 16, 17, 18, 19, 20, 21 };
        private static readonly float[] BaseWeights = { 18f, 22f, 20f, 13f, 12f, 8f, 7f, 7f, 14f, 9f, 8f };

        private static readonly int[] ModifierIds = { 5, 6, 7, 8, 9, 11, 12, 13, 14, 15, 24, 25, 26, 27, 28, 29, 30 };
        // Heavy modifiers are rarer than light ones (and their weight still grows a bit with raid points).
        // #15 (missile-artillery strike) is super rare: weight 0.2 out of ~140 total.
        private static readonly float[] ModifierWeights = { 12f, 8f, 12f, 11f, 11f, 8f, 12f, 8f, 4f, 0.2f, 5f, 5f, 5f, 4f, 5f, 6f, 5f };

        private static readonly int[] ModifierCounts = { 2, 3, 4, 5 };
        private static readonly float[] ModifierCountWeights = { 35f, 30f, 20f, 15f };

        public static readonly int[] AllBaseIds = BaseIds;
        public static readonly int[] AllModifierIds = ModifierIds;

        public static bool IsKenoses(Faction faction)
        {
            return faction != null && faction.def != null && faction.def.defName == KenosesConstants.FactionDefName;
        }

        public static bool IsHeavyModifier(int id)
        {
            return id == KenosesConstants.ModRocket || id == KenosesConstants.ModMotorized
                || id == KenosesConstants.ModArmored || id == KenosesConstants.ModMissileStrike
                || id == KenosesConstants.ModDesant || id == KenosesConstants.ModRocketSalvo;
        }

        public static bool IsHeavyBase(int id)
        {
            return id == KenosesConstants.BaseArtillery || id == KenosesConstants.BaseHelicopters || id == KenosesConstants.BaseTanks;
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

        /// <summary>Barrage-first modifiers and the artillery base open with a bombardment before the assault.</summary>
        public static bool NeedsBarrageFirst(KenosesRaidPlan plan)
        {
            if (plan == null)
            {
                return false;
            }
            return plan.Has(KenosesConstants.ModRocket) || plan.Has(KenosesConstants.ModMissileStrike)
                || plan.Has(KenosesConstants.ModRocketSalvo) || plan.HasBase(KenosesConstants.BaseArtillery);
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
                case KenosesConstants.ModEMP:
                    // EMP raid only exists when the player actually has mechanoids/robots on the map.
                    return KenosesRobots.PlayerHasRobots(map);
                case KenosesConstants.ModRPG:
                    return points >= 300f;
                default:
                    return true;
            }
        }

        private static bool BaseEligible(int id, float points, Map map, Faction faction, KenosesWorldComp worldComp)
        {
            if (id == KenosesConstants.BaseTanks)
            {
                return points >= KenosesConstants.ArmoredRaidMinPoints;
            }
            return true;
        }

        private static float BaseWeightOfInternal(int id)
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

        private static int PickWeightedBase(HashSet<int> exclude, float points, Map map, Faction faction, KenosesWorldComp worldComp, bool respectHeavyLimit, KenosesRaidPlan plan)
        {
            float total = 0f;
            int heavyCount = 0;
            if (respectHeavyLimit && plan != null)
            {
                for (int i = 0; i < plan.baseIds.Count; i++)
                {
                    if (IsHeavyBase(plan.baseIds[i]))
                    {
                        heavyCount++;
                    }
                }
            }
            for (int i = 0; i < BaseIds.Length; i++)
            {
                int id = BaseIds[i];
                if (exclude != null && exclude.Contains(id))
                {
                    continue;
                }
                if (!BaseEligible(id, points, map, faction, worldComp))
                {
                    continue;
                }
                if (respectHeavyLimit && heavyCount >= 2 && IsHeavyBase(id))
                {
                    continue;
                }
                total += BaseWeights[i];
            }
            if (total <= 0f)
            {
                return -1;
            }
            float roll = Rand.Value * total;
            int last = -1;
            for (int i = 0; i < BaseIds.Length; i++)
            {
                int id = BaseIds[i];
                if (exclude != null && exclude.Contains(id))
                {
                    continue;
                }
                if (!BaseEligible(id, points, map, faction, worldComp))
                {
                    continue;
                }
                if (respectHeavyLimit && heavyCount >= 2 && IsHeavyBase(id))
                {
                    continue;
                }
                last = id;
                roll -= BaseWeights[i];
                if (roll <= 0f)
                {
                    return id;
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
            if (eligible.Count == 0 || wantedCount <= 0)
            {
                return;
            }
            plan.modifiers.Clear();
            List<int> remaining = new List<int>(eligible);
            int heavy = 0;
            bool hasNight = false;
            int size = Mathf.Min(wantedCount, remaining.Count);
            for (int pick = 0; pick < size; pick++)
            {
                float total = 0f;
                for (int i = 0; i < remaining.Count; i++)
                {
                    int id = remaining[i];
                    if (heavy >= 2 && IsHeavyModifier(id))
                    {
                        continue;
                    }
                    float w = WeightOfModifier(id, hasNight, points);
                    if (w > 0f)
                    {
                        total += w;
                    }
                }
                if (total <= 0f)
                {
                    break;
                }
                float roll = Rand.Value * total;
                int chosen = -1;
                for (int i = 0; i < remaining.Count; i++)
                {
                    int id = remaining[i];
                    if (heavy >= 2 && IsHeavyModifier(id))
                    {
                        continue;
                    }
                    float w = WeightOfModifier(id, hasNight, points);
                    if (w <= 0f)
                    {
                        continue;
                    }
                    chosen = id;
                    roll -= w;
                    if (roll <= 0f)
                    {
                        break;
                    }
                }
                if (chosen < 0)
                {
                    break;
                }
                remaining.Remove(chosen);
                plan.AddModifier(chosen);
                if (chosen == KenosesConstants.ModNight)
                {
                    hasNight = true;
                }
                if (IsHeavyModifier(chosen))
                {
                    heavy++;
                }
            }
        }

        public static KenosesRaidPlan Create(IncidentParms parms, Map map, Faction faction, KenosesWorldComp worldComp)
        {
            KenosesRaidPlan plan = new KenosesRaidPlan();
            plan.parms = parms;
            plan.originalPoints = parms.points;

            int primary = PickWeightedBase(null, plan.originalPoints, map, faction, worldComp, false, null);
            if (primary <= 0)
            {
                primary = KenosesConstants.BaseLineAssault;
            }
            plan.AddBase(primary);

            // Sometimes two (rarely three) base raid kinds attack together.
            if (plan.originalPoints >= 500f)
            {
                float chance = Mathf.Clamp(0.12f + (plan.originalPoints - 400f) / 4000f, 0.05f, 0.35f);
                if (Rand.Chance(chance))
                {
                    int extraCount = plan.originalPoints >= 1500f && Rand.Chance(0.25f) ? 2 : 1;
                    HashSet<int> exclude = new HashSet<int>(plan.baseIds);
                    for (int k = 0; k < extraCount; k++)
                    {
                        int extra = PickWeightedBase(exclude, plan.originalPoints, map, faction, worldComp, true, plan);
                        if (extra <= 0)
                        {
                            break;
                        }
                        plan.AddBase(extra);
                        exclude.Add(extra);
                    }
                }
            }

            int wantedCount = PickWeightedCount(ModifierCounts, ModifierCountWeights);
            if (wantedCount <= 0)
            {
                wantedCount = 2;
            }

            PickModifierSubset(plan, wantedCount, plan.originalPoints, map, faction, worldComp);
            plan.multiplierGrades = KenosesMultipliers.ResolveChoices(null);
            FinalizePlan(plan);
            return plan;
        }

        private static int PickWeightedCount(int[] ids, float[] weights)
        {
            float total = 0f;
            for (int i = 0; i < weights.Length; i++)
            {
                total += weights[i];
            }
            if (total <= 0f)
            {
                return -1;
            }
            float roll = Rand.Value * total;
            for (int i = 0; i < ids.Length; i++)
            {
                roll -= weights[i];
                if (roll <= 0f)
                {
                    return ids[i];
                }
            }
            return ids[ids.Length - 1];
        }

        /// <summary>
        /// Applies rule normalization shared by natural rolls and the debug/test menu:
        /// #13 + #14 mutual exclusion (keep #14 as reinforced armor), night and merged-strike flags
        /// and the base kind points factor.
        /// </summary>
        public static void FinalizePlan(KenosesRaidPlan plan)
        {
            // #13 + #14 are mutually exclusive: if both rolled, keep #14 as a reinforced armored raid.
            if (plan.Has(KenosesConstants.ModMotorized) && plan.Has(KenosesConstants.ModArmored))
            {
                plan.modifiers.Remove(KenosesConstants.ModMotorized);
                plan.reinforcedArmor = true;
            }
            plan.wantsNight = plan.Has(KenosesConstants.ModNight);
            plan.mergedStrike = (plan.Has(KenosesConstants.ModRocket) && plan.Has(KenosesConstants.ModMissileStrike))
                || (plan.Has(KenosesConstants.ModRocket) && plan.Has(KenosesConstants.ModRocketSalvo))
                || (plan.Has(KenosesConstants.ModMissileStrike) && plan.Has(KenosesConstants.ModRocketSalvo));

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
                case KenosesConstants.BaseTanks:
                    plan.pointsFactor = 1.12f;
                    break;
                case KenosesConstants.BaseTyapLyap:
                    plan.pointsFactor = 0.82f;
                    break;
                case KenosesConstants.BaseArtillery:
                    plan.pointsFactor = 1.05f;
                    break;
                case KenosesConstants.BaseHobo:
                    plan.pointsFactor = 0.65f;
                    break;
                default:
                    plan.pointsFactor = 1f;
                    break;
            }
            if (plan.baseIds.Count > 1)
            {
                plan.pointsFactor *= 1f + 0.1f * (plan.baseIds.Count - 1);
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
            return BaseWeightOfInternal(id);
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
        /// Debug/test menu: builds a plan from explicitly chosen base kinds, modifiers and multipliers using the
        /// same normalization as a natural roll. Does not touch IncidentParms.
        /// multiplierChoices: -1 = Auto, otherwise 0-based grade index.
        /// </summary>
        public static KenosesRaidPlan BuildForcedPlan(IEnumerable<int> baseIds, IEnumerable<int> modifierIds, List<int> multiplierChoices, float points, bool allowNightDeferral)
        {
            KenosesRaidPlan plan = new KenosesRaidPlan();
            plan.originalPoints = Mathf.Max(1f, points);
            if (baseIds != null)
            {
                foreach (int id in baseIds)
                {
                    if (IsKnownBase(id) && !plan.baseIds.Contains(id))
                    {
                        plan.baseIds.Add(id);
                    }
                }
            }
            if (plan.baseIds.Count == 0)
            {
                plan.baseIds.Add(KenosesConstants.BaseLineAssault);
            }
            plan.baseIds.Sort();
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
            plan.multiplierGrades = KenosesMultipliers.ResolveChoices(multiplierChoices);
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
        /// chosen base kinds, modifiers and multipliers. Returns false with a machine-readable reason code in error:
        /// NO_MAP, NO_FACTION, INELIGIBLE_ARMORED, INELIGIBLE_STRIKE, EXCEPTION.
        /// When deferredToNight is true the raid was queued in KenosesWorldComp and will run later.
        /// </summary>
        public static bool TryLaunchDebugRaid(Map targetMap, List<int> baseIds, IEnumerable<int> modifierIds, List<int> multiplierChoices, float points, bool forceIneligible, bool allowNightDeferral, out string error, out bool deferredToNight)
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
            bool wantsTanks = mods.Contains(KenosesConstants.ModArmored) || (baseIds != null && baseIds.Contains(KenosesConstants.BaseTanks));
            KenosesWorldComp comp = Find.World != null ? Find.World.GetComponent<KenosesWorldComp>() : null;
            if (mods.Contains(KenosesConstants.ModEMP) && !KenosesRobots.PlayerHasRobots(targetMap))
            {
                error = "NO_ROBOTS";
                return false;
            }
            if (!forceIneligible)
            {
                if (wantsTanks && points < KenosesConstants.ArmoredRaidMinPoints)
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
                KenosesWorldUtility.EnsureHostileToPlayer(faction);

                IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, targetMap);
                parms.target = targetMap;
                parms.faction = faction;
                parms.forced = true;
                parms.points = Mathf.Max(1f, points);
                parms.raidStrategy = null;
                parms.raidArrivalMode = null;
                parms.raidNeverFleeIndividual = true;
                parms.spawnCenter = IntVec3.Invalid;

                KenosesRaidPlan plan = BuildForcedPlan(baseIds, mods, multiplierChoices, points, allowNightDeferral);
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
        /// Debug/test menu: rolls a plan by the natural rules (base weights/combinations, modifier count/weights,
        /// heavy cap, eligibility, #13/#14 rule, auto multipliers) and launches it against targetMap.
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
                KenosesWorldUtility.EnsureHostileToPlayer(faction);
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
            plan.assaultPhase = false;
            plan.barrageStarted = false;
            plan.barragePhasePending = false;
            Plans.Remove(parms);
            Plans.Add(parms, plan);

            if (plan.wantsNight && !IsNight(targetMap) && comp != null)
            {
                plan.deferredToNight = true;
                comp.EnqueueDeferredRaid(parms, plan);
                deferredToNight = true;
                return true;
            }
            // Barrage-first plans: bombard now, launch the ground assault when the shells are done.
            if (NeedsBarrageFirst(plan) && comp != null)
            {
                int delay = KenosesRaidExecutor.StartBarragePhase(targetMap, faction, comp, plan);
                plan.barrageStarted = true;
                comp.EnqueueBarrageRaid(parms, plan, GenTicks.TicksAbs + delay);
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
            if (plan.baseId == KenosesConstants.BaseProbe && plan.baseIds.Count == 1)
            {
                RaidStrategyDef smart = DefDatabase<RaidStrategyDef>.GetNamedSilentFail("ImmediateAttackSmart");
                if (smart != null && StrategyUsable(smart, parms, groupKind))
                {
                    return smart;
                }
            }
            return RaidStrategyDefOf.ImmediateAttack;
        }

        public static bool StrategyUsable(RaidStrategyDef def, IncidentParms parms, PawnGroupKindDef groupKind)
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
        /// Counts follow the multiplier grades (auto grades are rolled in the plan).
        /// </summary>
        public static void BuildExtraSquads(KenosesRaidPlan plan, float points, List<KeyValuePair<PawnKindDef, int>> result, out int fallbackVehicleVehicles)
        {
            fallbackVehicleVehicles = 0;
            if (plan.HasBase(KenosesConstants.BaseMobilization))
            {
                Add(result, "KN_Conscript", Scale(4, points));
            }
            if (plan.HasBase(KenosesConstants.BaseLineAssault))
            {
                Add(result, "KN_Legionary", Scale(3, points));
            }
            if (plan.HasBase(KenosesConstants.BaseMgBarrage))
            {
                Add(result, "KN_Heavy", Scale(3, points));
            }
            if (plan.HasBase(KenosesConstants.BaseAssimilation))
            {
                Add(result, "KN_Assimilator", Scale(4, points));
            }
            if (plan.HasBase(KenosesConstants.BaseTyapLyap))
            {
                Add(result, "KN_Conscript", Scale(2, points));
                Add(result, "KN_Legionary", Scale(2, points));
            }
            if (plan.HasBase(KenosesConstants.BaseArtillery))
            {
                Add(result, "KN_Conscript", Scale(2, points));
            }
            if (plan.HasBase(KenosesConstants.BaseHelicopters))
            {
                Add(result, "KN_Legionary", Scale(2, points));
            }
            if (plan.HasBase(KenosesConstants.BaseTanks))
            {
                Add(result, "KN_Legionary", Scale(2, points));
                Add(result, "KN_Heavy", Scale(1, points));
            }
            if (plan.HasBase(KenosesConstants.BaseFoothold))
            {
                // Separate assault group: the garrison of the fortified foothold defends it,
                // while these squads (part of the main raid) storm the colony.
                Add(result, "KN_Legionary", Scale(4, points));
                Add(result, "KN_Heavy", Scale(2, points));
            }

            // Multiplier-driven specialist squads.
            Add(result, "KN_Flamethrower", KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Flamethrowers));
            Add(result, "KN_Grenadier", KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Grenadiers));
            // Snipers (#9) are dropped in pods by KenosesMarksmanDrop, not spawned as a ground squad.
            if (plan.Has(KenosesConstants.ModRPG))
            {
                Add(result, "KN_RPG", KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.RPG));
            }
            if (plan.Has(KenosesConstants.ModRocket) || plan.Has(KenosesConstants.ModRocketSalvo) || plan.Has(KenosesConstants.ModMissileStrike))
            {
                Add(result, "KN_Rocket", KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Rocketmen));
            }
            Add(result, "KN_Melee", KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Melee));
            Add(result, "KN_MegaSoldier", KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Mega));

            if (plan.Has(KenosesConstants.ModSapper))
            {
                Add(result, "KN_Sapper", Scale(2, points));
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
            if (plan.Has(KenosesConstants.ModWater))
            {
                Add(result, "KN_Legionary", Scale(4, points));
                Add(result, "KN_Heavy", Scale(2, points));
            }
            if (plan.Has(KenosesConstants.ModChem))
            {
                Add(result, "KN_ChemTrooper", KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Chemists));
            }
            if (plan.Has(KenosesConstants.ModEMP))
            {
                Add(result, "KN_EMP", KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.EMP));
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

        public static int Scale(int baseCount, float points)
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
