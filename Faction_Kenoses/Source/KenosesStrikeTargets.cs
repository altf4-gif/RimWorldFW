using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Kenoses
{
    /// <summary>
    /// Raid targeting helpers: ground forces arrive from a random map edge, while scripted
    /// shelling and IRBM strikes only hit the outskirts ring outside the colony buildings
    /// (never the colony centre, map.Center or the colonists themselves). Falls back to a
    /// band along the map edge when no ring cell is available.
    /// </summary>
    public static class KenosesStrikeTargets
    {
        private const float RingInner = 7f;
        private const float RingOuter = 30f;
        private const int MapBorder = 4;

        public static bool TryFindAnchorCell(Map map, out IntVec3 cell)
        {
            cell = IntVec3.Invalid;
            if (map == null)
            {
                return false;
            }
            try
            {
                if (RCellFinder.TryFindRandomPawnEntryCell(out cell, map, CellFinder.EdgeRoadChance_Ignore))
                {
                    return true;
                }
            }
            catch
            {
            }
            try
            {
                if (CellFinder.TryFindRandomEdgeCellWith(
                    c => c.InBounds(map) && c.Standable(map) && !c.Fogged(map),
                    map, CellFinder.EdgeRoadChance_Ignore, out cell))
                {
                    return true;
                }
            }
            catch
            {
            }
            return TryFindEdgeBandCell(map, out cell);
        }

        public static bool TryFindStrikeCell(Map map, out IntVec3 cell)
        {
            List<IntVec3> cells = FindOutskirtsCells(map, 1);
            if (cells.Count > 0)
            {
                cell = cells[0];
                return true;
            }
            return TryFindEdgeBandCell(map, out cell);
        }

        /// <summary>
        /// Returns up to count cells in a ring outside the colony buildings, spread over different
        /// sectors around the colony and kept away from player pawns. Falls back to the map edge band.
        /// </summary>
        public static List<IntVec3> FindOutskirtsCells(Map map, int count)
        {
            List<IntVec3> result = new List<IntVec3>();
            if (map == null || count <= 0)
            {
                return result;
            }
            float minX, maxX, minZ, maxZ;
            Vector3 centroid;
            List<IntVec3> avoid = new List<IntVec3>();
            bool hasCore = TryGetColonyCore(map, avoid, out minX, out maxX, out minZ, out maxZ, out centroid);
            if (hasCore)
            {
                float outer = RingOuter;
                int x0 = Mathf.Max(MapBorder, Mathf.FloorToInt(minX - outer));
                int x1 = Mathf.Min(map.Size.x - 1 - MapBorder, Mathf.CeilToInt(maxX + outer));
                int z0 = Mathf.Max(MapBorder, Mathf.FloorToInt(minZ - outer));
                int z1 = Mathf.Min(map.Size.z - 1 - MapBorder, Mathf.CeilToInt(maxZ + outer));
                List<IntVec3>[] sectors = new List<IntVec3>[8];
                for (int s = 0; s < sectors.Length; s++)
                {
                    sectors[s] = new List<IntVec3>();
                }
                for (int x = x0; x <= x1; x++)
                {
                    for (int z = z0; z <= z1; z++)
                    {
                        IntVec3 c = new IntVec3(x, 0, z);
                        if (!IsStrikeCellCandidate(map, c, minX, maxX, minZ, maxZ, centroid, avoid))
                        {
                            continue;
                        }
                        float dx = c.x - centroid.x;
                        float dz = c.z - centroid.z;
                        float angle = Mathf.Atan2(dz, dx);
                        int sector = Mathf.Clamp(Mathf.FloorToInt((angle + Mathf.PI) / (Mathf.PI * 2f) * 8f), 0, 7);
                        sectors[sector].Add(c);
                    }
                }
                int[] order = { 0, 1, 2, 3, 4, 5, 6, 7 };
                for (int i = order.Length - 1; i > 0; i--)
                {
                    int j = Rand.Range(0, i + 1);
                    int tmp = order[i];
                    order[i] = order[j];
                    order[j] = tmp;
                }
                // First pass: one target per sector for a spread-out salvo.
                for (int pass = 0; pass < 2 && result.Count < count; pass++)
                {
                    for (int oi = 0; oi < order.Length && result.Count < count; oi++)
                    {
                        List<IntVec3> bucket = sectors[order[oi]];
                        if (bucket.Count == 0)
                        {
                            continue;
                        }
                        int start = Rand.Range(0, bucket.Count);
                        for (int k = 0; k < bucket.Count; k++)
                        {
                            IntVec3 c = bucket[(start + k) % bucket.Count];
                            if (IsFarEnough(c, result, 9f))
                            {
                                result.Add(c);
                                break;
                            }
                        }
                    }
                }
                // Second pass: any remaining sectors if still short.
                if (result.Count < count)
                {
                    for (int s = 0; s < sectors.Length && result.Count < count; s++)
                    {
                        List<IntVec3> bucket = sectors[s];
                        for (int k = 0; k < bucket.Count && result.Count < count; k++)
                        {
                            IntVec3 c = bucket[Rand.Range(0, bucket.Count)];
                            if (IsFarEnough(c, result, 6f))
                            {
                                result.Add(c);
                            }
                        }
                    }
                }
            }
            if (result.Count == 0)
            {
                AddEdgeBandCells(map, result, count);
            }
            return result;
        }

        /// <summary>Approximate colony centre (bounding box of player buildings/pawns), or the map middle as a last resort.</summary>
        public static Vector3 ColonyCenter(Map map)
        {
            if (map == null)
            {
                return Vector3.zero;
            }
            try
            {
                List<IntVec3> avoid = new List<IntVec3>();
                float minX, maxX, minZ, maxZ;
                Vector3 centroid;
                if (TryGetColonyCore(map, avoid, out minX, out maxX, out minZ, out maxZ, out centroid))
                {
                    return new Vector3(centroid.x, 0f, centroid.z);
                }
            }
            catch
            {
            }
            return new Vector3(map.Size.x * 0.5f, 0f, map.Size.z * 0.5f);
        }

        /// <summary>Rotation facing from a map-edge anchor towards the colony core (never map.Center).</summary>
        public static Rot4 FacingToColony(Map map, IntVec3 anchor)
        {
            if (map == null || !anchor.IsValid)
            {
                return Rot4.East;
            }
            float tx = map.Size.x * 0.5f;
            float tz = map.Size.z * 0.5f;
            try
            {
                List<IntVec3> avoid = new List<IntVec3>();
                float minX, maxX, minZ, maxZ;
                Vector3 centroid;
                if (TryGetColonyCore(map, avoid, out minX, out maxX, out minZ, out maxZ, out centroid))
                {
                    tx = centroid.x;
                    tz = centroid.z;
                }
            }
            catch
            {
            }
            float dx = tx - anchor.x;
            float dz = tz - anchor.z;
            if (Mathf.Abs(dx) < 0.01f && Mathf.Abs(dz) < 0.01f)
            {
                return Rot4.East;
            }
            return Rot4.FromAngleFlat(new Vector3(dx, 0f, dz).AngleFlat());
        }

        /// <summary>Finds a random walkable outdoor (not roofed) cell in the 3-12 cell band along the edge.</summary>
        public static bool TryFindEdgeBandCell(Map map, out IntVec3 cell)
        {
            cell = IntVec3.Invalid;
            if (map == null)
            {
                return false;
            }
            int w = map.Size.x;
            int h = map.Size.z;
            for (int attempt = 0; attempt < 120; attempt++)
            {
                int side = Rand.Range(0, 4);
                int depth = Rand.RangeInclusive(3, 12);
                int along;
                if (side == 0 || side == 2)
                {
                    along = Rand.Range(MapBorder, Mathf.Max(MapBorder + 1, w - MapBorder));
                }
                else
                {
                    along = Rand.Range(MapBorder, Mathf.Max(MapBorder + 1, h - MapBorder));
                }
                IntVec3 c;
                switch (side)
                {
                    case 0: c = new IntVec3(along, 0, depth); break;
                    case 1: c = new IntVec3(depth, 0, along); break;
                    case 2: c = new IntVec3(along, 0, h - 1 - depth); break;
                    default: c = new IntVec3(w - 1 - depth, 0, along); break;
                }
                if (IsBasicStrikeCandidate(map, c))
                {
                    cell = c;
                    return true;
                }
            }
            return false;
        }

        private static void AddEdgeBandCells(Map map, List<IntVec3> result, int count)
        {
            int w = map.Size.x;
            int h = map.Size.z;
            List<IntVec3> pool = new List<IntVec3>();
            for (int attempt = 0; attempt < 600 && pool.Count < count * 8; attempt++)
            {
                int side = Rand.Range(0, 4);
                int depth = Rand.RangeInclusive(3, 12);
                int along = Rand.Range(MapBorder, Mathf.Max(MapBorder + 1, side == 0 || side == 2 ? w - MapBorder : h - MapBorder));
                IntVec3 c;
                switch (side)
                {
                    case 0: c = new IntVec3(along, 0, depth); break;
                    case 1: c = new IntVec3(depth, 0, along); break;
                    case 2: c = new IntVec3(along, 0, h - 1 - depth); break;
                    default: c = new IntVec3(w - 1 - depth, 0, along); break;
                }
                if (IsBasicStrikeCandidate(map, c) && IsFarEnough(c, pool, 6f) && IsFarEnough(c, result, 6f))
                {
                    pool.Add(c);
                    result.Add(c);
                    if (result.Count >= count)
                    {
                        return;
                    }
                }
            }
        }

        private static bool IsBasicStrikeCandidate(Map map, IntVec3 c)
        {
            if (!c.InBounds(map))
            {
                return false;
            }
            if (c.x < 2 || c.z < 2 || c.x >= map.Size.x - 2 || c.z >= map.Size.z - 2)
            {
                return false;
            }
            if (c.Fogged(map) || c.Roofed(map))
            {
                return false;
            }
            TerrainDef terrain = c.GetTerrain(map);
            if (terrain != null && terrain.IsWater)
            {
                return false;
            }
            return c.Walkable(map) || c.Standable(map);
        }

        private static bool IsStrikeCellCandidate(Map map, IntVec3 c, float minX, float maxX, float minZ, float maxZ, Vector3 centroid, List<IntVec3> avoid)
        {
            if (!IsBasicStrikeCandidate(map, c))
            {
                return false;
            }
            float dx = c.x < minX ? minX - c.x : (c.x > maxX ? c.x - maxX : 0f);
            float dz = c.z < minZ ? minZ - c.z : (c.z > maxZ ? c.z - maxZ : 0f);
            float dist = Mathf.Sqrt(dx * dx + dz * dz);
            if (dist < RingInner || dist > RingOuter)
            {
                return false;
            }
            // Never target near the colony centroid itself.
            if ((c.x - centroid.x) * (c.x - centroid.x) + (c.z - centroid.z) * (c.z - centroid.z) < 14f * 14f)
            {
                return false;
            }
            // Keep shelling away from friendly colonists.
            for (int i = 0; i < avoid.Count; i++)
            {
                IntVec3 p = avoid[i];
                int ax = c.x - p.x;
                int az = c.z - p.z;
                if (ax * ax + az * az < 10 * 10)
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsFarEnough(IntVec3 c, List<IntVec3> chosen, float minDist)
        {
            float sqr = minDist * minDist;
            for (int i = 0; i < chosen.Count; i++)
            {
                int dx = c.x - chosen[i].x;
                int dz = c.z - chosen[i].z;
                if (dx * dx + dz * dz < sqr)
                {
                    return false;
                }
            }
            return true;
        }

        private static void IncludePoint(ref bool any, ref float minX, ref float maxX, ref float minZ, ref float maxZ, float x, float z)
        {
            if (!any)
            {
                minX = maxX = x;
                minZ = maxZ = z;
                any = true;
                return;
            }
            if (x < minX) minX = x;
            if (x > maxX) maxX = x;
            if (z < minZ) minZ = z;
            if (z > maxZ) maxZ = z;
        }

        /// <summary>
        /// Finds a foothold site 25-40 cells away from the colony contour on the side facing the raid
        /// column (never inside the colony or in the map centre). Falls back to a strike ring cell.
        /// </summary>
        public static bool TryFindFootholdCell(Map map, IntVec3 anchor, out IntVec3 cell)
        {
            cell = IntVec3.Invalid;
            if (map == null)
            {
                return false;
            }
            try
            {
                List<IntVec3> avoid = new List<IntVec3>();
                float minX, maxX, minZ, maxZ;
                Vector3 centroid;
                if (!TryGetColonyCore(map, avoid, out minX, out maxX, out minZ, out maxZ, out centroid))
                {
                    return TryFindStrikeCell(map, out cell);
                }
                float halfX = Mathf.Max(1f, (maxX - minX) * 0.5f);
                float halfZ = Mathf.Max(1f, (maxZ - minZ) * 0.5f);
                Vector3 baseDir;
                if (anchor.IsValid && anchor.InBounds(map))
                {
                    baseDir = anchor.ToVector3Shifted() - centroid;
                    baseDir.y = 0f;
                    if (baseDir.sqrMagnitude < 0.01f)
                    {
                        baseDir = new Vector3(1f, 0f, 0f);
                    }
                    baseDir.Normalize();
                }
                else
                {
                    baseDir = new Vector3(1f, 0f, 0f);
                }
                float baseAngle = baseDir.AngleFlat();
                float[] offsets = { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 135f, -135f, 180f };
                for (int attempt = 0; attempt < offsets.Length; attempt++)
                {
                    float ang = (baseAngle + offsets[attempt] + Rand.Range(-8f, 8f)) * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                    float tEdge = float.MaxValue;
                    if (Mathf.Abs(dir.x) > 0.001f)
                    {
                        tEdge = Mathf.Min(tEdge, halfX / Mathf.Abs(dir.x));
                    }
                    if (Mathf.Abs(dir.z) > 0.001f)
                    {
                        tEdge = Mathf.Min(tEdge, halfZ / Mathf.Abs(dir.z));
                    }
                    if (tEdge == float.MaxValue)
                    {
                        tEdge = 0f;
                    }
                    float dist = tEdge + Rand.Range(25f, 40f);
                    Vector3 target = centroid + dir * dist;
                    int tx = Mathf.Clamp(Mathf.RoundToInt(target.x), 5, map.Size.x - 6);
                    int tz = Mathf.Clamp(Mathf.RoundToInt(target.z), 5, map.Size.z - 6);
                    IntVec3 center = new IntVec3(tx, 0, tz);
                    if (!IsFootholdSpotCandidate(map, center, minX, maxX, minZ, maxZ, avoid))
                    {
                        IntVec3 best = IntVec3.Invalid;
                        float bestD = float.MaxValue;
                        foreach (IntVec3 c in GenRadial.RadialCellsAround(center, 9f, true))
                        {
                            if (!IsFootholdSpotCandidate(map, c, minX, maxX, minZ, maxZ, avoid))
                            {
                                continue;
                            }
                            float d = c.DistanceToSquared(center);
                            if (d < bestD)
                            {
                                best = c;
                                bestD = d;
                            }
                        }
                        if (!best.IsValid)
                        {
                            continue;
                        }
                        center = best;
                    }
                    cell = center;
                    return true;
                }
            }
            catch
            {
            }
            return TryFindStrikeCell(map, out cell);
        }

        private static bool IsFootholdSpotCandidate(Map map, IntVec3 c, float minX, float maxX, float minZ, float maxZ, List<IntVec3> avoid)
        {
            if (!c.InBounds(map) || c.x < 4 || c.z < 4 || c.x > map.Size.x - 5 || c.z > map.Size.z - 5)
            {
                return false;
            }
            if (c.Fogged(map) || c.Roofed(map) || !c.Standable(map))
            {
                return false;
            }
            TerrainDef terrain = c.GetTerrain(map);
            if (terrain != null && (terrain.IsWater || terrain.IsRiver))
            {
                return false;
            }
            float dx = Mathf.Max(Mathf.Max(minX - c.x, 0f), c.x - maxX);
            float dz = Mathf.Max(Mathf.Max(minZ - c.z, 0f), c.z - maxZ);
            if (dx * dx + dz * dz < 24f * 24f)
            {
                return false;
            }
            if (avoid != null)
            {
                for (int i = 0; i < avoid.Count; i++)
                {
                    if (avoid[i].DistanceToSquared(c) < 12f * 12f)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private static bool TryGetColonyCore(Map map, List<IntVec3> avoid, out float minX, out float maxX, out float minZ, out float maxZ, out Vector3 centroid)
        {
            minX = maxX = minZ = maxZ = 0f;
            centroid = Vector3.zero;
            bool any = false;
            try
            {
                if (map.listerBuildings != null && map.listerBuildings.allBuildingsColonist != null)
                {
                    List<Building> buildings = map.listerBuildings.allBuildingsColonist;
                    for (int i = 0; i < buildings.Count; i++)
                    {
                        Building b = buildings[i];
                        if (b == null || b.Faction != Faction.OfPlayer)
                        {
                            continue;
                        }
                        CellRect rect = b.OccupiedRect();
                        IncludePoint(ref any, ref minX, ref maxX, ref minZ, ref maxZ, rect.minX, rect.minZ);
                        IncludePoint(ref any, ref minX, ref maxX, ref minZ, ref maxZ, rect.maxX, rect.maxZ);
                    }
                }
            }
            catch
            {
            }
            try
            {
                if (Faction.OfPlayer != null && map.mapPawns != null)
                {
                    List<Pawn> pawns = map.mapPawns.PawnsInFaction(Faction.OfPlayer);
                    for (int i = 0; i < pawns.Count; i++)
                    {
                        Pawn p = pawns[i];
                        if (p == null || !p.Spawned || p.Map != map)
                        {
                            continue;
                        }
                        avoid.Add(p.Position);
                    }
                }
            }
            catch
            {
            }
            if (!any)
            {
                // No colony buildings yet (e.g. tribal start): build the core from player pawns.
                for (int i = 0; i < avoid.Count; i++)
                {
                    IncludePoint(ref any, ref minX, ref maxX, ref minZ, ref maxZ, avoid[i].x, avoid[i].z);
                }
            }
            if (!any)
            {
                return false;
            }
            centroid = new Vector3((minX + maxX) * 0.5f, 0f, (minZ + maxZ) * 0.5f);
            return true;
        }
    }
}
