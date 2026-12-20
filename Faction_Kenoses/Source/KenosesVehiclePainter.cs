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
    ///   - military / armed vehicles, helicopters/aircraft and the Big Rig are dark green;
    ///   - ambulance, police van and snow vehicles are white;
    ///   - remaining civilian cars get stable consumer colours (black, dark blue, charcoal,
    ///     dark steel, white, olive) instead of beige.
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

        // Round 9: consumer colours for non-military unarmed cars (no more sea of beige).
        private static readonly Color[] ConsumerColors =
        {
            Black, DarkNavy, Charcoal, DarkSteel, White, Olive
        };

        private static readonly Dictionary<string, bool> armedCache = new Dictionary<string, bool>();
        // Individual colours for machines with a recognisable livery.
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
            { "JAHV_Avenger", DarkGreen },
            { "JAHV_Conquistador", DarkGreen },
            { "VVE_Udar", DarkGreen },
            { "VVE_Burya", DarkGreen },
            { "VVE_Scytheman", Olive },
            { "VVE_Goliath", Black },
            { "VVE_Mosquito", DarkGreen },
            { "VVE_Louie", DarkGreen },
            { "VVE_Cherokee", DarkGreen },
            { "VVE_Warbird", DarkGreen },
            { "VVE_Smuggler", Charcoal },
            { "VVE_Frog", DarkGreen },
            { "VVE_Toad", DarkSteel }
        };

        private static readonly Dictionary<string, bool> aircraftCache = new Dictionary<string, bool>();

        private static int StableHash(string defName)
        {
            int hash = 23;
            for (int i = 0; i < defName.Length; i++)
            {
                hash = hash * 31 + defName[i];
            }
            return hash & 0x7fffffff;
        }

        /// <summary>Kept for the round 7 VRF colour guard: true when the def is painted beige
        /// (none of the raid machines are beige any more).</summary>
        public static bool MustBeBeige(string defName)
        {
            if (string.IsNullOrEmpty(defName))
            {
                return false;
            }
            return IsBeige(PickColor(defName));
        }

        /// <summary>
        /// Colour per machine type: every military / armed vehicle, every aircraft/helicopter and
        /// Big Rig is dark green; ambulance, police van and snow vehicles are white; remaining
        /// civilian vehicles get stable consumer colours (black, dark blue, charcoal, steel, white, olive).
        /// </summary>
        public static Color PickColor(string defName)
        {
            if (string.IsNullOrEmpty(defName))
            {
                return Beige;
            }
            if (IsWhiteDef(defName))
            {
                return White;
            }
            if (defName == "VVE_BigRig")
            {
                return DarkGreen;
            }
            if (IsAircraftDef(defName))
            {
                return DarkGreen;
            }
            if (IsMilitaryArmedDef(defName))
            {
                return DarkGreen;
            }
            Color fixedColor;
            if (FixedColors.TryGetValue(defName, out fixedColor) && !IsBeige(fixedColor))
            {
                return fixedColor;
            }
            return ConsumerColors[StableHash(defName) % ConsumerColors.Length];
        }

        private static bool IsBeige(Color c)
        {
            return Mathf.Abs(c.r - Beige.r) < 0.01f && Mathf.Abs(c.g - Beige.g) < 0.01f && Mathf.Abs(c.b - Beige.b) < 0.01f;
        }

        private static bool IsWhiteDef(string defName)
        {
            if (defName == "AV_FordModelAAmbulance" || defName == "VVE_BangBus" || defName == "SCWintermute")
            {
                return true;
            }
            string dn = defName.ToLowerInvariant();
            if (dn.Contains("ambulance") || dn.Contains("snow") || dn.Contains("winter") || dn.Contains("arctic") || dn.Contains("ice"))
            {
                return true;
            }
            return false;
        }

        private static bool IsAircraftDef(string defName)
        {
            bool cached;
            if (aircraftCache.TryGetValue(defName, out cached))
            {
                return cached;
            }
            bool result = false;
            bool resolved = false;
            try
            {
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                if (def != null)
                {
                    resolved = true;
                    Type t = def.GetType();
                    FieldInfo typeField = t.GetField("type", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    PropertyInfo typeProp = t.GetProperty("type", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    object vt = typeField != null ? typeField.GetValue(def) : (typeProp != null && typeProp.CanRead ? typeProp.GetValue(def, null) : null);
                    if (vt != null)
                    {
                        string vts = vt.ToString();
                        if (vts.IndexOf("Air", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            result = true;
                        }
                    }
                    if (!result)
                    {
                        result = HasCompNamed(def, "Hover", "Helicopter", "Rotor", "Aircraft", "Plane");
                    }
                    if (!result && def.label != null)
                    {
                        string lb = def.label.ToLowerInvariant();
                        result = lb.Contains("helicopter") || lb.Contains("heli ") || lb.Contains("aircraft") || lb.Contains("plane");
                    }
                }
            }
            catch
            {
                resolved = false;
            }
            if (!resolved)
            {
                string dn = defName.ToLowerInvariant();
                result = dn.Contains("heli") || dn.Contains("louie") || dn.Contains("cherokee") || dn.Contains("avenger")
                    || dn.Contains("huey") || dn.Contains("apache") || dn.Contains("hind") || dn.Contains("blackhawk")
                    || dn.Contains("chinook") || dn.Contains("osprey") || dn.Contains("aircraft") || dn.Contains("plane")
                    || dn.StartsWith("jahv_");
            }
            else
            {
                aircraftCache[defName] = result;
            }
            return result;
        }

        private static bool IsMilitaryArmedDef(string defName)
        {
            bool cached;
            if (armedCache.TryGetValue(defName, out cached))
            {
                return cached;
            }
            bool result = false;
            bool resolved = false;
            try
            {
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                if (def != null)
                {
                    resolved = true;
                    Type t = def.GetType();
                    FieldInfo catField = t.GetField("vehicleCategory", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    PropertyInfo catProp = t.GetProperty("vehicleCategory", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    object cat = catField != null ? catField.GetValue(def) : (catProp != null && catProp.CanRead ? catProp.GetValue(def, null) : null);
                    if (cat != null && cat.ToString().IndexOf("Combat", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        result = true;
                    }
                    else
                    {
                        result = HasWeaponComp(def);
                    }
                }
            }
            catch
            {
                resolved = false;
            }
            if (!resolved)
            {
                string dn = defName.ToLowerInvariant();
                result = dn.Contains("tank") || dn.Contains("apc") || dn.Contains("armored") || dn.Contains("artillery")
                    || dn.Contains("turret") || dn.Contains("combat") || dn.Contains("gunship") || dn.Contains("bomber")
                    || dn.Contains("warship");
            }
            else
            {
                armedCache[defName] = result;
            }
            return result;
        }

        private static bool HasCompNamed(ThingDef def, params string[] keys)
        {
            try
            {
                List<CompProperties> comps = def.comps;
                if (comps == null)
                {
                    return false;
                }
                for (int i = 0; i < comps.Count; i++)
                {
                    CompProperties cp = comps[i];
                    if (cp == null)
                    {
                        continue;
                    }
                    string tn = cp.GetType().Name;
                    for (int k = 0; k < keys.Length; k++)
                    {
                        if (tn.IndexOf(keys[k], StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return true;
                        }
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        private static bool HasWeaponComp(ThingDef def)
        {
            try
            {
                List<CompProperties> comps = def.comps;
                if (comps == null)
                {
                    return false;
                }
                for (int i = 0; i < comps.Count; i++)
                {
                    CompProperties cp = comps[i];
                    if (cp == null)
                    {
                        continue;
                    }
                    string tn = cp.GetType().Name;
                    if (tn.IndexOf("Turret", StringComparison.OrdinalIgnoreCase) < 0
                        && tn.IndexOf("Weapon", StringComparison.OrdinalIgnoreCase) < 0
                        && tn.IndexOf("Gun", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }
                    if (CompHasEntries(cp))
                    {
                        return true;
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        private static bool CompHasEntries(CompProperties cp)
        {
            Type t = cp.GetType();
            FieldInfo[] fields = t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                string n = fields[i].Name.ToLowerInvariant();
                if ((n.Contains("turret") || n.Contains("weapon") || n.Contains("gun")) && ValueHasEntries(fields[i].GetValue(cp)))
                {
                    return true;
                }
            }
            PropertyInfo[] props = t.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            for (int i = 0; i < props.Length; i++)
            {
                if (!props[i].CanRead || props[i].GetIndexParameters().Length > 0)
                {
                    continue;
                }
                string n = props[i].Name.ToLowerInvariant();
                if ((n.Contains("turret") || n.Contains("weapon") || n.Contains("gun")) && ValueHasEntries(props[i].GetValue(cp, null)))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool ValueHasEntries(object value)
        {
            if (value == null || value is string)
            {
                return false;
            }
            ICollection col = value as ICollection;
            if (col != null)
            {
                return col.Count > 0;
            }
            IEnumerable en = value as IEnumerable;
            if (en != null)
            {
                foreach (object o in en)
                {
                    if (o != null)
                    {
                        return true;
                    }
                }
            }
            return false;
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
