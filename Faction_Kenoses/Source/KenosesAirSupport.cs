using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;
using Verse.Sound;

namespace Kenoses
{
    /// <summary>
    /// Transient aircraft marker drawn with the VVE/Alpha Vehicles plane or helicopter texture.
    /// Planes cross the map from left to right (transport planes drop paratroopers, the Toad makes
    /// a combat pass) and disappear behind the right edge. Helicopters fly in from the raid column's
    /// edge, drop infantry near the colony and either land as real beige VehiclePawns or fly away
    /// when there is no room to land.
    /// </summary>
    public class KenosesFlyoverThing : Thing
    {
        private bool configured;
        private Vector3 curPos;
        private Vector3 startPos;
        private Vector3 endPos;
        private int durationTicks;
        private int elapsed;
        private int delayTicks;

        private string vehicleDefName;
        private string soundDefName;
        private string dropKindName;
        private Faction faction;
        private bool isHelicopter;
        private bool combatPass;
        private bool heliArrived;
        private int dropTroops;
        private int droppedTroops;
        private int nextDropTick;
        private int nextCombatTick;
        private int dropInterval;
        private Color tint = Color.white;
        private Graphic graphic;
        private Sustainer sustainer;
        private bool soundStarted;
        private float bobPhase;
        private float baseAltitude;

        public override Vector3 DrawPos
        {
            get
            {
                if (configured)
                {
                    // Airborne: the aircraft floats above the ground and gently bobs in flight.
                    float bob = Mathf.Sin(bobPhase) * 0.10f;
                    return new Vector3(curPos.x, baseAltitude + bob, curPos.z);
                }
                return base.DrawPos;
            }
        }

        public override Color DrawColor
        {
            get { return tint; }
        }

        public override Color DrawColorTwo
        {
            get { return Color.Lerp(tint, Color.black, 0.4f); }
        }

        public void ConfigurePlane(string vehicleDef, string sound, Faction fac, int troops, string dropKind, bool combat, int delay, Vector3 from, Vector3 to, int duration)
        {
            vehicleDefName = vehicleDef;
            soundDefName = sound;
            faction = fac;
            dropTroops = Mathf.Max(0, troops);
            dropKindName = dropKind;
            combatPass = combat;
            delayTicks = Mathf.Max(0, delay);
            isHelicopter = false;
            startPos = from;
            endPos = to;
            curPos = from;
            durationTicks = Mathf.Max(120, duration);
            nextCombatTick = 15;
            nextDropTick = Mathf.Max(10, durationTicks * 22 / 100);
            dropInterval = Mathf.Max(6, Mathf.Max(1, durationTicks * 58 / 100) / Mathf.Max(1, (dropTroops + 1) / 2));
            tint = KenosesVehiclePainter.PickColor(vehicleDef);
            baseAltitude = 1.35f;
            bobPhase = Rand.Range(0f, 6.28f);
            InitGraphic();
            configured = graphic != null;
        }

        public void ConfigureHelicopter(string vehicleDef, string sound, Faction fac, Vector3 from, Vector3 to, float speed, int troops, string dropKind)
        {
            vehicleDefName = vehicleDef;
            soundDefName = sound;
            faction = fac;
            startPos = from;
            endPos = to;
            curPos = from;
            dropTroops = Mathf.Max(0, troops);
            dropKindName = dropKind;
            isHelicopter = true;
            combatPass = false;
            tint = KenosesVehiclePainter.PickColor(vehicleDef);
            baseAltitude = 1.8f;
            bobPhase = Rand.Range(0f, 6.28f);
            float dist = Vector3.Distance(from, to);
            durationTicks = Mathf.Max(120, Mathf.RoundToInt(dist / Mathf.Max(0.01f, speed)));
            nextCombatTick = 20;
            InitGraphic();
            configured = graphic != null;
        }

        private void InitGraphic()
        {
            try
            {
                ThingDef vdef = DefDatabase<ThingDef>.GetNamedSilentFail(vehicleDefName);
                if (vdef == null || vdef.graphicData == null)
                {
                    return;
                }
                Color c1 = KenosesVehiclePainter.PickColor(vehicleDefName);
                Color c2 = Color.Lerp(c1, Color.black, 0.4f);
                Color c3 = Color.Lerp(c1, Color.white, 0.5f);
                KenosesAircraftGraphic air = new KenosesAircraftGraphic();
                air.Setup(vdef, c1, c2, c3);
                graphic = air;
            }
            catch
            {
                graphic = null;
            }
        }

