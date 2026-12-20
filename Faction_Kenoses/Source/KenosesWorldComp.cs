using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Kenoses
{
    /// <summary>
    /// Deferred night raid: keeps the IncidentParms and the generated plan so that after a
    /// save/load the plan can be restored into the ConditionalWeakTable before re-executing.
    /// </summary>
    public class KenosesPendingRaid : IExposable
    {
        public IncidentParms parms;
        public KenosesRaidPlan plan;
        // 0 = waiting for nightfall (#12), 1 = waiting for the opening bombardment to finish.
        public int mode;
        public int triggerTick;

        public void ExposeData()
        {
            Scribe_Deep.Look(ref parms, "parms");
            if (Scribe.mode == LoadSaveMode.Saving && plan == null)
            {
                plan = new KenosesRaidPlan();
            }
            if (Scribe.mode != LoadSaveMode.Saving && plan == null)
            {
                plan = new KenosesRaidPlan();
            }
            Scribe_Values.Look(ref mode, "mode", 0);
            Scribe_Values.Look(ref triggerTick, "triggerTick", 0);
            Scribe_Values.Look(ref plan.originalPoints, "originalPoints", 0f);
            Scribe_Collections.Look(ref plan.rolledCounts, "rolledCounts", LookMode.Value);
            if (plan.rolledCounts == null)
            {
                plan.rolledCounts = new List<int>();
            }
            Scribe_Values.Look(ref plan.pointsFactor, "pointsFactor", 1f);
            Scribe_Values.Look(ref plan.reinforcedArmor, "reinforcedArmor", false);
            Scribe_Values.Look(ref plan.mergedStrike, "mergedStrike", false);
            Scribe_Values.Look(ref plan.assaultPhase, "assaultPhase", false);
            Scribe_Values.Look(ref plan.barrageStarted, "barrageStarted", false);
            Scribe_Collections.Look(ref plan.baseIds, "baseIds", LookMode.Value);
            if (plan.baseIds == null)
            {
                plan.baseIds = new List<int>();
            }
            if (plan.baseIds.Count == 0)
            {
                plan.baseIds.Add(KenosesConstants.BaseLineAssault);
            }
            Scribe_Collections.Look(ref plan.multiplierGrades, "multiplierGrades", LookMode.Value);
            if (plan.multiplierGrades == null)
            {
                plan.multiplierGrades = new List<int>();
            }
            Scribe_Collections.Look(ref plan.modifiers, "modifiers", LookMode.Value);
            if (plan.modifiers == null)
            {
                plan.modifiers = new List<int>();
            }
            string strategyName = plan.strategy != null ? plan.strategy.defName : null;
            Scribe_Values.Look(ref strategyName, "strategy", null);
            Scribe_Defs.Look(ref plan.deferredArrivalMode, "deferredArrivalMode");
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                plan.strategy = strategyName.NullOrEmpty() ? null : DefDatabase<RaidStrategyDef>.GetNamedSilentFail(strategyName);
                plan.wantsNight = plan.Has(KenosesConstants.ModNight);
                plan.deferredToNight = false;
                plan.extrasApplied = false;
                plan.strikeDone = plan.assaultPhase;
                plan.barragePhasePending = false;
            }
        }

        public KenosesRaidPlan ToPlan()
        {
            if (plan == null)
            {
                plan = new KenosesRaidPlan();
            }
            plan.wantsNight = plan.Has(KenosesConstants.ModNight);
            plan.deferredToNight = false;
            plan.extrasApplied = false;
            plan.strikeDone = plan.assaultPhase;
            plan.barragePhasePending = false;
            return plan;
        }
    }

    /// <summary>
    /// Delayed ancient urban ruin spawn: queued when a Kenoses city/province is founded and
    /// spawned after a 12-36 in-game hour delay.
    /// </summary>
    public class KenosesPendingRuin : IExposable
    {
        public int settlementId;
        public SettlementTier tier;
        public int ticksLeft;

        public void ExposeData()
        {
            Scribe_Values.Look(ref settlementId, "settlementId", 0);
            Scribe_Values.Look(ref tier, "tier", SettlementTier.None);
            Scribe_Values.Look(ref ticksLeft, "ticksLeft", 0);
        }
    }

    public class KenosesWorldComp : WorldComponent
    {
        private sealed class PendingStrike
        {
            public Map map;
            public int shellsLeft;
            public int nextTick;
            public int intervalTicks;
            public float radius;
            public int damage;
        }

        private int nextCapitalTick;
        private int nextExpansionTick;
        private bool expansionTimersArmed;
        private bool siloEstablished;
        // Rooms (Yellow Rooms) layer: expansion starts 4-6 in-game hours after the game begins.
        private int roomsExpansionStartTick;
        private bool roomsExpansionStarted;
        private Dictionary<int, int> nextCityTick = new Dictionary<int, int>();
        private Dictionary<int, int> nextProvinceTick = new Dictionary<int, int>();
        private Dictionary<int, int> nextOutpostTick = new Dictionary<int, int>();
        private Dictionary<int, int> strikeReadyTick = new Dictionary<int, int>();
        private List<KenosesPendingRaid> pendingRaids = new List<KenosesPendingRaid>();
        private List<KenosesPendingRuin> pendingRuins = new List<KenosesPendingRuin>();
        // Map uniqueID -> absolute tick until which ToxRain is kept active (#27 chem raid weather).
        private Dictionary<int, int> toxWeatherUntil = new Dictionary<int, int>();
        // Map uniqueID -> absolute tick until which flamethrowers of modifier #5 torch vegetation.
        private Dictionary<int, int> arsonUntil = new Dictionary<int, int>();

        private sealed class PendingHazard
        {
            public Map map;
            public string projectileDef;
            public int shellsLeft;
            public int nextTick;
            public int intervalTicks;
            public bool tox;
        }

        private readonly List<PendingStrike> pendingStrikes = new List<PendingStrike>();
        private readonly List<PendingHazard> pendingHazards = new List<PendingHazard>();
        public List<KenosesShamanState> ShamanStates = new List<KenosesShamanState>();
        public int NextShamanAutoTick = 0;
        private readonly List<Settlement> capitalsBuf = new List<Settlement>();
        private readonly List<Settlement> citiesBuf = new List<Settlement>();
        private readonly Dictionary<int, int> cityCountBuf = new Dictionary<int, int>();
        private readonly Dictionary<int, int> provinceCountBuf = new Dictionary<int, int>();
        private readonly Dictionary<int, int> outpostCountBuf = new Dictionary<int, int>();

        public KenosesWorldComp(World world) : base(world)
        {
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref nextCapitalTick, "knNextCapitalTick", 0);
            Scribe_Values.Look(ref nextExpansionTick, "knNextExpansionTick", 0);
            Scribe_Values.Look(ref expansionTimersArmed, "knExpansionTimersArmed", false);
            Scribe_Values.Look(ref siloEstablished, "knSiloEstablished", false);
            Scribe_Values.Look(ref roomsExpansionStartTick, "knRoomsExpansionStartTick", 0);
            Scribe_Values.Look(ref roomsExpansionStarted, "knRoomsExpansionStarted", false);
            Scribe_Collections.Look(ref nextCityTick, "knNextCityTick", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref nextProvinceTick, "knNextProvinceTick", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref nextOutpostTick, "knNextOutpostTick", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref strikeReadyTick, "knStrikeReadyTick", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref pendingRaids, "knPendingRaids", LookMode.Deep);
            Scribe_Collections.Look(ref pendingRuins, "knPendingRuins", LookMode.Deep);
            if (pendingRuins == null)
            {
                pendingRuins = new List<KenosesPendingRuin>();
            }
            Scribe_Collections.Look(ref toxWeatherUntil, "knToxWeatherUntil", LookMode.Value, LookMode.Value);
            if (toxWeatherUntil == null)
            {
                toxWeatherUntil = new Dictionary<int, int>();
            }
            Scribe_Collections.Look(ref arsonUntil, "knArsonUntil", LookMode.Value, LookMode.Value);
            if (arsonUntil == null)
            {
                arsonUntil = new Dictionary<int, int>();
            }
            if (nextCityTick == null)
            {
                nextCityTick = new Dictionary<int, int>();
            }
            if (nextProvinceTick == null)
            {
                nextProvinceTick = new Dictionary<int, int>();
            }
            if (nextOutpostTick == null)
            {
                nextOutpostTick = new Dictionary<int, int>();
            }
            if (strikeReadyTick == null)
            {
                strikeReadyTick = new Dictionary<int, int>();
            }
            if (pendingRaids == null)
            {
                pendingRaids = new List<KenosesPendingRaid>();
            }
        
            Scribe_Collections.Look(ref ShamanStates, "knShamanStates", LookMode.Deep);
            if (ShamanStates == null)
            {
                ShamanStates = new List<KenosesShamanState>();
            }
            Scribe_Values.Look(ref NextShamanAutoTick, "knNextShamanAutoTick", 0);
}

        public override void FinalizeInit(bool fromLoad)
        {
            base.FinalizeInit(fromLoad);
            // Expansion timers are deliberately NOT initialized here: FinalizeInit also runs at the end of
            // world generation when GenTicks.TicksAbs is still 0 (the tick manager starts only with the map).
            // They are armed from the real game clock on the first WorldComponentTick instead.
            pendingStrikes.Clear();
            pendingHazards.Clear();
        }

        private static int RandomExpansionDelayTicks()
        {
            return Rand.RangeInclusive(KenosesConstants.ExpansionDelayMinTicks, KenosesConstants.ExpansionDelayMaxTicks);
        }

        private static int RandomProvinceDelayTicks()
        {
            return Rand.RangeInclusive(KenosesConstants.ProvinceDelayMinTicks, KenosesConstants.ProvinceDelayMaxTicks);
        }

        private static int RandomOutpostDelayTicks(bool first)
        {
            if (first)
            {
                return Rand.RangeInclusive(KenosesConstants.OutpostFirstDelayMinTicks, KenosesConstants.OutpostFirstDelayMaxTicks);
            }
            return Rand.RangeInclusive(KenosesConstants.OutpostDelayMinTicks, KenosesConstants.OutpostDelayMaxTicks);
        }

        private static int RandomRuinDelayTicks()
        {
            return Rand.RangeInclusive(KenosesConstants.RuinDelayMinTicks, KenosesConstants.RuinDelayMaxTicks);
        }

        /// <summary>Queues a delayed ancient urban ruin spawn for a newly founded city/province.</summary>
        public void QueueRuinSpawn(Settlement settlement, SettlementTier tier)
        {
            if (settlement == null || (tier != SettlementTier.City && tier != SettlementTier.Province))
            {
                return;
            }
            if (pendingRuins == null)
            {
                pendingRuins = new List<KenosesPendingRuin>();
            }
            pendingRuins.Add(new KenosesPendingRuin
            {
                settlementId = settlement.ID,
                tier = tier,
                ticksLeft = RandomRuinDelayTicks()
            });
        }

        private void ProcessPendingRuins()
        {
            if (pendingRuins == null || pendingRuins.Count == 0)
            {
                return;
            }
            List<WorldObject> all = Find.WorldObjects.AllWorldObjects;
            for (int i = pendingRuins.Count - 1; i >= 0; i--)
            {
                KenosesPendingRuin pending = pendingRuins[i];
                if (pending == null)
                {
                    pendingRuins.RemoveAt(i);
                    continue;
                }
                pending.ticksLeft -= KenosesConstants.ExpansionTickInterval;
                if (pending.ticksLeft > 0)
                {
                    continue;
                }
                pendingRuins.RemoveAt(i);
                Settlement settlement = null;
                for (int j = 0; j < all.Count; j++)
                {
                    Settlement s = all[j] as Settlement;
                    if (s != null && s.ID == pending.settlementId)
                    {
                        settlement = s;
                        break;
                    }
                }
                if (settlement == null || settlement.Faction != KenosesWorldUtility.KenosesFaction)
                {
                    continue;
                }
                try
                {
                    KenosesWorldUtility.TrySpawnRuinsAround(settlement, pending.tier);
                }
                catch (Exception ex)
                {
                    Log.WarningOnce("[Kenoses] Delayed ruin spawn failed: " + ex.Message, 0x4B4E5255);
                }
            }
        }

        private void ArmExpansionTimersIfNeeded(int now)
        {
            if (expansionTimersArmed || now <= 0 || Current.ProgramState != ProgramState.Playing)
            {
                return;
            }
            expansionTimersArmed = true;
            nextExpansionTick = now;
            nextCapitalTick = now + KenosesConstants.CapitalIntervalTicks;
            nextCityTick.Clear();
            nextProvinceTick.Clear();
            nextOutpostTick.Clear();
            if (!roomsExpansionStarted)
            {
                // 4-6 in-game hours after the real game start (not after world generation tick 0).
                roomsExpansionStartTick = now + Rand.RangeInclusive(
                    KenosesConstants.RoomsExpansionDelayMinTicks,
                    KenosesConstants.RoomsExpansionDelayMaxTicks);
            }
        }

        public override void WorldComponentTick()
        {
            try
            {
                if (Find.TickManager == null || Find.WorldObjects == null)
                {
                    return;
                }
                int now = GenTicks.TicksAbs;
                ArmExpansionTimersIfNeeded(now);
                if (!expansionTimersArmed)
                {
                    // Never expand before the real game has started (worldgen / loading).
                    return;
                }
                KenosesWorldUtility.EnsureHostileToPlayer(KenosesWorldUtility.KenosesFaction);
                if (pendingRaids.Count > 0)
                {
                    ProcessPendingRaids(now);
                }
                if (pendingStrikes.Count > 0)
                {
                    ProcessStrikes(now);
                }
                if (pendingHazards.Count > 0)
                {
                    ProcessHazards(now);
                }
                if (toxWeatherUntil.Count > 0)
                {
                    ProcessToxWeather(now);
                }
                if (ShamanStates != null && ShamanStates.Count > 0)
                {
                    KenosesShamanEvents.TickShaman(this, now);
                }
                if (now < nextExpansionTick)
                {
                    return;
                }
                nextExpansionTick = now + KenosesConstants.ExpansionTickInterval;
                Faction faction = KenosesWorldUtility.KenosesFaction;
                if (faction == null)
                {
                    return;
                }
                if (nextCapitalTick <= 0)
                {
                    nextCapitalTick = now + KenosesConstants.CapitalIntervalTicks;
                }
                ProcessExpansion(faction, now);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[Kenoses] World component tick error: " + ex, 0x4B4E5743);
            }
        }

        // ------------------------------------------------------------------ deferred night raids

        public void EnqueueDeferredRaid(IncidentParms parms, KenosesRaidPlan plan)
        {
            if (parms == null || plan == null)
            {
                return;
            }
            plan.deferredToNight = true;
            for (int i = 0; i < pendingRaids.Count; i++)
            {
                if (pendingRaids[i] != null && pendingRaids[i].parms == parms)
                {
                    pendingRaids[i].plan = plan;
                    return;
                }
            }
            pendingRaids.Add(new KenosesPendingRaid { parms = parms, plan = plan });
        }

        public void EnqueueBarrageRaid(IncidentParms parms, KenosesRaidPlan plan, int triggerTick)
        {
            if (parms == null || plan == null)
            {
                return;
            }
            plan.barrageStarted = true;
            for (int i = 0; i < pendingRaids.Count; i++)
            {
                if (pendingRaids[i] != null && pendingRaids[i].parms == parms)
                {
                    pendingRaids[i].plan = plan;
                    pendingRaids[i].mode = 1;
                    pendingRaids[i].triggerTick = triggerTick;
                    return;
                }
            }
            pendingRaids.Add(new KenosesPendingRaid { parms = parms, plan = plan, mode = 1, triggerTick = triggerTick });
        }

        public bool HasPendingStrikeFor(Map map)
        {
            if (map == null)
            {
                return false;
            }
            for (int i = 0; i < pendingStrikes.Count; i++)
            {
                if (pendingStrikes[i] != null && pendingStrikes[i].map == map && pendingStrikes[i].shellsLeft > 0)
                {
                    return true;
                }
            }
            return false;
        }

        private void ProcessPendingRaids(int now)
        {
            if (pendingRaids.Count == 0)
            {
                return;
            }
            for (int i = pendingRaids.Count - 1; i >= 0; i--)
            {
                KenosesPendingRaid pending = pendingRaids[i];
                if (pending == null || pending.parms == null || !(pending.parms.target is Map map) || map == null)
                {
                    pendingRaids.RemoveAt(i);
                    continue;
                }
                if (Find.Maps == null || !Find.Maps.Contains(map))
                {
                    pendingRaids.RemoveAt(i);
                    continue;
                }
                if (pending.mode == 1)
                {
                    // Barrage-first raid: wait for the trigger tick and for every queued shell to land.
                    if (now < pending.triggerTick || HasPendingStrikeFor(map))
                    {
                        continue;
                    }
                }
                else if (!KenosesRaids.IsNight(map))
                {
                    continue;
                }
                pendingRaids.RemoveAt(i);
                KenosesRaidPlan plan = pending.ToPlan();
                plan.parms = pending.parms;
                IncidentParms parms = pending.parms;
                if (pending.mode == 1)
                {
                    // The bombardment is over: launch the ground assault phase (no second barrage).
                    plan.assaultPhase = true;
                    plan.strikeDone = true;
                    plan.barrageStarted = true;
                }
                // Clear the deferral flags, otherwise ResolveRaidArriveMode aborts again and the
                // ground phase never spawns.
                plan.barragePhasePending = false;
                plan.deferredToNight = false;
                plan.deferredArrivalMode = null;
                parms.raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn;
                parms.spawnCenter = IntVec3.Invalid;
                KenosesRaids.Plans.Remove(parms);
                KenosesRaids.Plans.Add(parms, plan);
                bool executed = false;
                try
                {
                    IncidentDef raidEnemy = IncidentDefOf.RaidEnemy;
                    if (raidEnemy != null && raidEnemy.Worker != null)
                    {
                        executed = raidEnemy.Worker.TryExecute(parms);
                    }
                }
                catch (Exception ex)
                {
                    Log.Error("[Kenoses] Deferred raid execution failed: " + ex);
                }
                if (!executed)
                {
                    Log.Warning("[Kenoses] Deferred raid TryExecute returned false (mode=" + pending.mode + "), using direct fallback spawn.");
                    try
                    {
                        KenosesRaidExecutor.SpawnFallback(plan, parms, map);
                    }
                    catch (Exception ex)
                    {
                        Log.Error("[Kenoses] Deferred raid fallback spawn failed: " + ex);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ scripted artillery barrage

        public void ScheduleBarrage(Map map, int shells, float radius, int damage, int initialDelayTicks)
        {
            ScheduleBarrageTimed(map, shells, radius, damage, initialDelayTicks, 60);
        }

        /// <summary>
        /// Schedules a fixed-interval barrage and returns the absolute tick when the last shell lands.
        /// </summary>
        public int ScheduleBarrageTimed(Map map, int shells, float radius, int damage, int initialDelayTicks, int intervalTicks)
        {
            int now = GenTicks.TicksAbs;
            if (map == null || shells <= 0)
            {
                return now;
            }
            intervalTicks = Mathf.Max(5, intervalTicks);
            int delay = Mathf.Max(1, initialDelayTicks);
            PendingStrike s = new PendingStrike();
            s.map = map;
            s.shellsLeft = shells;
            s.radius = radius;
            s.damage = damage;
            s.intervalTicks = intervalTicks;
            s.nextTick = now + delay;
            pendingStrikes.Add(s);
            return now + delay + (shells - 1) * intervalTicks;
        }

        // ------------------------------------------------------------------ chem / EMP hazard salvos and tox weather

        /// <summary>Schedules delayed tox (#27) or EMP (#28) shell impacts. Runtime-only, like pendingStrikes.</summary>
        public void ScheduleHazardBarrage(Map map, string projectileDef, int shells, int initialDelayTicks, int intervalTicks)
        {
            if (map == null || shells <= 0 || string.IsNullOrEmpty(projectileDef))
            {
                return;
            }
            PendingHazard h = new PendingHazard();
            h.map = map;
            h.projectileDef = projectileDef;
            h.tox = projectileDef.IndexOf("Tox", StringComparison.OrdinalIgnoreCase) >= 0;
            h.shellsLeft = shells;
            h.intervalTicks = Mathf.Max(20, intervalTicks);
            h.nextTick = GenTicks.TicksAbs + Mathf.Max(1, initialDelayTicks);
            pendingHazards.Add(h);
        }

        /// <summary>Starts only the NoxiousHaze condition (no ToxRain weather) for durationTicks (6-12 h).</summary>
        public void StartToxEvent(Map map, int durationTicks)
        {
            if (map == null)
            {
                return;
            }
            try
            {
                GameConditionDef haze = DefDatabase<GameConditionDef>.GetNamedSilentFail("NoxiousHaze");
                if (haze != null && map.GameConditionManager != null)
                {
                    GameCondition existing = null;
                    List<GameCondition> active = map.GameConditionManager.ActiveConditions;
                    if (active != null)
                    {
                        for (int i = 0; i < active.Count; i++)
                        {
                            if (active[i] != null && active[i].def == haze)
                            {
                                existing = active[i];
                                break;
                            }
                        }
                    }
                    if (existing != null)
                    {
                        existing.Duration = Mathf.Max(existing.Duration, durationTicks);
                    }
                    else
                    {
                        map.GameConditionManager.RegisterCondition(GameConditionMaker.MakeCondition(haze, durationTicks));
                    }
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Could not start NoxiousHaze: " + ex.Message, 0x4B4E485A);
            }
        }

        private void ProcessToxWeather(int now)
        {
            // ToxRain weather was removed from chem raids (only NoxiousHaze is used now).
            // Keep this method as a harmless cleanup of the legacy saved timer dictionary.
            if (now % 250 != 0)
            {
                return;
            }
            List<int> expired = null;
            if (toxWeatherUntil != null)
            {
                foreach (KeyValuePair<int, int> kv in toxWeatherUntil)
                {
                    if (now >= kv.Value)
                    {
                        if (expired == null)
                        {
                            expired = new List<int>();
                        }
                        expired.Add(kv.Key);
                    }
                }
            }
            if (expired != null && toxWeatherUntil != null)
            {
                for (int i = 0; i < expired.Count; i++)
                {
                    toxWeatherUntil.Remove(expired[i]);
                }
            }
        }

        private static Map FindMapByUniqueId(int uniqueId)
        {
            if (Find.Maps == null)
            {
                return null;
            }
            for (int i = 0; i < Find.Maps.Count; i++)
            {
                Map m = Find.Maps[i];
                if (m != null && m.uniqueID == uniqueId)
                {
                    return m;
                }
            }
            return null;
        }

        public void EnableArson(Map map, int durationTicks)
        {
            if (map == null)
            {
                return;
            }
            if (arsonUntil == null)
            {
                arsonUntil = new Dictionary<int, int>();
            }
            arsonUntil[map.uniqueID] = GenTicks.TicksAbs + Mathf.Max(1, durationTicks);
        }

        public bool IsArsonActive(Map map)
        {
            if (map == null || arsonUntil == null)
            {
                return false;
            }
            int until;
            if (!arsonUntil.TryGetValue(map.uniqueID, out until))
            {
                return false;
            }
            return GenTicks.TicksAbs < until;
        }

        private void ProcessHazards(int now)
        {
            for (int i = pendingHazards.Count - 1; i >= 0; i--)
            {
                PendingHazard h = pendingHazards[i];
                if (h == null || h.shellsLeft <= 0)
                {
                    pendingHazards.RemoveAt(i);
                    continue;
                }
                Map map = h.map;
                if (map == null || Find.Maps == null || !Find.Maps.Contains(map))
                {
                    pendingHazards.RemoveAt(i);
                    continue;
                }
                if (now < h.nextTick)
                {
                    continue;
                }
                h.shellsLeft--;
                h.nextTick = now + h.intervalTicks;
                IntVec3 cell;
                if (!h.tox)
                {
                    if (!KenosesRobots.TryFindEmpTargetCell(map, out cell))
                    {
                        KenosesStrikeTargets.TryFindStrikeCell(map, out cell);
                    }
                }
                else if (!KenosesStrikeTargets.TryFindStrikeCell(map, out cell))
                {
                    cell = IntVec3.Invalid;
                }
                if (cell.IsValid)
                {
                    FireHazardProjectile(map, h.projectileDef, cell, h.tox);
                }
                if (h.shellsLeft <= 0)
                {
                    pendingHazards.RemoveAt(i);
                }
            }
        }

        /// <summary>Launches the tox/EMP artillery projectile from a map edge; falls back to a direct explosion.</summary>
        public static void FireHazardProjectile(Map map, string projectileDefName, IntVec3 targetCell, bool tox)
        {
            if (map == null || !targetCell.IsValid)
            {
                return;
            }
            try
            {
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(projectileDefName);
                if (def != null && def.thingClass != null && typeof(Projectile).IsAssignableFrom(def.thingClass))
                {
                    IntVec3 origin = FindProjectileOrigin(map, targetCell);
                    Projectile proj = (Projectile)ThingMaker.MakeThing(def, null);
                    GenSpawn.Spawn(proj, origin, map);
                    proj.Launch(null, origin.ToVector3Shifted(), targetCell, targetCell, ProjectileHitFlags.All);
                    return;
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Hazard projectile launch failed (" + projectileDefName + "): " + ex.Message, 0x4B4E4850);
            }
            try
            {
                if (tox)
                {
                    GenExplosion.DoExplosion(targetCell, map, 3.5f, DamageDefOf.ToxGas, null, 8, 0.5f, doVisualEffects: true, postExplosionGasType: GasType.ToxGas);
                }
                else
                {
                    GenExplosion.DoExplosion(targetCell, map, 4.0f, DamageDefOf.EMP, null, 4, 0.5f);
                }
            }
            catch (Exception ex2)
            {
                Log.WarningOnce("[Kenoses] Hazard explosion fallback failed: " + ex2.Message, 0x4B4E4851);
            }
        }

        private static IntVec3 FindProjectileOrigin(Map map, IntVec3 target)
        {
            // Spawn the shell at the map edge roughly opposite the target so it flies overhead.
            IntVec3 c = target;
            float angle = new Vector3(map.Size.x * 0.5f - target.x, 0f, map.Size.z * 0.5f - target.z).sqrMagnitude > 1f
                ? new Vector3(map.Size.x * 0.5f - target.x, 0f, map.Size.z * 0.5f - target.z).AngleFlat()
                : Rand.Range(0f, 360f);
            float rad = angle * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
            Vector3 edge = target.ToVector3Shifted() - dir * Mathf.Max(map.Size.x, map.Size.z);
            c = new IntVec3(Mathf.Clamp(Mathf.RoundToInt(edge.x), 2, map.Size.x - 3), 0, Mathf.Clamp(Mathf.RoundToInt(edge.z), 2, map.Size.z - 3));
            return c;
        }

        private void ProcessStrikes(int now)
        {
            for (int i = pendingStrikes.Count - 1; i >= 0; i--)
            {
                PendingStrike s = pendingStrikes[i];
                if (s == null || s.map == null || s.shellsLeft <= 0 || Find.Maps == null || !Find.Maps.Contains(s.map))
                {
                    pendingStrikes.RemoveAt(i);
                    continue;
                }
                if (now < s.nextTick)
                {
                    continue;
                }
                IntVec3 cell;
                if (!KenosesStrikeTargets.TryFindStrikeCell(s.map, out cell))
                {
                    if (!CellFinder.TryFindRandomCellNear(s.map.Center, s.map, 28, c => c.InBounds(s.map) && !c.Fogged(s.map), out cell))
                    {
                        cell = s.map.Center;
                    }
                }
                GenExplosion.DoExplosion(cell, s.map, s.radius, DamageDefOf.Bomb, null, s.damage, 0.5f, doVisualEffects: true);
                s.shellsLeft--;
                s.nextTick = now + Mathf.Max(5, s.intervalTicks);
                if (s.shellsLeft <= 0)
                {
                    pendingStrikes.RemoveAt(i);
                }
            }
        }

        // ------------------------------------------------------------------ missile strike cooldown / silo state

        private static int StrikeKey(Map map)
        {
            if (map == null)
            {
                return -1;
            }
            if (map.Tile.Valid)
            {
                return map.Tile.tileId * 397 ^ 17;
            }
            return map.uniqueID;
        }

        public bool CanStrike(Map map)
        {
            if (map == null)
            {
                return false;
            }
            int ready;
            if (!strikeReadyTick.TryGetValue(StrikeKey(map), out ready))
            {
                return true;
            }
            return GenTicks.TicksAbs >= ready;
        }

        public void SetStrikeUsed(Map map)
        {
            if (map == null)
            {
                return;
            }
            strikeReadyTick[StrikeKey(map)] = GenTicks.TicksAbs + KenosesConstants.StrikeCooldownTicks;
        }

        public void NotifySiloEstablished()
        {
            siloEstablished = true;
        }

        public bool HasMissileSilo(Faction faction)
        {
            if (siloEstablished)
            {
                return true;
            }
            if (faction == null || Find.Maps == null)
            {
                return false;
            }
            for (int i = 0; i < Find.Maps.Count; i++)
            {
                Map map = Find.Maps[i];
                if (map == null || map.Parent == null || map.Parent.Faction != faction)
                {
                    continue;
                }
                List<Thing> buildings = map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingArtificial);
                for (int j = 0; j < buildings.Count; j++)
                {
                    Thing t = buildings[j];
                    if (t != null && t.def != null && t.def.defName != null && t.def.defName.StartsWith("IRBM_MissileSilo"))
                    {
                        return true;
                    }
                }
            }
            // Every Kenoses capital and city houses InterRim missile silos (placed by KenosesBaseFiller when its
            // map is generated), so owning such a settlement means the faction has launch capability even before
            // the player has ever visited one of its bases.
            if (Find.WorldObjects != null)
            {
                List<WorldObject> all = Find.WorldObjects.AllWorldObjects;
                for (int i = 0; i < all.Count; i++)
                {
                    Settlement s = all[i] as Settlement;
                    if (s == null || s.Faction != faction)
                    {
                        continue;
                    }
                    WorldObjectComp_Tier tierComp = s.GetComponent<WorldObjectComp_Tier>();
                    if (tierComp != null && (tierComp.tier == SettlementTier.Capital || tierComp.tier == SettlementTier.City))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ world expansion

        private static void Increment(Dictionary<int, int> dict, int key)
        {
            int v;
            dict.TryGetValue(key, out v);
            dict[key] = v + 1;
        }

        private static int GetCount(Dictionary<int, int> dict, int key)
        {
            int v;
            dict.TryGetValue(key, out v);
            return v;
        }

        private static bool HasKenosesSettlementOnLayer(Faction faction, PlanetLayer layer)
        {
            if (faction == null || layer == null || Find.WorldObjects == null)
            {
                return false;
            }
            List<WorldObject> onLayer = Find.WorldObjects.AllSettlementsOnLayer(layer);
            for (int i = 0; i < onLayer.Count; i++)
            {
                Settlement s = onLayer[i] as Settlement;
                if (s != null && s.Faction == faction)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Rooms (Yellow Rooms) expansion starts 4-6 in-game hours after the game begins (the timer is
        /// armed on the first playing tick from the real game clock). When it elapses the first Rooms colony is seeded (1 capital and
        /// 2-4 cities); afterwards the normal expansion loop may found more capitals there.
        /// </summary>
        private void ProcessRoomsExpansion(Faction faction, int now)
        {
            if (roomsExpansionStarted || now < roomsExpansionStartTick)
            {
                return;
            }
            PlanetLayer roomsLayer = KenosesWorldUtility.GetRoomsLayer();
            if (roomsLayer == null)
            {
                return;
            }
            roomsExpansionStarted = true;
            if (HasKenosesSettlementOnLayer(faction, roomsLayer))
            {
                // Already populated (e.g. via the debug menu or carried over from an older save): keep it.
                return;
            }
            KenosesWorldUtility.PopulateInitialWorld(faction, roomsLayer);
            Log.Message("[Kenoses] Rooms expansion started: seeded the Yellow Rooms layer.");
        }

        private void ProcessExpansion(Faction faction, int now)
        {
            capitalsBuf.Clear();
            citiesBuf.Clear();
            cityCountBuf.Clear();
            provinceCountBuf.Clear();
            outpostCountBuf.Clear();

            // Rooms layer colonisation begins 4-6 hours after game start.
            ProcessRoomsExpansion(faction, now);
            ProcessPendingRuins();

            List<WorldObject> all = Find.WorldObjects.AllWorldObjects;
            for (int i = 0; i < all.Count; i++)
            {
                WorldObject wo = all[i];
                if (wo == null || wo.Faction != faction)
                {
                    continue;
                }
                Settlement s = wo as Settlement;
                if (s != null)
                {
                    WorldObjectComp_Tier tierComp = s.GetComponent<WorldObjectComp_Tier>();
                    if (tierComp == null)
                    {
                        continue;
                    }
                    if (tierComp.tier == SettlementTier.Capital)
                    {
                        capitalsBuf.Add(s);
                    }
                    else if (tierComp.tier == SettlementTier.City)
                    {
                        citiesBuf.Add(s);
                        Increment(cityCountBuf, tierComp.parentId);
                    }
                    else if (tierComp.tier == SettlementTier.Province)
                    {
                        Increment(provinceCountBuf, tierComp.parentId);
                    }
                }
                else
                {
                    WorldObject_KenosesOutpost outpost = wo as WorldObject_KenosesOutpost;
                    if (outpost != null)
                    {
                        Increment(outpostCountBuf, outpost.parentCityId);
                    }
                }
            }

            // New capital: one every 6 in-game hours, anywhere in the world (surface layer or, occasionally,
            // the Yellow Rooms layer where the Kenoses also found colonies).
            if (now >= nextCapitalTick)
            {
                nextCapitalTick = now + KenosesConstants.CapitalIntervalTicks;
                if (capitalsBuf.Count < KenosesConstants.MaxCapitals)
                {
                    PlanetLayer targetLayer = Find.WorldGrid.Surface;
                    PlanetLayer roomsLayer = KenosesWorldUtility.GetRoomsLayer();
                    if (roomsLayer != null
                        && roomsExpansionStarted
                        && KenosesWorldUtility.CountSettlementsOnLayer(capitalsBuf, roomsLayer) < KenosesConstants.MaxRoomsCapitals
                        && Rand.Chance(KenosesConstants.RoomsCapitalChance))
                    {
                        targetLayer = roomsLayer;
                    }
                    Settlement newCapital = KenosesWorldUtility.CreateInitialCapital(faction, targetLayer);
                    if (newCapital != null)
                    {
                        capitalsBuf.Add(newCapital);
                    }
                }
            }

            // Cities and provinces around each capital.
            for (int i = 0; i < capitalsBuf.Count; i++)
            {
                Settlement capital = capitalsBuf[i];
                if (capital == null || !capital.Tile.Valid)
                {
                    continue;
                }
                int capitalId = capital.ID;

                int cities = GetCount(cityCountBuf, capitalId);
                if (cities < KenosesConstants.MaxCitiesPerCapital)
                {
                    int timer;
                    if (!nextCityTick.TryGetValue(capitalId, out timer))
                    {
                        timer = now + RandomExpansionDelayTicks();
                        nextCityTick[capitalId] = timer;
                    }
                    if (now >= timer)
                    {
                        Settlement city = KenosesWorldUtility.TryPlaceSettlementAround(capital.Tile, 4, 12, faction, SettlementTier.City, capitalId);
                        if (city != null)
                        {
                            citiesBuf.Add(city);
                            cityCountBuf[capitalId] = cities + 1;
                        }
                        nextCityTick[capitalId] = now + RandomExpansionDelayTicks();
                    }
                }
                else
                {
                    nextCityTick.Remove(capitalId);
                }

                int provinces = GetCount(provinceCountBuf, capitalId);
                if (provinces < KenosesConstants.MaxProvincesPerCapital)
                {
                    int timer;
                    if (!nextProvinceTick.TryGetValue(capitalId, out timer))
                    {
                        timer = now + RandomProvinceDelayTicks();
                        nextProvinceTick[capitalId] = timer;
                    }
                    if (now >= timer)
                    {
                        Settlement province = KenosesWorldUtility.TryPlaceSettlementAround(capital.Tile, 8, 20, faction, SettlementTier.Province, capitalId);
                        if (province != null)
                        {
                            provinceCountBuf[capitalId] = provinces + 1;
                        }
                        nextProvinceTick[capitalId] = now + RandomProvinceDelayTicks();
                    }
                }
                else
                {
                    nextProvinceTick.Remove(capitalId);
                }
            }

            // Outposts around each city: up to 25 total; the first in 3-9 hours, then one per 2-6 hours.
            for (int i = 0; i < citiesBuf.Count; i++)
            {
                Settlement city = citiesBuf[i];
                if (city == null)
                {
                    continue;
                }
                int cityId = city.ID;
                int outposts = GetCount(outpostCountBuf, cityId);
                if (outposts >= KenosesConstants.MaxOutpostsPerCity)
                {
                    nextOutpostTick.Remove(cityId);
                    continue;
                }
                int timer;
                if (!nextOutpostTick.TryGetValue(cityId, out timer))
                {
                    timer = now + RandomOutpostDelayTicks(outposts == 0);
                    nextOutpostTick[cityId] = timer;
                }
                if (now >= timer)
                {
                    int placed = KenosesWorldUtility.PlaceOutpostsAround(city, faction, 1);
                    if (placed > 0)
                    {
                        outpostCountBuf[cityId] = outposts + placed;
                    }
                    nextOutpostTick[cityId] = now + RandomOutpostDelayTicks(false);
                    if (outposts + placed >= KenosesConstants.MaxOutpostsPerCity)
                    {
                        nextOutpostTick.Remove(cityId);
                    }
                }
            }

            CleanupTimers();
        }

        private void CleanupTimers()
        {
            HashSet<int> liveCapitals = new HashSet<int>();
            for (int i = 0; i < capitalsBuf.Count; i++)
            {
                if (capitalsBuf[i] != null)
                {
                    liveCapitals.Add(capitalsBuf[i].ID);
                }
            }
            HashSet<int> liveCities = new HashSet<int>();
            for (int i = 0; i < citiesBuf.Count; i++)
            {
                if (citiesBuf[i] != null)
                {
                    liveCities.Add(citiesBuf[i].ID);
                }
            }
            RemoveStale(nextCityTick, liveCapitals);
            RemoveStale(nextProvinceTick, liveCapitals);
            RemoveStale(nextOutpostTick, liveCities);
        }

        private static void RemoveStale(Dictionary<int, int> dict, HashSet<int> live)
        {
            if (dict.Count == 0)
            {
                return;
            }
            List<int> stale = null;
            foreach (KeyValuePair<int, int> kv in dict)
            {
                if (!live.Contains(kv.Key))
                {
                    if (stale == null)
                    {
                        stale = new List<int>();
                    }
                    stale.Add(kv.Key);
                }
            }
            if (stale != null)
            {
                for (int i = 0; i < stale.Count; i++)
                {
                    dict.Remove(stale[i]);
                }
            }
        }

        // ------------------------------------------------------------------ debug / test menu helpers

        public int DebugNextCapitalTick { get { return nextCapitalTick; } }
        public int DebugNextExpansionTick { get { return nextExpansionTick; } }
        public int DebugRoomsExpansionStartTick { get { return roomsExpansionStartTick; } }
        public bool DebugRoomsExpansionStarted { get { return roomsExpansionStarted; } }
        public bool DebugSiloFlag { get { return siloEstablished; } }
        public int DebugPendingStrikeCount { get { return pendingStrikes.Count; } }
        public List<KenosesPendingRaid> DebugPendingRaids { get { return pendingRaids; } }

        public int DebugNextCityTick(int capitalId)
        {
            return GetCount(nextCityTick, capitalId);
        }

        public int DebugNextProvinceTick(int capitalId)
        {
            return GetCount(nextProvinceTick, capitalId);
        }

        public int DebugNextOutpostTick(int cityId)
        {
            return GetCount(nextOutpostTick, cityId);
        }

        private static int DebugCountTier(Faction faction, SettlementTier tier, int parentId, bool filterParent)
        {
            int count = 0;
            List<WorldObject> all = Find.WorldObjects.AllWorldObjects;
            for (int i = 0; i < all.Count; i++)
            {
                Settlement s = all[i] as Settlement;
                if (s == null || s.Faction != faction)
                {
                    continue;
                }
                WorldObjectComp_Tier tc = s.GetComponent<WorldObjectComp_Tier>();
                if (tc == null || tc.tier != tier)
                {
                    continue;
                }
                if (filterParent && tc.parentId != parentId)
                {
                    continue;
                }
                count++;
            }
            return count;
        }

        private static int DebugCountOutposts(Faction faction, Settlement city, bool filterCity)
        {
            int count = 0;
            List<WorldObject> all = Find.WorldObjects.AllWorldObjects;
            for (int i = 0; i < all.Count; i++)
            {
                WorldObject_KenosesOutpost op = all[i] as WorldObject_KenosesOutpost;
                if (op == null || op.Faction != faction)
                {
                    continue;
                }
                if (filterCity && (city == null || op.parentCityId != city.ID))
                {
                    continue;
                }
                count++;
            }
            return count;
        }

        /// <summary>Debug: spawns a new capital immediately on the given layer (default Surface).</summary>
        public Settlement DebugSpawnCapital(PlanetLayer layer, bool ignoreCap)
        {
            Faction faction = KenosesWorldUtility.KenosesFaction;
            if (faction == null)
            {
                return null;
            }
            if (layer == null)
            {
                layer = Find.WorldGrid != null ? Find.WorldGrid.Surface : null;
            }
            if (layer == null)
            {
                return null;
            }
            if (!ignoreCap)
            {
                int totalCapitals = DebugCountTier(faction, SettlementTier.Capital, -1, false);
                if (KenosesWorldUtility.IsRoomsLayer(layer))
                {
                    if (DebugCountTier(faction, SettlementTier.Capital, -1, false) >= KenosesConstants.MaxCapitals)
                    {
                        return null;
                    }
                    int roomsCapitals = 0;
                    List<WorldObject> all = Find.WorldObjects.AllWorldObjects;
                    for (int i = 0; i < all.Count; i++)
                    {
                        Settlement s = all[i] as Settlement;
                        if (s == null || s.Faction != faction || KenosesWorldUtility.GetTier(s) != SettlementTier.Capital)
                        {
                            continue;
                        }
                        if (KenosesWorldUtility.IsRoomsLayer(s.Tile.Layer))
                        {
                            roomsCapitals++;
                        }
                    }
                    if (roomsCapitals >= KenosesConstants.MaxRoomsCapitals)
                    {
                        return null;
                    }
                }
                else if (totalCapitals >= KenosesConstants.MaxCapitals)
                {
                    return null;
                }
            }
            return KenosesWorldUtility.CreateInitialCapital(faction, layer);
        }

        /// <summary>Debug: spawns one city around the capital, respecting the 5-city cap unless ignoreCap.</summary>
        public Settlement DebugSpawnCity(Settlement capital, bool ignoreCap)
        {
            Faction faction = KenosesWorldUtility.KenosesFaction;
            if (faction == null || capital == null || !capital.Tile.Valid || capital.Faction != faction)
            {
                return null;
            }
            if (KenosesWorldUtility.GetTier(capital) != SettlementTier.Capital)
            {
                return null;
            }
            if (!ignoreCap && DebugCountTier(faction, SettlementTier.City, capital.ID, true) >= KenosesConstants.MaxCitiesPerCapital)
            {
                return null;
            }
            return KenosesWorldUtility.TryPlaceSettlementAround(capital.Tile, 4, 12, faction, SettlementTier.City, capital.ID);
        }

        public int DebugSpawnCities(Settlement capital, int count, bool ignoreCap)
        {
            int spawned = 0;
            for (int i = 0; i < count; i++)
            {
                if (DebugSpawnCity(capital, ignoreCap) == null)
                {
                    break;
                }
                spawned++;
            }
            return spawned;
        }

        /// <summary>Debug: spawns one province attached to the capital, respecting the 10-province cap unless ignoreCap.</summary>
        public Settlement DebugSpawnProvince(Settlement capital, bool ignoreCap)
        {
            Faction faction = KenosesWorldUtility.KenosesFaction;
            if (faction == null || capital == null || !capital.Tile.Valid || capital.Faction != faction)
            {
                return null;
            }
            if (KenosesWorldUtility.GetTier(capital) != SettlementTier.Capital)
            {
                return null;
            }
            if (!ignoreCap && DebugCountTier(faction, SettlementTier.Province, capital.ID, true) >= KenosesConstants.MaxProvincesPerCapital)
            {
                return null;
            }
            return KenosesWorldUtility.TryPlaceSettlementAround(capital.Tile, 8, 20, faction, SettlementTier.Province, capital.ID);
        }

        public int DebugSpawnProvinces(Settlement capital, int count, bool ignoreCap)
        {
            int spawned = 0;
            for (int i = 0; i < count; i++)
            {
                if (DebugSpawnProvince(capital, ignoreCap) == null)
                {
                    break;
                }
                spawned++;
            }
            return spawned;
        }

        /// <summary>Debug: spawns outposts around a city (up to the 25 cap unless ignoreCap).</summary>
        public int DebugSpawnOutposts(Settlement city, int count, bool ignoreCap)
        {
            Faction faction = KenosesWorldUtility.KenosesFaction;
            if (faction == null || city == null || !city.Tile.Valid || city.Faction != faction || count <= 0)
            {
                return 0;
            }
            if (KenosesWorldUtility.GetTier(city) != SettlementTier.City)
            {
                return 0;
            }
            int toPlace = count;
            if (!ignoreCap)
            {
                int existing = DebugCountOutposts(faction, city, true);
                int remaining = KenosesConstants.MaxOutpostsPerCity - existing;
                if (remaining <= 0)
                {
                    return 0;
                }
                toPlace = Mathf.Min(count, remaining);
            }
            return KenosesWorldUtility.PlaceOutpostsAround(city, faction, toPlace);
        }

        /// <summary>Debug: marks every expansion timer as due right now (the next world tick runs one expansion step,
        /// including a new capital if the capital timer is reached).</summary>
        public void DebugMakeAllTimersDue()
        {
            nextExpansionTick = 0;
            nextCapitalTick = 0;
            roomsExpansionStartTick = 0;
            Faction faction = KenosesWorldUtility.KenosesFaction;
            if (faction == null || Find.WorldObjects == null)
            {
                return;
            }
            List<WorldObject> all = Find.WorldObjects.AllWorldObjects;
            for (int i = 0; i < all.Count; i++)
            {
                WorldObject wo = all[i];
                if (wo == null || wo.Faction != faction)
                {
                    continue;
                }
                Settlement s = wo as Settlement;
                if (s == null)
                {
                    continue;
                }
                SettlementTier tier = KenosesWorldUtility.GetTier(s);
                if (tier == SettlementTier.Capital)
                {
                    nextCityTick[s.ID] = 0;
                    nextProvinceTick[s.ID] = 0;
                }
                else if (tier == SettlementTier.City)
                {
                    nextOutpostTick[s.ID] = 0;
                }
            }
        }

        /// <summary>Debug: runs a full expansion step immediately (new capital if includeCapital, plus one city and
        /// one province per capital, one outpost per city) without waiting for timers.</summary>
        public void DebugRunExpansionTick(bool includeCapital)
        {
            Faction faction = KenosesWorldUtility.KenosesFaction;
            if (faction == null || Find.WorldObjects == null)
            {
                return;
            }
            int now = GenTicks.TicksAbs;
            nextExpansionTick = now + 250;
            if (includeCapital)
            {
                nextCapitalTick = 0;
            }
            List<WorldObject> all = Find.WorldObjects.AllWorldObjects;
            for (int i = 0; i < all.Count; i++)
            {
                WorldObject wo = all[i];
                if (wo == null || wo.Faction != faction)
                {
                    continue;
                }
                Settlement s = wo as Settlement;
                if (s == null)
                {
                    continue;
                }
                SettlementTier tier = KenosesWorldUtility.GetTier(s);
                if (tier == SettlementTier.Capital)
                {
                    nextCityTick[s.ID] = 0;
                    nextProvinceTick[s.ID] = 0;
                }
                else if (tier == SettlementTier.City)
                {
                    nextOutpostTick[s.ID] = 0;
                }
            }
            ProcessExpansion(faction, now);
        }

        /// <summary>Debug: runs the pending night raid at the given index immediately (even during the day).</summary>
        public bool DebugExecutePendingRaidNow(int index)
        {
            if (index < 0 || index >= pendingRaids.Count)
            {
                return false;
            }
            KenosesPendingRaid pending = pendingRaids[index];
            if (pending == null || pending.parms == null || !(pending.parms.target is Map map) || map == null || Find.Maps == null || !Find.Maps.Contains(map))
            {
                pendingRaids.RemoveAt(index);
                return false;
            }
            pendingRaids.RemoveAt(index);
            KenosesRaidPlan plan = pending.ToPlan();
            plan.parms = pending.parms;
            plan.wantsNight = false;
            if (pending.mode == 1)
            {
                plan.assaultPhase = true;
                plan.strikeDone = true;
                plan.barrageStarted = true;
            }
            IncidentParms parms = pending.parms;
            if (parms.raidArrivalMode == null && plan.deferredArrivalMode != null)
            {
                parms.raidArrivalMode = plan.deferredArrivalMode;
            }
            KenosesRaids.Plans.Remove(parms);
            KenosesRaids.Plans.Add(parms, plan);
            try
            {
                IncidentDef raidEnemy = IncidentDefOf.RaidEnemy;
                if (raidEnemy != null && raidEnemy.Worker != null)
                {
                    return raidEnemy.Worker.TryExecute(parms);
                }
            }
            catch (Exception ex)
            {
                Log.Error("[Kenoses] Debug pending raid execution failed: " + ex);
            }
            return false;
        }

        public void DebugCancelPendingRaid(int index)
        {
            if (index >= 0 && index < pendingRaids.Count)
            {
                pendingRaids.RemoveAt(index);
            }
        }

        public void DebugClearPendingRaids()
        {
            pendingRaids.Clear();
        }

        public void DebugClearPendingStrikes()
        {
            pendingStrikes.Clear();
        }

        public int DebugStrikeCooldownLeft(Map map)
        {
            if (map == null)
            {
                return 0;
            }
            int ready;
            if (!strikeReadyTick.TryGetValue(StrikeKey(map), out ready))
            {
                return 0;
            }
            return Mathf.Max(0, ready - GenTicks.TicksAbs);
        }

        public void DebugResetStrikeCooldown(Map map)
        {
            if (map != null)
            {
                strikeReadyTick.Remove(StrikeKey(map));
            }
        }

        public void DebugResetAllStrikeCooldowns()
        {
            strikeReadyTick.Clear();
        }

        // ------------------------------------------------------------------ end debug helpers
    }
}
