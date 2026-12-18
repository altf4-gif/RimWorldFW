using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace Kenoses
{
    /// <summary>
    /// Gameplay actions for the developer test menu (Dialog_KenosesTestMenu).
    /// Everything here is only reachable while Prefs.DevMode is enabled.
    /// </summary>
    public static class KenosesDebugActions
    {
        public static Faction KenosesFaction { get { return KenosesWorldUtility.KenosesFaction; } }

        public static readonly string[] KenosesPawnKindDefNames =
        {
            "KN_Conscript", "KN_Legionary", "KN_Heavy", "KN_Officer",
            "KN_Flamethrower", "KN_Rocket", "KN_Grenadier", "KN_Marksman",
            "KN_Sapper", "KN_Medic", "KN_Assimilator", "KN_Trader", "KN_Voice",
            "KN_Melee", "KN_MegaSoldier"
        };

        // ------------------------------------------------------------------ selection helpers

        public static List<Caravan> GetPlayerCaravans()
        {
            List<Caravan> result = new List<Caravan>();
            if (Find.WorldObjects == null || Faction.OfPlayer == null)
            {
                return result;
            }
            List<WorldObject> all = Find.WorldObjects.AllWorldObjects;
            for (int i = 0; i < all.Count; i++)
            {
                Caravan c = all[i] as Caravan;
                if (c != null && c.Faction == Faction.OfPlayer)
                {
                    result.Add(c);
                }
            }
            return result;
        }

        public static Caravan GetWorldSelectedCaravan()
        {
            if (Find.WorldSelector == null)
            {
                return null;
            }
            Caravan single = Find.WorldSelector.SingleSelectedObject as Caravan;
            if (single != null && single.Faction == Faction.OfPlayer)
            {
                return single;
            }
            List<WorldObject> selected = Find.WorldSelector.SelectedObjects;
            for (int i = 0; i < selected.Count; i++)
            {
                Caravan c = selected[i] as Caravan;
                if (c != null && c.Faction == Faction.OfPlayer)
                {
                    return c;
                }
            }
            return null;
        }

        public static List<Pawn> GetSelectedPlayerPawns()
        {
            List<Pawn> result = new List<Pawn>();
            if (Find.Selector == null || Faction.OfPlayer == null)
            {
                return result;
            }
            List<Pawn> selected = Find.Selector.SelectedPawns;
            for (int i = 0; i < selected.Count; i++)
            {
                Pawn p = selected[i];
                if (p != null && p.Spawned && !p.Dead && p.Faction == Faction.OfPlayer)
                {
                    result.Add(p);
                }
            }
            return result;
        }

        // ------------------------------------------------------------------ teleport

        /// <summary>Teleports the caravan directly onto the target world object's tile.</summary>
        public static bool TeleportCaravan(Caravan caravan, WorldObject target, out string error)
        {
            error = null;
            if (caravan == null)
            {
                error = "NO_CARAVAN";
                return false;
            }
            if (target == null || !target.Tile.Valid)
            {
                error = "NO_TARGET";
                return false;
            }
            try
            {
                if (caravan.pather != null)
                {
                    caravan.pather.StopDead();
                }
                caravan.Tile = target.Tile;
                caravan.Notify_Teleported();
                if (Find.WorldSelector != null)
                {
                    Find.WorldSelector.ClearSelection();
                    Find.WorldSelector.Select(caravan, false);
                }
                CameraJumper.TryJump(target.Tile);
                return true;
            }
            catch (Exception ex)
            {
                error = "EXCEPTION";
                Log.Error("[Kenoses] Debug teleport caravan failed: " + ex);
                return false;
            }
        }

        /// <summary>Teleports a caravan to an arbitrary world tile (used for the random Rooms teleport).</summary>
        public static bool TeleportCaravanToTile(Caravan caravan, PlanetTile tile, out string error)
        {
            error = null;
            if (caravan == null)
            {
                error = "NO_CARAVAN";
                return false;
            }
            if (!tile.Valid)
            {
                error = "NO_TARGET";
                return false;
            }
            try
            {
                if (caravan.pather != null)
                {
                    caravan.pather.StopDead();
                }
                caravan.Tile = tile;
                caravan.Notify_Teleported();
                if (Find.WorldSelector != null)
                {
                    Find.WorldSelector.ClearSelection();
                    Find.WorldSelector.Select(caravan, false);
                }
                CameraJumper.TryJump(tile);
                return true;
            }
            catch (Exception ex)
            {
                error = "EXCEPTION";
                Log.Error("[Kenoses] Debug teleport caravan to tile failed: " + ex);
                return false;
            }
        }

        /// <summary>
        /// Generates (if needed) the target settlement/outpost/site map and enters it with the caravan.
        /// Hostile settlements are attacked through the regular arrival action; other targets are entered directly.
        /// </summary>
        public static bool EnterWithCaravan(Caravan caravan, MapParent parent, out string error)
        {
            error = null;
            if (caravan == null)
            {
                error = "NO_CARAVAN";
                return false;
            }
            if (parent == null || !parent.Tile.Valid)
            {
                error = "NO_TARGET";
                return false;
            }
            try
            {
                WorldObject_KenosesOutpost outpost = parent as WorldObject_KenosesOutpost;
                if (outpost != null)
                {
                    return KenosesWorldUtility.TryEnterOutpostNow(caravan, outpost, out error);
                }
                Settlement settlement = parent as Settlement;
                if (settlement != null && settlement.Faction != null && settlement.Faction.HostileTo(Faction.OfPlayer))
                {
                    SettlementUtility.Attack(caravan, settlement);
                    return true;
                }
                Map map = GetOrGenerateMapUtility.GetOrGenerateMap(parent.Tile, (WorldObjectDef)null);
                if (map == null)
                {
                    error = "NO_MAP";
                    return false;
                }
                if (caravan.Tile != parent.Tile)
                {
                    if (caravan.pather != null)
                    {
                        caravan.pather.StopDead();
                    }
                    caravan.Tile = parent.Tile;
                    caravan.Notify_Teleported();
                }
                CaravanEnterMapUtility.Enter(caravan, map, CaravanEnterMode.Edge, CaravanDropInventoryMode.DoNotDrop, false);
                CameraJumper.TryJump(map.Center, map);
                return true;
            }
            catch (Exception ex)
            {
                error = "EXCEPTION";
                Log.Error("[Kenoses] Debug enter with caravan failed: " + ex);
                return false;
            }
        }

        /// <summary>Teleports selected player pawns from their current map onto the target's generated map.</summary>
        public static int TeleportSelectedPawnsToMap(MapParent parent, out string error)
        {
            error = null;
            if (parent == null || !parent.Tile.Valid)
            {
                error = "NO_TARGET";
                return 0;
            }
            List<Pawn> pawns = GetSelectedPlayerPawns();
            if (pawns.Count == 0)
            {
                error = "NO_PAWNS";
                return 0;
            }
            Map map;
            try
            {
                map = GetOrGenerateMapUtility.GetOrGenerateMap(parent.Tile, (WorldObjectDef)null);
            }
            catch (Exception ex)
            {
                error = "EXCEPTION";
                Log.Error("[Kenoses] Debug map generation for pawn teleport failed: " + ex);
                return 0;
            }
            if (map == null)
            {
                error = "NO_MAP";
                return 0;
            }
            IntVec3 baseCell = map.Center;
            if (MapGenerator.PlayerStartSpotValid)
            {
                IntVec3 spot = MapGenerator.PlayerStartSpot;
                if (spot.InBounds(map) && spot.Standable(map))
                {
                    baseCell = spot;
                }
            }
            int moved = 0;
            List<Pawn> movedPawns = new List<Pawn>();
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn == null || !pawn.Spawned)
                {
                    continue;
                }
                IntVec3 cell;
                if (!CellFinder.TryFindRandomCellNear(baseCell, map, 12, c => c.InBounds(map) && c.Standable(map) && !c.Fogged(map), out cell)
                    && !CellFinder.TryFindRandomCellNear(baseCell, map, 30, c => c.InBounds(map) && c.Standable(map), out cell)
                    && !CellFinder.TryFindRandomEdgeCellWith(c => c.Standable(map), map, 0f, out cell))
                {
                    continue;
                }
                try
                {
                    if (pawn.drafter != null && pawn.Drafted)
                    {
                        pawn.drafter.Drafted = false;
                    }
                    Lord lord = pawn.GetLord();
                    if (lord != null)
                    {
                        lord.Notify_PawnLost(pawn, PawnLostCondition.ExitedMap);
                    }
                    pawn.DeSpawn(DestroyMode.Vanish);
                    GenSpawn.Spawn(pawn, cell, map, Rot4.Random);
                    pawn.Notify_Teleported(true, true);
                    movedPawns.Add(pawn);
                    moved++;
                }
                catch (Exception ex)
                {
                    Log.WarningOnce("[Kenoses] Debug pawn teleport failed: " + ex.Message, 0x4B4ED701);
                }
            }
            if (moved > 0 && Find.Selector != null)
            {
                Find.Selector.ClearSelection();
                for (int i = 0; i < movedPawns.Count; i++)
                {
                    Find.Selector.Select(movedPawns[i], false);
                }
                CameraJumper.TryJump(map.Center, map);
            }
            return moved;
        }

        // ------------------------------------------------------------------ raids / expansion extras

        /// <summary>Debug: spawns one pawn of each KN_* kind of the Kenoses faction near the map center.</summary>
        public static int SpawnAllKenosesPawnKinds(Map map, out int failed)
        {
            failed = 0;
            Faction faction = KenosesFaction;
            if (map == null || faction == null)
            {
                return 0;
            }
            int spawned = 0;
            IntVec3 center = map.Center;
            for (int i = 0; i < KenosesPawnKindDefNames.Length; i++)
            {
                PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(KenosesPawnKindDefNames[i]);
                if (kind == null)
                {
                    failed++;
                    continue;
                }
                try
                {
                    PawnGenerationRequest request = new PawnGenerationRequest(
                        kind,
                        faction,
                        PawnGenerationContext.NonPlayer,
                        tile: map.Tile,
                        forceGenerateNewPawn: true,
                        mustBeCapableOfViolence: true);
                    Pawn pawn = PawnGenerator.GeneratePawn(request);
                    if (pawn == null)
                    {
                        failed++;
                        continue;
                    }
                    IntVec3 cell = CellFinder.RandomClosewalkCellNear(center, map, 18, c => c.InBounds(map) && c.Walkable(map) && !c.Fogged(map));
                    GenSpawn.Spawn(pawn, cell, map, Rot4.South);
                    spawned++;
                }
                catch (Exception ex)
                {
                    failed++;
                    Log.WarningOnce("[Kenoses] Debug spawn of " + KenosesPawnKindDefNames[i] + " failed: " + ex.Message, 0x4B4ED702);
                }
            }
            return spawned;
        }

        /// <summary>Debug: spawns VVE/Heavy Truck vehicles of the Kenoses faction on the map.</summary>
        public static int SpawnTestVehicles(Map map, bool heavy, out string error)
        {
            error = null;
            Faction faction = KenosesFaction;
            if (map == null || faction == null)
            {
                error = "NO_FACTION";
                return 0;
            }
            try
            {
                List<Pawn> spawned;
                string[] defs = heavy ? KenosesReflection.HeavyVehicleDefs : KenosesReflection.BaseVehicleDefs;
                bool ok = KenosesReflection.TrySpawnVehicles(faction, map, map.Center, defs, heavy ? 2 : 1, true, out spawned);
                if (!ok || spawned == null || spawned.Count == 0)
                {
                    error = "VEHICLE_FAILED";
                    return 0;
                }
                return spawned.Count;
            }
            catch (Exception ex)
            {
                error = "EXCEPTION";
                Log.WarningOnce("[Kenoses] Debug vehicle spawn failed: " + ex.Message, 0x4B4ED703);
                return 0;
            }
        }

        /// <summary>Debug: forces one ancient urban ruin site near the given settlement.</summary>
        public static bool ForceSpawnRuinNear(Settlement settlement, out string error)
        {
            error = null;
            if (!KenosesReflection.AncientRuinsAvailable)
            {
                error = "NO_RUINS_MOD";
                return false;
            }
            if (settlement == null || !settlement.Tile.Valid)
            {
                error = "NO_TARGET";
                return false;
            }
            if (KenosesWorldUtility.IsRoomsTile(settlement.Tile))
            {
                error = "ROOMS_LAYER";
                return false;
            }
            PlanetLayer layer = settlement.Tile.Layer;
            Predicate<PlanetTile> validator = t => t.Layer == layer && KenosesWorldUtility.IsValidRuinTile(t);
            PlanetTile tile;
            if (!TileFinder.TryFindPassableTileWithTraversalDistance(settlement.Tile, 2, 8, out tile, validator)
                && !TileFinder.TryFindPassableTileWithTraversalDistance(settlement.Tile, 2, 16, out tile, validator))
            {
                error = "NO_TILE";
                return false;
            }
            if (KenosesReflection.TryCreateAncientRuinSite(tile) == null)
            {
                error = "CREATE_FAILED";
                return false;
            }
            return true;
        }

        /// <summary>Debug: makes the Kenoses faction hostile to the player.</summary>
        public static bool MakeKenosesHostile()
        {
            Faction faction = KenosesFaction;
            if (faction == null)
            {
                return false;
            }
            if (!faction.HostileTo(Faction.OfPlayer))
            {
                KenosesWorldUtility.EnsureHostileToPlayer(faction);
            }
            return true;
        }
    }
}
