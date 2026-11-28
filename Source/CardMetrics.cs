using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace ResearchOrganized
{
    /// <summary>The research card's size and inner layout: one fixed height, and one width for every card,
    /// measured from the longest title as each layout pass starts. Lifetime: session, re-measured per pass.</summary>
    public static class CardMetrics
    {
        public const float VanillaWidth = 140f;
        public const float VanillaHeight = 50f;
        private const float RowGap = 13f;

        public const float Height = 48f;
        public const float InnerMargin = 4f;
        public const float IconSize = 32f;
        public const float NamePadding = 12f;
        public const float SeparatorWidth = 1f;
        public const float CostPadding = 4f;
        public const float ItemGap = 8f;
        public const float PipSize = 7f;
        public const float PipGap = 3f;
        public const int MaxPips = 5;
        public const float RequirementIconSize = 16f;

        /// <summary>Card width; vanilla's until the first measure.</summary>
        public static float Width { get; private set; } = VanillaWidth;

        public static float CostColumnWidth { get; private set; } = 60f;

        public static float CenterY => Height / 2f;

        /// <summary>Vanilla's row pitch is the card plus a 13 px gap; the shorter card keeps the gap.</summary>
        public static float RowStepFactor => (Height + RowGap) / (VanillaHeight + RowGap);

        /// <summary>Left edge of the title area, right of the icon box and its separator.</summary>
        public static float NameOffset => InnerMargin + IconSize + 2f * InnerMargin + SeparatorWidth + NamePadding;

        public static float PipsWidth(int count) => count <= 0 ? 0f : count * PipSize + (count - 1) * PipGap;

        /// <summary>Width a card's title, level pips and techprint and study counts share; titles wrap onto a second line in what's left,
        /// and it widens only until every title fits in two.</summary>
        public const float TextAreaWidth = 140f;
        public const int MaxTitleLines = 2;
        private const float TextAreaStep = 10f;

        /// <summary>Measures every title beside its own pips and counts, and the widest cost, and sets the width.</summary>
        public static void Measure()
        {
            GameFont font = Text.Font;
            bool wrap = Text.WordWrap;
            try
            {
                Text.Font = GameFont.Small;
                Text.WordWrap = true;
                var projects = DefDatabase<ResearchProjectDef>.AllDefsListForReading;
                // Wrapped heights can only be measured on the main thread; a background pass estimates two even lines.
                bool canMeasureWrap = UnityData.IsInMainThread;
                float twoLines = MaxTitleLines * Text.LineHeightOf(GameFont.Small) + 1f;
                float textArea = TextAreaWidth;
                float costWidth = 0f;
                foreach (ResearchProjectDef project in projects)
                {
                    costWidth = Mathf.Max(costWidth, TextWidth(ResearchOrganizedMain.FormatPoints(ShownCost(project))));
                    string label = project.LabelCap;
                    float title = TextWidth(label);
                    float extras = ExtrasWidth(project);
                    if (title <= textArea - extras) continue;
                    if (canMeasureWrap)
                        while (textArea - extras < title && Text.CalcHeight(label, Mathf.Max(1f, textArea - extras)) > twoLines) textArea += TextAreaStep;
                    else
                        textArea = Mathf.Max(textArea, Mathf.Ceil(title / MaxTitleLines) + TextAreaStep + extras);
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

        /// <summary>The cost a card shows: adjusted for the player's tech level once a game has a player faction, the base cost
        /// before that (the main menu pass). Loading a game reruns the pass with the adjusted cost.</summary>
        private static float ShownCost(ResearchProjectDef project) =>
            Current.Game?.World?.factionManager?.OfPlayer != null ? project.CostApparent : project.Cost;

        /// <summary>Width of the level pips and techprint and study counts shown after a title; 0 for projects with none.</summary>
        private static float ExtrasWidth(ResearchProjectDef project)
        {
            float width = RequirementsWidth(project);
            if (ResearchLevels.ShowLevels && ResearchLevels.TryGet(project, out _, out int levels)) width += ItemGap + PipsWidth(levels);
            return width;
        }

        /// <summary>Width of the techprint and study counts shown after a title; 0 for projects with neither.</summary>
        public static float RequirementsWidth(ResearchProjectDef project)
        {
            float width = 0f;
            if (project.TechprintCount > 0) width += ItemGap + RequirementIconSize + TextWidth($"{project.TechprintCount}/{project.TechprintCount}");
            if (project.RequiredAnalyzedThingCount > 0) width += ItemGap + RequirementIconSize + TextWidth($"{project.RequiredAnalyzedThingCount}/{project.RequiredAnalyzedThingCount}");
            return width;
        }

        /// <summary>Text width in the current font; falls back to an estimate when the font can't be measured yet.</summary>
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
