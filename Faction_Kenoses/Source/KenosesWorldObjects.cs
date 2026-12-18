using System.Collections.Generic;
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
    /// Settlement subclass used for Kenoses capitals, cities and provinces so that each tier can draw
    /// its own world-map icon (defined per WorldObjectDef via texture / expandingIconTexture) while
    /// still being tinted with the faction colour. Everything else (CBF plans, map generation routing,
    /// trade, caravans) keeps working because this is a regular Settlement.
    /// </summary>
    public class WorldObject_KenosesSettlement : Settlement
    {
        private Material cachedTierMat;

        public override Material Material
        {
            get
            {
                if (cachedTierMat == null && def != null)
                {
                    string tex = !def.texture.NullOrEmpty() ? def.texture : def.expandingIconTexture;
                    if (!tex.NullOrEmpty())
                    {
                        Color col = Faction != null ? Faction.Color : Color.white;
                        cachedTierMat = MaterialPool.MatFrom(tex, ShaderDatabase.WorldOverlayTransparentLit, col, 3550);
                    }
                }
                return cachedTierMat != null ? cachedTierMat : base.Material;
            }
        }

        public override Texture2D ExpandingIcon
        {
            get
            {
                if (def != null && def.ExpandingIconTexture != null)
                {
                    return def.ExpandingIconTexture;
                }
                return base.ExpandingIcon;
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

        private string TierTexturePath
        {
            get
            {
                if (def != null)
                {
                    if (!def.texture.NullOrEmpty())
                    {
                        return def.texture;
                    }
                    if (!def.expandingIconTexture.NullOrEmpty())
                    {
                        return def.expandingIconTexture;
                    }
                }
                if (Faction != null && Faction.def != null && !Faction.def.settlementTexturePath.NullOrEmpty())
                {
                    return Faction.def.settlementTexturePath;
                }
                return null;
            }
        }

        public override Material Material
        {
            get
            {
                if (cachedMat == null)
                {
                    string tex = TierTexturePath;
                    if (!tex.NullOrEmpty())
                    {
                        Color col = Faction != null ? Faction.Color : Color.white;
                        cachedMat = MaterialPool.MatFrom(tex, ShaderDatabase.WorldOverlayTransparentLit, col, 3550);
                    }
                }
                return cachedMat != null ? cachedMat : base.Material;
            }
        }

        public override Texture2D ExpandingIcon
        {
            get
            {
                if (def != null && def.ExpandingIconTexture != null)
                {
                    return def.ExpandingIconTexture;
                }
                if (Faction != null && Faction.def != null && Faction.def.FactionIcon != null)
                {
                    return Faction.def.FactionIcon;
                }
                return base.ExpandingIcon;
            }
        }

        public override Color ExpandingIconColor
        {
            get
            {
                return Faction != null ? Faction.Color : base.ExpandingIconColor;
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
            string typeLabel = def != null && !def.label.NullOrEmpty() ? def.label.CapitalizeFirst() : Label;
            string extra = "KN_OutpostInspect".Translate(typeLabel).ToString();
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

        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Caravan caravan)
        {
            foreach (FloatMenuOption option in base.GetFloatMenuOptions(caravan))
            {
                yield return option;
            }
            // Generic MapParent "Enter" only works once a map exists. A hostile outpost has no map yet,
            // so offer our own storm action that generates the map on arrival and enters it with the caravan.
            if (!HasMap)
            {
                foreach (FloatMenuOption option in CaravanArrivalActionUtility.GetFloatMenuOptions(
                    () => CaravanArrivalAction_StormKenosesOutpost.CanStorm(caravan, this),
                    () => new CaravanArrivalAction_StormKenosesOutpost(this),
                    "KN_AttackOutpost".Translate(Label).ToString(),
                    caravan, Tile, this))
                {
                    yield return option;
                }
            }
        }
    }

    /// <summary>
    /// Caravan arrival action for hostile Kenoses outposts: generates the outpost map (Base_Faction) if needed
    /// and enters it at the map edge with drafted colonists.
    /// </summary>
    public class CaravanArrivalAction_StormKenosesOutpost : CaravanArrivalAction
    {
        private WorldObject_KenosesOutpost outpost;

        public CaravanArrivalAction_StormKenosesOutpost()
        {
        }

        public CaravanArrivalAction_StormKenosesOutpost(WorldObject_KenosesOutpost outpost)
        {
            this.outpost = outpost;
        }

        private static string OutpostName(WorldObject_KenosesOutpost outpost)
        {
            return outpost != null && !outpost.Label.NullOrEmpty() ? outpost.Label : "KenosesOutpost".Translate();
        }

        public override string Label
        {
            get
            {
                return "KN_AttackOutpost".Translate(OutpostName(outpost)).ToString();
            }
        }

        public override string ReportString
        {
            get
            {
                return "KN_CaravanAttackingOutpost".Translate(OutpostName(outpost)).ToString();
            }
        }

        public static FloatMenuAcceptanceReport CanStorm(Caravan caravan, WorldObject_KenosesOutpost outpost)
        {
            if (caravan == null || outpost == null || !outpost.Spawned || outpost.Destroyed)
            {
                return false;
            }
            Faction player = Faction.OfPlayerSilentFail;
            if (player == null || outpost.Faction == null || !outpost.Faction.HostileTo(player))
            {
                return false;
            }
            return true;
        }

        public override FloatMenuAcceptanceReport StillValid(Caravan caravan, PlanetTile destinationTile)
        {
            FloatMenuAcceptanceReport report = base.StillValid(caravan, destinationTile);
            if (!report)
            {
                return report;
            }
            if (outpost == null || outpost.Tile != destinationTile)
            {
                return false;
            }
            return CanStorm(caravan, outpost);
        }

        public override void Arrived(Caravan caravan)
        {
            KenosesWorldUtility.EnterOutpost(caravan, outpost);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref outpost, "outpost");
        }
    }
}
