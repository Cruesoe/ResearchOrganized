using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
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
        private static readonly MethodInfo FillableBarMethod = AccessTools.Method(typeof(Widgets), nameof(Widgets.FillableBar),
            new[] { typeof(Rect), typeof(float), typeof(Texture2D), typeof(Texture2D), typeof(bool) });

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

        public static Rect ActiveProjectBar(Rect rect, float fillPercent, Texture2D fillTex, Texture2D bgTex, bool doBorder)
        {
            if (!CoreActiveProjectActive) return Widgets.FillableBar(rect, fillPercent, fillTex, bgTex, doBorder);
            if (Event.current.type != EventType.Repaint) return rect;
            try
            {
                CoreProgressBarDrawer(rect, fillPercent);
                return rect;
            }
            catch (Exception ex)
            {
                FailActiveProject(ex);
                return Widgets.FillableBar(rect, fillPercent, fillTex, bgTex, doBorder);
            }
        }

        private static void FailActiveProject(Exception ex)
        {
            coreActiveProjectFailed = true;
            Log.Error($"[Research: Organized] UI Rethemed active project box failed; it stays vanilla: {ex}");
        }

        public static IEnumerable<CodeInstruction> ActiveProjectBoxTranspiler(IEnumerable<CodeInstruction> instructions, MethodBase original) =>
            RedirectCall(instructions, original, DrawMenuSectionMethod, nameof(ActiveProjectBox));

        public static IEnumerable<CodeInstruction> ActiveProjectBarTranspiler(IEnumerable<CodeInstruction> instructions, MethodBase original) =>
            RedirectCall(instructions, original, FillableBarMethod, nameof(ActiveProjectBar));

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
