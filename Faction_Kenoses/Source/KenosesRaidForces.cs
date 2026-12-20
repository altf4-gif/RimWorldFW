using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Kenoses
{
    /// <summary>One raid multiplier category: a single-pick scale with "Auto" weighted roll.</summary>
    public sealed class KenosesMultiplierDef
    {
        public string key;
        public string[] gradeKeys;
        public int[][] ranges;
        public int[] autoWeights;
    }

    /// <summary>
    /// Raid attack multipliers (pawn count, tanks, vehicles, salvo sizes, specialists, etc.).
    /// Grade -1 means "Auto" (weighted roll); resolved plans store a 0-based grade index.
    /// </summary>
    public static class KenosesMultipliers
    {
        public const int Infantry = 0;
        public const int Armor = 1;
        public const int Moto = 2;
        public const int RocketArtillery = 3;
        public const int SalvoRepeats = 4;
        public const int Snipers = 5;
        public const int Flamethrowers = 6;
        public const int Grenadiers = 7;
        public const int TyapLyap = 8;
        public const int Boats = 9;
        public const int Desant = 10;
        public const int Rocketmen = 11;
        public const int RocketsPerSalvo = 12;
        public const int Helicopters = 13;
        public const int Artillery = 14;
        public const int Melee = 15;
        public const int Mega = 16;
        public const int Chemists = 17;
        public const int EMP = 18;
        public const int Beasts = 19;
        public const int Hobo = 20;
        public const int Construction = 21;
        public const int RPG = 22;

        private static readonly int[][] Ranges7 = new int[][]
        {
            new[] { 2, 5 }, new[] { 5, 10 }, new[] { 11, 16 }, new[] { 20, 30 }, new[] { 31, 50 }, new[] { 50, 100 }, new[] { 101, 250 }
        };

        private static readonly int[][] RocketRanges = new int[][]
        {
            new[] { 1, 1 }, new[] { 2, 3 }, new[] { 4, 6 }, new[] { 7, 10 }, new[] { 10, 15 }, new[] { 16, 25 }
        };

        // "We found oil!" (7th grade of RocketsPerSalvo): 100-250 rockets in total.
        private static readonly int[][] RocketSalvoRanges = new int[][]
        {
            new[] { 1, 1 }, new[] { 2, 3 }, new[] { 4, 6 }, new[] { 7, 10 }, new[] { 10, 15 }, new[] { 16, 25 }, new[] { 100, 250 }
        };

        private static readonly int[][] HoboRanges = new int[][]
        {
            new[] { 10, 30 }, new[] { 40, 75 }, new[] { 100, 125 }, new[] { 125, 250 }, new[] { 250, 500 }
        };

        private static readonly int[][] ConstructionRanges = new int[][]
        {
            new[] { 2, 3 }, new[] { 4, 6 }, new[] { 7, 10 }, new[] { 11, 16 }, new[] { 17, 25 }
        };

        private static readonly int[][] RpgRanges = new int[][]
        {
            new[] { 2, 4 }, new[] { 4, 8 }, new[] { 8, 14 }, new[] { 14, 22 }, new[] { 22, 35 }
        };

        private static readonly int[][] StandardRanges = new int[][]
        {
            new[] { 3, 3 }, new[] { 5, 7 }, new[] { 7, 7 }, new[] { 7, 15 }, new[] { 15, 25 }, new[] { 25, 50 }
        };

        private static readonly int[][] VehicleArmorRanges = new int[][]
        {
            new[] { 2, 3 }, new[] { 3, 5 }, new[] { 6, 10 }, new[] { 10, 15 }, new[] { 15, 25 }, new[] { 25, 50 }, new[] { 50, 75 }
        };

        private static readonly int[][] TyapRanges = new int[][]
        {
            new[] { 5, 7 }, new[] { 7, 10 }, new[] { 10, 15 }, new[] { 15, 25 }, new[] { 25, 50 }, new[] { 50, 75 }, new[] { 75, 100 }
        };

        private static readonly int[][] RocketmenRanges = new int[][]
        {
            new[] { 2, 2 }, new[] { 5, 7 }, new[] { 7, 7 }, new[] { 7, 15 }, new[] { 15, 25 }, new[] { 25, 50 }
        };

        private static readonly int[][] ArtilleryRanges = new int[][]
        {
            new[] { 1, 1 }, new[] { 2, 2 }, new[] { 5, 5 }, new[] { 7, 7 }, new[] { 10, 10 }, new[] { 15, 15 }
        };

        private static readonly int[][] ChemistRanges = new int[][]
        {
            new[] { 2, 2 }, new[] { 2, 3 }, new[] { 3, 4 }, new[] { 4, 5 }, new[] { 5, 6 }, new[] { 6, 8 }
        };

        private static readonly int[][] EmpRanges = new int[][]
        {
            new[] { 2, 2 }, new[] { 2, 3 }, new[] { 2, 4 }, new[] { 3, 5 }, new[] { 4, 5 }, new[] { 5, 6 }
        };

        private static readonly int[][] BeastRanges = new int[][]
        {
            new[] { 6, 8 }, new[] { 8, 10 }, new[] { 10, 12 }, new[] { 12, 15 }, new[] { 14, 18 }, new[] { 16, 20 }, new[] { 100, 250 }
        };

        private static readonly string[] Grades7A = { "VerySmall", "Small", "Medium", "Many", "VeryMany", "SpecOps", "Warhammer" };
        private static readonly string[] Grades7B = { "Small", "Small", "Medium", "Many", "VeryMany", "SpecOps", "Warhammer" };
        private static readonly string[] Grades6Rocket = { "Normal", "Medium", "Many", "VeryMany", "SpecOps", "Warhammer" };
        private static readonly string[] Grades7Rocket = { "Normal", "Medium", "Many", "VeryMany", "SpecOps", "Warhammer", "Oil" };
        private static readonly string[] Grades6Standard = { "Normal", "Medium", "Many", "VeryMany", "SpecOps", "Warhammer" };
        private static readonly string[] Grades7Zoo = { "Normal", "Medium", "Many", "VeryMany", "SpecOps", "Warhammer", "Zoo" };
        private static readonly string[] Grades5Hobo = { "Small", "Medium", "Many", "SpecOps", "Warhammer" };
        private static readonly string[] Grades5Construction = { "Normal", "Medium", "Many", "SpecOps", "Warhammer" };
        private static readonly string[] Grades5Rpg = { "Normal", "Medium", "Many", "SpecOps", "Warhammer" };
        private static readonly int[] Weights7A = { 38, 26, 16, 10, 6, 3, 1 };
        private static readonly int[] Weights7B = { 35, 25, 17, 11, 7, 4, 1 };
        private static readonly int[] Weights7Tyap = { 34, 25, 17, 11, 7, 4, 2 };
        private static readonly int[] Weights6Rocket = { 36, 25, 17, 11, 7, 4 };
        private static readonly int[] Weights7Rocket = { 36, 25, 17, 11, 7, 4, 1 };
        private static readonly int[] Weights6Standard = { 36, 25, 17, 11, 7, 4 };
        private static readonly int[] Weights7Beast = { 36, 25, 17, 11, 7, 4, 1 };
        private static readonly int[] Weights6Mega = { 55, 22, 12, 6, 3, 2 };
        private static readonly int[] Weights5Hobo = { 34, 26, 18, 14, 8 };
        private static readonly int[] Weights5Construction = { 38, 26, 16, 12, 8 };
        private static readonly int[] Weights5Rpg = { 38, 26, 16, 12, 8 };

        public static readonly KenosesMultiplierDef[] All =
        {
            new KenosesMultiplierDef { key = "Infantry", gradeKeys = Grades7A, ranges = Ranges7, autoWeights = Weights7A },
            new KenosesMultiplierDef { key = "Armor", gradeKeys = Grades7B, ranges = VehicleArmorRanges, autoWeights = Weights7B },
            new KenosesMultiplierDef { key = "Moto", gradeKeys = Grades7B, ranges = VehicleArmorRanges, autoWeights = Weights7B },
            new KenosesMultiplierDef { key = "RocketArtillery", gradeKeys = Grades6Rocket, ranges = RocketRanges, autoWeights = Weights6Rocket },
            new KenosesMultiplierDef { key = "SalvoRepeats", gradeKeys = Grades6Standard, ranges = RocketRanges, autoWeights = Weights6Standard },
            new KenosesMultiplierDef { key = "Snipers", gradeKeys = Grades6Standard, ranges = StandardRanges, autoWeights = Weights6Standard },
            new KenosesMultiplierDef { key = "Flamethrowers", gradeKeys = Grades6Standard, ranges = StandardRanges, autoWeights = Weights6Standard },
            new KenosesMultiplierDef { key = "Grenadiers", gradeKeys = Grades6Standard, ranges = StandardRanges, autoWeights = Weights6Standard },
            new KenosesMultiplierDef { key = "TyapLyap", gradeKeys = Grades7B, ranges = TyapRanges, autoWeights = Weights7Tyap },
            new KenosesMultiplierDef { key = "Boats", gradeKeys = Grades6Standard, ranges = StandardRanges, autoWeights = Weights6Standard },
            new KenosesMultiplierDef { key = "Desant", gradeKeys = Grades6Standard, ranges = StandardRanges, autoWeights = Weights6Standard },
            new KenosesMultiplierDef { key = "Rocketmen", gradeKeys = Grades6Standard, ranges = RocketmenRanges, autoWeights = Weights6Standard },
            new KenosesMultiplierDef { key = "RocketsPerSalvo", gradeKeys = Grades7Rocket, ranges = RocketSalvoRanges, autoWeights = Weights7Rocket },
            new KenosesMultiplierDef { key = "Helicopters", gradeKeys = Grades6Standard, ranges = RocketmenRanges, autoWeights = Weights6Standard },
            new KenosesMultiplierDef { key = "Artillery", gradeKeys = Grades6Standard, ranges = ArtilleryRanges, autoWeights = Weights6Standard },
            new KenosesMultiplierDef { key = "Melee", gradeKeys = Grades7A, ranges = Ranges7, autoWeights = Weights7A },
            new KenosesMultiplierDef { key = "MegaSoldiers", gradeKeys = Grades6Standard, ranges = RocketmenRanges, autoWeights = Weights6Mega },
            new KenosesMultiplierDef { key = "Chemists", gradeKeys = Grades6Standard, ranges = ChemistRanges, autoWeights = Weights6Standard },
            new KenosesMultiplierDef { key = "EMP", gradeKeys = Grades6Standard, ranges = EmpRanges, autoWeights = Weights6Standard },
            new KenosesMultiplierDef { key = "Beasts", gradeKeys = Grades7Zoo, ranges = BeastRanges, autoWeights = Weights7Beast },
            new KenosesMultiplierDef { key = "Hobo", gradeKeys = Grades5Hobo, ranges = HoboRanges, autoWeights = Weights5Hobo },
            new KenosesMultiplierDef { key = "Construction", gradeKeys = Grades5Construction, ranges = ConstructionRanges, autoWeights = Weights5Construction },
            new KenosesMultiplierDef { key = "RPG", gradeKeys = Grades5Rpg, ranges = RpgRanges, autoWeights = Weights5Rpg }
        };

        public static int Count
        {
            get { return All.Length; }
        }

        public static int MaxGrade(int cat)
        {
            return All[cat].ranges.Length - 1;
        }

        public static string CategoryLabel(int cat)
        {
            return ("KN_Mult_Cat_" + All[cat].key).Translate().ToString();
        }

        public static string GradeLabel(int cat, int grade)
        {
            if (grade < 0)
            {
                return "KN_Mult_Auto".Translate().ToString();
            }
            KenosesMultiplierDef def = All[cat];
            int g = Mathf.Clamp(grade, 0, def.gradeKeys.Length - 1);
            string key = "KN_MultGrade_" + def.gradeKeys[g];
            string text = key.CanTranslate() ? key.Translate().ToString() : def.gradeKeys[g];
            return text;
        }

        public static string RangeLabel(int cat, int grade)
        {
            KenosesMultiplierDef def = All[cat];
            int g = Mathf.Clamp(grade, 0, def.ranges.Length - 1);
            int min = def.ranges[g][0];
            int max = def.ranges[g][1];
            return min == max ? min.ToString() : min + "–" + max;
        }

        public static string OptionLabel(int cat, int selectedGrade)
        {
            if (selectedGrade < 0)
            {
                return CategoryLabel(cat) + ": " + GradeLabel(cat, -1);
            }
            return CategoryLabel(cat) + ": " + GradeLabel(cat, selectedGrade) + " (" + RangeLabel(cat, selectedGrade) + ")";
        }

        public static string Tooltip(int cat)
        {
            KenosesMultiplierDef def = All[cat];
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append("<b>").Append(CategoryLabel(cat)).Append("</b>");
            for (int g = 0; g < def.ranges.Length; g++)
            {
                sb.Append("\n").Append(GradeLabel(cat, g)).Append(" (").Append(RangeLabel(cat, g)).Append(")");
            }
            sb.Append("\n").Append("KN_Mult_AutoHint".Translate());
            return sb.ToString();
        }

        public static int RollGrade(int cat)
        {
            KenosesMultiplierDef def = All[cat];
            int total = 0;
            for (int i = 0; i < def.autoWeights.Length; i++)
            {
                total += def.autoWeights[i];
            }
            if (total <= 0)
            {
                return 0;
            }
            int roll = Rand.Range(0, total);
            for (int i = 0; i < def.autoWeights.Length; i++)
            {
                roll -= def.autoWeights[i];
                if (roll < 0)
                {
                    return i;
                }
            }
            return 0;
        }

        /// <summary>Resolves user choices (-1 = Auto) into stored 0-based grades.</summary>
        public static List<int> ResolveChoices(List<int> choices)
        {
            List<int> resolved = new List<int>();
            for (int cat = 0; cat < All.Length; cat++)
            {
                int choice = choices != null && cat < choices.Count ? choices[cat] : -1;
                if (choice < 0 || choice > MaxGrade(cat))
                {
                    choice = RollGrade(cat);
                }
                resolved.Add(choice);
            }
            return resolved;
        }

        public static int RollCountForPlan(KenosesRaidPlan plan, int cat)
        {
            if (plan == null)
            {
                int rollGrade = RollGrade(cat);
                return RollCount(cat, rollGrade);
            }
            if (plan.rolledCounts == null)
            {
                plan.rolledCounts = new List<int>();
            }
            while (plan.rolledCounts.Count < All.Length)
            {
                plan.rolledCounts.Add(-1);
            }
            if (plan.rolledCounts[cat] > 0)
            {
                return plan.rolledCounts[cat];
            }
            int grade = plan.GetMultiplierGrade(cat);
            if (grade < 0)
            {
                grade = RollGrade(cat);
            }
            int count = Mathf.Max(1, RollCount(cat, grade));
            plan.rolledCounts[cat] = count;
            return count;
        }

        public static bool IsOilSpill(KenosesRaidPlan plan)
        {
            if (plan == null)
            {
                return false;
            }
            KenosesMultiplierDef def = All[RocketsPerSalvo];
            int grade = plan.GetMultiplierGrade(RocketsPerSalvo);
            return grade >= 0 && grade < def.gradeKeys.Length && def.gradeKeys[grade] == "Oil";
        }

        public static bool IsZoo(KenosesRaidPlan plan)
        {
            if (plan == null)
            {
                return false;
            }
            KenosesMultiplierDef def = All[Beasts];
            int grade = plan.GetMultiplierGrade(Beasts);
            return grade >= 0 && grade < def.gradeKeys.Length && def.gradeKeys[grade] == "Zoo";
        }

        public static int RollCount(int cat, int grade)
        {
            KenosesMultiplierDef def = All[cat];
            int g = Mathf.Clamp(grade, 0, def.ranges.Length - 1);
            return Rand.RangeInclusive(def.ranges[g][0], def.ranges[g][1]);
        }
    }

    public enum KenosesVehiclePool
    {
        Tank,
        Moto,
        Helicopter,
        Boat,
        Artillery,
        TyapLyap,
        Desant,
        RocketSalvo
    }

    /// <summary>
    /// Vehicle pools for the Kenoses raids (VVE + optional third-party vehicle mods, filtered by presence).
    /// Vehicles are picked with weights that gently prefer cheaper VVE tiers (Tier 1 x1.4, Tier 2 x1.15, Tier 3 x1.0)
    /// with a small per-vehicle cost variation (+-20%).
    /// </summary>
    public static class KenosesVehiclePools
    {
        private const string SnowCrawlerDef = "SCWintermute";

        private static readonly HashSet<string> Tier1 = new HashSet<string>
        {
            "VVE_BangBus", "VVE_Bunsen", "VVE_Dinghy", "VVE_Dirtbike", "VVE_Frog", "VVE_Highwayman",
            "VVE_Mule", "VVE_Prowler", "VVE_Roadkill", "VVE_Scytheman", "VVE_Toad", "VVE_Traveller"
        };

        private static readonly HashSet<string> Tier2 = new HashSet<string>
        {
            "VVE_Bulldog", "VVE_Charley", "VVE_Mosquito", "VVE_Roadrunner", "VVE_Smuggler", "VVE_Snatcher",
            "VVE_Tango", "VVE_Trawler", "VVE_Wagon", "VVE_Warbird", "VVE_Wisent"
        };

        // Titan Vehicles Continued machines: only show up at "Many" multiplier grade or higher.
        private static readonly HashSet<string> TitanOnly = new HashSet<string>
        {
            "JASV_Warchief", "JASV_Superchief", "JAHV_Avenger", "JAHV_Conquistador"
        };

        // Armed vehicles that are NOT replaced by the Snow Crawler in winter (only non-combat cars/trucks are).
        private static readonly HashSet<string> CombatVehicles = new HashSet<string>
        {
            "VVE_Snatcher", "VVE_Tango", "VVE_Roadrunner", "VVE_Charley", "HID_Navistar_M2HB",
            "HID_98ForesterArmed", "JASV_Warchief", "JASV_Superchief"
        };

        private static readonly HashSet<string> AlwaysBeige = new HashSet<string>
        {
            "VVE_Bunsen", "JAHV_Avenger", "JAHV_Conquistador",
            "AV_AlbatrossBII", "AV_Avro50Plane", "AV_BleriotXI", "AV_DelaCierva",
            "AV_FokkerTriplane", "AV_HandleyPage", "AV_SopwithCamel", "AV_WrightFlyer"
        };

        private static readonly string[] EarlyCars =
        {
            "AV_BenzPatentMotorwagen", "AV_FordModelA", "AV_FordModelAAmbulance", "AV_FordModelAFireTruck",
            "AV_FordModelT", "AV_FordModelTVan", "AV_OldsmobileLightTonneau", "AV_OldsmobileModelRCurvedDash",
            "AV_RenaultTypeK", "AV_RollsRoyceSilverGhost"
        };

        private static readonly string[] EarlyFlight =
        {
            "AV_AlbatrossBII", "AV_Avro50Plane", "AV_BleriotXI", "AV_DelaCierva",
            "AV_FokkerTriplane", "AV_HandleyPage", "AV_SopwithCamel", "AV_WrightFlyer"
        };

        private static readonly Dictionary<KenosesVehiclePool, string[]> Pools = BuildPools();

        private static Dictionary<KenosesVehiclePool, string[]> BuildPools()
        {
            Dictionary<KenosesVehiclePool, string[]> pools = new Dictionary<KenosesVehiclePool, string[]>();
            pools[KenosesVehiclePool.Tank] = new[]
            {
                "VVE_Roadkill", "VVE_Bulldog", "VVE_Badger", "VVE_Paladin", "VVE_Marshal", "VVE_Highwayman",
                "SV_CVNinety", "HID_Navistar_M2HB", "JASV_Warchief", "JASV_Superchief"
            };
            string[] moto = new List<string>
            {
                "VVE_Snatcher", "VVE_Tango", "VVE_Roadrunner", "VVE_Charley", "VVE_Wisent", "VVE_Highwayman",
                "VVE_Prowler", "VVE_Dirtbike", "VVE_BangBus",
                "HMV_A", "HID_Navistar_M2HB", "UV_A", "HID_98Forester", "HID_21F150Lariat"
            }.ToArray();
            pools[KenosesVehiclePool.Moto] = moto;
            pools[KenosesVehiclePool.Helicopter] = new[] { "VVE_Mosquito", "VVE_Louie", "VVE_Cherokee", "JAHV_Avenger" };
            pools[KenosesVehiclePool.Boat] = new[] { "VVE_Trawler", "VVE_Dinghy", "JAHV_Conquistador" };
            pools[KenosesVehiclePool.Artillery] = new[] { "VVE_Udar", "VVE_Burya", "VVE_Scytheman" };
            List<string> tyap = new List<string>
            {
                "VVE_Hermano", "VVE_Springbok", "VVE_BangBus", "VVE_Dirtbike", "VVE_Prowler", "VVE_Traveller",
                "VVE_Mule", "VVE_Wagon", "VVE_BigRig", "VVE_Nomad", "VVE_Lightning"
            };
            tyap.AddRange(EarlyCars);
            tyap.AddRange(new[] { "UV_A", "HID_98Forester", "HID_21F150Lariat" });
            pools[KenosesVehiclePool.TyapLyap] = tyap.ToArray();
            List<string> desant = new List<string> { "VVE_Warbird", "VVE_Smuggler", "VVE_Frog", "VVE_Toad" };
            desant.AddRange(EarlyFlight);
            pools[KenosesVehiclePool.Desant] = desant.ToArray();
            // VVE_Toad is a plane and is no longer part of the ground artillery pools.
            pools[KenosesVehiclePool.RocketSalvo] = new[] { "VVE_Scytheman", "VVE_Burya", "VVE_Udar", "VVE_Goliath" };
            return pools;
        }

        private static float TierWeight(string defName)
        {
            if (Tier1.Contains(defName))
            {
                return 1.4f;
            }
            if (Tier2.Contains(defName))
            {
                return 1.15f;
            }
            return 1.0f;
        }

        private static float WeightOf(string defName)
        {
            int hash = 17;
            for (int i = 0; i < defName.Length; i++)
            {
                hash = hash * 31 + defName[i];
            }
            float variation = 0.8f + 0.4f * (((hash & 0xFF) / 255f));
            return TierWeight(defName) * variation;
        }

        private static bool VehicleAvailable(string defName)
        {
            return DefDatabase<ThingDef>.GetNamedSilentFail(defName) != null;
        }

        /// <summary>True for aircraft, helicopters, boats and the Bunsen flamethrower tank (always beige).</summary>
        public static bool IsAlwaysBeigeDef(string defName)
        {
            return !string.IsNullOrEmpty(defName) && AlwaysBeige.Contains(defName);
        }

        /// <summary>Winter/snow biomes: tundra, taiga/boreal forest, ice sheets and anything at or below 0 C.</summary>
        public static bool IsWinterMap(Map map)
        {
            if (map == null)
            {
                return false;
            }
            try
            {
                float temp = map.TileInfo != null ? map.TileInfo.temperature : 20f;
                if (temp <= 0f)
                {
                    return true;
                }
                BiomeDef biome = map.Biome;
                if (biome != null)
                {
                    string bn = biome.defName ?? "";
                    if (bn.IndexOf("tundra", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || bn.IndexOf("boreal", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || bn.IndexOf("taiga", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || bn.IndexOf("ice", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || bn.IndexOf("cold", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || bn.IndexOf("snow", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || bn.IndexOf("glacier", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || bn.IndexOf("frost", System.StringComparison.OrdinalIgnoreCase) >= 0)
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

        /// <summary>True when the plan's multiplier for cat is at grade "Many" or higher.</summary>
        public static bool IsManyOrHigher(KenosesRaidPlan plan, int cat)
        {
            if (plan == null || cat < 0 || cat >= KenosesMultipliers.All.Length)
            {
                return false;
            }
            KenosesMultiplierDef def = KenosesMultipliers.All[cat];
            if (def.gradeKeys == null)
            {
                return false;
            }
            int manyIndex = -1;
            for (int i = 0; i < def.gradeKeys.Length; i++)
            {
                if (def.gradeKeys[i] == "Many")
                {
                    manyIndex = i;
                    break;
                }
            }
            if (manyIndex < 0)
            {
                return false;
            }
            return plan.GetMultiplierGrade(cat) >= manyIndex;
        }

        /// <summary>Handley Page drops 50 troopers per pass at "Many" grade or higher; other planes use normalDrop.</summary>
        public static int DropCountForPlane(string defName, KenosesRaidPlan plan, int normalDrop)
        {
            if (defName == "AV_HandleyPage" && plan != null && IsManyOrHigher(plan, KenosesMultipliers.Desant))
            {
                return 50;
            }
            return normalDrop;
        }

        private static bool AllowedForPlan(string defName, KenosesRaidPlan plan, int cat)
        {
            if (defName == SnowCrawlerDef)
            {
                return false; // Snow Crawler only appears through the winter replacement below.
            }
            if (TitanOnly.Contains(defName))
            {
                return plan != null && IsManyOrHigher(plan, cat);
            }
            return true;
        }

        private static string WeightedPick(List<string> candidates)
        {
            float total = 0f;
            for (int i = 0; i < candidates.Count; i++)
            {
                total += WeightOf(candidates[i]);
            }
            float roll = Rand.Value * total;
            string chosen = candidates[candidates.Count - 1];
            for (int i = 0; i < candidates.Count; i++)
            {
                roll -= WeightOf(candidates[i]);
                if (roll <= 0f)
                {
                    chosen = candidates[i];
                    break;
                }
            }
            return chosen;
        }

        /// <summary>Picks count weighted vehicle defNames from the pool (repeats allowed).</summary>
        public static List<string> Pick(KenosesVehiclePool pool, int count, string[] extraDefs = null, params KenosesVehiclePool[] extraPools)
        {
            List<string> candidates = new List<string>();
            AddPool(candidates, pool);
            if (extraPools != null)
            {
                for (int i = 0; i < extraPools.Length; i++)
                {
                    AddPool(candidates, extraPools[i]);
                }
            }
            if (extraDefs != null)
            {
                for (int i = 0; i < extraDefs.Length; i++)
                {
                    string dn = extraDefs[i];
                    if (VehicleAvailable(dn) && !candidates.Contains(dn))
                    {
                        candidates.Add(dn);
                    }
                }
            }
            List<string> result = new List<string>();
            if (candidates.Count == 0 || count <= 0)
            {
                return result;
            }
            for (int n = 0; n < count; n++)
            {
                result.Add(WeightedPick(candidates));
            }
            return result;
        }

        /// <summary>
        /// Picks count vehicles for a raid plan: Titan vehicles only at "Many"+ grade for the given
        /// multiplier category, and in winter biomes 65% of non-combat Moto/TyapLyap vehicles become Snow Crawlers.
        /// </summary>
        public static List<string> PickForPlan(Map map, KenosesRaidPlan plan, KenosesVehiclePool pool, int count, int multiplierCat, string[] extraDefs = null)
        {
            List<string> result = new List<string>();
            if (count <= 0)
            {
                return result;
            }
            List<string> candidates = new List<string>();
            string[] defs;
            if (Pools.TryGetValue(pool, out defs))
            {
                for (int i = 0; i < defs.Length; i++)
                {
                    string dn = defs[i];
                    if (VehicleAvailable(dn) && AllowedForPlan(dn, plan, multiplierCat) && !candidates.Contains(dn))
                    {
                        candidates.Add(dn);
                    }
                }
            }
            if (extraDefs != null)
            {
                for (int i = 0; i < extraDefs.Length; i++)
                {
                    string dn = extraDefs[i];
                    if (VehicleAvailable(dn) && AllowedForPlan(dn, plan, multiplierCat) && !candidates.Contains(dn))
                    {
                        candidates.Add(dn);
                    }
                }
            }
            if (candidates.Count == 0)
            {
                return result;
            }
            bool winterReplace = (pool == KenosesVehiclePool.Moto || pool == KenosesVehiclePool.TyapLyap)
                && IsWinterMap(map) && VehicleAvailable(SnowCrawlerDef);
            for (int n = 0; n < count; n++)
            {
                string chosen = WeightedPick(candidates);
                if (winterReplace && !CombatVehicles.Contains(chosen) && Rand.Chance(0.65f))
                {
                    chosen = SnowCrawlerDef;
                }
                result.Add(chosen);
            }
            return result;
        }

        private static void AddPool(List<string> candidates, KenosesVehiclePool pool)
        {
            string[] defs;
            if (!Pools.TryGetValue(pool, out defs))
            {
                return;
            }
            for (int i = 0; i < defs.Length; i++)
            {
                string dn = defs[i];
                if (VehicleAvailable(dn) && !TitanOnly.Contains(dn) && dn != SnowCrawlerDef && !candidates.Contains(dn))
                {
                    candidates.Add(dn);
                }
            }
        }

        private static readonly string[] VehiclePrefixes = { "VVE_", "AV_", "JAHV_", "JASV_", "HID_", "UV_", "HMV_", "SV_" };

        public static bool IsVehiclePawn(Pawn pawn)
        {
            if (pawn == null || pawn.def == null)
            {
                return false;
            }
            if (pawn.GetType().Name.IndexOf("VehiclePawn") >= 0)
            {
                return true;
            }
            string dn = pawn.def.defName;
            if (string.IsNullOrEmpty(dn))
            {
                return false;
            }
            if (dn == SnowCrawlerDef)
            {
                return true;
            }
            for (int i = 0; i < VehiclePrefixes.Length; i++)
            {
                if (dn.StartsWith(VehiclePrefixes[i]))
                {
                    return true;
                }
            }
            return false;
        }
    }

    /// <summary>
    /// Mega soldiers: gigantic, very fast-regenerating and almost unkillable.
    /// Implemented as Harmony patches on Human-race pawns of kind KN_MegaSoldier so no custom
    /// race defs/DLC genes are required.
    /// </summary>
    public static class KenosesMegaSoldier
    {
        public static bool IsMega(Pawn pawn)
        {
            return pawn != null && pawn.kindDef != null && pawn.kindDef.defName == "KN_MegaSoldier";
        }
    }

    [HarmonyPatch(typeof(Pawn), "PreApplyDamage")]
    public static class Patch_KenosesMegaSoldierDamage
    {
        private static void Postfix(Pawn __instance, ref DamageInfo dinfo, ref bool absorbed)
        {
            if (absorbed || !KenosesMegaSoldier.IsMega(__instance))
            {
                return;
            }
            dinfo.SetAmount(dinfo.Amount * 0.3f);
        }
    }

    [HarmonyPatch(typeof(Pawn), "Tick")]
    public static class Patch_KenosesMegaSoldierRegen
    {
        private static void Postfix(Pawn __instance)
        {
            if (!KenosesMegaSoldier.IsMega(__instance) || !__instance.IsHashIntervalTick(45))
            {
                return;
            }
            if (__instance.health == null || __instance.health.hediffSet == null)
            {
                return;
            }
            List<Hediff> hediffs = __instance.health.hediffSet.hediffs;
            float heal = 0.6f;
            for (int i = 0; i < hediffs.Count && heal > 0f; i++)
            {
                Hediff_Injury injury = hediffs[i] as Hediff_Injury;
                if (injury != null && !injury.IsPermanent())
                {
                    float amount = injury.Severity < heal ? injury.Severity : heal;
                    injury.Heal(amount);
                    heal -= amount;
                }
            }
        }
    }
}
