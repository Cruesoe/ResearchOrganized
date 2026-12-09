using System;
using System.Collections.Generic;
using ResearchOrganized;
using UIRethemed.Core;
using UnityEngine;
using Verse;

namespace ResearchOrganizedUIRethemed
{
    [StaticConstructorOnStartup]
    public static class CoreSettingsPage
    {
        private const string WindowKey = "Window";
        private const string TabsKey = "Tabs";
        private const string ColorsKey = "Colors";
        private const string LayoutKey = "Layout";
        private const float Gap = 12f;
        private const float RowHeight = 26f;
        private const float ColorLabelWidth = 120f;

        private static readonly Texture2D WindowTex = CoreWidgets.Icon("flask");
        private static readonly Texture2D TabsTex = CoreWidgets.Icon("stack");
        private static readonly Texture2D ColorsTex = CoreWidgets.Icon("palette");
        private static readonly Texture2D LayoutTex = CoreWidgets.Icon("tree-structure");

        // Every card starts open; a player's collapse lasts for the session
        private static readonly HashSet<string> open = new HashSet<string> { WindowKey, TabsKey, ColorsKey, LayoutKey };
        private static readonly SettingsCards cards = new SettingsCards("ResearchOrganized", () => open);
        private static readonly Func<float, float, float> leftCards = LeftCards;
        private static readonly Func<float, float, float> rightCards = RightCards;
        private static readonly Action<Listing_Standard> windowCard = WindowCard;
        private static readonly Action<Listing_Standard> tabsCard = TabsCard;
        private static readonly Action<Listing_Standard> colorsCard = ColorsCard;
        private static readonly Action<Listing_Standard> layoutCard = LayoutCard;
        private static readonly Func<float, string> count = Count;
        private static readonly Action<float> setMinor = v => Settings.minorAnchorChildThreshold = Mathf.RoundToInt(v);
        private static readonly Action<float> setMajor = v => Settings.majorAnchorChildThreshold = Mathf.RoundToInt(v);
        private static readonly ResearchOrganizedSettings defaults = new ResearchOrganizedSettings();

        // Whole numbers shown by the sliders, made once each
        private static readonly string[] counts = new string[100];

        private static Vector2 leftScroll;
        private static float leftHeight;
        private static Vector2 rightScroll;
        private static float rightHeight;

        private static ResearchOrganizedSettings Settings => ResearchOrganizedMod.settings;

        static CoreSettingsPage()
        {
            ResearchOrganizedMod.CoreSettingsDrawer = Draw;
            SettingsWindow.UseTheme(ResearchOrganizedMod.Instance);
        }

        private static string T(string key) => TranslationCache.Get(key);

        private static void Draw(Rect rect)
        {
            float half = Mathf.Floor((rect.width - Gap) / 2f);
            try
            {
                leftHeight = cards.Column(new Rect(rect.x, rect.y, half, rect.height), ref leftScroll, leftHeight, leftCards);
                rightHeight = cards.Column(new Rect(rect.xMax - half, rect.y, half, rect.height), ref rightScroll, rightHeight, rightCards);
            }
            finally
            {
                Theme.CloseScrolls();
                Theme.Reset();
            }
            cards.Finish();
        }

        private static float LeftCards(float y, float width)
        {
            y = cards.Card(y, width, WindowKey, WindowTex, T("ResearchOrganized_SectionResearchWindow"), "", windowCard);
            return cards.Card(y + 8f, width, TabsKey, TabsTex, T("ResearchOrganized_SectionTabs"), "", tabsCard);
        }

        private static float RightCards(float y, float width)
        {
            y = cards.Card(y, width, ColorsKey, ColorsTex, T("ResearchOrganized_SectionColors"), "", colorsCard);
            return cards.Card(y + 8f, width, LayoutKey, LayoutTex, T("ResearchOrganized_SectionLayout"), "", layoutCard);
        }

        private static void Tick(Listing_Standard listing, string key, string tipKey, ref bool value, bool enabled = true, string disabledTipKey = null)
        {
            SettingsCards.Tick(listing, null, Theme.TextDim, T(key), ref value, enabled || disabledTipKey == null ? T(tipKey) : T(disabledTipKey), enabled);
        }

