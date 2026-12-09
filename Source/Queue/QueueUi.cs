using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace ResearchOrganized.Queue
{
    /// <summary>Queue badges, the card click and the left panel's button.</summary>
    public static class QueueUi
    {
        private const float BadgeHeight = 18f;
        private const float BadgePadding = 3f;
        private const float ClassicBadgeX = 4f;
        // As far as vanilla's bottom row moves over for a queue number when it also shows techprints or studies.
        private const float ClassicRequirementShift = 24f;
        private const float ButtonGap = 2f;
        private const float QueueButtonHeight = 24f;

        private static readonly Color BadgeBackground = new Color(0.08f, 0.08f, 0.09f, 0.85f);

        // Badge texts by position. Lifetime: session.
        private static readonly List<string> numbers = new List<string> { "" };
        private static readonly List<float> numberWidths = new List<float> { 0f };
        private static readonly List<string> classicNumbers = new List<string> { "" };

        private static string Number(int position, out float width)
        {
            while (numbers.Count <= position)
            {
                string text = numbers.Count.ToString();
                numbers.Add(text);
                numberWidths.Add(Text.CalcSize(text).x);
                classicNumbers.Add($"({text})");
            }
            width = numberWidths[position];
            return numbers[position];
        }

        public static void Clicked(ResearchProjectDef project)
        {
            if (!Event.current.shift) return;
            ResearchQueue.Active?.Toggle(project);
        }

        /// <summary>The new cards: a numbered box over the card's top-left corner, red while the project is blocked by more than prerequisites.</summary>
        public static void DrawBadge(Rect card, ResearchProjectDef project)
        {
            int position = ResearchQueue.Active?.Position(project) ?? 0;
            if (position == 0) return;
            string text = Number(position, out float width);
            var badge = new Rect(card.x + CardMetrics.BadgeInset, card.y + CardMetrics.BadgeInset,
                Mathf.Max(CardMetrics.BadgeSize, width + 2f * BadgePadding), BadgeHeight);
            Widgets.DrawBoxSolid(badge, BadgeBackground);
            Color color = GUI.color;
            TextAnchor anchor = Text.Anchor;
            GUI.color = Blocked(project) ? ColorLibrary.RedReadable : Color.cyan;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(badge, text);
            Text.Anchor = anchor;
            GUI.color = color;
        }

        /// <summary>Classic cards: "(n)" at the left of vanilla's bottom row, which moves over when it also shows techprints or studies.</summary>
        public static Rect ClassicBottomRow(Rect row, ResearchProjectDef project, out int position)
        {
            position = ResearchQueue.Active?.Position(project) ?? 0;
            if (position > 0 && (project.TechprintCount > 0 || project.RequiredAnalyzedThingCount > 0)) row.xMin += ClassicRequirementShift;
            return row;
        }

        public static void DrawClassicNumber(Rect row, ResearchProjectDef project, int position)
        {
            if (position == 0 || Event.current.type != EventType.Repaint) return;
            Number(position, out _);
            Color color = GUI.color;
            TextAnchor anchor = Text.Anchor;
            GUI.color = Blocked(project) ? ColorLibrary.RedReadable : Color.cyan;
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(row.x + ClassicBadgeX, row.y, row.width, row.height), classicNumbers[position]);
            Text.Anchor = anchor;
            GUI.color = color;
        }

        private static bool Blocked(ResearchProjectDef project) => project.PrerequisitesCompleted && !project.CanStartNow;

        /// <summary>DrawStartButton prefix: the start button gives up its lower part to "Add to queue" or "Remove from queue".</summary>
        public static void StartButtonPrefix(MainTabWindow_Research __instance, ref Rect startButRect)
        {
            ResearchQueue queue = ResearchQueue.Active;
            if (queue == null || __instance.GetType() != typeof(MainTabWindow_Research)) return;
            ResearchProjectDef project = ResearchOrganizedMain.SelectedProject(__instance);
            bool queued = project != null && queue.Contains(project);
            if (!queued && !ResearchQueue.CanQueue(project)) return;
            var button = new Rect(startButRect.x, startButRect.yMax - QueueButtonHeight, startButRect.width, QueueButtonHeight);
            startButRect.height -= QueueButtonHeight + ButtonGap;
            if (ResearchOrganizedMain.ThemedButtonText(button, TranslationCache.Get(queued ? "ResearchOrganized_QueueRemove" : "ResearchOrganized_QueueAdd")))
                queue.Toggle(project);
            TooltipHandler.TipRegion(button, TranslationCache.Get("ResearchOrganized_QueueButtonTip"));
        }

        public static void AppendCardTip(ResearchProjectDef project, ref string tip)
        {
            if (ResearchQueue.Active != null && (ResearchQueue.CanQueue(project) || ResearchQueue.Active.Contains(project)))
                tip += "\n\n" + TranslationCache.Get("ResearchOrganized_QueueCardTip");
        }
    }
}
