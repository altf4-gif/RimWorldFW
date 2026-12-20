using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace Kenoses
{
    /// <summary>
    /// Visual boat marker that sails along a water path from the map edge to a landing spot near the
    /// colony, unloads infantry on the shore and disappears. Keeps the original VehicleDef graphic.
    /// </summary>
    public class KenosesBoatFlyover : Thing
    {
        private bool configured;
        private Faction faction;
        private string vehicleDefName;
        private List<Vector3> path = new List<Vector3>();
        private int waypoint;
        private float speed = 0.06f;
        private int troops;
        private string dropKindName;
        private Vector3 curPos;
        private Graphic boatGraphic;
        private Vector3 drawScale = Vector3.one;

        public void ConfigureBoat(string defName, Faction fac, List<Vector3> waterPath, int troopCount, string dropKind)
        {
            vehicleDefName = defName;
            faction = fac;
            path = waterPath ?? new List<Vector3>();
            troops = troopCount;
            dropKindName = dropKind;
            waypoint = 0;
            configured = path.Count > 0;
            if (configured)
            {
                curPos = path[0];
                ThingDef vd = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                if (vd != null && vd.graphicData != null)
                {
                    string texPath = vd.graphicData.texPath;
                    Shader shader = ShaderDatabase.Cutout;
                    boatGraphic = GraphicDatabase.Get<Graphic_Single>(texPath, shader, vd.graphicData.drawSize, KenosesVehiclePainter.Beige);
                }
            }
        }

        protected override void Tick()
        {
            base.Tick();
            if (!configured)
            {
                End();
                return;
            }
            Map map = Map;
            if (map == null)
            {
                End();
                return;
            }
            if (waypoint >= path.Count)
            {
                Arrive(map);
                return;
            }
            Vector3 target = path[waypoint];
            Vector3 delta = target - curPos;
            delta.y = 0f;
            float dist = delta.magnitude;
            float step = Mathf.Max(0.04f, speed);
            if (dist <= step)
            {
                curPos = target;
                waypoint++;
                if (waypoint >= path.Count)
                {
                    Arrive(map);
                }
            }
            else
            {
                curPos += delta / dist * step;
                curPos.y = 0f;
            }
        }

        private void Arrive(Map map)
        {
            try
            {
                IntVec3 landing = IntVec3.FromVector3(curPos);
                if (!landing.InBounds(map))
                {
                    landing = new IntVec3(Mathf.Clamp(landing.x, 2, map.Size.x - 3), 0, Mathf.Clamp(landing.z, 2, map.Size.z - 3));
                }
                if (faction != null)
                {
                    PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(string.IsNullOrEmpty(dropKindName) ? "KN_Legionary" : dropKindName);
                    if (kind == null)
                    {
                        kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("KN_Legionary");
                    }
                    List<Pawn> landed = new List<Pawn>();
                    int count = Mathf.Clamp(troops, 2, 10);
                    if (kind != null)
                    {
                        for (int i = 0; i < count; i++)
                        {
                            Pawn p;
                            try
                            {
                                PawnGenerationRequest req = new PawnGenerationRequest(
                                    kind, faction, PawnGenerationContext.NonPlayer, tile: map.Tile,
                                    forceGenerateNewPawn: true, mustBeCapableOfViolence: true);
                                p = PawnGenerator.GeneratePawn(req);
                            }
                            catch
                            {
                                p = null;
                            }
                            if (p == null)
                            {
                                continue;
                            }
                            IntVec3 cell;
                            if (!CellFinder.TryFindRandomCellNear(landing, map, 10, c => c.InBounds(map) && c.Walkable(map) && !c.GetTerrain(map).IsWater && !c.Fogged(map), out cell))
                            {
                                cell = CellFinder.RandomClosewalkCellNear(landing, map, 8, c => c.Walkable(map));
                            }
                            if (!cell.IsValid)
                            {
                                cell = landing;
                            }
                            try
                            {
                                GenSpawn.Spawn(p, cell, map, KenosesStrikeTargets.FacingToColony(map, cell));
                                landed.Add(p);
                            }
                            catch
                            {
                                p.Destroy(DestroyMode.Vanish);
                            }
                        }
                    }
                    if (landed.Count > 0)
                    {
                        try
                        {
                            LordJob_AssaultColony job = KenosesRaidGoals.CreateAssaultJob(faction, map);
                            LordMaker.MakeNewLord(faction, job, map, landed);
                        }
                        catch
                        {
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Boat landing failed: " + ex.Message, 0x4B424F4C);
            }
            End();
        }

        private void End()
        {
            configured = false;
            if (Spawned)
            {
                Destroy(DestroyMode.Vanish);
            }
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (!configured || boatGraphic == null)
            {
                return;
            }
            try
            {
                boatGraphic.Draw(curPos, Rot4.East, this);
            }
            catch
            {
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            // Transient visual marker.
        }
    }

    /// <summary>
    /// Boat raids (#25): finds a water route from the map edge to the colony shore and sails the
    /// picked boats along it, unloading infantry on arrival. Falls back to a real VehiclePawn when
    /// the map has no usable water route.
    /// </summary>
    public static class KenosesBoats
    {
        public static int Launch(KenosesRaidPlan plan, Faction faction, Map map, IntVec3 anchor, int count)
        {
            if (plan == null || faction == null || map == null || count <= 0)
            {
                return 0;
            }
            List<string> defs = KenosesVehiclePools.PickForPlan(map, plan, KenosesVehiclePool.Boat, Mathf.Clamp(count, 1, 20), KenosesMultipliers.Boats);
            if (defs == null || defs.Count == 0)
            {
                return 0;
            }
            ThingDef markerDef = DefDatabase<ThingDef>.GetNamedSilentFail("KenosesBoatMarker");
            IntVec3 colonyCell = IntVec3.FromVector3(KenosesStrikeTargets.ColonyCenter(map));
            int launched = 0;
            for (int i = 0; i < defs.Count; i++)
            {
                string defName = defs[i];
                List<IntVec3> route;
                IntVec3 landing;
                if (TryFindWaterRoute(map, colonyCell, i, out route, out landing))
                {
                    if (markerDef == null)
                    {
                        break;
                    }
                    try
                    {
                        List<Vector3> pts = new List<Vector3>();
                        // Subsample route into waypoints every few cells for smooth sailing.
                        for (int k = 0; k < route.Count; k += 3)
                        {
                            pts.Add(route[k].ToVector3Shifted());
                        }
                        pts.Add(landing.ToVector3Shifted());
                        Thing t = GenSpawn.Spawn(markerDef, route[0], map, WipeMode.Vanish);
                        KenosesBoatFlyover boat = t as KenosesBoatFlyover;
                        if (boat == null)
                        {
                            continue;
                        }
                        int troops = Rand.RangeInclusive(4, 7);
                        string kind = i % 3 == 2 ? "KN_Heavy" : "KN_Legionary";
                        boat.ConfigureBoat(defName, faction, pts, troops, kind);
                        launched++;
                    }
                    catch (Exception ex)
                    {
                        Log.WarningOnce("[Kenoses] Boat marker failed: " + ex.Message, 0x4B424D4B);
                    }
                }
                else
                {
                    // No water route: spawn a beige boat VehiclePawn near the anchor as a fallback.
                    IntVec3 spawnCell = anchor.IsValid ? anchor : colonyCell;
                    try
                    {
                        List<Pawn> spawned;
                        if (KenosesReflection.TrySpawnVehicles(faction, map, spawnCell, new[] { defName }, 1, true, out spawned, true) && spawned != null && spawned.Count > 0)
                        {
                            KenosesVehiclePainter.PaintAll(spawned);
                            try
                            {
                                LordJob_AssaultColony job = KenosesRaidGoals.CreateAssaultJob(faction, map);
                                LordMaker.MakeNewLord(faction, job, map, spawned);
                            }
                            catch
                            {
                            }
                            launched++;
                        }
                    }
                    catch
                    {
                    }
                }
            }
            return launched;
        }

        private static bool IsWaterCell(Map map, int x, int z)
        {
            if (x < 0 || z < 0 || x >= map.Size.x || z >= map.Size.z)
            {
                return false;
            }
            IntVec3 c = new IntVec3(x, 0, z);
            if (!c.InBounds(map) || c.Fogged(map))
            {
                return false;
            }
            TerrainDef t = c.GetTerrain(map);
            return t != null && (t.IsWater || t.IsRiver);
        }

        public static bool TryFindWaterRoute(Map map, IntVec3 colonyCell, int salt, out List<IntVec3> route, out IntVec3 landing)
        {
            route = new List<IntVec3>();
            landing = IntVec3.Invalid;
            int w = map.Size.x;
            int h = map.Size.z;
            bool[] water = new bool[w * h];
            int waterCount = 0;
            for (int x = 0; x < w; x++)
            {
                for (int z = 0; z < h; z++)
                {
                    if (IsWaterCell(map, x, z))
                    {
                        water[z * w + x] = true;
                        waterCount++;
                    }
                }
            }
            if (waterCount < 12)
            {
                return false;
            }
            int[] parent = new int[w * h];
            for (int i = 0; i < parent.Length; i++)
            {
                parent[i] = -2;
            }
            Queue<int> queue = new Queue<int>();
            const int edgeBand = 6;
            for (int x = 0; x < w; x++)
            {
                for (int z = 0; z < h; z++)
                {
                    if (!water[z * w + x])
                    {
                        continue;
                    }
                    if (x < edgeBand || z < edgeBand || x >= w - edgeBand || z >= h - edgeBand)
                    {
                        int idx = z * w + x;
                        // Randomize starting edge band a bit so multiple boats take different routes.
                        if (((x + z + salt * 7) % 3) != 0)
                        {
                            continue;
                        }
                        parent[idx] = -1;
                        queue.Enqueue(idx);
                    }
                }
            }
            if (queue.Count == 0)
            {
                for (int x = 0; x < w; x++)
                {
                    for (int z = 0; z < h; z++)
                    {
                        if (water[z * w + x] && (x < edgeBand || z < edgeBand || x >= w - edgeBand || z >= h - edgeBand))
                        {
                            int idx = z * w + x;
                            parent[idx] = -1;
                            queue.Enqueue(idx);
                        }
                    }
                }
            }
            if (queue.Count == 0)
            {
                return false;
            }
            int[] dx = { 1, -1, 0, 0 };
            int[] dz = { 0, 0, 1, -1 };
            int best = -1;
            float bestDist = float.MaxValue;
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                int cx = cur % w;
                int cz = cur / w;
                float d = Mathf.Sqrt((cx - colonyCell.x) * (cx - colonyCell.x) + (cz - colonyCell.z) * (cz - colonyCell.z));
                if (d < bestDist && HasShoreAccess(map, cx, cz))
                {
                    bestDist = d;
                    best = cur;
                }
                for (int dir = 0; dir < 4; dir++)
                {
                    int nx = cx + dx[dir];
                    int nz = cz + dz[dir];
                    if (nx < 0 || nz < 0 || nx >= w || nz >= h)
                    {
                        continue;
                    }
                    int ni = nz * w + nx;
                    if (!water[ni] || parent[ni] != -2)
                    {
                        continue;
                    }
                    parent[ni] = cur;
                    queue.Enqueue(ni);
                }
            }
            if (best < 0)
            {
                return false;
            }
            List<IntVec3> rev = new List<IntVec3>();
            int node = best;
            int guard = 0;
            while (node >= 0 && guard++ < w * h)
            {
                int nx = node % w;
                int nz = node / w;
                rev.Add(new IntVec3(nx, 0, nz));
                node = parent[node];
            }
            rev.Reverse();
            route = rev;
            landing = new IntVec3(best % w, 0, best / w);
            return route.Count > 0;
        }

        private static bool HasShoreAccess(Map map, int x, int z)
        {
            int w = map.Size.x;
            int h = map.Size.z;
            for (int d = -3; d <= 3; d++)
            {
                for (int e = -3; e <= 3; e++)
                {
                    int nx = x + d;
                    int nz = z + e;
                    if (nx < 0 || nz < 0 || nx >= w || nz >= h)
                    {
                        continue;
                    }
                    IntVec3 c = new IntVec3(nx, 0, nz);
                    if (c.Fogged(map) || c.GetTerrain(map).IsWater)
                    {
                        continue;
                    }
                    if (c.Walkable(map))
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
