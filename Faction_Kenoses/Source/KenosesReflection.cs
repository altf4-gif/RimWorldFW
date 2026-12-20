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
        /// Spawns vehicles from the given VehicleDef names. When VRF is present the vehicles are
        /// generated and crewed the same way VRF prepares its own raid vehicles and are placed in
        /// VRF-validated formation cells (no overlapping / out-of-bounds spawns, proper rotation and
        /// reachability), which prevents null regions, pathing exceptions and instant map exits.
        /// Returns true when at least one vehicle was spawned; spawned collects the VehiclePawn instances (as Pawn).
        /// </summary>
        public static bool TrySpawnVehicles(Faction faction, Map map, IntVec3 center, string[] vehicleDefNames, int count, bool autoFill, out List<Pawn> spawned, bool preferWater = false, Rot4? rot = null)
        {
            spawned = new List<Pawn>();
            if (faction == null || map == null || vehicleDefNames == null || vehicleDefNames.Length == 0 || count <= 0)
            {
                return false;
            }
            try
            {
                Type spawnerType = AccessTools.TypeByName("Vehicles.VehicleSpawner");
                Type vdefType = AccessTools.TypeByName("Vehicles.VehicleDef");
                Type vpawnType = AccessTools.TypeByName("Vehicles.VehiclePawn");
                if (spawnerType == null || vdefType == null || vpawnType == null)
                {
                    return false;
                }
                List<ThingDef> pool = new List<ThingDef>();
                for (int i = 0; i < vehicleDefNames.Length; i++)
                {
                    ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(vehicleDefNames[i]);
                    if (def != null && def.GetType().FullName == "Vehicles.VehicleDef" && !pool.Contains(def))
                    {
                        pool.Add(def);
                    }
                }
                if (pool.Count == 0)
                {
                    return false;
                }
                if (!center.IsValid || !center.InBounds(map))
                {
                    center = map.Center;
                }
                Type tmType = AccessTools.TypeByName("VehicleRaidFramework.VehicleTrafficManager");
                Type crewType = AccessTools.TypeByName("VehicleRaidFramework.VehicleCrewUtility");
                Type prepType = AccessTools.TypeByName("VehicleRaidFramework.VRF_VehiclePreparation");
                MethodInfo genVehicle = FindStaticMethod(spawnerType, "GenerateVehicle", 2);
                MethodInfo calcFormation = tmType != null ? FindStaticMethod(tmType, "CalculateFormationCells", 5) : null;
                if (!preferWater && genVehicle != null && calcFormation != null)
                {
                    return SpawnVehiclesInFormation(faction, map, center, pool, count, autoFill, spawned, rot, tmType, crewType, prepType, vdefType, vpawnType, genVehicle, calcFormation);
                }
                return SpawnVehiclesFallback(faction, map, center, pool, count, autoFill, spawned, preferWater, rot, spawnerType);
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Vehicle Framework spawn via reflection failed: " + (ex.InnerException ?? ex).Message, 0x4B4E5646);
                return spawned.Count > 0;
            }
        }

        private static MethodInfo FindStaticMethod(Type type, string name, int paramCount)
        {
            if (type == null)
            {
                return null;
            }
            MethodInfo[] methods = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            for (int i = 0; i < methods.Length; i++)
            {
                if (methods[i].Name == name && methods[i].GetParameters().Length == paramCount)
                {
                    return methods[i];
                }
            }
            return null;
        }

        private static IList MakeTypedList(Type elementType)
        {
            return (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(elementType));
        }

        private static object GetMemberValue(object obj, string name)
        {
            if (obj == null)
            {
                return null;
            }
            Type t = obj.GetType();
            PropertyInfo p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (p != null)
            {
                try
                {
                    return p.GetValue(obj);
                }
                catch
                {
                }
            }
            FieldInfo f = t.GetField(name, BindingFlags.Public | BindingFlags.Instance);
            if (f != null)
            {
                try
                {
                    return f.GetValue(obj);
                }
                catch
                {
                }
            }
            return null;
        }

        private static void FillVehicleCrew(object vehicle, MethodInfo fillRole, Faction faction, Map map, List<Pawn> crew)
        {
            IEnumerable handlers = GetMemberValue(vehicle, "Handlers") as IEnumerable;
            if (handlers == null)
            {
                return;
            }
            foreach (object handler in handlers)
            {
                if (handler == null)
                {
                    continue;
                }
                object role = GetMemberValue(handler, "role");
                if (role == null)
                {
                    continue;
                }
                int slots = 0;
                try
                {
                    object slotsObj = GetMemberValue(role, "Slots");
                    if (slotsObj == null)
                    {
                        slotsObj = GetMemberValue(role, "slots");
                    }
                    if (slotsObj != null)
                    {
                        slots = Convert.ToInt32(slotsObj);
                    }
                }
                catch
                {
                    slots = 0;
                }
                if (slots <= 0)
                {
                    continue;
                }
                try
                {
                    fillRole.Invoke(null, new object[] { vehicle, handler, null, faction, map, crew, false });
                }
                catch (Exception ex)
                {
                    Log.WarningOnce("[Kenoses] Vehicle crew fill failed: " + (ex.InnerException ?? ex).Message, 0x4B4E4346);
                }
            }
        }

        private static void RefuelVehicle(Pawn vehicle)
        {
            try
            {
                if (vehicle == null || vehicle.AllComps == null)
                {
                    return;
                }
                for (int i = 0; i < vehicle.AllComps.Count; i++)
                {
                    ThingComp comp = vehicle.AllComps[i];
                    if (comp == null)
                    {
                        continue;
                    }
                    Type ct = comp.GetType();
                    if (ct.FullName != "Vehicles.CompFueledTravel")
                    {
                        continue;
                    }
                    PropertyInfo cap = ct.GetProperty("FuelCapacity", BindingFlags.Public | BindingFlags.Instance);
                    MethodInfo refuel = ct.GetMethod("Refuel", BindingFlags.Public | BindingFlags.Instance, null, new Type[] { typeof(float) }, null);
                    if (cap != null && refuel != null)
                    {
                        float max = Convert.ToSingle(cap.GetValue(comp));
                        if (max > 0f)
                        {
                            refuel.Invoke(comp, new object[] { max });
                        }
                    }
                    break;
                }
            }
            catch
            {
            }
        }

        private static void DiscardVehicle(Pawn vehicle, MethodInfo discard)
        {
            if (vehicle == null)
            {
                return;
            }
            if (discard != null)
            {
                try
                {
                    discard.Invoke(null, new object[] { vehicle });
                    return;
                }
                catch
                {
                }
            }
            try
            {
                if (!vehicle.Destroyed)
                {
                    vehicle.Destroy(DestroyMode.Vanish);
                }
            }
            catch
            {
            }
        }

        private static bool SpawnVehiclesInFormation(Faction faction, Map map, IntVec3 center, List<ThingDef> pool, int count, bool autoFill, List<Pawn> spawned, Rot4? requestedRot, Type tmType, Type crewType, Type prepType, Type vdefType, Type vpawnType, MethodInfo genVehicle, MethodInfo calcFormation)
        {
            MethodInfo tryEntry = FindStaticMethod(tmType, "TryFindGroupEntryPoint", 3);
            MethodInfo roadDir = FindStaticMethod(tmType, "GetBeginningOfRoadDirection", 2);
            MethodInfo safeCell = FindStaticMethod(tmType, "GetSafeSpawnCell", 4);
            MethodInfo isValidSpawn = FindStaticMethod(tmType, "IsValidSpawnCell", 4);
            MethodInfo fillRole = FindStaticMethod(crewType, "FillRole", 7);
            MethodInfo finalize = FindStaticMethod(prepType, "FinalizeSpawn", 2);
            MethodInfo discard = FindStaticMethod(prepType, "DiscardUnspawned", 1);
            List<ThingDef> chosen = new List<ThingDef>(count);
            for (int i = 0; i < count; i++)
            {
                chosen.Add(pool[Rand.Range(0, pool.Count)]);
            }
            List<List<ThingDef>> groups = new List<List<ThingDef>>();
            for (int i = 0; i < chosen.Count; i += 4)
            {
                List<ThingDef> g = new List<ThingDef>();
                for (int j = i; j < i + 4 && j < chosen.Count; j++)
                {
                    g.Add(chosen[j]);
                }
                groups.Add(g);
            }
            int edgeMargin = 9;
            bool atEdge = center.x <= edgeMargin || center.z <= edgeMargin || center.x >= map.Size.x - edgeMargin - 1 || center.z >= map.Size.z - edgeMargin - 1;
            IntVec3 baseCell = center;
            Rot4 baseRot = requestedRot ?? Rot4.North;
            if (atEdge && tryEntry != null)
            {
                try
                {
                    IList defsList = MakeTypedList(vdefType);
                    for (int i = 0; i < groups[0].Count; i++)
                    {
                        defsList.Add(groups[0][i]);
                    }
                    object[] entryArgs = new object[] { map, defsList, null };
                    if ((bool)tryEntry.Invoke(null, entryArgs))
                    {
                        IntVec3 entry = (IntVec3)entryArgs[2];
                        if (entry.IsValid && entry.InBounds(map))
                        {
                            baseCell = entry;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.WarningOnce("[Kenoses] Vehicle entry point lookup failed: " + (ex.InnerException ?? ex).Message, 0x4B4E5645);
                }
                if (!requestedRot.HasValue && roadDir != null)
                {
                    try
                    {
                        baseRot = (Rot4)roadDir.Invoke(null, new object[] { baseCell, map });
                    }
                    catch
                    {
                    }
                }
            }
            if (safeCell != null)
            {
                try
                {
                    object sc = safeCell.Invoke(null, new object[] { baseCell, map, chosen[0], 2 });
                    if (sc is IntVec3)
                    {
                        IntVec3 scv = (IntVec3)sc;
                        if (scv.IsValid && scv.InBounds(map))
                        {
                            baseCell = scv;
                        }
                    }
                }
                catch
                {
                }
            }
            if (!requestedRot.HasValue && !(atEdge && tryEntry != null))
            {
                baseRot = KenosesStrikeTargets.FacingToColony(map, baseCell);
            }
            List<IntVec3> previouslySpawned = new List<IntVec3>();
            for (int gi = 0; gi < groups.Count; gi++)
            {
                List<ThingDef> group = groups[gi];
                List<Pawn> generated = new List<Pawn>();
                IList vehPawnList = MakeTypedList(vpawnType);
                List<Pawn> crew = new List<Pawn>();
                for (int k = 0; k < group.Count; k++)
                {
                    ThingDef def = group[k];
                    try
                    {
                        object veh = genVehicle.Invoke(null, new object[] { def, faction });
                        Pawn vp = veh as Pawn;
                        if (vp == null)
                        {
                            continue;
                        }
                        if (autoFill && fillRole != null)
                        {
                            FillVehicleCrew(veh, fillRole, faction, map, crew);
                        }
                        generated.Add(vp);
                        vehPawnList.Add(veh);
                    }
                    catch (Exception ex)
                    {
                        Log.WarningOnce("[Kenoses] Generating vehicle " + def.defName + " failed: " + (ex.InnerException ?? ex).Message, 0x4B4E5647);
                    }
                }
                if (generated.Count == 0)
                {
                    continue;
                }
                List<IntVec3> cells = null;
                try
                {
                    object formation = calcFormation.Invoke(null, new object[] { baseCell, map, baseRot, vehPawnList, previouslySpawned });
                    cells = formation as List<IntVec3>;
                }
                catch (Exception ex)
                {
                    Log.WarningOnce("[Kenoses] Vehicle formation calculation failed: " + (ex.InnerException ?? ex).Message, 0x4B4E5644);
                }
                for (int j = 0; j < generated.Count; j++)
                {
                    Pawn vp = generated[j];
                    IntVec3 cell = (cells != null && j < cells.Count) ? cells[j] : IntVec3.Invalid;
                    bool cellUsable = cell.IsValid && cell.InBounds(map) && IsVehicleCellFree(map, vp, cell, baseRot, isValidSpawn);
                    if (!cellUsable)
                    {
                        cell = FindFreeVehicleCellNear(map, baseCell, baseRot, vp.def.Size, false, 30, isValidSpawn, vp);
                        cellUsable = cell.IsValid && cell.InBounds(map);
                    }
                    if (!cellUsable)
                    {
                        DiscardVehicle(vp, discard);
                        continue;
                    }
                    CellRect occupied = GenAdj.OccupiedRect(cell, baseRot, vp.def.Size);
                    if (!occupied.InBounds(map))
                    {
                        DiscardVehicle(vp, discard);
                        continue;
                    }
                    try
                    {
                        Thing result = GenSpawn.Spawn(vp, cell, map, baseRot, WipeMode.Vanish, false, false);
                        if (result != vp)
                        {
                            DiscardVehicle(vp, discard);
                            continue;
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.WarningOnce("[Kenoses] Spawning vehicle " + vp.def.defName + " at " + cell + " failed: " + (ex.InnerException ?? ex).Message, 0x4B4E5648);
                        DiscardVehicle(vp, discard);
                        continue;
                    }
                    previouslySpawned.Add(cell);
                    RefuelVehicle(vp);
                    if (finalize != null)
                    {
                        try
                        {
                            finalize.Invoke(null, new object[] { vp, null });
                        }
                        catch
                        {
                        }
                    }
                    spawned.Add(vp);
                }
            }
            return spawned.Count > 0;
        }

        private static bool IsVehicleCellFree(Map map, Pawn vehicle, IntVec3 cell, Rot4 rot, MethodInfo isValidSpawn)
        {
            if (map == null || vehicle == null || !cell.IsValid || !cell.InBounds(map))
            {
                return false;
            }
            if (isValidSpawn != null)
            {
                try
                {
                    object ok = isValidSpawn.Invoke(null, new object[] { cell, map, vehicle.def, rot });
                    if (ok is bool && !(bool)ok)
                    {
                        return false;
                    }
                }
                catch
                {
                }
            }
            CellRect rect = GenAdj.OccupiedRect(cell, rot, vehicle.def.Size);
            if (!rect.InBounds(map))
            {
                return false;
            }
            foreach (IntVec3 cc in rect)
            {
                if (!cc.InBounds(map))
                {
                    return false;
                }
                if (map.edificeGrid != null && map.edificeGrid.InnerArray != null && map.edificeGrid.InnerArray[map.cellIndices.CellToIndex(cc)] != null)
                {
                    return false;
                }
                List<Thing> things = map.thingGrid.ThingsListAt(cc);
                for (int i = 0; i < things.Count; i++)
                {
                    Thing t = things[i];
                    if (t is Pawn || t is Building || t is Blueprint || t is Frame)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private static IntVec3 FindFreeVehicleCellNear(Map map, IntVec3 center, Rot4 rot, IntVec2 size, bool preferWater, int radius, MethodInfo isValidSpawn, Pawn vehicle = null)
        {
            IntVec3 result = IntVec3.Invalid;
            if (FindFreeVehicleCellNear(map, center, rot, size, preferWater, radius, isValidSpawn, vehicle, out result))
            {
                return result;
            }
            return IntVec3.Invalid;
        }

        private static bool FindFreeVehicleCellNear(Map map, IntVec3 center, Rot4 rot, IntVec2 size, bool preferWater, int radius, MethodInfo isValidSpawn, Pawn vehicle, out IntVec3 result)
        {
            result = IntVec3.Invalid;
            if (map == null)
            {
                return false;
            }
            if (!center.IsValid || !center.InBounds(map))
            {
                center = map.Center;
            }
            int checkedCells = 0;
            foreach (IntVec3 c in GenRadial.RadialCellsAround(center, radius, true))
            {
                checkedCells++;
                if (checkedCells > 2600)
                {
                    break;
                }
                if (!c.InBounds(map))
                {
                    continue;
                }
                CellRect rect = GenAdj.OccupiedRect(c, rot, size);
                if (!rect.InBounds(map))
                {
                    continue;
                }
                if (preferWater)
                {
                    TerrainDef tr = c.GetTerrain(map);
                    if (tr == null || !tr.IsWater)
                    {
                        continue;
                    }
                }
                bool clear = true;
                foreach (IntVec3 cc in rect)
                {
                    if (!cc.InBounds(map) || !cc.Walkable(map))
                    {
                        clear = false;
                        break;
                    }
                    TerrainDef terr = cc.GetTerrain(map);
                    if (preferWater)
                    {
                        if (terr == null || !terr.IsWater)
                        {
                            clear = false;
                            break;
                        }
                    }
                    else if (terr != null && terr.defName != null && (terr.defName.Contains("Ocean") || terr.defName.Contains("Sea")))
                    {
                        clear = false;
                        break;
                    }
                    if (map.edificeGrid != null && map.edificeGrid.InnerArray != null && map.edificeGrid.InnerArray[map.cellIndices.CellToIndex(cc)] != null)
                    {
                        clear = false;
                        break;
                    }
                    List<Thing> things = map.thingGrid.ThingsListAt(cc);
                    for (int i = 0; i < things.Count; i++)
                    {
                        Thing t = things[i];
                        if (t is Pawn || t is Building || t is Blueprint || t is Frame)
                        {
                            clear = false;
                            break;
                        }
                    }
                    if (!clear)
                    {
                        break;
                    }
                }
                if (!clear)
                {
                    continue;
                }
                if (!preferWater && vehicle != null && isValidSpawn != null)
                {
                    try
                    {
                        object ok = isValidSpawn.Invoke(null, new object[] { c, map, vehicle.def, rot });
                        if (ok is bool && !(bool)ok)
                        {
                            continue;
                        }
                    }
                    catch
                    {
                    }
                }
                result = c;
                return true;
            }
            return false;
        }

        private static bool SpawnVehiclesFallback(Faction faction, Map map, IntVec3 center, List<ThingDef> pool, int count, bool autoFill, List<Pawn> spawned, bool preferWater, Rot4? requestedRot, Type spawnerType)
        {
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
            for (int attempt = 0; attempt < count * 6 && spawned.Count < count; attempt++)
            {
                ThingDef def = pool[Rand.Range(0, pool.Count)];
                Rot4 useRot = requestedRot ?? KenosesStrikeTargets.FacingToColony(map, center);
                IntVec3 cell = FindFreeVehicleCellNear(map, center, useRot, def.Size, preferWater, 30, null, null);
                if (!cell.IsValid)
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
                    else if (ps[i].ParameterType == typeof(Rot4?))
                    {
                        args[i] = useRot;
                    }
                    else
                    {
                        args[i] = null;
                    }
                }
                try
                {
                    Pawn vehicle = spawn.Invoke(null, args) as Pawn;
                    if (vehicle != null)
                    {
                        spawned.Add(vehicle);
                    }
                }
                catch (Exception inner)
                {
                    Log.WarningOnce("[Kenoses] Spawning vehicle " + def.defName + " failed: " + (inner.InnerException ?? inner).Message, 0x4B4E5647);
                }
            }
            return spawned.Count > 0;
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

        // ---------------------------------------------------------------- Hover aircraft (VRF CompVehicleHover)
        private static bool hoverInit;
        private static bool hoverOk;
        private static Type hoverCompType;
        private static Type hoverEntryType;
        private static Type hoverVpawnType;
        private static MethodInfo hoverGenMethod;
        private static MethodInfo hoverAddMethod;
        private static MethodInfo hoverActivateMethod;
        private static MethodInfo hoverSetTargetMethod;
        private static MethodInfo hoverExitMethod;
        private static MethodInfo hoverAddPawnMethod;
        private static MethodInfo hoverDisembarkMethod;
        private static FieldInfo hoverStateField;
        private static FieldInfo hoverRealPosField;
        private static FieldInfo hoverEntryHeliModeField;
        private static FieldInfo hoverEntryAirTypeField;
        private static FieldInfo hoverEntryMoveSpeedField;
        private static FieldInfo hoverEntrySiegeField;
        private static MethodInfo hoverLandingMethod;
        private static MethodInfo hoverTakeoffMethod;
        // Large transport helicopters that are refitted to carry 100 people (pilots + passengers).
        private static readonly HashSet<string> bigHelicopterDefs = new HashSet<string> { "VVE_Louie", "VVE_Cherokee", "JAHV_Avenger" };
        private static readonly HashSet<string> capacityAdjustedDefs = new HashSet<string>();
        // NPC hover aircraft that must stay parked on the ground (used by evacuation sorties).
        private static readonly HashSet<int> parkedNpcAircraft = new HashSet<int>();
        public const int HoverStateGrounded = 0;
        public const int HoverStateTakingOff = 1;
        public const int HoverStateHovering = 2;
        public const int HoverStateLanding = 3;
        public const int HoverStateCrashing = 4;
        public const int BigHelicopterSeats = 100;

        public static bool HoverAircraftAvailable
        {
            get
            {
                EnsureHoverReflection();
                return hoverOk;
            }
        }

        private static void EnsureHoverReflection()
        {
            if (hoverInit)
            {
                return;
            }
            hoverInit = true;
            try
            {
                Type spawnerType = AccessTools.TypeByName("Vehicles.VehicleSpawner");
                Type vdefType = AccessTools.TypeByName("Vehicles.VehicleDef");
                Type vpawnType = AccessTools.TypeByName("Vehicles.VehiclePawn");
                hoverCompType = AccessTools.TypeByName("VehicleRaid.CompVehicleHover");
                hoverEntryType = AccessTools.TypeByName("VehicleRaidFramework.VRF_NaturalRaidVehicleEntry");
                Type prepType = AccessTools.TypeByName("VehicleRaidFramework.VRF_VehiclePreparation");
                if (spawnerType == null || vdefType == null || vpawnType == null || hoverCompType == null || hoverEntryType == null || prepType == null)
                {
                    return;
                }
                hoverVpawnType = vpawnType;
                hoverGenMethod = FindStaticMethod(spawnerType, "GenerateVehicle", 2);
                hoverAddMethod = prepType.GetMethod("AddInstanceHover", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[] { vpawnType, hoverEntryType }, null);
                if (hoverAddMethod == null)
                {
                    foreach (MethodInfo m in prepType.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                    {
                        if (m.Name == "AddInstanceHover" && m.GetParameters().Length == 2)
                        {
                            hoverAddMethod = m;
                            break;
                        }
                    }
                }
                foreach (MethodInfo m in hoverCompType.GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (m.Name == "ActivateHoverNPC" && m.GetParameters().Length == 0)
                    {
                        hoverActivateMethod = m;
                    }
                    else if (m.Name == "SetTarget" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(Vector3))
                    {
                        hoverSetTargetMethod = m;
                    }
                    else if (m.Name == "TryExitMapForNPC" && m.GetParameters().Length == 0)
                    {
                        hoverExitMethod = m;
                    }
                }
                foreach (MethodInfo m in vpawnType.GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (m.Name == "TryAddPawn" && m.GetParameters().Length == 2)
                    {
                        hoverAddPawnMethod = m;
                    }
                    else if (m.Name == "DisembarkPawn" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(Pawn))
                    {
                        hoverDisembarkMethod = m;
                    }
                }
                hoverStateField = hoverCompType.GetField("State", BindingFlags.Public | BindingFlags.Instance);
                hoverRealPosField = hoverCompType.GetField("realPos", BindingFlags.Public | BindingFlags.Instance);
                hoverLandingMethod = hoverCompType.GetMethod("StartLanding", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
                hoverTakeoffMethod = hoverCompType.GetMethod("StartTakeoff", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
                hoverEntryHeliModeField = hoverEntryType.GetField("helicopterMode", BindingFlags.Public | BindingFlags.Instance);
                hoverEntryAirTypeField = hoverEntryType.GetField("airVehicleType", BindingFlags.Public | BindingFlags.Instance);
                hoverEntryMoveSpeedField = hoverEntryType.GetField("helicopterMoveSpeed", BindingFlags.Public | BindingFlags.Instance);
                hoverEntrySiegeField = hoverEntryType.GetField("isSiegeDrop", BindingFlags.Public | BindingFlags.Instance);
                hoverOk = hoverGenMethod != null && hoverAddMethod != null && hoverActivateMethod != null
                    && hoverSetTargetMethod != null && hoverExitMethod != null && hoverAddPawnMethod != null
                    && hoverDisembarkMethod != null && hoverStateField != null && hoverRealPosField != null
                    && hoverEntryHeliModeField != null && hoverEntryAirTypeField != null
                    && hoverEntryMoveSpeedField != null && hoverEntrySiegeField != null;
            }
            catch
            {
                hoverOk = false;
            }
        }

        public static object GetHoverComp(Pawn vehicle)
        {
            EnsureHoverReflection();
            if (vehicle == null || !hoverOk || vehicle.AllComps == null)
            {
                return null;
            }
            for (int i = 0; i < vehicle.AllComps.Count; i++)
            {
                ThingComp comp = vehicle.AllComps[i];
                if (comp != null && hoverCompType.IsInstanceOfType(comp))
                {
                    return comp;
                }
            }
            return null;
        }

        /// <summary>
        /// Creates an unspawned VehiclePawn for the given VVE air def, attaches VRF's CompVehicleHover
        /// (configured through VRF_VehiclePreparation.AddInstanceHover) and refuels it.
        /// </summary>
        public static Pawn CreateHoverAircraft(ThingDef vdef, Faction faction, Map map, bool airplane, float moveSpeed)
        {
            if (vdef == null || faction == null || map == null || !HoverAircraftAvailable)
            {
                return null;
            }
            EnsureBigHelicopterCapacity(vdef);
            Pawn vehicle = null;
            try
            {
                object veh = hoverGenMethod.Invoke(null, new object[] { vdef, faction });
                vehicle = veh as Pawn;
                if (vehicle == null)
                {
                    return null;
                }
                object entry = Activator.CreateInstance(hoverEntryType);
                hoverEntryHeliModeField.SetValue(entry, true);
                hoverEntryAirTypeField.SetValue(entry, airplane ? "Airplane" : "Helicopter");
                hoverEntryMoveSpeedField.SetValue(entry, Mathf.Max(4f, moveSpeed));
                hoverEntrySiegeField.SetValue(entry, false);
                hoverAddMethod.Invoke(null, new object[] { veh, entry });
                if (GetHoverComp(vehicle) == null)
                {
                    DiscardUnspawnedAircraft(vehicle);
                    return null;
                }
                RefuelVehicle(vehicle);
                return vehicle;
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Hover aircraft creation failed: " + (ex.InnerException ?? ex).Message, 0x4B484352);
                DiscardUnspawnedAircraft(vehicle);
                return null;
            }
        }

        public static void DiscardUnspawnedAircraft(Pawn vehicle)
        {
            if (vehicle == null)
            {
                return;
            }
            try
            {
                if (vehicle.Spawned && vehicle.Map != null)
                {
                    vehicle.DeSpawn(DestroyMode.Vanish);
                }
            }
            catch
            {
            }
        }

        private static Pawn GenerateCrewPawn(PawnKindDef kind, Faction faction, Map map)
        {
            try
            {
                PawnGenerationRequest request = new PawnGenerationRequest(
                    kind, faction, PawnGenerationContext.NonPlayer, tile: map.Tile,
                    forceGenerateNewPawn: true, mustBeCapableOfViolence: true);
                return PawnGenerator.GeneratePawn(request);
            }
            catch
            {
                return null;
            }
        }

        private static int CountOwnerItems(object owner)
        {
            if (owner == null)
            {
                return 0;
            }
            ICollection col = owner as ICollection;
            if (col != null)
            {
                return col.Count;
            }
            IEnumerable en = owner as IEnumerable;
            if (en == null)
            {
                return 0;
            }
            int n = 0;
            foreach (object o in en)
            {
                if (o != null)
                {
                    n++;
                }
            }
            return n;
        }

        /// <summary>
        /// Generates and seats crew into a pre-spawn VehiclePawn. Movement handlers (pilots) are always
        /// filled completely (RoleFulfilled requires all movement slots); remaining handlers take up to
        /// maxPassengers generated troops.
        /// </summary>
        public static void FillHoverAircraftCrew(Pawn vehicle, Faction faction, Map map, string kindName, int maxPassengers, List<Pawn> pilots, List<Pawn> passengers)
        {
            if (vehicle == null || faction == null || map == null || !HoverAircraftAvailable)
            {
                return;
            }
            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(string.IsNullOrEmpty(kindName) ? "KN_Legionary" : kindName);
            if (kind == null)
            {
                kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("KN_Legionary");
            }
            if (kind == null)
            {
                return;
            }
            IEnumerable handlers = GetMemberValue(vehicle, "Handlers") as IEnumerable;
            if (handlers == null)
            {
                return;
            }
            try
            {
                foreach (object handler in handlers)
                {
                    if (handler == null)
                    {
                        continue;
                    }
                    object role = GetMemberValue(handler, "role");
                    if (role == null)
                    {
                        continue;
                    }
                    int slots = 0;
                    try
                    {
                        object slotsObj = GetMemberValue(role, "Slots");
                        if (slotsObj != null)
                        {
                            slots = Convert.ToInt32(slotsObj);
                        }
                    }
                    catch
                    {
                        slots = 0;
                    }
                    if (slots <= 0)
                    {
                        continue;
                    }
                    int handling = 0;
                    try
                    {
                        object hObj = GetMemberValue(role, "HandlingTypes");
                        if (hObj != null)
                        {
                            handling = Convert.ToInt32(hObj);
                        }
                    }
                    catch
                    {
                        handling = 0;
                    }
                    bool isMovement = (handling & 1) != 0;
                    int current = CountOwnerItems(GetMemberValue(handler, "thingOwner"));
                    for (int slot = current; slot < slots; slot++)
                    {
                        if (!isMovement && passengers != null && passengers.Count >= maxPassengers)
                        {
                            break;
                        }
                        for (int attempt = 0; attempt < 3; attempt++)
                        {
                            Pawn p = GenerateCrewPawn(kind, faction, map);
                            if (p == null)
                            {
                                continue;
                            }
                            bool added = false;
                            try
                            {
                                object res = hoverAddPawnMethod.Invoke(vehicle, new object[] { p, handler });
                                added = res is bool && (bool)res;
                            }
                            catch
                            {
                                added = false;
                            }
                            if (added)
                            {
                                if (isMovement)
                                {
                                    pilots?.Add(p);
                                }
                                else
                                {
                                    passengers?.Add(p);
                                }
                                break;
                            }
                            if (!p.Spawned && p.holdingOwner == null)
                            {
                                Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.Discard);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Hover aircraft crew fill failed: " + (ex.InnerException ?? ex).Message, 0x4B484346);
            }
        }

        public static bool ActivateHoverAircraft(Pawn vehicle)
        {
            EnsureHoverReflection();
            if (vehicle == null || !hoverOk)
            {
                return false;
            }
            try
            {
                object comp = GetHoverComp(vehicle);
                if (comp == null)
                {
                    return false;
                }
                hoverActivateMethod.Invoke(comp, null);
                return true;
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Hover aircraft activation failed: " + (ex.InnerException ?? ex).Message, 0x4B484341);
                return false;
            }
        }

        public static bool SetHoverAircraftTarget(Pawn vehicle, Vector3 worldPos)
        {
            EnsureHoverReflection();
            if (vehicle == null || !hoverOk)
            {
                return false;
            }
            try
            {
                object comp = GetHoverComp(vehicle);
                if (comp == null)
                {
                    return false;
                }
                hoverSetTargetMethod.Invoke(comp, new object[] { worldPos });
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool OrderHoverAircraftExit(Pawn vehicle)
        {
            EnsureHoverReflection();
            if (vehicle == null || !hoverOk)
            {
                return false;
            }
            try
            {
                object comp = GetHoverComp(vehicle);
                if (comp == null)
                {
                    return false;
                }
                object res = hoverExitMethod.Invoke(comp, null);
                return res is bool && (bool)res;
            }
            catch
            {
                return false;
            }
        }

        public static Vector3 GetHoverAircraftRealPos(Pawn vehicle)
        {
            EnsureHoverReflection();
            try
            {
                if (vehicle != null && hoverOk)
                {
                    object comp = GetHoverComp(vehicle);
                    if (comp != null && hoverRealPosField != null)
                    {
                        object val = hoverRealPosField.GetValue(comp);
                        if (val is Vector2 v)
                        {
                            return new Vector3(v.x, 0f, v.y);
                        }
                    }
                }
                if (vehicle != null)
                {
                    return vehicle.Position.ToVector3Shifted();
                }
            }
            catch
            {
            }
            return Vector3.zero;
        }

        public static List<Pawn> GetHoverAircraftAboard(Pawn vehicle)
        {
            List<Pawn> list = new List<Pawn>();
            if (vehicle == null)
            {
                return list;
            }
            try
            {
                PropertyInfo prop = vehicle.GetType().GetProperty("AllPawnsAboard", BindingFlags.Public | BindingFlags.Instance);
                IEnumerable aboard = prop != null ? prop.GetValue(vehicle, null) as IEnumerable : null;
                if (aboard != null)
                {
                    foreach (object o in aboard)
                    {
                        Pawn p = o as Pawn;
                        if (p != null)
                        {
                            list.Add(p);
                        }
                    }
                }
            }
            catch
            {
            }
            return list;
        }

        public static bool DisembarkVehiclePawn(Pawn vehicle, Pawn pawn)
        {
            EnsureHoverReflection();
            if (vehicle == null || pawn == null || !hoverOk || hoverDisembarkMethod == null)
            {
                return false;
            }
            try
            {
                hoverDisembarkMethod.Invoke(vehicle, new object[] { pawn });
                return pawn.Spawned;
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Aircraft disembark failed: " + (ex.InnerException ?? ex).Message, 0x4B484444);
                return false;
            }
        }

        // ---------------------------------------------------------------- big helicopters / evacuation

        public static bool IsBigHelicopter(string defName)
        {
            return !string.IsNullOrEmpty(defName) && bigHelicopterDefs.Contains(defName);
        }

        private static int RoleSlots(object role)
        {
            try
            {
                object v = GetMemberValue(role, "Slots");
                if (v == null)
                {
                    v = GetMemberValue(role, "slots");
                }
                return v != null ? Convert.ToInt32(v) : 0;
            }
            catch
            {
                return 0;
            }
        }

        private static int RoleHandling(object role)
        {
            try
            {
                object v = GetMemberValue(role, "HandlingTypes");
                if (v == null)
                {
                    v = GetMemberValue(role, "handlingTypes");
                }
                return v != null ? Convert.ToInt32(v) : 0;
            }
            catch
            {
                return 0;
            }
        }

        private static bool SetMemberValue(object obj, string name, object value)
        {
            if (obj == null)
            {
                return false;
            }
            try
            {
                Type t = obj.GetType();
                FieldInfo f = t.GetField(name, BindingFlags.Public | BindingFlags.Instance);
                if (f != null)
                {
                    f.SetValue(obj, value);
                    return true;
                }
                PropertyInfo p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
                if (p != null && p.CanWrite)
                {
                    p.SetValue(obj, value, null);
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        private static void ConfigurePassengerRole(object role, int slots)
        {
            if (role == null)
            {
                return;
            }
            SetMemberValue(role, "slots", slots);
            SetMemberValue(role, "slotsToOperate", 0);
            try
            {
                FieldInfo hf = role.GetType().GetField("handlingTypes", BindingFlags.Public | BindingFlags.Instance);
                if (hf != null)
                {
                    hf.SetValue(role, Enum.ToObject(hf.FieldType, 0));
                }
            }
            catch
            {
            }
        }

        private static object FindPassengerTemplateRole()
        {
            string[] donors = { "VVE_Louie", "VVE_Mosquito", "JAHV_Avenger", "VVE_Cherokee" };
            for (int d = 0; d < donors.Length; d++)
            {
                ThingDef donor = DefDatabase<ThingDef>.GetNamedSilentFail(donors[d]);
                if (donor == null)
                {
                    continue;
                }
                object props = GetMemberValue(donor, "properties");
                IList roles = props != null ? GetMemberValue(props, "roles") as IList : null;
                if (roles == null || roles.Count == 0)
                {
                    continue;
                }
                for (int i = 0; i < roles.Count; i++)
                {
                    object role = roles[i];
                    if (role == null)
                    {
                        continue;
                    }
                    string key = GetMemberValue(role, "key") as string;
                    if (key == "passenger" || ((RoleHandling(role) & 1) == 0 && RoleSlots(role) > 0))
                    {
                        return role;
                    }
                }
            }
            return null;
        }

        /// <summary>Refits large transport helicopters (Louie, Cherokee, Avenger) so their combined
        /// pilot + passenger capacity is 100 seats. The VehicleDef role list is adjusted once before
        /// the first vehicle of that type is generated.</summary>
        public static void EnsureBigHelicopterCapacity(ThingDef vdef)
        {
            if (vdef == null || !IsBigHelicopter(vdef.defName) || capacityAdjustedDefs.Contains(vdef.defName))
            {
                return;
            }
            try
            {
                object props = GetMemberValue(vdef, "properties");
                IList roles = props != null ? GetMemberValue(props, "roles") as IList : null;
                if (roles == null)
                {
                    return;
                }
                int pilotSeats = 0;
                for (int i = 0; i < roles.Count; i++)
                {
                    object role = roles[i];
                    if (role != null && (RoleHandling(role) & 1) != 0)
                    {
                        pilotSeats += RoleSlots(role);
                    }
                }
                int passengerSeats = Math.Max(1, BigHelicopterSeats - pilotSeats);
                int passengerRoles = 0;
                for (int i = 0; i < roles.Count; i++)
                {
                    object role = roles[i];
                    if (role == null || (RoleHandling(role) & 1) != 0)
                    {
                        continue;
                    }
                    ConfigurePassengerRole(role, passengerRoles == 0 ? passengerSeats : 0);
                    passengerRoles++;
                }
                if (passengerRoles == 0)
                {
                    object template = FindPassengerTemplateRole();
                    Type roleType = template != null ? template.GetType() : AccessTools.TypeByName("Vehicles.VehicleRole");
                    if (roleType == null)
                    {
                        return;
                    }
                    object newRole = null;
                    if (template != null)
                    {
                        ConstructorInfo copyCtor = roleType.GetConstructor(new Type[] { roleType });
                        if (copyCtor != null)
                        {
                            newRole = copyCtor.Invoke(new object[] { template });
                        }
                    }
                    if (newRole == null)
                    {
                        newRole = Activator.CreateInstance(roleType);
                    }
                    // Fresh hitbox: never share (and re-initialise) the donor role's hitbox instance,
                    // but copy its cell layout so the cloned passenger role stays valid for the vehicle.
                    try
                    {
                        FieldInfo hf = roleType.GetField("hitbox", BindingFlags.Public | BindingFlags.Instance);
                        if (hf != null)
                        {
                            object hb = Activator.CreateInstance(hf.FieldType);
                            if (hb != null)
                            {
                                object templateHitbox = template != null ? hf.GetValue(template) : null;
                                if (templateHitbox != null && ReferenceEquals(templateHitbox, hb) == false)
                                {
                                    FieldInfo cellsField = hf.FieldType.GetField("cells", BindingFlags.Public | BindingFlags.Instance);
                                    if (cellsField != null)
                                    {
                                        IList src = cellsField.GetValue(templateHitbox) as IList;
                                        IList dst = cellsField.GetValue(hb) as IList;
                                        if (src != null && dst != null)
                                        {
                                            for (int c = 0; c < src.Count; c++)
                                            {
                                                dst.Add(src[c]);
                                            }
                                        }
                                    }
                                }
                                hf.SetValue(newRole, hb);
                            }
                        }
                    }
                    catch
                    {
                    }
                    SetMemberValue(newRole, "key", "passenger");
                    SetMemberValue(newRole, "label", "passenger");
                    SetMemberValue(newRole, "turretIds", null);
                    ConfigurePassengerRole(newRole, passengerSeats);
                    roles.Add(newRole);
                }
                capacityAdjustedDefs.Add(vdef.defName);
                Log.Message("[Kenoses] Big helicopter " + vdef.defName + " refitted: " + pilotSeats + " pilots + " + passengerSeats + " passenger seats.");
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Big helicopter capacity patch failed for " + vdef.defName + ": " + (ex.InnerException ?? ex).Message, 0x4B484341);
            }
        }

        public static int GetHoverAircraftState(Pawn vehicle)
        {
            EnsureHoverReflection();
            if (vehicle == null || !hoverOk)
            {
                return -1;
            }
            try
            {
                object comp = GetHoverComp(vehicle);
                if (comp == null || hoverStateField == null)
                {
                    return -1;
                }
                object val = hoverStateField.GetValue(comp);
                return val != null ? Convert.ToInt32(val) : -1;
            }
            catch
            {
                return -1;
            }
        }

        /// <summary>Starts the hover landing procedure. Returns true only if the landing began
        /// (the vehicle is now in the Landing state); unsafe landing spots are rejected by VRF.</summary>
        public static bool StartHoverAircraftLanding(Pawn vehicle)
        {
            EnsureHoverReflection();
            if (vehicle == null || !hoverOk || hoverLandingMethod == null)
            {
                return false;
            }
            try
            {
                object comp = GetHoverComp(vehicle);
                if (comp == null)
                {
                    return false;
                }
                hoverLandingMethod.Invoke(comp, null);
                return GetHoverAircraftState(vehicle) == HoverStateLanding;
            }
            catch
            {
                return false;
            }
        }

        public static bool StartHoverAircraftTakeoff(Pawn vehicle)
        {
            EnsureHoverReflection();
            if (vehicle == null || !hoverOk || hoverTakeoffMethod == null)
            {
                return false;
            }
            try
            {
                object comp = GetHoverComp(vehicle);
                if (comp == null)
                {
                    return false;
                }
                hoverTakeoffMethod.Invoke(comp, null);
                int st = GetHoverAircraftState(vehicle);
                return st == HoverStateTakingOff || st == HoverStateHovering;
            }
            catch
            {
                return false;
            }
        }

        public static void ParkHoverAircraft(Pawn vehicle)
        {
            if (vehicle != null)
            {
                parkedNpcAircraft.Add(vehicle.thingIDNumber);
            }
        }

        public static void UnparkHoverAircraft(Pawn vehicle)
        {
            if (vehicle != null)
            {
                parkedNpcAircraft.Remove(vehicle.thingIDNumber);
            }
        }

        public static bool IsParkedVehicleId(int thingIdNumber)
        {
            return parkedNpcAircraft.Contains(thingIdNumber);
        }

        public static int GetHoverAircraftSeatCount(Pawn vehicle)
        {
            if (vehicle == null)
            {
                return 0;
            }
            int total = 0;
            try
            {
                IEnumerable handlers = GetMemberValue(vehicle, "Handlers") as IEnumerable;
                if (handlers == null)
                {
                    return 0;
                }
                foreach (object handler in handlers)
                {
                    if (handler == null)
                    {
                        continue;
                    }
                    object role = GetMemberValue(handler, "role");
                    total += RoleSlots(role);
                }
            }
            catch
            {
            }
            return total;
        }

        /// <summary>Seats a spawned pawn into the first free non-pilot (passenger) handler.</summary>
        public static bool TryBoardPawn(Pawn vehicle, Pawn pawn)
        {
            EnsureHoverReflection();
            if (vehicle == null || pawn == null || !hoverOk)
            {
                return false;
            }
            try
            {
                IEnumerable handlers = GetMemberValue(vehicle, "Handlers") as IEnumerable;
                if (handlers == null)
                {
                    return false;
                }
                foreach (object handler in handlers)
                {
                    if (handler == null)
                    {
                        continue;
                    }
                    object role = GetMemberValue(handler, "role");
                    if (role == null || (RoleHandling(role) & 1) != 0)
                    {
                        continue;
                    }
                    int slots = RoleSlots(role);
                    int current = CountOwnerItems(GetMemberValue(handler, "thingOwner"));
                    if (slots <= 0 || current >= slots)
                    {
                        continue;
                    }
                    bool added = false;
                    try
                    {
                        object res = hoverAddPawnMethod.Invoke(vehicle, new object[] { pawn, handler });
                        added = res is bool && (bool)res;
                    }
                    catch
                    {
                        added = false;
                    }
                    if (added)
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

        /// <summary>Harmony prefix for VRF's Patch_VehicleNPCOnOff.ShouldVehicleBeOn: parked evacuation
        /// helicopters must not auto-take-off every 180 ticks while they wait for soldiers.</summary>
        public static bool Prefix_ShouldVehicleBeOn(object __0, ref bool __result)
        {
            try
            {
                Pawn p = __0 as Pawn;
                if (p != null && parkedNpcAircraft.Contains(p.thingIDNumber))
                {
                    __result = false;
                    return false;
                }
            }
            catch
            {
            }
            return true;
        }

        public static void InstallEvacPatches(Harmony harmony)
        {
            if (harmony == null)
            {
                return;
            }
            try
            {
                Type onOff = AccessTools.TypeByName("VehicleRaidFramework.Patch_VehicleNPCOnOff");
                MethodInfo shouldBeOn = onOff != null ? onOff.GetMethod("ShouldVehicleBeOn", BindingFlags.Public | BindingFlags.Static) : null;
                if (shouldBeOn != null)
                {
                    harmony.Patch(shouldBeOn, prefix: new HarmonyMethod(typeof(KenosesReflection).GetMethod("Prefix_ShouldVehicleBeOn", BindingFlags.Public | BindingFlags.Static)));
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Evac hover patch failed: " + ex.Message, 0x4B484556);
            }
        }
    }
}
