using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ResearchOrganized
{
    public static partial class ResearchOrganizedMain
    {
        /// <summary>The active project box's background. Set by the add-on assembly.</summary>
        public static Action<Rect> CoreActiveProjectBoxDrawer;

        /// <summary>Arguments: rect, fill percent. Set by the add-on assembly.</summary>
        public static Action<Rect, float> CoreProgressBarDrawer;

        /// <summary>Set for the session when either drawer throws; the box then stays vanilla.</summary>
        private static bool coreActiveProjectFailed;

        private static readonly MethodInfo DrawMenuSectionMethod = AccessTools.Method(typeof(Widgets), nameof(Widgets.DrawMenuSection), new[] { typeof(Rect) });
        private const float BarInset = 15f;
        private const float BarTextPadding = 10f;
        private const float BarTextGap = 8f;

        // Rebuilt when a project's apparent progress or cost changes. Lifetime: session.
        private static readonly Dictionary<ResearchProjectDef, ProgressText> progressTexts = new Dictionary<ResearchProjectDef, ProgressText>();

        private sealed class ProgressText
        {
            public float progress = -1f;
            public float cost = -1f;
            public bool hidesCost;
            public string percent;
            public float percentWidth;
            public string tip;
        }

        private static ProgressText ProgressTextFor(ResearchProjectDef project)
        {
            if (!progressTexts.TryGetValue(project, out var text)) progressTexts[project] = text = new ProgressText();
            float progress = project.ProgressApparent;
            float cost = project.CostApparent;
            bool hidesCost = ResearchLevels.HidesCost(project);
            if (text.progress != progress || text.cost != cost || text.hidesCost != hidesCost)
            {
                text.progress = progress;
                text.cost = cost;
                text.hidesCost = hidesCost;
                text.percent = Mathf.FloorToInt(project.ProgressPercent * 100f) + "%";
                text.percentWidth = Text.CalcSize(text.percent).x;
                text.tip = project.LabelCap + "\n" + (hidesCost ? text.percent : project.ProgressApparentString + " / " + cost.ToString("F0"));
            }
            return text;
        }

        /// <summary>Only while the exact research window draws under Core's title bar.</summary>
        private static bool CoreActiveProjectActive => contentGroupOpen && CoreActiveProjectBoxDrawer != null && CoreProgressBarDrawer != null && !coreActiveProjectFailed;

        public static void ActiveProjectBox(Rect rect)
        {
            if (!CoreActiveProjectActive)
            {
                Widgets.DrawMenuSection(rect);
                return;
            }
            if (Event.current.type != EventType.Repaint) return;
            try
            {
                CoreActiveProjectBoxDrawer(rect);
            }
            catch (Exception ex)
            {
                FailActiveProject(ex);
                Widgets.DrawMenuSection(rect);
            }
        }

        /// <summary>DrawProjectProgress prefix: draws the bar with the project's name on its left and its progress as a percentage on its right, in place of vanilla's name above and points inside.</summary>
        public static bool ActiveProjectProgressPrefix(Rect rect, ResearchProjectDef project, string prefixTitle, float prefixWidth)
        {
            if (!CoreActiveProjectActive || project == null) return true;
            TextAnchor anchor = Text.Anchor;
            GameFont font = Text.Font;
            bool wrap = Text.WordWrap;
            try
            {
                Text.Font = GameFont.Small;
                Rect bar = rect;
                if (!string.IsNullOrEmpty(prefixTitle))
                {
                    Text.Anchor = TextAnchor.MiddleLeft;
                    Widgets.Label(new Rect(rect.x, rect.y, prefixWidth, rect.height), prefixTitle + ":");
                    bar.xMin = rect.x + prefixWidth + 10f;
                }
                bar = bar.ContractedBy(BarInset);
                if (Event.current.type == EventType.Repaint) CoreProgressBarDrawer(bar, project.ProgressPercent);

                ProgressText texts = ProgressTextFor(project);
                Text.Anchor = TextAnchor.MiddleRight;
                Widgets.Label(new Rect(bar.xMax - BarTextPadding - texts.percentWidth, bar.y, texts.percentWidth, bar.height), texts.percent);

                var nameRect = new Rect(bar.x + BarTextPadding, bar.y, Mathf.Max(0f, bar.width - 2f * BarTextPadding - texts.percentWidth - BarTextGap), bar.height);
                Text.Anchor = TextAnchor.MiddleLeft;
                Text.WordWrap = true;
                Widgets.Label(nameRect, project.LabelCap);
                TooltipHandler.TipRegion(bar, texts.tip);
                return false;
            }
            catch (Exception ex)
            {
                FailActiveProject(ex);
                return true;
            }
            finally
            {
                Text.Anchor = anchor;
                Text.Font = font;
                Text.WordWrap = wrap;
            }
        }

        private static void FailActiveProject(Exception ex)
        {
            coreActiveProjectFailed = true;
            Log.Error($"[Research: Organized] UI Rethemed active project box failed; it stays vanilla: {ex}");
        }

        public static IEnumerable<CodeInstruction> ActiveProjectBoxTranspiler(IEnumerable<CodeInstruction> instructions, MethodBase original) =>
            RedirectCall(instructions, original, DrawMenuSectionMethod, nameof(ActiveProjectBox));

        /// <summary>Leaves the method untouched, with a warning, when the call isn't found.</summary>
        private static IEnumerable<CodeInstruction> RedirectCall(IEnumerable<CodeInstruction> instructions, MethodBase original, MethodInfo target, string replacement)
        {
            var list = new List<CodeInstruction>(instructions);
            var stand = AccessTools.Method(typeof(ResearchOrganizedMain), replacement);
            int found = 0;
            if (target != null)
            {
                foreach (var instruction in list)
                {
                    if (!instruction.Calls(target)) continue;
                    instruction.operand = stand;
                    found++;
                }
            }
            if (found == 0)
                Log.Warning($"[Research: Organized] Could not find {target?.Name ?? "a widget call"} in the research window's {original.Name}; the active project box stays vanilla.");
            return list;
        }
    }
}
