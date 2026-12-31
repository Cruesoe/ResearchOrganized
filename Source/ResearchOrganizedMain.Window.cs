using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ResearchOrganized
{
    public static partial class ResearchOrganizedMain
    {
        private static FieldInfo researchTabRecordDefField;
        private static ConstructorInfo researchTabRecordCtor;
        private static readonly FieldInfo researchWindowCurTabField = AccessTools.Field(typeof(MainTabWindow_Research), "curTabInt");
        private static readonly AccessTools.FieldRef<MainTabWindow_Research, ResearchProjectDef> researchWindowSelectedProjectRef = SelectedProjectRef();
        private static readonly MethodInfo researchWindowUpdateSelectedMethod = AccessTools.Method(typeof(MainTabWindow_Research), "UpdateSelectedProject");
        private static FieldInfo researchWindowTabsField;
        private static readonly FieldInfo researchWindowScrollPositionerField = AccessTools.Field(typeof(MainTabWindow_Research), "scrollPositioner");

        /// <summary>Whether the research window has opened in the current game; reset as each game finishes loading.</summary>
        private static bool researchWindowOpenedThisGame;

        /// <summary>The research window's tab strip list. Vanilla clears and refills the same list, so it is read once per window.</summary>
        private static System.Collections.IList researchWindowTabs;
        private static MainTabWindow_Research researchWindowTabsOwner;

        /// <summary>Each tab strip record's tab, read once per record; cleared whenever the strip is refilled.</summary>
        private static readonly Dictionary<object, ResearchTabDef> tabRecordDefs = new Dictionary<object, ResearchTabDef>();

        private static AccessTools.FieldRef<MainTabWindow_Research, ResearchProjectDef> SelectedProjectRef()
        {
            var field = AccessTools.Field(typeof(MainTabWindow_Research), "selectedProject");
            return field == null ? null : AccessTools.FieldRefAccess<MainTabWindow_Research, ResearchProjectDef>(field);
        }

        internal static ResearchProjectDef SelectedProject(MainTabWindow_Research window) =>
            researchWindowSelectedProjectRef == null || window == null ? null : researchWindowSelectedProjectRef(window);

        private static System.Collections.IList TabRecords(MainTabWindow_Research window)
        {
            if (researchWindowTabsField == null || window == null) return null;
            if (window != researchWindowTabsOwner)
            {
                researchWindowTabs = researchWindowTabsField.GetValue(window) as System.Collections.IList;
                researchWindowTabsOwner = window;
            }
            return researchWindowTabs;
        }

        private static ResearchTabDef TabRecordDef(object record)
        {
            if (record == null || researchTabRecordDefField == null) return null;
            if (!tabRecordDefs.TryGetValue(record, out var def)) tabRecordDefs[record] = def = researchTabRecordDefField.GetValue(record) as ResearchTabDef;
            return def;
        }

        // Semi Random Research's DrawLeftRect patch class: P-Fork Continued, then older versions.
        private static readonly string[] SemiRandomResearchPatchTypes =
        {
            "CM_Semi_Random_Research.Patch_MainTabWindow_Research_DrawLeftRect",
            "CM_Semi_Random_Research.MainTabWindow_Research_Patches"
        };
        private const float SemiRandomResearchButtonSize = 32f;
        private const float SettingsButtonSize = 24f;
        private const float SettingsButtonGap = 4f;
        private static readonly Color SettingsButtonColor = new Color(0.6f, 0.6f, 0.6f);
        private static readonly Texture2D SettingsGearTex = BuildGearTexture(64);

        /// <summary>Built in code, as vanilla has no plain gear to borrow; 4x4 supersampled.</summary>
        private static Texture2D BuildGearTexture(int size)
        {
            const int teeth = 8;
            const int samples = 4;
            const float toothRadius = 0.47f, bodyRadius = 0.34f, holeRadius = 0.14f, toothDuty = 0.5f, taper = 0.35f;

            bool Inside(float x, float y)
            {
                float dx = x - 0.5f, dy = y - 0.5f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                if (r < holeRadius || r > toothRadius) return false;
                if (r <= bodyRadius) return true;
                // Screen y grows downward, so -90 degrees is straight up; the 0.5 offset centers a tooth there.
                float turn = Mathf.Atan2(dy, dx) / (2f * Mathf.PI) * teeth + 0.5f;
                float fraction = turn - Mathf.Floor(turn);
                float halfWidth = toothDuty / 2f * (1f - taper * (r - bodyRadius) / (toothRadius - bodyRadius));
                return Mathf.Abs(fraction - 0.5f) <= halfWidth;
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
                    float alpha = hits / (float)(samples * samples);
                    texture.SetPixel(column, size - 1 - row, new Color(1f, 1f, 1f, alpha));
                }
            }
            texture.Apply();
            return texture;
        }
        private static bool semiRandomResearchActive;
        public static bool SemiRandomResearchActive => semiRandomResearchActive;

        // Reads Semi Random Research's "Prohibit normal project selection"; null when it can't be found.
        private static Func<bool> semiRandomResearchRestrictsReader;

        /// <summary>Semi Random Research is installed with "Prohibit normal project selection" on, or with a setting that can't be read.</summary>
        public static bool SemiRandomResearchRestricts => semiRandomResearchActive && (semiRandomResearchRestrictsReader == null || semiRandomResearchRestrictsReader());

        private static Func<bool> BuildSemiRandomResearchRestrictsReader()
        {
            FieldInfo settingsField = AccessTools.Field(AccessTools.TypeByName("CM_Semi_Random_Research.SemiRandomResearchMod"), "settings");
            FieldInfo featureField = settingsField == null ? null : AccessTools.Field(settingsField.FieldType, "featureEnabled");
            if (featureField == null || featureField.FieldType != typeof(bool)) return null;
            Expression settings = Expression.Field(null, settingsField);
            Expression body = Expression.Condition(Expression.Equal(settings, Expression.Constant(null, settingsField.FieldType)),
                Expression.Constant(true), Expression.Field(settings, featureField));
            return Expression.Lambda<Func<bool>>(body).Compile();
        }

        /// <summary>Disarms vanilla's scroll to the current project on every open but the first in each game.</summary>
        public static void KeepScrollOnReopen(MainTabWindow_Research __instance)
        {
            if (researchWindowOpenedThisGame)
                (researchWindowScrollPositionerField.GetValue(__instance) as ScrollPositioner)?.Arm(false);
            researchWindowOpenedThisGame = true;
        }

        public static void DrawSettingsButton(MainTabWindow_Research __instance, Rect leftOutRect)
        {
            if (researchWindowWidthStale)
            {
                researchWindowWidthStale = false;
                ApplyCurTab(__instance, __instance.CurTab);
            }
            // Core's title bar has these buttons instead.
            if (HasCoreTitleBar(__instance)) return;

            // A row left of Semi Random Research's button: the gear, then the full screen toggle.
            float right = leftOutRect.xMax;
            if (semiRandomResearchActive) right -= SemiRandomResearchButtonSize + SettingsButtonGap;
            float top = leftOutRect.yMin + (SemiRandomResearchButtonSize - SettingsButtonSize) / 2f;
            var gearRect = new Rect(right - SettingsButtonSize, top, SettingsButtonSize, SettingsButtonSize);
            var toggleRect = new Rect(gearRect.x - SettingsButtonGap - SettingsButtonSize, top, SettingsButtonSize, SettingsButtonSize);

            if (Widgets.ButtonImage(gearRect, SettingsGearTex, SettingsButtonColor, GenUI.MouseoverColor, true, TranslationCache.Get("ResearchOrganized_SettingsButtonTip")))
            {
                var mod = LoadedModManager.GetMod<ResearchOrganizedMod>();
                if (mod != null) Find.WindowStack.Add(new Dialog_ModSettings(mod));
                Event.current.Use();
            }

            bool fullScreen = ResearchOrganizedMod.settings.fullScreenResearch;
            string toggleTip = TranslationCache.Get(fullScreen ? "ResearchOrganized_ExitFullScreenTip" : "ResearchOrganized_EnterFullScreenTip");
            if (Widgets.ButtonImage(toggleRect, fullScreen ? ExitFullScreenTex : EnterFullScreenTex, SettingsButtonColor, GenUI.MouseoverColor, true, toggleTip))
            {
                ToggleFullScreen();
                Event.current.Use();
            }
        }

        /// <summary>Updates the research window's tab strip and view width after a re-layout, open or not; PostOpen isn't rerun as it also starts the window's sounds.</summary>
        public static void RefreshOpenResearchWindow()
        {
            try
            {
                // The window is one persistent instance; a hidden remembered tab's stale index would read past the tab-info flags on reopen.
                if (Current.Game == null) return;
                var window = MainButtonDefOf.Research?.TabWindow as MainTabWindow_Research
                             ?? Find.WindowStack?.WindowOfType<MainTabWindow_Research>();
                if (window == null || researchTabRecordCtor == null || researchWindowCurTabField == null) return;
                var tabs = TabRecords(window);
                if (tabs == null) return;

                BuildTabStrip(window, tabs, null);
                tabStripDirty = true;

                var target = window.CurTab;
                if (target == null || !DefDatabase<ResearchTabDef>.AllDefsListForReading.Contains(target))
                {
                    var selectedProject = SelectedProject(window);
                    target = selectedProject?.tab ?? DefDatabase<ResearchTabDef>.AllDefsListForReading.FirstOrDefault();
                }

                // The setter measures text through Unity's GUI, which crashes off the main thread; there, only the tab is stored.
                if (UnityData.IsInMainThread) ApplyCurTab(window, target);
                else
                {
                    researchWindowCurTabField.SetValue(window, target);
                    researchWindowWidthStale = true;
                }
            }
            catch (Exception ex) { Log.Error($"[Research: Organized] Research window refresh error: {ex.Message}"); }
        }

        private static bool researchWindowWidthStale;

        /// <summary>Set when the window's visible projects may have changed; the next draw rebuilds the tab strip.</summary>
        public static bool tabStripDirty = true;

        private static void BuildTabStrip(MainTabWindow_Research window, System.Collections.IList tabs, HashSet<ResearchTabDef> shown)
        {
            tabs.Clear();
            tabRecordDefs.Clear();
            foreach (var tabDef in DefDatabase<ResearchTabDef>.AllDefs)
            {
                if (shown != null && !shown.Contains(tabDef)) continue;
                var def = tabDef;
                Action clicked = () =>
                {
                    window.CurTab = def;
                    researchWindowUpdateSelectedMethod?.Invoke(window, new object[] { Find.ResearchManager });
                };
                Func<bool> selected = () => window.CurTab == def;
                tabs.Add(researchTabRecordCtor.Invoke(new object[] { def, (string)def.LabelCap, clicked, selected }));
            }
        }

        /// <summary>While a visibility filter is on, drops tabs with no visible project from the strip and moves off a dropped current tab.</summary>
        public static void RefreshTabStripIfDirty(MainTabWindow_Research __instance)
        {
            if (!tabStripDirty || researchTabRecordCtor == null) return;
            var tabs = TabRecords(__instance);
            if (tabs == null) return;
            // Reading the list may rebuild it, which marks the strip dirty again; clear the flag afterwards.
            var visible = __instance.VisibleResearchProjects;
            tabStripDirty = false;

            var settings = ResearchOrganizedMod.settings;
            HashSet<ResearchTabDef> shown = null;
            if (settings.hideUnavailableProjects || settings.hideFutureTechLevels)
            {
                shown = new HashSet<ResearchTabDef>(visible.Select(p => p.tab).Where(t => t != null));
                if (shown.Count == 0) shown = null;
            }
            BuildTabStrip(__instance, tabs, shown);

            if (shown == null || shown.Contains(__instance.CurTab))
            {
                // Vanilla sizes the scroll view only when the tab changes, so projects revealed since would sit past its edge.
                if (__instance.CurTab != null && researchWindowViewSizeMethod != null && researchWindowViewWidthField != null)
                    researchWindowViewWidthField.SetValue(__instance, ((Vector2)researchWindowViewSizeMethod.Invoke(__instance, new object[] { __instance.CurTab })).x);
                return;
            }
            var selectedTab = SelectedProject(__instance)?.tab;
            var target = selectedTab != null && shown.Contains(selectedTab)
                ? selectedTab
                : DefDatabase<ResearchTabDef>.AllDefsListForReading.First(shown.Contains);
            ApplyCurTab(__instance, target);
        }

        private static readonly MethodInfo researchWindowViewSizeMethod = AccessTools.Method(typeof(MainTabWindow_Research), "ViewSize");
        private static readonly FieldInfo researchWindowViewWidthField = AccessTools.Field(typeof(MainTabWindow_Research), "rightViewWidth");

        public static void MarkTabStripDirty() => tabStripDirty = true;

        /// <summary>Sets the tab through the setter; clearing the backing field first makes it recompute the view width.</summary>
        private static void ApplyCurTab(MainTabWindow_Research window, ResearchTabDef tab)
        {
            researchWindowCurTabField.SetValue(window, null);
            window.CurTab = tab;
        }


        /// <summary>Vanilla refills the tab strip with every tab, so it is rebuilt on the next draw.</summary>
        public static void OnResearchWindowOpened()
        {
            // A full screen layout left over from before full screen was turned off is undone, and the window resized, on the first draw.
            fullScreenApplied = ResearchOrganizedMod.settings.fullScreenResearch || layoutTreeHeight > 0f;
            researchWindowOpenedAt = Time.realtimeSinceStartup;
            ClearProjectInfo();
            ResetTreeDrag();
            tabRecordDefs.Clear();
            MarkTabStripDirty();
            InvalidateTabStats();
        }

        /// <summary>Strips a tab tooltip that is nothing but markup, then appends the tab's live project counts, and research point counts without Research: Unified.</summary>
        public static void AppendTabCounts(object __instance, ref string __result)
        {
            if (!__result.NullOrEmpty() && __result.StripTags().Trim().Length == 0) __result = "";

            if (!(TabRecordDef(__instance) is ResearchTabDef tabDef)) return;

            var stats = GetTabStats(tabDef);
            // Research: Unified hides research points
            string counts = ResearchLevels.HidesCosts
                ? "ResearchOrganized_TabCountsProjects".Translate(stats.completedProjects, stats.totalProjects)
                : "ResearchOrganized_TabCounts".Translate(stats.completedProjects, stats.totalProjects, stats.completedPoints.ToString("F0"), stats.totalPoints.ToString("F0"));
            __result = __result.NullOrEmpty() ? counts : __result + "\n\n" + counts;
        }

        /// <summary>Runs on every event the window draws.</summary>
        public static void UpdateTabLabelsWithCounts(MainTabWindow_Research __instance)
        {
            var tabRecords = TabRecords(__instance);
            if (tabRecords == null) return;

            bool showCounts = ResearchOrganizedMod.settings.showTabProjectCounts;
            for (int i = 0; i < tabRecords.Count; i++)
            {
                if (!(tabRecords[i] is TabRecord record) || !(TabRecordDef(record) is ResearchTabDef tabDef)) continue;
                string label = showCounts ? GetTabStats(tabDef).countLabel : tabDef.LabelCap.RawText;
                if (!ReferenceEquals(record.label, label)) record.label = label;
            }
        }

        private sealed class TabStats
        {
            public int completedProjects;
            public int totalProjects;
            public float completedPoints;
            public float totalPoints;
            public string countLabel;
        }

        private static readonly Dictionary<ResearchTabDef, TabStats> tabStats = new Dictionary<ResearchTabDef, TabStats>();
        private static bool tabStatsValid;

        public static void InvalidateTabStats() => tabStatsValid = false;

        private static TabStats GetTabStats(ResearchTabDef tabDef)
        {
            if (!tabStatsValid)
            {
                tabStats.Clear();
                foreach (var project in DefDatabase<ResearchProjectDef>.AllDefsListForReading)
                {
                    if (project.tab == null) continue;
                    if (!tabStats.TryGetValue(project.tab, out var entry)) tabStats[project.tab] = entry = new TabStats();
                    entry.totalProjects++;
                    entry.totalPoints += project.Cost;
                    if (project.IsFinished)
                    {
                        entry.completedProjects++;
                        entry.completedPoints += project.Cost;
                    }
                }
                tabStatsValid = true;
            }

            if (!tabStats.TryGetValue(tabDef, out var stats)) tabStats[tabDef] = stats = new TabStats();
            if (stats.countLabel == null) stats.countLabel = $"{tabDef.LabelCap} {stats.completedProjects}/{stats.totalProjects}";
            return stats;
        }
    }
}
