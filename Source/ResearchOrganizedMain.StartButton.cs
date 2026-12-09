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
        /// <summary>Arguments: rect, label; returns whether it was clicked. Set by the add-on assembly.</summary>
        public static Func<Rect, string, bool> CoreButtonDrawer;

        /// <summary>Set for the session when the button drawer throws; buttons then stay vanilla.</summary>
        private static bool coreButtonFailed;

        private static readonly MethodInfo ButtonTextMethod = AccessTools.Method(typeof(Widgets), nameof(Widgets.ButtonText),
            new[] { typeof(Rect), typeof(string), typeof(bool), typeof(bool), typeof(bool), typeof(TextAnchor?) });

        /// <summary>Widgets.ButtonText, drawn as a Core button while the exact research window draws under Core's title bar.</summary>
        public static bool ThemedButtonText(Rect rect, string label, bool drawBackground = true, bool doMouseoverSound = true, bool active = true, TextAnchor? overrideTextAnchor = null)
        {
            if (!contentGroupOpen || CoreButtonDrawer == null || coreButtonFailed || !drawBackground || !active)
                return Widgets.ButtonText(rect, label, drawBackground, doMouseoverSound, active, overrideTextAnchor);
            try
            {
                return CoreButtonDrawer(rect, label);
            }
            catch (Exception ex)
            {
                coreButtonFailed = true;
                Log.Error($"[Research: Organized] UI Rethemed button failed; buttons stay vanilla: {ex}");
                return Widgets.ButtonText(rect, label, drawBackground, doMouseoverSound, active, overrideTextAnchor);
            }
        }

        /// <summary>DrawStartButton transpiler: the Research and Stop buttons go through <see cref="ThemedButtonText"/>.</summary>
        public static IEnumerable<CodeInstruction> StartButtonTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var themed = AccessTools.Method(typeof(ResearchOrganizedMain), nameof(ThemedButtonText));
            bool found = false;
            foreach (CodeInstruction instruction in instructions)
            {
                if (ButtonTextMethod != null && instruction.Calls(ButtonTextMethod))
                {
                    instruction.operand = themed;
                    found = true;
                }
                yield return instruction;
            }
            if (!found) Log.Warning("[Research: Organized] Could not find the research start button; it stays vanilla under UI Rethemed.");
        }
    }
}
