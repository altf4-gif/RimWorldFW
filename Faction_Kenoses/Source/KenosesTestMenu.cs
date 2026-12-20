using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Kenoses
{
    /// <summary>
    /// Developer test menu for the Kenoses mod (teleport, raid constructor, expansion, pawns/vehicles,
    /// world/integrations and state/debug tabs). Draws only while Prefs.DevMode is enabled.
    /// Opened from the shared FoI Core dev hub (G+2).
    /// </summary>
    public class Dialog_KenosesTestMenu : Window
    {
        private const float TabBarHeight = 42f;
        private const float FooterHeight = 28f;
        private static readonly string[] TabKeys =
        {
            "KN_TestMenu_TabTeleport",
            "KN_TestMenu_TabRaids",
            "KN_TestMenu_TabExpansion",
            "KN_TestMenu_TabPawns",
            "KN_TestMenu_TabWorld",
            "KN_TestMenu_TabStatus"
        };
        // "HQ of bases" (G+2): the main base raids 1-4 and 10 are shown in their own section above the rest.
        private static readonly int[] HqChoiceIds = { 1, 2, 3, 4, 10 };
        private static readonly int[] BaseChoiceIds = { 16, 17, 18, 19, 20, 21 };
        private static readonly int[] ModifierChoiceIds = { 5, 6, 7, 8, 9, 11, 12, 13, 14, 15, 24, 25, 26, 27, 28, 29, 30 };
        private static readonly float[] PointPresets = { 300f, 500f, 800f, 1200f, 2000f };

        private int tabIndex;
        private Vector2 scroll;
        private string statusLine = "";
        private readonly List<string> logLines = new List<string>();

        // teleport
        private Caravan manualCaravan;

        // raids
        private readonly List<int> selectedBases = new List<int> { KenosesConstants.BaseLineAssault };
        private readonly HashSet<int> selectedMods = new HashSet<int>();
        private readonly int[] multiplierChoices = CreateAutoMultipliers();
        private readonly bool[] shamanSelected = new bool[KenosesShamanEvents.EventCount];
        private float raidPoints = 500f;
        private bool forceIneligible;
        private bool allowNightDeferral = true;
        private int raidMapUniqueId = -1;

        // expansion / world
        private bool ignoreCaps;
        private string confirmAction;

        public override Vector2 InitialSize
        {
            get { return new Vector2(1060f, 740f); }
        }

        public Dialog_KenosesTestMenu()
        {
            optionalTitle = "KN_TestMenu_Title".Translate().ToString();
            doWindowBackground = true;
            drawShadow = true;
            closeOnAccept = false;
            closeOnCancel = true;
            closeOnClickedOutside = false;
            absorbInputAroundWindow = false;
            forcePause = false;
            onlyDrawInDevMode = true;
            draggable = true;
        }

        // ------------------------------------------------------------------ window plumbing

        public override void DoWindowContents(Rect inRect)
        {
            if (!Prefs.DevMode)
            {
                Close();
                return;
            }
            try
            {
                DrawTabs(new Rect(0f, 0f, inRect.width, TabBarHeight));
                Rect contentRect = new Rect(0f, TabBarHeight + 4f, inRect.width, inRect.height - TabBarHeight - FooterHeight - 10f);
                Widgets.DrawMenuSection(contentRect);
                Rect inner = contentRect.ContractedBy(6f);
                float viewHeight = EstimateContentHeight(inner.width);
                Rect viewRect = new Rect(0f, 0f, inner.width - 20f, Mathf.Max(inner.height - 4f, viewHeight));
                Widgets.BeginScrollView(inner, ref scroll, viewRect);
                Listing_Standard list = new Listing_Standard();
                list.Begin(viewRect);
                list.ColumnWidth = viewRect.width;
                switch (tabIndex)
                {
                    case 0: DrawTeleportTab(list); break;
                    case 1: DrawRaidsTab(list); break;
                    case 2: DrawExpansionTab(list); break;
                    case 3: DrawPawnsTab(list); break;
                    case 4: DrawWorldTab(list); break;
                    case 5: DrawStatusTab(list); break;
                }
                list.End();
                Widgets.EndScrollView();
                Rect statusRect = new Rect(0f, inRect.height - FooterHeight + 2f, inRect.width, FooterHeight);
                Widgets.Label(statusRect, statusLine);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[Kenoses] Test menu draw error: " + ex, 0x4B4ED704);
                Widgets.Label(new Rect(8f, 8f, inRect.width - 16f, 40f), "ERROR: " + ex.Message);
            }
        }

        private void DrawTabs(Rect rect)
        {
            int n = TabKeys.Length;
            float w = (rect.width - (n - 1) * 4f) / n;
            for (int i = 0; i < n; i++)
            {
                Rect r = new Rect(i * (w + 4f), rect.y, w, rect.height - 4f);
                bool active = tabIndex == i;
                if (active)
                {
                    Widgets.DrawHighlightSelected(r);
                }
                if (Widgets.ButtonText(r, TabKeys[i].Translate().ToString(), drawBackground: !active))
                {
                    if (tabIndex != i)
                    {
                        tabIndex = i;
                        scroll = Vector2.zero;
                        confirmAction = null;
                    }
                }
            }
        }

        private float EstimateContentHeight(float width)
        {
            int objects = 0;
            if (tabIndex == 0 && Find.WorldObjects != null)
            {
                objects = Find.WorldObjects.AllWorldObjects.Count;
            }
            switch (tabIndex)
            {
                case 0: return 260f + objects * 32f;
                case 1:
                {
                    KenosesWorldComp comp = Find.World != null ? Find.World.GetComponent<KenosesWorldComp>() : null;
                    // Must cover the whole raids tab: base picker, modifiers, multiplier block,
                    // preview, target/points controls and the launch buttons at the bottom.
                    int baseRows = (BaseChoiceIds.Length + 1) / 2 + (HqChoiceIds.Length + 1) / 2;
                    int modRows = (ModifierChoiceIds.Length + 1) / 2;
                    float height = 90f
                        + baseRows * 28f + 30f
                        + modRows * 28f + 30f
                        + (KenosesMultipliers.Count + 1) * 28f + 60f
                        + 190f
                        + 260f
                        + 110f;
                    return height + (comp != null ? comp.DebugPendingRaids.Count * 30f : 0f);
                }
                case 2: return 560f + objects * 30f;
                case 3: return 360f;
                case 4: return 760f + objects * 28f;
                case 5:
                {
                    KenosesWorldComp comp = Find.World != null ? Find.World.GetComponent<KenosesWorldComp>() : null;
                    return 640f + (comp != null ? comp.DebugPendingRaids.Count * 30f : 0f) + logLines.Count * 26f;
                }
                default: return 900f;
            }
        }

        private static string YesNo(bool value)
        {
            return (value ? "KN_TestMenu_Yes" : "KN_TestMenu_No").Translate().ToString();
        }

        private void SetStatus(string text)
        {
            statusLine = text;
            if (!string.IsNullOrEmpty(text))
            {
                logLines.Add(text);
                while (logLines.Count > 14)
                {
                    logLines.RemoveAt(0);
                }
            }
        }

        private static string TranslateError(string code)
        {
            if (code == null)
            {
                return "";
            }
            switch (code)
            {
                case "NO_CARAVAN": return "KN_TestMenu_Err_NoCaravan".Translate().ToString();
                case "NO_PAWNS": return "KN_TestMenu_Err_NoPawns".Translate().ToString();
                case "NO_TARGET": return "KN_TestMenu_Err_NoTarget".Translate().ToString();
                case "NO_MAP": return "KN_TestMenu_Err_NoMap".Translate().ToString();
                case "NO_TILE": return "KN_TestMenu_Err_NoTile".Translate().ToString();
                case "NO_ROOMS_LAYER": return "KN_TestMenu_Err_NoRoomsLayer".Translate().ToString();
                case "NO_FACTION": return "KN_TestMenu_Err_NoFaction".Translate().ToString();
                case "NO_INCIDENT": return "KN_TestMenu_Err_NoIncident".Translate().ToString();
                case "INELIGIBLE_ARMORED": return "KN_TestMenu_Raids_Err_IneligibleArmored".Translate().ToString();
                case "INELIGIBLE_STRIKE": return "KN_TestMenu_Raids_Err_IneligibleStrike".Translate().ToString();
                case "NO_ROBOTS": return "KN_TestMenu_Raids_Err_NO_ROBOTS".Translate().ToString();
                default: return "KN_TestMenu_Err_Generic".Translate(code).ToString();
            }
        }

        private static int[] CreateAutoMultipliers()
        {
            int[] arr = new int[KenosesMultipliers.Count];
            for (int i = 0; i < arr.Length; i++)
            {
                arr[i] = -1;
            }
            return arr;
        }

        private static string BuildBaseTooltip(int id)
        {
            string tip = ("KN_TestMenu_Raids_BaseTip_" + id).Translate().ToString();
            return tip + "\n" + "KN_TestMenu_Raids_WeightTip".Translate(KenosesRaids.BaseWeightOf(id).ToString("0")).ToString();
        }

        private static string BuildModifierTooltip(int id)
        {
            string tip = ("KN_TestMenu_Raids_ModTip_" + id).Translate().ToString();
            return tip + "\n" + "KN_TestMenu_Raids_WeightTip".Translate(KenosesRaids.ModifierWeightOf(id).ToString("0")).ToString();
        }

        private static void DrawButtonRow(Listing_Standard list, string[] labels, Action<int> onClick, Func<int, bool> isActive = null, float height = 30f)
        {
            Rect row = list.GetRect(height);
            float gap = 4f;
            int n = labels.Length;
            if (n == 0)
            {
                return;
            }
            float w = (row.width - gap * (n - 1)) / n;
            for (int i = 0; i < n; i++)
            {
                Rect r = new Rect(row.x + i * (w + gap), row.y, w, row.height);
                bool active = isActive != null && isActive(i);
                if (active)
                {
                    Widgets.DrawHighlightSelected(r);
                }
                if (Widgets.ButtonText(r, labels[i], drawBackground: !active))
                {
                    onClick(i);
                }
            }
        }

        private static string LabelFor(WorldObject wo)
        {
            if (wo == null)
            {
                return "?";
            }
            string label = wo.Label;
            if (label.NullOrEmpty() && wo.def != null)
            {
                label = wo.def.label;
            }
            Settlement s = wo as Settlement;
            if (s != null)
            {
                label += " (#" + s.ID + ")";
                if (KenosesWorldUtility.IsRoomsTile(s.Tile))
                {
                    label += " " + "KN_TestMenu_RoomsSuffix".Translate().ToString();
                }
            }
            return label;
        }

        // ------------------------------------------------------------------ teleport tab

        private Caravan ResolveCaravan()
        {
            Caravan selected = KenosesDebugActions.GetWorldSelectedCaravan();
            if (selected != null)
            {
                return selected;
            }
            if (manualCaravan != null && manualCaravan.Spawned && manualCaravan.Faction == Faction.OfPlayer)
            {
                return manualCaravan;
            }
            manualCaravan = null;
            return null;
        }

        private void DrawTeleportTab(Listing_Standard list)
        {
            list.Label("KN_TestMenu_Teleport_Hint".Translate().ToString());
            Caravan caravan = ResolveCaravan();
            List<Pawn> pawns = KenosesDebugActions.GetSelectedPlayerPawns();
            list.Label(caravan != null
                ? "KN_TestMenu_SelectedCaravan".Translate(caravan.Label).ToString()
                : "KN_TestMenu_NoCaravan".Translate().ToString());
            list.Label("KN_TestMenu_PawnsSelected".Translate(pawns.Count).ToString());
            List<Caravan> playerCaravans = KenosesDebugActions.GetPlayerCaravans();
            if (playerCaravans.Count > 0)
            {
                for (int start = 0; start < playerCaravans.Count && start < 16; start += 4)
                {
                    int rowCount = Mathf.Min(4, playerCaravans.Count - start);
                    Rect row = list.GetRect(28f);
                    float w = (row.width - 4f * (rowCount - 1)) / rowCount;
                    for (int c = 0; c < rowCount; c++)
                    {
                        Caravan pc = playerCaravans[start + c];
                        Rect r = new Rect(row.x + c * (w + 4f), row.y, w, row.height);
                        bool active = caravan == pc;
                        if (active)
                        {
                            Widgets.DrawHighlightSelected(r);
                        }
                        string cLabel = pc.Label + " (" + pc.PawnsListForReading.Count + ")";
                        if (Widgets.ButtonText(r, cLabel, drawBackground: !active))
                        {
                            manualCaravan = pc;
                        }
                    }
                }
            }
            list.GetRect(4f);
            Faction faction = KenosesDebugActions.KenosesFaction;
            if (faction == null)
            {
                list.Label("KN_TestMenu_Err_NoFaction".Translate().ToString());
                return;
            }
            if (Find.WorldObjects == null)
            {
                return;
            }

            List<Settlement> capitals = new List<Settlement>();
            List<Settlement> cities = new List<Settlement>();
            List<Settlement> provinces = new List<Settlement>();
            List<WorldObject> outposts = new List<WorldObject>();
            List<WorldObject> ruins = new List<WorldObject>();
            List<WorldObject> all = Find.WorldObjects.AllWorldObjects;
            for (int i = 0; i < all.Count; i++)
            {
                WorldObject wo = all[i];
                if (wo == null)
                {
                    continue;
                }
                if (wo.def != null && wo.def.defName == "AM_CustomSite")
                {
                    ruins.Add(wo);
                    continue;
                }
                if (wo.Faction != faction)
                {
                    continue;
                }
                Settlement s = wo as Settlement;
                if (s != null)
                {
                    SettlementTier tier = KenosesWorldUtility.GetTier(s);
                    if (tier == SettlementTier.Capital) capitals.Add(s);
                    else if (tier == SettlementTier.City) cities.Add(s);
                    else if (tier == SettlementTier.Province) provinces.Add(s);
                }
                else if (wo is WorldObject_KenosesOutpost)
                {
                    outposts.Add(wo);
                }
            }

            PlanetLayer roomsLayer = KenosesWorldUtility.GetRoomsLayer();
            if (roomsLayer != null && list.ButtonText("KN_TestMenu_TeleportRandomRooms".Translate().ToString()))
            {
                string err;
                PlanetTile randomTile;
                if (caravan == null)
                {
                    SetStatus(TranslateError("NO_CARAVAN"));
                }
                else if (!KenosesWorldUtility.TryFindRandomValidTile(roomsLayer, out randomTile))
                {
                    SetStatus(TranslateError("NO_TILE"));
                }
                else if (!KenosesDebugActions.TeleportCaravanToTile(caravan, randomTile, out err))
                {
                    SetStatus(TranslateError(err));
                }
                else
                {
                    SetStatus("KN_TestMenu_RoomsRandomOk".Translate(caravan.Label).ToString());
                }
            }

            DrawTeleportGroup(list, "KN_TestMenu_Capitals".Translate(capitals.Count).ToString(), capitals, caravan, pawns);
            DrawTeleportGroup(list, "KN_TestMenu_Cities".Translate(cities.Count).ToString(), cities, caravan, pawns);
            DrawTeleportGroup(list, "KN_TestMenu_Provinces".Translate(provinces.Count).ToString(), provinces, caravan, pawns);
            DrawTeleportGroup(list, "KN_TestMenu_Outposts".Translate(outposts.Count).ToString(), outposts, caravan, pawns);
            DrawTeleportGroup(list, "KN_TestMenu_Ruins".Translate(ruins.Count).ToString(), ruins, caravan, pawns);
        }

        private void DrawTeleportGroup(Listing_Standard list, string title, List<Settlement> items, Caravan caravan, List<Pawn> pawns)
        {
            list.Label(title);
            if (items == null || items.Count == 0)
            {
                list.Label("  " + "KN_TestMenu_NoObjects".Translate().ToString());
                return;
            }
            for (int i = 0; i < items.Count; i++)
            {
                DrawTeleportRow(list, items[i], LabelFor(items[i]), caravan, pawns);
            }
            list.GetRect(4f);
        }

        private void DrawTeleportGroup(Listing_Standard list, string title, List<WorldObject> items, Caravan caravan, List<Pawn> pawns)
        {
            list.Label(title);
            if (items == null || items.Count == 0)
            {
                list.Label("  " + "KN_TestMenu_NoObjects".Translate().ToString());
                return;
            }
            for (int i = 0; i < items.Count; i++)
            {
                DrawTeleportRow(list, items[i], LabelFor(items[i]), caravan, pawns);
            }
            list.GetRect(4f);
        }

        private void DrawTeleportRow(Listing_Standard list, WorldObject wo, string label, Caravan caravan, List<Pawn> pawns)
        {
            Rect row = list.GetRect(30f);
            MapParent parent = wo as MapParent;
            float btnW = 132f;
            int btnCount = parent != null ? (pawns.Count > 0 ? 3 : 2) : 1;
            float buttonsW = btnW * btnCount + 4f * (btnCount - 1) + 4f;
            Rect labelRect = new Rect(row.x, row.y, Mathf.Max(80f, row.width - buttonsW), row.height);
            Widgets.Label(labelRect, label);
            float x = row.xMax - buttonsW + 4f;
            if (Widgets.ButtonText(new Rect(x, row.y, btnW, row.height - 2f), "KN_TestMenu_TeleportBtn".Translate().ToString()))
            {
                string err;
                if (caravan == null)
                {
                    SetStatus(TranslateError("NO_CARAVAN"));
                }
                else if (KenosesDebugActions.TeleportCaravan(caravan, wo, out err))
                {
                    SetStatus("KN_TestMenu_TeleportOk".Translate(caravan.Label, wo.Label).ToString());
                }
                else
                {
                    SetStatus(TranslateError(err));
                }
            }
            x += btnW + 4f;
            if (parent != null)
            {
                if (Widgets.ButtonText(new Rect(x, row.y, btnW, row.height - 2f), "KN_TestMenu_EnterBtn".Translate().ToString()))
                {
                    string err;
                    if (caravan == null)
                    {
                        SetStatus(TranslateError("NO_CARAVAN"));
                    }
                    else if (KenosesDebugActions.EnterWithCaravan(caravan, parent, out err))
                    {
                        SetStatus("KN_TestMenu_EnterOk".Translate(wo.Label).ToString());
                    }
                    else
                    {
                        SetStatus(TranslateError(err));
                    }
                }
                x += btnW + 4f;
                if (pawns.Count > 0 && Widgets.ButtonText(new Rect(x, row.y, btnW, row.height - 2f), "KN_TestMenu_PawnsBtn".Translate().ToString()))
                {
                    string err;
                    int moved = KenosesDebugActions.TeleportSelectedPawnsToMap(parent, out err);
                    if (moved > 0)
                    {
                        SetStatus("KN_TestMenu_TeleportPawnsOk".Translate(moved, wo.Label).ToString());
                    }
                    else
                    {
                        SetStatus(TranslateError(err));
                    }
                }
            }
        }

        // ------------------------------------------------------------------ raids tab

        private List<Map> GetTargetMaps()
        {
            List<Map> maps = new List<Map>();
            if (Find.Maps == null)
            {
                return maps;
            }
            for (int i = 0; i < Find.Maps.Count; i++)
            {
                Map m = Find.Maps[i];
                if (m != null && (m.IsPlayerHome || (m.mapPawns != null && m.mapPawns.FreeColonistsSpawnedCount > 0)))
                {
                    maps.Add(m);
                }
            }
            if (maps.Count == 0 && Find.CurrentMap != null)
            {
                maps.Add(Find.CurrentMap);
            }
            return maps;
        }

        private Map ResolveRaidMap()
        {
            List<Map> maps = GetTargetMaps();
            if (raidMapUniqueId >= 0)
            {
                for (int i = 0; i < maps.Count; i++)
                {
                    if (maps[i].uniqueID == raidMapUniqueId)
                    {
                        return maps[i];
                    }
                }
            }
            if (Find.CurrentMap != null)
            {
                return Find.CurrentMap;
            }
            return maps.Count > 0 ? maps[0] : null;
        }

        private static string MapLabel(Map map)
        {
            if (map == null)
            {
                return "?";
            }
            if (map.Parent != null)
            {
                return map.Parent.Label;
            }
            return "map#" + map.uniqueID;
        }

        private void DrawBasePickerRows(Listing_Standard list, int[] ids)
        {
            int rows = (ids.Length + 1) / 2;
            for (int rowIdx = 0; rowIdx < rows; rowIdx++)
            {
                Rect row = list.GetRect(28f);
                float w = (row.width - 4f) / 2f;
                for (int col = 0; col < 2; col++)
                {
                    int idx = rowIdx * 2 + col;
                    if (idx >= ids.Length)
                    {
                        continue;
                    }
                    int id = ids[idx];
                    Rect r = new Rect(row.x + col * (w + 4f), row.y, w, row.height - 2f);
                    bool active = selectedBases.Contains(id);
                    if (active)
                    {
                        Widgets.DrawHighlightSelected(r);
                    }
                    string label = ("KN_TestMenu_Raids_Base_" + id).Translate().ToString()
                        + " [" + KenosesRaids.BaseWeightOf(id).ToString("0") + "]";
                    bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                    if (Widgets.ButtonText(r, (active ? "\u2713 " : "") + label, drawBackground: !active))
                    {
                        if (shift)
                        {
                            if (selectedBases.Contains(id))
                            {
                                if (selectedBases.Count > 1)
                                {
                                    selectedBases.Remove(id);
                                }
                            }
                            else
                            {
                                selectedBases.Add(id);
                            }
                        }
                        else
                        {
                            selectedBases.Clear();
                            selectedBases.Add(id);
                        }
                    }
                    TooltipHandler.TipRegion(r, BuildBaseTooltip(id));
                }
            }
        }

        private void DrawRaidsTab(Listing_Standard list)
        {
            Faction faction = KenosesDebugActions.KenosesFaction;
            KenosesWorldComp comp = Find.World != null ? Find.World.GetComponent<KenosesWorldComp>() : null;
            Map targetMap = ResolveRaidMap();

            // Step 1 (HQ of bases, G+2): the main base raids 1-4 and 10 are listed first, in a dedicated
            // section above all other base types.
            list.Label("KN_TestMenu_Raids_Step1Hq".Translate().ToString());
            DrawBasePickerRows(list, HqChoiceIds);
            list.GetRect(4f);
            // Step 1b: remaining base raid kinds (click = single, Shift+click = combine several base kinds).
            list.Label("KN_TestMenu_Raids_Step1".Translate().ToString());
            DrawBasePickerRows(list, BaseChoiceIds);
            list.Label("KN_TestMenu_Raids_BasesHint".Translate().ToString());
            list.GetRect(6f);

            // Step 2: modifiers.
            list.Label("KN_TestMenu_Raids_Step2".Translate().ToString());
            int modRows = (ModifierChoiceIds.Length + 1) / 2;
            for (int rowIdx = 0; rowIdx < modRows; rowIdx++)
            {
                Rect row = list.GetRect(28f);
                float w = (row.width - 4f) / 2f;
                for (int col = 0; col < 2; col++)
                {
                    int idx = rowIdx * 2 + col;
                    if (idx >= ModifierChoiceIds.Length)
                    {
                        continue;
                    }
                    int id = ModifierChoiceIds[idx];
                    Rect r = new Rect(row.x + col * (w + 4f), row.y, w, row.height - 2f);
                    bool active = selectedMods.Contains(id);
                    if (active)
                    {
                        Widgets.DrawHighlightSelected(r);
                    }
                    // #28 EMP is only available when the player has mechanoids/robots on the target map.
                    bool locked = id == KenosesConstants.ModEMP && (targetMap == null || !KenosesRobots.PlayerHasRobots(targetMap));
                    string label = ("KN_TestMenu_Raids_Mod_" + id).Translate().ToString()
                        + " [" + KenosesRaids.ModifierWeightOf(id).ToString("0") + "]";
                    if (locked)
                    {
                        label += " (NO_ROBOTS)";
                    }
                    bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                    Color oldColor = GUI.color;
                    if (locked)
                    {
                        GUI.color = new Color(oldColor.r, oldColor.g, oldColor.b, oldColor.a * 0.45f);
                    }
                    bool clicked = Widgets.ButtonText(r, (active ? "\u2713 " : "") + label, drawBackground: !active);
                    GUI.color = oldColor;
                    if (clicked && !locked)
                    {
                        if (shift)
                        {
                            if (selectedMods.Contains(id))
                            {
                                selectedMods.Remove(id);
                            }
                            else
                            {
                                selectedMods.Add(id);
                            }
                        }
                        else if (selectedMods.Count == 1 && selectedMods.Contains(id))
                        {
                            selectedMods.Clear();
                        }
                        else
                        {
                            selectedMods.Clear();
                            selectedMods.Add(id);
                        }
                    }
                    TooltipHandler.TipRegion(r, BuildModifierTooltip(id));
                }
            }
            if (list.ButtonText("KN_TestMenu_Raids_ClearMods".Translate().ToString()))
            {
                selectedMods.Clear();
            }
            list.GetRect(4f);

            // Multipliers block: Auto (-1, weighted roll) or an explicit grade from the user's table.
            list.Label("KN_TestMenu_Raids_Multipliers".Translate().ToString());
            for (int cat = 0; cat < KenosesMultipliers.Count; cat++)
            {
                Rect row = list.GetRect(28f);
                Rect btn = new Rect(row.x, row.y, row.width - 48f, row.height - 2f);
                string opt = KenosesMultipliers.OptionLabel(cat, multiplierChoices[cat]);
                if (Widgets.ButtonText(btn, opt))
                {
                    int max = KenosesMultipliers.MaxGrade(cat);
                    int next = multiplierChoices[cat] + 1;
                    if (next > max)
                    {
                        next = -1;
                    }
                    multiplierChoices[cat] = next;
                }
                if (Event.current.type == EventType.MouseDown && Event.current.button == 1 && btn.Contains(Event.current.mousePosition))
                {
                    int max = KenosesMultipliers.MaxGrade(cat);
                    int prev = multiplierChoices[cat] - 1;
                    if (prev < -1)
                    {
                        prev = max;
                    }
                    multiplierChoices[cat] = prev;
                    Event.current.Use();
                }
                TooltipHandler.TipRegion(btn, KenosesMultipliers.Tooltip(cat));
                Rect autoRect = new Rect(btn.xMax + 4f, row.y, 44f, row.height - 2f);
                if (Widgets.ButtonText(autoRect, "KN_Mult_Auto".Translate().ToString()))
                {
                    multiplierChoices[cat] = -1;
                }
            }
            if (list.ButtonText("KN_TestMenu_Raids_MultipliersReset".Translate().ToString()))
            {
                for (int c = 0; c < multiplierChoices.Length; c++)
                {
                    multiplierChoices[c] = -1;
                }
            }
            list.Label("KN_TestMenu_Raids_MultiplierHint".Translate().ToString());
            list.GetRect(4f);

            // Live preview of the normalized plan.
            List<int> previewBases = new List<int>(selectedBases);
            previewBases.Sort();
            KenosesRaidPlan preview = KenosesRaids.BuildForcedPlan(previewBases, selectedMods, new List<int>(multiplierChoices), raidPoints, allowNightDeferral);
            string baseNames = string.Join(", ", previewBases.ConvertAll(b => ("KN_TestMenu_Raids_Base_" + b).Translate().ToString()).ToArray());
            string modsList = preview.modifiers.Count > 0
                ? string.Join(", ", preview.modifiers.ConvertAll(m => m.ToString()).ToArray())
                : "-";
            list.Label("KN_TestMenu_Raids_Preview".Translate(
                baseNames,
                preview.pointsFactor.ToString("0.00"),
                (preview.originalPoints * preview.pointsFactor).ToString("0"),
                modsList).ToString());
            list.Label("KN_TestMenu_Raids_Flags".Translate(
                YesNo(preview.wantsNight),
                YesNo(preview.mergedStrike),
                YesNo(preview.reinforcedArmor)).ToString());
            Color prevColor = GUI.color;
            if (selectedMods.Contains(KenosesConstants.ModMotorized) && selectedMods.Contains(KenosesConstants.ModArmored) && !preview.Has(KenosesConstants.ModMotorized))
            {
                GUI.color = Color.yellow;
                list.Label("KN_TestMenu_Raids_WarnMerge".Translate().ToString());
                GUI.color = prevColor;
            }
            int heavy = 0;
            foreach (int mod in selectedMods)
            {
                if (KenosesRaids.IsHeavyModifier(mod))
                {
                    heavy++;
                }
            }
            if (heavy > 2)
            {
                GUI.color = Color.yellow;
                list.Label("KN_TestMenu_Raids_WarnHeavy".Translate().ToString());
                GUI.color = prevColor;
            }
            if ((selectedMods.Contains(KenosesConstants.ModArmored) || selectedBases.Contains(KenosesConstants.BaseTanks)) && raidPoints < KenosesConstants.ArmoredRaidMinPoints && !forceIneligible)
            {
                GUI.color = Color.yellow;
                list.Label("KN_TestMenu_Raids_WarnArmor".Translate(raidPoints.ToString("0")).ToString());
                GUI.color = prevColor;
            }
            if (selectedMods.Contains(KenosesConstants.ModEMP) && (targetMap == null || !KenosesRobots.PlayerHasRobots(targetMap)))
            {
                GUI.color = Color.yellow;
                list.Label("KN_TestMenu_Raids_Err_NO_ROBOTS".Translate().ToString());
                GUI.color = prevColor;
            }
            if (selectedMods.Contains(KenosesConstants.ModMissileStrike) && !forceIneligible)
            {
                bool silo = comp != null && faction != null && comp.HasMissileSilo(faction);
                int cd = comp != null && targetMap != null ? comp.DebugStrikeCooldownLeft(targetMap) : 0;
                if (!silo)
                {
                    GUI.color = Color.yellow;
                    list.Label("KN_TestMenu_Raids_WarnSilo".Translate().ToString());
                    GUI.color = prevColor;
                }
                else if (cd > 0)
                {
                    GUI.color = Color.yellow;
                    list.Label("KN_TestMenu_Raids_WarnCooldown".Translate((cd / (float)KenosesConstants.TicksPerHour).ToString("0.0")).ToString());
                    GUI.color = prevColor;
                }
            }
            list.GetRect(6f);

            list.Label("KN_TestMenu_Raids_Step3".Translate().ToString());
            List<Map> maps = GetTargetMaps();
            if (maps.Count == 0)
            {
                list.Label("KN_TestMenu_Raids_NoMap".Translate().ToString());
            }
            else
            {
                string[] mapLabels = new string[maps.Count];
                for (int i = 0; i < maps.Count; i++)
                {
                    mapLabels[i] = MapLabel(maps[i]);
                }
                DrawButtonRow(list, mapLabels, i =>
                {
                    raidMapUniqueId = maps[i].uniqueID;
                }, i => targetMap != null && maps[i].uniqueID == targetMap.uniqueID);
            }

            string[] pointLabels = new string[PointPresets.Length + 2];
            pointLabels[0] = "-50";
            for (int i = 0; i < PointPresets.Length; i++)
            {
                pointLabels[i + 1] = PointPresets[i].ToString("0");
            }
            pointLabels[pointLabels.Length - 1] = "+50";
            DrawButtonRow(list, pointLabels, i =>
            {
                if (i == 0)
                {
                    raidPoints = Mathf.Clamp(raidPoints - 50f, 50f, 10000f);
                }
                else if (i == pointLabels.Length - 1)
                {
                    raidPoints = Mathf.Clamp(raidPoints + 50f, 50f, 10000f);
                }
                else
                {
                    raidPoints = PointPresets[i - 1];
                }
            }, i => i > 0 && i < pointLabels.Length - 1 && Mathf.Abs(raidPoints - PointPresets[i - 1]) < 0.5f);
            list.Label("KN_TestMenu_Raids_Points".Translate(raidPoints.ToString("0")).ToString());
            list.CheckboxLabeled("KN_TestMenu_Raids_Force".Translate().ToString(), ref forceIneligible);
            list.CheckboxLabeled("KN_TestMenu_Raids_NightDefer".Translate().ToString(), ref allowNightDeferral);
            list.GetRect(6f);

            DrawButtonRow(list, new[]
            {
                "KN_TestMenu_Raids_Launch".Translate().ToString(),
                "KN_TestMenu_Raids_Random".Translate().ToString()
            }, i =>
            {
                Map map = ResolveRaidMap();
                if (map == null)
                {
                    SetStatus("KN_TestMenu_NoMapOpen".Translate().ToString());
                    return;
                }
                string err;
                bool deferred;
                if (i == 0)
                {
                    bool ok = KenosesRaids.TryLaunchDebugRaid(map, previewBases, selectedMods, new List<int>(multiplierChoices), raidPoints, forceIneligible, allowNightDeferral, out err, out deferred);
                    if (!ok)
                    {
                        SetStatus(TranslateError(err));
                    }
                    else if (deferred)
                    {
                        SetStatus("KN_TestMenu_Raids_Deferred".Translate(preview.ToString()).ToString());
                    }
                    else
                    {
                        SetStatus("KN_TestMenu_Raids_Launched".Translate((preview + ", target=" + MapLabel(map)).ToString()).ToString());
                    }
                }
                else
                {
                    bool ok = KenosesRaids.TryLaunchRandomRaid(map, raidPoints, out err, out deferred);
                    if (!ok)
                    {
                        SetStatus("KN_TestMenu_Raids_RandomError".Translate(TranslateError(err)).ToString());
                    }
                    else if (deferred)
                    {
                        SetStatus("KN_TestMenu_Raids_RandomDeferred".Translate(raidPoints.ToString("0")).ToString());
                    }
                    else
                    {
                        SetStatus("KN_TestMenu_Raids_RandomLaunched".Translate(raidPoints.ToString("0")).ToString());
                    }
                }
            }, null, 36f);
            list.GetRect(8f);
            DrawPendingRaidsSection(list, comp);
        }

        private void DrawPendingRaidsSection(Listing_Standard list, KenosesWorldComp comp)
        {
            int count = comp != null ? comp.DebugPendingRaids.Count : 0;
            list.Label("KN_TestMenu_PendingRaids".Translate(count).ToString());
            if (count == 0)
            {
                list.Label("KN_TestMenu_NoPendingRaids".Translate().ToString());
                return;
            }
            int shown = Mathf.Min(count, 30);
            for (int i = 0; i < shown; i++)
            {
                KenosesPendingRaid pending = comp.DebugPendingRaids[i];
                if (pending == null)
                {
                    continue;
                }
                Rect row = list.GetRect(28f);
                string planText = pending.plan != null ? pending.plan.ToString() : "?";
                string targetText = pending.parms != null ? IncidentTargetLabel(pending.parms.target) : "?";
                Widgets.Label(new Rect(row.x, row.y, row.width - 176f, row.height), "#" + i + " " + planText + " -> " + targetText);
                Rect nowRect = new Rect(row.xMax - 172f, row.y, 82f, row.height - 2f);
                Rect cancelRect = new Rect(row.xMax - 86f, row.y, 86f, row.height - 2f);
                if (Widgets.ButtonText(nowRect, "KN_TestMenu_PendingNow".Translate().ToString()))
                {
                    comp.DebugExecutePendingRaidNow(i);
                    SetStatus("KN_TestMenu_PendingExecNow".Translate(i).ToString());
                    return;
                }
                if (Widgets.ButtonText(cancelRect, "KN_TestMenu_PendingCancel".Translate().ToString()))
                {
                    comp.DebugCancelPendingRaid(i);
                    SetStatus("KN_TestMenu_PendingCancelled".Translate().ToString());
                    return;
                }
            }
            if (count > shown)
            {
                list.Label("... +" + (count - shown));
            }
            if (list.ButtonText("KN_TestMenu_PendingClearAll".Translate().ToString()))
            {
                comp.DebugClearPendingRaids();
                SetStatus("KN_TestMenu_PendingCancelled".Translate().ToString());
            }
        }

        private static string IncidentTargetLabel(IIncidentTarget target)
        {
            Map map = target as Map;
            if (map != null)
            {
                return MapLabel(map);
            }
            return target != null ? target.ToString() : "?";
        }

        // ------------------------------------------------------------------ expansion tab

        private static string FormatTicksFromNow(int ticks)
        {
            int left = ticks - GenTicks.TicksAbs;
            if (left <= 0)
            {
                return "KN_TestMenu_Exp_Ready".Translate().ToString();
            }
            return "KN_TestMenu_Exp_InHours".Translate((left / (float)KenosesConstants.TicksPerHour).ToString("0.0")).ToString();
        }

        private void DrawExpansionTab(Listing_Standard list)
        {
            Faction faction = KenosesDebugActions.KenosesFaction;
            KenosesWorldComp comp = Find.World != null ? Find.World.GetComponent<KenosesWorldComp>() : null;
            if (faction == null || comp == null || Find.WorldObjects == null)
            {
                list.Label("KN_TestMenu_Err_NoFaction".Translate().ToString());
                return;
            }
            List<Settlement> capitals = new List<Settlement>();
            List<Settlement> cities = new List<Settlement>();
            List<Settlement> provinces = new List<Settlement>();
            List<WorldObject> outposts = new List<WorldObject>();
            List<WorldObject> all = Find.WorldObjects.AllWorldObjects;
            for (int i = 0; i < all.Count; i++)
            {
                WorldObject wo = all[i];
                if (wo == null || wo.Faction != faction)
                {
                    continue;
                }
                Settlement s = wo as Settlement;
                if (s != null)
                {
                    SettlementTier tier = KenosesWorldUtility.GetTier(s);
                    if (tier == SettlementTier.Capital) capitals.Add(s);
                    else if (tier == SettlementTier.City) cities.Add(s);
                    else if (tier == SettlementTier.Province) provinces.Add(s);
                }
                else if (wo is WorldObject_KenosesOutpost)
                {
                    outposts.Add(wo);
                }
            }
            list.Label("KN_TestMenu_Exp_Header".Translate().ToString());
            list.Label("KN_TestMenu_Exp_Summary".Translate(capitals.Count, cities.Count, provinces.Count, outposts.Count).ToString());
            list.Label("KN_TestMenu_Exp_Timers".Translate(
                FormatTicksFromNow(comp.DebugNextCapitalTick),
                FormatTicksFromNow(comp.DebugNextExpansionTick)).ToString());
            PlanetLayer roomsLayer = KenosesWorldUtility.GetRoomsLayer();
            list.Label("KN_TestMenu_Exp_Rooms".Translate(
                roomsLayer != null ? "KN_TestMenu_Exp_RoomsYes".Translate().ToString() : "KN_TestMenu_Exp_RoomsNo".Translate().ToString()).ToString());
            if (roomsLayer != null)
            {
                list.Label("  " + "KN_TestMenu_Exp_RoomsTimer".Translate(
                    comp.DebugRoomsExpansionStarted
                        ? "KN_TestMenu_Exp_RoomsStarted".Translate().ToString()
                        : FormatTicksFromNow(comp.DebugRoomsExpansionStartTick)).ToString());
            }
            list.CheckboxLabeled("KN_TestMenu_Exp_IgnoreCaps".Translate().ToString(), ref ignoreCaps);
            list.GetRect(4f);

            DrawButtonRow(list, new[]
            {
                "KN_TestMenu_Exp_CapSurface".Translate().ToString(),
                "KN_TestMenu_Exp_CapRooms".Translate().ToString()
            }, i =>
            {
                if (i == 0)
                {
                    Settlement s = comp.DebugSpawnCapital(Find.WorldGrid.Surface, ignoreCaps);
                    SetStatus(s != null ? "KN_TestMenu_Exp_CapSpawned".Translate(s.Label).ToString() : "KN_TestMenu_Exp_CapFailed".Translate().ToString());
                }
                else
                {
                    PlanetLayer rooms = KenosesWorldUtility.GetRoomsLayer();
                    if (rooms == null)
                    {
                        SetStatus(TranslateError("NO_ROOMS_LAYER"));
                        return;
                    }
                    Settlement s = comp.DebugSpawnCapital(rooms, ignoreCaps);
                    SetStatus(s != null ? "KN_TestMenu_Exp_CapSpawned".Translate(s.Label).ToString() : "KN_TestMenu_Exp_CapFailed".Translate().ToString());
                }
            });
            list.GetRect(6f);

            list.Label("KN_TestMenu_Exp_CitiesHeader".Translate().ToString());
            if (capitals.Count == 0)
            {
                list.Label("  " + "KN_TestMenu_Exp_NoCapital".Translate().ToString());
            }
            for (int i = 0; i < capitals.Count; i++)
            {
                Settlement capital = capitals[i];
                if (capital == null)
                {
                    continue;
                }
                int cityCount = 0;
                for (int c = 0; c < cities.Count; c++)
                {
                    if (KenosesWorldUtility.GetParentId(cities[c]) == capital.ID)
                    {
                        cityCount++;
                    }
                }
                int provCount = 0;
                for (int p = 0; p < provinces.Count; p++)
                {
                    if (KenosesWorldUtility.GetParentId(provinces[p]) == capital.ID)
                    {
                        provCount++;
                    }
                }
                Rect row = list.GetRect(28f);
                float btnW = 100f;
                float buttonsW = btnW * 5f + 4f * 5f + 4f;
                string roomsTag = KenosesWorldUtility.IsRoomsTile(capital.Tile) ? " " + "KN_TestMenu_RoomsSuffix".Translate().ToString() : "";
                Widgets.Label(new Rect(row.x, row.y, Mathf.Max(80f, row.width - buttonsW), row.height),
                    "KN_TestMenu_Exp_CapRow".Translate(capital.Label, cityCount, provCount, roomsTag).ToString());
                float x = row.xMax - buttonsW + 4f;
                if (Widgets.ButtonText(new Rect(x, row.y, btnW, row.height - 2f), "KN_TestMenu_Exp_CityAdd1".Translate().ToString()))
                {
                    int n = comp.DebugSpawnCities(capital, 1, ignoreCaps);
                    SetStatus(n > 0 ? "KN_TestMenu_Exp_Spawned".Translate(n).ToString() : "KN_TestMenu_Exp_NothingSpawned".Translate().ToString());
                }
                x += btnW + 4f;
                if (Widgets.ButtonText(new Rect(x, row.y, btnW, row.height - 2f), "KN_TestMenu_Exp_CityAdd5".Translate().ToString()))
                {
                    int n = comp.DebugSpawnCities(capital, 5, ignoreCaps);
                    SetStatus(n > 0 ? "KN_TestMenu_Exp_Spawned".Translate(n).ToString() : "KN_TestMenu_Exp_NothingSpawned".Translate().ToString());
                }
                x += btnW + 4f;
                if (Widgets.ButtonText(new Rect(x, row.y, btnW, row.height - 2f), "KN_TestMenu_Exp_ProvAdd1".Translate().ToString()))
                {
                    int n = comp.DebugSpawnProvinces(capital, 1, ignoreCaps);
                    SetStatus(n > 0 ? "KN_TestMenu_Exp_Spawned".Translate(n).ToString() : "KN_TestMenu_Exp_NothingSpawned".Translate().ToString());
                }
                x += btnW + 4f;
                if (Widgets.ButtonText(new Rect(x, row.y, btnW, row.height - 2f), "KN_TestMenu_Exp_ProvAdd5".Translate().ToString()))
                {
                    int n = comp.DebugSpawnProvinces(capital, 5, ignoreCaps);
                    SetStatus(n > 0 ? "KN_TestMenu_Exp_Spawned".Translate(n).ToString() : "KN_TestMenu_Exp_NothingSpawned".Translate().ToString());
                }
                x += btnW + 4f;
                if (Widgets.ButtonText(new Rect(x, row.y, btnW, row.height - 2f), "KN_TestMenu_Exp_ProvAdd10".Translate().ToString()))
                {
                    int n = comp.DebugSpawnProvinces(capital, 10, ignoreCaps);
                    SetStatus(n > 0 ? "KN_TestMenu_Exp_Spawned".Translate(n).ToString() : "KN_TestMenu_Exp_NothingSpawned".Translate().ToString());
                }
            }
            list.GetRect(6f);

            list.Label("KN_TestMenu_Exp_OutHeader".Translate().ToString());
            if (cities.Count == 0)
            {
                list.Label("  " + "KN_TestMenu_Exp_NoCity".Translate().ToString());
            }
            for (int i = 0; i < cities.Count; i++)
            {
                Settlement city = cities[i];
                if (city == null)
                {
                    continue;
                }
                int outCount = 0;
                for (int o = 0; o < outposts.Count; o++)
                {
                    WorldObject_KenosesOutpost op = outposts[o] as WorldObject_KenosesOutpost;
                    if (op != null && op.parentCityId == city.ID)
                    {
                        outCount++;
                    }
                }
                string parentLabel = "?";
                int parentId = KenosesWorldUtility.GetParentId(city);
                for (int c = 0; c < capitals.Count; c++)
                {
                    if (capitals[c] != null && capitals[c].ID == parentId)
                    {
                        parentLabel = capitals[c].Label;
                        break;
                    }
                }
                Rect row = list.GetRect(28f);
                float btnW = 116f;
                float buttonsW = btnW * 3f + 4f * 3f + 4f;
                Widgets.Label(new Rect(row.x, row.y, Mathf.Max(80f, row.width - buttonsW), row.height),
                    "KN_TestMenu_Exp_CityRow".Translate(city.Label, outCount, parentLabel).ToString());
                float x = row.xMax - buttonsW + 4f;
                if (Widgets.ButtonText(new Rect(x, row.y, btnW, row.height - 2f), "KN_TestMenu_Exp_OutAdd1".Translate().ToString()))
                {
                    int n = comp.DebugSpawnOutposts(city, 1, ignoreCaps);
                    SetStatus(n > 0 ? "KN_TestMenu_Exp_Spawned".Translate(n).ToString() : "KN_TestMenu_Exp_NothingSpawned".Translate().ToString());
                }
                x += btnW + 4f;
                if (Widgets.ButtonText(new Rect(x, row.y, btnW, row.height - 2f), "KN_TestMenu_Exp_OutAdd5".Translate().ToString()))
                {
                    int n = comp.DebugSpawnOutposts(city, 5, ignoreCaps);
                    SetStatus(n > 0 ? "KN_TestMenu_Exp_Spawned".Translate(n).ToString() : "KN_TestMenu_Exp_NothingSpawned".Translate().ToString());
                }
                x += btnW + 4f;
                if (Widgets.ButtonText(new Rect(x, row.y, btnW, row.height - 2f), "KN_TestMenu_Exp_OutAdd25".Translate().ToString()))
                {
                    int n = comp.DebugSpawnOutposts(city, 25, ignoreCaps);
                    SetStatus(n > 0 ? "KN_TestMenu_Exp_Spawned".Translate(n).ToString() : "KN_TestMenu_Exp_NothingSpawned".Translate().ToString());
                }
            }
            list.GetRect(8f);

            if (list.ButtonText("KN_TestMenu_Exp_TickCapital".Translate().ToString()))
            {
                comp.DebugRunExpansionTick(true);
                SetStatus("KN_TestMenu_Exp_TickDone".Translate().ToString());
            }
            if (list.ButtonText("KN_TestMenu_Exp_TickNoCapital".Translate().ToString()))
            {
                comp.DebugRunExpansionTick(false);
                SetStatus("KN_TestMenu_Exp_TickDone".Translate().ToString());
            }
            if (list.ButtonText("KN_TestMenu_Exp_TimersDue".Translate().ToString()))
            {
                comp.DebugMakeAllTimersDue();
                SetStatus("KN_TestMenu_Exp_TimersDone".Translate().ToString());
            }
            if (roomsLayer != null && list.ButtonText("KN_TestMenu_Exp_PopulateRooms".Translate().ToString()))
            {
                KenosesWorldUtility.PopulateInitialWorld(faction, roomsLayer);
                SetStatus("KN_TestMenu_Exp_RoomsPopulated".Translate().ToString());
            }
        }

        // ------------------------------------------------------------------ pawns / vehicles tab

        private void DrawPawnsTab(Listing_Standard list)
        {
            list.Label("KN_TestMenu_Pawns_Header".Translate().ToString());
            list.Label("KN_TestMenu_Pawns_Hint".Translate().ToString());
            Map map = Find.CurrentMap;
            if (map == null)
            {
                list.Label("KN_TestMenu_NoMapOpen".Translate().ToString());
                return;
            }
            list.Label("KN_TestMenu_CurrentMap".Translate(MapLabel(map)).ToString());
            list.GetRect(4f);
            if (list.ButtonText("KN_TestMenu_Pawns_SpawnAll".Translate().ToString()))
            {
                int failed;
                int spawned = KenosesDebugActions.SpawnAllKenosesPawnKinds(map, out failed);
                SetStatus("KN_TestMenu_Pawns_SpawnedAll".Translate(spawned, failed).ToString());
            }
            for (int i = 0; i < KenosesDebugActions.KenosesPawnKindDefNames.Length; i++)
            {
                string defName = KenosesDebugActions.KenosesPawnKindDefNames[i];
                PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(defName);
                string kindLabel = kind != null ? kind.LabelCap.ToString() : defName;
                list.Label("  " + defName + " — " + kindLabel);
            }
            list.GetRect(8f);
            if (list.ButtonText("KN_TestMenu_Pawns_VehicleLight".Translate().ToString()))
            {
                string err;
                int n = KenosesDebugActions.SpawnTestVehicles(map, false, out err);
                SetStatus(n > 0 ? "KN_TestMenu_Pawns_VehicleOk".Translate(n).ToString() : "KN_TestMenu_Pawns_VehicleFail".Translate(err ?? "?").ToString());
            }
            if (list.ButtonText("KN_TestMenu_Pawns_VehicleHeavy".Translate().ToString()))
            {
                string err;
                int n = KenosesDebugActions.SpawnTestVehicles(map, true, out err);
                SetStatus(n > 0 ? "KN_TestMenu_Pawns_VehicleOk".Translate(n).ToString() : "KN_TestMenu_Pawns_VehicleFail".Translate(err ?? "?").ToString());
            }
        }

        // ------------------------------------------------------------------ world / integrations tab

        private static bool TypeExists(string fullName)
        {
            return AccessTools.TypeByName(fullName) != null;
        }

        private void DrawWorldTab(Listing_Standard list)
        {
            Faction faction = KenosesDebugActions.KenosesFaction;
            if (faction == null || Find.WorldObjects == null)
            {
                list.Label("KN_TestMenu_Err_NoFaction".Translate().ToString());
                return;
            }
            list.Label("KN_TestMenu_World_Header".Translate().ToString());
            list.Label("KN_TestMenu_World_Relation".Translate(faction.PlayerRelationKind.ToString()).ToString());
            if (faction.PlayerRelationKind != FactionRelationKind.Hostile
                && list.ButtonText("KN_TestMenu_World_MakeHostile".Translate().ToString()))
            {
                KenosesDebugActions.MakeKenosesHostile();
                SetStatus("KN_TestMenu_World_MadeHostile".Translate().ToString());
            }
            list.GetRect(4f);

            int surfCap = 0, surfCity = 0, surfProv = 0, surfOut = 0;
            int roomsCap = 0, roomsCity = 0, ruins = 0;
            List<Settlement> cityLike = new List<Settlement>();
            List<WorldObject> all = Find.WorldObjects.AllWorldObjects;
            for (int i = 0; i < all.Count; i++)
            {
                WorldObject wo = all[i];
                if (wo == null)
                {
                    continue;
                }
                if (wo.def != null && wo.def.defName == "AM_CustomSite")
                {
                    ruins++;
                    continue;
                }
                if (wo.Faction != faction)
                {
                    continue;
                }
                WorldObject_KenosesOutpost op = wo as WorldObject_KenosesOutpost;
                if (op != null)
                {
                    surfOut++;
                    continue;
                }
                Settlement s = wo as Settlement;
                if (s == null)
                {
                    continue;
                }
                SettlementTier tier = KenosesWorldUtility.GetTier(s);
                bool rooms = KenosesWorldUtility.IsRoomsTile(s.Tile);
                if (tier == SettlementTier.Capital)
                {
                    if (rooms) roomsCap++;
                    else surfCap++;
                }
                else if (tier == SettlementTier.City)
                {
                    if (rooms) roomsCity++;
                    else surfCity++;
                    cityLike.Add(s);
                }
                else if (tier == SettlementTier.Province)
                {
                    surfProv++;
                    cityLike.Add(s);
                }
            }
            list.Label("KN_TestMenu_World_Counts".Translate(surfCap, surfCity, surfProv, surfOut, roomsCap, roomsCity, ruins).ToString());
            list.GetRect(6f);

            list.Label("KN_TestMenu_World_Integrations".Translate().ToString());
            DrawIntegrationLine(list, "Custom Base Framework", TypeExists("CustomBaseFramework.WorldObjectComp_Plan"));
            DrawIntegrationLine(list, "KCSG / Vanilla Base Generation Expanded", TypeExists("KCSG.CustomGenOption"));
            DrawIntegrationLine(list, "Vehicles / Vanilla Vehicles Expanded", TypeExists("Vehicles.VehicleSpawner"));
            DrawIntegrationLine(list, "Vehicle Raid Framework", TypeExists("VehicleRaidFramework.LordJob_VehicleRaid"));
            DrawIntegrationLine(list, "InterRim Ballistic Missile", KenosesReflection.IrbmAvailable);
            DrawIntegrationLine(list, "Ancient urban ruins", KenosesReflection.AncientRuinsAvailable);
            DrawIntegrationLine(list, "Rooms (Yellow Rooms)", DefDatabase<PlanetLayerDef>.GetNamedSilentFail(KenosesWorldUtility.RoomsLayerDefName) != null);
            list.GetRect(8f);

            // Shaman events (#22): 9 phenomena, 3 days before the scheduled raid + 2 days after.
            list.Label("KN_TestMenu_Shaman_Header".Translate().ToString());
            KenosesWorldComp wcomp = Find.World != null ? Find.World.GetComponent<KenosesWorldComp>() : null;
            Map targetMap = Find.AnyPlayerHomeMap ?? Find.CurrentMap;
            if (targetMap == null)
            {
                list.Label("KN_TestMenu_Err_NoMap".Translate().ToString());
            }
            else
            {
                for (int e = 0; e < KenosesShamanEvents.EventCount; e += 3)
                {
                    Rect row = list.GetRect(28f);
                    float w = row.width / 3f;
                    for (int k = 0; k < 3 && e + k < KenosesShamanEvents.EventCount; k++)
                    {
                        int id = e + k;
                        Rect cell = new Rect(row.x + k * w, row.y, w - 4f, row.height - 2f);
                        bool cur = shamanSelected[id];
                        if (Widgets.ButtonText(cell, (cur ? "☑ " : "☐ ") + KenosesShamanEvents.LabelOf(id)))
                        {
                            shamanSelected[id] = !cur;
                        }
                    }
                }
                if (wcomp != null && list.ButtonText("KN_TestMenu_Shaman_Start".Translate().ToString()))
                {
                    List<int> picked = new List<int>();
                    for (int i = 0; i < shamanSelected.Length; i++)
                    {
                        if (shamanSelected[i])
                        {
                            picked.Add(i);
                        }
                    }
                    if (picked.Count == 0)
                    {
                        picked.Add(Rand.Range(0, KenosesShamanEvents.EventCount));
                        shamanSelected[picked[0]] = true;
                    }
                    KenosesShamanEvents.Start(wcomp, targetMap, picked, 700f);
                    SetStatus("KN_TestMenu_Shaman_Started".Translate().ToString());
                }
                if (wcomp != null && list.ButtonText("KN_TestMenu_Shaman_EffectsOnly".Translate().ToString()))
                {
                    List<int> picked = new List<int>();
                    for (int i = 0; i < shamanSelected.Length; i++)
                    {
                        if (shamanSelected[i])
                        {
                            picked.Add(i);
                        }
                    }
                    if (picked.Count == 0)
                    {
                        picked.Add(Rand.Range(0, KenosesShamanEvents.EventCount));
                    }
                    int now = GenTicks.TicksAbs;
                    KenosesShamanEvents.Start(wcomp, targetMap, picked, 700f, 0, KenosesConstants.ShamanAfterTicks);
                    if (wcomp.ShamanStates.Count > 0)
                    {
                        KenosesShamanState st = wcomp.ShamanStates[wcomp.ShamanStates.Count - 1];
                        st.raidLaunched = true;
                        st.raidTick = now + 100000000;
                        st.endTick = now + KenosesConstants.ShamanAfterTicks;
                        st.startTick = now;
                    }
                    SetStatus("KN_TestMenu_Shaman_Started".Translate().ToString());
                }
                if (wcomp != null && wcomp.ShamanStates.Count > 0 && list.ButtonText("KN_TestMenu_Shaman_Stop".Translate().ToString()))
                {
                    wcomp.ShamanStates.Clear();
                    SetStatus("KN_TestMenu_Shaman_Stopped".Translate().ToString());
                }
            }
            list.GetRect(8f);

            list.Label("KN_TestMenu_World_RuinsHeader".Translate().ToString());
            for (int i = 0; i < cityLike.Count && i < 60; i++)
            {
                Settlement s = cityLike[i];
                Rect row = list.GetRect(28f);
                float btnW = 130f;
                Widgets.Label(new Rect(row.x, row.y, Mathf.Max(80f, row.width - btnW - 8f), row.height), LabelFor(s));
                if (Widgets.ButtonText(new Rect(row.xMax - btnW, row.y, btnW, row.height - 2f), "KN_TestMenu_World_RuinBtn".Translate().ToString()))
                {
                    string err;
                    if (KenosesDebugActions.ForceSpawnRuinNear(s, out err))
                    {
                        SetStatus("KN_TestMenu_World_RuinOk".Translate(s.Label).ToString());
                    }
                    else
                    {
                        SetStatus("KN_TestMenu_World_RuinFail".Translate(err ?? "?").ToString());
                    }
                }
            }
            if (cityLike.Count > 60)
            {
                list.Label("... +" + (cityLike.Count - 60));
            }
            list.GetRect(8f);

            DrawConfirmButton(list, "KN_TestMenu_World_RepopulateSurface", "surface", () =>
            {
                KenosesWorldUtility.PopulateInitialWorld(faction, Find.WorldGrid.Surface);
                SetStatus("KN_TestMenu_World_Repopulated".Translate("Surface").ToString());
            });
            PlanetLayer roomsLayer = KenosesWorldUtility.GetRoomsLayer();
            if (roomsLayer != null)
            {
                DrawConfirmButton(list, "KN_TestMenu_World_RepopulateRooms", "rooms", () =>
                {
                    KenosesWorldUtility.PopulateInitialWorld(faction, roomsLayer);
                    SetStatus("KN_TestMenu_World_Repopulated".Translate("Rooms").ToString());
                });
            }
        }

        private static void DrawIntegrationLine(Listing_Standard list, string name, bool available)
        {
            Color prev = GUI.color;
            GUI.color = available ? new Color(0.55f, 0.95f, 0.55f) : new Color(1f, 0.55f, 0.55f);
            list.Label("  " + (available ? "✔ " : "✘ ") + name);
            GUI.color = prev;
        }

        private void DrawConfirmButton(Listing_Standard list, string labelKey, string actionId, Action action)
        {
            string label = labelKey.Translate().ToString();
            if (list.ButtonText(label))
            {
                if (confirmAction == actionId)
                {
                    confirmAction = null;
                    try
                    {
                        action();
                    }
                    catch (Exception ex)
                    {
                        SetStatus(TranslateError("EXCEPTION"));
                        Log.Error("[Kenoses] Test menu confirmed action failed: " + ex);
                    }
                }
                else
                {
                    confirmAction = actionId;
                    SetStatus("KN_TestMenu_World_ConfirmAgain".Translate(label).ToString());
                }
            }
        }

        // ------------------------------------------------------------------ state / debug tab

        private void DrawStatusTab(Listing_Standard list)
        {
            Faction faction = KenosesDebugActions.KenosesFaction;
            KenosesWorldComp comp = Find.World != null ? Find.World.GetComponent<KenosesWorldComp>() : null;
            Map map = Find.CurrentMap;
            list.Label("KN_TestMenu_Status_Header".Translate().ToString());
            if (comp == null || faction == null)
            {
                list.Label("KN_TestMenu_Err_NoFaction".Translate().ToString());
                return;
            }
            int hour = map != null ? GenLocalDate.HourOfDay(map) : 0;
            bool night = map != null && KenosesRaids.IsNight(map);
            list.Label("KN_TestMenu_Status_Time".Translate(hour.ToString(), YesNo(night), map != null ? MapLabel(map) : "-").ToString());
            list.Label("KN_TestMenu_Status_Comp".Translate(
                FormatTicksFromNow(comp.DebugNextCapitalTick),
                FormatTicksFromNow(comp.DebugNextExpansionTick),
                YesNo(comp.DebugSiloFlag),
                YesNo(comp.HasMissileSilo(faction))).ToString());
            int cd = map != null ? comp.DebugStrikeCooldownLeft(map) : 0;
            list.Label("KN_TestMenu_Status_Pending".Translate(
                comp.DebugPendingRaids.Count,
                comp.DebugPendingStrikeCount,
                (cd / (float)KenosesConstants.TicksPerHour).ToString("0.0")).ToString());
            list.GetRect(6f);

            if (list.ButtonText("KN_TestMenu_Status_SiloBtn".Translate().ToString()))
            {
                comp.NotifySiloEstablished();
                SetStatus("KN_TestMenu_Status_SiloSet".Translate().ToString());
            }
            if (list.ButtonText("KN_TestMenu_Status_ResetCd".Translate().ToString()))
            {
                comp.DebugResetStrikeCooldown(map);
                SetStatus("KN_TestMenu_Status_CdReset".Translate().ToString());
            }
            if (list.ButtonText("KN_TestMenu_Status_ResetAllCd".Translate().ToString()))
            {
                comp.DebugResetAllStrikeCooldowns();
                SetStatus("KN_TestMenu_Status_CdReset".Translate().ToString());
            }
            if (list.ButtonText("KN_TestMenu_Status_ClearStrikes".Translate().ToString()))
            {
                comp.DebugClearPendingStrikes();
                SetStatus("KN_TestMenu_Status_Cleared".Translate().ToString());
            }
            list.GetRect(8f);

            if (list.ButtonText("KN_TestMenu_Status_Irbm".Translate().ToString()))
            {
                if (map == null)
                {
                    SetStatus("KN_TestMenu_NoMapOpen".Translate().ToString());
                }
                else
                {
                    bool ok = KenosesReflection.TryLaunchIrbmStrike(faction, map);
                    SetStatus(ok ? "KN_TestMenu_Status_IrbmOk".Translate().ToString() : "KN_TestMenu_Status_IrbmFail".Translate().ToString());
                }
            }
            if (list.ButtonText("KN_TestMenu_Status_Barrage".Translate().ToString()))
            {
                if (map == null)
                {
                    SetStatus("KN_TestMenu_NoMapOpen".Translate().ToString());
                }
                else
                {
                    comp.ScheduleBarrage(map, 9, 4f, 80, 60);
                    SetStatus("KN_TestMenu_Status_BarrageOk".Translate().ToString());
                }
            }
            list.GetRect(8f);
            DrawPendingRaidsSection(list, comp);

            list.GetRect(8f);
            list.Label("KN_TestMenu_Status_Log".Translate().ToString());
            if (logLines.Count == 0)
            {
                list.Label("  -");
            }
            for (int i = logLines.Count - 1; i >= 0; i--)
            {
                list.Label("  " + logLines[i]);
            }
        }
    }
}
