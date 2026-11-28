using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace ResearchOrganized
{
    public static partial class ResearchOrganizedMain
    {
        private sealed class CardText
        {
            public float progress = -1f;
            public float cost = -1f;
            public string costText;
            public int timeStamp = -1;
            public string timeText;
            public int techprintsApplied = -1;
            public string techprintText;
            public int studied = -1;
            public string studyText;
            public float studyWidth;
            public float techprintWidth;
            public string label;
        }

        private static readonly CachedTexture TechprintTex = new CachedTexture("UI/Icons/Research/Techprint");
        private static readonly CachedTexture StudyTex = new CachedTexture("UI/Icons/Study");
        private static readonly Texture2D PipFilledTex = BuildPipTexture(32, true);
        private static readonly Texture2D PipEmptyTex = BuildPipTexture(32, false);
        private static readonly Color BadgeBackground = new Color(0.08f, 0.08f, 0.09f, 0.85f);
        private static readonly Color TimeColor = new Color(0.72f, 0.74f, 0.77f);
        private const float BadgeSize = 16f;

        // Card texts per project, rebuilt only when what they show changes. Lifetime: session.
        private static readonly Dictionary<ResearchProjectDef, CardText> cardTexts = new Dictionary<ResearchProjectDef, CardText>();

        /// <summary>Draws a card's contents over its face, as Semi Random Research's cards: icon, title, level pips, techprint and
        /// study counts, and the cost column with the time to finish. Vanilla's own label, cost row and knowledge strip are skipped.</summary>
        private static void DrawCardContents(Rect rect, ResearchProjectDef project, Color textColor, Color lineColor)
        {
            bool repaint = Event.current.type == EventType.Repaint;
            if (!repaint) return;

            Color oldColor = GUI.color;
            TextAnchor oldAnchor = Text.Anchor;
            GameFont oldFont = Text.Font;
            bool oldWrap = Text.WordWrap;
            try
            {
                Text.Font = GameFont.Small;
                Text.WordWrap = false;

                float firstSeparatorX = rect.x + CardMetrics.InnerMargin + CardMetrics.IconSize + 2f * CardMetrics.InnerMargin;
                var costRect = new Rect(rect.xMax - CardMetrics.InnerMargin - CardMetrics.CostColumnWidth, rect.y, CardMetrics.CostColumnWidth, rect.height);
                float secondSeparatorX = costRect.x - CardMetrics.CostPadding - CardMetrics.SeparatorWidth;
                Widgets.DrawLine(new Vector2(firstSeparatorX, rect.y), new Vector2(firstSeparatorX, rect.yMax), lineColor, CardMetrics.SeparatorWidth);
                Widgets.DrawLine(new Vector2(secondSeparatorX, rect.y), new Vector2(secondSeparatorX, rect.yMax), lineColor, CardMetrics.SeparatorWidth);

                float nameX = firstSeparatorX + CardMetrics.SeparatorWidth + CardMetrics.NamePadding;
                float right = secondSeparatorX - CardMetrics.ItemGap;
                CardText texts = TextsFor(project);

                if (!project.IsHidden)
                {
                    GUI.color = Color.white;
                    var iconRect = new Rect(rect.x + CardMetrics.InnerMargin, rect.y + (rect.height - CardMetrics.IconSize) / 2f, CardMetrics.IconSize, CardMetrics.IconSize);
                    ProjectIcons.Draw(iconRect, project);
                    if (ModsConfig.AnomalyActive && project.knowledgeCategory != null) DrawKnowledgeBadge(rect, project.knowledgeCategory);

                    if (ResearchLevels.ShowLevels && ResearchLevels.TryGet(project, out int level, out int levels))
                    {
                        float width = CardMetrics.PipsWidth(levels);
                        DrawPips(new Rect(right - width, rect.y, width, rect.height), level, levels, PipColor(project));
                        right -= width + CardMetrics.ItemGap;
                    }

                    Text.Anchor = TextAnchor.MiddleLeft;
                    if (project.RequiredAnalyzedThingCount > 0)
                        right = DrawRequirement(rect, right, StudyTex.Texture, texts.studyText, texts.studyWidth, project.AnalyzedThingsRequirementsMet);
                    if (project.TechprintCount > 0)
                        right = DrawRequirement(rect, right, TechprintTex.Texture, texts.techprintText, texts.techprintWidth, project.TechprintRequirementMet);
                }

                GUI.color = textColor;
                Text.Anchor = TextAnchor.MiddleLeft;
                Text.WordWrap = true;
                Widgets.Label(new Rect(nameX, rect.y, Mathf.Max(0f, right - nameX), rect.height), project.IsHidden ? HiddenLabel : texts.label);
                Text.WordWrap = false;

                if (!project.IsHidden)
                {
                    Text.Anchor = TextAnchor.MiddleCenter;
                    if (texts.timeText == null)
                    {
                        GUI.color = textColor;
                        Widgets.Label(costRect, texts.costText);
                    }
                    else
                    {
                        GUI.color = textColor;
                        Widgets.Label(new Rect(costRect.x, rect.y + 2f, costRect.width, rect.height / 2f - 2f), texts.costText);
                        GUI.color = TimeColor;
                        Widgets.Label(new Rect(costRect.x, rect.y + rect.height / 2f, costRect.width, rect.height / 2f - 2f), texts.timeText);
                    }
                }
            }
            finally
            {
                GUI.color = oldColor;
                Text.Anchor = oldAnchor;
                Text.Font = oldFont;
                Text.WordWrap = oldWrap;
            }
        }

        private static string hiddenLabel;
        private static string HiddenLabel => hiddenLabel ?? (hiddenLabel = $"({"UnknownResearch".Translate()})");

        /// <summary>The project's texts, rebuilt when its progress, cost, requirements or the speed record change.</summary>
        private static CardText TextsFor(ResearchProjectDef project)
        {
            if (!cardTexts.TryGetValue(project, out CardText texts))
            {
                texts = new CardText { label = project.LabelCap.ToString() };
                cardTexts[project] = texts;
            }
            float progress = project.ProgressApparent;
            float cost = project.CostApparent;
            if (progress != texts.progress || cost != texts.cost)
            {
                texts.progress = progress;
                texts.cost = cost;
                // Progress shows as the card's fill, so the column holds the cost alone.
                texts.costText = FormatPoints(cost);
                texts.timeStamp = -1;
            }
            int stamp = GameComponent_ResearchSpeed.SampleStamp;
            if (texts.timeStamp != stamp)
            {
                texts.timeStamp = stamp;
                float days = GameComponent_ResearchSpeed.Instance?.DaysToFinish(project) ?? -1f;
                texts.timeText = days > 0f ? FormatDuration(days) : null;
            }
            if (project.TechprintCount > 0 && project.TechprintsApplied != texts.techprintsApplied)
            {
                texts.techprintsApplied = project.TechprintsApplied;
                texts.techprintText = $"{texts.techprintsApplied}/{project.TechprintCount}";
                texts.techprintWidth = Text.CalcSize(texts.techprintText).x;
            }
            if (project.RequiredAnalyzedThingCount > 0 && project.AnalyzedThingsCompleted != texts.studied)
            {
                texts.studied = project.AnalyzedThingsCompleted;
                texts.studyText = $"{texts.studied}/{project.RequiredAnalyzedThingCount}";
                texts.studyWidth = Text.CalcSize(texts.studyText).x;
            }
            return texts;
        }

        public static string FormatPoints(float points) => points % 1f == 0f || points >= 100f ? points.ToString("N0") : points.ToString("0.#");

        /// <summary>The longest time texts a card can show, for sizing its cost column.</summary>
        public static IEnumerable<string> WidestTimeTexts()
        {
            yield return FormatDuration(23f / 24f);
            yield return FormatDuration(GenDate.DaysPerYear - 1f);
            yield return FormatDuration(100000f);
        }

        /// <summary>"~5 hours", "~12 days" or "~1.5 years".</summary>
        private static string FormatDuration(float days)
        {
            if (days < 1f) return "ResearchOrganized_TimeHours".Translate(Mathf.Max(1, Mathf.RoundToInt(days * 24f)));
            if (days < GenDate.DaysPerYear) return "ResearchOrganized_TimeDays".Translate(Mathf.Max(1, Mathf.RoundToInt(days)));
            return "ResearchOrganized_TimeYears".Translate((days / GenDate.DaysPerYear).ToString("0.#"));
        }

        /// <summary>A techprint or study count right-aligned at <paramref name="right"/>; returns the new right edge.</summary>
        private static float DrawRequirement(Rect rect, float right, Texture2D icon, string text, float textWidth, bool met)
        {
            if (text == null) return right;
            GUI.color = met ? Color.white : ColorLibrary.RedReadable;
            Widgets.Label(new Rect(right - textWidth, rect.y, textWidth, rect.height), text);
            GUI.color = Color.white;
            float iconX = right - textWidth - CardMetrics.RequirementIconSize - 2f;
            GUI.DrawTexture(new Rect(iconX, rect.y + (rect.height - CardMetrics.RequirementIconSize) / 2f, CardMetrics.RequirementIconSize, CardMetrics.RequirementIconSize), icon);
            return iconX - CardMetrics.ItemGap;
        }

        /// <summary>Anomaly's knowledge category, as a small badge in the icon box's bottom-left corner.</summary>
        private static void DrawKnowledgeBadge(Rect card, KnowledgeCategoryDef category)
        {
            var badge = new Rect(card.x + 2f, card.yMax - BadgeSize - 2f, BadgeSize, BadgeSize);
            Widgets.DrawBoxSolid(badge, BadgeBackground);
            GUI.color = category.color;
            GUI.DrawTexture(badge.ContractedBy(1f), category.Tex, ScaleMode.ScaleToFit);
            GUI.color = Color.white;
        }

        private static void DrawPips(Rect rect, int level, int levels, Color color)
        {
            GUI.color = color;
            float y = rect.y + (rect.height - CardMetrics.PipSize) / 2f;
            for (int i = 0; i < levels; i++)
            {
                var pip = new Rect(rect.x + i * (CardMetrics.PipSize + CardMetrics.PipGap), y, CardMetrics.PipSize, CardMetrics.PipSize);
                GUI.DrawTexture(pip, i < level ? PipFilledTex : PipEmptyTex);
            }
            GUI.color = Color.white;
        }

        /// <summary>The era's color, lightened so the pips stand out on the card.</summary>
        private static Color PipColor(ResearchProjectDef project)
        {
            Color era = ResearchOrganizedMod.settings.disableCustomColors ? Color.white : ResolveColorSet(project).finished;
            return Color.Lerp(era, Color.white, 0.45f);
        }

        /// <summary>A white disc, filled or as a ring, tinted by GUI.color when drawn. Built in code so the mod ships no texture.</summary>
        private static Texture2D BuildPipTexture(int size, bool filled)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float radius = size / 2f;
            float ring = size * 0.2f;
            for (int row = 0; row < size; row++)
            {
                for (int column = 0; column < size; column++)
                {
                    float distance = Vector2.Distance(new Vector2(column + 0.5f, row + 0.5f), new Vector2(radius, radius));
                    float alpha = Mathf.Clamp01(radius - distance);
                    if (!filled) alpha = Mathf.Min(alpha, Mathf.Clamp01(distance - (radius - ring)));
                    texture.SetPixel(column, row, new Color(1f, 1f, 1f, alpha));
                }
            }
            texture.Apply();
            return texture;
        }

        /// <summary>ResearchProjectDef.GetTip postfix: adds the project's level and its Anomaly knowledge category.</summary>
        public static void AppendCardTip(ResearchProjectDef __instance, ref string __result)
        {
            if (ResearchLevels.ShowLevels && ResearchLevels.TryGet(__instance, out int level, out int levels))
                __result += "\n\n" + "ResearchOrganized_LevelTip".Translate(level, levels);
            if (ModsConfig.AnomalyActive && __instance.knowledgeCategory != null)
                __result += "\n" + "KnowledgeCategory".Translate() + ": " + __instance.knowledgeCategory.LabelCap;
        }
    }
}
