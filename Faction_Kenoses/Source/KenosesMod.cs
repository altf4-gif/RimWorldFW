using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Kenoses
{
    public static class KenosesConstants
    {
        public const string FactionDefName = "Faction_Kenoses";
        public const string HarmonyId = "vlad.factionsofideologies.kenoses";

        // 1 in-game hour = 2500 ticks.
        public const int TicksPerHour = 2500;
        public const int CapitalIntervalTicks = 6 * TicksPerHour; // new capital every 6 in-game hours
        public const int StrikeCooldownTicks = 24 * TicksPerHour;  // #15 cooldown per target

        public const int MinInitialCities = 3;
        public const int MaxInitialCities = 5;
        public const int MaxCitiesPerCapital = 5;
        public const int MaxProvincesPerCapital = 10;
        public const int MaxOutpostsPerCity = 25;
        public const int OutpostsPerHourPerCity = 5;
        // Safety cap on how many capitals the world may accumulate (one per 6 hours would grow without bound).
        public const int MaxCapitals = 12;
        // Rooms (Yellow Rooms) layer: Kenoses may found colonies there, at most this many capitals.
        public const int MaxRoomsCapitals = 2;
        public const float RoomsCapitalChance = 0.35f;
        // Ancient urban ruins around cities and provinces.
        public const float RuinChanceCity = 0.8f;
        public const float RuinChanceProvince = 0.5f;

        public const float ArmoredRaidMinPoints = 800f;

        // Base raid kinds (weights 20/25/25/15/15).
        public const int BaseProbe = 1;
        public const int BaseMobilization = 2;
        public const int BaseLineAssault = 3;
        public const int BaseMgBarrage = 4;
        public const int BaseAssimilation = 10;

        // Raid modifiers (weights 12/10/12/10/10/8/12/10/6/5).
        public const int ModFlamethrower = 5;
        public const int ModRocket = 6;
        public const int ModGrenadier = 7;
        public const int ModSapper = 8;
        public const int ModMarksman = 9;
        public const int ModOfficerGuard = 11;
        public const int ModNight = 12;
        public const int ModMotorized = 13;
        public const int ModArmored = 14;
        public const int ModMissileStrike = 15;
    }

    [DefOf]
    public static class KenosesDefOf
    {
        public static FactionDef Faction_Kenoses;
        public static WorldObjectDef KenosesCapital;
        public static WorldObjectDef KenosesCity;
        public static WorldObjectDef KenosesProvince;
        public static WorldObjectDef KenosesOutpost;

        static KenosesDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(KenosesDefOf));
        }
    }

    [StaticConstructorOnStartup]
    public static class KenosesBootstrap
    {
        static KenosesBootstrap()
        {
            try
            {
                Harmony harmony = new Harmony(KenosesConstants.HarmonyId);
                harmony.PatchAll();
                Log.Message("[Kenoses] Harmony patches applied.");
            }
            catch (Exception ex)
            {
                Log.Error("[Kenoses] Harmony initialization failed: " + ex);
            }
            EnsureRoomsSupport();
        }

        /// <summary>
        /// Rooms (Yellow Rooms) is an optional mod: when its layer def is present, allow Kenoses
        /// on that layer (faction generation, arrivals and raids) and register Kenoses_ExpansionSeed
        /// in the layer's world generation steps. When Rooms is not installed this is a no-op.
        /// </summary>
        private static void EnsureRoomsSupport()
        {
            try
            {
                PlanetLayerDef roomsLayer = DefDatabase<PlanetLayerDef>.GetNamedSilentFail(KenosesWorldUtility.RoomsLayerDefName);
                if (roomsLayer == null)
                {
                    return;
                }
                FactionDef factionDef = KenosesDefOf.Faction_Kenoses;
                if (factionDef != null)
                {
                    AddLayerIfMissing(factionDef.layerWhitelist, roomsLayer);
                    AddLayerIfMissing(factionDef.arrivalLayerWhitelist, roomsLayer);
                    AddLayerIfMissing(factionDef.raidArrivalLayerWhitelist, roomsLayer);
                }
                WorldGenStepDef stepDef = DefDatabase<WorldGenStepDef>.GetNamedSilentFail("Kenoses_ExpansionSeed");
                if (stepDef != null && !roomsLayer.GenStepsInOrder.Contains(stepDef))
                {
                    System.Reflection.FieldInfo stepsField = AccessTools.Field(typeof(PlanetLayerDef), "worldGenSteps");
                    List<WorldGenStepDef> steps = stepsField != null ? stepsField.GetValue(roomsLayer) as List<WorldGenStepDef> : null;
                    if (steps != null)
                    {
                        steps.Add(stepDef);
                        System.Reflection.FieldInfo cacheField = AccessTools.Field(typeof(PlanetLayerDef), "cachedGenSteps");
                        if (cacheField != null)
                        {
                            cacheField.SetValue(roomsLayer, null);
                        }
                    }
                }
                Log.Message("[Kenoses] Optional Rooms (Yellow Rooms) integration enabled.");
            }
            catch (Exception ex)
            {
                Log.Warning("[Kenoses] Optional Rooms integration skipped: " + ex.Message);
            }
        }

        private static void AddLayerIfMissing(List<PlanetLayerDef> list, PlanetLayerDef layer)
        {
            if (list != null && layer != null && !list.Contains(layer))
            {
                list.Add(layer);
            }
        }
    }
}
