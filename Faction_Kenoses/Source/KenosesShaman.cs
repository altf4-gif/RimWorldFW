using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace Kenoses
{
    public class KenosesShamanState : IExposable
    {
        public int mapId;
        public List<int> events = new List<int>();
        public int startTick;
        public int raidTick;
        public int endTick;
        public bool incidentsApplied;
        public bool raidLaunched;
        public bool finished;
        public float points = 500f;
        public int lastConditionTick;

        public void ExposeData()
        {
            Scribe_Values.Look(ref mapId, "mapId", 0);
            Scribe_Collections.Look(ref events, "events", LookMode.Value);
            if (events == null)
            {
                events = new List<int>();
            }
            Scribe_Values.Look(ref startTick, "startTick", 0);
            Scribe_Values.Look(ref raidTick, "raidTick", 0);
            Scribe_Values.Look(ref endTick, "endTick", 0);
            Scribe_Values.Look(ref incidentsApplied, "incidentsApplied", false);
            Scribe_Values.Look(ref raidLaunched, "raidLaunched", false);
            Scribe_Values.Look(ref finished, "finished", false);
            Scribe_Values.Look(ref points, "points", 500f);
            Scribe_Values.Look(ref lastConditionTick, "lastConditionTick", 0);
        }
    }

    /// <summary>
    /// Shaman events (#22): nine "crash test" phenomena that last 3 days before a scheduled Kenoses
    /// raid and 2 days after it. Weather conditions persist for the whole cycle; incidents (mech
    /// cluster, infestation, zombies, psi rage) fire at the start.
    /// </summary>
    public static class KenosesShamanEvents
    {
        public const int Cold = 0;
        public const int SolarFlare = 1;
        public const int HeatWave = 2;
        public const int ToxicFallout = 3;
        public const int DryThunderstorm = 4;
        public const int MechCluster = 5;
        public const int Infestation = 6;
        public const int PsychicRage = 7;
        public const int Zombies = 8;
        public const int EventCount = 9;

        // Random trigger tuning (ordinary raids): 5-10% for one event, rare combinations.
        public const float OneEventChance = 0.06f;
        public const float TwoEventChance = 0.015f;
        public const float ThreeEventChance = 0.0035f;
        public const int AutoCooldownMinTicks = 10 * 60000;
        public const int AutoCooldownMaxTicks = 15 * 60000;

        public static readonly string[] KeyNames =
        {
            "Cold", "SolarFlare", "HeatWave", "ToxicFallout", "DryThunderstorm",
            "MechCluster", "Infestation", "PsychicRage", "Zombies"
        };

        public static string LabelOf(int id)
        {
            if (id < 0 || id >= KeyNames.Length)
            {
                return "?";
            }
            return ("KN_Shaman_Evt_" + KeyNames[id]).Translate();
        }

        public static int TickShaman(KenosesWorldComp comp, int now)
        {
            int changed = 0;
            if (comp == null || comp.ShamanStates == null || comp.ShamanStates.Count == 0)
            {
                return 0;
            }
            for (int i = comp.ShamanStates.Count - 1; i >= 0; i--)
            {
                KenosesShamanState st = comp.ShamanStates[i];
                if (st == null || st.finished)
                {
                    comp.ShamanStates.RemoveAt(i);
                    continue;
                }
                Map map = Find.Maps != null ? Find.Maps.FirstOrDefault(m => m != null && m.uniqueID == st.mapId) : null;
                if (map == null)
                {
                    st.finished = true;
                    comp.ShamanStates.RemoveAt(i);
                    continue;
                }
                if (!st.incidentsApplied)
                {
                    st.incidentsApplied = true;
                    ApplyIncidents(st, comp, map, now);
                }
                // Keep weather/conditions alive until endTick (refresh every ~250 ticks).
                if (now <= st.endTick && now - st.lastConditionTick >= 240)
                {
                    st.lastConditionTick = now;
                    ApplyConditions(st, map, Mathf.Max(60, st.endTick - now));
                }
                if (!st.raidLaunched && now >= st.raidTick)
                {
                    st.raidLaunched = true;
                    LaunchScheduledRaid(st, comp, map, now);
                }
                if (now >= st.endTick)
                {
                    st.finished = true;
                    comp.ShamanStates.RemoveAt(i);
                    changed++;
                }
            }
            return changed;
        }

        public static void Start(KenosesWorldComp comp, Map map, List<int> eventIds, float points, int delayTicks = -1, int durationAfterRaidTicks = -1)
        {
            if (comp == null || map == null || eventIds == null || eventIds.Count == 0)
            {
                return;
            }
            if (delayTicks < 0)
            {
                delayTicks = KenosesConstants.ShamanBeforeTicks;
            }
            if (durationAfterRaidTicks < 0)
            {
                durationAfterRaidTicks = KenosesConstants.ShamanAfterTicks;
            }
            int now = GenTicks.TicksAbs;
            KenosesShamanState st = new KenosesShamanState
            {
                mapId = map.uniqueID,
                events = new List<int>(eventIds),
                startTick = now,
                raidTick = now + delayTicks,
                endTick = now + delayTicks + durationAfterRaidTicks,
                points = Mathf.Max(250f, points),
                lastConditionTick = 0
            };
            // Avoid duplicate states for the same map: replace the previous one.
            if (comp.ShamanStates == null)
            {
                comp.ShamanStates = new List<KenosesShamanState>();
            }
            for (int i = comp.ShamanStates.Count - 1; i >= 0; i--)
            {
                if (comp.ShamanStates[i] != null && comp.ShamanStates[i].mapId == map.uniqueID)
                {
                    comp.ShamanStates.RemoveAt(i);
                }
            }
            comp.ShamanStates.Add(st);
            try
            {
                List<string> names = new List<string>();
                for (int i = 0; i < st.events.Count; i++)
                {
                    names.Add(LabelOf(st.events[i]));
                }
                string title = "KN_Shaman_LetterTitle".Translate();
                string text = "KN_Shaman_LetterText".Translate(string.Join(", ", names.ToArray()));
                Find.LetterStack.ReceiveLetter(title, text, LetterDefOf.ThreatBig, map.Parent);
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Shaman letter failed: " + ex.Message, 0x4B53484C);
            }
            // Apply the effects immediately so the player sees them at the start of the cycle.
            ApplyIncidents(st, comp, map, now);
            st.incidentsApplied = true;
            st.lastConditionTick = now;
            ApplyConditions(st, map, Mathf.Max(60, st.endTick - now));
            Log.Message("[Kenoses] Shaman events started on " + map.Parent.LabelCap + ": " + string.Join(",", st.events.Select(e => KeyNames[Mathf.Clamp(e, 0, KeyNames.Length - 1)]).ToArray())
                + "; raid in " + delayTicks + " ticks, ends in " + (delayTicks + durationAfterRaidTicks) + " ticks");
        }

        private static void ApplyConditions(KenosesShamanState st, Map map, int duration)
        {
            try
            {
                for (int i = 0; i < st.events.Count; i++)
                {
                    int id = st.events[i];
                    string defName = null;
                    switch (id)
                    {
                        case Cold: defName = "KN_ShamanColdSnap"; break;
                        case SolarFlare: defName = "SolarFlare"; break;
                        case HeatWave: defName = "KN_ShamanHeatWave"; break;
                        case ToxicFallout: defName = "ToxicFallout"; break;
                        case DryThunderstorm: defName = "DryThunderstorm"; break;
                    }
                    if (defName == null)
                    {
                        continue;
                    }
                    GameConditionDef def = DefDatabase<GameConditionDef>.GetNamedSilentFail(defName);
                    if (def == null)
                    {
                        continue;
                    }
                    GameConditionManager mgr = map.GameConditionManager;
                    if (mgr == null)
                    {
                        continue;
                    }
                    if (mgr.ConditionIsActive(def))
                    {
                        GameCondition active = mgr.GetActiveCondition(def);
                        if (active != null && active.TicksLeft < duration)
                        {
                            active.TicksLeft = duration;
                        }
                    }
                    else
                    {
                        GameCondition cond = GameConditionMaker.MakeCondition(def, duration);
                        if (cond != null)
                        {
                            mgr.RegisterCondition(cond);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Shaman conditions failed: " + ex.Message, 0x4B534843);
            }
        }

        private static void ApplyIncidents(KenosesShamanState st, KenosesWorldComp comp, Map map, int now)
        {
            for (int i = 0; i < st.events.Count; i++)
            {
                int id = st.events[i];
                try
                {
                    switch (id)
                    {
                        case MechCluster: TriggerIncident("MechCluster", map, Mathf.Max(700f, st.points)); break;
                        case Infestation: TriggerIncident("Infestation", map, Mathf.Max(500f, st.points)); break;
                        case PsychicRage: PsychicAnimalRage(map); break;
                        case Zombies: SpawnZombies(map, st); break;
                    }
                }
                catch (Exception ex)
                {
                    Log.WarningOnce("[Kenoses] Shaman incident " + id + " failed: " + ex.Message, 0x4B534849);
                }
            }
        }

        private static void TriggerIncident(string defName, Map map, float points)
        {
            IncidentDef def = DefDatabase<IncidentDef>.GetNamedSilentFail(defName);
            if (def == null || def.Worker == null)
            {
                Log.Warning("[Kenoses] Shaman incident def missing: " + defName);
                return;
            }
            IncidentParms parms = new IncidentParms
            {
                target = map,
                points = points,
                forced = true
            };
            try
            {
                parms.faction = Find.FactionManager.RandomEnemyFaction(false, false, true, TechLevel.Undefined);
            }
            catch
            {
            }
            if (!def.Worker.TryExecute(parms))
            {
                Log.Warning("[Kenoses] Shaman incident TryExecute returned false: " + defName);
            }
        }

        private static void PsychicAnimalRage(Map map)
        {
            if (map == null || map.mapPawns == null)
            {
                return;
            }
            float wildChance = Rand.Range(0.5f, 0.7f);
            float tameChance = 0.5f;
            IReadOnlyList<Pawn> all = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < all.Count; i++)
            {
                Pawn p = all[i];
                if (p == null || p.Dead || p.Downed || p.RaceProps == null || !p.RaceProps.Animal || p.mindState == null)
                {
                    continue;
                }
                try
                {
                    if (p.Faction == Faction.OfPlayer)
                    {
                        if (Rand.Chance(tameChance) && MentalStateDefOf.Berserk != null)
                        {
                            p.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Berserk, "Kenoses psychic rage", true);
                        }
                    }
                    else if (p.Faction == null && Rand.Chance(wildChance))
                    {
                        if (MentalStateDefOf.Manhunter != null)
                        {
                            p.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Manhunter, "Kenoses psychic rage", true);
                        }
                    }
                }
                catch
                {
                }
            }
        }

        private static void SpawnZombies(Map map, KenosesShamanState st)
        {
            string[] names = { "Shambler", "ShamblerSwarmer", "ShamblerBrute" };
            PawnKindDef kind = null;
            for (int i = 0; i < names.Length; i++)
            {
                kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(names[i]);
                if (kind != null)
                {
                    break;
                }
            }
            if (kind == null)
            {
                Log.Warning("[Kenoses] Shaman zombies skipped: no Shambler pawn kind (Anomaly not active?).");
                return;
            }
            int count = Rand.RangeInclusive(30, 40);
            IntVec3 anchor;
            if (!KenosesStrikeTargets.TryFindAnchorCell(map, out anchor))
            {
                anchor = map.Center;
            }
            Faction faction = KenosesWorldUtility.KenosesFaction;
            List<Pawn> spawned = new List<Pawn>();
            for (int i = 0; i < count; i++)
            {
                try
                {
                    PawnGenerationRequest req = new PawnGenerationRequest(
                        kind, faction, PawnGenerationContext.NonPlayer, tile: map.Tile,
                        forceGenerateNewPawn: true);
                    Pawn p = PawnGenerator.GeneratePawn(req);
                    if (p == null)
                    {
                        continue;
                    }
                    IntVec3 cell = CellFinder.RandomClosewalkCellNear(anchor, map, 24, c => c.Walkable(map) && !c.Fogged(map));
                    if (!cell.IsValid)
                    {
                        cell = anchor;
                    }
                    GenSpawn.Spawn(p, cell, map);
                    spawned.Add(p);
                }
                catch
                {
                }
            }
            if (spawned.Count > 0)
            {
                try
                {
                    if (faction != null)
                    {
                        LordJob_AssaultColony job = KenosesRaidGoals.CreateAssaultJob(faction, map);
                        LordMaker.MakeNewLord(faction, job, map, spawned);
                    }
                }
                catch
                {
                }
            }
            Log.Message("[Kenoses] Shaman zombies spawned: " + spawned.Count);
        }

        private static void LaunchScheduledRaid(KenosesShamanState st, KenosesWorldComp comp, Map map, int now)
        {
            Faction faction = KenosesWorldUtility.KenosesFaction;
            IncidentDef raidEnemy = IncidentDefOf.RaidEnemy;
            if (faction == null || raidEnemy == null || raidEnemy.Worker == null)
            {
                return;
            }
            IncidentParms parms = new IncidentParms
            {
                target = map,
                faction = faction,
                points = Mathf.Max(300f, st.points),
                forced = true
            };
            bool ok = false;
            try
            {
                ok = raidEnemy.Worker.TryExecute(parms);
            }
            catch (Exception ex)
            {
                Log.Error("[Kenoses] Shaman scheduled raid failed: " + ex);
            }
            // Extend the tail so the effects last 2 days after the actual raid start.
            if (ok)
            {
                st.endTick = Mathf.Max(st.endTick, now + KenosesConstants.ShamanAfterTicks);
            }
            Log.Message("[Kenoses] Shaman scheduled raid on " + map.Parent.LabelCap + " executed=" + ok);
            try
            {
                if (ok)
                {
                    Find.LetterStack.ReceiveLetter("KN_Shaman_RaidLetterTitle".Translate(), "KN_Shaman_RaidLetterText".Translate(), LetterDefOf.ThreatBig, map.Parent);
                }
            }
            catch
            {
            }
        }

        /// <summary>Small chance that a normal Kenoses raid is preceded by a random shaman event.</summary>
        public static void TryTriggerRandom(KenosesRaidPlan plan, Map map, KenosesWorldComp comp)
        {
            if (plan == null || map == null || comp == null || comp.ShamanStates == null)
            {
                return;
            }
            int now = GenTicks.TicksAbs;
            if (now < comp.NextShamanAutoTick)
            {
                return;
            }
            for (int i = 0; i < comp.ShamanStates.Count; i++)
            {
                if (comp.ShamanStates[i] != null && !comp.ShamanStates[i].finished)
                {
                    return; // do not stack/spam while another shaman event is active
                }
            }
            float roll = Rand.Value;
            int count;
            if (roll < ThreeEventChance)
            {
                count = 3;
            }
            else if (roll < ThreeEventChance + TwoEventChance)
            {
                count = 2;
            }
            else if (roll < ThreeEventChance + TwoEventChance + OneEventChance)
            {
                count = 1;
            }
            else
            {
                return;
            }
            comp.NextShamanAutoTick = now + Rand.RangeInclusive(AutoCooldownMinTicks, AutoCooldownMaxTicks);
            List<int> ids = PickRandomEvents(count);
            Start(comp, map, ids, Mathf.Max(350f, plan.originalPoints));
        }

        public static List<int> PickRandomEvents(int count)
        {
            List<int> pool = new List<int>();
            for (int i = 0; i < EventCount; i++)
            {
                pool.Add(i);
            }
            List<int> result = new List<int>();
            for (int i = 0; i < count && pool.Count > 0; i++)
            {
                int idx = Rand.Range(0, pool.Count);
                result.Add(pool[idx]);
                pool.RemoveAt(idx);
            }
            return result;
        }
    }
}
