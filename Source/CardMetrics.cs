using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace ResearchOrganized
{
    /// <summary>One fixed height, and one width for every card, measured from the longest title as each layout pass starts. Lifetime: session, re-measured per pass.</summary>
    public static class CardMetrics
    {
        public const float VanillaWidth = 140f;
        public const float VanillaHeight = 50f;
        private const float RowGap = 13f;

        private const float NewHeight = 48f;
        public const float InnerMargin = 4f;
        public const float IconSize = 32f;
        public const float NamePadding = 12f;
        public const float SeparatorWidth = 1f;
        public const float CostPadding = 4f;
        public const float ItemGap = 8f;
        public const float RequirementIconSize = 16f;
        public const float BadgeInset = 2f;
        public const float BadgeSize = 16f;

        /// <summary>The Classic Cards setting as of the last measure: vanilla's card size, label and bottom row.</summary>
        public static bool Classic { get; private set; }

        public static float Height => Classic ? VanillaHeight : NewHeight;

        /// <summary>The Project Icons setting as of the last measure, so drawing matches the measured width.</summary>
        public static bool ShowIcons { get; private set; } = true;

        /// <summary>Without icons, the Anomaly knowledge badge and the queue badge keep the card's bottom-left corner clear of the title.</summary>
        private static bool BadgeGutter { get; set; }

        /// <summary>Card width; vanilla's until the first measure.</summary>
        public static float Width { get; private set; } = VanillaWidth;

        public static float CostColumnWidth { get; private set; } = 60f;

        public static float CenterY => Height / 2f;

        /// <summary>Vanilla's row pitch is the card plus a 13 px gap; the shorter card keeps the gap.</summary>
        public static float RowStepFactor => (Height + RowGap) / (VanillaHeight + RowGap);

        /// <summary>Left edge of the card to the icon column's separator.</summary>
        public static float IconColumnWidth => InnerMargin + IconSize + 2f * InnerMargin;

        public static float NameOffset =>
            ShowIcons ? IconColumnWidth + SeparatorWidth + NamePadding
            : BadgeGutter ? BadgeInset + BadgeSize + InnerMargin
            : NamePadding;

        /// <summary>Shared by the title and its counts; titles wrap onto a second line, and it widens only until every title fits in two.</summary>
        public const float TextAreaWidth = 100f;
        public const int MaxTitleLines = 2;
        private const float TextAreaStep = 10f;
        private const float WrapSlack = 2f;

        public static void Measure()
        {
            Classic = ResearchOrganizedMod.settings.classicCards;
            ShowIcons = ResearchOrganizedMod.settings.showProjectIcons;
            BadgeGutter = ModsConfig.AnomalyActive || ResearchOrganizedMod.settings.researchQueue;
            if (Classic)
            {
                Width = VanillaWidth;
                return;
            }
            GameFont font = Text.Font;
            bool wrap = Text.WordWrap;
            try
            {
                Text.Font = GameFont.Small;
                Text.WordWrap = true;
                var projects = DefDatabase<ResearchProjectDef>.AllDefsListForReading;
                // Wrapped heights can only be measured on the main thread; both passes first size the title for its best two-line split.
                bool canMeasureWrap = UnityData.IsInMainThread;
                float twoLines = MaxTitleLines * Text.LineHeightOf(GameFont.Small) + 1f;
                float textArea = TextAreaWidth;
                float costWidth = 0f;
                foreach (ResearchProjectDef project in projects)
                {
                    costWidth = Mathf.Max(costWidth, ResearchLevels.HasLevel(project) ? ResearchLevels.Width : TextWidth(ResearchOrganizedMain.FormatPoints(ShownCost(project))));
                    string label = project.LabelCap;
                    float title = TextWidth(label);
                    float extras = RequirementsWidth(project);
                    if (title <= textArea - extras) continue;
                    textArea = Mathf.Max(textArea, Mathf.Ceil(TwoLineWidth(label)) + WrapSlack + extras);
                    if (canMeasureWrap)
                        while (textArea - extras < title && Text.CalcHeight(label, Mathf.Max(1f, textArea - extras)) > twoLines) textArea += TextAreaStep;
                }
                CostColumnWidth = costWidth + 2f;
                Width = Mathf.Ceil(NameOffset + textArea + ItemGap + SeparatorWidth + CostPadding + CostColumnWidth + InnerMargin);
            }
            catch (Exception ex)
            {
                Log.Warning($"[Research: Organized] Could not measure research titles; cards use an estimated width. {ex.Message}");
                Width = 400f;
            }
            finally
            {
                Text.Font = font;
                Text.WordWrap = wrap;
            }
        }

        /// <summary>Adjusted for the player's tech level once a game has a player faction, the base cost before that.</summary>
        private static float ShownCost(ResearchProjectDef project) =>
            Current.Game?.World?.factionManager?.OfPlayer != null ? project.CostApparent : project.Cost;

        /// <summary>The narrowest width that fits the title on two lines without breaking a word: the wider line of its best split at a space.</summary>
        private static float TwoLineWidth(string label)
        {
            string[] words = label.Split(' ');
            if (words.Length < 2) return TextWidth(label);
            float best = float.MaxValue;
            for (int split = 1; split < words.Length; split++)
            {
                float first = TextWidth(string.Join(" ", words, 0, split));
                float second = TextWidth(string.Join(" ", words, split, words.Length - split));
                best = Mathf.Min(best, Mathf.Max(first, second));
            }
            return best;
        }

        /// <summary>0 for projects with neither.</summary>
        public static float RequirementsWidth(ResearchProjectDef project)
        {
            float width = 0f;
            if (project.TechprintCount > 0) width += ItemGap + RequirementIconSize + TextWidth($"{project.TechprintCount}/{project.TechprintCount}");
            if (project.RequiredAnalyzedThingCount > 0) width += ItemGap + RequirementIconSize + TextWidth($"{project.RequiredAnalyzedThingCount}/{project.RequiredAnalyzedThingCount}");
            return width;
        }

        /// <summary>Falls back to an estimate when the font can't be measured yet.</summary>
        private static float TextWidth(string text)
        {
            if (text.NullOrEmpty()) return 0f;
            try
            {
                float width = Text.CalcSize(text).x;
                if (width > 0f) return width;
            }
            catch (Exception)
            {
            }
            return text.Length * 7.5f;
        }
    }
}
