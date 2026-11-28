using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ResearchOrganized
{
    public static partial class ResearchOrganizedMain
    {
        // Vanilla ListProjects draws inside the scroll view contracted by 20 px on every side.
        private const float TreeInset = 20f;
        private const float ScrollbarSize = 16f;
        private const float WheelSpeed = 20f;

        // A left-button drag that pans the tree, from the button going down until it comes up. Lifetime: window, reset on open.
        private static bool treeDragging;

        /// <summary>
        /// DrawRightRect transpiler: the scroll view gets the tree's full height instead of the window's, the mouse wheel
        /// goes through <see cref="ScrollTree"/>, and the scroll to the selected or searched project works vertically too.
        /// Leaves the method untouched, with a warning, when the calls aren't found.
        /// </summary>
        public static IEnumerable<CodeInstruction> TreeScrollTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var list = new List<CodeInstruction>(instructions);
            var scrollHorizontal = AccessTools.Method(typeof(Widgets), nameof(Widgets.ScrollHorizontal));
            var scrollHorizontally = AccessTools.Method(typeof(ScrollPositioner), nameof(ScrollPositioner.ScrollHorizontally));
            int heightIndex = -1, wheelIndex = -1, positionerIndex = -1;
            for (int i = 0; i < list.Count; i++)
            {
                if (heightIndex < 0 && i + 1 < list.Count && list[i].opcode == OpCodes.Ldc_R4 && list[i].operand is float value && value == ScrollbarSize && list[i + 1].opcode == OpCodes.Sub)
                    heightIndex = i + 1;
                else if (wheelIndex < 0 && list[i].Calls(scrollHorizontal)) wheelIndex = i;
                else if (positionerIndex < 0 && list[i].Calls(scrollHorizontally)) positionerIndex = i;
            }
            if (heightIndex < 0 || wheelIndex < 0 || positionerIndex < 0)
            {
                Log.Warning("[Research: Organized] Could not find the research tree's scroll view; it scrolls sideways only.");
                return list;
            }
            list[wheelIndex].operand = AccessTools.Method(typeof(ResearchOrganizedMain), nameof(ScrollTree));
            list[positionerIndex].opcode = OpCodes.Call;
            list[positionerIndex].operand = AccessTools.Method(typeof(ResearchOrganizedMain), nameof(ScrollToInterest));
            list.InsertRange(heightIndex + 1, new[]
            {
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ResearchOrganizedMain), nameof(TreeViewHeight)))
            });
            return list;
        }

        /// <summary>The scroll view's height: vanilla's, or the current tab's tree with its padding when that is taller.</summary>
        public static float TreeViewHeight(float vanillaHeight, MainTabWindow_Research window)
        {
            ResearchTabDef tab = window.CurTab;
            return tab == null ? vanillaHeight : Mathf.Max(vanillaHeight, TabBottom(tab) + 2f * TreeInset);
        }

        /// <summary>Stands in for Widgets.ScrollHorizontal: the wheel scrolls sideways, or up and down with Shift, and dragging
        /// empty space with the left button pans the tree.</summary>
        public static void ScrollTree(Rect outRect, ref Vector2 scrollPosition, Rect viewRect, float scrollWheelSpeed)
        {
            Event current = Event.current;
            switch (current.type)
            {
                case EventType.ScrollWheel:
                    if (!current.shift || !Mouse.IsOver(outRect)) break;
                    scrollPosition.y += current.delta.y * WheelSpeed;
                    ClampTreeScroll(outRect, ref scrollPosition, viewRect);
                    current.Use();
                    return;
                case EventType.MouseDown:
                    // A release missed outside the window ends the drag here.
                    treeDragging = false;
                    if (current.button != 0) break;
                    var content = new Rect(outRect.x, outRect.y, outRect.width - ScrollbarSize, outRect.height - ScrollbarSize);
                    if (!content.Contains(current.mousePosition)) break;
                    if (OverCard(current.mousePosition - outRect.position + scrollPosition)) break;
                    treeDragging = true;
                    current.Use();
                    return;
                case EventType.MouseDrag:
                    if (!treeDragging || current.button != 0) break;
                    scrollPosition -= current.delta;
                    ClampTreeScroll(outRect, ref scrollPosition, viewRect);
                    current.Use();
                    return;
                case EventType.MouseUp:
                    if (!treeDragging || current.button != 0) break;
                    treeDragging = false;
                    current.Use();
                    return;
            }
            Widgets.ScrollHorizontal(outRect, ref scrollPosition, viewRect, scrollWheelSpeed);
        }

        /// <summary>Stands in for ScrollPositioner.ScrollHorizontally: scrolls to the project of interest in both directions.</summary>
        public static void ScrollToInterest(ScrollPositioner positioner, ref Vector2 scrollPosition, Vector2 outRectSize)
        {
            positioner.Scroll(ref scrollPosition, outRectSize, true, true);
        }

        private static void ClampTreeScroll(Rect outRect, ref Vector2 scrollPosition, Rect viewRect)
        {
            scrollPosition.x = Mathf.Clamp(scrollPosition.x, 0f, Mathf.Max(0f, viewRect.width - outRect.width + ScrollbarSize));
            scrollPosition.y = Mathf.Clamp(scrollPosition.y, 0f, Mathf.Max(0f, viewRect.height - outRect.height + ScrollbarSize));
        }

        /// <summary>Whether a point in the scroll view's content is on a card of the open tab.</summary>
        private static bool OverCard(Vector2 point)
        {
            ResearchTabDef tab = Find.WindowStack.WindowOfType<MainTabWindow_Research>()?.CurTab;
            if (tab == null) return false;
            point -= new Vector2(TreeInset, TreeInset);
            foreach (ResearchProjectDef project in DefDatabase<ResearchProjectDef>.AllDefsListForReading)
            {
                if (project.tab != tab) continue;
                var card = new Rect(project.ResearchViewX * 190f, project.ResearchViewY * 100f, CardMetrics.Width, CardMetrics.Height);
                if (card.Contains(point)) return true;
            }
            return false;
        }

        private static void ResetTreeDrag() => treeDragging = false;
    }
}
