using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI.Group;

namespace Kenoses
{
    /// <summary>
    /// Prefix on the enemy raid strategy resolution: builds and applies the Kenoses raid plan
    /// (base kind + modifiers) instead of letting vanilla roll a random strategy.
    /// </summary>
    [HarmonyPatch(typeof(IncidentWorker_RaidEnemy), "ResolveRaidStrategy")]
    public static class Patch_KenosesResolveRaidStrategy
    {
        private static bool Prefix(IncidentParms parms, PawnGroupKindDef groupKind)
        {
            try
            {
                if (parms == null || !(parms.target is Map map))
                {
                    return true;
                }
                if (!KenosesRaids.IsKenoses(parms.faction))
                {
                    return true;
                }
                KenosesWorldComp comp = Find.World != null ? Find.World.GetComponent<KenosesWorldComp>() : null;
                KenosesRaidPlan plan;
                if (!KenosesRaids.TryGetPlan(parms, out plan))
                {
                    plan = KenosesRaids.Create(parms, map, parms.faction, comp);
                    KenosesRaids.Plans.Add(parms, plan);
                    // Base raid kind adjusts the points budget.
                    parms.points = UnityEngine.Mathf.Max(1f, parms.points * plan.pointsFactor);
                    // Kenoses never retreat and do not shy away from a fight.
                    parms.raidNeverFleeIndividual = true;
                    // Respect a strategy that was already forced by the incident/quest; otherwise pick our own.
                    RaidStrategyDef presetStrategy = parms.raidStrategy;
                    plan.strategy = presetStrategy != null ? presetStrategy : KenosesRaids.PickStrategy(plan, parms, groupKind);
                    parms.raidStrategy = plan.strategy;
                    if (plan.wantsNight && !KenosesRaids.IsNight(map) && comp != null)
                    {
                        plan.deferredToNight = true;
                        // TryGenerateRaidInfo only runs TryResolveRaidArriveMode when raidArrivalMode is null.
                        // A preset arrival mode (quest/incident) would let the raid spawn during the day, so
                        // stash it, clear it to trigger the abort, and restore it when re-executed at night.
                        if (parms.raidArrivalMode != null)
                        {
                            plan.deferredArrivalMode = parms.raidArrivalMode;
                            parms.raidArrivalMode = null;
                        }
                        comp.EnqueueDeferredRaid(parms, plan);
                    }
                    Log.Message("[Kenoses] Raid plan for " + parms.faction.Name + ": " + plan
                        + ", strategy=" + (plan.strategy != null ? plan.strategy.defName : "null")
                        + ", points=" + parms.points.ToString("F0")
                        + ", deferredToNight=" + plan.deferredToNight);
                }
                else
                {
                    if (plan.strategy == null)
                    {
                        plan.strategy = KenosesRaids.PickStrategy(plan, parms, groupKind);
                    }
                    parms.raidStrategy = plan.strategy;
                }
                if (parms.raidStrategy == null)
                {
                    parms.raidStrategy = RaidStrategyDefOf.ImmediateAttack;
                }
                return false;
            }
            catch (System.Exception ex)
            {
                Log.Error("[Kenoses] ResolveRaidStrategy prefix failed, falling back to vanilla strategy: " + ex);
                return true;
            }
        }
    }

