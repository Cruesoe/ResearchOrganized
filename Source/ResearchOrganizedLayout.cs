using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using ResearchOrganized.Layout;
using Verse;

namespace ResearchOrganized
{
    public static class ResearchOrganizedLayout
    {
        /// <summary>Node Research's per-era "advance to the next era" node, matched by name so no reference to that mod is needed.</summary>
        private const string EraCapstonePrefix = "BRM_Emergence_";

        /// <summary>Ascension's era masteries carry this extension, matched by type name.</summary>
        private const string GatewayExtensionName = "Ascension.Eras.GatewayExtension";

        private static readonly Dictionary<ResearchProjectDef, bool> capstoneCache =
            new Dictionary<ResearchProjectDef, bool>();

        private const float EraGapColumns = 0.25f;

        /// <summary>Lowest drawn first; projects with no tech level go last, as on the Miscellaneous tab.</summary>
        public static int EraBucket(ResearchProjectDef def)
        {
            return def.techLevel == TechLevel.Undefined ? int.MaxValue : (int)def.techLevel;
        }

        /// <summary>Prerequisite edges between projects in <paramref name="tabNodes"/> only.</summary>
        private static LayoutGraph BuildGraph(List<ResearchProjectDef> tabNodes)
        {
            var indexOf = new Dictionary<ResearchProjectDef, int>(tabNodes.Count);
            for (int i = 0; i < tabNodes.Count; i++) indexOf[tabNodes[i]] = i;

            var graph = new LayoutGraph(tabNodes.Count);
            for (int i = 0; i < tabNodes.Count; i++)
            {
                foreach (var prereq in GetDirectPrereqs(tabNodes[i]))
                {
                    if (indexOf.TryGetValue(prereq, out int parentIndex))
                        graph.AddEdge(parentIndex, i, HasDrawnConnector(tabNodes[i], prereq));
                }
            }
            return graph;
        }

        /// <summary>ListProjects draws only <see cref="ResearchProjectDef.prerequisites"/>, so hidden prerequisites and virtual links have no line.</summary>
        private static bool HasDrawnConnector(ResearchProjectDef def, ResearchProjectDef prereq)
        {
            return def.prerequisites != null && def.prerequisites.Contains(prereq);
        }

        /// <summary>Projects placed last in their era, after every other hub, with only their own follow-ups behind them.</summary>
        private static readonly HashSet<string> EraFinales = new HashSet<string> { "ShipBasics" };

        public static bool IsEraFinale(ResearchProjectDef def)
        {
            return def?.defName != null && EraFinales.Contains(def.defName);
        }

        public static bool IsEraCapstone(ResearchProjectDef def)
        {
            if (def == null) return false;
            if (capstoneCache.TryGetValue(def, out bool cached)) return cached;

            bool isCapstone = (def.defName != null && def.defName.StartsWith(EraCapstonePrefix, System.StringComparison.Ordinal))
                || IsEraMastery(def);
            return capstoneCache[def] = isCapstone;
        }

        public static bool IsEraMastery(ResearchProjectDef def) => HasExtension(def, GatewayExtensionName, fullName: true);

        private static bool HasExtension(ResearchProjectDef def, string typeName, bool fullName)
        {
            List<DefModExtension> extensions = def.modExtensions;
            if (extensions == null) return false;
            for (int i = 0; i < extensions.Count; i++)
            {
                System.Type type = extensions[i]?.GetType();
                if (type != null && (fullName ? type.FullName : type.Name) == typeName) return true;
            }
            return false;
        }

        /// <summary>Node Research's ResearchFoundationExtension, matched by type name.</summary>
        private const string FoundationExtensionName = "ResearchFoundationExtension";

        private static readonly Dictionary<ResearchProjectDef, bool> foundationCache =
            new Dictionary<ResearchProjectDef, bool>();

        public static bool IsFoundationTech(ResearchProjectDef def)
        {
            if (def == null) return false;
            if (foundationCache.TryGetValue(def, out bool cached)) return cached;

            return foundationCache[def] = HasExtension(def, FoundationExtensionName, fullName: false);
        }

        private static readonly Dictionary<ResearchProjectDef, List<ResearchProjectDef>> cachedPrereqs =
            new Dictionary<ResearchProjectDef, List<ResearchProjectDef>>();

        /// <summary>Drawn with a red border.</summary>
        public static HashSet<ResearchProjectDef> cyclicNodes = new HashSet<ResearchProjectDef>();

        public static void ClearCaches()
        {
            cachedPrereqs.Clear();
            cyclicNodes.Clear();
            foundationCache.Clear();
            capstoneCache.Clear();
        }

