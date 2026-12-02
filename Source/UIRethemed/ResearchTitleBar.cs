using System;
using ResearchOrganized;
using RimWorld;
using UIRethemed.Core;
using UnityEngine;
using Verse;

namespace ResearchOrganizedUIRethemed
{
    [StaticConstructorOnStartup]
    public static class ResearchTitleBar
    {
        private static readonly Action Close = () => Find.MainTabsRoot.EscapeCurrentTab();
        private static Mod mod;
        private static Texture2D titleIcon;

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
                mod = LoadedModManager.GetMod<ResearchOrganizedMod>();
            }

            CoreWidgets.TitleBar(rect, titleIcon, MainButtonDefOf.Research.LabelCap, ThemeMotion.On ? age : float.MaxValue, Close, mod);
        }
    }
}
