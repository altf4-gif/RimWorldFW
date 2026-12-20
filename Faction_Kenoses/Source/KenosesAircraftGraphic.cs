using System;
using UnityEngine;
using Verse;

namespace Kenoses
{
    /// <summary>
    /// Draws a Vehicle Framework aircraft (VVE / Alpha Vehicles Early Flight) for the Kenoses flyover
    /// marker. Those defs use Vehicles.Graphic_Vehicle with grayscale directional textures
    /// (_north/_east/_south/_west) and RGB tint masks (*_northm/*_eastm/...), so the vanilla
    /// Graphic_Multi with the Cutout shader renders them white and untextured. Here the materials are
    /// built with Vehicle Framework's RGB shader ("VehicleFramework/ShaderRGB") using the directional
    /// base texture, the mask texture and the Kenoses beige colour palette.
    /// </summary>
    public class KenosesAircraftGraphic : Graphic
    {
        private Material[] mats = new Material[4];
        private bool ready;

        public void Setup(ThingDef vdef, Color colorOne, Color colorTwo, Color colorThree)
        {
            ready = false;
            if (vdef == null || vdef.graphicData == null)
            {
                return;
            }
            GraphicData gd = vdef.graphicData;
            data = gd;
            path = gd.texPath;
            drawSize = gd.drawSize;
            if (drawSize.x <= 0f || drawSize.y <= 0f)
            {
                drawSize = new Vector2(3f, 3f);
            }
            Shader sh = null;
            try
            {
                ShaderTypeDef st = DefDatabase<ShaderTypeDef>.GetNamedSilentFail("CutoutComplexRGB");
                if (st == null)
                {
                    st = DefDatabase<ShaderTypeDef>.GetNamedSilentFail("CutoutComplex");
                }
                if (st != null)
                {
                    sh = st.Shader;
                }
            }
            catch
            {
                sh = null;
            }
            if (sh == null)
            {
                try
                {
                    sh = Shader.Find("VehicleFramework/ShaderRGB");
                }
                catch
                {
                    sh = null;
                }
            }
            bool rgb = sh != null && sh.name != null && (sh.name.IndexOf("ShaderRGB", StringComparison.OrdinalIgnoreCase) >= 0);
            if (sh == null)
            {
                sh = ShaderDatabase.Cutout;
            }
            string[] suffix = { "_north", "_east", "_south", "_west" };
            Texture2D[] baseTex = new Texture2D[4];
            for (int i = 0; i < 4; i++)
            {
                baseTex[i] = ContentFinder<Texture2D>.Get(gd.texPath + suffix[i], false);
            }
            if (baseTex[0] == null)
            {
                baseTex[0] = baseTex[2] ?? baseTex[1] ?? baseTex[3];
            }
            if (baseTex[0] == null)
            {
                baseTex[0] = ContentFinder<Texture2D>.Get(gd.texPath, false);
            }
            if (baseTex[2] == null)
            {
                baseTex[2] = baseTex[0];
            }
            if (baseTex[1] == null)
            {
                baseTex[1] = baseTex[3] ?? baseTex[0];
            }
            if (baseTex[3] == null)
            {
                baseTex[3] = baseTex[1];
            }
            for (int i = 0; i < 4; i++)
            {
                if (baseTex[i] == null)
                {
                    mats[i] = BaseContent.BadMat;
                    continue;
                }
                try
                {
                    if (rgb)
                    {
                        Texture2D mask = ContentFinder<Texture2D>.Get(gd.texPath + suffix[i] + "m", false);
                        if (mask == null && baseTex[i] != null)
                        {
                            // VVE helicopters only ship north/east/south masks.
                            mask = ContentFinder<Texture2D>.Get(gd.texPath + "_eastm", false);
                        }
                        Material m = new Material(sh);
                        m.mainTexture = baseTex[i];
                        if (mask != null)
                        {
                            m.SetTexture("_MaskTex", mask);
                            m.SetColor("_ColorOne", colorOne);
                            m.SetColor("_ColorTwo", colorTwo);
                            m.SetColor("_ColorThree", colorThree);
                        }
                        else
                        {
                            m.SetColor("_ColorOne", colorOne);
                            m.SetColor("_ColorTwo", colorTwo);
                            m.SetColor("_ColorThree", colorThree);
                        }
                        mats[i] = m;
                    }
                    else
                    {
                        mats[i] = MaterialPool.MatFrom(baseTex[i], sh, colorOne);
                    }
                }
                catch (Exception ex)
                {
                    Log.WarningOnce("[Kenoses] Aircraft material failed: " + ex.Message, 0x4B414952);
                    mats[i] = BaseContent.BadMat;
                }
            }
            ready = mats[0] != null && mats[0] != BaseContent.BadMat || mats[1] != null && mats[1] != BaseContent.BadMat;
        }

        public override Material MatSingle => ready ? mats[1] : BaseContent.BadMat;

        public override Material MatNorth => ready ? mats[0] : BaseContent.BadMat;

        public override Material MatEast => ready ? mats[1] : BaseContent.BadMat;

        public override Material MatSouth => ready ? mats[2] : BaseContent.BadMat;

        public override Material MatWest => ready ? mats[3] : BaseContent.BadMat;
    }
}
