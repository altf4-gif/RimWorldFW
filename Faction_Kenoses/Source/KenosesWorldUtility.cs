using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Kenoses
{
    /// <summary>
    /// World-level helpers for the Kenoses expansion: hierarchy Capital -> Cities -> Outposts,
    /// Provinces attached directly to the capital.
    /// </summary>
    public static class KenosesWorldUtility
    {
        private static readonly string[] OutpostDefNames =
        {
            // VOE base outposts.
            "KenosesOutpost_Mining",
            "KenosesOutpost_Drilling",
            "KenosesOutpost_Logging",
            "KenosesOutpost_Farming",
            "KenosesOutpost_Defensive",
            "KenosesOutpost_Artillery",
            "KenosesOutpost_Encampment",
            "KenosesOutpost_Hunting",
            "KenosesOutpost_Production",
            "KenosesOutpost_Scavenging",
            "KenosesOutpost_Science",
            "KenosesOutpost_Town",
            "KenosesOutpost_Trading",
            // VOE Additional Outposts (including Biotech/Ideology/Odyssey variants).
            "KenosesOutpost_ConstructionSite",
            "KenosesOutpost_FieldHospital",
            "KenosesOutpost_Restaurant",
            "KenosesOutpost_Circus",
            "KenosesOutpost_Embassy",
            "KenosesOutpost_BorderPost",
            "KenosesOutpost_MercenaryCamp",
            "KenosesOutpost_Prison",
            "KenosesOutpost_Ranch",
            "KenosesOutpost_EducationalCenter",
            "KenosesOutpost_Church",
            "KenosesOutpost_Fishing",
            // VOE Factory Add-On.
            "KenosesOutpost_Vault",
            "KenosesOutpost_ChemLab",
            "KenosesOutpost_Ironworks",
            "KenosesOutpost_MilitaryComplex",
            "KenosesOutpost_TextileMill",
            "KenosesOutpost_ProstheticLab",
            "KenosesOutpost_Recycling"
        };

        public static Faction KenosesFaction
        {
            get
            {
                if (Find.FactionManager == null || KenosesDefOf.Faction_Kenoses == null)
                {
                    return null;
                }
                return Find.FactionManager.FirstFactionOfDef(KenosesDefOf.Faction_Kenoses);
            }
        }

        /// <summary>
        /// Forces the Kenoses faction into permanent hostility with the player. The XML def marks the
        /// faction as a permanent enemy already; this helper is a safety net for existing worlds.
        /// </summary>
        public static void EnsureHostileToPlayer(Faction faction)
        {
            if (faction == null || faction.def == null || faction.def.defName != KenosesConstants.FactionDefName)
            {
                return;
            }
            Faction player = Faction.OfPlayerSilentFail;
            if (player == null || faction == player || faction.HostileTo(player))
            {
                return;
            }
            FactionRelation relation = faction.RelationWith(player, true);
            FactionRelation playerRelation = player.RelationWith(faction, true);
            if (relation == null || playerRelation == null)
            {
                return;
            }
            FactionRelationKind oldKind = relation.kind;
            relation.baseGoodwill = -100;
            relation.kind = FactionRelationKind.Hostile;
            playerRelation.baseGoodwill = -100;
            playerRelation.kind = FactionRelationKind.Hostile;
            if (oldKind != FactionRelationKind.Hostile)
            {
                // Mirror Faction.SetRelationDirect without its goodwill guard (which rejects goodwill factions).
                bool sentLetter;
                faction.Notify_RelationKindChanged(player, oldKind, false, null, GlobalTargetInfo.Invalid, out sentLetter);
                player.Notify_RelationKindChanged(faction, oldKind, false, null, GlobalTargetInfo.Invalid, out sentLetter);
            }
        }

        public static SettlementTier GetTier(Settlement settlement)
        {
            if (settlement == null)
            {
                return SettlementTier.None;
            }
            WorldObjectComp_Tier comp = settlement.GetComponent<WorldObjectComp_Tier>();
            return comp != null ? comp.tier : SettlementTier.None;
        }

        public static int GetParentId(Settlement settlement)
        {
            if (settlement == null)
            {
                return -1;
            }
            WorldObjectComp_Tier comp = settlement.GetComponent<WorldObjectComp_Tier>();
            return comp != null ? comp.parentId : -1;
        }

        // ------------------------------------------------------------------ Rooms (Yellow Rooms) layer

        public const string RoomsLayerDefName = "YellowRooms";

        public static PlanetLayer GetRoomsLayer()
        {
            try
            {
                if (Find.WorldGrid == null)
                {
                    return null;
                }
                PlanetLayerDef layerDef = DefDatabase<PlanetLayerDef>.GetNamedSilentFail(RoomsLayerDefName);
                if (layerDef == null)
                {
                    return null;
                }
                return Find.WorldGrid.FirstLayerOfDef(layerDef);
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static bool IsRoomsLayer(PlanetLayer layer)
        {
            return layer != null && layer.Def != null && layer.Def.defName == RoomsLayerDefName;
        }

        public static bool IsRoomsTile(PlanetTile tile)
        {
            return tile.Valid && IsRoomsLayer(tile.Layer);
        }

        public static bool IsRoomsMap(Map map)
        {
            if (map == null)
            {
                return false;
            }
            try
            {
                if (map.Biome != null && map.Biome.defName != null && map.Biome.defName.StartsWith(RoomsLayerDefName))
                {
                    return true;
                }
                return map.Parent != null && IsRoomsTile(map.Parent.Tile);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Map generator used inside the Yellow Rooms layer (matches the Rooms mod logic).</summary>
        public static MapGeneratorDef GetRoomsMapGenerator(MapParent parent)
        {
            string name = "YellowRooms";
            BiomeDef biome = parent != null ? parent.Biome : null;
            if (biome != null)
            {
                if (biome.defName == "YellowRooms_PoolRooms")
                {
                    name = "YellowRooms_PoolRooms";
                }
                else if (biome.defName == "YellowRooms_Parking")
                {
                    name = "YellowRooms_Parking";
                }
            }
            return DefDatabase<MapGeneratorDef>.GetNamedSilentFail(name);
        }

        public static int CountSettlementsOnLayer(List<Settlement> settlements, PlanetLayer layer)
        {
            if (settlements == null || layer == null)
            {
                return 0;
            }
            int count = 0;
            for (int i = 0; i < settlements.Count; i++)
            {
                Settlement s = settlements[i];
                if (s != null && s.Tile.Valid && s.Tile.Layer == layer)
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>
        /// Removes every Kenoses settlement on the layer (used at world generation to wipe the vanilla
        /// Factions step result before seeding our own layout).
        /// </summary>
        public static void ClearKenosesSettlements(Faction faction, PlanetLayer layer)
        {
            if (faction == null || layer == null || Find.WorldObjects == null)
            {
                return;
            }
            List<Settlement> existing = new List<Settlement>();
            List<WorldObject> onLayer = Find.WorldObjects.AllSettlementsOnLayer(layer);
            for (int i = 0; i < onLayer.Count; i++)
            {
                Settlement s = onLayer[i] as Settlement;
                if (s != null && s.Faction == faction)
                {
                    existing.Add(s);
                }
            }
            for (int i = 0; i < existing.Count; i++)
            {
                Find.WorldObjects.Remove(existing[i]);
            }
        }

        /// <summary>
        /// World generation: wipe vanilla Kenoses settlements on the layer and replace them with
        /// exactly one capital and 3-5 cities around it.
        /// </summary>
        public static void PopulateInitialWorld(Faction faction, PlanetLayer layer)
        {
            if (faction == null || layer == null)
            {
                return;
            }
            ClearKenosesSettlements(faction, layer);
            bool rooms = IsRoomsLayer(layer);
            Settlement capital = CreateInitialCapital(faction, layer);
            if (capital == null)
            {
                return;
            }
            int min = rooms ? 2 : KenosesConstants.MinInitialCities;
            int max = rooms ? 4 : KenosesConstants.MaxInitialCities;
            int cities = Rand.RangeInclusive(min, max);
            for (int i = 0; i < cities; i++)
            {
                TryPlaceSettlementAround(capital.Tile, 3, 12, faction, SettlementTier.City, capital.ID);
            }
        }

        public static Settlement CreateInitialCapital(Faction faction, PlanetLayer layer)
        {
            if (IsRoomsLayer(layer))
            {
                // YellowRooms biome has settlementSelectionWeight 0, so RandomSettlementTileFor would spam errors;
                // pick a random valid tile on the layer directly.
                PlanetTile roomsTile;
                if (TryFindRandomValidTile(layer, out roomsTile))
                {
                    return CreateSettlement(faction, SettlementTier.Capital, -1, roomsTile);
                }
                return null;
            }
            for (int attempt = 0; attempt < 25; attempt++)
            {
                PlanetTile tile = TileFinder.RandomSettlementTileFor(layer, faction);
                if (tile.Valid && tile.Layer == layer && TileFinder.IsValidTileForNewSettlement(tile))
                {
                    Settlement capital = CreateSettlement(faction, SettlementTier.Capital, -1, tile);
                    if (capital != null)
                    {
                        return capital;
                    }
                }
            }
            // Fallback: any valid tile on the layer, any biome.
            PlanetTile fallback;
            if (TryFindRandomValidTile(layer, out fallback))
            {
                return CreateSettlement(faction, SettlementTier.Capital, -1, fallback);
            }
            return null;
        }

        public static bool TryFindRandomValidTile(PlanetLayer layer, out PlanetTile result)
        {
            result = PlanetTile.Invalid;
            if (layer == null)
            {
                return false;
            }
            int tiles = layer.TilesCount;
            if (tiles <= 0)
            {
                return false;
            }
            for (int attempt = 0; attempt < 4000; attempt++)
            {
                int tileId = Rand.Range(0, tiles);
                PlanetTile tile = new PlanetTile(tileId, layer);
                if (TileFinder.IsValidTileForNewSettlement(tile))
                {
                    result = tile;
                    return true;
                }
            }
            return false;
        }

        public static Settlement CreateSettlement(Faction faction, SettlementTier tier, int parentId, PlanetTile tile)
        {
            WorldObjectDef def = null;
            switch (tier)
            {
                case SettlementTier.Capital:
                    def = KenosesDefOf.KenosesCapital;
                    break;
                case SettlementTier.City:
                    def = KenosesDefOf.KenosesCity;
                    break;
                case SettlementTier.Province:
                    def = KenosesDefOf.KenosesProvince;
                    break;
            }
            if (def == null || !tile.Valid)
            {
                return null;
            }
            WorldObject wo = WorldObjectMaker.MakeWorldObject(def);
            Settlement settlement = wo as Settlement;
            if (settlement == null)
            {
                return null;
            }
            settlement.SetFaction(faction);
            settlement.Tile = tile;
            WorldObjectComp_Tier tierComp = settlement.GetComponent<WorldObjectComp_Tier>();
            if (tierComp != null)
            {
                tierComp.tier = tier;
                tierComp.parentId = parentId;
            }
            string generatedName = null;
            try
            {
                generatedName = SettlementNameGenerator.GenerateSettlementName(settlement);
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Settlement name generation failed: " + ex.Message, 0x4B4E4E31);
            }
            if (!generatedName.NullOrEmpty())
            {
                settlement.Name = generatedName;
            }
            Find.WorldObjects.Add(settlement);
            if (!IsRoomsTile(tile))
            {
                if (tier == SettlementTier.Capital)
                {
                    KenosesReflection.AssignCbfPlan(settlement, "Kenoses_Plan_Capital");
                }
                else if (tier == SettlementTier.City)
                {
                    KenosesReflection.AssignCbfPlan(settlement, "Kenoses_Plan_City");
                }
                if (tier == SettlementTier.City || tier == SettlementTier.Province)
                {
                    // Ancient urban ruins do not appear instantly: they are queued and spawned
                    // 12-36 in-game hours later (see KenosesWorldComp.ProcessPendingRuins).
                    KenosesWorldComp comp = Find.World != null ? Find.World.GetComponent<KenosesWorldComp>() : null;
                    if (comp != null)
                    {
                        comp.QueueRuinSpawn(settlement, tier);
                    }
                    else
                    {
                        TrySpawnRuinsAround(settlement, tier);
                    }
                }
            }
            return settlement;
        }

        /// <summary>
        /// Ancient urban ruins: spawns 0-2 ruin sites (AncientMarket_Libraray CustomSite) near a Kenoses city/province.
        /// </summary>
        public static void TrySpawnRuinsAround(Settlement settlement, SettlementTier tier)
        {
            if (settlement == null || !settlement.Tile.Valid || IsRoomsTile(settlement.Tile))
            {
                return;
            }
            if (!KenosesReflection.AncientRuinsAvailable)
            {
                return;
            }
            int count = 0;
            if (tier == SettlementTier.City)
            {
                if (Rand.Chance(KenosesConstants.RuinChanceCity))
                {
                    count = 1;
                    if (Rand.Chance(0.35f))
                    {
                        count = 2;
                    }
                }
            }
            else if (tier == SettlementTier.Province)
            {
                if (Rand.Chance(KenosesConstants.RuinChanceProvince))
                {
                    count = 1;
                }
            }
            if (count <= 0)
            {
                return;
            }
            PlanetLayer layer = settlement.Tile.Layer;
            int maxDist = tier == SettlementTier.City ? 6 : 5;
            int placed = 0;
            for (int i = 0; i < count; i++)
            {
                Predicate<PlanetTile> validator = delegate(PlanetTile t)
                {
                    return t.Layer == layer && IsValidRuinTile(t);
                };
                PlanetTile tile;
                if (!TileFinder.TryFindPassableTileWithTraversalDistance(settlement.Tile, 2, maxDist, out tile, validator))
                {
                    break;
                }
                if (KenosesReflection.TryCreateAncientRuinSite(tile) != null)
                {
                    placed++;
                }
                else
                {
                    break;
                }
            }
            if (placed == 0 && count > 0)
            {
                // Fallback: wider search radius.
                Predicate<PlanetTile> validator = delegate(PlanetTile t)
                {
                    return t.Layer == layer && IsValidRuinTile(t);
                };
                PlanetTile tile;
                if (TileFinder.TryFindPassableTileWithTraversalDistance(settlement.Tile, 2, maxDist + 6, out tile, validator))
                {
                    KenosesReflection.TryCreateAncientRuinSite(tile);
                }
            }
        }

        public static bool IsValidRuinTile(PlanetTile tile)
        {
            if (!tile.Valid)
            {
                return false;
            }
            if (Find.WorldObjects.AnyWorldObjectAt(tile))
            {
                return false;
            }
            Tile t = Find.WorldGrid != null ? Find.WorldGrid[tile] : null;
            if (t == null || t.PrimaryBiome == null || !t.PrimaryBiome.implemented || !t.PrimaryBiome.canBuildBase || t.hilliness == Hilliness.Impassable)
            {
                return false;
            }
            return true;
        }

        public static Settlement TryPlaceSettlementAround(PlanetTile anchor, int minDist, int maxDist, Faction faction, SettlementTier tier, int parentId)
        {
            if (!anchor.Valid)
            {
                return null;
            }
            PlanetLayer layer = anchor.Layer;
            Predicate<PlanetTile> validator = delegate(PlanetTile t)
            {
                return t.Layer == layer && TileFinder.IsValidTileForNewSettlement(t) && !Find.WorldObjects.AnyWorldObjectAt(t);
            };
            PlanetTile tile;
            if (!TileFinder.TryFindPassableTileWithTraversalDistance(anchor, minDist, maxDist, out tile, validator))
            {
                if (!TileFinder.TryFindPassableTileWithTraversalDistance(anchor, minDist, maxDist + 15, out tile, validator))
                {
                    return null;
                }
            }
            return CreateSettlement(faction, tier, parentId, tile);
        }

        private static WorldObjectDef GetRandomOutpostDef()
        {
            for (int attempt = 0; attempt < OutpostDefNames.Length; attempt++)
            {
                string defName = OutpostDefNames[Rand.Range(0, OutpostDefNames.Length)];
                WorldObjectDef def = DefDatabase<WorldObjectDef>.GetNamedSilentFail(defName);
                if (def != null)
                {
                    return def;
                }
            }
            return null;
        }

        public static WorldObject_KenosesOutpost CreateOutpost(Faction faction, PlanetTile tile, int parentCityId)
        {
            WorldObjectDef def = GetRandomOutpostDef();
            if (def == null || !tile.Valid)
            {
                return null;
            }
            WorldObject_KenosesOutpost outpost = WorldObjectMaker.MakeWorldObject(def) as WorldObject_KenosesOutpost;
            if (outpost == null)
            {
                return null;
            }
            outpost.SetFaction(faction);
            outpost.Tile = tile;
            outpost.parentCityId = parentCityId;
            string generatedName = null;
            try
            {
                generatedName = SettlementNameGenerator.GenerateSettlementName(outpost);
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Outpost name generation failed: " + ex.Message, 0x4B4E4E32);
            }
            if (!generatedName.NullOrEmpty())
            {
                outpost.outpostName = generatedName;
            }
            Find.WorldObjects.Add(outpost);
            return outpost;
        }

        public static bool IsValidOutpostTile(PlanetTile tile)
        {
            if (!TileFinder.IsValidTileForNewSettlement(tile))
            {
                return false;
            }
            if (Find.WorldObjects.AnyWorldObjectAt(tile))
            {
                return false;
            }
            return true;
        }

        public static int PlaceOutpostsAround(Settlement city, Faction faction, int maxToPlace)
        {
            int placed = 0;
            if (city == null || faction == null || !city.Tile.Valid)
            {
                return 0;
            }
            PlanetLayer layer = city.Tile.Layer;
            for (int i = 0; i < maxToPlace; i++)
            {
                Predicate<PlanetTile> validator = delegate(PlanetTile t)
                {
                    return t.Layer == layer && IsValidOutpostTile(t);
                };
                PlanetTile tile;
                if (!TileFinder.TryFindPassableTileWithTraversalDistance(city.Tile, 2, 7, out tile, validator))
                {
                    break;
                }
                if (CreateOutpost(faction, tile, city.ID) == null)
                {
                    break;
                }
                placed++;
            }
            return placed;
        }

        // ------------------------------------------------------------------ outpost map entry

        /// <summary>
        /// Caravan arrival at a hostile Kenoses outpost: generates its map on demand (Base_Faction),
        /// sends the usual "entered enemy base" letter and enters it at the edge with drafted colonists.
        /// </summary>
        public static void EnterOutpost(Caravan caravan, WorldObject_KenosesOutpost outpost)
        {
            if (caravan == null || outpost == null || !outpost.Tile.Valid)
            {
                return;
            }
            if (!outpost.HasMap)
            {
                LongEventHandler.QueueLongEvent(delegate
                {
                    EnterOutpostNow(caravan, outpost);
                }, "GeneratingMapForNewEncounter", false, null);
            }
            else
            {
                EnterOutpostNow(caravan, outpost);
            }
        }

        /// <summary>Debug/test-menu helper: enters the outpost map immediately without the long event.</summary>
        public static bool TryEnterOutpostNow(Caravan caravan, WorldObject_KenosesOutpost outpost, out string error)
        {
            error = null;
            if (caravan == null)
            {
                error = "NO_CARAVAN";
                return false;
            }
            if (outpost == null || !outpost.Tile.Valid)
            {
                error = "NO_TARGET";
                return false;
            }
            try
            {
                EnterOutpostNow(caravan, outpost);
                return true;
            }
            catch (Exception ex)
            {
                error = "EXCEPTION";
                Log.Error("[Kenoses] Enter outpost failed: " + ex);
                return false;
            }
        }

        private static void EnterOutpostNow(Caravan caravan, WorldObject_KenosesOutpost outpost)
        {
            if (caravan == null || outpost == null || !outpost.Tile.Valid)
            {
                return;
            }
            bool generated = !outpost.HasMap;
            Map map = GetOrGenerateMapUtility.GetOrGenerateMap(outpost.Tile, (WorldObjectDef)null);
            if (map == null)
            {
                return;
            }
            Faction faction = outpost.Faction;
            TaggedString letterLabel = "LetterLabelCaravanEnteredEnemyBase".Translate();
            string outpostTag = faction != null ? faction.GetUniqueLoadID() : string.Empty;
            TaggedString letterText = "LetterCaravanEnteredEnemyBase".Translate(caravan.Label, outpost.Label.ApplyTag(TagType.Settlement, outpostTag)).CapitalizeFirst();
            SettlementUtility.AffectRelationsOnAttacked(outpost, ref letterText);
            if (generated)
            {
                Find.TickManager.Notify_GeneratedPotentiallyHostileMap();
                PawnRelationUtility.Notify_PawnsSeenByPlayer_Letter(map.mapPawns.AllPawns, ref letterLabel, ref letterText, "LetterRelatedPawnsSettlement".Translate(Faction.OfPlayer.def.pawnsPlural), informEvenIfSeenBefore: true);
            }
            Find.LetterStack.ReceiveLetter(letterLabel, letterText, LetterDefOf.NeutralEvent, caravan.PawnsListForReading, faction);
            if (caravan.Tile != outpost.Tile)
            {
                if (caravan.pather != null)
                {
                    caravan.pather.StopDead();
                }
                caravan.Tile = outpost.Tile;
                caravan.Notify_Teleported();
            }
            CaravanEnterMapUtility.Enter(caravan, map, CaravanEnterMode.Edge, CaravanDropInventoryMode.DoNotDrop, draftColonists: true);
            CameraJumper.TryJump(map.Center, map);
            Find.GoodwillSituationManager.RecalculateAll(canSendHostilityChangedLetter: true);
        }
    }
}