        protected override void Tick()
        {
            base.Tick();
            if (!configured)
            {
                // Marker loaded from a save without its runtime configuration: clean up shortly.
                if (this.IsHashIntervalTick(30))
                {
                    Destroy(DestroyMode.Vanish);
                }
                return;
            }
            bobPhase += 0.09f;
            if (bobPhase > 6.2831855f)
            {
                bobPhase -= 6.2831855f;
            }
            if (delayTicks > 0)
            {
                delayTicks--;
                return;
            }
            if (isHelicopter)
            {
                TickHelicopter();
            }
            else
            {
                TickPlane();
            }
        }

        private void TickPlane()
        {
            elapsed++;
            float t = Mathf.Clamp01(elapsed / (float)Mathf.Max(1, durationTicks));
            curPos = Vector3.Lerp(startPos, endPos, t);
            MaintainSound();

            if (faction != null && dropTroops > 0 && !combatPass && dropInterval > 0 && elapsed >= nextDropTick)
            {
                nextDropTick = elapsed + dropInterval;
                int batch = Rand.RangeInclusive(1, 2);
                TryDropTroops(batch);
            }
            if (combatPass && elapsed >= nextCombatTick)
            {
                nextCombatTick = elapsed + Rand.RangeInclusive(12, 22);
                FireCombatPass();
            }
            if (t >= 1f || elapsed > durationTicks + 20)
            {
                End();
            }
        }

        private void TickHelicopter()
        {
            elapsed++;
            if (!heliArrived)
            {
                float t = Mathf.Clamp01(elapsed / (float)Mathf.Max(1, durationTicks));
                curPos = Vector3.Lerp(startPos, endPos, t);
                MaintainSound();
                if (t >= 1f)
                {
                    heliArrived = true;
                    OnHelicopterArrived();
                    // If landing failed we continue towards an off-map exit point.
                    float dist = Vector3.Distance(startPos, endPos);
                    durationTicks = Mathf.Max(120, Mathf.RoundToInt(dist / 0.07f));
                    elapsed = 0;
                }
                return;
            }
            float tt = Mathf.Clamp01(elapsed / (float)Mathf.Max(1, durationTicks));
            Vector3 exitDir = (endPos - startPos);
            if (exitDir.sqrMagnitude < 0.01f)
            {
                exitDir = Vector3.right;
            }
            Vector3 exitPoint = endPos + exitDir.normalized * 14f;
            curPos = Vector3.Lerp(endPos, exitPoint, tt);
            MaintainSound();
            if (tt >= 1f)
            {
                End();
            }
        }

