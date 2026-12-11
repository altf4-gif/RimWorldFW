using System;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace IceNeedles
{
    /// <summary>
    /// Навешиваем Harmony-патч при старте игры.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class Bootstrap
    {
        static Bootstrap()
        {
            new Harmony("vlad.factionsofideologies.iceneedles").PatchAll();
        }
    }

    /// <summary>
    /// Не даёт Ледниглам ставить поселения вне полярных биомов.
    /// Патчим 4-параметрическую перегрузку TileFinder.RandomSettlementTileFor:
    /// оборачиваем extraValidator так, чтобы он отбрасывал неподходящие тайлы.
    /// </summary>
    [HarmonyPatch(typeof(TileFinder), nameof(TileFinder.RandomSettlementTileFor))]
    [HarmonyPatch(new[] { typeof(PlanetLayer), typeof(Faction), typeof(bool), typeof(Predicate<PlanetTile>) })]
    public static class Patch_RandomSettlementTileFor
    {
        private const string FactionDefName = "Faction_IceNeedles";

        public static void Prefix(PlanetLayer layer, Faction faction, ref Predicate<PlanetTile> extraValidator)
        {
            if (faction == null || faction.def == null || faction.def.defName != FactionDefName)
            {
                return;
            }

            Predicate<PlanetTile> original = extraValidator;
            extraValidator = delegate(PlanetTile tile)
            {
                return IsPolar(layer, tile) && (original == null || original(tile));
            };
        }

        private static bool IsPolar(PlanetLayer layer, PlanetTile tile)
        {
            BiomeDef biome = layer[tile].PrimaryBiome;
            if (biome == null)
            {
                return false;
            }

            switch (biome.defName)
            {
                case "IceSheet":
                case "SeaIce":
                case "Tundra":
                case "GlacialPlain": // Odyssey, если установлен
                    return true;
                default:
                    return false;
            }
        }
    }
}
