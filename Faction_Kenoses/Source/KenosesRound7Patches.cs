using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Kenoses
{
    /// <summary>
    /// Raid-round-7 robustness guards for vehicle pathing, job/toil bookkeeping and raid colours.
    /// All patches are dynamic (bound by reflection) so the mod still loads when VRF / VVE /
    /// Vehicle Framework are missing or changed.
    /// </summary>
    public static class KenosesRound7Patches
    {
        private const BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        public static void Install(Harmony harmony)
        {
            if (harmony == null)
            {
                return;
            }
            Guard(harmony, "VehiclePath.LastNode", InstallLastNode);
            Guard(harmony, "CompVehicleMovementController.CompTick", InstallMovementController);
            Guard(harmony, "VehiclePathFollower.SetupMoveIntoNextCell", InstallPathFollower);
            Guard(harmony, "JobDriver.ClearToils", InstallClearToils);
            Guard(harmony, "Toil pool", InstallToilPool);
            Guard(harmony, "JobTracker.StartJob", InstallStartJob);
            Guard(harmony, "VehicleRaidUtility.ApplyColorConfig", InstallColorConfig);
        }

        private delegate void Installer(Harmony harmony);

        private static void Guard(Harmony harmony, string label, Installer installer)
        {
            try
            {
                installer(harmony);
            }
            catch (Exception ex)
            {
                Log.Warning("[Kenoses] Guard skipped (" + label + "): " + (ex.InnerException ?? ex).Message);
            }
        }

        // ------------------------------------------------------------------ vehicle path

        private static void InstallLastNode(Harmony harmony)
        {
            Type t = AccessTools.TypeByName("Vehicles.VehiclePath");
            if (t == null)
            {
                return;
            }
            PropertyInfo prop = t.GetProperty("LastNode", AllFlags);
            MethodInfo getter = prop != null ? prop.GetGetMethod(true) : null;
            if (getter == null)
            {
                getter = t.GetMethod("get_LastNode", AllFlags);
            }
            if (getter == null)
            {
                return;
            }
            harmony.Patch(getter, prefix: new HarmonyMethod(typeof(KenosesRound7Patches).GetMethod(nameof(Prefix_VehiclePathLastNode), BindingFlags.Public | BindingFlags.Static)));
        }

        /// <summary>VehiclePath.LastNode returns nodes[0]; an empty / not-found path throws ArgumentOutOfRangeException.</summary>
        public static bool Prefix_VehiclePathLastNode(object __instance, ref IntVec3 __result)
        {
            try
            {
                if (__instance == null)
                {
                    __result = IntVec3.Invalid;
                    return false;
                }
                object nodes = Traverse.Create(__instance).Field("nodes").GetValue<object>();
                IList list = nodes as IList;
                if (list == null || list.Count == 0)
                {
                    __result = IntVec3.Invalid;
                    return false;
                }
            }
            catch
            {
            }
            return true;
        }

        private static void InstallMovementController(Harmony harmony)
        {
            Type t = AccessTools.TypeByName("VanillaVehiclesExpanded.CompVehicleMovementController");
            if (t == null)
            {
                return;
            }
            MethodInfo tick = t.GetMethod("CompTick", AllFlags, null, Type.EmptyTypes, null);
            if (tick == null)
            {
                return;
            }
            harmony.Patch(tick, prefix: new HarmonyMethod(typeof(KenosesRound7Patches).GetMethod(nameof(Prefix_CompVehicleMovementControllerTick), BindingFlags.Public | BindingFlags.Static)));
        }

        /// <summary>VVE's CompTick calls GetPathCost → curPath.LastNode even for an empty "NotFound" path.</summary>
        public static bool Prefix_CompVehicleMovementControllerTick(object __instance)
        {
            try
            {
                if (!HasUsablePath(__instance))
                {
                    return false;
                }
            }
            catch
            {
            }
            return true;
        }

        private static bool HasUsablePath(object movementController)
        {
            object compVehicle = Traverse.Create(movementController).Property("Vehicle").GetValue<object>();
            object vehicle = compVehicle == null ? null : Traverse.Create(compVehicle).Property("Vehicle").GetValue<object>();
            object pather = vehicle == null ? null : Traverse.Create(vehicle).Field("vehiclePather").GetValue<object>();
            if (pather == null)
            {
                return true;
            }
            object curPath = Traverse.Create(pather).Field("curPath").GetValue<object>();
            if (curPath == null)
            {
                return false;
            }
            object found = Traverse.Create(curPath).Property("Found").GetValue<object>();
            if (found is bool && !(bool)found)
            {
                return false;
            }
            object left = Traverse.Create(curPath).Property("NodesLeft").GetValue<object>();
            if (left is int && (int)left <= 0)
            {
                return false;
            }
            object nodes = Traverse.Create(curPath).Field("nodes").GetValue<object>();
            IList list = nodes as IList;
            if (list != null && list.Count == 0)
            {
                return false;
            }
            return true;
        }

        private static void InstallPathFollower(Harmony harmony)
        {
            Type t = AccessTools.TypeByName("Vehicles.VehiclePathFollower");
            if (t == null)
            {
                return;
            }
            MethodInfo setup = t.GetMethod("SetupMoveIntoNextCell", AllFlags, null, Type.EmptyTypes, null);
            if (setup == null)
            {
                return;
            }
            harmony.Patch(setup, prefix: new HarmonyMethod(typeof(KenosesRound7Patches).GetMethod(nameof(Prefix_SetupMoveIntoNextCell), BindingFlags.Public | BindingFlags.Static)));
        }

        /// <summary>Never consume nodes from a finished / empty path: stop the follower cleanly instead of
        /// logging "ran out of path nodes" / "entering X which is impassable" every tick.</summary>
        public static bool Prefix_SetupMoveIntoNextCell(object __instance)
        {
            try
            {
                object curPath = Traverse.Create(__instance).Field("curPath").GetValue<object>();
                bool bad = curPath == null;
                if (!bad)
                {
                    object found = Traverse.Create(curPath).Property("Found").GetValue<object>();
                    object finished = Traverse.Create(curPath).Property("Finished").GetValue<object>();
                    object left = Traverse.Create(curPath).Property("NodesLeft").GetValue<object>();
                    if (found is bool && !(bool)found)
                    {
                        bad = true;
                    }
                    else if (finished is bool && (bool)finished)
                    {
                        bad = true;
                    }
                    else if (left is int && (int)left <= 1)
                    {
                        bad = true;
                    }
                }
                if (!bad && !IsNextNodeDrivable(__instance, curPath))
                {
                    bad = true;
                }
                if (!bad)
                {
                    return true;
                }
                InvokeNoArgs(__instance, "PatherFailed");
                InvokeNoArgs(__instance, "StopDead");
                return false;
            }
            catch
            {
            }
            return true;
        }

        private static Type drivableFastOwner;
        private static MethodInfo drivableFastMethod;

        /// <summary>Round 8: checks the next path node (curPath.Peek(1) = nodes[Current-1]) for
        /// DrivableFast before the stock code consumes it and logs "entering X which is impassable".</summary>
        private static bool IsNextNodeDrivable(object follower, object curPath)
        {
            try
            {
                object currentObj = Traverse.Create(curPath).Property("Current").GetValue<object>();
                if (!(currentObj is int))
                {
                    return true;
                }
                int current = (int)currentObj;
                object nodes = Traverse.Create(curPath).Field("nodes").GetValue<object>();
                IList list = nodes as IList;
                if (list == null || current - 1 < 0 || current - 1 >= list.Count)
                {
                    return true;
                }
                IntVec3 next = (IntVec3)list[current - 1];
                object vehicle = Traverse.Create(follower).Field("vehicle").GetValue<object>();
                if (vehicle == null)
                {
                    return true;
                }
                Type vt = vehicle.GetType();
                if (drivableFastMethod == null || drivableFastOwner != vt)
                {
                    drivableFastOwner = vt;
                    drivableFastMethod = null;
                    try
                    {
                        Type ext = AccessTools.TypeByName("Vehicles.Ext_Vehicles");
                        if (ext != null)
                        {
                            MethodInfo[] methods = ext.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                            for (int i = 0; i < methods.Length; i++)
                            {
                                ParameterInfo[] ps = methods[i].GetParameters();
                                if (methods[i].Name == "DrivableFast" && ps.Length == 2
                                    && ps[0].ParameterType.IsAssignableFrom(vt) && ps[1].ParameterType == typeof(IntVec3))
                                {
                                    drivableFastMethod = methods[i];
                                    break;
                                }
                            }
                        }
                    }
                    catch
                    {
                        drivableFastMethod = null;
                    }
                }
                if (drivableFastMethod == null)
                {
                    return true;
                }
                object ok = drivableFastMethod.Invoke(null, new object[] { vehicle, next });
                return ok is bool && (bool)ok;
            }
            catch
            {
                return true;
            }
        }

        private static void InvokeNoArgs(object target, string methodName)
        {
            try
            {
                MethodInfo m = target.GetType().GetMethod(methodName, AllFlags, null, Type.EmptyTypes, null);
                if (m != null)
                {
                    m.Invoke(target, null);
                }
            }
            catch
            {
            }
        }

        // ------------------------------------------------------------------ jobs / toils

        private static void InstallClearToils(Harmony harmony)
        {
            MethodInfo clear = typeof(JobDriver).GetMethod("ClearToils", AllFlags, null, Type.EmptyTypes, null);
            if (clear == null)
            {
                return;
            }
            harmony.Patch(clear, prefix: new HarmonyMethod(typeof(KenosesRound7Patches).GetMethod(nameof(Prefix_JobDriverClearToils), BindingFlags.Public | BindingFlags.Static)));
        }

        /// <summary>
        /// Stock JobDriver.ClearToils iterates the live toil list while ReturnToPool → Clear → finish
        /// actions can mutate it (InvalidOperationException: Collection was modified). Walk a snapshot.
        /// </summary>
        public static bool Prefix_JobDriverClearToils(JobDriver __instance)
        {
            try
            {
                List<Toil> toils = Traverse.Create(__instance).Field("toils").GetValue<List<Toil>>();
                if (toils == null)
                {
                    return false;
                }
                Toil[] snapshot = toils.ToArray();
                toils.Clear();
                for (int i = 0; i < snapshot.Length; i++)
                {
                    Toil toil = snapshot[i];
                    if (toil == null)
                    {
                        continue;
                    }
                    try
                    {
                        if (!toil.inPool)
                        {
                            toil.ReturnToPool();
                        }
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        private static void InstallToilPool(Harmony harmony)
        {
            Type toilMaker = typeof(ToilMaker);
            MethodInfo makeToil = toilMaker.GetMethod("MakeToil", AllFlags, null, new[] { typeof(string) }, null);
            if (makeToil != null)
            {
                harmony.Patch(makeToil, prefix: new HarmonyMethod(typeof(KenosesRound7Patches).GetMethod(nameof(Prefix_MakeToil), BindingFlags.Public | BindingFlags.Static)));
            }
            MethodInfo returnToPool = toilMaker.GetMethod("ReturnToPool", AllFlags, null, new[] { typeof(Toil) }, null);
            if (returnToPool != null)
            {
                harmony.Patch(returnToPool, prefix: new HarmonyMethod(typeof(KenosesRound7Patches).GetMethod(nameof(Prefix_ReturnToPool), BindingFlags.Public | BindingFlags.Static)));
            }
        }

        private static int nullFromPoolStreak;
        private static int nullFromPoolTick = -1;

        /// <summary>
        /// Replaces ToilMaker.MakeToil: SimplePool&lt;Toil&gt; can yield null (pool polluted by double
        /// returns), which made stock MakeToil throw NullReferenceException in SetupToils. Fall back
        /// to a fresh Toil; never log "Toil was marked as not in pool while coming from pool".
        /// </summary>
        public static bool Prefix_MakeToil(ref Toil __result, string debugName)
        {
            Toil toil = null;
            try
            {
                toil = SimplePool<Toil>.Get();
            }
            catch
            {
                toil = null;
            }
            if (toil == null)
            {
                toil = new Toil();
                int tick = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
                if (tick != nullFromPoolTick)
                {
                    nullFromPoolTick = tick;
                    nullFromPoolStreak = 0;
                }
                nullFromPoolStreak++;
                if (nullFromPoolStreak == 25 || nullFromPoolStreak % 100 == 0)
                {
                    Log.WarningOnce("[Kenoses] Toil pool guard: empty/corrupt pool entries replaced with fresh Toils (" + nullFromPoolStreak + " in tick " + tick + ").", 0x4B543031);
                }
            }
            toil.inPool = false;
            toil.debugName = debugName;
            __result = toil;
            return false;
        }

        /// <summary>Replaces ToilMaker.ReturnToPool: drop null and already-pooled toils silently
        /// (no "Toil was marked as already being in the pool" error spam, no duplicate pool entries).</summary>
        public static bool Prefix_ReturnToPool(Toil toil)
        {
            if (toil == null)
            {
                return false;
            }
            if (toil.inPool)
            {
                return false;
            }
            try
            {
                toil.Clear();
            }
            catch
            {
            }
            try
            {
                if (SimplePool<Toil>.FreeItemsCount < 5000)
                {
                    toil.inPool = true;
                    SimplePool<Toil>.Return(toil);
                }
                else
                {
                    toil.inPool = true;
                }
            }
            catch
            {
            }
            return false;
        }

        private static void InstallStartJob(Harmony harmony)
        {
            MethodInfo startJob = typeof(Pawn_JobTracker).GetMethod("StartJob", AllFlags);
            if (startJob == null)
            {
                return;
            }
            harmony.Patch(startJob, prefix: new HarmonyMethod(typeof(KenosesRound7Patches).GetMethod(nameof(Prefix_JobTrackerStartJob), BindingFlags.Public | BindingFlags.Static)));
        }

        private static readonly FieldInfo jobsGivenField = typeof(Pawn_JobTracker).GetField("jobsGivenThisTick", AllFlags);
        private static readonly FieldInfo lastJobFrameField = typeof(Pawn_JobTracker).GetField("lastJobGivenAtFrame", AllFlags);

        private static readonly Dictionary<int, int> thrashLockUntil = new Dictionary<int, int>();

        /// <summary>
        /// Vehicles (VRF transport move / exit job givers) can thrash job givers in a single tick
        /// ("started 10 jobs in one tick"). At the 9th job of the tick the guard blocks the new job,
        /// puts the pawn on a short Wait_Combat and locks it from new jobs for a moment, so the
        /// pawn/vehicle stabilises and the stock error recovery never fires.
        /// </summary>
        public static bool Prefix_JobTrackerStartJob(Pawn_JobTracker __instance, Job newJob, bool addToJobsThisTick, bool fromQueue)
        {
            if (__instance == null || jobsGivenField == null || lastJobFrameField == null)
            {
                return true;
            }
            try
            {
                if (!addToJobsThisTick || fromQueue)
                {
                    return true;
                }
                Pawn pawn = Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();
                int pawnId = pawn != null ? pawn.thingIDNumber : 0;
                int tick = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
                bool isWait = newJob != null && newJob.def != null
                    && (newJob.def == JobDefOf.Wait || newJob.def == JobDefOf.Wait_Combat);
                int lockUntil;
                if (pawn != null && thrashLockUntil.TryGetValue(pawnId, out lockUntil))
                {
                    if (tick < lockUntil && !isWait)
                    {
                        return false;
                    }
                    if (tick >= lockUntil)
                    {
                        thrashLockUntil.Remove(pawnId);
                    }
                }
                int given = (int)jobsGivenField.GetValue(__instance);
                if (given >= 8)
                {
                    jobsGivenField.SetValue(__instance, 0);
                    if (isWait)
                    {
                        return true;
                    }
                    if (thrashLockUntil.Count > 512)
                    {
                        thrashLockUntil.Clear();
                    }
                    if (pawn != null)
                    {
                        thrashLockUntil[pawnId] = tick + 300;
                        try
                        {
                            __instance.StartJob(JobMaker.MakeJob(JobDefOf.Wait_Combat, 300), JobCondition.InterruptForced, addToJobsThisTick: false);
                        }
                        catch
                        {
                        }
                        Log.WarningOnce("[Kenoses] Job thrash guard: " + pawn.ToStringSafe() + " started jobs too fast in one tick; switched to Wait_Combat for 300 ticks", 0x4B543033);
                    }
                    return false;
                }
            }
            catch
            {
            }
            return true;
        }

        // ------------------------------------------------------------------ colour

        private static void InstallColorConfig(Harmony harmony)
        {
            Type t = AccessTools.TypeByName("VehicleRaidFramework.VehicleRaidUtility");
            if (t == null)
            {
                return;
            }
            MethodInfo apply = null;
            MethodInfo[] methods = t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            for (int i = 0; i < methods.Length; i++)
            {
                if (methods[i].Name == "ApplyColorConfig" && methods[i].GetParameters().Length == 3)
                {
                    apply = methods[i];
                    break;
                }
            }
            if (apply == null)
            {
                return;
            }
            harmony.Patch(apply, postfix: new HarmonyMethod(typeof(KenosesRound7Patches).GetMethod(nameof(Postfix_ApplyColorConfig), BindingFlags.Public | BindingFlags.Static)));
            Log.Message("[Kenoses] VRF colour guard installed.");
        }

        /// <summary>VRF paints every raid vehicle with its faction color config; repaint Kenoses
        /// machines with the per-def colour (dark military tones, white snow/van, beige base cars).</summary>
        public static void Postfix_ApplyColorConfig(object __0, object __2)
        {
            try
            {
                Pawn vehicle = __0 as Pawn;
                Faction faction = __2 as Faction;
                if (vehicle == null || vehicle.def == null)
                {
                    return;
                }
                bool kenoses = (faction != null && KenosesRaids.IsKenoses(faction)) || KenosesRaidGoals.IsKnownKenosesVehicle(vehicle.def.defName);
                if (!kenoses)
                {
                    return;
                }
                string defName = vehicle.def.defName;
                if (KenosesVehiclePainter.MustBeBeige(defName))
                {
                    return;
                }
                KenosesVehiclePainter.PaintDef(vehicle, defName);
            }
            catch
            {
            }
        }
    }
}
