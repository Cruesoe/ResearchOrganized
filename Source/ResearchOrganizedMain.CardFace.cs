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
            public float cost = -1f;
            public string costText;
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
        private static readonly Color BadgeBackground = new Color(0.08f, 0.08f, 0.09f, 0.85f);

        // Card texts per project, rebuilt only when what they show changes. Lifetime: session.
        private static readonly Dictionary<ResearchProjectDef, CardText> cardTexts = new Dictionary<ResearchProjectDef, CardText>();

        /// <summary>As Semi Random Research's cards: icon (unless Project Icons is off), title, techprint and study counts, and the cost column, or Research: Unified's symbols in its place; vanilla's label, cost row and knowledge strip are skipped.</summary>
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

                bool showIcon = CardMetrics.ShowIcons;
                var costRect = new Rect(rect.xMax - CardMetrics.InnerMargin - CardMetrics.CostColumnWidth, rect.y, CardMetrics.CostColumnWidth, rect.height);
                float secondSeparatorX = costRect.x - CardMetrics.CostPadding - CardMetrics.SeparatorWidth;
                if (showIcon)
                {
                    float firstSeparatorX = rect.x + CardMetrics.IconColumnWidth;
                    Widgets.DrawLine(new Vector2(firstSeparatorX, rect.y), new Vector2(firstSeparatorX, rect.yMax), lineColor, CardMetrics.SeparatorWidth);
                }
                Widgets.DrawLine(new Vector2(secondSeparatorX, rect.y), new Vector2(secondSeparatorX, rect.yMax), lineColor, CardMetrics.SeparatorWidth);

                float nameX = rect.x + CardMetrics.NameOffset;
                float right = secondSeparatorX - CardMetrics.ItemGap;
                CardText texts = TextsFor(project);

                if (!project.IsHidden)
                {
                    GUI.color = Color.white;
                    if (showIcon)
                    {
                        var iconRect = new Rect(rect.x + CardMetrics.InnerMargin, rect.y + (rect.height - CardMetrics.IconSize) / 2f, CardMetrics.IconSize, CardMetrics.IconSize);
                        ProjectIcons.Draw(iconRect, project);
                    }
                    if (ModsConfig.AnomalyActive && project.knowledgeCategory != null) DrawKnowledgeBadge(rect, project.knowledgeCategory);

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
                    GUI.color = textColor;
                    if (!ResearchLevels.Draw(costRect, project))
                        Widgets.Label(costRect, texts.costText);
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

        /// <summary>Rebuilt when progress, cost, requirements or the speed record change.</summary>
        private static CardText TextsFor(ResearchProjectDef project)
        {
            if (!cardTexts.TryGetValue(project, out CardText texts))
            {
                texts = new CardText { label = project.LabelCap.ToString() };
                cardTexts[project] = texts;
            }
            float cost = project.CostApparent;
            if (cost != texts.cost)
            {
                texts.cost = cost;
                texts.costText = FormatPoints(cost);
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

        /// <summary>Returns the new right edge.</summary>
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

        private static void DrawKnowledgeBadge(Rect card, KnowledgeCategoryDef category)
        {
            var badge = new Rect(card.x + CardMetrics.BadgeInset, card.yMax - CardMetrics.BadgeSize - CardMetrics.BadgeInset, CardMetrics.BadgeSize, CardMetrics.BadgeSize);
            Widgets.DrawBoxSolid(badge, BadgeBackground);
            GUI.color = category.color;
            GUI.DrawTexture(badge.ContractedBy(1f), category.Tex, ScaleMode.ScaleToFit);
            GUI.color = Color.white;
        }

        public static void AppendCardTip(ResearchProjectDef __instance, ref string __result)
        {
            if (ModsConfig.AnomalyActive && __instance.knowledgeCategory != null)
                __result += "\n" + "KnowledgeCategory".Translate() + ": " + __instance.knowledgeCategory.LabelCap;
            Queue.QueueUi.AppendCardTip(__instance, ref __result);
        }
    }
}
