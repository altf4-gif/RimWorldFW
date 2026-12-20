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
        // Cities, provinces and outposts are built one at a time, each with its own random delay.
        // Cities around a capital: 0.5-3 in-game hours before each next construction step.
        public const int ExpansionDelayMinTicks = TicksPerHour / 2;
        public const int ExpansionDelayMaxTicks = 3 * TicksPerHour;
        // Provinces around a capital: 6-18 in-game hours per province.
        public const int ProvinceDelayMinTicks = 6 * TicksPerHour;
        public const int ProvinceDelayMaxTicks = 18 * TicksPerHour;
        // Outposts around a city: first one in 3-9 hours, then one every 2-6 hours.
        public const int OutpostFirstDelayMinTicks = 3 * TicksPerHour;
        public const int OutpostFirstDelayMaxTicks = 9 * TicksPerHour;
        public const int OutpostDelayMinTicks = 2 * TicksPerHour;
        public const int OutpostDelayMaxTicks = 6 * TicksPerHour;
        // Ancient urban ruins appear 12-36 in-game hours after their parent city/province.
        public const int RuinDelayMinTicks = 12 * TicksPerHour;
        public const int RuinDelayMaxTicks = 36 * TicksPerHour;
        public const int ExpansionTickInterval = 250;
        // Safety cap on how many capitals the world may accumulate (one per 6 hours would grow without bound).
        public const int MaxCapitals = 12;
        // Rooms (Yellow Rooms) layer: Kenoses may found colonies there, at most this many capitals.
        public const int MaxRoomsCapitals = 2;
        public const float RoomsCapitalChance = 0.35f;
        // Rooms (Yellow Rooms) layer: expansion there starts 4-6 in-game hours after the game begins
        // (the timer is armed on the first playing tick, see KenosesWorldComp).
        public const int RoomsExpansionDelayMinTicks = 4 * TicksPerHour;
        public const int RoomsExpansionDelayMaxTicks = 6 * TicksPerHour;
        // Ancient urban ruins around cities and provinces.
        public const float RuinChanceCity = 0.8f;
        public const float RuinChanceProvince = 0.5f;

        public const float ArmoredRaidMinPoints = 800f;

        // Base raid kinds (weights 18/22/20/13/12/8/7/7/14).
        public const int BaseProbe = 1;
        public const int BaseMobilization = 2;
        public const int BaseLineAssault = 3;
        public const int BaseMgBarrage = 4;
        public const int BaseAssimilation = 10;
        public const int BaseArtillery = 16;
        public const int BaseHelicopters = 17;
        public const int BaseTanks = 18;
        public const int BaseTyapLyap = 19;
        public const int BaseFoothold = 20;
        public const int BaseHobo = 21;

        // Raid modifiers (light 12/12/11/11/8/12; heavy 8/8/4/3/5/5/5 -> light ones are more common).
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
        public const int ModDesant = 24;
        public const int ModWater = 25;
        public const int ModRocketSalvo = 26;
        public const int ModChem = 27;
        public const int ModEMP = 28;
        public const int ModBeasts = 29;
        public const int ModRPG = 30;

        // Shaman events (#22): 3 in-game days before the raid + 2 days after (1 day = 60000 ticks).
        public const int ShamanDaysBeforeRaid = 3;
        public const int ShamanDaysAfterRaid = 2;
        public const int ShamanTicksPerDay = 60000;
        public const int ShamanBeforeTicks = ShamanDaysBeforeRaid * ShamanTicksPerDay;
        public const int ShamanAfterTicks = ShamanDaysAfterRaid * ShamanTicksPerDay;
    }

    [DefOf]
    public static class KenosesDefOf
    {
        public static FactionDef Faction_Kenoses;
        public static WorldObjectDef KenosesCapital;
        public static WorldObjectDef KenosesCity;
        public static WorldObjectDef KenosesProvince;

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
                KenosesVrfPatches.Install(harmony);
                KenosesRound7Patches.Install(harmony);
                KenosesRound8Patches.Install(harmony);
                KenosesRaidGoals.Install(harmony);
                KenosesReflection.InstallEvacPatches(harmony);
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
        /// in the layer's world generation steps (it clears any settlements generated there at worldgen;
        /// actual Rooms colonisation starts 4-6 in-game hours after the game begins, see KenosesWorldComp).
        /// When Rooms is not installed this is a no-op.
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
