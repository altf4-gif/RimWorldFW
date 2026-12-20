using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace Kenoses
{
    /// <summary>Hobo raid (#11): unarmed humanlikes in orange prison jumpsuits.</summary>
    public static class KenosesHobo
    {
        private static readonly HashSet<int> HoboIds = new HashSet<int>();

        public static bool IsHobo(Pawn pawn)
        {
            return pawn != null && HoboIds.Contains(pawn.thingIDNumber);
        }

        public static void Spawn(KenosesRaidPlan plan, Faction faction, Map map, IntVec3 anchor, List<Pawn> pawns, IncidentParms parms)
        {
            if (plan == null || faction == null || map == null || pawns == null)
            {
                return;
            }
            int count = Mathf.Clamp(KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Hobo), 10, 500);
            List<PawnKindDef> kinds = new List<PawnKindDef>();
            try
            {
                foreach (PawnKindDef k in DefDatabase<PawnKindDef>.AllDefsListForReading)
                {
                    if (k == null || k.race == null || k.race.race == null || !k.race.race.Humanlike)
                    {
                        continue;
                    }
                    if (k.race.race.IsMechanoid || k.defName == null || k.defName.StartsWith("Mech_"))
                    {
                        continue;
                    }
                    if (k.race.race.Insect)
                    {
                        continue;
                    }
                    // Never pick creepjoiners (they cannot be generated for a raid request) or
                    // special pawn kinds with built-in abilities/xenotypes/mutations: an imp's
                    // burner ability AI crashes when its target line leaves the map.
                    if (k.GetType().Name.IndexOf("CreepJoiner", StringComparison.Ordinal) >= 0)
                    {
                        continue;
                    }
                    if (k.abilities != null && k.abilities.Count > 0)
                    {
                        continue;
                    }
                    if (k.xenotypeSet != null || k.mutant != null || k.isBoss || k.factionLeader)
                    {
                        continue;
                    }
                    if (k.defName.IndexOf("Creep", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        continue;
                    }
                    kinds.Add(k);
                }
            }
            catch
            {
            }
            PawnKindDef fallback = DefDatabase<PawnKindDef>.GetNamedSilentFail("KN_Conscript");
            if (kinds.Count == 0 && fallback != null)
            {
                kinds.Add(fallback);
            }
            ThingDef jumpsuit = DefDatabase<ThingDef>.GetNamedSilentFail("VAE_Apparel_Jumpsuit");
            ThingDef pants = DefDatabase<ThingDef>.GetNamedSilentFail("Apparel_Pants");
            ThingDef shirt = DefDatabase<ThingDef>.GetNamedSilentFail("Apparel_CollarShirt");
            ThingDef jumpsuitAlt = DefDatabase<ThingDef>.GetNamedSilentFail("Apparel_Pants");
            Color orange = new Color(1f, 0.42f, 0.04f);
            const int batchSize = 12;
            for (int index = 0; index < count; index += batchSize)
            {
                int end = Mathf.Min(count, index + batchSize);
                for (int n = index; n < end; n++)
                {
                    if (kinds.Count == 0)
                    {
                        break;
                    }
                    try
                    {
                        PawnKindDef kind = kinds[Rand.Range(0, kinds.Count)];
                        if (kind == null)
                        {
                            kind = fallback;
                        }
                        if (kind == null)
                        {
                            continue;
                        }
                        PawnGenerationRequest req = new PawnGenerationRequest(
                            kind, faction, PawnGenerationContext.NonPlayer, tile: map.Tile,
                            forceGenerateNewPawn: true, mustBeCapableOfViolence: true, canGeneratePawnRelations: false);
                        Pawn p = PawnGenerator.GeneratePawn(req);
                        if (p == null)
                        {
                            continue;
                        }
                        StripWeaponsAndArmor(p);
                        StripAbilities(p);
                        DressInJumpsuit(p, jumpsuit, pants, shirt, jumpsuitAlt, orange);
                        IntVec3 cell;
                        if (!TryFindHoboCell(map, anchor, out cell))
                        {
                            continue;
                        }
                        if (GenSpawn.Spawn(p, cell, map, Rot4.Random) != p)
                        {
                            p.Destroy(DestroyMode.Vanish);
                            continue;
                        }
                        HoboIds.Add(p.thingIDNumber);
                        pawns.Add(p);
                    }
                    catch (Exception ex)
                    {
                        Log.WarningOnce("[Kenoses] Hobo spawn failed: " + ex.Message, 0x4B484F53);
                    }
                }
            }
        }

        private static bool TryFindHoboCell(Map map, IntVec3 root, out IntVec3 cell)
        {
            cell = IntVec3.Invalid;
            if (map == null)
            {
                return false;
            }
            if (!root.IsValid)
            {
                root = map.Center;
            }
            IntVec3 clamped = new IntVec3(Mathf.Clamp(root.x, 2, map.Size.x - 3), 0, Mathf.Clamp(root.z, 2, map.Size.z - 3));
            Predicate<IntVec3> valid = c => c.InBounds(map) && c.Walkable(map) && !c.Fogged(map);
            for (int attempt = 0; attempt < 16; attempt++)
            {
                if (CellFinder.TryRandomClosewalkCellNear(clamped, map, 20, out cell, valid) && cell.InBounds(map))
                {
                    return true;
                }
            }
            foreach (IntVec3 c in GenRadial.RadialCellsAround(clamped, 22f, true))
            {
                if (c.InBounds(map) && c.Walkable(map))
                {
                    cell = c;
                    return true;
                }
            }
            if (CellFinder.TryFindRandomCell(map, c => c.InBounds(map) && c.Walkable(map), out cell))
            {
                return true;
            }
            return false;
        }

        private static void StripAbilities(Pawn p)
        {
            try
            {
                if (p == null || p.abilities == null)
                {
                    return;
                }
                List<Ability> abilities = new List<Ability>(p.abilities.AllAbilitiesForReading);
                for (int i = 0; i < abilities.Count; i++)
                {
                    if (abilities[i] != null && abilities[i].def != null)
                    {
                        p.abilities.RemoveAbility(abilities[i].def);
                    }
                }
            }
            catch
            {
            }
        }

        private static void StripWeaponsAndArmor(Pawn p)
        {
            try
            {
                if (p.equipment != null)
                {
                    p.equipment.DestroyAllEquipment(DestroyMode.Vanish);
                }
            }
            catch
            {
            }
            try
            {
                if (p.inventory != null)
                {
                    p.inventory.DestroyAll();
                }
            }
            catch
            {
            }
            try
            {
                if (p.apparel != null && p.apparel.WornApparel != null)
                {
                    List<Apparel> worn = new List<Apparel>(p.apparel.WornApparel);
                    for (int i = 0; i < worn.Count; i++)
                    {
                        if (worn[i] != null)
                        {
                            p.apparel.Remove(worn[i]);
                            worn[i].Destroy(DestroyMode.Vanish);
                        }
                    }
                }
            }
            catch
            {
            }
            try
            {
                p.style = null;
            }
            catch
            {
            }
        }

        private static void DressInJumpsuit(Pawn p, ThingDef jumpsuit, ThingDef pants, ThingDef shirt, ThingDef unused, Color orange)
        {
            if (p.apparel == null)
            {
                return;
            }
            try
            {
                if (jumpsuit != null)
                {
                    Apparel a = MakeApparel(jumpsuit, orange);
                    if (a != null)
                    {
                        p.apparel.Wear(a, true, false);
                        if (p.apparel.WornApparel != null && p.apparel.WornApparel.Contains(a))
                        {
                            return;
                        }
                        if (!a.Destroyed)
                        {
                            a.Destroy(DestroyMode.Vanish);
                        }
                    }
                }
                if (pants != null)
                {
                    Apparel a = MakeApparel(pants, orange);
                    if (a != null)
                    {
                        p.apparel.Wear(a, true, false);
                        if (p.apparel.WornApparel == null || !p.apparel.WornApparel.Contains(a))
                        {
                            if (!a.Destroyed)
                            {
                                a.Destroy(DestroyMode.Vanish);
                            }
                        }
                    }
                }
                if (shirt != null)
                {
                    Apparel b = MakeApparel(shirt, orange);
                    if (b != null)
                    {
                        p.apparel.Wear(b, true, false);
                        if (p.apparel.WornApparel == null || !p.apparel.WornApparel.Contains(b))
                        {
                            if (!b.Destroyed)
                            {
                                b.Destroy(DestroyMode.Vanish);
                            }
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private static Apparel MakeApparel(ThingDef def, Color color)
        {
            if (def == null)
            {
                return null;
            }
            ThingDef stuff = def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null;
            Apparel a = ThingMaker.MakeThing(def, stuff) as Apparel;
            if (a != null)
            {
                TryColor(a, color);
            }
            return a;
        }

        private static void TryColor(Thing thing, Color color)
        {
            try
            {
                CompColorable comp = thing.TryGetComp<CompColorable>();
                if (comp != null)
                {
                    // Recolor() only works with a desired color set; SetColor() clears desiredColor.
                    comp.DesiredColor = color;
                    comp.Recolor();
                }
            }
            catch
            {
            }
        }
    }

    /// <summary>Centralised chemical protection (#27): gas masks + tox packs for everyone except hobos.</summary>
    public static class KenosesGear
    {
        private static readonly HashSet<int> ChemMaps = new HashSet<int>();

        public static void MarkChemMap(Map map, bool active)
        {
            if (map == null)
            {
                return;
            }
            if (active)
            {
                ChemMaps.Add(map.uniqueID);
            }
            else
            {
                ChemMaps.Remove(map.uniqueID);
            }
        }

        public static bool IsChemMap(Map map)
        {
            return map != null && ChemMaps.Contains(map.uniqueID);
        }

        public static void ApplyToMap(Map map, Faction faction)
        {
            if (map == null || faction == null || !IsChemMap(map))
            {
                return;
            }
            try
            {
                List<Pawn> pawns = map.mapPawns.PawnsInFaction(faction);
                for (int i = 0; i < pawns.Count; i++)
                {
                    ProtectFromChem(pawns[i]);
                }
            }
            catch
            {
            }
        }

        public static void ProtectFromChem(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.RaceProps == null || !pawn.RaceProps.Humanlike)
            {
                return;
            }
            if (KenosesVehiclePools.IsVehiclePawn(pawn) || KenosesHobo.IsHobo(pawn))
            {
                return;
            }
            try
            {
                // Chemists already wear gas masks / tox packs as their uniform (see KN_ChemTrooper);
                // for everyone else we add protection and swap out any conflicting head/back gear.
                WearOverride(pawn, "Apparel_GasMask");
                WearOverride(pawn, "Apparel_PackTox");
            }
            catch
            {
            }
        }

        private static void WearOverride(Pawn pawn, string defName)
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null || pawn.apparel == null || def.apparel == null)
            {
                return;
            }
            try
            {
                foreach (Apparel worn in pawn.apparel.WornApparel)
                {
                    if (worn != null && worn.def == def)
                    {
                        return;
                    }
                }
                // Remove worn items that conflict with this one (helmet vs gas mask, ammo pack vs tox pack).
                List<Apparel> conflicts = new List<Apparel>();
                foreach (Apparel worn in pawn.apparel.WornApparel)
                {
                    if (worn == null || worn.def == null)
                    {
                        continue;
                    }
                    bool conflict = false;
                    try
                    {
                        conflict = !ApparelUtility.CanWearTogether(worn.def, def, pawn.RaceProps.body);
                    }
                    catch
                    {
                        conflict = false;
                    }
                    if (conflict)
                    {
                        conflicts.Add(worn);
                    }
                }
                for (int i = 0; i < conflicts.Count; i++)
                {
                    Apparel worn = conflicts[i];
                    if (worn == null)
                    {
                        continue;
                    }
                    try
                    {
                        pawn.apparel.Remove(worn);
                    }
                    catch
                    {
                    }
                    try
                    {
                        if (!worn.Destroyed)
                        {
                            worn.Destroy(DestroyMode.Vanish);
                        }
                    }
                    catch
                    {
                    }
                }
                Apparel item = ThingMaker.MakeThing(def, null) as Apparel;
                if (item == null)
                {
                    return;
                }
                pawn.apparel.Wear(item, true, false);
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[Kenoses] Chem gear swap failed for " + pawn.LabelShort + ": " + ex.Message, 0x4B434847);
            }
        }
    }

    /// <summary>Snipers (#9) drop in pods at random spots around the colony.</summary>
    public static class KenosesMarksmanDrop
    {
        public static void Drop(KenosesRaidPlan plan, Faction faction, Map map, IntVec3 anchor)
        {
            if (plan == null || faction == null || map == null)
            {
                return;
            }
            int total = Mathf.Clamp(KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Snipers), 1, 80);
            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("KN_Marksman");
            if (kind == null)
            {
                return;
            }
            int perPod = 2;
            int pods = Mathf.CeilToInt(total / (float)perPod);
            List<Pawn> allDropped = new List<Pawn>();
            String[] kinds = { "KN_Marksman" };
            for (int pod = 0; pod < pods; pod++)
            {
                IntVec3 center;
                if (!TryFindDropCell(map, pod, out center))
                {
                    center = anchor.IsValid ? anchor : map.Center;
                }
                List<Thing> things = new List<Thing>();
                for (int k = 0; k < perPod && pod * perPod + k < total; k++)
                {
                    try
                    {
                        PawnGenerationRequest req = new PawnGenerationRequest(
                            kind, faction, PawnGenerationContext.NonPlayer, tile: map.Tile,
                            forceGenerateNewPawn: true, mustBeCapableOfViolence: true);
                        Pawn p = PawnGenerator.GeneratePawn(req);
                        if (p == null)
                        {
                            continue;
                        }
                        things.Add(p);
                        allDropped.Add(p);
                    }
                    catch
                    {
                    }
                }
                if (things.Count > 0)
                {
                    try
                    {
                        KenosesAirdrop.DropParatroopers(things, map, center, 5);
                    }
                    catch (Exception ex)
                    {
                        Log.WarningOnce("[Kenoses] Sniper pod drop failed: " + ex.Message, 0x4B445250);
                    }
                }
            }
            if (allDropped.Count > 0)
            {
                try
                {
                    LordJob_AssaultColony job = KenosesRaidGoals.CreateAssaultJob(faction, map);
                    LordMaker.MakeNewLord(faction, job, map, allDropped);
                }
                catch
                {
                }
            }
            Log.Message("[Kenoses] Sniper paratroopers: " + allDropped.Count + " marksmen in " + pods + " drop groups");
        }

        private static bool TryFindDropCell(Map map, int salt, out IntVec3 cell)
        {
            cell = IntVec3.Invalid;
            Vector3 colony = KenosesStrikeTargets.ColonyCenter(map);
            for (int attempt = 0; attempt < 30; attempt++)
            {
                int x = Rand.RangeInclusive(10, map.Size.x - 11);
                int z = Rand.RangeInclusive(10, map.Size.z - 11);
                IntVec3 c = new IntVec3(x, 0, z);
                if (!c.InBounds(map) || c.Fogged(map) || !c.Walkable(map))
                {
                    continue;
                }
                float dist = Vector3.Distance(c.ToVector3Shifted(), colony);
                if (dist < 12f || dist > 55f)
                {
                    continue;
                }
                if (c.Roofed(map) || c.GetTerrain(map).IsWater)
                {
                    continue;
                }
                cell = c;
                return true;
            }
            return false;
        }
    }

    /// <summary>Shared sabotage targeting: grenadiers (#7) and RPG troopers (#30) attack player buildings.</summary>
    public static class KenosesSabotage
    {
        public static bool IsSaboteur(Pawn pawn)
        {
            if (pawn == null || pawn.kindDef == null || pawn.kindDef.defName == null)
            {
                return false;
            }
            return pawn.kindDef.defName == "KN_Grenadier" || pawn.kindDef.defName == "KN_RPG";
        }

        public static bool TryGiveSabotageJob(Pawn pawn, out Job job)
        {
            job = null;
            Map map = pawn != null ? pawn.Map : null;
            if (pawn == null || map == null || Faction.OfPlayer == null)
            {
                return false;
            }
            bool rpg = pawn.kindDef.defName == "KN_RPG";
            float range = rpg ? 32f : 13f;
            Thing best = null;
            float bestScore = float.MaxValue;
            try
            {
                IntVec3 pos = pawn.Position;
                int r = Mathf.CeilToInt(range);
                for (int dx = -r; dx <= r; dx += 2)
                {
                    for (int dz = -r; dz <= r; dz += 2)
                    {
                        IntVec3 c = new IntVec3(pos.x + dx, 0, pos.z + dz);
                        if (!c.InBounds(map) || c.Fogged(map))
                        {
                            continue;
                        }
                        List<Thing> things = map.thingGrid.ThingsListAt(c);
                        for (int i = 0; i < things.Count; i++)
                        {
                            Thing t = things[i];
                            if (!IsValidTarget(t, map))
                            {
                                continue;
                            }
                            float d = c.DistanceTo(pos);
                            if (d > range || d < 2.5f)
                            {
                                continue;
                            }
                            if (best != null && d >= bestScore)
                            {
                                continue;
                            }
                            if (!GenSight.LineOfSight(pos, c, map, true))
                            {
                                continue;
                            }
                            best = t;
                            bestScore = d;
                        }
                    }
                }
            }
            catch
            {
            }
            if (best == null)
            {
                return false;
            }
            try
            {
                job = JobMaker.MakeJob(JobDefOf.AttackStatic, best);
                job.maxNumStaticAttacks = 4;
                job.endIfCantShootTargetFromCurPos = true;
            }
            catch
            {
                job = null;
                return false;
            }
            return true;
        }

        public static bool IsValidTarget(Thing t, Map map)
        {
            if (t == null || t.Destroyed || t.Faction != Faction.OfPlayer)
            {
                return false;
            }
            Building b = t as Building;
            if (b != null)
            {
                if (b.def == null || b.def.building == null)
                {
                    return false;
                }
                if (b.def.building.isNaturalRock || b.def.building.isResourceRock)
                {
                    return false;
                }
                return true;
            }
            Plant plant = t as Plant;
            if (plant != null && plant.def != null && plant.def.plant != null && (plant.def.plant.Sowable || plant.def.plant.Harvestable))
            {
                IntVec3 c = plant.Position;
                if (c.InBounds(map) && map.areaManager != null && map.areaManager.Home != null && map.areaManager.Home[c])
                {
                    return true;
                }
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(JobGiver_AIFightEnemy), "TryGiveJob")]
    public static class Patch_KenosesSabotageGiver
    {
        private static bool Prefix(Pawn pawn, ref Job __result)
        {
            try
            {
                if (pawn != null && KenosesSabotage.IsSaboteur(pawn))
                {
                    Job job;
                    if (KenosesSabotage.TryGiveSabotageJob(pawn, out job))
                    {
                        __result = job;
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

    /// <summary>Destruction scale (#10): budget derived from the number of raiders.</summary>
    public static class KenosesDestruction
    {
        public static int TotalRaiders(KenosesRaidPlan plan)
        {
            if (plan == null)
            {
                return 0;
            }
            int sum = 0;
            try
            {
                sum += KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Infantry);
            }
            catch
            {
            }
            return sum;
        }

        public static bool IsMassiveRaid(KenosesRaidPlan plan)
        {
            if (plan == null)
            {
                return false;
            }
            try
            {
                int inf = KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Infantry);
                if (inf >= 100)
                {
                    return true;
                }
                if (plan.Has(KenosesConstants.BaseHobo))
                {
                    int hobo = KenosesMultipliers.RollCountForPlan(plan, KenosesMultipliers.Hobo);
                    if (hobo >= 100)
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
    }

    /// <summary>Beast raid (#19): manhunting Kenoses beasts never attack Kenoses pawns.</summary>
    [HarmonyPatch(typeof(MentalState_Manhunter), "ForceHostileTo", new Type[] { typeof(Thing) })]
    public static class Patch_KenosesManhunterHostilityThing
    {
        private static bool Prefix(Thing t, ref bool __result)
        {
            if (t is Pawn p && KenosesRaids.IsKenoses(p.Faction))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(MentalState_Manhunter), "ForceHostileTo", new Type[] { typeof(Faction) })]
    public static class Patch_KenosesManhunterHostilityFaction
    {
        private static bool Prefix(Faction f, ref bool __result)
        {
            if (KenosesRaids.IsKenoses(f))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }
}