        private static void SubTick(Listing_Standard listing, ref float rail, string key, string tipKey, ref bool value, bool enabled, string disabledTipKey)
        {
            SettingsCards.SubTick(listing, ref rail, null, Theme.TextDim, T(key), ref value, enabled ? T(tipKey) : T(disabledTipKey), enabled);
        }

        private static void WindowCard(Listing_Standard listing)
        {
            listing.ColumnWidth -= 2f;
            ResearchOrganizedSettings settings = Settings;
            Tick(listing, "ResearchOrganized_FullScreen", "ResearchOrganized_FullScreenTip", ref settings.fullScreenResearch);
            bool queue = !ResearchOrganizedMain.SemiRandomResearchRestricts;
            Tick(listing, "ResearchOrganized_ResearchQueue", "ResearchOrganized_ResearchQueueTip", ref settings.researchQueue, queue, "ResearchOrganized_ResearchQueueSemiRandomTip");
            Tick(listing, "ResearchOrganized_ClassicCards", "ResearchOrganized_ClassicCardsTip", ref settings.classicCards);
            float rail = SettingsCards.SubTickRail(listing);
            SubTick(listing, ref rail, "ResearchOrganized_ShowProjectIcons", "ResearchOrganized_ShowProjectIconsTip", ref settings.showProjectIcons, !settings.classicCards, "ResearchOrganized_RequiresNewCards");
            Tick(listing, "ResearchOrganized_HideUnavailable", "ResearchOrganized_HideUnavailableTip", ref settings.hideUnavailableProjects);
            Tick(listing, "ResearchOrganized_HideFutureTechLevels", "ResearchOrganized_HideFutureTechLevelsTip", ref settings.hideFutureTechLevels);
            Tick(listing, "ResearchOrganized_ShowTabCounts", "ResearchOrganized_ShowTabCountsTip", ref settings.showTabProjectCounts);
            Tick(listing, "ResearchOrganized_SuppressEmergenceLines", "ResearchOrganized_SuppressEmergenceLinesTip", ref settings.suppressEmergenceLines);
        }

        private static void TabsCard(Listing_Standard listing)
        {
            listing.ColumnWidth -= 2f;
            ResearchOrganizedSettings settings = Settings;
            bool combineAll = settings.combineAllTabs;
            if (combineAll)
            {
                bool included = true;
                Tick(listing, "ResearchOrganized_CombineIndustrial", "ResearchOrganized_CombineIndustrialTip", ref included, false, "ResearchOrganized_CombineIndustrialIncludedTip");
            }
            else
            {
                Tick(listing, "ResearchOrganized_CombineIndustrial", "ResearchOrganized_CombineIndustrialTip", ref settings.combineIndustrial);
            }
            Tick(listing, "ResearchOrganized_CombineAllTabs", "ResearchOrganized_CombineAllTabsTip", ref settings.combineAllTabs);
            float rail = SettingsCards.SubTickRail(listing);
            SubTick(listing, ref rail, "ResearchOrganized_IgnoreEras", "ResearchOrganized_IgnoreErasTip", ref settings.ignoreEras, combineAll, "ResearchOrganized_RequiresCombineAllTabs");
            bool eraBlocks = combineAll && !settings.ignoreEras;
            string eraBlocksTip = combineAll ? "ResearchOrganized_RequiresEraBlocks" : "ResearchOrganized_RequiresCombineAllTabs";
            SubTick(listing, ref rail, "ResearchOrganized_SeparateEras", "ResearchOrganized_SeparateErasTip", ref settings.separateEras, eraBlocks, eraBlocksTip);
            SubTick(listing, ref rail, "ResearchOrganized_CrossEraLines", "ResearchOrganized_CrossEraLinesTip", ref settings.crossEraLines, eraBlocks, eraBlocksTip);
        }

