using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Kenoses
{
    /// <summary>
    /// Recolors Vehicle Framework vehicles for the Kenoses faction (mirrors VRF's
    /// VehicleRaidUtility.ApplyColorConfig through reflection):
    ///   - aviation, boats, the Bunsen flamethrower tank are always beige (185,170,145);
    ///   - ordinary ground vehicles get a random color out of 7: beige + 6 pale tones.
    /// Turrets with matchParentColor are re-resolved and render status is reset afterwards.
    /// </summary>
    public static class KenosesVehiclePainter
    {
        public static readonly Color Beige = new Color32(185, 170, 145, 255);
        public static readonly Color White = new Color32(236, 236, 230, 255);
        public static readonly Color Black = new Color32(38, 40, 42, 255);
        public static readonly Color Charcoal = new Color32(60, 63, 66, 255);
        public static readonly Color DarkNavy = new Color32(30, 46, 78, 255);
        public static readonly Color DarkGreen = new Color32(40, 62, 42, 255);
        public static readonly Color Olive = new Color32(74, 82, 62, 255);
        public static readonly Color DarkSteel = new Color32(74, 80, 86, 255);

        // Legacy palette kept for compatibility with older call sites.
        public static readonly Color[] Palette =
        {
            Beige, White, Black, Charcoal, DarkNavy, DarkGreen, Olive, DarkSteel
        };

        // Light civilian/base vehicles (the "Tyap-lyap" base and early cars): always beige.
        private static readonly HashSet<string> AlwaysBeigeDefs = new HashSet<string>
        {
            "VVE_Hermano", "VVE_Springbok", "VVE_Dirtbike", "VVE_Traveller", "VVE_Mule", "VVE_Wagon",
            "VVE_BigRig", "VVE_Nomad", "VVE_Lightning", "VVE_Bunsen", "VVE_Trawler", "VVE_Dinghy",
            "UV_A", "HID_98Forester", "HID_21F150Lariat", "VVE_ProwlerCivilian",
            "AV_BenzPatentMotorwagen", "AV_FordModelA", "AV_FordModelAAmbulance", "AV_FordModelAFireTruck",
            "AV_FordModelT", "AV_FordModelTVan", "AV_OldsmobileLightTonneau", "AV_OldsmobileModelRCurvedDash",
            "AV_RenaultTypeK", "AV_RollsRoyceSilverGhost",
            "AV_AlbatrossBII", "AV_Avro50Plane", "AV_BleriotXI", "AV_DelaCierva",
            "AV_FokkerTriplane", "AV_HandleyPage", "AV_SopwithCamel", "AV_WrightFlyer"
        };

        // Individual colours for machines that look wrong in beige (police car, van, combat cars...).
        private static readonly Dictionary<string, Color> FixedColors = new Dictionary<string, Color>
        {
            { "VVE_Prowler", Charcoal },
            { "VVE_BangBus", White },
            { "SCWintermute", White },
            { "VVE_Snatcher", Black },
            { "VVE_Tango", DarkNavy },
            { "VVE_Roadrunner", DarkGreen },
            { "VVE_Charley", DarkGreen },
            { "VVE_Wisent", DarkSteel },
            { "VVE_Highwayman", DarkNavy },
            { "VVE_Roadkill", DarkGreen },
            { "VVE_Bulldog", DarkGreen },
            { "VVE_Badger", Olive },
            { "VVE_Paladin", DarkGreen },
            { "VVE_Marshal", DarkSteel },
            { "SV_CVNinety", DarkGreen },
            { "HID_Navistar_M2HB", Olive },
            { "HID_98ForesterArmed", DarkGreen },
            { "HMV_A", DarkGreen },
            { "JASV_Warchief", DarkGreen },
            { "JASV_Superchief", Olive },
            { "JAHV_Avenger", DarkSteel },
            { "JAHV_Conquistador", DarkNavy },
            { "VVE_Udar", DarkGreen },
            { "VVE_Burya", DarkGreen },
            { "VVE_Scytheman", Olive },
            { "VVE_Goliath", Black },
            { "VVE_Mosquito", DarkGreen },
            { "VVE_Louie", Olive },
            { "VVE_Cherokee", DarkGreen },
            { "VVE_Warbird", DarkNavy },
            { "VVE_Smuggler", Charcoal },
            { "VVE_Frog", DarkGreen },
            { "VVE_Toad", DarkSteel }
        };

        /// <summary>Deterministic dark palette used for every military vehicle without an explicit colour.</summary>
        private static readonly Color[] MilitaryColors = { DarkGreen, DarkNavy, Black, Charcoal, Olive, DarkSteel };

        /// <summary>True when the vehicle should be painted beige (civilian/base machines).</summary>
        public static bool MustBeBeige(string defName)
        {
            if (string.IsNullOrEmpty(defName))
            {
                return false;
            }
            Color c = PickColor(defName);
            return c.r == Beige.r && c.g == Beige.g && c.b == Beige.b;
        }

        private static int StableHash(string defName)
        {
            int hash = 23;
            for (int i = 0; i < defName.Length; i++)
            {
                hash = hash * 31 + defName[i];
            }
            return hash & 0x7fffffff;
        }

        /// <summary>
        /// Colour per machine type: civilian/base cars (Tyap-lyap) stay beige; police van/patrol car get
        /// white/charcoal; snow vehicles white; tanks, APCs, artillery, helicopters and combat planes get
        /// a stable dark green / dark blue / black / steel tone depending on the def.
        /// </summary>
        public static Color PickColor(string defName)
        {
            if (string.IsNullOrEmpty(defName))
            {
                return Beige;
            }
            if (AlwaysBeigeDefs.Contains(defName))
            {
                return Beige;
            }
            Color fixedColor;
            if (FixedColors.TryGetValue(defName, out fixedColor))
            {
                return fixedColor;
            }
            string dn = defName.ToLowerInvariant();
            if (dn.Contains("snow") || dn.Contains("winter") || dn.Contains("arctic") || dn.Contains("ice"))
            {
                return White;
            }
            bool military = dn.StartsWith("vve_") || dn.StartsWith("jahv_") || dn.StartsWith("jasv_")
                || dn.StartsWith("hid_") || dn.StartsWith("hmv_") || dn.StartsWith("sc") || dn.StartsWith("av_")
                || dn.Contains("tank") || dn.Contains("apc") || dn.Contains("armored");
            if (military)
            {
                // Civilian-looking vans/trucks in the VVE set remain beige only when explicitly listed above;
                // everything else gets a stable dark military tone.
                return MilitaryColors[StableHash(defName) % MilitaryColors.Length];
            }
            return Beige;
        }

        /// <summary>Applies the per-def colour (stable across repaints).</summary>
        public static void PaintDef(Pawn pawn, string defName)
        {
            if (pawn == null)
            {
                return;
            }
            if (string.IsNullOrEmpty(defName) && pawn.def != null)
            {
                defName = pawn.def.defName;
            }
            try
            {
                ApplyColor(pawn, PickColor(defName));
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Vehicle paint failed: " + (ex.InnerException ?? ex).Message, 0x4B4E5041);
            }
        }

        public static void Paint(Pawn pawn, string defName = null)
        {
            if (pawn == null)
            {
                return;
            }
            if (defName == null && pawn.def != null)
            {
                defName = pawn.def.defName;
            }
            try
            {
                Color color = PickColor(defName);
                ApplyColor(pawn, color);
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Vehicle paint failed: " + (ex.InnerException ?? ex).Message, 0x4B4E5041);
            }
        }

        public static void PaintAll(IEnumerable<Pawn> pawns)
        {
            if (pawns == null)
            {
                return;
            }
            foreach (Pawn p in pawns)
            {
                Paint(p);
            }
        }

        public static void ApplyColor(Pawn vehicle, Color color)
        {
            if (vehicle == null)
            {
                return;
            }
            Color two = Color.Lerp(color, Color.black, 0.4f);
            Color three = Color.Lerp(color, Color.white, 0.5f);

            // Thing.DrawColor (setter on Thing / ThingWithComps).
            SetColorProperty(vehicle, "DrawColor", color);
            // VehiclePawn.DrawColorTwo / DrawColorThree.
            SetColorProperty(vehicle, "DrawColorTwo", two);
            SetColorProperty(vehicle, "DrawColorThree", three);

            // Turrets whose color follows the parent vehicle.
            try
            {
                PropertyInfo turretsCompProp = FindProperty(vehicle.GetType(), "CompVehicleTurrets");
                object comp = turretsCompProp != null ? turretsCompProp.GetValue(vehicle, null) : null;
                if (comp != null)
                {
                    PropertyInfo turretsProp = FindProperty(comp.GetType(), "Turrets");
                    IEnumerable turrets = turretsProp != null ? turretsProp.GetValue(comp, null) as IEnumerable : null;
                    if (turrets != null)
                    {
                        foreach (object turret in turrets)
                        {
                            if (turret == null)
                            {
                                continue;
                            }
                            FieldInfo defField = FindField(turret.GetType(), "def");
                            object turretDef = defField != null ? defField.GetValue(turret) : null;
                            bool match = false;
                            if (turretDef != null)
                            {
                                FieldInfo matchField = FindField(turretDef.GetType(), "matchParentColor");
                                if (matchField != null)
                                {
                                    object v = matchField.GetValue(turretDef);
                                    match = v is bool && (bool)v;
                                }
                            }
                            if (!match)
                            {
                                continue;
                            }
                            MethodInfo resolve = null;
                            foreach (MethodInfo mi in turret.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
                            {
                                if (mi.Name != "ResolveGraphics")
                                {
                                    continue;
                                }
                                ParameterInfo[] ps = mi.GetParameters();
                                if (ps.Length >= 1 && ps.Length <= 2 && ps[0].ParameterType.IsInstanceOfType(vehicle))
                                {
                                    resolve = mi;
                                    break;
                                }
                            }
                            if (resolve == null)
                            {
                                continue;
                            }
                            ParameterInfo[] rps = resolve.GetParameters();
                            object[] args = new object[rps.Length];
                            args[0] = vehicle;
                            if (rps.Length > 1 && rps[1].ParameterType == typeof(bool))
                            {
                                args[1] = true;
                            }
                            resolve.Invoke(turret, args);
                        }
                    }
                }
            }
            catch
            {
            }

            // Refresh cached RGB materials only when the vehicle has already generated its graphic
            // (RGBMaterialPool.CacheMaterialsFor runs inside GenerateGraphic). Calling Notify_ColorChanged
            // before that logs "Materials for ... have not been created". The DrawColor/DrawColorTwo/
            // DrawColorThree setters already wrote into patternData, which GenerateGraphic copies on
            // first draw — this mirrors VRF's VehicleRaidUtility.ApplyColorConfig.
            try
            {
                if (IsMaterialCached(vehicle))
                {
                    MethodInfo notify = vehicle.GetType().GetMethod("Notify_ColorChanged", BindingFlags.Public | BindingFlags.Instance | BindingFlags.FlattenHierarchy, null, Type.EmptyTypes, null);
                    if (notify != null)
                    {
                        notify.Invoke(vehicle, null);
                    }
                }
            }
            catch
            {
            }
            try
            {
                MethodInfo reset = vehicle.GetType().GetMethod("ResetRenderStatus", BindingFlags.Public | BindingFlags.Instance | BindingFlags.FlattenHierarchy, null, Type.EmptyTypes, null);
                if (reset != null)
                {
                    reset.Invoke(vehicle, null);
                }
            }
            catch
            {
            }
        }

        private static bool IsMaterialCached(Pawn vehicle)
        {
            try
            {
                Type pool = AccessTools.TypeByName("Vehicles.RGBMaterialPool");
                if (pool == null)
                {
                    return false;
                }
                MethodInfo targetCached = pool.GetMethod("TargetCached", BindingFlags.Public | BindingFlags.Static, null, new Type[] { typeof(object) }, null);
                if (targetCached == null)
                {
                    foreach (MethodInfo mi in pool.GetMethods(BindingFlags.Public | BindingFlags.Static))
                    {
                        if (mi.Name == "TargetCached" && mi.GetParameters().Length == 1)
                        {
                            targetCached = mi;
                            break;
                        }
                    }
                }
                if (targetCached == null)
                {
                    return false;
                }
                object result = targetCached.Invoke(null, new object[] { vehicle });
                return result is bool && (bool)result;
            }
            catch
            {
                return false;
            }
        }

        private static void SetColorProperty(Pawn pawn, string name, Color value)
        {
            try
            {
                PropertyInfo prop = FindProperty(pawn.GetType(), name);
                if (prop != null && prop.CanWrite)
                {
                    prop.SetValue(pawn, value, null);
                }
            }
            catch
            {
            }
        }

        private static PropertyInfo FindProperty(Type type, string name)
        {
            for (Type t = type; t != null; t = t.BaseType)
            {
                PropertyInfo p = t.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                if (p != null)
                {
                    return p;
                }
            }
            return null;
        }

        private static FieldInfo FindField(Type type, string name)
        {
            for (Type t = type; t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                if (f != null)
                {
                    return f;
                }
            }
            return null;
        }
    }
}
