using System;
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
    /// Mandatory Run and Gun integration (MemeGoddess.RunAndGun): force-enables the pawn's
    /// CompRunAndGun regardless of mod settings so Kenoses flamethrowers can fire while marching.
    /// </summary>
    public static class KenosesRunAndGun
    {
        private const BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        private static bool resolved;
        private static Type compType;
        private static PropertyInfo isEnabledProp;
        private static FieldInfo isEnabledField;
        private static FieldInfo disabledField;
        private static FieldInfo disabledUpdateTickField;

        private static void Resolve()
        {
            if (resolved)
            {
                return;
            }
            resolved = true;
            try
            {
                compType = AccessTools.TypeByName("RunAndGun.CompRunAndGun");
                if (compType == null)
                {
                    return;
                }
                isEnabledProp = compType.GetProperty("isEnabled", AllFlags);
                isEnabledField = compType.GetField("_isEnabled", AllFlags);
                disabledField = compType.GetField("_disabled", AllFlags);
                disabledUpdateTickField = compType.GetField("_disabledUpdateTick", AllFlags);
            }
            catch
            {
                compType = null;
            }
        }

        public static object GetComp(Pawn pawn)
        {
            if (pawn == null)
            {
                return null;
            }
            Resolve();
            if (compType == null)
            {
                return null;
            }
            try
            {
                List<ThingComp> comps = pawn.AllComps;
                if (comps == null)
                {
                    return null;
                }
                for (int i = 0; i < comps.Count; i++)
                {
                    ThingComp c = comps[i];
                    if (c != null && compType.IsInstanceOfType(c))
                    {
                        return c;
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        /// <summary>Force-enables Run and Gun for the pawn. Returns true when the comp reports enabled.</summary>
        public static bool EnsureEnabled(Pawn pawn)
        {
            object comp = GetComp(pawn);
            if (comp == null)
            {
                return false;
            }
            try
            {
                if (isEnabledField != null)
                {
                    isEnabledField.SetValue(comp, true);
                }
                if (disabledField != null)
                {
                    disabledField.SetValue(comp, false);
                }
                if (disabledUpdateTickField != null)
                {
                    disabledUpdateTickField.SetValue(comp, long.MaxValue);
                }
                if (isEnabledProp != null && isEnabledProp.CanRead)
                {
                    object v = isEnabledProp.GetValue(comp, null);
                    return v is bool && (bool)v;
                }
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    /// <summary>
    /// Keeps KN_Flamethrower pawns marching with the main body (Goto toward the squad / colony)
    /// and fires their weapon on the move through Run and Gun.
    /// </summary>
    public static class KenosesFlamethrowerMarch
    {
        private const int FireIntervalTicks = 12;

        private static readonly Dictionary<int, int> nextScanTick = new Dictionary<int, int>();

        public static bool IsFlamethrower(Pawn pawn)
        {
            return pawn != null && pawn.Spawned && pawn.Map != null && !pawn.Dead
                && pawn.kindDef != null && pawn.kindDef.defName == KenosesArson.FlamethrowerKind
                && pawn.Faction != null && KenosesRaids.IsKenoses(pawn.Faction);
        }

        /// <summary>Always returns a Goto march job so the flamethrower never stands around waiting.</summary>
        public static bool TryGiveMarchJob(Pawn pawn, out Job job)
        {
            job = null;
            if (!IsFlamethrower(pawn) || pawn.Downed)
            {
                return false;
            }
            Map map = pawn.Map;
            try
            {
                IntVec3 anchor = FindAnchorCell(pawn, map);
                IntVec3 cell = CellFinder.RandomClosewalkCellNear(anchor, map, 9, c =>
                    c.InBounds(map) && c.Walkable(map) && !c.Fogged(map)
                    && c.DistanceToSquared(pawn.Position) >= 16
                    && c.DistanceToSquared(pawn.Position) <= 2500);
                if (!cell.IsValid)
                {
                    cell = CellFinder.RandomClosewalkCellNear(anchor, map, 14, c =>
                        c.InBounds(map) && c.Walkable(map) && !c.Fogged(map) && c != pawn.Position);
                }
                if (!cell.IsValid || cell == pawn.Position)
                {
                    return false;
                }
                Job g = JobMaker.MakeJob(JobDefOf.Goto, cell);
                g.locomotionUrgency = LocomotionUrgency.Jog;
                g.expiryInterval = Rand.Range(110, 170);
                g.checkOverrideOnExpire = true;
                job = g;
                return true;
            }
            catch
            {
                job = null;
                return false;
            }
        }

        private static IntVec3 FindAnchorCell(Pawn pawn, Map map)
        {
            Vector3 colony = KenosesStrikeTargets.ColonyCenter(map);
            Vector3 sum = Vector3.zero;
            int count = 0;
            IReadOnlyList<Pawn> all = map.mapPawns != null ? map.mapPawns.AllPawnsSpawned : null;
            if (all != null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    Pawn p = all[i];
                    if (p == null || p == pawn || p.Dead || p.Downed || !p.Spawned || p.Faction != pawn.Faction)
                    {
                        continue;
                    }
                    if (p.kindDef == null || p.kindDef.defName == null || !p.kindDef.defName.StartsWith("KN_", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    if (p.Position.DistanceToSquared(pawn.Position) > 3600)
                    {
                        continue;
                    }
                    Vector3 v = p.Position.ToVector3Shifted();
                    sum += v;
                    count++;
                }
            }
            Vector3 colonyV = new Vector3(colony.x, 0f, colony.z);
            Vector3 desired;
            if (count >= 2)
            {
                Vector3 centroid = sum / count;
                float dist = Vector3.Distance(new Vector3(pawn.Position.x, 0f, pawn.Position.z), centroid);
                if (dist >= 6f)
                {
                    desired = centroid;
                }
                else
                {
                    Vector3 toColony = colonyV - centroid;
                    toColony.y = 0f;
                    if (toColony.sqrMagnitude < 0.01f)
                    {
                        toColony = Vector3.forward;
                    }
                    toColony.Normalize();
                    desired = centroid + toColony * 15f;
                }
            }
            else
            {
                Vector3 pv = new Vector3(pawn.Position.x, 0f, pawn.Position.z);
                Vector3 toCol = colonyV - pv;
                toCol.y = 0f;
                if (toCol.magnitude > 25f)
                {
                    toCol.Normalize();
                    desired = pv + toCol * 16f;
                }
                else
                {
                    desired = colonyV;
                }
            }
            int x = Mathf.Clamp(Mathf.RoundToInt(desired.x), 4, map.Size.x - 5);
            int z = Mathf.Clamp(Mathf.RoundToInt(desired.z), 4, map.Size.z - 5);
            return new IntVec3(x, 0, z);
        }

        /// <summary>Pre-tick hook: while marching (Goto job) shoot enemies, or arson/sabotage targets.</summary>
        public static void TickOnMove(Pawn pawn)
        {
            if (pawn == null || !pawn.Spawned || pawn.Dead || pawn.Downed || !IsFlamethrower(pawn))
            {
                return;
            }
            Pawn_JobTracker jobs = pawn.jobs;
            if (jobs == null || jobs.curJob == null || jobs.curJob.def != JobDefOf.Goto)
            {
                return;
            }
            if (pawn.stances == null || pawn.stances.FullBodyBusy)
            {
                return;
            }
            if (!pawn.IsHashIntervalTick(FireIntervalTicks))
            {
                return;
            }
            if (!KenosesRunAndGun.EnsureEnabled(pawn))
            {
                return;
            }
            Verb verb = null;
            try
            {
                verb = pawn.TryGetAttackVerb(null);
            }
            catch
            {
                verb = null;
            }
            if (verb == null)
            {
                return;
            }
            Thing target = null;
            try
            {
                TargetScanFlags flags = TargetScanFlags.NeedLOSToPawns | TargetScanFlags.NeedLOSToNonPawns
                    | TargetScanFlags.NeedThreat | TargetScanFlags.NeedAutoTargetable;
                if (verb.IsIncendiary_Ranged())
                {
                    flags |= TargetScanFlags.NeedNonBurning;
                }
                IAttackTarget at = AttackTargetFinder.BestShootTargetFromCurrentPosition(pawn, flags, null, 0f, 9999f);
                target = at as Thing;
            }
            catch
            {
                target = null;
            }
            if (target == null)
            {
                float range = 18f;
                try
                {
                    if (verb.verbProps != null && verb.verbProps.range > 0f)
                    {
                        range = verb.verbProps.range;
                    }
                }
                catch
                {
                }
                target = FindArsonOrBuildingTarget(pawn, range);
            }
            if (target == null)
            {
                return;
            }
            try
            {
                pawn.TryStartAttack(target);
            }
            catch
            {
            }
        }

        private static Thing FindArsonOrBuildingTarget(Pawn pawn, float range)
        {
            Map map = pawn.Map;
            int now = Find.TickManager.TicksGame;
            int next;
            if (nextScanTick.TryGetValue(pawn.thingIDNumber, out next) && now < next)
            {
                return null;
            }
            if (nextScanTick.Count > 512)
            {
                nextScanTick.Clear();
            }
            nextScanTick[pawn.thingIDNumber] = now + 20;
            float maxRange = Mathf.Clamp(range, 6f, 24f);
            bool arson = false;
            try
            {
                arson = KenosesArson.IsActive(pawn);
            }
            catch
            {
                arson = false;
            }
            IntVec3 pos = pawn.Position;
            foreach (IntVec3 c in GenRadial.RadialCellsAround(pos, maxRange, true))
            {
                if (!c.InBounds(map))
                {
                    continue;
                }
                float d = c.DistanceTo(pos);
                if (d < 2.5f || d > maxRange)
                {
                    continue;
                }
                List<Thing> things = map.thingGrid.ThingsListAt(c);
                for (int i = 0; i < things.Count; i++)
                {
                    Thing t = things[i];
                    if (t == null || t.Destroyed)
                    {
                        continue;
                    }
                    if (arson)
                    {
                        Plant plant = t as Plant;
                        if (plant != null && plant.def != null && plant.def.plant != null
                            && !plant.IsBurning() && plant.Growth > 0.05f
                            && (plant.def.plant.IsTree || plant.def.plant.Harvestable || plant.def.plant.Sowable)
                            && GenSight.LineOfSight(pos, c, map, true))
                        {
                            return plant;
                        }
                    }
                    if (t is Building && KenosesSabotage.IsValidTarget(t, map) && GenSight.LineOfSight(pos, c, map, true))
                    {
                        return t;
                    }
                }
            }
            return null;
        }
    }
}
