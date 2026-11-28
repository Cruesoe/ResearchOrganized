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

        /// <summary>Title width a card aims for; longer titles wrap onto a second line, and it widens only until every title fits in two.</summary>
        public const float TitleWidth = 140f;
        public const int MaxTitleLines = 2;
        private const float TitleWidthStep = 10f;

        /// <summary>Measures every title, with its techprint and study counts and room for five pips, and sets the width.</summary>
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
                float titleWidth = TitleWidth;
                foreach (ResearchProjectDef project in projects)
                {
                    string label = project.LabelCap;
                    if (TextWidth(label) <= titleWidth) continue;
                    if (canMeasureWrap)
                        while (titleWidth < TextWidth(label) && Text.CalcHeight(label, titleWidth) > twoLines) titleWidth += TitleWidthStep;
                    else
                        titleWidth = Mathf.Max(titleWidth, Mathf.Ceil(TextWidth(label) / MaxTitleLines) + TitleWidthStep);
                }

                float widest = 0f;
                foreach (ResearchProjectDef project in projects)
                {
                    float width = Mathf.Min(TextWidth(project.LabelCap), titleWidth) + RequirementsWidth(project);
                    if (width > widest) widest = width;
                }
                float pips = ResearchLevels.ShowLevels ? ItemGap + PipsWidth(MaxPips) : 0f;
                CostColumnWidth = Mathf.Max(TextWidth("88,888/88,888"), TextWidth("~88 hours")) + 2f;
                Width = Mathf.Ceil(NameOffset + widest + pips + ItemGap + SeparatorWidth + CostPadding + CostColumnWidth + InnerMargin);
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
