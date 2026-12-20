using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace Kenoses
{
    /// <summary>
    /// Raid-round-8 robustness patches: log spam filter ("Vehicle ... pathing ... hit search limit /
    /// ran out of cells", "entering ... which is impassable"), cross-thread VehiclePathFollower.PatherFailed
    /// guard (source of the CurToil index / NRE spam), JobDriver toil guards, flamethrower on-the-move
    /// pre-tick, truck supply ticks and the stuck-vehicle exit watchdog.
    /// </summary>
    public static class KenosesRound8Patches
    {
        private const BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        public static void Install(Harmony harmony)
        {
            if (harmony == null)
            {
                return;
            }
            Guard(harmony, "Log.Warning filter", InstallLogWarning);
            Guard(harmony, "Log.Error filter", InstallLogError);
            Guard(harmony, "VehiclePathFollower.PatherFailed", InstallPatherFailed);
            Guard(harmony, "JobDriver.CurToil", InstallCurToil);
            Guard(harmony, "JobDriver.TryActuallyStartNextToil", InstallStartNextToil);
            Guard(harmony, "JobDriver.SetupToils", InstallSetupToils);
            Guard(harmony, "TickManager.DoSingleTick", InstallTickPostfix);
            Guard(harmony, "TransitionAction_Message dedupe", InstallTransitionMessage);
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
                Log.Warning("[Kenoses] Round 8 guard skipped (" + label + "): " + (ex.InnerException ?? ex).Message);
            }
        }

        // ------------------------------------------------------------------ log spam filter

        private static void InstallLogWarning(Harmony harmony)
        {
            MethodInfo m = typeof(Log).GetMethod("Warning", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
            if (m == null)
            {
                return;
            }
            harmony.Patch(m, prefix: new HarmonyMethod(typeof(KenosesRound8Patches).GetMethod(nameof(Prefix_LogWarning), BindingFlags.Public | BindingFlags.Static)));
        }

        private static void InstallLogError(Harmony harmony)
        {
            MethodInfo m = typeof(Log).GetMethod("Error", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
            if (m == null)
            {
                return;
            }
            harmony.Patch(m, prefix: new HarmonyMethod(typeof(KenosesRound8Patches).GetMethod(nameof(Prefix_LogError), BindingFlags.Public | BindingFlags.Static)));
        }

        public static bool Prefix_LogWarning(string text)
        {
            try
            {
                if (!string.IsNullOrEmpty(text) && text.StartsWith("Vehicle ", StringComparison.Ordinal))
                {
                    if (text.IndexOf(" pathing from ", StringComparison.Ordinal) >= 0
                        && (text.IndexOf("hit search limit of", StringComparison.Ordinal) >= 0
                            || text.IndexOf("ran out of cells to process", StringComparison.Ordinal) >= 0))
                    {
                        return false;
                    }
                    if (text.IndexOf("ran out of path nodes while pathing to", StringComparison.Ordinal) >= 0)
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

        public static bool Prefix_LogError(string text)
        {
            try
            {
                if (string.IsNullOrEmpty(text))
                {
                    return true;
                }
                if (text.IndexOf(" entering (", StringComparison.Ordinal) >= 0
                    && text.EndsWith(" which is impassable.", StringComparison.Ordinal))
                {
                    return false;
                }
                if (text.IndexOf(" ran out of path nodes while pathing to ", StringComparison.Ordinal) >= 0)
                {
                    return false;
                }
            }
            catch
            {
            }
            return true;
        }

        // ------------------------------------------------------------------ background PatherFailed

        private static readonly Queue<object> pendingPatherFails = new Queue<object>();
        private static MethodInfo patherFailedMethod;

        private static void InstallPatherFailed(Harmony harmony)
        {
            Type t = AccessTools.TypeByName("Vehicles.VehiclePathFollower");
            if (t == null)
            {
                return;
            }
            MethodInfo m = t.GetMethod("PatherFailed", AllFlags, null, Type.EmptyTypes, null);
            if (m == null)
            {
                return;
            }
            patherFailedMethod = m;
            harmony.Patch(m, prefix: new HarmonyMethod(typeof(KenosesRound8Patches).GetMethod(nameof(Prefix_VehiclePathFollowerPatherFailed), BindingFlags.Public | BindingFlags.Static)));
            Log.Message("[Kenoses] Vehicle pather thread guard installed.");
        }

        /// <summary>VRF path generation runs in a background task and its error path calls
        /// PatherFailed() off the main thread, which corrupts job toils (CurToil NRE spam).
        /// Defer the call to the main thread tick instead.</summary>
        public static bool Prefix_VehiclePathFollowerPatherFailed(object __instance)
        {
            try
            {
                if (__instance != null && !UnityData.IsInMainThread)
                {
                    lock (pendingPatherFails)
                    {
                        if (pendingPatherFails.Count < 1024)
                        {
                            pendingPatherFails.Enqueue(__instance);
                        }
                    }
                    return false;
                }
            }
            catch
            {
            }
            return true;
        }

        private static void DrainPatherFails()
        {
            if (pendingPatherFails.Count == 0)
            {
                return;
            }
            List<object> items = new List<object>();
            lock (pendingPatherFails)
            {
                while (pendingPatherFails.Count > 0)
                {
                    items.Add(pendingPatherFails.Dequeue());
                }
            }
            if (patherFailedMethod == null)
            {
                return;
            }
            for (int i = 0; i < items.Count; i++)
            {
                try
                {
                    object follower = items[i];
                    if (follower != null)
                    {
                        patherFailedMethod.Invoke(follower, null);
                    }
                }
                catch
                {
                }
            }
        }

        // ------------------------------------------------------------------ raid leaving message dedupe

        private static readonly Dictionary<string, int> lastRaidMessageTick = new Dictionary<string, int>();

        private static void InstallTransitionMessage(Harmony harmony)
        {
            MethodInfo m = typeof(TransitionAction_Message).GetMethod("DoAction", AllFlags, null, new Type[] { typeof(Transition) }, null);
            if (m == null)
            {
                return;
            }
            harmony.Patch(m, prefix: new HarmonyMethod(typeof(KenosesRound8Patches).GetMethod(nameof(Prefix_TransitionActionMessageDoAction), BindingFlags.Public | BindingFlags.Static)));
        }

        /// <summary>
        /// Round 9: "Kenoses are satisfied with the destruction and are leaving" was spammed every
        /// tick because the early-exit gate blocks Lord.GotoToil(ExitMap) while the transition trigger
        /// (colony damage / timeout) stays true, so the pre-action message fired again and again.
        /// Suppress the message while the retreat is blocked and de-duplicate identical leaving
        /// messages per map.
        /// </summary>
        public static bool Prefix_TransitionActionMessageDoAction(TransitionAction_Message __instance, Transition trans)
        {
            try
            {
                if (__instance == null || trans == null)
                {
                    return true;
                }
                Lord lord = null;
                LordToil target = trans.target;
                if (target != null)
                {
                    lord = target.lord;
                }
                if (lord == null && trans.sources != null)
                {
                    for (int i = 0; i < trans.sources.Count; i++)
                    {
                        LordToil src = trans.sources[i];
                        if (src != null && src.lord != null)
                        {
                            lord = src.lord;
                            break;
                        }
                    }
                }
                if (lord == null || lord.faction == null || !KenosesRaids.IsKenoses(lord.faction))
                {
                    return true;
                }
                string msg = __instance.message;
                if (string.IsNullOrEmpty(msg))
                {
                    return true;
                }
                string targetName = target != null ? target.GetType().Name : string.Empty;
                bool leaving = targetName.IndexOf("Exit", StringComparison.OrdinalIgnoreCase) >= 0
                    || targetName.IndexOf("Leave", StringComparison.OrdinalIgnoreCase) >= 0
                    || targetName.IndexOf("Flee", StringComparison.OrdinalIgnoreCase) >= 0;
                if (leaving)
                {
                    string jobName = lord.LordJob != null ? lord.LordJob.GetType().FullName : string.Empty;
                    if (jobName == "VehicleRaidFramework.LordJob_VehicleRaid"
                        && !KenosesRaidGoals.IsVrfExitAllowed(lord, KenosesVrfPatches.MinTicksBeforeExit))
                    {
                        return false;
                    }
                    if (KenosesRaidGoals.IsWarhammerLord(lord) && !KenosesRaidGoals.HasRetreatOrder(lord))
                    {
                        return false;
                    }
                }
                int now = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
                if (lastRaidMessageTick.Count > 256)
                {
                    lastRaidMessageTick.Clear();
                }
                string key = (lord.Map != null ? lord.Map.uniqueID : 0) + "|" + msg;
                int last;
                if (lastRaidMessageTick.TryGetValue(key, out last) && now >= last && now - last < 1800)
                {
                    return false;
                }
                lastRaidMessageTick[key] = now;
            }
            catch
            {
            }
            return true;
        }

        // ------------------------------------------------------------------ JobDriver toil guards

        private static FieldInfo curToilIndexField;
        private static FieldInfo toilsField;
        private static FieldInfo jobField;
        private static FieldInfo pawnField;

        private static void EnsureDriverReflection()
        {
            if (curToilIndexField == null)
            {
                curToilIndexField = typeof(JobDriver).GetField("curToilIndex", AllFlags);
            }
            if (toilsField == null)
            {
                toilsField = typeof(JobDriver).GetField("toils", AllFlags);
            }
            if (jobField == null)
            {
                jobField = typeof(JobDriver).GetField("job", AllFlags);
            }
            if (pawnField == null)
            {
                pawnField = typeof(JobDriver).GetField("pawn", AllFlags);
            }
        }

        private static void InstallCurToil(Harmony harmony)
        {
            PropertyInfo prop = typeof(JobDriver).GetProperty("CurToil", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            MethodInfo getter = prop != null ? prop.GetGetMethod(true) : null;
            if (getter == null)
            {
                return;
            }
            harmony.Patch(getter, prefix: new HarmonyMethod(typeof(KenosesRound8Patches).GetMethod(nameof(Prefix_JobDriverGetCurToil), BindingFlags.Public | BindingFlags.Static)));
        }

        /// <summary>CurToil stock getter logs Log.Error when curToilIndex is out of range and then the
        /// caller dereferences null (NRE). Return the same null silently.</summary>
        public static bool Prefix_JobDriverGetCurToil(JobDriver __instance, ref Toil __result)
        {
            try
            {
                EnsureDriverReflection();
                __result = null;
                if (__instance == null || curToilIndexField == null || toilsField == null || jobField == null || pawnField == null)
                {
                    return false;
                }
                int idx = (int)curToilIndexField.GetValue(__instance);
                Job job = jobField.GetValue(__instance) as Job;
                Pawn pawn = pawnField.GetValue(__instance) as Pawn;
                if (idx < 0 || job == null || pawn == null || pawn.CurJob != job)
                {
                    return false;
                }
                List<Toil> toils = toilsField.GetValue(__instance) as List<Toil>;
                if (toils == null || idx >= toils.Count)
                {
                    return false;
                }
                __result = toils[idx];
                return false;
            }
            catch
            {
                return true;
            }
        }

        private static void InstallStartNextToil(Harmony harmony)
        {
            MethodInfo m = typeof(JobDriver).GetMethod("TryActuallyStartNextToil", AllFlags, null, Type.EmptyTypes, null);
            if (m == null)
            {
                return;
            }
            harmony.Patch(m,
                prefix: new HarmonyMethod(typeof(KenosesRound8Patches).GetMethod(nameof(Prefix_JobDriverTryActuallyStartNextToil), BindingFlags.Public | BindingFlags.Static)),
                finalizer: new HarmonyMethod(typeof(KenosesRound8Patches).GetMethod(nameof(Finalizer_JobDriverTryActuallyStartNextToil), BindingFlags.Public | BindingFlags.Static)));
        }

        public static bool Prefix_JobDriverTryActuallyStartNextToil(JobDriver __instance)
        {
            try
            {
                if (__instance == null || __instance.ended)
                {
                    return false;
                }
                if (__instance.pawn == null || __instance.pawn.Destroyed || __instance.job == null || __instance.pawn.CurJob != __instance.job)
                {
                    return false;
                }
            }
            catch
            {
            }
            return true;
        }

        public static Exception Finalizer_JobDriverTryActuallyStartNextToil(JobDriver __instance, Exception __exception)
        {
            if (__exception == null)
            {
                return null;
            }
            try
            {
                Pawn pawn = __instance != null ? __instance.pawn : null;
                Log.WarningOnce("[Kenoses] Job toil guard: recovered from " + __exception.GetType().Name + " while starting a toil for " + (pawn != null ? pawn.ToStringSafe() : "?"), 0x4B543032);
                if (pawn != null && !pawn.Destroyed && __instance.job != null && pawn.CurJob == __instance.job && pawn.jobs != null)
                {
                    try
                    {
                        pawn.jobs.EndCurrentJob(JobCondition.Errored);
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        // ------------------------------------------------------------------ flamethrower on the move

        private static void InstallSetupToils(Harmony harmony)
        {
            MethodInfo m = typeof(JobDriver).GetMethod("SetupToils", AllFlags, null, Type.EmptyTypes, null);
            if (m == null)
            {
                return;
            }
            harmony.Patch(m, postfix: new HarmonyMethod(typeof(KenosesRound8Patches).GetMethod(nameof(Postfix_JobDriverSetupToils), BindingFlags.Public | BindingFlags.Static)));
        }

        public static void Postfix_JobDriverSetupToils(JobDriver __instance, List<Toil> ___toils)
        {
            try
            {
                if (!(__instance is JobDriver_Goto) || ___toils == null || ___toils.Count == 0)
                {
                    return;
                }
                Pawn pawn = __instance.pawn;
                if (pawn == null || !KenosesFlamethrowerMarch.IsFlamethrower(pawn))
                {
                    return;
                }
                Toil first = ___toils[0];
                if (first == null)
                {
                    return;
                }
                first.AddPreTickAction(delegate
                {
                    try
                    {
                        KenosesFlamethrowerMarch.TickOnMove(pawn);
                    }
                    catch
                    {
                    }
                });
            }
            catch
            {
            }
        }

        // ------------------------------------------------------------------ main thread tick

        private static int lastTickProcessed = -1;

        private static void InstallTickPostfix(Harmony harmony)
        {
            MethodInfo m = typeof(TickManager).GetMethod("DoSingleTick", AllFlags, null, Type.EmptyTypes, null);
            if (m == null)
            {
                return;
            }
            harmony.Patch(m, postfix: new HarmonyMethod(typeof(KenosesRound8Patches).GetMethod(nameof(Postfix_TickManagerDoSingleTick), BindingFlags.Public | BindingFlags.Static)));
        }

        public static void Postfix_TickManagerDoSingleTick()
        {
            try
            {
                DrainPatherFails();
            }
            catch
            {
            }
            try
            {
                TickManager tm = Find.TickManager;
                if (tm == null)
                {
                    return;
                }
                int now = tm.TicksGame;
                if (now == lastTickProcessed)
                {
                    return;
                }
                lastTickProcessed = now;
                if (now % 15 == 0 && KenosesSupplyDelivery.Count > 0)
                {
                    List<Map> maps = Find.Maps;
                    if (maps != null)
                    {
                        for (int i = 0; i < maps.Count; i++)
                        {
                            Map map = maps[i];
                            if (map != null)
                            {
                                KenosesSupplyDelivery.Tick(map);
                            }
                        }
                    }
                }
                if (now % 30 == 0)
                {
                    TickVehicleExitWatchdog(now);
                }
            }
            catch
            {
            }
        }

        // ------------------------------------------------------------------ vehicle exit watchdog

        private class VehicleMoveState
        {
            public IntVec3 lastPos;
            public int lastMoveTick;
            public int exitJobSince;
            public int lastForceTick;
        }

        private static readonly Dictionary<int, VehicleMoveState> moveStates = new Dictionary<int, VehicleMoveState>();

        private static void TickVehicleExitWatchdog(int now)
        {
            List<Map> maps = Find.Maps;
            if (maps == null)
            {
                return;
            }
            if (moveStates.Count > 1024)
            {
                moveStates.Clear();
            }
            for (int mi = 0; mi < maps.Count; mi++)
            {
                Map map = maps[mi];
                if (map == null || map.mapPawns == null)
                {
                    continue;
                }
                IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
                if (pawns == null)
                {
                    continue;
                }
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn p = pawns[i];
                    if (p == null || p.Dead || p.Destroyed || !p.Spawned || p.def == null)
                    {
                        continue;
                    }
                    if (!IsVehiclePawn(p))
                    {
                        continue;
                    }
                    if (p.Faction == null || !KenosesRaids.IsKenoses(p.Faction))
                    {
                        continue;
                    }
                    if (KenosesSupplyDelivery.IsDeliveryVehicle(p))
                    {
                        moveStates.Remove(p.thingIDNumber);
                        continue;
                    }
                    if (HasHoverComp(p))
                    {
                        continue;
                    }
                    VehicleMoveState st;
                    if (!moveStates.TryGetValue(p.thingIDNumber, out st))
                    {
                        st = new VehicleMoveState();
                        st.lastPos = p.Position;
                        st.lastMoveTick = now;
                        st.exitJobSince = 0;
                        st.lastForceTick = -100000;
                        moveStates[p.thingIDNumber] = st;
                        continue;
                    }
                    if (st.lastPos != p.Position)
                    {
                        st.lastPos = p.Position;
                        st.lastMoveTick = now;
                    }
                    if (now - st.lastForceTick < 300)
                    {
                        continue;
                    }
                    bool exitJob = IsExitJob(p);
                    if (exitJob)
                    {
                        if (st.exitJobSince == 0)
                        {
                            st.exitJobSince = now;
                        }
                        if (now - st.lastMoveTick > 480 || now - st.exitJobSince > 3600)
                        {
                            st.lastForceTick = now;
                            moveStates.Remove(p.thingIDNumber);
                            ForceExitVehicle(p, "exit job stuck");
                        }
                        continue;
                    }
                    st.exitJobSince = 0;
                    bool retreat = false;
                    try
                    {
                        retreat = KenosesRaidGoals.IsRaidRetreating(map, p.Faction);
                    }
                    catch
                    {
                        retreat = false;
                    }
                    bool noLord = false;
                    try
                    {
                        noLord = p.GetLord() == null;
                    }
                    catch
                    {
                        noLord = false;
                    }
                    bool idleJob = p.CurJob == null || p.CurJobDef == null
                        || p.CurJobDef == JobDefOf.Wait || p.CurJobDef == JobDefOf.Wait_Combat;
                    int age = now - p.TickSpawned;
                    bool force = false;
                    string reason = null;
                    if (retreat && idleJob && age > 300 && now - st.lastMoveTick > 480)
                    {
                        force = true;
                        reason = "idle while retreating";
                    }
                    else if (retreat && noLord && now - st.lastMoveTick > 720)
                    {
                        force = true;
                        reason = "lordless straggler while retreating";
                    }
                    else if (noLord && idleJob && age > 3000 && now - st.lastMoveTick > 2400 && KenosesRaidGoals.IsKnownKenosesVehicle(p.def.defName))
                    {
                        force = true;
                        reason = "lordless straggler";
                    }
                    if (force)
                    {
                        st.lastForceTick = now;
                        moveStates.Remove(p.thingIDNumber);
                        ForceExitVehicle(p, reason);
                    }
                }
            }
        }

        private static bool IsVehiclePawn(Pawn p)
        {
            try
            {
                return p.def != null && p.def.GetType().FullName == "Vehicles.VehicleDef";
            }
            catch
            {
                return false;
            }
        }

        private static bool HasHoverComp(Pawn p)
        {
            try
            {
                List<ThingComp> comps = p.AllComps;
                if (comps == null)
                {
                    return false;
                }
                for (int i = 0; i < comps.Count; i++)
                {
                    ThingComp c = comps[i];
                    if (c == null)
                    {
                        continue;
                    }
                    string tn = c.GetType().FullName;
                    if (tn != null && tn.IndexOf("CompVehicleHover", StringComparison.Ordinal) >= 0)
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

        private static bool IsExitJob(Pawn p)
        {
            try
            {
                Job j = p.CurJob;
                if (j == null)
                {
                    return false;
                }
                if (j.exitMapOnArrival)
                {
                    return true;
                }
                JobDef d = j.def;
                return d != null && d.defName != null && d.defName.IndexOf("ExitMap", StringComparison.Ordinal) >= 0;
            }
            catch
            {
                return false;
            }
        }

        private static int ClampInt(int v, int a, int b)
        {
            return v < a ? a : (v > b ? b : v);
        }

        private static IntVec3 ClosestEdgeCell(Map map, IntVec3 from)
        {
            int m = 5;
            int minX = m;
            int maxX = map.Size.x - 1 - m;
            int minZ = m;
            int maxZ = map.Size.z - 1 - m;
            int dxMin = Math.Abs(from.x - minX);
            int dxMax = Math.Abs(maxX - from.x);
            int dzMin = Math.Abs(from.z - minZ);
            int dzMax = Math.Abs(maxZ - from.z);
            int best = dxMin;
            IntVec3 cell = new IntVec3(minX, 0, ClampInt(from.z, minZ, maxZ));
            if (dxMax < best)
            {
                best = dxMax;
                cell = new IntVec3(maxX, 0, ClampInt(from.z, minZ, maxZ));
            }
            if (dzMin < best)
            {
                best = dzMin;
                cell = new IntVec3(ClampInt(from.x, minX, maxX), 0, minZ);
            }
            if (dzMax < best)
            {
                cell = new IntVec3(ClampInt(from.x, minX, maxX), 0, maxZ);
            }
            return cell;
        }

        private static void ForceExitVehicle(Pawn vehicle, string reason)
        {
            if (vehicle == null || vehicle.Destroyed || vehicle.Dead || !vehicle.Spawned)
            {
                return;
            }
            string label = vehicle.ToStringSafe();
            bool done = false;
            try
            {
                Type ph = AccessTools.TypeByName("Vehicles.PathingHelper");
                MethodInfo m = null;
                if (ph != null)
                {
                    MethodInfo[] methods = ph.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                    for (int i = 0; i < methods.Length; i++)
                    {
                        if (methods[i].Name == "ExitMapForVehicle" && methods[i].GetParameters().Length == 2)
                        {
                            m = methods[i];
                            break;
                        }
                    }
                }
                if (m != null)
                {
                    IntVec3 edge = ClosestEdgeCell(vehicle.Map, vehicle.Position);
                    Job job = JobMaker.MakeJob(JobDefOf.Goto, edge);
                    job.failIfCantJoinOrCreateCaravan = false;
                    m.Invoke(null, new object[] { vehicle, job });
                    done = vehicle.Destroyed || !vehicle.Spawned;
                }
            }
            catch
            {
                done = false;
            }
            if (!done)
            {
                try
                {
                    if (vehicle.Spawned)
                    {
                        vehicle.DeSpawn(DestroyMode.Vanish);
                    }
                }
                catch
                {
                }
            }
            Log.WarningOnce("[Kenoses] Vehicle exit watchdog: " + label + " left the map (" + reason + ")", 0x4B525638);
        }
    }
}
