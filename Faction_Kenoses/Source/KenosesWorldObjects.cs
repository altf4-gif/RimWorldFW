using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Kenoses
{
    public enum SettlementTier
    {
        None = 0,
        Capital = 1,
        City = 2,
        Province = 3
    }

    /// <summary>
    /// Properties for the Kenoses settlement tier comp. Tier is defined per world object def:
    /// KenosesCapital -> Capital, KenosesCity -> City, KenosesProvince -> Province.
    /// </summary>
    public class WorldObjectCompProperties_Tier : WorldObjectCompProperties
    {
        public SettlementTier tier = SettlementTier.None;

        public WorldObjectCompProperties_Tier()
        {
            compClass = typeof(WorldObjectComp_Tier);
        }
    }

    public class WorldObjectComp_Tier : WorldObjectComp
    {
        public SettlementTier tier = SettlementTier.None;
        // For City/Province: ID of the parent capital. Unused for Capital.
        public int parentId = -1;

        public override void Initialize(WorldObjectCompProperties props)
        {
            base.Initialize(props);
            WorldObjectCompProperties_Tier p = props as WorldObjectCompProperties_Tier;
            if (p != null)
            {
                tier = p.tier;
            }
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref tier, "kenosesTier", tier);
            Scribe_Values.Look(ref parentId, "kenosesParentId", -1);
        }

        public override string CompInspectStringExtra()
        {
            switch (tier)
            {
                case SettlementTier.Capital:
                    return "KN_TierCapital".Translate().ToString();
                case SettlementTier.City:
                    return "KN_TierCity".Translate().ToString();
                case SettlementTier.Province:
                    return "KN_TierProvince".Translate().ToString();
                default:
                    return null;
            }
        }
    }

    /// <summary>
    /// Low-tier Kenoses outpost (VOE-like lowest tier). Uses the vanilla Base_Faction map generator,
    /// the actual ruins/layout come from the faction's KCSG/vanilla settlement setup plus our base filling.
    /// </summary>
    public class WorldObject_KenosesOutpost : MapParent
    {
        public int parentCityId = -1;
        public string outpostName;
        private Material cachedMat;

        public override Material Material
        {
            get
            {
                if (cachedMat == null && Faction != null && Faction.def != null && !Faction.def.settlementTexturePath.NullOrEmpty())
                {
                    cachedMat = MaterialPool.MatFrom(Faction.def.settlementTexturePath, ShaderDatabase.WorldOverlayTransparentLit, Faction.Color, 3550);
                }
                return cachedMat != null ? cachedMat : base.Material;
            }
        }

        public override Texture2D ExpandingIcon
        {
            get
            {
                if (Faction != null && Faction.def != null && Faction.def.FactionIcon != null)
                {
                    return Faction.def.FactionIcon;
                }
                return base.ExpandingIcon;
            }
        }

        public override string Label
        {
            get
            {
                return outpostName.NullOrEmpty() ? base.Label : outpostName;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref parentCityId, "kenosesParentCityId", -1);
            Scribe_Values.Look(ref outpostName, "kenosesOutpostName");
        }

        public override string GetInspectString()
        {
            string text = base.GetInspectString();
            string extra = "KN_OutpostInspect".Translate().ToString();
            if (extra.NullOrEmpty())
            {
                return text;
            }
            if (text.NullOrEmpty())
            {
                return extra;
            }
            return text + "\n" + extra;
        }
    }
}
