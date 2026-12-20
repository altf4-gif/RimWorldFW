using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Kenoses
{
    /// <summary>
    /// Round 7: paratrooper drops instead of transport pods. Uses Vehicle Framework's
    /// AirdropSkyfaller (AirdropParatrooper / VRF_HoverEjectParatrooper parachute defs) when
    /// available; falls back to placing the pawns on the ground when VF is missing.
    /// </summary>
    public static class KenosesAirdrop
    {
        private static ThingDef paratrooperDef;
        private static bool defSearched;

        private static ThingDef ParatrooperDef()
        {
            if (defSearched)
            {
                return paratrooperDef;
            }
            defSearched = true;
            string[] names = { "AirdropParatrooper", "VRF_HoverEjectParatrooper", "AirdropPackage" };
            for (int i = 0; i < names.Length; i++)
            {
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(names[i]);
                if (def == null)
                {
                    continue;
                }
                string typeName = def.GetType().FullName;
                if (typeName == "Vehicles.AirdropDef")
                {
                    paratrooperDef = def;
                    break;
                }
            }
            return paratrooperDef;
        }

        private static IntVec3 FindDropCell(Map map, IntVec3 center, int radius)
        {
            IntVec3 cell = IntVec3.Invalid;
            try
            {
                if (CellFinder.TryFindRandomCellNear(center, map, Math.Max(2, radius), c => c.InBounds(map) && c.Walkable(map) && !c.Roofed(map) && !c.Fogged(map), out cell, 40))
                {
                    return cell;
                }
                if (CellFinder.TryFindRandomCellNear(center, map, Math.Max(2, radius) + 4, c => c.InBounds(map) && c.Walkable(map), out cell, 40))
                {
                    return cell;
                }
                if (CellFinder.TryFindRandomCellNear(center, map, 6, c => c.InBounds(map), out cell, 30))
                {
                    return cell;
                }
            }
            catch
            {
            }
            if (center.InBounds(map))
            {
                return center;
            }
            return CellFinder.RandomCell(map);
        }

        /// <summary>Drops every Pawn in <paramref name="things"/> by parachute around center.
        /// Returns the number of pawns that were placed (skyfaller or ground fallback).</summary>
        public static int DropParatroopers(List<Thing> things, Map map, IntVec3 center, int radius)
        {
            if (things == null || things.Count == 0 || map == null)
            {
                return 0;
            }
            if (!center.InBounds(map))
            {
                center = map.Center;
            }
            ThingDef def = ParatrooperDef();
            int placed = 0;
            for (int i = 0; i < things.Count; i++)
            {
                Thing thing = things[i];
                if (thing == null)
                {
                    continue;
                }
                Pawn pawn = thing as Pawn;
                IntVec3 cell = FindDropCell(map, center, radius + (i % 5));
                bool done = false;
                if (pawn != null && def != null)
                {
                    Skyfaller skyfaller = null;
                    try
                    {
                        Thing made = ThingMaker.MakeThing(def, null);
                        skyfaller = made as Skyfaller;
                        if (skyfaller != null)
                        {
                            if (skyfaller.innerContainer.TryAddOrTransfer(pawn, false) && skyfaller.innerContainer.Contains(pawn))
                            {
                                GenSpawn.Spawn(skyfaller, cell, map, WipeMode.Vanish);
                                if (skyfaller.Spawned && skyfaller.Map == map && skyfaller.innerContainer.Contains(pawn))
                                {
                                    placed++;
                                    done = true;
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.WarningOnce("[Kenoses] Parachute drop failed, using ground fallback: " + (ex.InnerException ?? ex).Message, 0x4B504448);
                    }
                    if (!done && skyfaller != null && !skyfaller.Destroyed)
                    {
                        try
                        {
                            if (pawn.holdingOwner == skyfaller.innerContainer)
                            {
                                skyfaller.innerContainer.Remove(pawn);
                            }
                            if (skyfaller.Spawned)
                            {
                                skyfaller.Destroy(DestroyMode.Vanish);
                            }
                        }
                        catch
                        {
                        }
                    }
                }
                if (done)
                {
                    continue;
                }
                try
                {
                    if (pawn != null)
                    {
                        if (!pawn.Spawned && pawn.holdingOwner == null)
                        {
                            GenSpawn.Spawn(pawn, cell, map, WipeMode.Vanish);
                        }
                        if (pawn.Spawned && pawn.Map == map)
                        {
                            placed++;
                        }
                    }
                    else if (!thing.Spawned)
                    {
                        GenPlace.TryPlaceThing(thing, center, map, ThingPlaceMode.Near);
                        placed++;
                    }
                }
                catch (Exception ex2)
                {
                    Log.WarningOnce("[Kenoses] Ground fallback for paratrooper failed: " + (ex2.InnerException ?? ex2).Message, 0x4B504446);
                }
            }
            return placed;
        }
    }
}
