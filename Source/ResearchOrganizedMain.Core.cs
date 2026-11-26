using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ResearchOrganized
{
    public static partial class ResearchOrganizedMain
    {
        // With UI Rethemed - Core: a 6px window margin around Core's 40px title bar, and vanilla's 18px margin kept around the contents.
        private const float CoreWindowMargin = 6f;
        private const float CoreTitleBarHeight = 40f;
        private const float CoreContentInset = Window.StandardMargin - CoreWindowMargin;

        /// <summary>Draws Core's title bar in the given rect, given seconds since the window opened. Set by the add-on assembly, which loads only with Core.</summary>
        public static Action<Rect, float> CoreTitleBarDrawer;

        /// <summary>Set for the session when the drawer throws; the window then stays vanilla.</summary>
        private static bool coreTitleBarFailed;

        private static bool contentGroupOpen;
        private static float researchWindowOpenedAt;

        private static bool CoreTitleBarActive => CoreTitleBarDrawer != null && !coreTitleBarFailed;

        private static bool HasCoreTitleBar(Window window) => CoreTitleBarActive && window != null && window.GetType() == typeof(MainTabWindow_Research);

        /// <summary>Window.Margin postfix: the research window's margin narrows to Core's while it has the title bar.</summary>
        public static void CoreWindowMarginPostfix(Window __instance, ref float __result)
        {
            if (HasCoreTitleBar(__instance)) __result = CoreWindowMargin;
        }

        /// <summary>The window height the title bar adds: the bar, plus restoring vanilla's margin inside Core's narrower one.</summary>
        private static float CoreTitleBarExtraHeight => CoreTitleBarActive ? CoreTitleBarHeight + 2f * CoreContentInset : 0f;

        /// <summary>DoWindowContents prefix, run first: draws the title bar and moves vanilla's contents into a group below it.</summary>
        public static void BeginCoreTitleBar(MainTabWindow_Research __instance, ref Rect inRect)
        {
            contentGroupOpen = false;
            if (!HasCoreTitleBar(__instance)) return;
            try
            {
                CoreTitleBarDrawer(new Rect(0f, 0f, inRect.width, CoreTitleBarHeight), Time.realtimeSinceStartup - researchWindowOpenedAt);
            }
            catch (Exception ex)
            {
                coreTitleBarFailed = true;
                Log.Error($"[Research: Organized] UI Rethemed title bar failed; the research window stays vanilla: {ex}");
                return;
            }
            var content = new Rect(CoreContentInset, CoreTitleBarHeight + CoreContentInset,
                inRect.width - 2f * CoreContentInset, inRect.height - CoreTitleBarHeight - 2f * CoreContentInset);
            Widgets.BeginGroup(content);
            contentGroupOpen = true;
            inRect = content.AtZero();
        }

        /// <summary>DoWindowContents finalizer: closes the contents group, even when the window threw.</summary>
        public static void EndCoreTitleBar()
        {
            if (!contentGroupOpen) return;
            contentGroupOpen = false;
            Widgets.EndGroup();
        }

        /// <summary>Draws a research card's face with Core: rect, fill, progress fill, progress, outline, thick outline. Set by the add-on assembly.</summary>
        public static Action<Rect, Color, Color, float, Color, bool> CoreCardDrawer;

        /// <summary>Set for the session when the card drawer throws; cards then stay vanilla.</summary>
        private static bool coreCardsFailed;

        private static bool CoreCardsActive => CoreCardDrawer != null && !coreCardsFailed;

        /// <summary>Draws the card face with Core if active; false means vanilla should draw it.</summary>
        private static bool DrawCoreCard(Rect rect, Color fill, Color progressFill, float progress, Color outline, bool thickOutline)
        {
            if (!CoreCardsActive) return false;
            if (Event.current.type != EventType.Repaint) return true;
            try
            {
                CoreCardDrawer(rect, fill, progressFill, progress, outline, thickOutline);
                return true;
            }
            catch (Exception ex)
            {
                coreCardsFailed = true;
                Log.Error($"[Research: Organized] UI Rethemed research cards failed; cards stay vanilla: {ex}");
                return false;
            }
        }

        /// <summary>Replaces vanilla's square card hover highlight, which Core cards draw themselves.</summary>
        public static void CardHoverHighlight(Rect rect)
        {
            if (!CoreCardsActive) Widgets.DrawLightHighlight(rect);
        }

        /// <summary>ListProjects transpiler: the card hover highlight goes through <see cref="CardHoverHighlight"/>.</summary>
        public static IEnumerable<CodeInstruction> CardHoverTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var target = AccessTools.Method(typeof(Widgets), nameof(Widgets.DrawLightHighlight), new[] { typeof(Rect) });
            var replacement = AccessTools.Method(typeof(ResearchOrganizedMain), nameof(CardHoverHighlight));
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(target)) instruction.operand = replacement;
                yield return instruction;
            }
        }

        public static void ToggleFullScreen()
        {
            ResearchOrganizedMod.settings.fullScreenResearch = !ResearchOrganizedMod.settings.fullScreenResearch;
            ResearchOrganizedMod.settings.Write();
        }
    }
}
