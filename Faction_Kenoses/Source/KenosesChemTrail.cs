using RimWorld;
using UnityEngine;
using Verse;

namespace Kenoses
{
    /// <summary>Properties for the KN_ChemTrail hediff: periodically releases tox gas at the carrier's cell and behind them.</summary>
    public class HediffCompProperties_ChemTrail : HediffCompProperties
    {
        public int intervalTicks = 40;
        public int gasAmount = 40;
        public int backAmount = 28;

        public HediffCompProperties_ChemTrail()
        {
            compClass = typeof(HediffComp_ChemTrail);
        }
    }

    public class HediffComp_ChemTrail : HediffComp
    {
        private int nextTick = -1;

        public override void CompPostTick(ref float severityAdjustment)
        {
            Pawn p = parent != null ? parent.pawn : null;
            if (p == null || !p.Spawned || p.Map == null || p.Dead)
            {
                return;
            }
            int now = Find.TickManager.TicksGame;
            if (nextTick < 0)
            {
                nextTick = now + Rand.Range(0, 20);
                return;
            }
            if (now < nextTick)
            {
                return;
            }
            HediffCompProperties_ChemTrail cp = this.props as HediffCompProperties_ChemTrail;
            int interval = cp != null ? cp.intervalTicks : 40;
            int amount = cp != null ? cp.gasAmount : 40;
            int backAmount = cp != null ? cp.backAmount : 28;
            nextTick = now + Mathf.Max(15, interval + Rand.Range(-8, 9));
            try
            {
                Map map = p.Map;
                IntVec3 cell = p.Position;
                if (cell.IsValid && cell.InBounds(map))
                {
                    GasUtility.AddGas(cell, map, GasType.ToxGas, Mathf.Max(1, amount));
                }
                IntVec3 back = cell - p.Rotation.FacingCell;
                if (back.IsValid && back.InBounds(map))
                {
                    GasUtility.AddGas(back, map, GasType.ToxGas, Mathf.Max(1, backAmount));
                }
            }
            catch
            {
            }
        }
    }
}