        private void OnHelicopterArrived()
        {
            Map map = Map;
            if (map == null || faction == null)
            {
                return;
            }
            // Unload infantry near the landing spot.
            try
            {
                int troops = Mathf.Clamp(dropTroops, 2, 8);
                List<Pawn> dropped = new List<Pawn>();
                PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(string.IsNullOrEmpty(dropKindName) ? "KN_Legionary" : dropKindName);
                if (kind == null)
                {
                    kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("KN_Legionary");
                }
                if (kind != null)
                {
                    for (int i = 0; i < troops; i++)
                    {
                        Pawn p = GenerateRaidPawn(kind, faction, map);
                        if (p == null)
                        {
                            continue;
                        }
                        IntVec3 cell = CellFinder.RandomClosewalkCellNear(IntVec3.FromVector3(endPos), map, 7, c => c.Walkable(map));
                        GenSpawn.Spawn(p, cell, map, KenosesStrikeTargets.FacingToColony(map, cell));
                        dropped.Add(p);
                    }
                }
                if (dropped.Count > 0)
                {
                    try
                    {
                        LordJob_AssaultColony job = KenosesRaidGoals.CreateAssaultJob(faction, map);
                        LordMaker.MakeNewLord(faction, job, map, dropped);
                    }
                    catch
                    {
                    }
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Helicopter infantry drop failed: " + ex.Message, 0x4B484944);
            }
            // Try to land as a real (beige) VehiclePawn.
            bool landed = false;
            try
            {
                IntVec3 landingCell = IntVec3.FromVector3(endPos);
                if (landingCell.InBounds(map))
                {
                    List<Pawn> spawned;
                    Rot4 face = KenosesStrikeTargets.FacingToColony(map, landingCell);
                    if (KenosesReflection.TrySpawnVehicles(faction, map, landingCell, new[] { vehicleDefName }, 1, true, out spawned, false, face) && spawned != null && spawned.Count > 0)
                    {
                        KenosesVehiclePainter.PaintAll(spawned);
                        landed = true;
                        if (!KenosesReflection.TryCreateVrfLord(faction, map, spawned, 30000))
                        {
                            // No VRF: attach the vehicle to a temporary assault lord so it is not idle.
                            try
                            {
                                LordJob_AssaultColony job = KenosesRaidGoals.CreateAssaultJob(faction, map);
                                LordMaker.MakeNewLord(faction, job, map, spawned);
                            }
                            catch
                            {
                            }
                        }
                    }
                }
            }
            catch
            {
                landed = false;
            }
            if (landed)
            {
                End();
            }
            // else: stay configured, TickHelicopter flies out and destroys the marker.
        }

        private void TryDropTroops(int batch)
        {
            Map map = Map;
            if (map == null || faction == null || droppedTroops >= dropTroops)
            {
                return;
            }
            int count = Mathf.Min(batch, dropTroops - droppedTroops);
            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(string.IsNullOrEmpty(dropKindName) ? "KN_Legionary" : dropKindName);
            if (kind == null)
            {
                kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("KN_Legionary");
            }
            if (kind == null)
            {
                return;
            }
            List<Thing> things = new List<Thing>();
            for (int i = 0; i < count; i++)
            {
                Pawn p = GenerateRaidPawn(kind, faction, map);
                if (p != null)
                {
                    things.Add(p);
                }
            }
            if (things.Count == 0)
            {
                return;
            }
            droppedTroops += things.Count;
            IntVec3 center = IntVec3.FromVector3(curPos);
            if (center.x < 12) center.x = 12;
            if (center.z < 12) center.z = 12;
            if (center.x > map.Size.x - 13) center.x = map.Size.x - 13;
            if (center.z > map.Size.z - 13) center.z = map.Size.z - 13;
            try
            {
                // Round 7: paratroopers under parachutes (Vehicle Framework AirdropSkyfaller), no drop pods.
                KenosesAirdrop.DropParatroopers(things, map, center, 9);
                // Assign the dropped pawns to their own assault group.
                List<Pawn> pawns = new List<Pawn>();
                for (int i = 0; i < things.Count; i++)
                {
                    if (things[i] is Pawn p)
                    {
                        pawns.Add(p);
                    }
                }
                if (pawns.Count > 0)
                {
                    LordJob_AssaultColony job = KenosesRaidGoals.CreateAssaultJob(faction, map);
                    LordMaker.MakeNewLord(faction, job, map, pawns);
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Air drop failed: " + ex.Message, 0x4B414452);
            }
        }

        private void FireCombatPass()
        {
            Map map = Map;
            if (map == null)
            {
                return;
            }
            try
            {
                Pawn target = null;
                if (Faction.OfPlayer != null && map.mapPawns != null)
                {
                    List<Pawn> playerPawns = map.mapPawns.PawnsInFaction(Faction.OfPlayer);
                    for (int attempt = 0; attempt < 4 && playerPawns.Count > 0; attempt++)
                    {
                        Pawn p = playerPawns[Rand.Range(0, playerPawns.Count)];
                        if (p != null && p.Spawned && p.Map == map && p.Position.InHorDistOf(IntVec3.FromVector3(curPos), 35f))
                        {
                            target = p;
                            break;
                        }
                    }
                }
                IntVec3 cell = target != null ? target.Position : IntVec3.Invalid;
                if (!cell.IsValid)
                {
                    if (KenosesStrikeTargets.TryFindStrikeCell(map, out cell))
                    {
                    }
                    else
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

        private void MaintainSound()
        {
            Map map = Map;
            if (map == null)
            {
                return;
            }
            IntVec3 cell = IntVec3.FromVector3(curPos);
            if (!cell.InBounds(map))
            {
                return;
            }
            try
            {
                if (!soundStarted && !string.IsNullOrEmpty(soundDefName))
                {
                    SoundDef def = DefDatabase<SoundDef>.GetNamedSilentFail(soundDefName);
                    if (def != null)
                    {
                        sustainer = SoundStarter.TrySpawnSustainer(def, SoundInfo.InMap(new TargetInfo(cell, map), MaintenanceType.PerTick));
                        soundStarted = true;
                    }
                }
                if (sustainer != null)
                {
                    sustainer.Maintain();
                }
            }
            catch
            {
            }
        }

        private void End()
        {
            try
            {
                if (sustainer != null)
                {
                    sustainer.End();
                    sustainer = null;
                }
            }
            catch
            {
            }
            if (Spawned)
            {
                Destroy(DestroyMode.Vanish);
            }
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (!configured || graphic == null)
            {
                return;
            }
            try
            {
                graphic.Draw(drawLoc, Rot4.East, this);
            }
            catch
            {
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            // Transient visual: never persisted; if saved mid-flight the marker disappears on load.
        }
    }

    /// <summary>Launches plane sorties (#24) and helicopter flights (base #17) and computes their paths.</summary>
    public static class KenosesAirSupport
    {
        private static bool soundWarned;

        public static ThingDef MarkerDef
        {
            get { return DefDatabase<ThingDef>.GetNamedSilentFail("KenosesFlyover"); }
        }

        public static string PlaneSoundDef(string defName)
        {
            switch (defName)
            {
                case "VVE_Frog":
                case "VVE_Toad":
                    return "VVE_VehicleEngineRocket";
                default:
                    return "VVE_VehicleRotorAirplane";
            }
        }

        public static string HelicopterSoundDef(string defName)
        {
            switch (defName)
            {
                case "VVE_Cherokee":
                    return "VVE_VehicleEngineHeavy";
                case "VVE_Louie":
                    return "VVE_VehicleRotorHeavyHelicopter";
                case "VVE_Mosquito":
                    return "VVE_VehicleRotorHelicopter";
                case "JAHV_Avenger":
                    return "VVE_VehicleRotorHelicopter";
                default:
                    return "VVE_VehicleRotorHelicopter";
            }
        }

        /// <summary>
        /// Launches 1-3 transport/combat plane sorties from the Desant pool (left to right across the map).
        /// </summary>
        public static int LaunchPlanes(KenosesRaidPlan plan, Faction faction, Map map, int aircraftRoll)
        {
            if (plan == null || faction == null || map == null)
            {
                return 0;
            }
            int roll = Mathf.Clamp(aircraftRoll, 1, 24);
            int flights = Mathf.Clamp(Mathf.CeilToInt(roll / 6f), 1, 3);
            List<string> defs = KenosesVehiclePools.PickForPlan(map, plan, KenosesVehiclePool.Desant, flights, KenosesMultipliers.Desant);
            if (defs == null || defs.Count == 0)
            {
                return 0;
            }
            int launched = 0;
            Vector3 colony = KenosesStrikeTargets.ColonyCenter(map);
            KenosesFlightCoordinator coord = KenosesReflection.HoverAircraftAvailable ? KenosesFlightCoordinator.GetOrCreate(map, faction) : null;
            float z = map.Size.z * Rand.Range(0.35f, 0.65f);
            for (int i = 0; i < defs.Count; i++)
            {
                string defName = defs[i];
                bool combat = defName == "VVE_Toad";
                int normalDrop = Mathf.Clamp(Mathf.CeilToInt(roll * Rand.RangeInclusive(3, 5) / (float)defs.Count), 4, 24);
                int troops = combat ? 0 : KenosesVehiclePools.DropCountForPlane(defName, plan, normalDrop);
                string kind = (i % 3 == 2) ? "KN_Heavy" : "KN_Legionary";
                int delay = i * Rand.RangeInclusive(140, 280);
                float zLine = Mathf.Clamp(z + Rand.Range(-6f, 6f), 8f, map.Size.z - 9f);
                if (coord != null && coord.AddPlaneSortie(defName, troops, kind, combat, zLine, colony.x, delay))
                {
                    launched++;
                    continue;
                }
                if (SpawnPlane(map, faction, defName, zLine, troops, kind, combat, delay))
                {
                    launched++;
                }
            }
            return launched;
        }

        private static bool SpawnPlane(Map map, Faction faction, string defName, float z, int troops, string dropKind, bool combat, int delay)
        {
            try
            {
                ThingDef marker = MarkerDef;
                if (marker == null)
                {
                    WarnOnce("marker def KenosesFlyover missing");
                    return false;
                }
                IntVec3 spawnCell = new IntVec3(2, 0, Mathf.Clamp(Mathf.RoundToInt(z), 2, map.Size.z - 3));
                Thing t = GenSpawn.Spawn(marker, spawnCell, map, WipeMode.Vanish);
                KenosesFlyoverThing fly = t as KenosesFlyoverThing;
                if (fly == null)
                {
                    if (t != null) t.Destroy(DestroyMode.Vanish);
                    return false;
                }
                float startX = -5f;
                float endX = map.Size.x + 5f;
                float dist = endX - startX;
                float speed = 0.17f;
                int duration = Mathf.Max(240, Mathf.RoundToInt(dist / speed));
                // Configure via a small helper because start/end are private.
                fly.ConfigurePlane(defName, PlaneSoundDef(defName), faction, troops, dropKind, combat, delay,
                    new Vector3(startX, 0f, z), new Vector3(endX, 0f, z), duration);
                return true;
            }
            catch (Exception ex)
            {
                WarnOnce("plane spawn failed: " + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// Replaces parked helicopters: each helicopter flies in from the raid column edge towards the
        /// colony, drops infantry and tries to land as a real VehiclePawn near the colony.
        /// </summary>
        public static int LaunchHelicopters(KenosesRaidPlan plan, Faction faction, Map map, IntVec3 anchor, int count)
        {
            if (plan == null || faction == null || map == null || count <= 0)
            {
                return 0;
            }
            List<string> defs = KenosesVehiclePools.PickForPlan(map, plan, KenosesVehiclePool.Helicopter, Mathf.Clamp(count, 1, 20), KenosesMultipliers.Helicopters);
            if (defs == null || defs.Count == 0)
            {
                return 0;
            }
            int launched = 0;
            Vector3 colony = KenosesStrikeTargets.ColonyCenter(map);
            Vector3 fromAnchor = anchor.IsValid ? anchor.ToVector3Shifted() : new Vector3(4f, 0f, map.Size.z * 0.5f);
            Vector3 dir = colony - fromAnchor;
            if (dir.sqrMagnitude < 1f)
            {
                dir = Vector3.right;
            }
            dir.y = 0f;
            dir.Normalize();
            Vector3 outside = colony - dir * (Mathf.Max(map.Size.x, map.Size.z) * 0.75f);
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            KenosesFlightCoordinator coord = KenosesReflection.HoverAircraftAvailable ? KenosesFlightCoordinator.GetOrCreate(map, faction) : null;
            for (int i = 0; i < defs.Count; i++)
            {
                string defName = defs[i];
                int troops = Rand.RangeInclusive(3, 4);
                string kind = i % 3 == 2 ? "KN_Heavy" : "KN_Legionary";
                if (coord != null)
                {
                    float spread = (i - (defs.Count - 1) * 0.5f) * 5.5f;
                    Vector3 dropPoint = colony - dir * Rand.Range(11f, 16f) + side * (spread + Rand.Range(-1.5f, 1.5f));
                    IntVec3 targetCell = ClampCell(map, IntVec3.FromVector3(dropPoint));
                    int delay = i * Rand.RangeInclusive(90, 170);
                    float zHint = Mathf.Clamp(map.Size.z * Rand.Range(0.35f, 0.65f), 8f, map.Size.z - 9f);
                    if (coord.AddHelicopterSortie(defName, troops, kind, targetCell.ToVector3Shifted(), zHint, delay))
                    {
                        launched++;
                        continue;
                    }
                }
                Vector3 start = outside + Vector3.Cross(Vector3.up, dir) * Rand.Range(-10f, 10f);
                // Landing zone: 12-18 cells from the colony centre along the approach direction.
                Vector3 landingTarget = colony - dir * Rand.Range(12f, 18f);
                IntVec3 landingCell = ClampCell(map, IntVec3.FromVector3(landingTarget));
                try
                {
                    ThingDef marker = MarkerDef;
                    if (marker == null)
                    {
                        WarnOnce("marker def KenosesFlyover missing");
                        return launched;
                    }
                    IntVec3 spawnCell = ClampCell(map, IntVec3.FromVector3(start));
                    spawnCell = ClampCell(map, new IntVec3(Mathf.Clamp(spawnCell.x, 2, map.Size.x - 3), 0, Mathf.Clamp(spawnCell.z, 2, map.Size.z - 3)));
                    Thing t = GenSpawn.Spawn(marker, spawnCell, map, WipeMode.Vanish);
                    KenosesFlyoverThing fly = t as KenosesFlyoverThing;
                    if (fly == null)
                    {
                        continue;
                    }
                    fly.ConfigureHelicopter(defName, HelicopterSoundDef(defName), faction, start, landingCell.ToVector3Shifted(), 0.075f, troops, kind);
                    launched++;
                }
                catch (Exception ex)
                {
                    WarnOnce("helicopter spawn failed: " + ex.Message);
                }
            }
            return launched;
        }

        private static IntVec3 ClampCell(Map map, IntVec3 c)
        {
            c.x = Mathf.Clamp(c.x, 2, map.Size.x - 3);
            c.z = Mathf.Clamp(c.z, 2, map.Size.z - 3);
            c.y = 0;
            return c;
        }

        private static void WarnOnce(string message)
        {
            if (!soundWarned)
            {
                soundWarned = true;
                Log.Warning("[Kenoses] Air support: " + message);
            }
        }
    }
}
