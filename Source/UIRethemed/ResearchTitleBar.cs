using System;
using ResearchOrganized;
using RimWorld;
using UIRethemed.Core;
using UnityEngine;
using Verse;

namespace ResearchOrganizedUIRethemed
{
    /// <summary>Gives the vanilla research window UI Rethemed - Core's title bar, with the settings and full screen buttons on it.</summary>
    [StaticConstructorOnStartup]
    public static class ResearchTitleBar
    {
        private static readonly Action Close = () => Find.MainTabsRoot.EscapeCurrentTab();
        private static Mod mod;
        private static Texture2D titleIcon, enterFullScreenIcon, exitFullScreenIcon;

        static ResearchTitleBar()
        {
            ResearchOrganizedMain.CoreTitleBarDrawer = Draw;
        }

        private static void Draw(Rect rect, float age)
        {
            // Textures load on first draw, on the main thread.
            if (titleIcon == null)
            {
                titleIcon = CoreWidgets.Icon("flask");
                enterFullScreenIcon = CoreWidgets.Icon("arrows-out");
                exitFullScreenIcon = CoreWidgets.Icon("arrows-in");
                mod = LoadedModManager.GetMod<ResearchOrganizedMod>();
            }

            Rect room = CoreWidgets.TitleBar(rect, titleIcon, MainButtonDefOf.Research.LabelCap, ThemeMotion.On ? age : float.MaxValue, Close, mod);
            if (room.width < 24f) return;
            bool fullScreen = ResearchOrganizedMod.settings.fullScreenResearch;
            var button = new Rect(room.xMax - 24f, Mathf.Round(rect.center.y - 12f), 24f, 24f);
            string tip = TranslationCache.Get(fullScreen ? "ResearchOrganized_ExitFullScreenTip" : "ResearchOrganized_EnterFullScreenTip");
            if (CoreWidgets.HeaderButton(button, fullScreen ? exitFullScreenIcon : enterFullScreenIcon, Theme.HighlightGray, tip, null, 14f))
                ResearchOrganizedMain.ToggleFullScreen();
        }
    }
}
