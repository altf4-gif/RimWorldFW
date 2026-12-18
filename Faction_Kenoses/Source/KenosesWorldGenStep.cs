using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Kenoses
{
    /// <summary>
    /// World generation step (order 550, right after Factions): replaces the vanilla Kenoses
    /// settlements with one capital and 3-5 cities around it.
    /// </summary>
    public class WorldGenStep_Kenoses : WorldGenStep
    {
        public override int SeedPart
        {
            get { return 0x4B4E5731; }
        }

        public override void GenerateFresh(string seed, PlanetLayer layer)
        {
            try
            {
                if (layer == null || Find.FactionManager == null || Find.WorldObjects == null)
                {
                    return;
                }
                Faction faction = Find.FactionManager.FirstFactionOfDef(KenosesDefOf.Faction_Kenoses);
                if (faction == null)
                {
                    return;
                }
                bool isSurface = Find.WorldGrid != null && layer == Find.WorldGrid.Surface;
                if (!isSurface)
                {
                    if (KenosesWorldUtility.IsRoomsLayer(layer))
                    {
                        // Rooms (Yellow Rooms) layer: do not seed a colony at world generation.
                        // Any settlements the vanilla Factions step placed there are removed; expansion
                        // into Rooms starts 4-6 in-game hours after the game begins (KenosesWorldComp).
                        KenosesWorldUtility.ClearKenosesSettlements(faction, layer);
                        return;
                    }
                    bool hasSettlementsHere = false;
                    var onLayer = Find.WorldObjects.AllSettlementsOnLayer(layer);
                    for (int i = 0; i < onLayer.Count; i++)
                    {
                        if (onLayer[i] != null && onLayer[i].Faction == faction)
                        {
                            hasSettlementsHere = true;
                            break;
                        }
                    }
                    if (!hasSettlementsHere)
                    {
                        return;
                    }
                }
                KenosesWorldUtility.PopulateInitialWorld(faction, layer);
            }
            catch (System.Exception ex)
            {
                Log.Error("[Kenoses] WorldGenStep failed: " + ex);
            }
        }
    }
}