    /// <summary>
    /// Night raids (#12) are deferred: abort arrival mode resolution so the raid does not spawn
    /// during the day; KenosesWorldComp re-executes the same IncidentParms at night.
    /// </summary>
    [HarmonyPatch(typeof(IncidentWorker_Raid), "TryResolveRaidArriveMode")]
    public static class Patch_KenosesResolveArriveMode
    {
        private static bool Prefix(IncidentParms parms, ref bool __result)
        {
            KenosesRaidPlan plan;
            if (parms != null && KenosesRaids.TryGetPlan(parms, out plan) && plan.deferredToNight)
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    /// <summary>
    /// After the main raid force has been generated and arrived, add the plan's specialised squads,
    /// the vehicle group (#13/#14) and fire the rocket/artillery strike (#6/#15).
    /// </summary>
    [HarmonyPatch(typeof(IncidentWorker_Raid), "TryGenerateRaidInfo")]
    public static class Patch_KenosesGenerateRaidInfo
    {
        private static void Postfix(IncidentParms parms, ref List<Pawn> pawns, bool debugTest, bool __result)
        {
            if (!__result || debugTest || parms == null || pawns == null)
            {
                return;
            }
            if (!KenosesRaids.IsKenoses(parms.faction))
            {
                // A deferred night raid may have been re-resolved to another faction (e.g. peace was made);
                // never apply Kenoses extras to a non-Kenoses raid.
                return;
            }
            KenosesRaidPlan plan;
            if (!KenosesRaids.TryGetPlan(parms, out plan))
            {
                return;
            }
            if (plan.extrasApplied)
            {
                return;
            }
            Map map = parms.target as Map;
            if (map == null)
            {
                return;
            }
            plan.extrasApplied = true;
            try
            {
                KenosesRaidExecutor.ApplyExtras(plan, parms, pawns, map);
            }
            catch (System.Exception ex)
            {
                Log.Error("[Kenoses] Applying raid extras failed: " + ex);
            }
        }
    }

    public static class KenosesRaidExecutor
    {
        public static void ApplyExtras(KenosesRaidPlan plan, IncidentParms parms, List<Pawn> pawns, Map map)
        {
            if (plan == null || parms == null || pawns == null || map == null)
            {
                return;
            }

            // Anchor: first spawned member of the main raid group, otherwise the raid spawn center.
            IntVec3 anchor = IntVec3.Invalid;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p != null && p.Spawned && p.Map == map)
                {
                    anchor = p.Position;
                    break;
                }
            }
            if (!anchor.IsValid)
            {
                anchor = parms.spawnCenter.IsValid ? parms.spawnCenter : map.Center;
            }

            // Vehicle modifiers (#13 motorized, #14 armored): spawn real Vehicle Framework vehicles.
            bool wantsVehicles = plan.Has(KenosesConstants.ModMotorized) || plan.Has(KenosesConstants.ModArmored);
            if (wantsVehicles)
            {
                bool armored = plan.Has(KenosesConstants.ModArmored);
                int vehicleCount = armored ? (plan.reinforcedArmor ? 3 : 2) : 1;
                string[] defNames = armored ? KenosesReflection.HeavyVehicleDefs : KenosesReflection.LightVehicleDefs;
                List<Pawn> vehicles;
                if (KenosesReflection.TrySpawnVehicles(parms.faction, map, anchor, defNames, vehicleCount, true, out vehicles))
                {
                    plan.vehicleRaidTriggered = true;
                    if (!KenosesReflection.TryCreateVrfLord(parms.faction, map, vehicles, 30000))
                    {
                        // Fall back to the main raid lord if VRF's vehicle lord could not be created.
                        for (int i = 0; i < vehicles.Count; i++)
                        {
                            Pawn vehicle = vehicles[i];
                            if (vehicle == null)
                            {
                                continue;
                            }
                            pawns.Add(vehicle);
                            if (parms.pawnGroups != null)
                            {
                                parms.pawnGroups[vehicle] = 0;
                            }
                        }
                    }
                }
            }

            // Specialised infantry squads.
            List<KeyValuePair<PawnKindDef, int>> extraSquads = new List<KeyValuePair<PawnKindDef, int>>();
            int fallbackVehicles;
            KenosesRaids.BuildExtraSquads(plan, plan.originalPoints, extraSquads, out fallbackVehicles);
            int spawnedExtras = 0;
            for (int i = 0; i < extraSquads.Count; i++)
            {
                PawnKindDef kind = extraSquads[i].Key;
                int count = extraSquads[i].Value;
                if (kind == null || count <= 0)
                {
                    continue;
                }
                for (int n = 0; n < count; n++)
                {
                    try
                    {
                        PawnGenerationRequest request = new PawnGenerationRequest(
                            kind,
                            parms.faction,
                            PawnGenerationContext.NonPlayer,
                            tile: map.Tile,
                            forceGenerateNewPawn: true,
                            mustBeCapableOfViolence: true);
                        Pawn pawn = PawnGenerator.GeneratePawn(request);
                        if (pawn == null)
                        {
                            continue;
                        }
                        IntVec3 cell = CellFinder.RandomClosewalkCellNear(anchor, map, 10, c => c.Walkable(map));
                        GenSpawn.Spawn(pawn, cell, map, parms.spawnRotation);
                        pawns.Add(pawn);
                        if (parms.pawnGroups != null)
                        {
                            parms.pawnGroups[pawn] = 0;
                        }
                        spawnedExtras++;
                    }
                    catch (System.Exception ex)
                    {
                        Log.WarningOnce("[Kenoses] Failed to spawn extra squad pawn " + kind.defName + ": " + ex.Message, 0x4B4E5252);
                    }
                }
            }

            // Rocket barrage (#6) / missile-artillery strike (#15). When both rolled, one merged strike.
            if (!plan.strikeDone && (plan.Has(KenosesConstants.ModRocket) || plan.Has(KenosesConstants.ModMissileStrike)))
            {
                plan.strikeDone = true;
                KenosesWorldComp comp = Find.World != null ? Find.World.GetComponent<KenosesWorldComp>() : null;
                if (plan.Has(KenosesConstants.ModMissileStrike))
                {
                    if (comp != null)
                    {
                        comp.SetStrikeUsed(map);
                    }
                    bool launched = KenosesReflection.TryLaunchIrbmStrike(parms.faction, map);
                    if (!launched && comp != null)
                    {
                        // Fallback: scripted artillery barrage. A merged #6+#15 strike is larger.
                        int shells = plan.mergedStrike ? 14 : 9;
                        float radius = plan.mergedStrike ? 4.6f : 4f;
                        comp.ScheduleBarrage(map, shells, radius, 80, 180);
                    }
                }
                else if (plan.Has(KenosesConstants.ModRocket) && comp != null)
                {
                    comp.ScheduleBarrage(map, 7, 3.8f, 65, 240);
                }
            }

            Log.Message("[Kenoses] Raid extras: vehicles=" + plan.vehicleRaidTriggered + ", extraPawns=" + spawnedExtras
                + ", strikeDone=" + plan.strikeDone + " for " + plan);
        }
    }
}
