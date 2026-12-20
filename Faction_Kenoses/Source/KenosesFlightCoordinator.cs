using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace Kenoses
{
    /// <summary>
    /// Drives real VehiclePawn aircraft (VVE planes and helicopters) with VRF's CompVehicleHover:
    /// spawns the aircraft at the map edge with a pilot and passengers seated inside, activates hover
    /// flight, drops the passengers at the target and sends the aircraft off the map.
    /// </summary>
    public class KenosesFlightCoordinator : Thing
    {
        private const int StageDelay = 0;
        private const int StageInbound = 1;
        private const int StageDeparting = 2;
        private const int StageDone = 3;

        private class Sortie : IExposable
        {
            public string defName;
            public bool airplane;
            public bool combat;
            public int delayTicks;
            public int elapsed;
            public int stage;
            public int dropTroops;
            public string dropKind;
            public float zLine;
            public float dropX;
            public Vector3 target;
            public Vector3 exitTarget;
            public bool dropped;
            public bool exitStarted;
            public Pawn vehicle;
            public List<int> pilotIds = new List<int>();
            public int passengerCount;
            public int overflowTroops;
            public int nextCombatTick;
            public int exitElapsed;
            // Evacuation sorties (large helicopters that land near the base to pick up soldiers).
            public bool evac;
            public IntVec3 evacCell;
            public int evacPhase;
            public int landingAttempts;
            public int nextLandingTryTick;
            public int landedTick;
            public int evacWaitTicks;
            public bool evacBoarding;
            public int boardPhaseStart;
            public int evacNextBoardTick;
            public int lastBoardTick;
            public int evacBoarded;
            public int evacTakeoffTryTick;

            public void ExposeData()
            {
                Scribe_Values.Look(ref defName, "defName");
                Scribe_Values.Look(ref airplane, "airplane", false);
                Scribe_Values.Look(ref combat, "combat", false);
                Scribe_Values.Look(ref delayTicks, "delayTicks", 0);
                Scribe_Values.Look(ref elapsed, "elapsed", 0);
                Scribe_Values.Look(ref stage, "stage", 0);
                Scribe_Values.Look(ref dropTroops, "dropTroops", 0);
                Scribe_Values.Look(ref dropKind, "dropKind");
                Scribe_Values.Look(ref zLine, "zLine", 0f);
                Scribe_Values.Look(ref dropX, "dropX", 0f);
                Scribe_Values.Look(ref target, "target");
                Scribe_Values.Look(ref exitTarget, "exitTarget");
                Scribe_Values.Look(ref dropped, "dropped", false);
                Scribe_Values.Look(ref exitStarted, "exitStarted", false);
                Scribe_References.Look(ref vehicle, "vehicle", false);
                Scribe_Collections.Look(ref pilotIds, "pilotIds", LookMode.Value);
                Scribe_Values.Look(ref passengerCount, "passengerCount", 0);
                Scribe_Values.Look(ref overflowTroops, "overflowTroops", 0);
                Scribe_Values.Look(ref nextCombatTick, "nextCombatTick", 0);
                Scribe_Values.Look(ref exitElapsed, "exitElapsed", 0);
                Scribe_Values.Look(ref evac, "evac", false);
                Scribe_Values.Look(ref evacCell, "evacCell", IntVec3.Invalid);
                Scribe_Values.Look(ref evacPhase, "evacPhase", 0);
                Scribe_Values.Look(ref landingAttempts, "landingAttempts", 0);
                Scribe_Values.Look(ref nextLandingTryTick, "nextLandingTryTick", 0);
                Scribe_Values.Look(ref landedTick, "landedTick", 0);
                Scribe_Values.Look(ref evacWaitTicks, "evacWaitTicks", 0);
                Scribe_Values.Look(ref evacBoarding, "evacBoarding", false);
                Scribe_Values.Look(ref boardPhaseStart, "boardPhaseStart", 0);
                Scribe_Values.Look(ref evacNextBoardTick, "evacNextBoardTick", 0);
                Scribe_Values.Look(ref lastBoardTick, "lastBoardTick", 0);
                Scribe_Values.Look(ref evacBoarded, "evacBoarded", 0);
                Scribe_Values.Look(ref evacTakeoffTryTick, "evacTakeoffTryTick", 0);
                if (Scribe.mode == LoadSaveMode.PostLoadInit && pilotIds == null)
                {
                    pilotIds = new List<int>();
                }
            }
        }

        private Faction faction;
        private List<Sortie> sorties = new List<Sortie>();
        private int age;
        private static bool warnedSpawn;
        private static bool warnedCrew;
        private static bool warnedExit;

        public static KenosesFlightCoordinator GetOrCreate(Map map, Faction faction)
        {
            if (map == null || faction == null)
            {
                return null;
            }
            try
            {
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("KenosesFlightCoordinator");
                if (def == null)
                {
                    return null;
                }
                KenosesFlightCoordinator existing = null;
                List<Thing> things = map.listerThings.ThingsOfDef(def);
                if (things != null)
                {
                    for (int i = 0; i < things.Count; i++)
                    {
                        KenosesFlightCoordinator c = things[i] as KenosesFlightCoordinator;
                        if (c != null)
                        {
                            existing = c;
                            break;
                        }
                    }
                }
                if (existing == null)
                {
                    Thing t = GenSpawn.Spawn(def, map.Center, map, WipeMode.Vanish);
                    existing = t as KenosesFlightCoordinator;
                }
                if (existing != null)
                {
                    existing.faction = faction;
                }
                return existing;
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Flight coordinator spawn failed: " + ex.Message, 0x4B46434C);
                return null;
            }
        }

        public bool AddPlaneSortie(string defName, int troops, string kind, bool combat, float zLine, float dropX, int delay)
        {
            Map map = Map;
            if (map == null || string.IsNullOrEmpty(defName))
            {
                return false;
            }
            Sortie s = new Sortie
            {
                defName = defName,
                airplane = true,
                combat = combat,
                delayTicks = Mathf.Max(0, delay),
                stage = StageDelay,
                dropTroops = combat ? 0 : Mathf.Max(0, troops),
                dropKind = string.IsNullOrEmpty(kind) ? "KN_Legionary" : kind,
                zLine = Mathf.Clamp(zLine, 8f, map.Size.z - 9f),
                dropX = Mathf.Clamp(dropX, map.Size.x * 0.25f, map.Size.x * 0.75f)
            };
            sorties.Add(s);
            age = 0;
            return true;
        }

        public bool AddHelicopterSortie(string defName, int troops, string kind, Vector3 target, float zHint, int delay)
        {
            Map map = Map;
            if (map == null || string.IsNullOrEmpty(defName))
            {
                return false;
            }
            float tx = Mathf.Clamp(target.x, 8f, map.Size.x - 9f);
            float tz = Mathf.Clamp(target.z, 8f, map.Size.z - 9f);
            // ~20% of large transport helicopters (100 seats) are evacuation sorties: instead of
            // dropping a small squad they land near the colony and pick up retreating soldiers.
            bool wantEvac = KenosesReflection.IsBigHelicopter(defName) && Rand.Chance(0.2f);
            Sortie s = new Sortie
            {
                defName = defName,
                airplane = false,
                combat = false,
                delayTicks = Mathf.Max(0, delay),
                stage = StageDelay,
                dropTroops = Mathf.Max(0, troops),
                dropKind = string.IsNullOrEmpty(kind) ? "KN_Legionary" : kind,
                zLine = zHint,
                target = new Vector3(tx, 0f, tz),
                evac = wantEvac,
                evacWaitTicks = wantEvac ? Rand.RangeInclusive(2400, 4200) : 0
            };
            sorties.Add(s);
            age = 0;
            return true;
        }

        protected override void Tick()
        {
            base.Tick();
            Map map = Map;
            if (map == null)
            {
                return;
            }
            age++;
            for (int i = sorties.Count - 1; i >= 0; i--)
            {
                Sortie s = sorties[i];
                if (s == null)
                {
                    sorties.RemoveAt(i);
                    continue;
                }
                try
                {
                    if (s.stage == StageDelay)
                    {
                        if (s.delayTicks > 0)
                        {
                            s.delayTicks--;
                        }
                        if (s.delayTicks <= 0)
                        {
                            StartSortie(s, map);
                        }
                    }
                    else if (s.stage == StageInbound)
                    {
                        TickInbound(s, map);
                    }
                    else if (s.stage == StageDeparting)
                    {
                        TickDeparting(s, map);
                    }
                }
                catch (Exception ex)
                {
                    Log.WarningOnce("[Kenoses] Flight sortie tick failed: " + ex.Message, 0x4B464954);
                    if (s.vehicle != null)
                    {
                        KenosesReflection.UnparkHoverAircraft(s.vehicle);
                    }
                    s.stage = StageDone;
                }
                if (s.stage == StageDone)
                {
                    sorties.RemoveAt(i);
                }
            }
            if (sorties.Count == 0 && age > 5)
            {
                Destroy(DestroyMode.Vanish);
            }
        }

        private void StartSortie(Sortie s, Map map)
        {
            s.elapsed = 0;
            s.dropped = false;
            s.exitStarted = false;
            s.vehicle = null;
            s.pilotIds.Clear();
            s.evacPhase = 0;
            s.evacCell = IntVec3.Invalid;
            s.landingAttempts = 0;
            s.nextLandingTryTick = 0;
            s.landedTick = 0;
            s.evacBoarding = false;
            s.boardPhaseStart = 0;
            s.evacNextBoardTick = 0;
            s.lastBoardTick = 0;
            s.evacBoarded = 0;
            s.evacTakeoffTryTick = 0;
            ThingDef vdef = DefDatabase<ThingDef>.GetNamedSilentFail(s.defName);
            if (vdef == null)
            {
                if (!warnedSpawn)
                {
                    warnedSpawn = true;
                    Log.WarningOnce("[Kenoses] Aircraft def not found: " + s.defName, 0x4B414445);
                }
                s.stage = StageDone;
                return;
            }
            if (s.evac && !s.airplane)
            {
                IntVec3 landingCell;
                if (TryFindEvacLandingSpot(map, vdef, out landingCell))
                {
                    s.evacCell = landingCell;
                    s.target = landingCell.ToVector3Shifted();
                }
                else
                {
                    s.evac = false;
                    s.evacCell = IntVec3.Invalid;
                }
            }
            IntVec3 cell = FindEntryCell(map, vdef, s.zLine);
            float laneZ = cell.z + 0.5f;
            if (s.airplane)
            {
                s.target = new Vector3(s.dropX, 0f, laneZ);
                s.exitTarget = new Vector3(map.Size.x - 1f, 0f, laneZ);
            }
            float speed = s.airplane ? 13.5f : 9.5f;
            Pawn vehicle = KenosesReflection.CreateHoverAircraft(vdef, faction, map, s.airplane, speed);
            if (vehicle == null)
            {
                if (!warnedSpawn)
                {
                    warnedSpawn = true;
                    Log.WarningOnce("[Kenoses] Real hover aircraft spawn failed for " + s.defName, 0x4B414653);
                }
                s.stage = StageDone;
                return;
            }
            List<Pawn> pilots = new List<Pawn>();
            List<Pawn> passengers = new List<Pawn>();
            int carriedTroops = s.evac ? 0 : s.dropTroops;
            KenosesReflection.FillHoverAircraftCrew(vehicle, faction, map, s.dropKind, carriedTroops, pilots, passengers);
            if (pilots.Count == 0)
            {
                if (!warnedCrew)
                {
                    warnedCrew = true;
                    Log.WarningOnce("[Kenoses] No pilot could be seated in " + s.defName, 0x4B414350);
                }
                KenosesReflection.DiscardUnspawnedAircraft(vehicle);
                s.stage = StageDone;
                return;
            }
            for (int i = 0; i < pilots.Count; i++)
            {
                if (pilots[i] != null)
                {
                    s.pilotIds.Add(pilots[i].thingIDNumber);
                }
            }
            s.passengerCount = passengers.Count;
            s.overflowTroops = s.evac ? 0 : Mathf.Max(0, s.dropTroops - passengers.Count);
            if (s.airplane && s.combat)
            {
                s.overflowTroops = 0;
            }
            try
            {
                Thing spawned = GenSpawn.Spawn(vehicle, cell, map, Rot4.East, WipeMode.Vanish, false);
                if (spawned != vehicle)
                {
                    KenosesReflection.DiscardUnspawnedAircraft(vehicle);
                    s.stage = StageDone;
                    return;
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Aircraft spawn at edge failed: " + ex.Message, 0x4B414553);
                KenosesReflection.DiscardUnspawnedAircraft(vehicle);
                s.stage = StageDone;
                return;
            }
            try
            {
                KenosesVehiclePainter.PaintDef(vehicle, s.defName);
            }
            catch
            {
            }
            KenosesReflection.ActivateHoverAircraft(vehicle);
            KenosesReflection.SetHoverAircraftTarget(vehicle, s.airplane ? s.exitTarget : s.target);
            s.vehicle = vehicle;
            s.stage = StageInbound;
            s.nextCombatTick = Rand.RangeInclusive(20, 45);
        }

        private void TickInbound(Sortie s, Map map)
        {
            s.elapsed++;
            Pawn vehicle = s.vehicle;
            if (!IsVehicleAlive(vehicle, map))
            {
                KenosesReflection.UnparkHoverAircraft(vehicle);
                s.stage = StageDone;
                return;
            }
            Vector3 pos = KenosesReflection.GetHoverAircraftRealPos(vehicle);
            if (s.evac)
            {
                TickEvac(s, map, vehicle, pos);
                return;
            }
            if (s.combat && s.elapsed >= s.nextCombatTick)
            {
                s.nextCombatTick = s.elapsed + Rand.RangeInclusive(12, 22);
                FireCombatPass(map, pos);
            }
            if (!s.dropped)
            {
                bool due;
                if (s.airplane)
                {
                    due = pos.x >= s.dropX || s.elapsed > 4200;
                }
                else
                {
                    float dx = pos.x - s.target.x;
                    float dz = pos.z - s.target.z;
                    due = (dx * dx + dz * dz) <= 25f || s.elapsed > 4500;
                }
                if (due)
                {
                    DropSortie(s, map, pos);
                    s.dropped = true;
                    if (!s.airplane)
                    {
                        BeginExit(s, map);
                        return;
                    }
                }
            }
            if (s.airplane && s.dropped && !s.exitStarted)
            {
                if (pos.x >= map.Size.x - 24f || s.elapsed > 4200)
                {
                    BeginExit(s, map);
                    return;
                }
            }
            if (s.elapsed > 5400 && !s.exitStarted)
            {
                if (!s.dropped)
                {
                    DropSortie(s, map, pos);
                    s.dropped = true;
                }
                BeginExit(s, map);
            }
        }

        private void BeginExit(Sortie s, Map map)
        {
            s.exitStarted = true;
            s.stage = StageDeparting;
            s.exitElapsed = 0;
            Pawn vehicle = s.vehicle;
            if (!IsVehicleAlive(vehicle, map))
            {
                s.stage = StageDone;
                return;
            }
            try
            {
                if (vehicle.mindState != null)
                {
                    vehicle.mindState.duty = null;
                }
                KenosesReflection.OrderHoverAircraftExit(vehicle);
            }
            catch (Exception ex)
            {
                if (!warnedExit)
                {
                    warnedExit = true;
                    Log.WarningOnce("[Kenoses] Aircraft exit command failed: " + ex.Message, 0x4B414558);
                }
            }
        }

        private void TickDeparting(Sortie s, Map map)
        {
            s.exitElapsed++;
            Pawn vehicle = s.vehicle;
            if (!IsVehicleAlive(vehicle, map))
            {
                KenosesReflection.UnparkHoverAircraft(vehicle);
                s.stage = StageDone;
                return;
            }
            Vector3 real = KenosesReflection.GetHoverAircraftRealPos(vehicle);
            bool atEdge = real.x <= 1.5f || real.x >= map.Size.x - 1.5f || real.z <= 1.5f || real.z >= map.Size.z - 1.5f;
            if (atEdge || s.exitElapsed > 2400)
            {
                KenosesReflection.UnparkHoverAircraft(vehicle);
                try
                {
                    if (vehicle.Spawned && vehicle.Map == map)
                    {
                        vehicle.DeSpawn(DestroyMode.Vanish);
                    }
                }
                catch
                {
                }
                s.vehicle = null;
                s.pilotIds.Clear();
                s.stage = StageDone;
            }
        }

        // ------------------------------------------------------------ evacuation sorties

        /// <summary>
        /// Large transport helicopter evacuation: flies to a free landing spot next to the colony,
        /// lands and parks there, boards nearby soldiers (up to the 100-seat capacity) once the raid
        /// starts retreating or after a waiting period, then takes off and leaves the map with them.
        /// </summary>
        private void TickEvac(Sortie s, Map map, Pawn vehicle, Vector3 pos)
        {
            int state = KenosesReflection.GetHoverAircraftState(vehicle);
            if (state < 0 || state == KenosesReflection.HoverStateCrashing)
            {
                KenosesReflection.UnparkHoverAircraft(vehicle);
                s.stage = StageDone;
                return;
            }
            if (s.evacPhase == 0)
            {
                if (state == KenosesReflection.HoverStateGrounded)
                {
                    s.evacPhase = 2;
                    s.landedTick = s.elapsed;
                    s.lastBoardTick = s.elapsed;
                    KenosesReflection.ParkHoverAircraft(vehicle);
                    Log.Message("[Kenoses] Evac helicopter " + s.defName + " landed near the base to pick up soldiers.");
                    return;
                }
                if (state == KenosesReflection.HoverStateLanding)
                {
                    return;
                }
                float dx = pos.x - s.target.x;
                float dz = pos.z - s.target.z;
                float distSq = dx * dx + dz * dz;
                bool atTarget = state == KenosesReflection.HoverStateHovering
                    && (s.evacCell.IsValid ? vehicle.Position == s.evacCell : distSq <= 4f);
                if (!atTarget)
                {
                    if (s.elapsed > 4200)
                    {
                        AbortEvac(s, map, pos);
                        return;
                    }
                    if (state == KenosesReflection.HoverStateHovering && s.elapsed >= s.nextLandingTryTick)
                    {
                        // Keep steering at the landing cell so the hover controller snaps Position onto it.
                        s.nextLandingTryTick = s.elapsed + 150;
                        KenosesReflection.SetHoverAircraftTarget(vehicle, s.target);
                    }
                    return;
                }
                if (s.elapsed < s.nextLandingTryTick)
                {
                    return;
                }
                s.landingAttempts++;
                s.nextLandingTryTick = s.elapsed + 90;
                if (KenosesReflection.StartHoverAircraftLanding(vehicle))
                {
                    return;
                }
                if (s.landingAttempts >= 6)
                {
                    AbortEvac(s, map, pos);
                    return;
                }
                // Landing rejected (unsafe spot): hold position over the target and retry shortly.
                KenosesReflection.SetHoverAircraftTarget(vehicle, s.target);
                return;
            }
            if (s.evacPhase == 1)
            {
                // Taking off before leaving with the collected soldiers.
                if (state == KenosesReflection.HoverStateHovering)
                {
                    BeginExit(s, map);
                    return;
                }
                if (state == KenosesReflection.HoverStateTakingOff)
                {
                    s.evacTakeoffTryTick = s.elapsed + 60;
                    return;
                }
                if (state == KenosesReflection.HoverStateGrounded && s.elapsed >= s.evacTakeoffTryTick)
                {
                    s.evacTakeoffTryTick = s.elapsed + 60;
                    KenosesReflection.StartHoverAircraftTakeoff(vehicle);
                }
                return;
            }
            // Phase 2: parked on the ground near the base, waiting for and collecting soldiers.
            if (state == KenosesReflection.HoverStateLanding)
            {
                return;
            }
            if (state != KenosesReflection.HoverStateGrounded)
            {
                KenosesReflection.UnparkHoverAircraft(vehicle);
                if (state == KenosesReflection.HoverStateHovering)
                {
                    if (s.landingAttempts >= 8)
                    {
                        BeginExit(s, map);
                        return;
                    }
                    s.evacPhase = 0;
                    s.nextLandingTryTick = s.elapsed + 60;
                }
                return;
            }
            bool retreat = KenosesRaidGoals.IsRaidRetreating(map, faction);
            if (!s.evacBoarding)
            {
                if (!retreat && s.evacWaitTicks > 0 && s.elapsed - s.landedTick < s.evacWaitTicks)
                {
                    return;
                }
                s.evacBoarding = true;
                s.boardPhaseStart = s.elapsed;
                s.lastBoardTick = s.elapsed;
            }
            int seats = KenosesReflection.GetHoverAircraftSeatCount(vehicle);
            if (seats <= 0)
            {
                seats = KenosesReflection.BigHelicopterSeats;
            }
            int aboard = KenosesReflection.GetHoverAircraftAboard(vehicle).Count;
            if (seats - aboard <= 0)
            {
                BeginEvacTakeoff(s, map, vehicle);
                return;
            }
            if (s.elapsed >= s.evacNextBoardTick)
            {
                s.evacNextBoardTick = s.elapsed + 15;
                float radius = retreat ? 60f : 38f;
                int boarded = BoardNearbySoldiers(s, map, vehicle, radius);
                if (boarded > 0)
                {
                    s.evacBoarded += boarded;
                    s.lastBoardTick = s.elapsed;
                }
            }
            aboard = KenosesReflection.GetHoverAircraftAboard(vehicle).Count;
            int idleFor = s.elapsed - s.lastBoardTick;
            int boardingFor = s.elapsed - s.boardPhaseStart;
            if (seats - aboard <= 0 || idleFor >= 600 || boardingFor >= 2700)
            {
                BeginEvacTakeoff(s, map, vehicle);
            }
        }

        private void BeginEvacTakeoff(Sortie s, Map map, Pawn vehicle)
        {
            KenosesReflection.UnparkHoverAircraft(vehicle);
            int state = KenosesReflection.GetHoverAircraftState(vehicle);
            if (state == KenosesReflection.HoverStateHovering)
            {
                BeginExit(s, map);
                return;
            }
            s.evacPhase = 1;
            s.evacTakeoffTryTick = s.elapsed;
            KenosesReflection.StartHoverAircraftTakeoff(vehicle);
            int aboard = KenosesReflection.GetHoverAircraftAboard(vehicle).Count;
            Log.Message("[Kenoses] Evac helicopter " + s.defName + " takes off with " + aboard + " people aboard.");
        }

        private void AbortEvac(Sortie s, Map map, Vector3 pos)
        {
            KenosesReflection.UnparkHoverAircraft(s.vehicle);
            s.evac = false;
            s.evacPhase = 0;
            s.dropped = true;
            s.overflowTroops = s.dropTroops;
            try
            {
                DropSortie(s, map, pos);
            }
            catch
            {
            }
            BeginExit(s, map);
        }

        private int BoardNearbySoldiers(Sortie s, Map map, Pawn vehicle, float radius)
        {
            if (s == null || map == null || vehicle == null || faction == null || map.mapPawns == null)
            {
                return 0;
            }
            int boarded = 0;
            try
            {
                float radiusSq = radius * radius;
                IntVec3 vpos = vehicle.Position;
                List<Pawn> pawns = map.mapPawns.PawnsInFaction(faction);
                List<KeyValuePair<float, Pawn>> near = new List<KeyValuePair<float, Pawn>>();
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn p = pawns[i];
                    if (p == null || !p.Spawned || p.Map != map || p.Dead || p.Destroyed)
                    {
                        continue;
                    }
                    if (p == vehicle || KenosesVehiclePools.IsVehiclePawn(p))
                    {
                        continue;
                    }
                    if (p.RaceProps == null || !p.RaceProps.Humanlike || p.Downed || p.IsPrisoner || p.InMentalState)
                    {
                        continue;
                    }
                    float d = p.Position.DistanceToSquared(vpos);
                    if (d > radiusSq)
                    {
                        continue;
                    }
                    near.Add(new KeyValuePair<float, Pawn>(d, p));
                }
                near.Sort(delegate(KeyValuePair<float, Pawn> a, KeyValuePair<float, Pawn> b)
                {
                    return a.Key.CompareTo(b.Key);
                });
                for (int i = 0; i < near.Count; i++)
                {
                    Pawn p = near[i].Value;
                    if (p == null || !p.Spawned || p.Map != map || p.Dead)
                    {
                        continue;
                    }
                    if (KenosesReflection.TryBoardPawn(vehicle, p))
                    {
                        boarded++;
                        if (KenosesReflection.GetHoverAircraftAboard(vehicle).Count >= KenosesReflection.GetHoverAircraftSeatCount(vehicle))
                        {
                            break;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Evac boarding failed: " + ex.Message, 0x4B455642);
            }
            return boarded;
        }

        private static bool TryFindEvacLandingSpot(Map map, ThingDef vdef, out IntVec3 spot)
        {
            spot = IntVec3.Invalid;
            if (map == null || vdef == null)
            {
                return false;
            }
            int sx = 9;
            int sz = 9;
            try
            {
                sx = Mathf.Max(3, vdef.size.x);
                sz = Mathf.Max(3, vdef.size.z);
            }
            catch
            {
            }
            Vector3 colony = KenosesStrikeTargets.ColonyCenter(map);
            IntVec3 colonyCell = new IntVec3(
                Mathf.Clamp(Mathf.RoundToInt(colony.x), 6, Mathf.Max(6, map.Size.x - 7)),
                0,
                Mathf.Clamp(Mathf.RoundToInt(colony.z), 6, Mathf.Max(6, map.Size.z - 7)));
            List<IntVec3> candidates = new List<IntVec3>();
            int startAngle = Rand.Range(0, 360);
            for (int r = 12; r <= 24; r += 2)
            {
                for (int a = 0; a < 360; a += 15)
                {
                    float rad = (startAngle + a) * Mathf.Deg2Rad;
                    IntVec3 c = colonyCell + new IntVec3(Mathf.RoundToInt(Mathf.Cos(rad) * r), 0, Mathf.RoundToInt(Mathf.Sin(rad) * r));
                    if (c.InBounds(map))
                    {
                        candidates.Add(c);
                    }
                }
            }
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = Rand.RangeInclusive(0, i);
                IntVec3 tmp = candidates[i];
                candidates[i] = candidates[j];
                candidates[j] = tmp;
            }
            for (int i = 0; i < candidates.Count; i++)
            {
                if (IsEvacLandingSpot(map, candidates[i], sx, sz))
                {
                    spot = candidates[i];
                    return true;
                }
            }
            return false;
        }

        private static bool IsEvacLandingSpot(Map map, IntVec3 center, int sx, int sz)
        {
            if (map == null || !center.InBounds(map))
            {
                return false;
            }
            // The vehicle snaps to a cardinal rotation before landing, so verify a square that
            // covers the occupied rect in any rotation (size.x x size.z or size.z x size.x).
            int side = Mathf.Max(1, Mathf.Max(sx, sz));
            CellRect rect = CellRect.CenteredOn(center, side, side);
            if (!rect.InBounds(map))
            {
                return false;
            }
            foreach (IntVec3 c in rect)
            {
                if (!c.InBounds(map) || c.Fogged(map) || c.Roofed(map) || !c.Walkable(map) || c.Impassable(map))
                {
                    return false;
                }
                TerrainDef terr = c.GetTerrain(map);
                if (terr == null || terr.passability == Traversability.Impassable || terr.pathCost >= 10000)
                {
                    return false;
                }
                string tn = terr.defName ?? "";
                if (tn.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0
                    || tn.IndexOf("Ocean", StringComparison.OrdinalIgnoreCase) >= 0
                    || tn.IndexOf("Marsh", StringComparison.OrdinalIgnoreCase) >= 0
                    || tn.IndexOf("River", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }
                if (c.GetEdifice(map) != null)
                {
                    return false;
                }
                List<Thing> things = map.thingGrid.ThingsListAt(c);
                for (int k = 0; k < things.Count; k++)
                {
                    Thing t = things[k];
                    if (t == null || t.def == null)
                    {
                        continue;
                    }
                    if (t is Pawn)
                    {
                        return false;
                    }
                    if (t.def.passability == Traversability.Impassable || t.def.category == ThingCategory.Building)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private void DropSortie(Sortie s, Map map, Vector3 pos)
        {
            List<Pawn> dropped = new List<Pawn>();
            Pawn vehicle = s.vehicle;
            if (vehicle != null && vehicle.Spawned && vehicle.Map == map)
            {
                List<Pawn> aboard = KenosesReflection.GetHoverAircraftAboard(vehicle);
                for (int i = 0; i < aboard.Count; i++)
                {
                    Pawn p = aboard[i];
                    if (p == null || p.Dead || p.Downed)
                    {
                        continue;
                    }
                    if (s.pilotIds.Contains(p.thingIDNumber))
                    {
                        continue;
                    }
                    try
                    {
                        KenosesReflection.DisembarkVehiclePawn(vehicle, p);
                    }
                    catch
                    {
                    }
                    if (p.Spawned && p.Map == map)
                    {
                        dropped.Add(p);
                    }
                }
            }
            IntVec3 center;
            if (s.airplane)
            {
                center = IntVec3.FromVector3(new Vector3(s.dropX, 0f, s.target.z));
            }
            else
            {
                center = IntVec3.FromVector3(new Vector3(s.target.x, 0f, s.target.z));
            }
            center.x = Mathf.Clamp(center.x, 12, Mathf.Max(12, map.Size.x - 13));
            center.z = Mathf.Clamp(center.z, 12, Mathf.Max(12, map.Size.z - 13));
            if (s.overflowTroops > 0)
            {
                PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(string.IsNullOrEmpty(s.dropKind) ? "KN_Legionary" : s.dropKind);
                if (kind == null)
                {
                    kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("KN_Legionary");
                }
                if (kind != null)
                {
                    List<Thing> things = new List<Thing>();
                    for (int i = 0; i < s.overflowTroops; i++)
                    {
                        Pawn p = GenerateRaidPawn(kind, faction, map);
                        if (p != null)
                        {
                            things.Add(p);
                        }
                    }
                    if (things.Count > 0)
                    {
                        try
                        {
                            KenosesAirdrop.DropParatroopers(things, map, center, 7);
                            for (int i = 0; i < things.Count; i++)
                            {
                                Pawn p = things[i] as Pawn;
                                if (p != null)
                                {
                                    dropped.Add(p);
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Log.WarningOnce("[Kenoses] Aircraft overflow drop failed: " + ex.Message, 0x4B414452);
                        }
                    }
                }
            }
            if (dropped.Count > 0 && faction != null)
            {
                try
                {
                    LordJob_AssaultColony job = KenosesRaidGoals.CreateAssaultJob(faction, map);
                    LordMaker.MakeNewLord(faction, job, map, dropped);
                }
                catch (Exception ex)
                {
                    Log.WarningOnce("[Kenoses] Aircraft troop lord failed: " + ex.Message, 0x4B41444C);
                }
            }
        }

        private void FireCombatPass(Map map, Vector3 pos)
        {
            try
            {
                Pawn target = null;
                if (Faction.OfPlayer != null && map.mapPawns != null)
                {
                    List<Pawn> playerPawns = map.mapPawns.PawnsInFaction(Faction.OfPlayer);
                    IntVec3 origin = IntVec3.FromVector3(pos);
                    for (int attempt = 0; attempt < 4 && playerPawns.Count > 0; attempt++)
                    {
                        Pawn p = playerPawns[Rand.Range(0, playerPawns.Count)];
                        if (p != null && p.Spawned && p.Map == map && p.Position.InHorDistOf(origin, 35f))
                        {
                            target = p;
                            break;
                        }
                    }
                }
                IntVec3 cell = target != null ? target.Position : IntVec3.Invalid;
                if (!cell.IsValid)
                {
                    if (!KenosesStrikeTargets.TryFindStrikeCell(map, out cell))
                    {
                        return;
                    }
                }
                GenExplosion.DoExplosion(cell, map, 1.8f, DamageDefOf.Bullet, null, 12, 0.4f);
            }
            catch
            {
            }
        }

        private static Pawn GenerateRaidPawn(PawnKindDef kind, Faction faction, Map map)
        {
            try
            {
                PawnGenerationRequest request = new PawnGenerationRequest(
                    kind, faction, PawnGenerationContext.NonPlayer, tile: map.Tile,
                    forceGenerateNewPawn: true, mustBeCapableOfViolence: true);
                return PawnGenerator.GeneratePawn(request);
            }
            catch
            {
                return null;
            }
        }

        private static bool IsVehicleAlive(Pawn vehicle, Map map)
        {
            return vehicle != null && !vehicle.Destroyed && !vehicle.Dead && vehicle.Spawned && vehicle.Map == map;
        }

        private static IntVec3 FindEntryCell(Map map, ThingDef vdef, float preferredZ)
        {
            CellRect proto = GenAdj.OccupiedRect(new IntVec3(0, 0, 0), Rot4.East, vdef.Size);
            int halfX = Mathf.Max(Mathf.Abs(proto.minX), Mathf.Abs(proto.maxX));
            int halfZ = Mathf.Max(Mathf.Abs(proto.minZ), Mathf.Abs(proto.maxZ));
            int x = Mathf.Clamp(halfX + 3, 3, Mathf.Max(3, map.Size.x / 4));
            int minZ = halfZ + 2;
            int maxZ = map.Size.z - halfZ - 3;
            if (maxZ < minZ)
            {
                minZ = maxZ = map.Size.z / 2;
            }
            int pref = Mathf.Clamp(Mathf.RoundToInt(preferredZ), minZ, maxZ);
            int bestZ = pref;
            int bestScore = int.MaxValue;
            for (int off = 0; off <= map.Size.z; off += 3)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    if (off == 0 && sign == 1)
                    {
                        continue;
                    }
                    int z = pref + sign * off;
                    if (z < minZ || z > maxZ)
                    {
                        continue;
                    }
                    int score = ScoreLane(map, vdef, new IntVec3(x, 0, z));
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestZ = z;
                    }
                }
                if (bestScore == 0)
                {
                    break;
                }
            }
            return new IntVec3(x, 0, bestZ);
        }

        private static int ScoreLane(Map map, ThingDef vdef, IntVec3 center)
        {
            int score = 0;
            CellRect rect = GenAdj.OccupiedRect(center, Rot4.East, vdef.Size);
            foreach (IntVec3 c in rect.Cells)
            {
                if (!c.InBounds(map))
                {
                    return 100000;
                }
                List<Thing> things = map.thingGrid.ThingsListAt(c);
                for (int i = 0; i < things.Count; i++)
                {
                    Thing t = things[i];
                    if (t == null)
                    {
                        continue;
                    }
                    if (t is Pawn)
                    {
                        score += 30;
                    }
                    else if (t is Building)
                    {
                        score += 25;
                    }
                    else if (t is Mineable)
                    {
                        score += 20;
                    }
                    else if (t.def != null && t.def.category == ThingCategory.Item)
                    {
                        score += 1;
                    }
                }
                try
                {
                    if (map.roofGrid.RoofAt(c) != null)
                    {
                        score += 6;
                    }
                }
                catch
                {
                }
            }
            return score;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref faction, "faction", false);
            Scribe_Collections.Look(ref sorties, "sorties", LookMode.Deep);
            Scribe_Values.Look(ref age, "age", 0);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (sorties == null)
                {
                    sorties = new List<Sortie>();
                }
                sorties.RemoveAll(s => s == null);
            }
        }
    }
}