        private static void ColorsCard(Listing_Standard listing)
        {
            listing.ColumnWidth -= 2f;
            ResearchOrganizedSettings settings = Settings;
            bool useColors = !settings.disableCustomColors;
            Tick(listing, "ResearchOrganized_ColorCards", "ResearchOrganized_ColorCardsTip", ref useColors);
            settings.disableCustomColors = !useColors;
            Palette(listing, "ResearchOrganized_ColorUndefined", ref settings.colorUndefined, useColors);
            Palette(listing, "ResearchOrganized_ColorAnimal", ref settings.colorAnimal, useColors);
            Palette(listing, "ResearchOrganized_ColorNeolithic", ref settings.colorNeolithic, useColors);
            Palette(listing, "ResearchOrganized_ColorMedieval", ref settings.colorMedieval, useColors);
            Palette(listing, "ResearchOrganized_ColorIndustrial", ref settings.colorIndustrial, useColors);
            Palette(listing, "ResearchOrganized_ColorSpacer", ref settings.colorSpacer, useColors);
            Palette(listing, "ResearchOrganized_ColorUltra", ref settings.colorUltra, useColors);
            Palette(listing, "ResearchOrganized_ColorArchotech", ref settings.colorArchotech, useColors);
            Palette(listing, "ResearchOrganized_ColorAnomaly", ref settings.colorAnomaly, useColors);
        }

        private static void LayoutCard(Listing_Standard listing)
        {
            listing.ColumnWidth -= 2f;
            ResearchOrganizedSettings settings = Settings;
            cards.Slider(listing, T("ResearchOrganized_MinorAnchorName"), T("ResearchOrganized_MinorAnchorTip"), settings.minorAnchorChildThreshold, 1f, 99f, 1f, count, defaults.minorAnchorChildThreshold, setMinor);
            cards.Slider(listing, T("ResearchOrganized_MajorAnchorName"), T("ResearchOrganized_MajorAnchorTip"), settings.majorAnchorChildThreshold, 2f, 99f, 1f, count, defaults.majorAnchorChildThreshold, setMajor);
            Tick(listing, "ResearchOrganized_WriteLayoutLog", "ResearchOrganized_WriteLayoutLogTip", ref settings.writeLayoutLog);
            if (SettingsCards.ResetButton(listing, T("ResearchOrganized_ResetDefaults"), true, T("ResearchOrganized_ResetDefaultsTip"), ""))
            {
                cards.Confirm(T("ResearchOrganized_ResetDefaultsConfirm"), ResearchOrganizedMod.Instance.ResetDefaults);
            }
        }

        private static string Count(float value)
        {
            int shown = Mathf.Clamp(Mathf.RoundToInt(value), 0, counts.Length - 1);
            return counts[shown] ??= shown.ToString();
        }

        private static void Palette(Listing_Standard listing, string key, ref Color selected, bool enabled)
        {
            Rect row = listing.GetRect(RowHeight);
            listing.Gap(2f);
            Color text = enabled ? Theme.TextBright : Faces.Fade(Theme.TextBright, 0.35f);
            CoreWidgets.Line(new Rect(row.x + 2f, row.y, ColorLabelWidth, row.height), T(key), text);
            Color[] palette = ResearchOrganizedMod.Palette;
            float left = row.x + ColorLabelWidth + 4f;
            float step = Mathf.Min(22f, (row.xMax - left) / palette.Length);
            float size = Mathf.Min(step - 3f, row.height - 6f);
            for (int i = 0; i < palette.Length; i++)
            {
                Rect swatch = new Rect(left + i * step, Mathf.Round(row.center.y - size / 2f), size, size);
                bool picked = ResearchOrganizedMod.ColorsMatch(palette[i], selected);
                Rounded.Fill(swatch, enabled ? palette[i] : Color.Lerp(palette[i], Theme.BGDark, 0.6f));
                if (picked) Rounded.Border(swatch, Color.white);
                else if (enabled && Mouse.IsOver(swatch)) Rounded.Border(swatch, Faces.Fade(Color.white, 0.5f));
                if (enabled && Widgets.ButtonInvisible(swatch)) selected = palette[i];
            }
            if (!enabled) CoreWidgets.Tip(row, T(key), T("ResearchOrganized_RequiresColorCards"));
        }
    }
}
