using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace Kenoses
{
    /// <summary>Detects player-owned mechanoids/robots on a map (used by EMP raid #28 eligibility).</summary>
    public static class KenosesRobots
    {
        public static bool PlayerHasRobots(Map map)
        {
            if (map == null || Faction.OfPlayer == null || map.mapPawns == null)
            {
                return false;
            }
            try
            {
                List<Pawn> pawns = map.mapPawns.PawnsInFaction(Faction.OfPlayer);
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn p = pawns[i];
                    if (p == null || !p.Spawned || p.Dead || p.def == null)
                    {
                        continue;
                    }
                    if (p.RaceProps != null && p.RaceProps.IsMechanoid)
                    {
                        return true;
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        /// <summary>Picks an EMP target cell: a player mechanoid, then a player turret, else false.</summary>
        public static bool TryFindEmpTargetCell(Map map, out IntVec3 cell)
        {
            cell = IntVec3.Invalid;
            if (map == null)
            {
                return false;
            }
            try
            {
                if (Faction.OfPlayer != null && map.mapPawns != null)
                {
                    List<Pawn> mechs = new List<Pawn>();
                    List<Pawn> pawns = map.mapPawns.PawnsInFaction(Faction.OfPlayer);
                    for (int i = 0; i < pawns.Count; i++)
                    {
                        Pawn p = pawns[i];
                        if (p != null && p.Spawned && !p.Dead && p.RaceProps != null && p.RaceProps.IsMechanoid)
                        {
                            mechs.Add(p);
                        }
                    }
                    if (mechs.Count > 0)
                    {
                        Pawn target = mechs[Rand.Range(0, mechs.Count)];
                        cell = target.Position;
                        return cell.IsValid;
                    }
                }
                if (map.listerBuildings != null && map.listerBuildings.allBuildingsColonist != null)
                {
                    List<Building> buildings = map.listerBuildings.allBuildingsColonist;
                    List<Building> turrets = new List<Building>();
                    for (int i = 0; i < buildings.Count; i++)
                    {
                        Building b = buildings[i];
                        if (b != null && b.Spawned && b.Faction == Faction.OfPlayer && b is Building_Turret)
                        {
                            turrets.Add(b);
                        }
                    }
                    if (turrets.Count > 0)
                    {
                        cell = turrets[Rand.Range(0, turrets.Count)].Position;
                        return cell.IsValid;
                    }
                }
            }
            catch
            {
            }
            return false;
        }
    }

    /// <summary>Chem (#27) and EMP (#28) raid special effects: salvos, tox weather, EMP weather-free strikes.</summary>
    public static class KenosesHazards
    {
        public static void ApplyChem(Map map, KenosesWorldComp comp)
        {
            if (map == null)
            {
                return;
            }
            try
            {
                int shells = Rand.RangeInclusive(4, 8);
                int duration = Rand.RangeInclusive(6 * KenosesConstants.TicksPerHour, 12 * KenosesConstants.TicksPerHour);
                if (comp != null)
                {
                    comp.StartToxEvent(map, duration);
                    comp.ScheduleHazardBarrage(map, "Bullet_Shell_Tox", shells, Rand.RangeInclusive(200, 420), Rand.RangeInclusive(70, 120));
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Chem raid effects failed: " + ex.Message, 0x4B43484D);
            }
        }

        /// <summary>Gives ~20% of the chem raid's humanlike fighters the KN_ChemTrail hediff (tox gas trail).</summary>
        public static void ApplyChemTrails(List<Pawn> pawns)
        {
            if (pawns == null || pawns.Count == 0)
            {
                return;
            }
            HediffDef trail = DefDatabase<HediffDef>.GetNamedSilentFail("KN_ChemTrail");
            if (trail == null)
            {
                return;
            }
            List<Pawn> eligible = new List<Pawn>();
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || p.health == null || KenosesVehiclePools.IsVehiclePawn(p))
                {
                    continue;
                }
                if (p.RaceProps == null || !p.RaceProps.Humanlike)
                {
                    continue;
                }
                if (p.kindDef != null && p.kindDef.defName == "KN_Hobo")
                {
                    continue;
                }
                if (!p.health.hediffSet.HasHediff(trail))
                {
                    eligible.Add(p);
                }
            }
            if (eligible.Count == 0)
            {
                return;
            }
            for (int i = eligible.Count - 1; i > 0; i--)
            {
                int j = Rand.Range(0, i + 1);
                Pawn tmp = eligible[i];
                eligible[i] = eligible[j];
                eligible[j] = tmp;
            }
            int want = Mathf.Clamp(Mathf.RoundToInt(eligible.Count * 0.2f), 1, eligible.Count);
            for (int i = 0; i < want; i++)
            {
                try
                {
                    eligible[i].health.AddHediff(trail);
                }
                catch
                {
                }
            }
        }

        public static void ApplyEmp(Map map, KenosesWorldComp comp)
        {
            if (map == null)
            {
                return;
            }
            try
            {
                int shells = Rand.RangeInclusive(4, 8);
                if (comp != null)
                {
                    comp.ScheduleHazardBarrage(map, "Bullet_Shell_EMP", shells, Rand.RangeInclusive(200, 420), Rand.RangeInclusive(70, 120));
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] EMP raid effects failed: " + ex.Message, 0x4B454D50);
            }
        }
    }

    /// <summary>Manhunter animal raid (#29): 1-2 species from the pool plus a rare Thrumbo pack.</summary>
    public static class KenosesBeasts
    {
        private static readonly string[] Pool =
        {
            "Warg", "Boomalope", "Wolf_Great", "Toxalope", "Gorilla", "Mastodon", "Tiger", "Alligator"
        };

        public static int Spawn(KenosesRaidPlan plan, Faction faction, Map map, IntVec3 anchor)
        {
            if (plan == null || faction == null || map == null)
            {
                return 0;
            }
            if (!anchor.IsValid || !anchor.InBounds(map))
            {
                if (!KenosesStrikeTargets.TryFindAnchorCell(map, out anchor))
                {
                    return 0;
                }
            }
            int total = Mathf.Clamp(KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Beasts), 6, 300);
            List<PawnKindDef> species = new List<PawnKindDef>();
            for (int i = 0; i < Pool.Length; i++)
            {
                PawnKindDef k = DefDatabase<PawnKindDef>.GetNamedSilentFail(Pool[i]);
                if (k != null)
                {
                    species.Add(k);
                }
            }
            int spawned = 0;
            if (species.Count > 0)
            {
                int maxKinds = total >= 100 ? 6 : (total >= 40 ? 4 : (total >= 10 && Rand.Chance(0.55f) ? 2 : 1));
                List<PawnKindDef> chosen = new List<PawnKindDef>();
                List<PawnKindDef> copy = new List<PawnKindDef>(species);
                int want = Mathf.Min(copy.Count, Mathf.Max(1, total >= 40 ? maxKinds : (total >= 10 && Rand.Chance(0.55f) ? 2 : 1)));
                for (int i = 0; i < want && copy.Count > 0; i++)
                {
                    int idx = Rand.Range(0, copy.Count);
                    chosen.Add(copy[idx]);
                    copy.RemoveAt(idx);
                }
                int[] counts = new int[chosen.Count];
                if (chosen.Count == 1)
                {
                    counts[0] = total;
                }
                else
                {
                    int remaining = total;
                    for (int i = 0; i < chosen.Count; i++)
                    {
                        if (i == chosen.Count - 1)
                        {
                            counts[i] = remaining;
                        }
                        else
                        {
                            int share = Mathf.Max(1, remaining / (chosen.Count - i) + Rand.RangeInclusive(-2, 2));
                            share = Mathf.Min(share, remaining - (chosen.Count - i - 1));
                            counts[i] = share;
                            remaining -= share;
                        }
                    }
                }
                for (int i = 0; i < chosen.Count; i++)
                {
                    spawned += SpawnHerd(map, faction, anchor, chosen[i], counts[i]);
                }
            }
            // Rare Thrumbo pack: 1-3 beasts.
            if (Rand.Chance(0.15f))
            {
                PawnKindDef thrumbo = DefDatabase<PawnKindDef>.GetNamedSilentFail("Thrumbo");
                if (thrumbo != null)
                {
                    spawned += SpawnHerd(map, faction, anchor, thrumbo, Rand.RangeInclusive(1, 3));
                }
            }
            return spawned;
        }

        private static int SpawnHerd(Map map, Faction faction, IntVec3 anchor, PawnKindDef kind, int count)
        {
            int spawned = 0;
            for (int i = 0; i < count; i++)
            {
                try
                {
                    PawnGenerationRequest request = new PawnGenerationRequest(
                        kind, faction, PawnGenerationContext.NonPlayer, tile: map.Tile,
                        forceGenerateNewPawn: true);
                    Pawn pawn = PawnGenerator.GeneratePawn(request);
                    if (pawn == null)
                    {
                        continue;
                    }
                    IntVec3 cell = CellFinder.RandomClosewalkCellNear(anchor, map, 14, c => c.Walkable(map) && !c.Fogged(map));
                    if (!cell.IsValid)
                    {
                        cell = CellFinder.RandomClosewalkCellNear(anchor, map, 14, c => c.Walkable(map));
                    }
                    GenSpawn.Spawn(pawn, cell, map);
                    try
                    {
                        MentalStateDef manhunter = MentalStateDefOf.Manhunter;
                        if (manhunter != null)
                        {
                            pawn.mindState.mentalStateHandler.TryStartMentalState(manhunter, "Kenoses beast raid", true);
                        }
                    }
                    catch
                    {
                    }
                    spawned++;
                }
                catch (Exception ex)
                {
                    Log.WarningOnce("[Kenoses] Failed to spawn beast " + kind.defName + ": " + ex.Message, 0x4B424541);
                }
            }
            return spawned;
        }
    }

    /// <summary>Fortified foothold base (#20): sappers build field fortifications, the garrison defends them.</summary>
    public static class KenosesFoothold
    {
        public static bool TryEstablish(KenosesRaidPlan plan, Faction faction, Map map, IntVec3 anchor)
        {
            if (plan == null || faction == null || map == null)
            {
                return false;
            }
            IntVec3 spot;
            if (!KenosesStrikeTargets.TryFindFootholdCell(map, anchor, out spot))
            {
                return false;
            }
            float points = plan.originalPoints > 0f ? plan.originalPoints : 500f;
            int grade = 0;
            try
            {
                grade = Mathf.Clamp(plan.GetMultiplierGrade(KenosesMultipliers.Construction), 0, 4);
            }
            catch
            {
                grade = 0;
            }
            int sappers = Mathf.Clamp(4 + grade * 2 + Mathf.RoundToInt(points / 600f), 4, 14);
            int guards = Mathf.Clamp(6 + grade * 2 + Mathf.RoundToInt(points / 200f), 6, 20);
            IntVec3 approach = FindApproachCell(map, spot);
            Log.Message("[Kenoses] Foothold at " + spot + ", garrison approach at " + approach + " (" + approach.DistanceTo(spot).ToString("0") + " cells away).");
            List<Pawn> garrison = new List<Pawn>();
            Pawn worker = null;
            for (int i = 0; i < sappers; i++)
            {
                Pawn p = SpawnGarrisonPawn(map, faction, approach, "KN_Sapper", 7f);
                if (p != null)
                {
                    garrison.Add(p);
                    if (worker == null)
                    {
                        worker = p;
                    }
                }
            }
            for (int i = 0; i < guards; i++)
            {
                string kind = (i % 4 == 3) ? "KN_Heavy" : "KN_Legionary";
                Pawn p = SpawnGarrisonPawn(map, faction, approach, kind, 8f);
                if (p != null)
                {
                    garrison.Add(p);
                }
            }
            if (garrison.Count == 0)
            {
                return false;
            }
            if (worker == null)
            {
                worker = garrison[0];
            }
            int placed = PlaceFortifications(map, spot, approach, faction, worker, grade);
            try
            {
                LordJob_KenosesFoothold job = new LordJob_KenosesFoothold(faction, spot);
                LordMaker.MakeNewLord(faction, job, map, garrison);
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Failed to create foothold lord: " + ex.Message, 0x4B46484C);
                return placed > 0;
            }
            return true;
        }

        /// <summary>
        /// Garrison approach point: the squad spawns outside the whole planned construction site
        /// (blueprints reach ~25 cells toward the colony and ~46 behind / ~56 to the sides) and
        /// walks in to the foothold under its Defend duty.
        /// </summary>
        private static IntVec3 FindApproachCell(Map map, IntVec3 spot)
        {
            try
            {
                Vector3 colony = KenosesStrikeTargets.ColonyCenter(map);
                Vector3 dir = colony - spot.ToVector3Shifted();
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f)
                {
                    dir = Vector3.forward;
                }
                dir.Normalize();
                Vector3 perp = new Vector3(-dir.z, 0f, dir.x);
                // 1) Colony-facing side beyond the front wire/trenches, swept laterally.
                float[] forwardDists = { 38f, 46f, 54f, 62f, 70f };
                float[] lats = { 0f, 10f, -10f, 20f, -20f, 30f, -30f, 40f, -40f, 50f, -50f };
                for (int di = 0; di < forwardDists.Length; di++)
                {
                    for (int li = 0; li < lats.Length; li++)
                    {
                        Vector3 cand = spot.ToVector3Shifted() + dir * forwardDists[di] + perp * lats[li];
                        IntVec3 c = new IntVec3(Mathf.RoundToInt(cand.x), 0, Mathf.RoundToInt(cand.z));
                        if (IsGoodApproachCell(map, spot, c))
                        {
                            return c;
                        }
                    }
                }
                // 2) Flanks / rear, farther out.
                float[] sideDists = { 58f, 66f, 74f, 82f };
                for (int di = 0; di < sideDists.Length; di++)
                {
                    for (int step = 0; step < 12; step++)
                    {
                        float ang = (step * 30f - 150f) * Mathf.Deg2Rad;
                        Vector3 away = -dir;
                        Vector3 off = away * Mathf.Cos(ang) + perp * Mathf.Sin(ang);
                        Vector3 cand = spot.ToVector3Shifted() + off * sideDists[di];
                        IntVec3 c = new IntVec3(Mathf.RoundToInt(cand.x), 0, Mathf.RoundToInt(cand.z));
                        if (IsGoodApproachCell(map, spot, c))
                        {
                            return c;
                        }
                    }
                }
                // 3) Any radial ring around the site, nearest first beyond the blueprints.
                float[] radii = { 40f, 48f, 56f, 64f, 72f, 80f };
                for (int ri = 0; ri < radii.Length; ri++)
                {
                    foreach (IntVec3 c in GenRadial.RadialCellsAround(spot, radii[ri], true))
                    {
                        if (IsGoodApproachCell(map, spot, c))
                        {
                            return c;
                        }
                    }
                }
            }
            catch
            {
            }
            return spot;
        }

        private static bool IsGoodApproachCell(Map map, IntVec3 spot, IntVec3 c)
        {
            if (map == null || !c.IsValid || !c.InBounds(map) || !c.Walkable(map) || c.Fogged(map))
            {
                return false;
            }
            if (c.DistanceTo(spot) < 34f)
            {
                return false;
            }
            if (!IsAreaFreeOfConstruction(map, c, 7f))
            {
                return false;
            }
            try
            {
                if (!map.reachability.CanReach(c, spot, PathEndMode.OnCell, TraverseMode.PassDoors))
                {
                    return false;
                }
            }
            catch
            {
            }
            return true;
        }

        private static bool IsAreaFreeOfConstruction(Map map, IntVec3 center, float radius)
        {
            foreach (IntVec3 c in GenRadial.RadialCellsAround(center, radius, true))
            {
                if (!c.InBounds(map))
                {
                    return false;
                }
                if (!c.Walkable(map))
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
                    if (t is Blueprint || t is Frame || t is Building || t.def.category == ThingCategory.Item)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private static Pawn SpawnGarrisonPawn(Map map, Faction faction, IntVec3 spot, string kindName, float radius)
        {
            try
            {
                PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(kindName);
                if (kind == null)
                {
                    return null;
                }
                PawnGenerationRequest request = new PawnGenerationRequest(
                    kind, faction, PawnGenerationContext.NonPlayer, tile: map.Tile,
                    forceGenerateNewPawn: true, mustBeCapableOfViolence: true);
                Pawn pawn = PawnGenerator.GeneratePawn(request);
                if (pawn == null)
                {
                    return null;
                }
                try
                {
                    if (pawn.skills != null && SkillDefOf.Construction != null)
                    {
                        SkillRecord skill = pawn.skills.GetSkill(SkillDefOf.Construction);
                        if (skill != null)
                        {
                            skill.Level = Rand.RangeInclusive(5, 10);
                        }
                    }
                }
                catch
                {
                }
                IntVec3 cell = IntVec3.Invalid;
                if (!CellFinder.TryRandomClosewalkCellNear(spot, map, Mathf.Max(4, (int)radius), out cell, c => c.InBounds(map) && c.Walkable(map) && !c.Fogged(map)))
                {
                    cell = spot.IsValid && spot.InBounds(map) && spot.Walkable(map) ? spot : CellFinder.RandomCell(map);
                }
                GenSpawn.Spawn(pawn, cell, map, KenosesStrikeTargets.FacingToColony(map, cell));
                return pawn;
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Failed to spawn foothold garrison pawn " + kindName + ": " + ex.Message, 0x4B464850);
                return null;
            }
        }

        private static int PlaceFortifications(Map map, IntVec3 spot, IntVec3 approach, Faction faction, Pawn worker, int grade)
        {
            int placed = 0;
            try
            {
                grade = Mathf.Clamp(grade, 0, 4);
                Vector3 colony = KenosesStrikeTargets.ColonyCenter(map);
                Vector3 dir = colony - spot.ToVector3Shifted();
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f)
                {
                    dir = Vector3.forward;
                }
                dir.Normalize();
                Vector3 perp = new Vector3(-dir.z, 0f, dir.x);
                string[] sandbags = { "FT_Sandbag", "Sandbags" };
                string[] trenches = { "VFES_Trench", "Barricade" };
                string[] wire = { "VFES_BarbedWire", "TrapSpike", "Barricade" };
                string[] turrets = { "VFES_Turret_Minigun", "VFES_Turret_SentryGun", "Turret_MiniTurret", "Turret_Autocannon" };
                string[] generators = { "Generator_Industrial", "Generator_Fueled" };
                string[] conduits = { "PowerConduit", "HiddenConduit" };
                string[] winds = { "WindTurbine" };
                string[] solars = { "SolarGenerator", "SolarPanel" };

                ThingDef trenchDef = FindBuildable(trenches);
                ThingDef sandbagDef = FindBuildable(sandbags);
                ThingDef wireDef = FindBuildable(wire);
                ThingDef turretDef = FindBuildable(turrets);
                ThingDef genDef = FindBuildable(generators);
                ThingDef batteryDef = DefDatabase<ThingDef>.GetNamedSilentFail("Battery");
                ThingDef conduitDef = FindBuildable(conduits);
                ThingDef windDef = FindBuildable(winds);
                ThingDef solarDef = FindBuildable(solars);

                // Front length variants: short / medium / long. Construction grade raises the
                // minimum size, but every raid still rolls one of three front types so footholds
                // differ in width and in how many houses/turrets they get.
                //   0 = short ("короткий фронт"), 1 = medium ("средний"), 2 = long ("длинный").
                int frontRoll = Rand.RangeInclusive(0, 9);
                int frontType;
                if (grade <= 0)
                {
                    frontType = frontRoll < 5 ? 0 : (frontRoll < 9 ? 1 : 2);
                }
                else if (grade == 1)
                {
                    frontType = frontRoll < 3 ? 0 : (frontRoll < 8 ? 1 : 2);
                }
                else if (grade == 2)
                {
                    frontType = frontRoll < 2 ? 0 : (frontRoll < 7 ? 1 : 2);
                }
                else if (grade == 3)
                {
                    frontType = frontRoll < 4 ? 1 : 2;
                }
                else
                {
                    frontType = frontRoll < 3 ? 1 : 2;
                }
                float lengthScale = frontType == 0 ? 0.68f : (frontType == 1 ? 1f : 1.36f);
                string frontName = frontType == 0 ? "short" : (frontType == 1 ? "medium" : "long");
                int halfLen = Mathf.Clamp(Mathf.RoundToInt((9 + grade * 3) * lengthScale), 5, 26); // trench line half-length
                int wireHalf = halfLen + 4;           // the wire line is longer than the trenches
                int houseCount = Mathf.Clamp(Mathf.RoundToInt((3 + grade) * Mathf.Lerp(0.7f, 1.3f, frontType / 2f)), 2, 9);
                int bunkers = 1 + grade / 2;
                int turretCount = Mathf.Clamp(Mathf.RoundToInt((3 + grade * 2) * Mathf.Lerp(0.75f, 1.25f, frontType / 2f)), 2, 13); // 2..13
                int windCount = Mathf.Clamp(2 + grade / 2, 2, 4);
                int solarCount = Mathf.Clamp(2 + grade / 2, 2, 4);

                // Everything on the foothold is planned as blueprints only: no finished buildings and
                // no pre-filled frames. The sappers haul materials from the supply depot that is
                // dropped near the site (see SpawnMaterialDepot) and build the base from scratch.

                // 1) Long front wire line: continuous, placed further out from the base than the
                // trenches and shifted slightly down-screen ("чуть дальше и ниже").
                if (wireDef != null)
                {
                    float fWire = 14f + grade * 1.5f;
                    Vector3 wireOrigin = spot.ToVector3Shifted() + dir * fWire + new Vector3(0f, 0f, -6f);
                    for (int x = -wireHalf; x <= wireHalf; x++)
                    {
                        Vector3 v = wireOrigin + perp * x;
                        IntVec3 c = ClampCell(map, Mathf.RoundToInt(v.x), Mathf.RoundToInt(v.z));
                        if (TrySpawnBlueprint(map, wireDef, c, faction, Rot4.North) != null)
                        {
                            placed++;
                        }
                    }
                }

                // 2) Outer sandbag line with firing gaps, a little behind the wire.
                if (sandbagDef != null)
                {
                    float fSand = 9f + grade * 0.8f;
                    for (int x = -halfLen - 2; x <= halfLen + 2; x++)
                    {
                        if (((x + 128) % 5) == 4)
                        {
                            continue;
                        }
                        IntVec3 c = OffsetCell(map, spot, dir, fSand, perp, x);
                        if (TrySpawnBlueprint(map, sandbagDef, c, faction, Rot4.North) != null)
                        {
                            placed++;
                        }
                    }
                }

                // 3) Zig-zag trench line with bends; on higher construction grades a second inner
                // trench line makes the defence deeper.
                if (trenchDef != null)
                {
                    int lineRows = 1 + (grade >= 2 ? 1 : 0) + (grade >= 4 ? 1 : 0);
                    for (int row = 0; row < lineRows; row++)
                    {
                        float baseF = row == 0 ? 5.5f : -8f - (row - 1) * 4f;
                        int rowHalf = row == 0 ? halfLen : Mathf.Max(5, halfLen - 4 * row);
                        for (int x = -rowHalf; x <= rowHalf; x++)
                        {
                            float jog = ((x + 1000) % 8 < 4) ? 0f : 2.4f;
                            if (row > 0)
                            {
                                jog = ((x + 1000) % 6 < 3) ? 0f : 1.8f;
                            }
                            IntVec3 c = OffsetCell(map, spot, dir, baseF + jog, perp, x);
                            if (TrySpawnBlueprint(map, trenchDef, c, faction, Rot4.North) != null)
                            {
                                placed++;
                            }
                        }
                    }
                }

                // 4) Reserve scattered building spots (houses and bunkers) so that later turrets and
                // conduits never end up inside a house footprint.
                List<IntVec3> houseCenters = new List<IntVec3>();
                List<IntVec3> bunkerCenters = new List<IntVec3>();
                List<IntVec3> allCenters = new List<IntVec3>();
                float houseLateral = Mathf.Max(5f, halfLen * 0.85f);
                int attempts = 0;
                int maxAttempts = houseCount * 16;
                while (houseCenters.Count < houseCount && attempts++ < maxAttempts)
                {
                    int slot = houseCenters.Count;
                    float lateral = ScatterLateral(slot, attempts) * houseLateral;
                    float forward = -4.5f - (slot % 3) * 3.6f - ((attempts / (houseCount + 1)) % 4) * 3.0f;
                    IntVec3 hc = OffsetCell(map, spot, dir, forward, perp, lateral);
                    if (!IsAreaFreeForHouse(map, hc, 2, allCenters, 7.5f))
                    {
                        continue;
                    }
                    houseCenters.Add(hc);
                    allCenters.Add(hc);
                }
                for (int b = 0; b < bunkers; b++)
                {
                    IntVec3 bc = IntVec3.Invalid;
                    for (int attempt = 0; attempt < 14; attempt++)
                    {
                        float lateral = (b - (bunkers - 1) * 0.5f) * 9f + (attempt % 2 == 0 ? 0f : (b % 2 == 0 ? 3.5f : -3.5f));
                        float forward = -3.5f - (b % 2) * 3f - (attempt / 2) * 2.5f;
                        IntVec3 cand = OffsetCell(map, spot, dir, forward, perp, lateral);
                        if (IsAreaFreeForHouse(map, cand, 2, allCenters, 7.5f))
                        {
                            bc = cand;
                            break;
                        }
                    }
                    if (!bc.IsValid)
                    {
                        continue;
                    }
                    bunkerCenters.Add(bc);
                    allCenters.Add(bc);
                }

                // 5) Steel bunker strongpoints: wall/door blueprints only (no pre-set floor or roof).
                for (int b = 0; b < bunkerCenters.Count; b++)
                {
                    placed += BuildBunker(map, bunkerCenters[b], dir, perp, faction);
                }

                // 6) Scattered 5x5 houses: wall/door blueprints only.
                for (int h = 0; h < houseCenters.Count; h++)
                {
                    placed += BuildHouseFrames(map, houseCenters[h], dir, faction, worker);
                }

                // 7) Turret emplacements (blueprints; they are powered once the grid is built).
                List<Thing> turretBps = new List<Thing>();
                if (turretDef != null)
                {
                    int turretSpacing = 4;
                    int frontTurrets = Mathf.Min(turretCount, 5);
                    int baseFront = Mathf.Max(2, turretCount - 4);
                    for (int t = 0; t < turretCount; t++)
                    {
                        bool innerRow = t >= baseFront && t < baseFront + 4 && baseFront > 0 && turretCount >= 6;
                        float lateral;
                        float forward;
                        if (innerRow)
                        {
                            int idx = t - baseFront;
                            lateral = (idx - 1.5f) * 7f;
                            forward = -7f - (idx % 2) * 2f;
                        }
                        else
                        {
                            int outerIndex = t < baseFront ? t : t - 4;
                            int outerCount = Mathf.Max(1, frontTurrets);
                            lateral = (outerIndex - (outerCount - 1) * 0.5f) * turretSpacing;
                            forward = 3.5f + grade * 0.4f;
                        }
                        IntVec3 tc = OffsetCell(map, spot, dir, forward, perp, lateral);
                        if (!IsAreaFreeAt(map, tc))
                        {
                            continue;
                        }
                        Thing turret = TrySpawnBlueprint(map, turretDef, tc, faction, Rot4.North);
                        if (turret != null)
                        {
                            placed++;
                            turretBps.Add(turret);
                        }
                    }
                }

                // 8) Power grid: wind turbines + solar panels nearby, conduits and batteries in some
                // rooms. Everything is blueprinted and wired together with conduit blueprints.
                List<IntVec3> netCells = new List<IntVec3>();
                int windPlaced = 0;
                int solarPlaced = 0;
                int generatorsPlaced = 0;
                if (windDef != null)
                {
                    for (int i = 0; i < windCount; i++)
                    {
                        Thing bp = PlaceNearbyBuilding(map, windDef, spot, dir, perp, faction, -20 - grade, -46, halfLen + 28, halfLen + 4);
                        if (bp == null)
                        {
                            break;
                        }
                        windPlaced++;
                        placed++;
                        placed += ConnectBlueprintToNet(map, conduitDef, netCells, bp, IntVec3.Invalid, faction);
                    }
                }
                if (windPlaced == 0 && genDef != null)
                {
                    for (int i = 0; i < Mathf.Max(1, 1 + grade / 2); i++)
                    {
                        Thing bp = PlaceNearbyBuilding(map, genDef, spot, dir, perp, faction, -20 - grade, -42, halfLen + 24, halfLen / 2 + 4);
                        if (bp == null)
                        {
                            break;
                        }
                        generatorsPlaced++;
                        placed++;
                        placed += ConnectBlueprintToNet(map, conduitDef, netCells, bp, IntVec3.Invalid, faction);
                    }
                }
                if (solarDef != null)
                {
                    for (int i = 0; i < solarCount; i++)
                    {
                        Thing bp = PlaceNearbyBuilding(map, solarDef, spot, dir, perp, faction, -14 - grade, -46, halfLen + 30, halfLen + 8);
                        if (bp == null)
                        {
                            break;
                        }
                        solarPlaced++;
                        placed++;
                        placed += ConnectBlueprintToNet(map, conduitDef, netCells, bp, IntVec3.Invalid, faction);
                    }
                }

                // 8b) Batteries in some rooms that get conduits routed to their entrance (every
                // bunker plus every other house).
                List<IntVec3> batteryRooms = new List<IntVec3>();
                for (int b = 0; b < bunkerCenters.Count; b++)
                {
                    batteryRooms.Add(bunkerCenters[b]);
                }
                for (int h = 0; h < houseCenters.Count; h += 2)
                {
                    batteryRooms.Add(houseCenters[h]);
                }
                if (batteryRooms.Count == 0 && houseCenters.Count > 0)
                {
                    batteryRooms.Add(houseCenters[0]);
                }
                int batteriesPlaced = 0;
                for (int r = 0; r < batteryRooms.Count && batteryDef != null; r++)
                {
                    Thing battery = TryPlaceBatteryInRoom(map, batteryRooms[r], dir, faction, batteryDef);
                    if (battery == null)
                    {
                        continue;
                    }
                    batteriesPlaced++;
                    placed++;
                    IntVec3 outside = RoomDoorOutside(map, batteryRooms[r], dir, conduitDef);
                    if (conduitDef != null && netCells.Count > 0)
                    {
                        placed += ConnectBlueprintToNet(map, conduitDef, netCells, battery, outside, faction);
                    }
                    else
                    {
                        RegisterBlueprintCells(netCells, battery);
                    }
                }

                // 8c) Turrets draw power from the same grid.
                if (conduitDef != null && netCells.Count > 0)
                {
                    for (int t = 0; t < turretBps.Count; t++)
                    {
                        placed += ConnectBlueprintToNet(map, conduitDef, netCells, turretBps[t], IntVec3.Invalid, faction);
                    }
                }

                // 9) Supply depot: drop the construction materials as raw stacks on the ground near
                // the site so the sappers have to haul them to the blueprints and build everything.
                int depotStacks = 0;
                try
                {
                    Dictionary<ThingDef, int> totals = CollectBlueprintCosts(map, spot, faction, 95f);
                    int trucks = 0;
                    if (KenosesSupplyDelivery.TryStart(map, spot, approach, dir, faction, totals, out trucks) && trucks > 0)
                    {
                        depotStacks = totals.Count;
                    }
                    else
                    {
                        Log.WarningOnce("[Kenoses] Foothold truck delivery unavailable; using ground depot fallback.", 0x4B54524D);
                        depotStacks = SpawnMaterialDepot(map, spot, dir, perp, faction, totals);
                    }
                }
                catch (Exception depotEx)
                {
                    Log.WarningOnce("[Kenoses] Foothold supply depot failed: " + depotEx.Message, 0x4B464450);
                }
                Log.Message("[Kenoses] Foothold planned from scratch (grade " + grade + ", front " + frontName + "): " + placed + " blueprints, houses=" + houseCenters.Count + ", bunkers=" + bunkerCenters.Count + ", turrets=" + turretBps.Count + ", wind=" + windPlaced + ", solar=" + solarPlaced + ", generators=" + generatorsPlaced + ", batteries=" + batteriesPlaced + ", supply stacks=" + depotStacks + ".");
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Foothold planning failed: " + ex.Message, 0x4B464650);
            }
            return placed;
        }

        // ------------------------------------------------------------------ blueprints

        private static Thing TrySpawnBlueprint(Map map, ThingDef def, IntVec3 cell, Faction faction, Rot4 rot)
        {
            if (def == null)
            {
                return null;
            }
            ThingDef stuff = def.MadeFromStuff ? ThingDefOf.Steel : null;
            return TrySpawnBlueprint(map, def, cell, faction, rot, stuff);
        }

        /// <summary>Spawns an empty blueprint (no materials delivered). Returns the Blueprint or null.</summary>
        private static Thing TrySpawnBlueprint(Map map, ThingDef def, IntVec3 cell, Faction faction, Rot4 rot, ThingDef stuff)
        {
            if (map == null || def == null || faction == null || !cell.InBounds(map))
            {
                return null;
            }
            try
            {
                if (def.blueprintDef == null || def.category != ThingCategory.Building)
                {
                    return null;
                }
                if (def.MadeFromStuff && stuff == null)
                {
                    stuff = ThingDefOf.Steel;
                }
                CellRect rect = GenAdj.OccupiedRect(cell, rot, def.size);
                if (!rect.InBounds(map))
                {
                    return null;
                }
                foreach (IntVec3 c in rect)
                {
                    if (!c.InBounds(map))
                    {
                        return null;
                    }
                    List<Thing> existing = map.thingGrid.ThingsListAt(c);
                    for (int i = existing.Count - 1; i >= 0; i--)
                    {
                        Thing t = existing[i];
                        if (t == null || t.def == null)
                        {
                            continue;
                        }
                        if (t is Plant)
                        {
                            try
                            {
                                t.Destroy(DestroyMode.Vanish);
                            }
                            catch
                            {
                            }
                            continue;
                        }
                        if (t is Blueprint || t is Frame)
                        {
                            return null;
                        }
                        if (t.def.category == ThingCategory.Building || t.def.category == ThingCategory.Pawn)
                        {
                            return null;
                        }
                    }
                }
                if (!GenConstruct.CanPlaceBlueprintAt(def, cell, rot, map, true, null, null, stuff, true, true).Accepted)
                {
                    return null;
                }
                Blueprint_Build bp = GenConstruct.PlaceBlueprintForBuild(def, cell, map, rot, faction, stuff, null, null, false);
                if (bp == null)
                {
                    return null;
                }
                try
                {
                    if (bp.TryGetComp<CompForbiddable>() != null)
                    {
                        bp.SetForbidden(false);
                    }
                }
                catch
                {
                }
                return bp;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Kept for compatibility: now spawns an empty blueprint instead of a finished building.</summary>
        private static bool TrySpawnFinished(Map map, ThingDef def, IntVec3 cell, Faction faction, Rot4 rot)
        {
            return TrySpawnBlueprint(map, def, cell, faction, rot) != null;
        }

        private static Thing TrySpawnFrame(Map map, ThingDef def, IntVec3 cell, Faction faction, Rot4 rot)
        {
            return TrySpawnBlueprint(map, def, cell, faction, rot);
        }

        private static bool TryPlaceFrame(Map map, string[] defNames, IntVec3 cell, Faction faction, Pawn worker)
        {
            if (!cell.InBounds(map))
            {
                return false;
            }
            for (int i = 0; i < defNames.Length; i++)
            {
                try
                {
                    ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defNames[i]);
                    if (def == null || def.category != ThingCategory.Building)
                    {
                        continue;
                    }
                    if (TrySpawnBlueprint(map, def, cell, faction, Rot4.North) != null)
                    {
                        return true;
                    }
                }
                catch
                {
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ structure blueprints

        /// <summary>
        /// Plans a 5x5 house shell (steel wall/door blueprints only). No pre-set floor or roof: the
        /// raiders have to haul materials and build the shell themselves.
        /// </summary>
        private static int BuildHouseFrames(Map map, IntVec3 center, Vector3 dir, Faction faction, Pawn worker)
        {
            int count = 0;
            ThingDef wallDef = ThingDefOf.Wall != null ? ThingDefOf.Wall : DefDatabase<ThingDef>.GetNamedSilentFail("Wall");
            ThingDef doorDef = ThingDefOf.Door != null ? ThingDefOf.Door : DefDatabase<ThingDef>.GetNamedSilentFail("Door");
            int half = 2;
            int doorDx = Mathf.Abs(dir.x) >= Mathf.Abs(dir.z) ? (dir.x >= 0f ? 1 : -1) : 0;
            int doorDz = doorDx == 0 ? (dir.z >= 0f ? 1 : -1) : 0;
            for (int dx = -half; dx <= half; dx++)
            {
                for (int dz = -half; dz <= half; dz++)
                {
                    IntVec3 c = new IntVec3(center.x + dx, 0, center.z + dz);
                    if (!c.InBounds(map))
                    {
                        continue;
                    }
                    bool edge = Mathf.Abs(dx) == half || Mathf.Abs(dz) == half;
                    if (!edge)
                    {
                        continue;
                    }
                    try
                    {
                        bool isDoor = (doorDx != 0 && dx == doorDx * half && dz == 0)
                            || (doorDz != 0 && dz == doorDz * half && dx == 0);
                        ThingDef part = isDoor && doorDef != null ? doorDef : wallDef;
                        if (part == null)
                        {
                            continue;
                        }
                        Rot4 rot = isDoor && doorDx != 0 ? Rot4.East : Rot4.North;
                        if (TrySpawnBlueprint(map, part, c, faction, rot) != null)
                        {
                            count++;
                        }
                    }
                    catch
                    {
                    }
                }
            }
            return count;
        }

        private static int BuildBunker(Map map, IntVec3 center, Vector3 dir, Vector3 perp, Faction faction)
        {
            int count = 0;
            ThingDef wallDef = ThingDefOf.Wall != null ? ThingDefOf.Wall : DefDatabase<ThingDef>.GetNamedSilentFail("Wall");
            ThingDef doorDef = ThingDefOf.Door != null ? ThingDefOf.Door : DefDatabase<ThingDef>.GetNamedSilentFail("Door");
            int halfW = 2;
            int halfH = 2;
            IntVec3 c0 = new IntVec3(center.x, 0, center.z);
            int doorDx = Mathf.Abs(dir.x) >= Mathf.Abs(dir.z) ? (dir.x >= 0f ? 1 : -1) : 0;
            int doorDz = doorDx == 0 ? (dir.z >= 0f ? 1 : -1) : 0;
            for (int dx = -halfW; dx <= halfW; dx++)
            {
                for (int dz = -halfH; dz <= halfH; dz++)
                {
                    IntVec3 c = new IntVec3(c0.x + dx, 0, c0.z + dz);
                    if (!c.InBounds(map))
                    {
                        continue;
                    }
                    bool edge = Mathf.Abs(dx) == halfW || Mathf.Abs(dz) == halfH;
                    if (!edge)
                    {
                        continue;
                    }
                    try
                    {
                        bool isDoor = (doorDx != 0 && dx == doorDx * halfW && dz == 0)
                            || (doorDz != 0 && dz == doorDz * halfH && dx == 0);
                        ThingDef def = isDoor && doorDef != null ? doorDef : wallDef;
                        if (def == null)
                        {
                            continue;
                        }
                        Rot4 rot = isDoor && doorDx != 0 ? Rot4.East : Rot4.North;
                        if (TrySpawnBlueprint(map, def, c, faction, rot) != null)
                        {
                            count++;
                        }
                    }
                    catch
                    {
                    }
                }
            }
            return count;
        }

        // ------------------------------------------------------------------ power grid

        private static Thing PlaceNearbyBuilding(Map map, ThingDef def, IntVec3 spot, Vector3 dir, Vector3 perp, Faction faction, int forwardNear, int forwardFar, int lateralMax, int lateralStart)
        {
            if (map == null || def == null || faction == null)
            {
                return null;
            }
            if (forwardFar > forwardNear)
            {
                int tmp = forwardNear;
                forwardNear = forwardFar;
                forwardFar = tmp;
            }
            if (lateralMax < lateralStart)
            {
                lateralStart = lateralMax;
            }
            for (int f = forwardNear; f >= forwardFar; f -= 3)
            {
                for (int offset = 0; offset <= lateralMax - lateralStart; offset += 3)
                {
                    for (int side = 0; side < 2; side++)
                    {
                        if (offset == 0 && side == 1)
                        {
                            continue;
                        }
                        int lat = side == 0 ? lateralStart + offset : -(lateralStart + offset);
                        IntVec3 cell = OffsetCell(map, spot, dir, f, perp, lat);
                        Thing bp = TrySpawnBlueprint(map, def, cell, faction, Rot4.North);
                        if (bp == null)
                        {
                            bp = TrySpawnBlueprint(map, def, cell, faction, Rot4.East);
                        }
                        if (bp != null)
                        {
                            return bp;
                        }
                    }
                }
            }
            return null;
        }

        private static void RegisterBlueprintCells(List<IntVec3> netCells, Thing thing)
        {
            if (netCells == null || thing == null)
            {
                return;
            }
            try
            {
                foreach (IntVec3 c in thing.OccupiedRect())
                {
                    if (c.InBounds(thing.Map) && !netCells.Contains(c))
                    {
                        netCells.Add(c);
                    }
                }
            }
            catch
            {
                if (!netCells.Contains(thing.Position))
                {
                    netCells.Add(thing.Position);
                }
            }
        }

        private static int ConnectBlueprintToNet(Map map, ThingDef conduitDef, List<IntVec3> netCells, Thing node, IntVec3 forcedGoal, Faction faction)
        {
            if (map == null || node == null || netCells == null || node.Destroyed)
            {
                return 0;
            }
            int conduits = 0;
            if (conduitDef != null && netCells.Count > 0)
            {
                CellRect nodeRect = node.OccupiedRect();
                conduits = ConnectConduit(map, conduitDef, netCells, nodeRect, forcedGoal, faction);
            }
            RegisterBlueprintCells(netCells, node);
            return conduits;
        }

        private static bool IsConduitBlueprintAt(Map map, IntVec3 c, ThingDef conduitDef)
        {
            if (map == null || conduitDef == null || !c.InBounds(map))
            {
                return false;
            }
            List<Thing> things = map.thingGrid.ThingsListAt(c);
            for (int i = 0; i < things.Count; i++)
            {
                Blueprint bp = things[i] as Blueprint;
                if (bp != null && bp.def != null && bp.def.entityDefToBuild == conduitDef)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsConduitCellFree(Map map, IntVec3 c, ThingDef conduitDef)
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
                if (t.def.category == ThingCategory.Building || t is Frame)
                {
                    return false;
                }
                if (t is Blueprint)
                {
                    if (conduitDef != null && t.def.entityDefToBuild == conduitDef)
                    {
                        continue;
                    }
                    return false;
                }
            }
            return true;
        }

        /// <summary>Routes a conduit blueprint path (4-connected, so the conduits form one power net)
        /// from the existing net cells to a free cell next to the target blueprint.</summary>
        private static int ConnectConduit(Map map, ThingDef conduitDef, List<IntVec3> netCells, CellRect targetRect, IntVec3 forcedGoal, Faction faction)
        {
            if (map == null || conduitDef == null || netCells == null || netCells.Count == 0)
            {
                return 0;
            }
            try
            {
                int minX = int.MaxValue;
                int maxX = int.MinValue;
                int minZ = int.MaxValue;
                int maxZ = int.MinValue;
                for (int i = 0; i < netCells.Count; i++)
                {
                    IntVec3 n = netCells[i];
                    if (n.x < minX) minX = n.x;
                    if (n.x > maxX) maxX = n.x;
                    if (n.z < minZ) minZ = n.z;
                    if (n.z > maxZ) maxZ = n.z;
                }
                if (targetRect.minX < minX) minX = targetRect.minX;
                if (targetRect.maxX > maxX) maxX = targetRect.maxX;
                if (targetRect.minZ < minZ) minZ = targetRect.minZ;
                if (targetRect.maxZ > maxZ) maxZ = targetRect.maxZ;
                if (forcedGoal.IsValid)
                {
                    if (forcedGoal.x < minX) minX = forcedGoal.x;
                    if (forcedGoal.x > maxX) maxX = forcedGoal.x;
                    if (forcedGoal.z < minZ) minZ = forcedGoal.z;
                    if (forcedGoal.z > maxZ) maxZ = forcedGoal.z;
                }
                int margin = 26;
                minX = Mathf.Max(1, minX - margin);
                maxX = Mathf.Min(map.Size.x - 2, maxX + margin);
                minZ = Mathf.Max(1, minZ - margin);
                maxZ = Mathf.Min(map.Size.z - 2, maxZ + margin);
                int w = maxX - minX + 1;
                int h = maxZ - minZ + 1;
                if (w <= 0 || h <= 0)
                {
                    return 0;
                }
                int total = w * h;
                CellRect goalArea = forcedGoal.IsValid ? CellRect.SingleCell(forcedGoal).ExpandedBy(1) : targetRect.ExpandedBy(1);
                int[] prev = new int[total];
                for (int i = 0; i < total; i++)
                {
                    prev[i] = -1;
                }
                int[] queue = new int[total];
                int qh = 0;
                int qt = 0;
                IntVec3[] dirs = { new IntVec3(1, 0, 0), new IntVec3(-1, 0, 0), new IntVec3(0, 0, 1), new IntVec3(0, 0, -1) };
                for (int i = 0; i < netCells.Count; i++)
                {
                    IntVec3 n = netCells[i];
                    for (int d = 0; d < 4; d++)
                    {
                        IntVec3 c = n + dirs[d];
                        if (c.x < minX || c.x > maxX || c.z < minZ || c.z > maxZ)
                        {
                            continue;
                        }
                        int idx = (c.z - minZ) * w + (c.x - minX);
                        if (prev[idx] != -1)
                        {
                            continue;
                        }
                        if (!IsConduitCellFree(map, c, conduitDef))
                        {
                            continue;
                        }
                        prev[idx] = -2;
                        queue[qt++] = idx;
                    }
                }
                int goalIdx = -1;
                while (qh < qt)
                {
                    int idx = queue[qh++];
                    int cx = (idx % w) + minX;
                    int cz = (idx / w) + minZ;
                    IntVec3 c = new IntVec3(cx, 0, cz);
                    if (goalArea.Contains(c))
                    {
                        goalIdx = idx;
                        break;
                    }
                    for (int d = 0; d < 4; d++)
                    {
                        IntVec3 nc = c + dirs[d];
                        if (nc.x < minX || nc.x > maxX || nc.z < minZ || nc.z > maxZ)
                        {
                            continue;
                        }
                        int ni = (nc.z - minZ) * w + (nc.x - minX);
                        if (prev[ni] != -1)
                        {
                            continue;
                        }
                        if (!IsConduitCellFree(map, nc, conduitDef))
                        {
                            continue;
                        }
                        prev[ni] = idx;
                        queue[qt++] = ni;
                    }
                }
                if (goalIdx < 0)
                {
                    return 0;
                }
                int placed = 0;
                int cur = goalIdx;
                int guard = 0;
                while (cur >= 0 && guard++ < total)
                {
                    int cx = (cur % w) + minX;
                    int cz = (cur / w) + minZ;
                    IntVec3 c = new IntVec3(cx, 0, cz);
                    if (!IsConduitBlueprintAt(map, c, conduitDef))
                    {
                        if (TrySpawnBlueprint(map, conduitDef, c, faction, Rot4.North) != null)
                        {
                            placed++;
                        }
                    }
                    if (!netCells.Contains(c))
                    {
                        netCells.Add(c);
                    }
                    cur = prev[cur];
                }
                return placed;
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>Places a battery blueprint inside a 5x5 room (interior is 3x3, kept clear of the door).</summary>
        private static Thing TryPlaceBatteryInRoom(Map map, IntVec3 roomCenter, Vector3 dir, Faction faction, ThingDef batteryDef)
        {
            if (map == null || batteryDef == null || !roomCenter.InBounds(map))
            {
                return null;
            }
            int cx = roomCenter.x;
            int cz = roomCenter.z;
            int doorDx = Mathf.Abs(dir.x) >= Mathf.Abs(dir.z) ? (dir.x >= 0f ? 1 : -1) : 0;
            int doorDz = doorDx == 0 ? (dir.z >= 0f ? 1 : -1) : 0;
            IntVec3 doorInside = new IntVec3(cx - doorDx, 0, cz - doorDz);
            Rot4[] rots = { Rot4.North, Rot4.East };
            IntVec3[] anchors =
            {
                new IntVec3(cx - 1, 0, cz - 1),
                new IntVec3(cx, 0, cz - 1),
                new IntVec3(cx - 1, 0, cz),
                new IntVec3(cx, 0, cz)
            };
            for (int r = 0; r < rots.Length; r++)
            {
                for (int a = 0; a < anchors.Length; a++)
                {
                    IntVec3 c = anchors[a];
                    if (!c.InBounds(map))
                    {
                        continue;
                    }
                    CellRect rect = GenAdj.OccupiedRect(c, rots[r], batteryDef.size);
                    bool ok = true;
                    foreach (IntVec3 rc in rect)
                    {
                        if (Mathf.Abs(rc.x - cx) > 1 || Mathf.Abs(rc.z - cz) > 1 || rc == doorInside || !IsAreaFreeAt(map, rc))
                        {
                            ok = false;
                            break;
                        }
                    }
                    if (!ok)
                    {
                        continue;
                    }
                    Thing bp = TrySpawnBlueprint(map, batteryDef, c, faction, rots[r]);
                    if (bp != null)
                    {
                        return bp;
                    }
                }
            }
            return null;
        }

        private static IntVec3 RoomDoorOutside(Map map, IntVec3 roomCenter, Vector3 dir, ThingDef conduitDef)
        {
            if (map == null || !roomCenter.InBounds(map))
            {
                return IntVec3.Invalid;
            }
            int doorDx = Mathf.Abs(dir.x) >= Mathf.Abs(dir.z) ? (dir.x >= 0f ? 1 : -1) : 0;
            int doorDz = doorDx == 0 ? (dir.z >= 0f ? 1 : -1) : 0;
            IntVec3 c = new IntVec3(roomCenter.x + doorDx * 3, 0, roomCenter.z + doorDz * 3);
            if (c.InBounds(map) && (IsConduitCellFree(map, c, conduitDef) || IsConduitBlueprintAt(map, c, conduitDef)))
            {
                return c;
            }
            foreach (IntVec3 cand in GenRadial.RadialCellsAround(roomCenter, 5f, true))
            {
                int dx = cand.x - roomCenter.x;
                int dz = cand.z - roomCenter.z;
                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) < 3)
                {
                    continue;
                }
                if (cand.InBounds(map) && (IsConduitCellFree(map, cand, conduitDef) || IsConduitBlueprintAt(map, cand, conduitDef)))
                {
                    return cand;
                }
            }
            return IntVec3.Invalid;
        }

        // ------------------------------------------------------------------ supply depot + builder jobs

        private static Dictionary<ThingDef, int> CollectBlueprintCosts(Map map, IntVec3 spot, Faction faction, float radius)
        {
            Dictionary<ThingDef, int> totals = new Dictionary<ThingDef, int>();
            if (map == null || faction == null)
            {
                return totals;
            }
            foreach (IntVec3 c in GenRadial.RadialCellsAround(spot, radius, true))
            {
                if (!c.InBounds(map))
                {
                    continue;
                }
                List<Thing> things = map.thingGrid.ThingsListAt(c);
                for (int i = 0; i < things.Count; i++)
                {
                    Blueprint bp = things[i] as Blueprint;
                    if (bp == null || bp.Destroyed || bp.Faction != faction)
                    {
                        continue;
                    }
                    List<ThingDefCountClass> cost = null;
                    try
                    {
                        cost = bp.TotalMaterialCost();
                    }
                    catch
                    {
                        cost = null;
                    }
                    if (cost == null)
                    {
                        continue;
                    }
                    for (int k = 0; k < cost.Count; k++)
                    {
                        ThingDefCountClass entry = cost[k];
                        if (entry == null || entry.thingDef == null || entry.count <= 0)
                        {
                            continue;
                        }
                        int cur;
                        totals.TryGetValue(entry.thingDef, out cur);
                        totals[entry.thingDef] = cur + entry.count;
                    }
                }
            }
            return totals;
        }

        private static int SpawnMaterialDepot(Map map, IntVec3 spot, Vector3 dir, Vector3 perp, Faction faction, Dictionary<ThingDef, int> totals)
        {
            return SpawnMaterialDepotAt(map, spot, 48f, faction, totals);
        }

        public static int SpawnMaterialDepotAt(Map map, IntVec3 center, float radius, Faction faction, Dictionary<ThingDef, int> totals)
        {
            if (map == null || totals == null || totals.Count == 0)
            {
                return 0;
            }
            if (!center.IsValid || !center.InBounds(map))
            {
                center = map.Center;
            }
            List<IntVec3> cells = new List<IntVec3>();
            foreach (IntVec3 c in GenRadial.RadialCellsAround(center, Mathf.Max(4f, radius), true))
            {
                if (!c.InBounds(map) || !c.Walkable(map) || c.Fogged(map))
                {
                    continue;
                }
                bool ok = true;
                List<Thing> things = map.thingGrid.ThingsListAt(c);
                for (int i = 0; i < things.Count; i++)
                {
                    Thing t = things[i];
                    if (t == null || t.def == null)
                    {
                        continue;
                    }
                    if (t.def.category == ThingCategory.Building || t.def.category == ThingCategory.Item || t is Blueprint || t is Frame || t is Pawn)
                    {
                        ok = false;
                        break;
                    }
                }
                if (ok)
                {
                    cells.Add(c);
                }
            }
            if (cells.Count == 0)
            {
                return 0;
            }
            int placed = 0;
            int cellIdx = 0;
            foreach (KeyValuePair<ThingDef, int> kv in totals)
            {
                ThingDef def = kv.Key;
                int left = kv.Value;
                if (def == null || left <= 0 || def.category != ThingCategory.Item)
                {
                    continue;
                }
                int stackLimit = Mathf.Max(1, def.stackLimit);
                while (left > 0 && cellIdx < cells.Count)
                {
                    int stack = Mathf.Min(left, stackLimit);
                    Thing mat = null;
                    try
                    {
                        mat = ThingMaker.MakeThing(def, null);
                    }
                    catch
                    {
                        mat = null;
                    }
                    if (mat == null)
                    {
                        break;
                    }
                    mat.stackCount = stack;
                    try
                    {
                        if (mat.TryGetComp<CompForbiddable>() != null)
                        {
                            mat.SetForbidden(false);
                        }
                    }
                    catch
                    {
                    }
                    IntVec3 cell = cells[cellIdx++];
                    try
                    {
                        GenSpawn.Spawn(mat, cell, map, WipeMode.Vanish);
                        placed++;
                    }
                    catch
                    {
                        try
                        {
                            mat.Destroy(DestroyMode.Vanish);
                        }
                        catch
                        {
                        }
                    }
                    left -= stack;
                }
            }
            return placed;
        }

        private static bool MissingMaterial(Thing needer, out ThingDef def, out int count)
        {
            def = null;
            count = 0;
            if (needer == null)
            {
                return false;
            }
            Frame frame = needer as Frame;
            Blueprint bp = needer as Blueprint;
            List<ThingDefCountClass> cost = null;
            try
            {
                if (frame != null)
                {
                    cost = frame.TotalMaterialCost();
                }
                else if (bp != null)
                {
                    cost = bp.TotalMaterialCost();
                }
            }
            catch
            {
                cost = null;
            }
            if (cost == null)
            {
                return false;
            }
            for (int i = 0; i < cost.Count; i++)
            {
                ThingDefCountClass e = cost[i];
                if (e == null || e.thingDef == null || e.count <= 0)
                {
                    continue;
                }
                int need;
                if (frame != null)
                {
                    need = frame.ThingCountNeeded(e.thingDef);
                }
                else
                {
                    need = e.count;
                    try
                    {
                        IHaulEnroute enroute = bp as IHaulEnroute;
                        if (enroute != null && bp.Map != null)
                        {
                            need -= bp.Map.enrouteManager.GetEnroute(enroute, e.thingDef, null);
                        }
                    }
                    catch
                    {
                    }
                }
                if (need > 0)
                {
                    def = e.thingDef;
                    count = need;
                    return true;
                }
            }
            return false;
        }

        private static Thing FindResource(Pawn pawn, ThingDef def)
        {
            if (pawn == null || pawn.Map == null || def == null)
            {
                return null;
            }
            try
            {
                return GenClosest.ClosestThingReachable(
                    pawn.Position,
                    pawn.Map,
                    ThingRequest.ForDef(def),
                    PathEndMode.ClosestTouch,
                    TraverseParms.For(pawn, Danger.Deadly),
                    9999f,
                    delegate(Thing t)
                    {
                        return t != null && t.Spawned && t.stackCount > 0 && !t.IsForbidden(pawn) && t.def == def;
                    });
            }
            catch
            {
                return null;
            }
        }

        private static Job MakeDeliverJob(Pawn pawn, Thing needer, ThingDef def, int needCount)
        {
            Thing res = FindResource(pawn, def);
            if (res == null)
            {
                return null;
            }
            int capacity = Mathf.Max(1, pawn.carryTracker.MaxStackSpaceEver(def));
            int count = Mathf.Min(needCount, Mathf.Min(res.stackCount, capacity));
            if (count <= 0)
            {
                return null;
            }
            Job job = JobMaker.MakeJob(JobDefOf.HaulToContainer);
            job.targetA = res;
            job.targetB = needer;
            job.targetC = needer;
            job.count = count;
            job.haulMode = HaulMode.ToContainer;
            return job;
        }

        /// <summary>Finds the next construction job for a foothold builder: finish a frame that has all
        /// materials, otherwise haul the missing material from the supply depot to the nearest blueprint/frame.</summary>
        public static Job FindConstructionJob(Pawn pawn)
        {
            if (pawn == null || !pawn.Spawned || pawn.Map == null || pawn.Faction == null)
            {
                return null;
            }
            Map map = pawn.Map;
            Faction faction = pawn.Faction;
            float maxDistSq = 70f * 70f;
            // Pass 1: nearest frame with all materials delivered that is not finished yet.
            Frame bestFrame = null;
            float bestFrameDist = float.MaxValue;
            try
            {
                List<Thing> frames = map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingFrame);
                for (int i = 0; i < frames.Count; i++)
                {
                    Frame f = frames[i] as Frame;
                    if (f == null || f.Destroyed || f.Faction != faction)
                    {
                        continue;
                    }
                    if (f.workDone >= f.WorkToBuild)
                    {
                        continue;
                    }
                    if (!f.IsCompleted())
                    {
                        continue;
                    }
                    if (f.IsForbidden(pawn))
                    {
                        continue;
                    }
                    float d = f.Position.DistanceToSquared(pawn.Position);
                    if (d > maxDistSq || d >= bestFrameDist)
                    {
                        continue;
                    }
                    if (!pawn.CanReach(f, PathEndMode.Touch, Danger.Deadly))
                    {
                        continue;
                    }
                    bestFrame = f;
                    bestFrameDist = d;
                }
            }
            catch
            {
                bestFrame = null;
            }
            if (bestFrame != null)
            {
                try
                {
                    return JobMaker.MakeJob(JobDefOf.FinishFrame, bestFrame);
                }
                catch
                {
                    return null;
                }
            }
            // Pass 2: deliver missing materials to the nearest reachable blueprint or frame.
            List<KeyValuePair<float, Thing>> candidates = new List<KeyValuePair<float, Thing>>();
            try
            {
                List<Thing> frames = map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingFrame);
                for (int i = 0; i < frames.Count; i++)
                {
                    Thing t = frames[i];
                    if (t == null || t.Destroyed || t.Faction != faction || t.IsForbidden(pawn))
                    {
                        continue;
                    }
                    float d = t.Position.DistanceToSquared(pawn.Position);
                    if (d <= maxDistSq)
                    {
                        candidates.Add(new KeyValuePair<float, Thing>(d, t));
                    }
                }
                List<Thing> blueprints = map.listerThings.ThingsInGroup(ThingRequestGroup.Blueprint);
                for (int i = 0; i < blueprints.Count; i++)
                {
                    Thing t = blueprints[i];
                    if (t == null || t.Destroyed || t.Faction != faction || t.IsForbidden(pawn))
                    {
                        continue;
                    }
                    float d = t.Position.DistanceToSquared(pawn.Position);
                    if (d <= maxDistSq)
                    {
                        candidates.Add(new KeyValuePair<float, Thing>(d, t));
                    }
                }
            }
            catch
            {
            }
            if (candidates.Count == 0)
            {
                return null;
            }
            candidates.Sort(delegate(KeyValuePair<float, Thing> a, KeyValuePair<float, Thing> b)
            {
                return a.Key.CompareTo(b.Key);
            });
            int tried = 0;
            for (int i = 0; i < candidates.Count && tried < 6; i++)
            {
                Thing needer = candidates[i].Value;
                if (needer == null || needer.Destroyed || !needer.Spawned)
                {
                    continue;
                }
                if (!pawn.CanReach(needer, PathEndMode.Touch, Danger.Deadly))
                {
                    continue;
                }
                ThingDef def;
                int needCount;
                if (!MissingMaterial(needer, out def, out needCount))
                {
                    continue;
                }
                tried++;
                Job job = MakeDeliverJob(pawn, needer, def, needCount);
                if (job != null)
                {
                    return job;
                }
            }
            return null;
        }

        private static float ScatterLateral(int slot, int attempt)
        {
            // Deterministic scattered lateral placement in [-1, 1] with varied signs/offsets.
            float t = (slot * 0.61803399f + 0.17f + (attempt / 4) * 0.23f) % 1f;
            if (t < 0f)
            {
                t += 1f;
            }
            float sign = (((slot + attempt / 3) & 1) == 0) ? 1f : -1f;
            return sign * (0.25f + 0.75f * t);
        }

        private static IntVec3 ClampCell(Map map, int x, int z)
        {
            return new IntVec3(Mathf.Clamp(x, 3, map.Size.x - 4), 0, Mathf.Clamp(z, 3, map.Size.z - 4));
        }

        private static bool IsAreaFreeAt(Map map, IntVec3 cell)
        {
            if (map == null || !cell.InBounds(map))
            {
                return false;
            }
            List<Thing> things = map.thingGrid.ThingsListAt(cell);
            for (int i = 0; i < things.Count; i++)
            {
                Thing t = things[i];
                if (t is Building || t is Blueprint || t is Frame)
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsAreaFreeForHouse(Map map, IntVec3 center, int half, List<IntVec3> reserved, float minDist)
        {
            if (map == null || !center.InBounds(map))
            {
                return false;
            }
            CellRect rect = new CellRect(center.x - half, center.z - half, 2 * half + 1, 2 * half + 1);
            if (!rect.InBounds(map))
            {
                return false;
            }
            float minDistSq = minDist * minDist;
            if (reserved != null && minDistSq > 0f)
            {
                for (int i = 0; i < reserved.Count; i++)
                {
                    float dx = reserved[i].x - center.x;
                    float dz = reserved[i].z - center.z;
                    if (dx * dx + dz * dz < minDistSq)
                    {
                        return false;
                    }
                }
            }
            foreach (IntVec3 c in rect)
            {
                if (!c.InBounds(map) || !c.Walkable(map))
                {
                    return false;
                }
                TerrainDef terr = c.GetTerrain(map);
                if (terr != null && (terr.defName != null && (terr.defName.Contains("Water") || terr.defName.Contains("Marsh") || terr.defName.Contains("River"))))
                {
                    return false;
                }
                List<Thing> things = map.thingGrid.ThingsListAt(c);
                for (int i = 0; i < things.Count; i++)
                {
                    Thing t = things[i];
                    if (t is Building || t is Blueprint || t is Frame)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private static ThingDef FindBuildable(string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(names[i]);
                if (d != null && d.category == ThingCategory.Building)
                {
                    return d;
                }
            }
            return null;
        }

        private static IntVec3 OffsetCell(Map map, IntVec3 spot, Vector3 dir, float forward, Vector3 perp, float lateral)
        {
            Vector3 v = spot.ToVector3Shifted() + dir * forward + perp * lateral;
            int x = Mathf.Clamp(Mathf.RoundToInt(v.x), 3, map.Size.x - 4);
            int z = Mathf.Clamp(Mathf.RoundToInt(v.z), 3, map.Size.z - 4);
            return new IntVec3(x, 0, z);
        }

    }

    /// <summary>
    /// Foothold garrison lord: stays on Defend duty at the foothold and periodically orders
    /// KN_Sapper pawns to finish any remaining construction frames nearby.
    /// </summary>
    public class LordJob_KenosesFoothold : LordJob
    {
        private Faction faction;
        private IntVec3 point;

        public LordJob_KenosesFoothold()
        {
        }

        public LordJob_KenosesFoothold(Faction faction, IntVec3 point)
        {
            this.faction = faction;
            this.point = point;
        }

        public override StateGraph CreateGraph()
        {
            StateGraph graph = new StateGraph();
            LordToil_KenosesFoothold toil = new LordToil_KenosesFoothold(point);
            graph.AddToil(toil);
            graph.StartingToil = toil;
            return graph;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref faction, "knFootholdFaction");
            Scribe_Values.Look(ref point, "knFootholdPoint", IntVec3.Invalid);
        }
    }

    public class LordToil_KenosesFoothold : LordToil_DefendPoint
    {
        public LordToil_KenosesFoothold(IntVec3 point) : base(point, 30f, null)
        {
        }

        public override void LordToilTick()
        {
            base.LordToilTick();
            if (lord == null || lord.Map == null)
            {
                return;
            }
            if (Find.TickManager.TicksGame % 45 != 0)
            {
                return;
            }
            List<Pawn> pawns = lord.ownedPawns;
            if (pawns == null)
            {
                return;
            }
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || !p.Spawned || p.Dead || p.Downed || p.Map != lord.Map)
                {
                    continue;
                }
                if (p.kindDef == null || p.kindDef.defName != "KN_Sapper")
                {
                    continue;
                }
                // Already hauling materials to a blueprint/frame or finishing a frame.
                if (p.CurJobDef == JobDefOf.FinishFrame || p.CurJobDef == JobDefOf.HaulToContainer)
                {
                    continue;
                }
                try
                {
                    Job job = KenosesFoothold.FindConstructionJob(p);
                    if (job != null)
                    {
                        p.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                    }
                }
                catch
                {
                }
            }
        }
    }


    /// <summary>Flamethrower arson (#5): KN_Flamethrower pawns prefer burning trees, then bushes/crops.</summary>
    public static class KenosesArson
    {
        public const string FlamethrowerKind = "KN_Flamethrower";

        public static void Enable(Map map, int durationTicks)
        {
            if (map == null || Find.World == null)
            {
                return;
            }
            KenosesWorldComp comp = Find.World.GetComponent<KenosesWorldComp>();
            if (comp != null)
            {
                comp.EnableArson(map, durationTicks);
            }
        }

        public static bool IsActive(Pawn pawn)
        {
            if (pawn == null || pawn.Map == null || pawn.kindDef == null || pawn.kindDef.defName != FlamethrowerKind)
            {
                return false;
            }
            KenosesWorldComp comp = Find.World != null ? Find.World.GetComponent<KenosesWorldComp>() : null;
            return comp != null && comp.IsArsonActive(pawn.Map);
        }

        private class ArsonState
        {
            public int salvos;
            public int nextTick;
        }

        private static readonly Dictionary<int, ArsonState> States = new Dictionary<int, ArsonState>();

        // Plants already assigned to a flamethrower (thingID -> tick until which the plant is skipped),
        // so different flamethrowers spread their salvos over different points instead of piling onto
        // the same tree.
        private static readonly Dictionary<int, int> ReservedTargets = new Dictionary<int, int>();

        private static ArsonState GetState(Pawn pawn, int now)
        {
            ArsonState st;
            if (!States.TryGetValue(pawn.thingIDNumber, out st))
            {
                st = new ArsonState();
                States[pawn.thingIDNumber] = st;
            }
            return st;
        }

        public static bool TryGiveArsonJob(Pawn pawn, out Job job)
        {
            job = null;
            Map map = pawn != null ? pawn.Map : null;
            if (map == null)
            {
                return false;
            }
            int now = Find.TickManager.TicksGame;
            ArsonState st = GetState(pawn, now);
            if (now < st.nextTick)
            {
                return false; // 5 second cooldown between tree salvos: fight normally / keep moving with the raid
            }
            float range = 18f;
            try
            {
                if (pawn.equipment != null && pawn.equipment.PrimaryEq != null)
                {
                    Verb verb = pawn.equipment.PrimaryEq.PrimaryVerb;
                    if (verb != null && verb.verbProps != null && verb.verbProps.range > 0f)
                    {
                        range = Mathf.Clamp(verb.verbProps.range + 1.5f, 6f, 24f);
                    }
                }
            }
            catch
            {
            }
            if (ReservedTargets.Count > 48)
            {
                List<int> expired = null;
                foreach (KeyValuePair<int, int> kv in ReservedTargets)
                {
                    if (kv.Value <= now)
                    {
                        if (expired == null)
                        {
                            expired = new List<int>();
                        }
                        expired.Add(kv.Key);
                    }
                }
                if (expired != null)
                {
                    for (int i = 0; i < expired.Count; i++)
                    {
                        ReservedTargets.Remove(expired[i]);
                    }
                }
            }
            float minDist = Mathf.Max(7f, range * 0.5f);
            // Collect candidate plants around the pawn; pick the farthest tree (then bush) that is
            // not already being burnt by another flamethrower and not recently targeted.
            List<Plant> trees = new List<Plant>(16);
            List<Plant> bushes = new List<Plant>(16);
            foreach (IntVec3 c in GenRadial.RadialCellsAround(pawn.Position, range, true))
            {
                if (!c.InBounds(map))
                {
                    continue;
                }
                List<Thing> things = map.thingGrid.ThingsListAt(c);
                for (int i = 0; i < things.Count; i++)
                {
                    Plant plant = things[i] as Plant;
                    if (plant == null || plant.Destroyed || plant.def == null || plant.def.plant == null)
                    {
                        continue;
                    }
                    if (plant.IsBurning() || plant.Growth <= 0.05f)
                    {
                        continue;
                    }
                    bool isTree = plant.def.plant.IsTree;
                    if (!isTree && !plant.def.plant.Harvestable && !plant.def.plant.Sowable)
                    {
                        continue;
                    }
                    if (!GenSight.LineOfSight(pawn.Position, plant.Position, map, true))
                    {
                        continue;
                    }
                    if (plant.Position.DistanceTo(pawn.Position) < minDist)
                    {
                        continue;
                    }
                    int until;
                    if (ReservedTargets.TryGetValue(plant.thingIDNumber, out until) && until > now)
                    {
                        continue; // another flamethrower is already shooting at this spot
                    }
                    if (isTree)
                    {
                        trees.Add(plant);
                    }
                    else
                    {
                        bushes.Add(plant);
                    }
                }
            }
            Plant target = null;
            float bestScore = -1f;
            for (int pass = 0; pass < 2 && target == null; pass++)
            {
                List<Plant> list = pass == 0 ? trees : bushes;
                for (int i = 0; i < list.Count; i++)
                {
                    Plant pl = list[i];
                    if (pl == null || pl.Destroyed || pl.IsBurning())
                    {
                        continue;
                    }
                    // Prefer far targets but vary the score slightly by the pawn's id so that
                    // flamethrowers with similar ranges pick different points in the same grove.
                    float d = Mathf.Sqrt(pl.Position.DistanceToSquared(pawn.Position));
                    float jitter = ((pl.thingIDNumber * 37 + pawn.thingIDNumber * 17) % 100) * 0.02f;
                    float score = d + jitter;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        target = pl;
                    }
                }
            }
            if (target == null)
            {
                // No trees / crops to torch in range: fall back to burning buildings, otherwise
                // let the normal combat giver run (the flamethrower keeps moving with the raid).
                if (KenosesSabotage.TryGiveSabotageJob(pawn, out job))
                {
                    job.maxNumStaticAttacks = 8;
                    return true;
                }
                st.nextTick = now + 120;
                return false;
            }
            ReservedTargets[target.thingIDNumber] = now + 240;
            st.salvos++;
            // 5 second cooldown, then the pawn walks with the main body / fights until the next
            // tree salvo; there is no salvo limit - the cycle repeats for as long as fire support runs.
            st.nextTick = now + 300;
            job = JobMaker.MakeJob(JobDefOf.AttackStatic, target);
            job.targetA = target;
            job.maxNumStaticAttacks = 2;
            job.endIfCantShootTargetFromCurPos = true;
            return true;
        }
    }

    [HarmonyPatch(typeof(JobGiver_AIFightEnemy), "TryGiveJob")]
    public static class Patch_KenosesFlamethrowerArson
    {
        private static bool Prefix(Pawn pawn, ref Job __result)
        {
            try
            {
                if (pawn == null || !KenosesFlamethrowerMarch.IsFlamethrower(pawn))
                {
                    return true;
                }
                Job job;
                if (KenosesFlamethrowerMarch.TryGiveMarchJob(pawn, out job))
                {
                    __result = job;
                    return false;
                }
            }
            catch
            {
            }
            return true;
        }
    }
}
