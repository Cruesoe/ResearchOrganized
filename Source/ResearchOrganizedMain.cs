using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace ResearchOrganized
{
    [StaticConstructorOnStartup]
    public static partial class ResearchOrganizedMain
    {
        public const string HarmonyId = "cruesoe.research.organized";
        private const string MultiAnalyzerDef = "MultiAnalyzer";
        private const string HiTechBenchDef = "HiTechResearchBench";
        private const string TabAnomalyDef = "Anomaly";
        private const string MainTabDef = "Main";
        private const string TabGravtechDef = "VGE_Gravtech";
        private const string GravtechExtensionName = "GravtechResearchExtension";

        public static List<string> IgnoredTabs = new List<string>();
        public static List<string> PreservedTabs = new List<string>();
        public static List<string> UncombinedTabs = new List<string>();
        public static List<string> GlobalTabOrder = new List<string>();
        public static Dictionary<ResearchProjectDef, List<ResearchProjectDef>> VirtualPrereqsCache = new Dictionary<ResearchProjectDef, List<ResearchProjectDef>>();
        public static Dictionary<string, LayoutConfig> TabLayouts = new Dictionary<string, LayoutConfig>();
        public static Dictionary<TechLevel, string> TechLevelTabOverrides = new Dictionary<TechLevel, string>();

        /// <summary>The combined tab the last layout pass built, read every frame by the line filter.</summary>
        private static ResearchTabDef activeCombinedTab;

        public static float GlobalXStep = 1f;
        public static float GlobalYStep = 0.63f;
        public static int GlobalMaxNodesPerColumn = 12;
        public static int GlobalWindowMaxNodesPerColumn = -1;

        static ResearchOrganizedMain()
        {
            RefreshColors();
            InitTabThemes();

            var harmony = new Harmony(HarmonyId);

            var listProjectsMethod = AccessTools.Method(typeof(MainTabWindow_Research), "ListProjects");
            if (listProjectsMethod != null)
            {
                harmony.Patch(listProjectsMethod, transpiler: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(ColorTranspiler)));
                harmony.Patch(listProjectsMethod, transpiler: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(CrossEraLineTranspiler)));
                harmony.Patch(listProjectsMethod, transpiler: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(CardHoverTranspiler)));
                harmony.Patch(listProjectsMethod, transpiler: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(CardSizeTranspiler)));
            }

            var viewSizeMethod = AccessTools.Method(typeof(MainTabWindow_Research), "ViewSize");
            if (viewSizeMethod != null)
            {
                harmony.Patch(viewSizeMethod, transpiler: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(CardSizeTranspiler)),
                    postfix: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(ViewSizePostfix)));
            }

            harmony.Patch(AccessTools.Method(typeof(ResearchProjectDef), nameof(ResearchProjectDef.GetTip)),
                postfix: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(AppendCardTip)));

            // Reruns the pass as each game starts, to catch research defs created in static constructors (Node Research's emergence nodes).
            var finalizeInitMethod = AccessTools.Method(typeof(Game), nameof(Game.FinalizeInit));
            if (finalizeInitMethod != null)
            {
                harmony.Patch(finalizeInitMethod, postfix: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(OnGameFinalizeInit)));
            }

            var researchTabRecordType = AccessTools.Inner(typeof(MainTabWindow_Research), "ResearchTabRecord");
            var tabTipMethod = researchTabRecordType != null ? AccessTools.Method(researchTabRecordType, "GetTip") : null;
            if (tabTipMethod != null)
            {
                harmony.Patch(tabTipMethod, postfix: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(AppendTabCounts)));
            }
            if (researchTabRecordType != null)
            {
                researchTabRecordDefField = AccessTools.Field(researchTabRecordType, "def");
                researchTabRecordCtor = AccessTools.Constructor(researchTabRecordType,
                    new[] { typeof(ResearchTabDef), typeof(string), typeof(Action), typeof(Func<bool>) });
            }

            researchWindowTabsField = AccessTools.Field(typeof(MainTabWindow_Research), "tabs");
            var doWindowContentsMethod = AccessTools.Method(typeof(MainTabWindow_Research), "DoWindowContents");
            if (doWindowContentsMethod != null && researchWindowTabsField != null && researchTabRecordDefField != null)
            {
                // Vanilla PostOpen refills the tab strip with every tab; empty ones are dropped again on the next draw.
                harmony.Patch(AccessTools.Method(typeof(MainTabWindow_Research), nameof(MainTabWindow_Research.PostOpen)),
                    postfix: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(OnResearchWindowOpened)));
                harmony.Patch(doWindowContentsMethod, prefix: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(RefreshTabStripIfDirty)));
                harmony.Patch(doWindowContentsMethod, prefix: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(UpdateTabLabelsWithCounts)));
            }

            // The left panel lists only what the selected project unlocks itself, and only the prerequisites the tree draws no line to.
            var prerequisitesMethod = AccessTools.Method(typeof(MainTabWindow_Research), "DrawResearchPrerequisites");
            if (prerequisitesMethod != null)
                harmony.Patch(prerequisitesMethod, prefix: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(DrawPrerequisitesNotInTree)));
            var contentSourceMethod = AccessTools.Method(typeof(MainTabWindow_Research), "DrawContentSource");
            if (contentSourceMethod != null)
                harmony.Patch(contentSourceMethod, prefix: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(SkipContentSourceOutsideDevMode)));
            var unlockListMethod = AccessTools.Method(typeof(MainTabWindow_Research), "DrawUnlockableHyperlinks");
            if (unlockListMethod != null)
                harmony.Patch(unlockListMethod, transpiler: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(OwnUnlocksTranspiler)));

            // Semi Random Research draws its own button in that corner from the same method; ours sits just left of it.
            var drawLeftRectMethod = AccessTools.Method(typeof(MainTabWindow_Research), "DrawLeftRect");
            if (drawLeftRectMethod != null)
            {
                harmony.Patch(drawLeftRectMethod, postfix: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(DrawSettingsButton)));
            }
            semiRandomResearchActive = SemiRandomResearchPatchTypes.Any(name => AccessTools.TypeByName(name) != null);
            if (semiRandomResearchActive) semiRandomResearchRestrictsReader = BuildSemiRandomResearchRestrictsReader();

            if (doWindowContentsMethod != null)
            {
                harmony.Patch(doWindowContentsMethod, prefix: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(ApplyFullScreenSize)));
                var drawRightRectMethod = AccessTools.Method(typeof(MainTabWindow_Research), "DrawRightRect");
                if (drawRightRectMethod != null)
                    harmony.Patch(drawRightRectMethod, prefix: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(MeasureTreeHeight)),
                        transpiler: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(TreeScrollTranspiler)));
                harmony.Patch(AccessTools.PropertyGetter(typeof(MainTabWindow_Research), nameof(MainTabWindow_Research.InitialSize)),
                    postfix: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(FullScreenInitialSize)));
            }

            if (doWindowContentsMethod != null)
            {
                harmony.Patch(doWindowContentsMethod,
                    prefix: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(BeginCoreTitleBar)) { priority = Priority.First },
                    finalizer: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(EndCoreTitleBar)));
                var drawProjectInfoMethod = AccessTools.Method(typeof(MainTabWindow_Research), "DrawProjectInfo");
                if (drawProjectInfoMethod != null)
                    harmony.Patch(drawProjectInfoMethod, transpiler: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(ActiveProjectBoxTranspiler)));
                var drawProjectProgressMethod = AccessTools.Method(typeof(MainTabWindow_Research), "DrawProjectProgress");
                if (drawProjectProgressMethod != null)
                    harmony.Patch(drawProjectProgressMethod, prefix: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(ActiveProjectProgressPrefix)));
                var marginGetter = AccessTools.PropertyGetter(typeof(Window), "Margin");
                if (marginGetter != null)
                    harmony.Patch(marginGetter, postfix: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(CoreWindowMarginPostfix)));
            }

            // Vanilla PreOpen arms a scroll to the current project on every open; keep the view where it was left instead.
            var preOpenMethod = AccessTools.Method(typeof(MainTabWindow_Research), nameof(MainTabWindow_Research.PreOpen));
            if (preOpenMethod != null && researchWindowScrollPositionerField != null)
            {
                harmony.Patch(preOpenMethod, postfix: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(KeepScrollOnReopen)));
            }

            var invalidateStats = new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(InvalidateTabStats));
            var statNames = new HashSet<string> { nameof(ResearchManager.FinishProject), nameof(ResearchManager.AddProgress), nameof(ResearchManager.ApplyKnowledge),
                nameof(ResearchManager.ResetAllProgress), nameof(ResearchManager.DebugSetAllProjectsFinished) };
            // Every overload: ApplyKnowledge has one per knowledge category and one per project.
            foreach (var method in AccessTools.GetDeclaredMethods(typeof(ResearchManager)).Where(m => statNames.Contains(m.Name)))
            {
                harmony.Patch(method, postfix: invalidateStats);
            }

            var drawStartButtonMethod = AccessTools.Method(typeof(MainTabWindow_Research), "DrawStartButton");
            if (drawStartButtonMethod != null)
                harmony.Patch(drawStartButtonMethod, prefix: new HarmonyMethod(typeof(Queue.QueueUi), nameof(Queue.QueueUi.StartButtonPrefix)),
                    transpiler: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(StartButtonTranspiler)));
            harmony.Patch(AccessTools.Method(typeof(ResearchManager), nameof(ResearchManager.SetCurrentProject)),
                postfix: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(QueueProjectStarted)));
            harmony.Patch(AccessTools.Method(typeof(ResearchManager), nameof(ResearchManager.FinishProject)),
                postfix: new HarmonyMethod(typeof(ResearchOrganizedMain), nameof(ProjectFinished)));
            harmony.Patch(AccessTools.Method(typeof(Verse.Profile.MemoryUtility), nameof(Verse.Profile.MemoryUtility.ClearAllMapsAndWorld)),
                postfix: new HarmonyMethod(typeof(Queue.ResearchQueue), nameof(Queue.ResearchQueue.ClearInstance)));

            UnavailableProjectFilter.Patch(harmony);

            OrganizeTabsAndLayout();
        }

        public static void QueueProjectStarted(ResearchProjectDef proj) => Queue.ResearchQueue.Active?.Notify_Started(proj);

        public static void ProjectFinished(ResearchProjectDef proj)
        {
            ClearProjectInfo();
            Queue.ResearchQueue.Active?.Notify_Finished(proj);
        }

        private static void OnGameFinalizeInit()
        {
            researchWindowOpenedThisGame = false;
            OrganizeTabsAndLayout();
        }

        /// <summary>Null when "Combine All Tabs" is off.</summary>
        private static ResearchTabDef CombinedTab =>
            ResearchOrganizedMod.settings.combineAllTabs ? DefDatabase<ResearchTabDef>.GetNamed(MainTabDef, false) : null;

        public static void OrganizeTabsAndLayout()
        {
            try
            {
                // Lets Node Research finish its own start-up before this pass routes anything.
                _ = NodeResearchCompat.Active;
                CaptureLayoutTreeHeight();
                ResetCaches();
                CardMetrics.Measure();
                Layout.CrossingCounter.CardWidth = CardMetrics.Width;
                Layout.CrossingCounter.CardCenterY = CardMetrics.CenterY;
                var tabInfoVisibility = SnapshotTabInfoVisibility();
                RestoreHiddenTabs();
                LoadConfigs();
                RaiseTechLevelsToPrerequisites();
                MapProjectsToTabs();
                NodeResearchCompat.RecordRouting();
                var activeTabs = new HashSet<ResearchTabDef>(DefDatabase<ResearchProjectDef>.AllDefs.Select(p => p.tab).Where(t => t != null));
                HideEmptyTabs(activeTabs);
                SortAndIndexTabs();
                RebuildTabInfoVisibility(tabInfoVisibility);

                var combinedTab = CombinedTab;
                activeCombinedTab = combinedTab;
                Dictionary<ResearchProjectDef, int> anchorOrder;
                var anchors = FindAnchors(combinedTab, out anchorOrder, out var majorAnchors);
                bool ignoreEras = ResearchOrganizedMod.settings.ignoreEras;

                foreach (var tab in activeTabs)
                {
                    if (IgnoredTabs.Contains(tab.defName)) continue;
                    var projects = DefDatabase<ResearchProjectDef>.AllDefs.Where(p => p.tab == tab).ToList();
                    if (projects.Count == 0) continue;

                    // A failure leaves only that tab at its authored layout.
                    try
                    {
                        ResearchOrganizedLayout.ApplyLayout(projects, tab.defName, anchors, anchorOrder, majorAnchors,
                            eraBuckets: tab == combinedTab && !ignoreEras, ignoreEras: tab == combinedTab && ignoreEras);
                    }
                    catch (Exception ex)
                    {
                        Log.Error($"[Research: Organized] Layout failed for tab '{tab.defName}', " +
                                  $"leaving it at its original coordinates. Other tabs are unaffected. {ex}");
                    }
                }

                // Copies researchViewX/Y into the private x/y the window draws from; its overlap nudge never triggers for this layout.
                ResearchProjectDef.GenerateNonOverlappingCoordinates();

                // Tells Node Research where its parked projects went, so its window re-collapses them.
                NodeResearchCompat.SyncTabs();

                // The research window keeps its own tab strip and current tab, which must follow; no-op outside a game.
                RefreshOpenResearchWindow();
                ExportLayoutPass();
            }
            catch (Exception ex) { Log.Error($"[Research: Organized] Master Organizer Error: {ex}"); }
        }

        private static void ResetCaches()
        {
            IgnoredTabs.Clear();
            PreservedTabs.Clear();
            UncombinedTabs.Clear();
            GlobalTabOrder.Clear();
            TabLayouts.Clear();
            TechLevelTabOverrides.Clear();
            reqMultiCache.Clear();
            reqHiTechCache.Clear();
            VirtualPrereqsCache.Clear();
            InvalidateTabStats();
            ClearCardCaches();
            ResearchOrganizedLayout.ClearCaches();
            ClearExport();
        }

        private static void LoadConfigs()
        {
            foreach (var config in DefDatabase<ResearchOrganizedConfig>.AllDefs)
            {
                if (config.ignoredTabs != null) IgnoredTabs.AddRange(config.ignoredTabs);
                if (config.preservedTabs != null) PreservedTabs.AddRange(config.preservedTabs);
                if (config.uncombinedTabs != null) UncombinedTabs.AddRange(config.uncombinedTabs);
                if (config.tabOrder != null) GlobalTabOrder.AddRange(config.tabOrder);
                if (config.tabThemes != null) foreach (var entry in config.tabThemes) if (!string.IsNullOrEmpty(entry.tabName)) TabToThemeMap[entry.tabName] = entry.techLevel;
                if (config.techLevelTabs != null)
                    foreach (var entry in config.techLevelTabs)
                        if (!string.IsNullOrEmpty(entry.tabName)) TechLevelTabOverrides[entry.techLevel] = entry.tabName;
                if (config.targetTabs != null && config.targetTabs.Count > 0)
                {
                    foreach (var tabName in config.targetTabs)
                    {
                        if (!TabLayouts.ContainsKey(tabName)) TabLayouts[tabName] = new LayoutConfig();
                        if (config.xStep > 0) TabLayouts[tabName].xStep = config.xStep;
                        if (config.yStep > 0) TabLayouts[tabName].yStep = config.yStep;
                        if (config.maxNodesPerColumn > 0) TabLayouts[tabName].maxNodesPerColumn = config.maxNodesPerColumn;
                    }
                }
                else
                {
                    if (config.xStep > 0) GlobalXStep = config.xStep;
                    if (config.yStep > 0) GlobalYStep = config.yStep;
                    if (config.maxNodesPerColumn > 0) GlobalMaxNodesPerColumn = config.maxNodesPerColumn;
                    if (config.windowMaxNodesPerColumn > 0) GlobalWindowMaxNodesPerColumn = config.windowMaxNodesPerColumn;
                }
                ProcessLinks(config.virtualLinks, true);
                ProcessLinks(config.visibleLinks, false);
            }

            // When an override replaces an ignored built-in tab, the empty built-in tab is removed.
            foreach (var pair in TechLevelTabOverrides)
                IgnoredTabs.Remove("Tab" + pair.Key);
        }

        private static void ProcessLinks(IEnumerable<ResearchLinkBase> links, bool isVirtual)
        {
            if (links == null) return;
            foreach (var link in links)
            {
                var parent = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(link.parent);
                if (parent == null) continue;
                var children = new List<string>();
                if (!string.IsNullOrEmpty(link.child)) children.Add(link.child);
                if (link.children != null) children.AddRange(link.children);
                foreach (var childName in children)
                {
                    var child = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(childName);
                    if (child == null) continue;
                    if (isVirtual)
                    {
                        if (!VirtualPrereqsCache.ContainsKey(child)) VirtualPrereqsCache[child] = new List<ResearchProjectDef>();
                        if (!VirtualPrereqsCache[child].Contains(parent)) VirtualPrereqsCache[child].Add(parent);
                    }
                    else
                    {
                        if (child.prerequisites == null) child.prerequisites = new List<ResearchProjectDef>();
                        if (!child.prerequisites.Contains(parent)) child.prerequisites.Add(parent);
                    }
                }
            }
        }
    }
}
