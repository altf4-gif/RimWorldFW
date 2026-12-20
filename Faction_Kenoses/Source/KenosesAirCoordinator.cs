using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Kenoses
{
    /// <summary>
    /// Transient map marker used during air raids: briefly holds the ground troops in place while
    /// aircraft/helicopters approach and land, then repaints landed Kenoses vehicles (beige aircraft,
    /// boats, helicopters, tanks) for a couple of seconds so late-spawned VRF lords keep their colors.
    /// </summary>
    public class KenosesAirCoordinator : Thing
    {
        private int holdTicks;
        private int repaintTicks;
        private int elapsed;
        private int nextRepaintTick;
        private Faction faction;
        private readonly List<int> heldIds = new List<int>();

        public void Configure(Faction fac, int hold, int repaint, List<Pawn> holdPawns)
        {
            faction = fac;
            holdTicks = Mathf.Max(0, hold);
            repaintTicks = Mathf.Max(0, repaint);
            heldIds.Clear();
            if (holdPawns != null)
            {
                for (int i = 0; i < holdPawns.Count; i++)
                {
                    Pawn p = holdPawns[i];
                    if (p != null && !KenosesVehiclePools.IsVehiclePawn(p) && p.Spawned)
                    {
                        heldIds.Add(p.thingIDNumber);
                    }
                }
            }
            elapsed = 0;
            nextRepaintTick = 30;
        }

        protected override void Tick()
        {
            base.Tick();
            Map map = Map;
            if (map == null)
            {
                Destroy(DestroyMode.Vanish);
                return;
            }
            elapsed++;
            // Ground troops must advance and fight with the raid immediately; do not pin them
            // with Wait jobs while aircraft approach.
            if (repaintTicks > 0 && elapsed >= nextRepaintTick && elapsed <= repaintTicks)
            {
                nextRepaintTick = elapsed + 20;
                RepaintVehicles(map);
            }
            if (elapsed > holdTicks && elapsed > repaintTicks)
            {
                Destroy(DestroyMode.Vanish);
            }
        }

        private void HoldTroops(Map map)
        {
            if (heldIds.Count == 0)
            {
                return;
            }
            try
            {
                IReadOnlyList<Pawn> pawns = map.mapPawns.PawnsInFaction(faction);
                for (int i = 0; i < heldIds.Count; i++)
                {
                    Pawn p = null;
                    for (int k = 0; k < pawns.Count; k++)
                    {
                        if (pawns[k] != null && pawns[k].thingIDNumber == heldIds[i])
                        {
                            p = pawns[k];
                            break;
                        }
                    }
                    if (p == null || !p.Spawned || p.Dead || p.Downed)
                    {
                        continue;
                    }
                    if (p.CurJob == null || p.CurJob.def != JobDefOf.Wait)
                    {
                        Job wait = JobMaker.MakeJob(JobDefOf.Wait, Mathf.Max(30, holdTicks - elapsed + 10));
                        p.jobs.StartJob(wait, JobCondition.InterruptForced, null, false, true, null, JobTag.Misc, false, true);
                    }
                }
            }
            catch
            {
            }
        }

        private void RepaintVehicles(Map map)
        {
            try
            {
                if (faction == null || map.mapPawns == null)
                {
                    return;
                }
                if (KenosesGear.IsChemMap(map))
                {
                    KenosesGear.ApplyToMap(map, faction);
                }
                IReadOnlyList<Pawn> all = map.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < all.Count; i++)
                {
                    Pawn p = all[i];
                    if (p == null || p.Faction != faction || p.def == null)
                    {
                        continue;
                    }
                    if (!KenosesVehiclePools.IsVehiclePawn(p))
                    {
                        continue;
                    }
                    KenosesVehiclePainter.Paint(p);
                }
            }
            catch
            {
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            // Transient: if a save happens mid-raid the coordinator simply disappears on load.
        }
    }
}