        /// <summary>Only prerequisites between two projects on this tab become edges, and anchors are found per tab, so nothing on another tab shifts placement here.</summary>
        /// <param name="eraBuckets">Lays each tech level out as its own block, for the single tab "Combine All Tabs" produces.</param>
        /// <param name="ignoreEras">Places every project by its prerequisites alone, as if all shared one tech level.</param>
        public static void ApplyLayout(List<ResearchProjectDef> tabNodes, string tabName,
            HashSet<ResearchProjectDef> anchors, Dictionary<ResearchProjectDef, int> anchorOrder,
            HashSet<ResearchProjectDef> majorAnchors, bool eraBuckets = false, bool ignoreEras = false)
        {
            if (tabNodes == null || tabNodes.Count == 0) return;

            var graph = BuildGraph(tabNodes);

            var options = BuildOptions(tabName, tabNodes);
            options.epoch = new int[tabNodes.Count];
            options.isAnchor = new bool[tabNodes.Count];
            options.isMajorAnchor = new bool[tabNodes.Count];
            options.isFinale = new bool[tabNodes.Count];
            options.anchorOrder = new int[tabNodes.Count];
            options.isCapstone = new bool[tabNodes.Count];

            for (int i = 0; i < tabNodes.Count; i++)
            {
                options.epoch[i] = ignoreEras ? 0 : (int)tabNodes[i].techLevel;
                options.isAnchor[i] = anchors.Contains(tabNodes[i]);
                options.isMajorAnchor[i] = majorAnchors.Contains(tabNodes[i]);
                anchorOrder.TryGetValue(tabNodes[i], out options.anchorOrder[i]);
                options.isFinale[i] = IsEraFinale(tabNodes[i]);
                // A finale with no followers of its own simply goes last in its era; emergence nodes mark an era's end, so with eras ignored they are placed like any other project.
                options.isCapstone[i] = (!ignoreEras && IsEraCapstone(tabNodes[i])) || (options.isFinale[i] && !options.isAnchor[i]);
            }
            options.tieRank = BuildTieRank(tabNodes);

            bool writeLog = ResearchOrganizedMod.settings != null && ResearchOrganizedMod.settings.writeLayoutLog;
            if (writeLog)
            {
                options.trace = new List<string>();
                options.nodeNames = new string[tabNodes.Count];
                for (int i = 0; i < tabNodes.Count; i++) options.nodeNames[i] = tabNodes[i].defName;
            }

            LayoutResult result;
            if (eraBuckets)
            {
                var bucket = new int[tabNodes.Count];
                for (int i = 0; i < tabNodes.Count; i++) bucket[i] = EraBucket(tabNodes[i]);
                bool separateEras = ResearchOrganizedMod.settings != null && ResearchOrganizedMod.settings.separateEras;
                result = TabLayout.ComputeBuckets(graph, options, bucket, separateEras ? EraGapColumns : 0f);
            }
            else
            {
                result = TabLayout.Compute(graph, options);
            }

            for (int i = 0; i < tabNodes.Count; i++)
            {
                tabNodes[i].researchViewX = result.X[i];
                tabNodes[i].researchViewY = result.Y[i];
            }

            if (ResearchOrganizedMain.ExportingLayout)
            {
                ResearchOrganizedMain.RecordExportTab(tabName, tabNodes.Count, options.xStep, options.yStep, options.maxNodesPerColumn);
                for (int i = 0; i < tabNodes.Count; i++)
                    ResearchOrganizedMain.RecordExportPlacement(tabNodes[i], result.Layer[i], (int)Math.Round(result.Y[i] / options.yStep), HubKind(options, i));
            }

            ReportCycles(tabNodes, tabName, result);
            if (writeLog) WriteLayoutLog(tabNodes, tabName, options, result);
        }

        private static void WriteLayoutLog(List<ResearchProjectDef> tabNodes, string tabName, LayoutOptions options, LayoutResult result)
        {
            var settings = ResearchOrganizedMod.settings;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(string.Format("[Research: Organized] Layout log for tab '{0}' ({1} projects; minor {2}, major {3}, max {4} per column, combine all {5}, combine industrial {6})",
                tabName, tabNodes.Count, settings.minorAnchorChildThreshold, settings.majorAnchorChildThreshold, options.maxNodesPerColumn,
                settings.combineAllTabs, settings.combineIndustrial));
            foreach (string line in options.trace) sb.AppendLine(line);

            sb.AppendLine("-- final positions (column row | defName | label | tech level | hub | prerequisites | cost)");
            var order = new List<int>(tabNodes.Count);
            for (int i = 0; i < tabNodes.Count; i++) order.Add(i);
            order.Sort((a, b) => result.Layer[a] != result.Layer[b] ? result.Layer[a].CompareTo(result.Layer[b]) : result.Y[a].CompareTo(result.Y[b]));
            foreach (int i in order)
            {
                var def = tabNodes[i];
                string hub = HubKind(options, i) ?? "-";
                var prereqs = new List<string>();
                foreach (var pre in GetDirectPrereqs(def)) prereqs.Add(pre.defName + "(" + pre.techLevel + (HasDrawnConnector(def, pre) ? "" : ", hidden") + ")");
                sb.AppendLine(string.Format("{0,3} {1,2} | {2} | {3} | {4} | {5} | {6} | {7}",
                    result.Layer[i], (int)System.Math.Round(result.Y[i] / options.yStep), def.defName, def.label, def.techLevel, hub, string.Join(", ", prereqs.ToArray()), (int)def.baseCost));
            }
            Log.Message(sb.ToString());
        }

