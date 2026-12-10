using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using ResearchOrganized.Queue;
using RimWorld;
using UnityEngine;
using Verse;

namespace ResearchOrganized
{
    public static partial class ResearchOrganizedMain
    {
        private static readonly MethodInfo CardWidthGetter = AccessTools.PropertyGetter(typeof(CardMetrics), nameof(CardMetrics.Width));
        private static readonly MethodInfo CardHeightGetter = AccessTools.Method(typeof(ResearchOrganizedMain), nameof(CardHeight));
        private static readonly MethodInfo CardCenterGetter = AccessTools.Method(typeof(ResearchOrganizedMain), nameof(CardCenterY));
        private static readonly MethodInfo KnowledgeStripGetter = AccessTools.Method(typeof(ResearchOrganizedMain), nameof(KnowledgeStripWidth));

        // Bottom of each tab's lowest card, for the scroll area. Lifetime: one layout pass.
        private static readonly Dictionary<ResearchTabDef, float> tabBottoms = new Dictionary<ResearchTabDef, float>();

        public static float CardHeight() => CardMetrics.Height;
        public static float CardCenterY() => CardMetrics.CenterY;

        private static readonly Action<MainTabWindow_Research, Rect, ResearchProjectDef, Color, Color> VanillaBottomRow =
            AccessTools.MethodDelegate<Action<MainTabWindow_Research, Rect, ResearchProjectDef, Color, Color>>(
                AccessTools.Method(typeof(MainTabWindow_Research), "DrawBottomRow"));

        /// <summary>Vanilla widens Anomaly knowledge cards by 14 px for their category strip; the new cards show it as a badge instead.</summary>
        public static float KnowledgeStripWidth() => CardMetrics.Classic ? 14f : 0f;

        public static void SkipCardLabel(Rect rect, string label)
        {
            if (CardMetrics.Classic) Widgets.Label(rect, label);
        }

        public static void SkipBottomRow(MainTabWindow_Research window, Rect rect, ResearchProjectDef project, Color techprintColor, Color studiedColor)
        {
            if (!CardMetrics.Classic || VanillaBottomRow == null) return;
            Rect row = QueueUi.ClassicBottomRow(rect, project, out int position);
            VanillaBottomRow(window, row, project, techprintColor, studiedColor);
            QueueUi.DrawClassicNumber(rect, project, position);
        }

        public static void SkipKnowledgeStrip(Rect position, Texture image, ScaleMode scaleMode)
        {
            if (CardMetrics.Classic) GUI.DrawTexture(position, image, scaleMode);
        }

        /// <summary>ListProjects and ViewSize transpiler: vanilla's fixed card size becomes the measured one; leaves the method untouched, with a warning, when the constants aren't found.</summary>
        public static IEnumerable<CodeInstruction> CardSizeTranspiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            var list = new List<CodeInstruction>(instructions);
            var label = AccessTools.Method(typeof(Widgets), nameof(Widgets.Label), new[] { typeof(Rect), typeof(string) });
            var bottomRow = AccessTools.Method(typeof(MainTabWindow_Research), "DrawBottomRow");
            var drawTexture = AccessTools.Method(typeof(GUI), nameof(GUI.DrawTexture), new[] { typeof(Rect), typeof(Texture), typeof(ScaleMode) });
            bool listProjects = original.Name == "ListProjects";
            int widths = 0;
            foreach (var instruction in list)
            {
                if (instruction.opcode == System.Reflection.Emit.OpCodes.Ldc_R4 && instruction.operand is float value)
                {
                    if (value == CardMetrics.VanillaWidth) { Replace(instruction, CardWidthGetter); widths++; }
                    else if (value == 14f) Replace(instruction, KnowledgeStripGetter);
                    else if (listProjects && value == CardMetrics.VanillaHeight) Replace(instruction, CardHeightGetter);
                    else if (listProjects && value == 25f) Replace(instruction, CardCenterGetter);
                }
                else if (listProjects && label != null && instruction.Calls(label))
                    instruction.operand = AccessTools.Method(typeof(ResearchOrganizedMain), nameof(SkipCardLabel));
                else if (listProjects && bottomRow != null && instruction.Calls(bottomRow))
                {
                    instruction.opcode = System.Reflection.Emit.OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(ResearchOrganizedMain), nameof(SkipBottomRow));
                }
                else if (listProjects && drawTexture != null && instruction.Calls(drawTexture))
                    instruction.operand = AccessTools.Method(typeof(ResearchOrganizedMain), nameof(SkipKnowledgeStrip));
            }
            if (widths < 2)
                Log.Warning($"[Research: Organized] Could not find the card size in the research window's {original.Name}; cards may overlap or be cut off.");
            return list;
        }

        private static void Replace(CodeInstruction instruction, MethodInfo getter)
        {
            instruction.opcode = System.Reflection.Emit.OpCodes.Call;
            instruction.operand = getter;
        }

        /// <summary>ViewSize postfix: the scroll area reaches the bottom of the tab's lowest card, which vanilla measures from its label.</summary>
        public static void ViewSizePostfix(ResearchTabDef tab, ref Vector2 __result)
        {
            if (tab == null) return;
            __result.y = Mathf.Max(__result.y, TabBottom(tab) + 24f);
        }

        private static float TabBottom(ResearchTabDef tab)
        {
            if (!tabBottoms.TryGetValue(tab, out float bottom))
            {
                bottom = 0f;
                foreach (ResearchProjectDef project in DefDatabase<ResearchProjectDef>.AllDefsListForReading)
                    if (project.tab == tab) bottom = Mathf.Max(bottom, project.ResearchViewY * 100f + CardMetrics.Height);
                tabBottoms[tab] = bottom;
            }
            return bottom;
        }

        private static void ClearCardCaches()
        {
            tabBottoms.Clear();
            cardTexts.Clear();
        }
    }
}
