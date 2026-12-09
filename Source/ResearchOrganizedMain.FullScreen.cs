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
        private static readonly Texture2D EnterFullScreenTex = BuildFullScreenTexture(64, false);
        private static readonly Texture2D ExitFullScreenTex = BuildFullScreenTexture(64, true);
        private static readonly MethodInfo windowSetInitialSizeMethod = AccessTools.Method(typeof(Window), "SetInitialSizeAndPosition");
        private static readonly List<TabRecord> measureTabs = new List<TabRecord>();

        // Vanilla CoordToPixelsY: pixels per unit of researchViewY.
        private const float PixelsPerY = 100f;
        // Below the tab strip: 16 for the horizontal scrollbar and 20 of padding above and below the projects.
        private const float TreeViewPadding = 56f;

        private static bool fullScreenApplied;
        private static bool resizedThisFrame;

        /// <summary>The tallest tree that fits on screen, measured whenever the window draws, in either view; 0 until it has drawn this session.</summary>
        private static float measuredTreeHeight;

        /// <summary>0 for the normal layout.</summary>
        private static float layoutTreeHeight;

        // The fitting tree height and view the last layout pass used; 0 when not yet known.
        private static float layoutFitHeight;
        private static bool layoutFullScreen;

        private static float KnownFitHeight => measuredTreeHeight > 0f ? measuredTreeHeight : ResearchOrganizedMod.settings.fullScreenTreeHeight;

        private static float WantedLayoutTreeHeight =>
            !ResearchOrganizedMod.settings.fullScreenResearch ? 0f
            : measuredTreeHeight > 0f || !exportLayout ? measuredTreeHeight
            : ResearchOrganizedMod.settings.fullScreenTreeHeight;

        private static int RowsFor(float treeHeight, float yStep) =>
            treeHeight <= 0f ? 0 : Mathf.FloorToInt((treeHeight - CardMetrics.Height) / (yStep * PixelsPerY)) + 1;

        /// <summary>0 outside full screen.</summary>
        public static int FullScreenRows(float yStep) => RowsFor(layoutTreeHeight, yStep);

        /// <summary>Outside full screen, the windowed column cap or the rows that fit on screen, whichever is fewer; 0 in full screen or when neither is known.</summary>
        public static int WindowRows(float yStep)
        {
            if (layoutFullScreen) return 0;
            int fit = RowsFor(layoutFitHeight, yStep);
            int cap = GlobalWindowMaxNodesPerColumn;
            if (cap <= 0) return fit;
            return fit <= 0 ? cap : Mathf.Min(fit, cap);
        }

        private static void CaptureLayoutTreeHeight()
        {
            layoutTreeHeight = WantedLayoutTreeHeight;
            layoutFitHeight = KnownFitHeight;
            layoutFullScreen = ResearchOrganizedMod.settings.fullScreenResearch;
        }

        private static int EffectiveRows(float treeHeight) => Mathf.Max(GlobalMaxNodesPerColumn, RowsFor(treeHeight, GlobalYStep * CardMetrics.RowStepFactor));

        private static int FitRows(float treeHeight) => RowsFor(treeHeight, GlobalYStep * CardMetrics.RowStepFactor);

        /// <summary>Brackets point outwards to enter, inwards to exit; 4x4 supersampled, coordinates folded into the top-left quadrant.</summary>
        private static Texture2D BuildFullScreenTexture(int size, bool exit)
        {
            const int samples = 4;
            const float margin = 0.1f, arm = 0.3f, thickness = 0.1f;

            bool Inside(float x, float y)
            {
                float fx = Mathf.Min(x, 1f - x), fy = Mathf.Min(y, 1f - y);
                if (fx < margin || fy < margin || fx > margin + arm || fy > margin + arm) return false;
                // The bracket's corner sits at the outer edge to enter, and at the inner end of its arms to exit.
                float edge = exit ? margin + arm - thickness : margin;
                return (fy >= edge && fy <= edge + thickness) || (fx >= edge && fx <= edge + thickness);
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            for (int row = 0; row < size; row++)
            {
                for (int column = 0; column < size; column++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < samples; sy++)
                        for (int sx = 0; sx < samples; sx++)
                            if (Inside((column + (sx + 0.5f) / samples) / size, (row + (sy + 0.5f) / samples) / size)) hits++;
                    texture.SetPixel(column, size - 1 - row, new Color(1f, 1f, 1f, hits / (float)(samples * samples)));
                }
            }
            texture.Apply();
            return texture;
        }

        /// <summary>InitialSize postfix: full screen takes the whole height above the bottom bar; otherwise the window grows by Core's title bar, if shown.</summary>
        public static void FullScreenInitialSize(ref Vector2 __result)
        {
            if (ResearchOrganizedMod.settings.fullScreenResearch) __result.y = UI.screenHeight - 35;
            else __result.y = Mathf.Min(__result.y + CoreTitleBarExtraHeight, UI.screenHeight - 35);
        }

        /// <summary>DoWindowContents prefix: resizes the window when full screen was toggled, and redoes the layout when the view or the rows that fit have changed.</summary>
        public static void ApplyFullScreenSize(MainTabWindow_Research __instance)
        {
            resizedThisFrame = false;
            if (Event.current.type != EventType.Layout) return;
            bool fullScreen = ResearchOrganizedMod.settings.fullScreenResearch;
            if (fullScreen != fullScreenApplied)
            {
                // Leaving full screen lays the tree out for normal view first, since the window's height comes from the tallest tree.
                if (!fullScreen) OrganizeTabsAndLayout();
                fullScreenApplied = fullScreen;
                resizedThisFrame = true;
                windowSetInitialSizeMethod?.Invoke(__instance, null);
            }
            else if (EffectiveRows(WantedLayoutTreeHeight) != EffectiveRows(layoutTreeHeight) || ExportNeedsFullScreenPass || layoutFullScreen != fullScreen
                     || (!fullScreen && FitRows(KnownFitHeight) != FitRows(layoutFitHeight)))
            {
                OrganizeTabsAndLayout();
                if (fullScreen) return;
                // The normal window's height follows its tallest tree, which has changed.
                resizedThisFrame = true;
                windowSetInitialSizeMethod?.Invoke(__instance, null);
            }
        }

        public static void MeasureTreeHeight(MainTabWindow_Research __instance, Rect rightOutRect, float maxTabX)
        {
            if (resizedThisFrame || Event.current.type != EventType.Layout || __instance.GetType() != typeof(MainTabWindow_Research)) return;
            var tabs = TabRecords(__instance);
            if (tabs == null) return;
            measureTabs.Clear();
            foreach (TabRecord tab in tabs) measureTabs.Add(tab);
            Rect tabRect = rightOutRect;
            tabRect.xMax = maxTabX;
            // Outside full screen the window could grow to the full-screen height, which is as tall as it ever gets.
            float growth = ResearchOrganizedMod.settings.fullScreenResearch ? 0f : UI.screenHeight - 35 - __instance.windowRect.height;
            measuredTreeHeight = rightOutRect.height + growth - TabDrawer.GetOverflowTabHeight(tabRect, measureTabs, 100f, 200f) - TreeViewPadding;
            var settings = ResearchOrganizedMod.settings;
            if (Mathf.Abs(measuredTreeHeight - settings.fullScreenTreeHeight) > 0.5f)
            {
                settings.fullScreenTreeHeight = measuredTreeHeight;
                settings.Write();
            }
        }
    }
}
