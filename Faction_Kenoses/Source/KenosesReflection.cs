using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace Kenoses
{
    /// <summary>
    /// All access to optional/third-party assemblies goes through reflection here so that
    /// Kenoses.dll only depends on Assembly-CSharp, UnityEngine.CoreModule and 0Harmony.
    /// </summary>
    public static class KenosesReflection
    {
        // ---------------------------------------------------------------- IRBM
        public static bool IrbmAvailable
        {
            get { return AccessTools.TypeByName("IRBM.AIFactionMissileUtility") != null; }
        }

        /// <summary>
        /// Attempts a real InterRim Ballistic Missile strike against the given map.
        /// Returns false if IRBM is missing, the faction has no launch capability, or anything fails;
        /// the caller then falls back to a scripted artillery barrage.
        /// </summary>
        public static bool TryLaunchIrbmStrike(Faction faction, Map map)
        {
            if (faction == null || map == null)
            {
                return false;
            }
            try
            {
                Type util = AccessTools.TypeByName("IRBM.AIFactionMissileUtility");
                if (util == null)
                {
                    return false;
                }
                object canLaunch = InvokeStatic(util, "HasAnyLaunchCapability", new object[] { faction });
                if (!(canLaunch is bool) || !(bool)canLaunch)
                {
                    return false;
                }
                // The faction is Industrial, while IRBM's AI-usable tactical warheads/bodies start at Spacer tech.
                // Captured/hidden IRBM silos give the Kenoses access to basic (Spacer) tactical missiles.
                TechLevel strikeTech = TechLevel.Spacer;
                object warhead = InvokeStatic(util, "SelectWarheadByTechLevel", new object[] { faction, strikeTech, "Tactical", false });
                if (warhead == null)
                {
                    return false;
                }
                object body = InvokeStatic(util, "SelectBodyByTechLevel", new object[] { faction, strikeTech, warhead });
                if (body == null)
                {
                    return false;
                }
                PlanetTile targetTile = map.Tile;
                object[] selectArgs = { faction, targetTile, body, null, null, null, true };
                object selected = InvokeStatic(util, "TrySelectLaunchSource", selectArgs);
                if (!(selected is bool) || !(bool)selected)
                {
                    return false;
                }
                PlanetTile launchTile = (PlanetTile)selectArgs[3];

                IntVec3 targetCell = IntVec3.Invalid;
                object cellObj = InvokeStatic(util, "SelectImpactCell", new object[] { map, false, true });
                if (cellObj is IntVec3)
                {
                    targetCell = (IntVec3)cellObj;
                }
                if (!targetCell.IsValid || !targetCell.InBounds(map))
                {
                    targetCell = map.Center;
                }

                object[] launchArgs =
                {
                    faction, body, warhead, launchTile, targetTile, targetCell, Vector3.zero,
                    null, null, null, map.Parent
                };
                InvokeStatic(util, "LaunchMissile", launchArgs);
                return true;
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] IRBM strike via reflection failed, using scripted barrage: " + (ex.InnerException ?? ex).Message, 0x4B4E4931);
                return false;
            }
        }

        private static object InvokeStatic(Type type, string methodName, object[] args)
        {
            int argCount = args == null ? 0 : args.Length;
            MethodInfo[] methods = type.GetMethods(BindingFlags.Public | BindingFlags.Static);
            for (int i = 0; i < methods.Length; i++)
            {
                if (methods[i].Name == methodName && methods[i].GetParameters().Length == argCount)
                {
                    return methods[i].Invoke(null, args);
                }
            }
            return null;
        }

        // ---------------------------------------------------------------- Vehicle Framework (VVE vehicles)
        /// <summary>
        /// Spawns vehicles from the given VehicleDef names using Vehicles.VehicleSpawner.SpawnVehicleRandomized.
        /// Returns true when at least one vehicle was spawned; spawned collects the VehiclePawn instances (as Pawn).
        /// </summary>
        public static bool TrySpawnVehicles(Faction faction, Map map, IntVec3 center, string[] vehicleDefNames, int count, bool autoFill, out List<Pawn> spawned, bool preferWater = false)
        {
            spawned = new List<Pawn>();
            if (faction == null || map == null || vehicleDefNames == null || vehicleDefNames.Length == 0 || count <= 0)
            {
                return false;
            }
            try
            {
                Type spawnerType = AccessTools.TypeByName("Vehicles.VehicleSpawner");
                if (spawnerType == null)
                {
                    return false;
                }
                MethodInfo spawn = null;
                foreach (MethodInfo mi in spawnerType.GetMethods(BindingFlags.Public | BindingFlags.Static))
                {
                    if (mi.Name == "SpawnVehicleRandomized")
                    {
                        spawn = mi;
                        break;
                    }
                }
                if (spawn == null)
                {
                    return false;
                }
                List<string> candidates = new List<string>(vehicleDefNames);
                for (int attempt = 0; attempt < count * 4 && spawned.Count < count && candidates.Count > 0; attempt++)
                {
                    string defName = candidates[Rand.Range(0, candidates.Count)];
                    ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                    if (def == null || def.GetType().FullName != "Vehicles.VehicleDef")
                    {
                        candidates.Remove(defName);
                        continue;
                    }
                    IntVec3 cell = IntVec3.Zero;
                    bool foundCell = false;
                    if (preferWater)
                    {
                        foundCell = CellFinder.TryFindRandomCellNear(center, map, 30, c => c.InBounds(map) && !c.Fogged(map) && c.GetTerrain(map).IsWater, out cell);
                    }
                    if (!foundCell)
                    {
                        foundCell = CellFinder.TryFindRandomCellNear(center, map, 25, c => c.InBounds(map) && c.Walkable(map) && !c.Fogged(map), out cell);
                    }
                    if (!foundCell)
                    {
                        continue;
                    }
                    ParameterInfo[] ps = spawn.GetParameters();
                    object[] args = new object[ps.Length];
                    args[0] = def;
                    args[1] = cell;
                    args[2] = map;
                    args[3] = faction;
                    for (int i = 4; i < ps.Length; i++)
                    {
                        if (ps[i].ParameterType == typeof(bool))
                        {
                            args[i] = autoFill;
                        }
                        else
                        {
                            args[i] = null;
                        }
                    }
                    try
                    {
                        object result = spawn.Invoke(null, args);
                        Pawn vehicle = result as Pawn;
                        if (vehicle != null)
                        {
                            spawned.Add(vehicle);
                        }
                    }
                    catch (Exception inner)
                    {
                        Log.WarningOnce("[Kenoses] Spawning vehicle " + defName + " failed: " + (inner.InnerException ?? inner).Message, 0x4B4E5647);
                    }
                }
                return spawned.Count > 0;
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Vehicle Framework spawn via reflection failed: " + (ex.InnerException ?? ex).Message, 0x4B4E5646);
                return false;
            }
        }

        /// <summary>
        /// Creates a Vehicle Raid Framework lord for the spawned vehicles so they assault the colony
        /// using VRF's own AI. Returns false if VRF is missing or the lord could not be created.
        /// </summary>
        public static bool TryCreateVrfLord(Faction faction, Map map, List<Pawn> vehicles, int stayTicks)
        {
            if (faction == null || map == null || vehicles == null || vehicles.Count == 0)
            {
                return false;
            }
            try
            {
                Type lordJobType = AccessTools.TypeByName("VehicleRaidFramework.LordJob_VehicleRaid");
                if (lordJobType == null)
                {
                    return false;
                }
                object lordJob = null;
                ConstructorInfo ctor = lordJobType.GetConstructor(new Type[] { typeof(Faction), typeof(int) });
                if (ctor != null)
                {
                    lordJob = ctor.Invoke(new object[] { faction, stayTicks });
                }
                else
                {
                    Type behaviorType = AccessTools.TypeByName("VehicleRaidFramework.VRF_NaturalRaidBehavior");
                    if (behaviorType != null)
                    {
                        ctor = lordJobType.GetConstructor(new Type[] { typeof(Faction), typeof(int), behaviorType, typeof(int) });
                        if (ctor != null)
                        {
                            object behavior = Enum.Parse(behaviorType, "ImmediateAssault");
                            lordJob = ctor.Invoke(new object[] { faction, stayTicks, behavior, 0 });
                        }
                    }
                }
                LordJob job = lordJob as LordJob;
                if (job == null)
                {
                    return false;
                }
                Verse.AI.Group.Lord lord = LordMaker.MakeNewLord(faction, job, map, vehicles);
                return lord != null;
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Could not create VRF vehicle lord: " + (ex.InnerException ?? ex).Message, 0x4B4E564C);
                return false;
            }
        }

        // VVE vehicle def pools used by debug actions and settlement garrisons (rotated by tier pools).
        public static readonly string[] LightVehicleDefs = { "VVE_Snatcher", "VVE_Tango", "VVE_Roadrunner", "VVE_Charley", "VVE_Wisent", "VVE_Prowler", "VVE_Dirtbike", "VVE_BangBus", "VVE_Highwayman" };
        public static readonly string[] HeavyVehicleDefs = { "VVE_Roadkill", "VVE_Bulldog", "VVE_Badger", "VVE_Paladin", "VVE_Marshal" };
        public static readonly string[] BaseVehicleDefs = { "VVE_Bulldog", "VVE_Prowler", "VVE_Wisent", "VVE_BangBus", "VVE_Traveller", "VVE_Roadkill" };

        // ---------------------------------------------------------------- Ancient urban ruins
        public static bool AncientRuinsAvailable
        {
            get { return AccessTools.TypeByName("AncientMarket_Libraray.CustomSite") != null; }
        }

        /// <summary>
        /// Creates an "Ancient urban ruins" custom-map site (Street / Reserve / Mall) at the given tile.
        /// All access to the mod's assembly-gated types goes through reflection / public base-class fields.
        /// </summary>
        public static WorldObject TryCreateAncientRuinSite(PlanetTile tile)
        {
            if (!tile.Valid || !AncientRuinsAvailable)
            {
                return null;
            }
            try
            {
                WorldObjectDef woDef = DefDatabase<WorldObjectDef>.GetNamedSilentFail("AM_CustomSite");
                if (woDef == null)
                {
                    return null;
                }
                string[] parts = { "AM_StreetSite", "AM_StreetSite", "AM_StreetSite", "AM_ReserveSite", "AM_ReserveSite", "AM_MALL_S_Site", "AM_MALL_L_Site" };
                SitePartDef partDef = null;
                for (int attempt = 0; attempt < parts.Length && partDef == null; attempt++)
                {
                    partDef = DefDatabase<SitePartDef>.GetNamedSilentFail(parts[Rand.Range(0, parts.Length)]);
                }
                if (partDef == null)
                {
                    return null;
                }
                WorldObject wo = WorldObjectMaker.MakeWorldObject(woDef);
                Site site = wo as Site;
                if (site == null)
                {
                    return null;
                }
                // Pick the custom map prefab from the site part's ModExtension_Map.maps.
                object mapDef = null;
                Type extType = AccessTools.TypeByName("AncientMarket_Libraray.ModExtension_Map");
                if (extType != null && partDef.modExtensions != null)
                {
                    for (int i = 0; i < partDef.modExtensions.Count; i++)
                    {
                        DefModExtension ext = partDef.modExtensions[i];
                        if (ext == null || ext.GetType() != extType)
                        {
                            continue;
                        }
                        FieldInfo mapsField = extType.GetField("maps", BindingFlags.Public | BindingFlags.Instance);
                        IList maps = mapsField != null ? mapsField.GetValue(ext) as IList : null;
                        if (maps != null && maps.Count > 0)
                        {
                            mapDef = maps[Rand.Range(0, maps.Count)];
                        }
                        break;
                    }
                }
                if (mapDef == null)
                {
                    return null;
                }
                FieldInfo mapDefField = site.GetType().GetField("mapDef", BindingFlags.Public | BindingFlags.Instance);
                if (mapDefField == null)
                {
                    return null;
                }
                mapDefField.SetValue(site, mapDef);
                site.Tile = tile;
                float points = 350f;
                // During world generation there is no player faction/tick manager yet;
                // DefaultSiteThreatPointsNow would log "Could not find player faction."
                if (Current.ProgramState == ProgramState.Playing && Faction.OfPlayerSilentFail != null)
                {
                    try
                    {
                        float now = StorytellerUtility.DefaultSiteThreatPointsNow();
                        if (now > 0f && !float.IsNaN(now))
                        {
                            points = now;
                        }
                    }
                    catch (Exception)
                    {
                    }
                }
                SitePartParams parms = null;
                try
                {
                    if (partDef.Worker != null)
                    {
                        parms = partDef.Worker.GenerateDefaultParams(points, tile, null);
                    }
                }
                catch (Exception)
                {
                }
                if (parms == null)
                {
                    parms = new SitePartParams();
                }
                SitePart part = new SitePart(site, partDef, parms);
                site.AddPart(part);
                site.desiredThreatPoints = points;
                string partLabel = partDef.label.NullOrEmpty() ? "ruins" : partDef.label;
                site.customLabel = "Kenoses_RuinSiteName".Translate(partLabel);
                Find.WorldObjects.Add(site);
                return site;
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Could not create ancient urban ruin site: " + (ex.InnerException ?? ex).Message, 0x4B4E5255);
                return null;
            }
        }

        // ---------------------------------------------------------------- Custom Base Framework plans
        /// <summary>
        /// Pre-assigns a CBF SettlementPlanDef to a Kenoses settlement world object so that
        /// capitals always get the metropolis plan and cities always get the city plan.
        /// </summary>
        public static void AssignCbfPlan(WorldObject worldObject, string planDefName)
        {
            if (worldObject == null || planDefName.NullOrEmpty())
            {
                return;
            }
            try
            {
                Type planCompType = AccessTools.TypeByName("CustomBaseFramework.WorldObjectComp_Plan");
                Type planDefType = AccessTools.TypeByName("CustomBaseFramework.SettlementPlanDef");
                Type planFieldOwner = planCompType;
                if (planCompType == null)
                {
                    // CBF might not be loaded at all - nothing to assign then.
                    return;
                }
                if (planDefType == null)
                {
                    return;
                }
                object planDef = FindDefByName(planDefType, planDefName);
                if (planDef == null)
                {
                    Log.WarningOnce("[Kenoses] CBF plan def not found: " + planDefName, 0x4B4E4342);
                    return;
                }
                FieldInfo planField = planFieldOwner.GetField("plan", BindingFlags.Public | BindingFlags.Instance);
                if (planField == null)
                {
                    return;
                }
                foreach (WorldObjectComp comp in worldObject.AllComps)
                {
                    if (comp != null && planCompType.IsInstanceOfType(comp))
                    {
                        planField.SetValue(comp, planDef);
                        FieldInfo bauherrField = planFieldOwner.GetField("bauherr", BindingFlags.Public | BindingFlags.Instance);
                        if (bauherrField != null && worldObject.Faction != null && bauherrField.FieldType.IsAssignableFrom(worldObject.Faction.GetType()))
                        {
                            bauherrField.SetValue(comp, worldObject.Faction);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] CBF plan assignment failed: " + (ex.InnerException ?? ex).Message, 0x4B4E4346);
            }
        }

        public static object FindDefByName(Type defType, string defName)
        {
            try
            {
                Type dbType = typeof(DefDatabase<>).MakeGenericType(defType);
                MethodInfo m = dbType.GetMethod("GetNamedSilentFail", BindingFlags.Public | BindingFlags.Static);
                if (m != null)
                {
                    return m.Invoke(null, new object[] { defName });
                }
                PropertyInfo all = dbType.GetProperty("AllDefs", BindingFlags.Public | BindingFlags.Static);
                if (all != null)
                {
                    IEnumerable defs = all.GetValue(null, null) as IEnumerable;
                    if (defs != null)
                    {
                        foreach (object def in defs)
                        {
                            Def d = def as Def;
                            if (d != null && d.defName == defName)
                            {
                                return def;
                            }
                        }
                    }
                }
            }
            catch
            {
            }
            return null;
        }
    }
}
