using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Kenoses
{
    /// <summary>
    /// Round 8: foothold construction materials are brought in by trucks. The trucks are spawned
    /// at the map edge (VRF entry point), drive to a drop cell next to the foothold, unload the
    /// material stacks as a depot and then drive back to the map edge and leave. If anything fails
    /// (no VRF, no truck spawned, truck lost or stuck) the caller falls back to a ground depot.
    /// </summary>
    public static class KenosesSupplyDelivery
    {
        private const BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        private const int ArriveRadius = 8;
        private const int ArriveTimeoutTicks = 1800;
        private const int LeaveTimeoutTicks = 1200;

        private static readonly string[] TruckDefNames =
        {
            "VVE_Mule", "VVE_Trawler", "VVE_Wagon", "VVE_Traveller", "VVE_Nomad"
        };

        private class Delivery
        {
            public Map map;
            public Pawn vehicle;
            public IntVec3 dropCell;
            public IntVec3 spot;
            public Faction faction;
            public Dictionary<ThingDef, int> totals;
            public int createdTick;
            public int lastJobTick;
            public bool unloading;
            public int leaveAtTick;
            public bool leaving;
            public IntVec3 edge;
            public int leaveDeadlineTick;
        }

        private static readonly List<Delivery> deliveries = new List<Delivery>();
        private static readonly HashSet<int> deliveryVehicleIds = new HashSet<int>();

        public static bool IsDeliveryVehicle(Pawn p)
        {
            return p != null && deliveryVehicleIds.Contains(p.thingIDNumber);
        }

        public static int Count { get { return deliveries.Count; } }

        public static bool TryStart(Map map, IntVec3 spot, IntVec3 approach, Vector3 dir, Faction faction, Dictionary<ThingDef, int> totals, out int trucks)
        {
            trucks = 0;
            if (map == null || faction == null || totals == null || totals.Count == 0)
            {
                return false;
            }
            try
            {
                List<ThingDef> pool = new List<ThingDef>();
                for (int i = 0; i < TruckDefNames.Length; i++)
                {
                    ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(TruckDefNames[i]);
                    if (def != null && def.GetType().FullName == "Vehicles.VehicleDef")
                    {
                        pool.Add(def);
                    }
                }
                if (pool.Count == 0)
                {
                    return false;
                }
                IntVec3 dropHint = approach;
                if (!dropHint.IsValid || !dropHint.InBounds(map))
                {
                    Vector3 center3 = spot.ToVector3Shifted();
                    Vector3 back = -dir;
                    back.y = 0f;
                    if (back.sqrMagnitude < 0.01f)
                    {
                        back = Vector3.back;
                    }
                    back.Normalize();
                    Vector3 dropPos = center3 + back * 22f;
                    dropHint = new IntVec3(Mathf.Clamp(Mathf.RoundToInt(dropPos.x), 4, map.Size.x - 5), 0, Mathf.Clamp(Mathf.RoundToInt(dropPos.z), 4, map.Size.z - 5));
                }
                IntVec3 dropCell = CellFinder.RandomClosewalkCellNear(dropHint, map, 6, c => c.InBounds(map) && c.Walkable(map) && !c.Fogged(map) && IsGoodDropCell(map, c));
                if (!dropCell.IsValid)
                {
                    dropCell = dropHint;
                }
                int itemUnits = 0;
                foreach (KeyValuePair<ThingDef, int> kv in totals)
                {
                    itemUnits += kv.Value;
                }
                int wanted = itemUnits > 900 ? 2 : 1;
                string[] defNames = new string[pool.Count > 1 ? 2 : 1];
                defNames[0] = (itemUnits > 400 ? pool[0] : pool[Rand.Range(0, pool.Count)]).defName;
                if (defNames.Length > 1)
                {
                    defNames[1] = pool[Rand.Range(0, pool.Count)].defName;
                }
                IntVec3 edge = ClosestEdgeCell(map, spot);
                List<Pawn> spawned;
                if (!KenosesReflection.TrySpawnVehicles(faction, map, edge, defNames, wanted, true, out spawned, false, null) || spawned == null || spawned.Count == 0)
                {
                    Log.WarningOnce("[Kenoses] Foothold supply trucks could not spawn at edge " + edge + " (defs: " + string.Join(",", defNames) + ").", 0x4B54524E);
                    return false;
                }
                int now = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
                for (int i = 0; i < spawned.Count; i++)
                {
                    Pawn v = spawned[i];
                    if (v == null || !v.Spawned)
                    {
                        continue;
                    }
                    try
                    {
                        KenosesVehiclePainter.Paint(v);
                    }
                    catch
                    {
                    }
                    Delivery d = new Delivery();
                    d.map = map;
                    d.vehicle = v;
                    d.dropCell = dropCell;
                    d.spot = spot;
                    d.faction = faction;
                    d.totals = i == 0 ? totals : new Dictionary<ThingDef, int>();
                    d.createdTick = now;
                    d.lastJobTick = now - 100;
                    deliveries.Add(d);
                    deliveryVehicleIds.Add(v.thingIDNumber);
                    GiveDriveJob(v, dropCell);
                    trucks++;
                }
                if (trucks > 0)
                {
                    Log.Message("[Kenoses] Foothold supplies: " + trucks + " truck(s) dispatched to " + dropCell + ".");
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Foothold truck delivery failed: " + (ex.InnerException ?? ex).Message, 0x4B54524B);
            }
            return trucks > 0;
        }

        public static void Tick(Map map)
        {
            if (map == null || deliveries.Count == 0)
            {
                return;
            }
            int now = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            for (int i = deliveries.Count - 1; i >= 0; i--)
            {
                Delivery d = deliveries[i];
                if (d == null || d.map != map)
                {
                    continue;
                }
                Pawn v = d.vehicle;
                bool gone = v == null || v.Destroyed || v.Dead || !v.Spawned || v.Map != map;
                if (gone)
                {
                    if (!d.unloading && d.totals != null && d.totals.Count > 0)
                    {
                        DropMaterials(d, d.dropCell, "truck lost");
                    }
                    if (v != null)
                    {
                        deliveryVehicleIds.Remove(v.thingIDNumber);
                    }
                    deliveries.RemoveAt(i);
                    continue;
                }
                if (!d.unloading)
                {
                    float dist = v.Position.DistanceTo(d.dropCell);
                    if (dist <= ArriveRadius || now - d.createdTick > ArriveTimeoutTicks)
                    {
                        if (d.totals != null && d.totals.Count > 0)
                        {
                            IntVec3 unload = IsGoodDropCell(d.map, v.Position) ? v.Position : d.dropCell;
                            DropMaterials(d, unload, dist <= ArriveRadius ? "arrived" : "timeout");
                        }
                        d.unloading = true;
                        d.leaveAtTick = now + Rand.Range(45, 110);
                    }
                    else if (now - d.lastJobTick > 50 && v.CurJobDef != JobDefOf.Goto)
                    {
                        GiveDriveJob(v, d.dropCell);
                        d.lastJobTick = now;
                    }
                }
                else if (!d.leaving)
                {
                    if (now >= d.leaveAtTick)
                    {
                        d.edge = ClosestEdgeCell(d.map, v.Position);
                        d.leaving = true;
                        d.leaveDeadlineTick = now + LeaveTimeoutTicks;
                        d.lastJobTick = now - 100;
                        GiveDriveJob(v, d.edge);
                    }
                }
                else
                {
                    float edgeDist = v.Position.DistanceTo(d.edge);
                    if (edgeDist <= 10f || now >= d.leaveDeadlineTick)
                    {
                        ForceRemoveVehicle(v);
                        deliveryVehicleIds.Remove(v.thingIDNumber);
                        deliveries.RemoveAt(i);
                    }
                    else if (now - d.lastJobTick > 50 && v.CurJobDef != JobDefOf.Goto)
                    {
                        GiveDriveJob(v, d.edge);
                        d.lastJobTick = now;
                    }
                }
            }
        }

        private static void DropMaterials(Delivery d, IntVec3 cell, string why)
        {
            int placed = 0;
            try
            {
                placed = KenosesFoothold.SpawnMaterialDepotAt(d.map, cell, 14f, d.faction, d.totals);
                if (placed == 0)
                {
                    placed = KenosesFoothold.SpawnMaterialDepotAt(d.map, d.spot, 48f, d.faction, d.totals);
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Foothold truck unload failed: " + (ex.InnerException ?? ex).Message, 0x4B54524C);
            }
            Log.Message("[Kenoses] Foothold supplies unloaded at " + cell + " (" + why + ", " + placed + " stacks).");
        }

        private static bool IsGoodDropCell(Map map, IntVec3 c)
        {
            if (map == null || !c.InBounds(map) || !c.Walkable(map))
            {
                return false;
            }
            List<Thing> things = map.thingGrid.ThingsListAt(c);
            for (int i = 0; i < things.Count; i++)
            {
                Thing t = things[i];
                if (t == null || t.def == null)
                {
                    continue;
                }
                if (t is Pawn || t.def.category == ThingCategory.Building)
                {
                    return false;
                }
            }
            return true;
        }

        private static IntVec3 ClosestEdgeCell(Map map, IntVec3 from)
        {
            int m = 5;
            int minX = m;
            int maxX = map.Size.x - 1 - m;
            int minZ = m;
            int maxZ = map.Size.z - 1 - m;
            int dxMin = Mathf.Abs(from.x - minX);
            int dxMax = Mathf.Abs(maxX - from.x);
            int dzMin = Mathf.Abs(from.z - minZ);
            int dzMax = Mathf.Abs(maxZ - from.z);
            int best = dxMin;
            IntVec3 cell = new IntVec3(minX, 0, Mathf.Clamp(from.z, minZ, maxZ));
            if (dxMax < best)
            {
                best = dxMax;
                cell = new IntVec3(maxX, 0, Mathf.Clamp(from.z, minZ, maxZ));
            }
            if (dzMin < best)
            {
                best = dzMin;
                cell = new IntVec3(Mathf.Clamp(from.x, minX, maxX), 0, minZ);
            }
            if (dzMax < best)
            {
                cell = new IntVec3(Mathf.Clamp(from.x, minX, maxX), 0, maxZ);
            }
            return cell;
        }

        private static void GiveDriveJob(Pawn vehicle, IntVec3 dest)
        {
            if (vehicle == null || vehicle.jobs == null || !vehicle.Spawned)
            {
                return;
            }
            try
            {
                Job job = JobMaker.MakeJob(JobDefOf.Goto, dest);
                job.locomotionUrgency = LocomotionUrgency.Jog;
                job.expiryInterval = 0;
                job.checkOverrideOnExpire = false;
                vehicle.jobs.StartJob(job, JobCondition.InterruptForced);
            }
            catch
            {
            }
        }

        private static void ForceRemoveVehicle(Pawn vehicle)
        {
            if (vehicle == null)
            {
                return;
            }
            bool done = false;
            try
            {
                if (vehicle.Spawned)
                {
                    Type ph = AccessTools.TypeByName("Vehicles.PathingHelper");
                    MethodInfo m = null;
                    if (ph != null)
                    {
                        MethodInfo[] methods = ph.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                        for (int i = 0; i < methods.Length; i++)
                        {
                            if (methods[i].Name == "ExitMapForVehicle" && methods[i].GetParameters().Length == 2)
                            {
                                m = methods[i];
                                break;
                            }
                        }
                    }
                    if (m != null)
                    {
                        Job exitJob = JobMaker.MakeJob(JobDefOf.Goto, ClosestEdgeCell(vehicle.Map, vehicle.Position));
                        exitJob.failIfCantJoinOrCreateCaravan = false;
                        m.Invoke(null, new object[] { vehicle, exitJob });
                        done = vehicle.Destroyed || !vehicle.Spawned;
                    }
                }
                else
                {
                    done = true;
                }
            }
            catch
            {
                done = false;
            }
            if (!done)
            {
                try
                {
                    if (vehicle.Spawned)
                    {
                        vehicle.DeSpawn(DestroyMode.Vanish);
                    }
                }
                catch
                {
                }
            }
        }
    }
}
