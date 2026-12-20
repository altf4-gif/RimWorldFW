using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace Kenoses
{
    /// <summary>
    /// Guards that keep Kenoses vehicle raids (Vehicle Raid Framework) from spontaneously aborting:
    /// VRF normally sends every vehicle to VRF_VehicleExitMap as soon as (a) CrewManager.CheckRetreat
    /// sees an "out of ammo" or lone-driver situation, or (b) another friendly raid lord on the map is
    /// leaving (RaidNaturalExit memo, including leftover infantry from previous incidents).
    /// It also keeps VRF from abandoning Kenoses vehicles (which disembarks the crew and leaves the
    /// vehicle standing empty) and from dropping vehicles out of the raid lord when a driver/infantry
    /// check transiently fails.
    /// </summary>
    public static class KenosesVrfPatches
    {
        private static Type transportUtilType;
        private static MethodInfo isTransportMethod;
        private static MethodInfo isArmedTransportMethod;
        private static MethodInfo hasPassengerOnlySlotsMethod;

        /// <summary>Dynamic prefix for VehicleRaidFramework.CrewManager.CheckRetreat(VehiclePawn) (installed in KenosesBootstrap when VRF is loaded).</summary>
        public static bool Prefix_CrewCheckRetreat(object __0)
        {
            try
            {
                Pawn vehicle = __0 as Pawn;
                if (vehicle != null && vehicle.Faction != null && KenosesRaids.IsKenoses(vehicle.Faction))
                {
                    return false;
                }
            }
            catch
            {
            }
            return true;
        }

        /// <summary>Dynamic prefix for VehicleRaidFramework.CrewManager.CheckAbandonment(VehiclePawn).</summary>
        public static bool Prefix_CrewCheckAbandonment(object __0)
        {
            try
            {
                Pawn vehicle = __0 as Pawn;
                if (vehicle != null && vehicle.Faction != null && KenosesRaids.IsKenoses(vehicle.Faction))
                {
                    return false;
                }
            }
            catch
            {
            }
            return true;
        }

        /// <summary>
        /// Dynamic prefix for VehicleRaidFramework.LordToil_VehicleSearchAndDestroy.UpdateAllDuties().
        /// Reimplements the duty assignment for Kenoses vehicle lords without the 300-tick
        /// "no operational driver / no friendly infantry nearby" removal, which made our freshly
        /// spawned vehicles lose their lord, get Wait_Combat and then idle (JobGiver_AwaitOrders).
        /// </summary>
        public static bool Prefix_VehicleSearchAndDestroyDuties(object __instance)
        {
            try
            {
                LordToil toil = __instance as LordToil;
                if (toil == null || toil.lord == null)
                {
                    return true;
                }
                Lord lord = toil.lord;
                object job = lord.LordJob;
                if (job == null || job.GetType().FullName != "VehicleRaidFramework.LordJob_VehicleRaid")
                {
                    return true;
                }
                if (lord.faction == null || !KenosesRaids.IsKenoses(lord.faction))
                {
                    return true;
                }
                SetUpdatingDuties(job, true);
                try
                {
                    AssignKenosesDuties(lord);
                }
                finally
                {
                    SetUpdatingDuties(job, false);
                }
                return false;
            }
            catch
            {
                return true;
            }
        }

        private static FieldInfo updatingDutiesField;

        private static void SetUpdatingDuties(object lordJob, bool value)
        {
            try
            {
                if (updatingDutiesField == null && lordJob != null)
                {
                    updatingDutiesField = AccessTools.Field(lordJob.GetType(), "updatingDuties");
                }
                if (updatingDutiesField != null)
                {
                    updatingDutiesField.SetValue(lordJob, value);
                }
            }
            catch
            {
            }
        }

        private static bool IsTransport(object vehicle)
        {
            try
            {
                if (isTransportMethod != null && transportUtilType != null)
                {
                    object res = isTransportMethod.Invoke(null, new object[] { vehicle });
                    if (res is bool && (bool)res)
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

        private static bool HasPassengerOnlySlots(object vehicle)
        {
            try
            {
                object res = hasPassengerOnlySlotsMethod != null ? hasPassengerOnlySlotsMethod.Invoke(null, new object[] { vehicle }) : null;
                if (res is bool && (bool)res)
                {
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        private static bool IsArmedTransport(object vehicle)
        {
            try
            {
                if (isArmedTransportMethod != null && transportUtilType != null)
                {
                    object res = isArmedTransportMethod.Invoke(null, new object[] { vehicle });
                    if (res is bool && (bool)res)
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

        private static void AssignKenosesDuties(Lord lord)
        {
            DutyDef sad = DefDatabase<DutyDef>.GetNamedSilentFail("VRF_VehicleSearchAndDestroy");
            DutyDef transportDuty = DefDatabase<DutyDef>.GetNamedSilentFail("VRF_VehicleTransport");
            DutyDef armedTransportDuty = DefDatabase<DutyDef>.GetNamedSilentFail("VRF_VehicleArmedTransport");
            DutyDef infantryAssault = DefDatabase<DutyDef>.GetNamedSilentFail("VRF_InfantryAssault");
            DutyDef infantryAssaultTransport = DefDatabase<DutyDef>.GetNamedSilentFail("VRF_InfantryAssault_Transport");
            if (sad == null && transportDuty == null && armedTransportDuty == null)
            {
                return;
            }
            List<Pawn> snapshot = new List<Pawn>(lord.ownedPawns);
            bool hasTransport = false;
            for (int i = 0; i < snapshot.Count; i++)
            {
                Pawn p = snapshot[i];
                if (p != null && KenosesVehiclePools.IsVehiclePawn(p) && !p.Dead && !p.Destroyed)
                {
                    bool transport = IsTransport(p);
                    bool armedTransport = IsArmedTransport(p);
                    if ((transport || armedTransport) && HasPassengerOnlySlots(p))
                    {
                        hasTransport = true;
                        break;
                    }
                }
            }
            List<Pawn> dead = null;
            for (int i = 0; i < snapshot.Count; i++)
            {
                Pawn p = snapshot[i];
                if (p == null)
                {
                    continue;
                }
                if (p.Dead || p.Destroyed)
                {
                    if (dead == null)
                    {
                        dead = new List<Pawn>();
                    }
                    dead.Add(p);
                    continue;
                }
                if (p.mindState == null)
                {
                    continue;
                }
                if (KenosesVehiclePools.IsVehiclePawn(p))
                {
                    DutyDef want;
                    bool transport = IsTransport(p);
                    bool armedTransport = IsArmedTransport(p);
                    if (transport)
                    {
                        want = transportDuty ?? armedTransportDuty ?? sad;
                    }
                    else if (armedTransport)
                    {
                        want = armedTransportDuty ?? sad;
                    }
                    else
                    {
                        want = sad ?? armedTransportDuty ?? transportDuty;
                    }
                    if (want != null && p.mindState.duty?.def != want)
                    {
                        p.mindState.duty = new PawnDuty(want);
                    }
                }
                else
                {
                    DutyDef want = hasTransport ? (infantryAssaultTransport ?? infantryAssault) : infantryAssault;
                    if (want != null && p.mindState.duty?.def != want && p.mindState.duty?.def != DutyDefOf.Defend)
                    {
                        p.mindState.duty = new PawnDuty(want);
                    }
                }
            }
            if (dead != null)
            {
                for (int i = 0; i < dead.Count; i++)
                {
                    Pawn p = dead[i];
                    try
                    {
                        p.mindState.duty = null;
                        lord.RemovePawn(p);
                    }
                    catch
                    {
                    }
                }
            }
        }

        /// <summary>
        /// Dynamic fallback for Vehicles.Ext_Vehicles.SpawnPawnNearVehicle(VehiclePawn, Pawn):
        /// VRF/Vehicles NREs when a passenger is ejected (mental break, abandonment) from a vehicle
        /// that is not safely on a map. We spawn the pawn on a valid nearby cell instead.
        /// </summary>
        public static bool Prefix_SpawnPawnNearVehicle(object __0, object __1)
        {
            Pawn vehicle = __0 as Pawn;
            Pawn pawn = __1 as Pawn;
            if (vehicle == null || pawn == null)
            {
                return false;
            }
            try
            {
                if (pawn.Spawned)
                {
                    return false;
                }
                Map map = vehicle.MapHeld ?? vehicle.Map;
                if (vehicle.Spawned && map != null && vehicle.PositionHeld.IsValid && vehicle.PositionHeld.InBounds(map))
                {
                    CellRect rect = GenAdj.OccupiedRect(vehicle).ExpandedBy(1);
                    if (rect.InBounds(map))
                    {
                        return true;
                    }
                }
                if (map != null)
                {
                    IntVec3 anchor = vehicle.PositionHeld.IsValid && vehicle.PositionHeld.InBounds(map) ? vehicle.PositionHeld : map.Center;
                    IntVec3 cell = anchor;
                    if (!cell.Standable(map) || cell.Fogged(map))
                    {
                        IntVec3 found;
                        if (CellFinder.TryRandomClosewalkCellNear(anchor, map, 12, out found, c => c.InBounds(map) && c.Standable(map) && !c.Fogged(map)))
                        {
                            cell = found;
                        }
                        else
                        {
                            cell = CellFinder.RandomCell(map);
                        }
                    }
                    GenSpawn.Spawn(pawn, cell, map, WipeMode.Vanish);
                }
            }
            catch
            {
            }
            return false;
        }

        /// <summary>Install VRF-specific dynamic prefixes. Safe no-op when VRF is absent.</summary>
        public static void Install(Harmony harmony)
        {
            try
            {
                Type crewManager = AccessTools.TypeByName("VehicleRaidFramework.CrewManager");
                if (crewManager != null)
                {
                    MethodInfo checkRetreat = FindStatic(crewManager, "CheckRetreat", 1);
                    if (checkRetreat != null)
                    {
                        harmony.Patch(checkRetreat, prefix: new HarmonyMethod(typeof(KenosesVrfPatches).GetMethod(nameof(Prefix_CrewCheckRetreat), BindingFlags.Public | BindingFlags.Static)));
                        Log.Message("[Kenoses] VRF crew retreat guard installed.");
                    }
                    MethodInfo checkAbandonment = FindStatic(crewManager, "CheckAbandonment", 1);
                    if (checkAbandonment != null)
                    {
                        harmony.Patch(checkAbandonment, prefix: new HarmonyMethod(typeof(KenosesVrfPatches).GetMethod(nameof(Prefix_CrewCheckAbandonment), BindingFlags.Public | BindingFlags.Static)));
                        Log.Message("[Kenoses] VRF vehicle abandonment guard installed.");
                    }
                }
                Type sadToil = AccessTools.TypeByName("VehicleRaidFramework.LordToil_VehicleSearchAndDestroy");
                if (sadToil != null)
                {
                    MethodInfo update = sadToil.GetMethod("UpdateAllDuties", BindingFlags.Public | BindingFlags.Instance);
                    if (update != null)
                    {
                        harmony.Patch(update, prefix: new HarmonyMethod(typeof(KenosesVrfPatches).GetMethod(nameof(Prefix_VehicleSearchAndDestroyDuties), BindingFlags.Public | BindingFlags.Static)));
                        Log.Message("[Kenoses] VRF lord duty guard installed.");
                    }
                }
                transportUtilType = AccessTools.TypeByName("VehicleRaidFramework.VRF_TransportUtil");
                if (transportUtilType != null)
                {
                    isTransportMethod = FindStatic(transportUtilType, "IsTransportVehicle", 1);
                    isArmedTransportMethod = FindStatic(transportUtilType, "IsArmedTransportVehicle", 1);
                    hasPassengerOnlySlotsMethod = FindStatic(transportUtilType, "HasPassengerOnlySlots", 1);
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[Kenoses] VRF crew retreat guard skipped: " + ex.Message);
            }
            try
            {
                Type extVehicles = AccessTools.TypeByName("Vehicles.Ext_Vehicles");
                MethodInfo spawnNear = extVehicles != null ? FindStatic(extVehicles, "SpawnPawnNearVehicle", 2) : null;
                if (spawnNear != null)
                {
                    harmony.Patch(spawnNear, prefix: new HarmonyMethod(typeof(KenosesVrfPatches).GetMethod(nameof(Prefix_SpawnPawnNearVehicle), BindingFlags.Public | BindingFlags.Static)));
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[Kenoses] SpawnPawnNearVehicle guard skipped: " + ex.Message);
            }
        }

        /// <summary>Minimum in-game time (ticks since the lord was first seen) before a Kenoses
        /// VRF raid may enter the retreat toil or obey a RaidNaturalExit memo. Prevents freshly
        /// spawned raids from turning around because of leftover allied lords, while letting the
        /// normal retreat (infantry boarding transports, vehicles driving off-map) run afterwards.</summary>
        public const int MinTicksBeforeExit = 2000;

        private sealed class LordFirstSeen
        {
            public int tick;
        }

        private static readonly ConditionalWeakTable<Lord, LordFirstSeen> lordFirstSeen = new ConditionalWeakTable<Lord, LordFirstSeen>();

        public static int LordAgeTicks(Lord lord)
        {
            if (lord == null)
            {
                return int.MaxValue;
            }
            int now = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            if (now <= 0)
            {
                return int.MaxValue;
            }
            LordFirstSeen box = lordFirstSeen.GetValue(lord, l => new LordFirstSeen { tick = now });
            if (box.tick <= 0 || now < box.tick)
            {
                box.tick = now;
                return 0;
            }
            return now - box.tick;
        }

        private static MethodInfo FindStatic(Type type, string name, int paramCount)
        {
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
    }

    /// <summary>
    /// Suppress VRF's "RaidNaturalExit" memo for Kenoses vehicle lords: VRF sends it when any other
    /// non-vehicle raid lord of the same faction (e.g. leftover retreating infantry) is leaving the map,
    /// which made freshly spawned armoured raids turn around immediately.
    /// </summary>
    [HarmonyPatch(typeof(Lord), "ReceiveMemo")]
    public static class Patch_KenosesVehicleLordMemo
    {
        public static bool Prefix(Lord __instance, string memo)
        {
            if (memo != "RaidNaturalExit" || __instance == null)
            {
                return true;
            }
            try
            {
                LordJob job = __instance.LordJob;
                if (job == null || job.GetType().FullName != "VehicleRaidFramework.LordJob_VehicleRaid")
                {
                    return true;
                }
                if (__instance.faction != null && KenosesRaids.IsKenoses(__instance.faction))
                {
                    // Only the first hour of the raid is protected from leftover-lord memos;
                    // after that the memo is allowed so the raid can properly retreat.
                    if (!KenosesRaidGoals.IsVrfExitAllowed(__instance, KenosesVrfPatches.MinTicksBeforeExit))
                    {
                        return false;
                    }
                }
            }
            catch
            {
            }
            return true;
        }
    }

    /// <summary>
    /// Gate the transition of Kenoses VRF vehicle lords into LordToil_VehicleExitMap: the first
    /// MinTicksBeforeExit ticks are blocked (no accidental early bail-out), afterwards the VRF
    /// retreat toil runs normally: infantry get VRF_InfantryExit (board transport, else walk off
    /// the map), vehicles get VRF_VehicleExitMap / ExitMap and leave the map.
    /// </summary>
    [HarmonyPatch(typeof(Lord), nameof(Lord.GotoToil))]
    public static class Patch_KenosesBlockVehicleExitMap
    {
        public static bool Prefix(Lord __instance, LordToil newLordToil)
        {
            if (__instance == null || newLordToil == null)
            {
                return true;
            }
            try
            {
                if (newLordToil.GetType().FullName != "VehicleRaidFramework.LordToil_VehicleExitMap")
                {
                    return true;
                }
                LordJob job = __instance.LordJob;
                if (job == null || job.GetType().FullName != "VehicleRaidFramework.LordJob_VehicleRaid")
                {
                    return true;
                }
                if (__instance.faction != null && KenosesRaids.IsKenoses(__instance.faction))
                {
                    if (!KenosesRaidGoals.IsVrfExitAllowed(__instance, KenosesVrfPatches.MinTicksBeforeExit))
                    {
                        return false;
                    }
                }
            }
            catch
            {
            }
            return true;
        }
    }

    /// <summary>
    /// Guards NoxiousHazeUtility against NREs when noxious haze ticks pawns held inside vehicles
    /// or other containers (invalid cell / map / null room).
    /// </summary>
    [HarmonyPatch(typeof(NoxiousHazeUtility), nameof(NoxiousHazeUtility.IsExposedToNoxiousHaze), new Type[] { typeof(Thing) })]
    public static class Patch_KenosesNoxiousHazeThing
    {
        public static bool Prefix(Thing thing, ref bool __result)
        {
            try
            {
                if (thing == null || !thing.SpawnedOrAnyParentSpawned)
                {
                    __result = false;
                    return false;
                }
                Map map = thing.MapHeld;
                IntVec3 pos = thing.PositionHeld;
                if (map == null || !pos.IsValid || !pos.InBounds(map))
                {
                    __result = false;
                    return false;
                }
            }
            catch
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(NoxiousHazeUtility), nameof(NoxiousHazeUtility.IsExposedToNoxiousHaze), new Type[] { typeof(Thing), typeof(IntVec3), typeof(Map) })]
    public static class Patch_KenosesNoxiousHazeCell
    {
        public static bool Prefix(Thing thing, IntVec3 cell, Map map, ref bool __result)
        {
            try
            {
                if (thing == null || map == null || !cell.IsValid || !cell.InBounds(map))
                {
                    __result = false;
                    return false;
                }
                if (cell.Roofed(map))
                {
                    Room room = cell.GetRoom(map);
                    if (room == null)
                    {
                        __result = false;
                        return false;
                    }
                }
            }
            catch
            {
                __result = false;
                return false;
            }
            return true;
        }
    }
}