        private static string HubKind(LayoutOptions options, int i) =>
            options.isFinale[i] && options.isAnchor[i] ? "finale" : options.isMajorAnchor[i] ? "major" : options.isAnchor[i] ? "minor" : options.isCapstone[i] ? "capstone" : null;

        /// <summary>Cheapest first, then defName, so a run does not depend on def load order.</summary>
        private static int[] BuildTieRank(List<ResearchProjectDef> tabNodes)
        {
            var order = new List<int>(tabNodes.Count);
            for (int i = 0; i < tabNodes.Count; i++) order.Add(i);

            order.Sort(delegate (int a, int b)
            {
                int costCompare = tabNodes[a].baseCost.CompareTo(tabNodes[b].baseCost);
                if (costCompare != 0) return costCompare;
                return string.Compare(tabNodes[a].defName, tabNodes[b].defName, System.StringComparison.Ordinal);
            });

            var rank = new int[tabNodes.Count];
            for (int position = 0; position < order.Count; position++) rank[order[position]] = position;
            return rank;
        }

        // Vanilla CoordToPixelsX: pixels per unit of researchViewX.
        private const float PixelsPerX = 190f;

        private static LayoutOptions BuildOptions(string tabName, List<ResearchProjectDef> tabNodes)
        {
            var options = new LayoutOptions
            {
                xStep = ResearchOrganizedMain.GlobalXStep,
                yStep = ResearchOrganizedMain.GlobalYStep,
                maxNodesPerColumn = ResearchOrganizedMain.GlobalMaxNodesPerColumn
            };

            LayoutConfig perTab;
            if (tabName != null && ResearchOrganizedMain.TabLayouts.TryGetValue(tabName, out perTab))
            {
                options.xStep = perTab.xStep;
                options.yStep = perTab.yStep;
                options.maxNodesPerColumn = perTab.maxNodesPerColumn;
            }

            // Steps are set for vanilla's 140 x 50 card; columns widen by however much wider the cards are drawn, and rows follow their height.
            options.xStep += Math.Max(0f, CardMetrics.Width - CardMetrics.VanillaWidth) / PixelsPerX;
            options.yStep *= CardMetrics.RowStepFactor;

            // Full screen fits more projects into each column when its tree is taller.
            int fullScreenRows = ResearchOrganizedMain.FullScreenRows(options.yStep);
            if (options.maxNodesPerColumn > 0 && fullScreenRows > options.maxNodesPerColumn) options.maxNodesPerColumn = fullScreenRows;

            // Outside full screen no column is taller than the screen allows.
            int windowRows = ResearchOrganizedMain.WindowRows(options.yStep);
            if (windowRows > 0 && (options.maxNodesPerColumn <= 0 || options.maxNodesPerColumn > windowRows)) options.maxNodesPerColumn = windowRows;

            return options;
        }

        private static void ReportCycles(List<ResearchProjectDef> tabNodes, string tabName, LayoutResult result)
        {
            if (result.ReversedEdges.Count == 0) return;

            foreach (int index in result.NodesInCycles)
            {
                if (index >= 0 && index < tabNodes.Count) cyclicNodes.Add(tabNodes[index]);
            }

            var described = result.ReversedEdges
                .Select(e => tabNodes[e.Parent].defName + " -> " + tabNodes[e.Child].defName);

            Log.Warning($"[Research: Organized] Circular research dependencies on tab '{tabName}'. " +
                        $"Reversed for layout purposes: [{string.Join(", ", described)}]. " +
                        $"Affected projects are outlined in red. This usually means a mod conflict or malformed XML.");
        }

        /// <summary>Real, hidden and virtual prerequisites; virtual links are never added to the def.</summary>
        public static List<ResearchProjectDef> GetDirectPrereqs(ResearchProjectDef def)
        {
            List<ResearchProjectDef> cached;
            if (cachedPrereqs.TryGetValue(def, out cached)) return cached;

            var combined = new HashSet<ResearchProjectDef>(def.prerequisites ?? new List<ResearchProjectDef>());
            if (def.hiddenPrerequisites != null)
            {
                foreach (var prereq in def.hiddenPrerequisites) combined.Add(prereq);
            }

            List<ResearchProjectDef> virtualPrereqs;
            if (ResearchOrganizedMain.VirtualPrereqsCache.TryGetValue(def, out virtualPrereqs))
            {
                foreach (var prereq in virtualPrereqs) combined.Add(prereq);
            }

            combined.Remove(def);
            return cachedPrereqs[def] = combined.ToList();
        }
    }
}
