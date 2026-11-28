using System;
using System.Collections.Generic;
using ResearchOrganized.Layout;

namespace ResearchOrganized.Tests
{
    /// <summary>
    /// Assertions over the layout core. No test framework on purpose: a plain console exe
    /// needs no package restore, so this runs anywhere the mod itself builds.
    /// Exit code 0 means everything passed.
    /// </summary>
    internal static class Program
    {
        private static int failures;
        private static int checks;
        private static int tests;

        private static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "dump") return Dump.Run(args);
            if (args.Length > 0 && args[0] == "replay") return Replay.Run(args);
            return RunTests();
        }

        private static int RunTests()
        {
            Run("empty graph is handled", EmptyGraph);
            Run("chain lands in consecutive columns", ChainLayering);
            Run("every follower is right of its parent", ChildAlwaysRightOfParent);
            Run("column height cap is respected", ColumnHeightCap);
            Run("cycles are broken and reported", CyclesAreBroken);
            Run("cycle reversal is deterministic and acyclic", CycleReversalIsDeterministic);
            Run("long-edge crossings are counted", LongEdgeCrossingsAreCounted);
            Run("row optimizer removes a crossing", RowOptimizerRemovesCrossing);
            Run("a card slides into a free row level with its prerequisite", CardSlidesLevelWithPrerequisite);
            Run("a card stays put when its prerequisite's row is taken", CardKeepsRowWhenTargetTaken);
            Run("VFE Tribals Basics keeps Mining, Construction and Furniture level", BasicsMiningBranchStaysLevel);
            Run("tab override replaces an ignored built-in tab", TabOverrideReplacesIgnoredTab);
            Run("preserved tab keeps its membership", PreservedTabKeepsMembership);
            Run("anomaly routing has highest priority", AnomalyRoutingHasHighestPriority);
            Run("industrial routing selects the required tier", IndustrialRoutingSelectsRequiredTier);
            Run("combine all routes everything but Anomaly and Gravship to Main", CombineAllRouting);
            Run("layout is deterministic", Deterministic);
            Run("loose projects pack tightly", LooseNodesPackTightly);
            Run("siblings placed together land in consecutive rows", SiblingsLandConsecutively);
            Run("backward edges do not throw", BackwardEdgesDoNotThrow);
            Run("height never exceeds the cap", HeightNeverExceedsColumnCap);
            Run("scale benchmark", ScaleBenchmark);
            Run("VFE Tribals Basics fixture remains readable", VfeTribalsBasicsFixture);
            Run("real modlist Industrial fixture remains stable", RealModlistIndustrialFixture);
            Run("real modlist Spacer fixture remains stable", RealModlistSpacerFixture);

            Run("an anchor holds its own column", AnchorHoldsItsOwnColumn);
            Run("a major anchor with no prerequisite starts with the starters", StartersComeBeforeTheAnchor);
            Run("an anchor's own followers sit right after it", AnchorFollowersSitAdjacent);
            Run("an anchor centers on its followers", AnchorCentersOnFollowers);
            Run("a later, more specific anchor claims its own descendants", DeeperAnchorClaimsItsOwnBranch);
            Run("an oversized anchor batch is not exceeded", AnchorBatchRespectsHeightCap);
            Run("tech levels are laid out in order, left to right", EpochsAdvanceLeftToRight);
            Run("era buckets never overlap, even across backward edges", EraBucketsNeverOverlap);
            Run("an era bucket is laid out as its own tab would be", EraBucketMatchesStandaloneLayout);
            Run("a follow-up is raised to its prerequisite's era", FollowUpRaisedToPrerequisiteEra);
            Run("real modlist combined tab stays in era order", RealModlistCombinedFixture);
            Run("a capstone lands after everything else in its era", CapstoneLandsLast);
            Run("a capstone with no prerequisites still lands last", CapstoneWithNoPrerequisitesStillLandsLast);
            Run("a capstone sits on the vertical middle of its era", CapstoneSitsMidEra);

            Run("a major anchor is never batched with another anchor", MajorAnchorStandsAlone);
            Run("a major anchor with a placed prerequisite sits right after it", MajorAnchorFollowsItsPrerequisite);
            Run("an anchor in a shared column stays centered on its followers", SharedColumnAnchorStaysCentered);
            Run("an era finale lands after every other anchor in its era", FinaleLandsAfterOtherAnchors);
            Run("an anchor following a starter sits right after it", AnchorFollowsStarterPrerequisite);
            Run("a minor anchor with no prerequisites starts with the starters", RootMinorAnchorJoinsStarters);

            Console.WriteLine();
            Console.WriteLine(failures == 0
                ? string.Format("PASS - {0} checks across {1} tests", checks, tests)
                : string.Format("FAIL - {0} failed check(s) of {1}", failures, checks));
            return failures == 0 ? 0 : 1;
        }

        // ---- basics ---------------------------------------------------------------

        private static void EmptyGraph()
        {
            var result = TabLayout.Compute(new LayoutGraph(0), new LayoutOptions());
            IsTrue(result.X.Length == 0, "no coordinates produced");
        }

        private static void ChainLayering()
        {
            var graph = new LayoutGraph(3);
            graph.AddEdge(0, 1);
            graph.AddEdge(1, 2);

            var result = TabLayout.Compute(graph, new LayoutOptions());
            AreEqual(0, result.Layer[0], "first project column");
            AreEqual(1, result.Layer[1], "second project column");
            AreEqual(2, result.Layer[2], "third project column");
        }

        private static void ChildAlwaysRightOfParent()
        {
            var graph = RandomDag(60, 120, seed: 12345);
            var result = TabLayout.Compute(graph, new LayoutOptions { maxNodesPerColumn = 10 });

            foreach (var edge in graph.AllEdges())
            {
                if (result.Layer[edge.Child] <= result.Layer[edge.Parent])
                {
                    IsTrue(false, "edge " + edge + " does not advance a column");
                    return;
                }
            }
            IsTrue(true, "all 120 edges advance at least one column");
        }

        private static void ColumnHeightCap()
        {
            var graph = MakeFan(40);
            var options = new LayoutOptions { maxNodesPerColumn = 6 };
            var result = TabLayout.Compute(graph, options);

            var counts = new Dictionary<int, int>();
            for (int node = 0; node < graph.NodeCount; node++)
            {
                int layer = result.Layer[node];
                counts[layer] = counts.ContainsKey(layer) ? counts[layer] + 1 : 1;
            }

            foreach (var pair in counts)
            {
                if (pair.Value > 6)
                {
                    IsTrue(false, string.Format("column {0} holds {1} cards, cap was 6", pair.Key, pair.Value));
                    return;
                }
            }
            IsTrue(true, "no column exceeded the cap");
        }

        private static void CyclesAreBroken()
        {
            var graph = new LayoutGraph(3);
            graph.AddEdge(0, 1);
            graph.AddEdge(1, 2);
            graph.AddEdge(2, 0);

            var result = TabLayout.Compute(graph, new LayoutOptions());
            IsTrue(result.ReversedEdges.Count >= 1, "at least one edge was reversed");
            AreEqual(3, result.NodesInCycles.Count, "every project on the cycle was reported");
            IsTrue(result.NodesInCycles.Contains(0) && result.NodesInCycles.Contains(1) && result.NodesInCycles.Contains(2),
                "the complete strongly connected component was reported");
        }

        private static void CycleReversalIsDeterministic()
        {
            int[,] edges = { { 0, 1 }, { 0, 2 }, { 1, 2 }, { 2, 3 }, { 3, 0 }, { 3, 1 } };
            var first = new LayoutGraph(4);
            var second = new LayoutGraph(4);
            for (int i = 0; i < edges.GetLength(0); i++) first.AddEdge(edges[i, 0], edges[i, 1]);
            for (int i = edges.GetLength(0) - 1; i >= 0; i--) second.AddEdge(edges[i, 0], edges[i, 1]);

            var rank = new[] { 3, 0, 2, 1 };
            CycleBreaker.Result firstResult = CycleBreaker.Break(first, rank);
            CycleBreaker.Result secondResult = CycleBreaker.Break(second, rank);

            AreEqual(ReversedEdgeSet(firstResult), ReversedEdgeSet(secondResult),
                "insertion order did not change the selected feedback edges");
            IsTrue(IsAcyclic(firstResult.Acyclic) && IsAcyclic(secondResult.Acyclic),
                "reversing the selected feedback edges produced a DAG");
        }

        private static string ReversedEdgeSet(CycleBreaker.Result result)
        {
            var names = new List<string>();
            foreach (LayoutGraph.Edge edge in result.ReversedEdges) names.Add(edge.ToString());
            names.Sort(StringComparer.Ordinal);
            return string.Join(",", names.ToArray());
        }

        private static bool IsAcyclic(LayoutGraph graph)
        {
            var indegree = new int[graph.NodeCount];
            var queue = new Queue<int>();
            for (int node = 0; node < graph.NodeCount; node++)
            {
                indegree[node] = graph.ParentsOf(node).Count;
                if (indegree[node] == 0) queue.Enqueue(node);
            }

            int visited = 0;
            while (queue.Count > 0)
            {
                int node = queue.Dequeue();
                visited++;
                foreach (int child in graph.ChildrenOf(node))
                    if (--indegree[child] == 0) queue.Enqueue(child);
            }
            return visited == graph.NodeCount;
        }

        private static void LongEdgeCrossingsAreCounted()
        {
            var graph = new LayoutGraph(4);
            graph.AddEdge(0, 1);
            graph.AddEdge(2, 3);
            var columns = new[] { 0, 2, 0, 2 };
            var rows = new[] { 0, 2, 2, 0 };

            AreEqual(1, CrossingCounter.Count(graph, columns, rows),
                "two long diagonal connectors crossing between columns");
        }

        private static void RowOptimizerRemovesCrossing()
        {
            var graph = new LayoutGraph(4);
            graph.AddEdge(0, 3);
            graph.AddEdge(1, 2);
            var columns = new[] { 0, 0, 1, 1 };
            var rows = new[] { 0, 1, 0, 1 };
            var options = new LayoutOptions();

            AreEqual(1, CrossingCounter.Count(graph, columns, rows), "crossing before optimization");
            RowOptimizer.Improve(graph, options, new bool[4], columns, rows);

            AreEqual(0, CrossingCounter.Count(graph, columns, rows), "crossing after optimization");
            AreEqual(0, columns[0], "source column remained fixed");
            AreEqual(1, columns[2], "destination column remained fixed");
        }

        private static void CardSlidesLevelWithPrerequisite()
        {
            // Irrigation (1) -> Fire suppression (2) -> follow-up (3); an anchor (0) holds Irrigation's old row.
            var graph = new LayoutGraph(4);
            graph.AddEdge(1, 2);
            graph.AddEdge(2, 3);
            var columns = new[] { 0, 0, 1, 2 };
            var rows = new[] { 0, 1, 0, 0 };

            RowOptimizer.Improve(graph, new LayoutOptions(), new[] { true, true, false, false }, columns, rows);

            AreEqual(1, rows[2], "card moved level with its prerequisite");
            AreEqual(1, rows[3], "level follower moved with it");
        }

        private static void CardKeepsRowWhenTargetTaken()
        {
            // The anchor (3) holds the row Fire suppression (2) would need.
            var graph = new LayoutGraph(4);
            graph.AddEdge(1, 2);
            var columns = new[] { 0, 0, 1, 1 };
            var rows = new[] { 0, 1, 0, 1 };

            RowOptimizer.Improve(graph, new LayoutOptions(), new[] { true, true, false, true }, columns, rows);

            AreEqual(0, rows[2], "card kept its row");
            AreEqual(1, rows[3], "anchor kept its row");
        }

        private static void BasicsMiningBranchStaysLevel()
        {
            LayoutGraph graph = RepresentativeFixtures.VfeTribalsBasics();
            int n = graph.NodeCount;
            // Cheapest first, then defName, as the mod ranks them.
            int[] order = { 1, 4, 6, 2, 0, 9, 5, 8, 10, 11, 7, 3, 12 };
            var tieRank = new int[n];
            for (int position = 0; position < n; position++) tieRank[order[position]] = position;
            var isAnchor = new bool[n];
            isAnchor[0] = true;
            var options = new LayoutOptions { maxNodesPerColumn = 10, tieRank = tieRank, isAnchor = isAnchor };

            LayoutResult result = TabLayout.Compute(graph, options);

            AreEqual(0, result.Crossings, "Basics has no crossings");
            IsTrue(Math.Abs(result.Y[5] - result.Y[6]) < 0.001f, "Construction is level with Mining");
            IsTrue(Math.Abs(result.Y[6] - result.Y[7]) < 0.001f, "Furniture is level with Construction");
        }

        private static void TabOverrideReplacesIgnoredTab()
        {
            string target = TabRoutingPolicy.Resolve(new TabRoutingPolicy.Request
            {
                CurrentTab = "TabAnimal",
                CurrentTabIgnored = true,
                OverrideTab = "VFET_Basics",
                DefaultTab = "TabAnimal"
            });
            AreEqual("VFET_Basics", target, "configured Animal override won over ignored TabAnimal");
        }

        private static void PreservedTabKeepsMembership()
        {
            string target = TabRoutingPolicy.Resolve(new TabRoutingPolicy.Request
            {
                CurrentTab = "ExternalAuthoredTab",
                CurrentTabPreserved = true,
                DefaultTab = "TabNeolithic"
            });
            AreEqual("ExternalAuthoredTab", target, "preserved external tab remained assigned");
        }

        private static void AnomalyRoutingHasHighestPriority()
        {
            string target = TabRoutingPolicy.Resolve(new TabRoutingPolicy.Request
            {
                CurrentTab = "ExternalAuthoredTab",
                AnomalyTab = "Anomaly",
                OverrideTab = "VFET_Basics",
                IsAnomaly = true,
                CurrentTabPreserved = true
            });
            AreEqual("Anomaly", target, "knowledge project remained on Anomaly");
        }

        private static void IndustrialRoutingSelectsRequiredTier()
        {
            var request = new TabRoutingPolicy.Request
            {
                CurrentTab = "Main",
                DefaultTab = "TabIndustrial",
                IndustrialTab = "TabIndustrial",
                HighIndustrialTab = "TabHighIndustrial",
                LateIndustrialTab = "TabLateIndustrial",
                IsIndustrial = true,
                RequiresHighTechBench = true,
                RequiresMultiAnalyzer = true
            };
            AreEqual("TabLateIndustrial", TabRoutingPolicy.Resolve(request),
                "multi-analyzer project selected Late Industrial");

            request.RequiresMultiAnalyzer = false;
            AreEqual("TabHighIndustrial", TabRoutingPolicy.Resolve(request),
                "hi-tech bench project selected High Industrial");

            request.CombineIndustrial = true;
            AreEqual("TabIndustrial", TabRoutingPolicy.Resolve(request),
                "combined setting selected main Industrial");
        }

        private static void CombineAllRouting()
        {
            var request = new TabRoutingPolicy.Request
            {
                CurrentTab = "VFET_Basics",
                CurrentTabPreserved = true,
                OverrideTab = "VFET_Basics",
                DefaultTab = "TabAnimal",
                MainTab = "Main",
                CombineAll = true
            };
            AreEqual("Main", TabRoutingPolicy.Resolve(request), "preserved tab and override yielded to Main");

            request.CurrentTab = "TabAnimal";
            request.CurrentTabPreserved = false;
            request.CurrentTabIgnored = true;
            AreEqual("Main", TabRoutingPolicy.Resolve(request), "ignored Primitive tab yielded to Main");

            request.CurrentTab = "Main";
            request.CurrentTabIgnored = false;
            request.IsIndustrial = true;
            request.IndustrialTab = "TabIndustrial";
            request.LateIndustrialTab = "TabLateIndustrial";
            request.RequiresMultiAnalyzer = true;
            AreEqual("Main", TabRoutingPolicy.Resolve(request), "industrial tiers yielded to Main");

            request.CurrentTab = "VGE_Gravtech";
            request.CurrentTabIgnored = true;
            request.CurrentTabExcludedFromCombine = true;
            AreEqual("VGE_Gravtech", TabRoutingPolicy.Resolve(request), "Gravship tab stayed separate");

            request.IsAnomaly = true;
            request.AnomalyTab = "Anomaly";
            AreEqual("Anomaly", TabRoutingPolicy.Resolve(request), "Anomaly stayed separate");

            request.IsAnomaly = false;
            request.CurrentTabExcludedFromCombine = false;
            request.MainTab = null;
            request.CurrentTab = "TabIndustrial";
            request.CurrentTabIgnored = false;
            AreEqual("VFET_Basics", TabRoutingPolicy.Resolve(request), "a missing Main tab fell back to normal routing");
        }

        private static void Deterministic()
        {
            var graph = RandomDag(45, 95, seed: 777);
            var first = TabLayout.Compute(graph, new LayoutOptions());
            var second = TabLayout.Compute(graph, new LayoutOptions());

            for (int node = 0; node < graph.NodeCount; node++)
            {
                if (first.X[node] != second.X[node] || first.Y[node] != second.Y[node])
                {
                    IsTrue(false, "project " + node + " moved between identical runs");
                    return;
                }
            }
            IsTrue(true, "two runs produced identical coordinates");
        }

        private static void LooseNodesPackTightly()
        {
            var graph = new LayoutGraph(80);
            var result = TabLayout.Compute(graph, new LayoutOptions { maxNodesPerColumn = 10 });

            int columns = 0;
            for (int i = 0; i < 80; i++) if (result.Layer[i] + 1 > columns) columns = result.Layer[i] + 1;

            Console.WriteLine(string.Format("         80 loose projects packed into {0} columns (ideal 8)", columns));
            IsTrue(columns <= 8, string.Format("used {0} columns for 80 projects at 10 per column", columns));
        }

        /// <summary>
        /// The greedy placer fills a column top-down from whatever row the parent it followed
        /// suggests. Two siblings placed back-to-back should not have a gap forced between
        /// them just because of iteration order.
        /// </summary>
        private static void SiblingsLandConsecutively()
        {
            var graph = new LayoutGraph(9);
            for (int i = 1; i <= 8; i++) graph.AddEdge(0, i);

            var options = new LayoutOptions { maxNodesPerColumn = 10 };
            var result = TabLayout.Compute(graph, options);

            var rows = new List<int>();
            for (int i = 1; i <= 8; i++) rows.Add(RowOf(result, i, options));
            rows.Sort();

            for (int i = 1; i < rows.Count; i++)
            {
                if (rows[i] - rows[i - 1] > 1)
                {
                    IsTrue(false, string.Format("gap between sibling rows {0} and {1}", rows[i - 1], rows[i]));
                    return;
                }
            }
            IsTrue(true, "eight siblings landed in eight consecutive rows");
        }

        private static void BackwardEdgesDoNotThrow()
        {
            var graph = new LayoutGraph(6);
            graph.AddEdge(0, 1);
            graph.AddEdge(1, 2);
            graph.AddEdge(2, 0);   // a cycle, the only way an edge can point backwards
            for (int i = 3; i < 6; i++) graph.AddEdge(0, i);

            var result = TabLayout.Compute(graph, new LayoutOptions { maxNodesPerColumn = 2 });
            IsTrue(result.Crossings >= 0, "laid out without throwing");
        }

        private static void HeightNeverExceedsColumnCap()
        {
            var cases = new[]
            {
                MakeFan(60),
                new LayoutGraph(120),
                MakeLadder(40),
                RandomDag(200, 500, seed: 31337)
            };

            var options = new LayoutOptions { maxNodesPerColumn = 10 };
            float cap = options.maxNodesPerColumn * options.yStep;

            for (int c = 0; c < cases.Length; c++)
            {
                var result = TabLayout.Compute(cases[c], options);

                float minY = float.MaxValue, maxY = float.MinValue;
                for (int i = 0; i < cases[c].NodeCount; i++)
                {
                    if (result.Y[i] < minY) minY = result.Y[i];
                    if (result.Y[i] > maxY) maxY = result.Y[i];
                }

                Console.WriteLine(string.Format("         case {0}: {1} projects -> {2:0.#} rows tall (cap {3})",
                    c, cases[c].NodeCount, (maxY - minY) / options.yStep, options.maxNodesPerColumn));

                IsTrue(maxY - minY <= cap + 0.001f, string.Format("case {0} exceeded the cap", c));
            }
        }

        private static void ScaleBenchmark()
        {
            var graph = RandomDag(400, 900, seed: 20260828);
            var options = new LayoutOptions { maxNodesPerColumn = 10 };

            var watch = System.Diagnostics.Stopwatch.StartNew();
            var result = TabLayout.Compute(graph, options);
            watch.Stop();

            Console.WriteLine(string.Format("         400 projects / 900 links: {0} -> {1} crossings in {2} ms",
                result.InitialCrossings, result.Crossings, watch.ElapsedMilliseconds));

            IsTrue(result.Crossings <= result.InitialCrossings, "row optimization did not increase crossings");
            IsTrue(watch.ElapsedMilliseconds < 10000, "large tab laid out in under 10 seconds");
        }

        private static void VfeTribalsBasicsFixture()
        {
            LayoutGraph graph = RepresentativeFixtures.VfeTribalsBasics();
            AreEqual(13, graph.NodeCount, "VFE Tribals Basics project count");
            VerifyRepresentativeFixture(graph, "VFE Tribals Basics", 2000);
        }

        private static void RealModlistIndustrialFixture()
        {
            int count;
            LayoutGraph graph = RepresentativeFixtures.LoadTechLevel("Industrial", out count);
            IsTrue(count >= 200, "active-modlist Industrial fixture retained its breadth");
            VerifyRepresentativeFixture(graph, "active-modlist Industrial", 10000);
        }

        private static void RealModlistSpacerFixture()
        {
            int count;
            LayoutGraph graph = RepresentativeFixtures.LoadTechLevel("Spacer", out count);
            IsTrue(count >= 50, "active-modlist Spacer fixture retained its breadth");
            VerifyRepresentativeFixture(graph, "active-modlist Spacer", 5000);
        }

        private static void VerifyRepresentativeFixture(LayoutGraph graph, string name, long maximumMilliseconds)
        {
            var options = new LayoutOptions { maxNodesPerColumn = 10, tieRank = Identity(graph.NodeCount) };
            var watch = System.Diagnostics.Stopwatch.StartNew();
            LayoutResult first = TabLayout.Compute(graph, options);
            watch.Stop();
            LayoutResult second = TabLayout.Compute(graph, options);

            bool dependenciesAdvance = true;
            foreach (LayoutGraph.Edge edge in graph.AllEdges())
                if (first.Layer[edge.Child] <= first.Layer[edge.Parent]) { dependenciesAdvance = false; break; }
            IsTrue(dependenciesAdvance, name + " keeps every child right of its parent");
            IsTrue(first.Crossings <= first.InitialCrossings, name + " optimization does not increase crossings");
            IsTrue(ArraysEqual(first.X, second.X) && ArraysEqual(first.Y, second.Y), name + " layout is deterministic");
            IsTrue(watch.ElapsedMilliseconds < maximumMilliseconds,
                string.Format("{0} completes in under {1} ms (was {2} ms)", name, maximumMilliseconds, watch.ElapsedMilliseconds));
            Console.WriteLine(string.Format("         {0}: {1} nodes, {2} -> {3} crossings in {4} ms",
                name, graph.NodeCount, first.InitialCrossings, first.Crossings, watch.ElapsedMilliseconds));
        }

        private static bool ArraysEqual(float[] first, float[] second)
        {
            if (first.Length != second.Length) return false;
            for (int i = 0; i < first.Length; i++) if (Math.Abs(first[i] - second[i]) > 0.0001f) return false;
            return true;
        }

        // ---- the anchor / epoch model -----------------------------------------------

        /// <summary>
        /// The case that motivated restoring this engine. A hub marked as an anchor must hold
        /// a column of its own instead of being placed inline with its siblings at the same
        /// depth - that is what let Electricity sit among a hundred other projects instead of
        /// getting its own column with its two dozen followers after it.
        /// </summary>
        private static void AnchorHoldsItsOwnColumn()
        {
            var graph = new LayoutGraph(30);
            for (int i = 1; i <= 24; i++) graph.AddEdge(0, i);
            graph.AddEdge(25, 26); // an unrelated small chain sharing node 0's depth

            var options = new LayoutOptions
            {
                maxNodesPerColumn = 10,
                epoch = new int[30],
                isAnchor = MarkAnchors(30, 0),
                anchorOrder = new int[30],
                tieRank = Identity(30)
            };

            var result = TabLayout.Compute(graph, options);

            for (int i = 1; i <= 24; i++)
            {
                if (result.Layer[i] == result.Layer[0])
                {
                    IsTrue(false, "a follower shares the anchor's own column");
                    return;
                }
            }
            IsTrue(true, "the anchor's column holds nothing but the anchor");
        }

        /// <summary>
        /// Drug production, Heavy bridges and Piano do not need Electricity and are cheaper -
        /// they should be placed ahead of it, not scattered behind its follower block.
        /// </summary>
        private static void StartersComeBeforeTheAnchor()
        {
            var graph = new LayoutGraph(10);
            for (int i = 5; i <= 9; i++) graph.AddEdge(0, i); // the anchor's followers
            // 1..4 are cheap, independent starters.

            var options = new LayoutOptions
            {
                maxNodesPerColumn = 10,
                epoch = new int[10],
                isAnchor = MarkAnchors(10, 0),
                isMajorAnchor = MarkAnchors(10, 0),
                anchorOrder = new int[10],
                tieRank = Identity(10)
            };

            var result = TabLayout.Compute(graph, options);

            AreEqual(result.Layer[1], result.Layer[0], "major anchor shares the starters' first column");
            for (int i = 5; i <= 9; i++) AreEqual(result.Layer[0] + 1, result.Layer[i], string.Format("follower {0} sits right after the anchor", i));
        }

        private static void AnchorFollowersSitAdjacent()
        {
            var graph = new LayoutGraph(30);
            for (int i = 1; i <= 24; i++) graph.AddEdge(0, i);

            var options = new LayoutOptions
            {
                maxNodesPerColumn = 10,
                epoch = new int[30],
                isAnchor = MarkAnchors(30, 0),
                anchorOrder = new int[30],
                tieRank = Identity(30)
            };

            var result = TabLayout.Compute(graph, options);

            int earliest = int.MaxValue;
            for (int i = 1; i <= 24; i++) if (result.Layer[i] < earliest) earliest = result.Layer[i];

            AreEqual(1, earliest - result.Layer[0], "followers start in the very next column after the anchor");
        }

        /// <summary>
        /// The anchor should read level with the middle of its own fan, not pinned to row
        /// zero regardless of where its followers land.
        /// </summary>
        private static void AnchorCentersOnFollowers()
        {
            var graph = new LayoutGraph(10);
            for (int i = 1; i <= 8; i++) graph.AddEdge(0, i);

            var options = new LayoutOptions
            {
                maxNodesPerColumn = 10,
                epoch = new int[10],
                isAnchor = MarkAnchors(10, 0),
                anchorOrder = new int[10],
                tieRank = Identity(10)
            };

            var result = TabLayout.Compute(graph, options);

            int minRow = int.MaxValue, maxRow = int.MinValue;
            for (int i = 1; i <= 8; i++)
            {
                int r = RowOf(result, i, options);
                if (r < minRow) minRow = r;
                if (r > maxRow) maxRow = r;
            }

            int anchorRow = RowOf(result, 0, options);
            Console.WriteLine(string.Format("         followers span rows {0}-{1}, anchor sits at row {2}", minRow, maxRow, anchorRow));
            IsTrue(anchorRow >= minRow && anchorRow <= maxRow, "the anchor sits within its own followers' span");
        }

        /// <summary>
        /// A project needing both a broad early anchor and a more specific later one (say,
        /// Electricity and Machining) should read as belonging to the closer, more specific
        /// hub - not get pulled back to sit under the earlier, broader one.
        /// </summary>
        private static void DeeperAnchorClaimsItsOwnBranch()
        {
            var graph = new LayoutGraph(12);
            for (int i = 1; i <= 6; i++) graph.AddEdge(0, i); // electricity's plain followers
            graph.AddEdge(0, 1);                              // machining also needs electricity (node 1)
            for (int i = 7; i <= 11; i++) graph.AddEdge(1, i); // machining's own followers

            var options = new LayoutOptions
            {
                maxNodesPerColumn = 20,
                epoch = new int[12],
                isAnchor = MarkAnchors(12, 0, 1),
                anchorOrder = new int[12] { 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, // node 0 before node 1
                tieRank = Identity(12)
            };

            var result = TabLayout.Compute(graph, options);

            int earliest = int.MaxValue;
            for (int i = 7; i <= 11; i++) if (result.Layer[i] < earliest) earliest = result.Layer[i];

            AreEqual(1, earliest - result.Layer[1], "machining's own followers sit right after machining, not after electricity");
        }

        private static void AnchorBatchRespectsHeightCap()
        {
            var graph = new LayoutGraph(40);
            for (int i = 1; i <= 30; i++) graph.AddEdge(0, i); // 30 followers, cap of 10

            var options = new LayoutOptions
            {
                maxNodesPerColumn = 10,
                epoch = new int[40],
                isAnchor = MarkAnchors(40, 0),
                anchorOrder = new int[40],
                tieRank = Identity(40)
            };

            var result = TabLayout.Compute(graph, options);

            var counts = new Dictionary<int, int>();
            for (int i = 0; i < 40; i++)
            {
                int layer = result.Layer[i];
                counts[layer] = counts.ContainsKey(layer) ? counts[layer] + 1 : 1;
            }

            foreach (var pair in counts)
            {
                IsTrue(pair.Value <= 10, string.Format("column {0} holds {1}, cap was 10", pair.Key, pair.Value));
            }
        }

        private static void EpochsAdvanceLeftToRight()
        {
            var graph = new LayoutGraph(6);
            // No edges between epochs - a combined tab mixing tech levels, as
            // "use a single main tab" produces.
            var options = new LayoutOptions
            {
                maxNodesPerColumn = 10,
                epoch = new[] { 0, 0, 1, 1, 2, 2 },
                isAnchor = new bool[6],
                anchorOrder = new int[6],
                tieRank = Identity(6)
            };

            var result = TabLayout.Compute(graph, options);

            IsTrue(result.Layer[2] > result.Layer[0] && result.Layer[3] > result.Layer[1],
                "the second tech level starts after the first");
            IsTrue(result.Layer[4] > result.Layer[2] && result.Layer[5] > result.Layer[3],
                "the third tech level starts after the second");
        }

        private static void EraBucketsNeverOverlap()
        {
            // Bucket 1 (Animal) is a wide chain; bucket 2 (Neolithic) has a project that an
            // Animal project depends on - a backward edge that must not pull Neolithic left.
            var graph = new LayoutGraph(9);
            for (int i = 0; i < 5; i++) graph.AddEdge(i, i + 1); // 0..5 Animal chain
            graph.AddEdge(6, 7);                                 // Neolithic
            graph.AddEdge(7, 2);                                 // Neolithic -> Animal
            var bucket = new[] { 1, 1, 1, 1, 1, 1, 2, 2, int.MaxValue };
            var options = new LayoutOptions
            {
                maxNodesPerColumn = 10,
                epoch = bucket,
                isAnchor = new bool[9],
                anchorOrder = new int[9],
                tieRank = Identity(9)
            };

            var result = TabLayout.ComputeBuckets(graph, options, bucket, 0.5f);

            int animalEnd = 0;
            for (int i = 0; i <= 5; i++) animalEnd = Math.Max(animalEnd, result.Layer[i]);
            AreEqual(5, animalEnd, "Animal chain kept its own columns");
            AreEqual(animalEnd + 1, Math.Min(result.Layer[6], result.Layer[7]), "Neolithic began in the next column");
            AreEqual(result.Layer[7] + 1, result.Layer[8], "undefined tech level went last");
            AreEqual(0, result.ReversedEdges.Count, "a cross-bucket edge was not treated as a cycle");
            for (int i = 0; i <= 5; i++)
                IsTrue(Math.Abs(result.X[i] - result.Layer[i] * options.xStep) < 0.0001f, "first bucket has no gap offset");
            for (int i = 6; i <= 7; i++)
                IsTrue(Math.Abs(result.X[i] - (result.Layer[i] + 0.5f) * options.xStep) < 0.0001f, "second bucket is offset by half a column");
            IsTrue(Math.Abs(result.X[8] - (result.Layer[8] + 1f) * options.xStep) < 0.0001f, "third bucket is offset by two half-column gaps");
        }

        private static void FollowUpRaisedToPrerequisiteEra()
        {
            const int none = int.MaxValue;
            // 0 Ultra hub -> 1 Spacer -> 2 Spacer; 3 Industrial -> 1.
            // 4 has no tech level and depends on 0; 5 Spacer depends on 4.
            // 6 <-> 7 is a cycle, Medieval and Industrial.
            var graph = new LayoutGraph(8);
            graph.AddEdge(0, 1);
            graph.AddEdge(1, 2);
            graph.AddEdge(3, 1);
            graph.AddEdge(0, 4);
            graph.AddEdge(4, 5);
            graph.AddEdge(6, 7);
            graph.AddEdge(7, 6);
            var era = new[] { 6, 5, 5, 4, none, 5, 3, 4 };

            var raised = EraPromotion.Raise(graph, era, none);

            AreEqual(6, raised[0], "the hub kept its own era");
            AreEqual(6, raised[1], "its Spacer follow-up rose to Ultra");
            AreEqual(6, raised[2], "the follow-up's own follow-up rose too");
            AreEqual(4, raised[3], "a prerequisite was never lowered or raised by its follow-up");
            AreEqual(none, raised[4], "a project with no tech level was not raised");
            AreEqual(5, raised[5], "a project with no tech level raised nothing");
            AreEqual(4, raised[6], "a cycle settled on its latest era");
            AreEqual(4, raised[7], "a cycle settled on its latest era");
            AreEqual(5, era[1], "the input was left untouched");
        }

        private static void RealModlistCombinedFixture()
        {
            int[] bucket;
            LayoutGraph graph = RepresentativeFixtures.LoadAll(out bucket);
            IsTrue(graph.NodeCount >= 600, "whole active-modlist dump loaded");

            int raisedCount = 0;
            var raised = EraPromotion.Raise(graph, bucket, int.MaxValue);
            for (int i = 0; i < bucket.Length; i++) if (raised[i] != bucket[i]) raisedCount++;
            bucket = raised;
            foreach (var edge in graph.AllEdges())
            {
                if (bucket[edge.Parent] == int.MaxValue || bucket[edge.Child] == int.MaxValue) continue;
                IsTrue(bucket[edge.Child] >= bucket[edge.Parent],
                    string.Format("edge {0} still runs back into an earlier era", edge));
            }
            Console.WriteLine(string.Format("         {0} projects raised to a prerequisite's era", raisedCount));
            var options = new LayoutOptions { maxNodesPerColumn = 10, epoch = bucket, tieRank = Identity(graph.NodeCount) };

            var watch = System.Diagnostics.Stopwatch.StartNew();
            var result = TabLayout.ComputeBuckets(graph, options, bucket, 1);
            watch.Stop();

            var firstColumn = new Dictionary<int, int>();
            var lastColumn = new Dictionary<int, int>();
            for (int i = 0; i < graph.NodeCount; i++)
            {
                int b = bucket[i];
                firstColumn[b] = firstColumn.ContainsKey(b) ? Math.Min(firstColumn[b], result.Layer[i]) : result.Layer[i];
                lastColumn[b] = lastColumn.ContainsKey(b) ? Math.Max(lastColumn[b], result.Layer[i]) : result.Layer[i];
            }
            var order = new List<int>(firstColumn.Keys);
            order.Sort();
            Console.WriteLine(string.Format("         combined tab: {0} nodes, {1} eras, {2} columns, {3} crossings in {4} ms",
                graph.NodeCount, order.Count, lastColumn[order[order.Count - 1]] + 1, result.Crossings, watch.ElapsedMilliseconds));

            for (int i = 1; i < order.Count; i++)
                AreEqual(lastColumn[order[i - 1]] + 1, firstColumn[order[i]],
                    string.Format("era {0} began in the column after era {1}", order[i], order[i - 1]));
            IsTrue(watch.ElapsedMilliseconds < 10000, "combined tab laid out in under 10 seconds");
        }

        private static void EraBucketMatchesStandaloneLayout()
        {
            var animal = RandomDag(30, 50, seed: 11);
            var neolithic = RandomDag(25, 40, seed: 12);
            int n = animal.NodeCount + neolithic.NodeCount;
            var combined = new LayoutGraph(n);
            foreach (var e in animal.AllEdges()) combined.AddEdge(e.Parent, e.Child);
            foreach (var e in neolithic.AllEdges()) combined.AddEdge(animal.NodeCount + e.Parent, animal.NodeCount + e.Child);
            combined.AddEdge(0, animal.NodeCount + 3); // a forward cross-era edge

            var bucket = new int[n];
            for (int i = animal.NodeCount; i < n; i++) bucket[i] = 1;

            var combinedResult = TabLayout.ComputeBuckets(combined, new LayoutOptions { tieRank = Identity(n) }, bucket, 1);
            var animalAlone = TabLayout.Compute(animal, new LayoutOptions { tieRank = Identity(animal.NodeCount) });
            var neolithicAlone = TabLayout.Compute(neolithic, new LayoutOptions { tieRank = Identity(neolithic.NodeCount) });

            int animalWidth = 0;
            for (int i = 0; i < animal.NodeCount; i++)
            {
                AreEqual(animalAlone.Layer[i], combinedResult.Layer[i], "Animal column matched standalone");
                IsTrue(animalAlone.Y[i] == combinedResult.Y[i], "Animal row matched standalone");
                animalWidth = Math.Max(animalWidth, animalAlone.Layer[i] + 1);
            }
            for (int i = 0; i < neolithic.NodeCount; i++)
            {
                AreEqual(neolithicAlone.Layer[i] + animalWidth, combinedResult.Layer[animal.NodeCount + i], "Neolithic column matched standalone, shifted");
                IsTrue(neolithicAlone.Y[i] == combinedResult.Y[animal.NodeCount + i], "Neolithic row matched standalone");
            }
        }

        /// <summary>
        /// An era's "advance to the next tech level" node (Node Research's Emergence nodes,
        /// for one) must read as the last thing in its era, even when it does carry real
        /// prerequisites into a hub's fan.
        /// </summary>
        private static void CapstoneLandsLast()
        {
            var graph = new LayoutGraph(11);
            for (int i = 1; i <= 8; i++) graph.AddEdge(0, i); // an anchor and its followers
            graph.AddEdge(0, 9);                              // the capstone also needs the anchor
            // 10 stands alone.

            var options = new LayoutOptions
            {
                maxNodesPerColumn = 10,
                epoch = new int[11],
                isAnchor = MarkAnchors(11, 0),
                anchorOrder = new int[11],
                tieRank = Identity(11),
                isCapstone = MarkAnchors(11, 9)
            };

            var result = TabLayout.Compute(graph, options);

            for (int i = 0; i < 11; i++)
            {
                if (i == 9) continue;
                IsTrue(result.Layer[9] > result.Layer[i], string.Format("capstone did not land after project {0}", i));
            }
        }

        private static void CapstoneWithNoPrerequisitesStillLandsLast()
        {
            var graph = new LayoutGraph(6);
            for (int i = 1; i <= 4; i++) graph.AddEdge(0, i);
            // node 5 is the capstone, with no edges at all - as Node Research creates one
            // before its own prerequisite-wiring pass runs.

            var options = new LayoutOptions
            {
                maxNodesPerColumn = 10,
                epoch = new int[6],
                isAnchor = MarkAnchors(6, 0),
                anchorOrder = new int[6],
                tieRank = Identity(6),
                isCapstone = MarkAnchors(6, 5)
            };

            var result = TabLayout.Compute(graph, options);

            for (int i = 0; i < 5; i++)
            {
                IsTrue(result.Layer[5] > result.Layer[i], string.Format("unlinked capstone did not land after project {0}", i));
            }
        }

        private static void CapstoneSitsMidEra()
        {
            const int count = 14, capstone = 13;
            var graph = new LayoutGraph(count);
            for (int i = 1; i <= 8; i++) graph.AddEdge(0, i);
            graph.AddEdge(8, 9);
            graph.AddEdge(9, 10);
            graph.AddEdge(10, 11);
            graph.AddEdge(11, 12);
            graph.AddEdge(12, capstone); // the capstone needs only the end of a chain on the bottom row
            var options = new LayoutOptions
            {
                maxNodesPerColumn = 10,
                epoch = new int[count],
                isAnchor = MarkAnchors(count, 0),
                anchorOrder = new int[count],
                tieRank = Identity(count),
                isCapstone = MarkAnchors(count, capstone)
            };

            var result = TabLayout.Compute(graph, options);

            int min = int.MaxValue, max = int.MinValue;
            for (int i = 0; i < count; i++)
            {
                if (i == capstone) continue;
                int r = (int)System.Math.Round(result.Y[i] / options.yStep);
                if (r < min) min = r;
                if (r > max) max = r;
            }
            int capstoneRow = (int)System.Math.Round(result.Y[capstone] / options.yStep);
            IsTrue(capstoneRow == (min + max) / 2, string.Format("capstone on row {0}, era spans rows {1}-{2}", capstoneRow, min, max));
        }

        // ---- major and minor anchors------------------------------------------------

        /// <summary>Two ready root anchors with small fans: as minors they are batched together, but a major one is placed in a batch of its own.</summary>
        private static void MajorAnchorStandsAlone()
        {
            var graph = new LayoutGraph(8);
            for (int i = 1; i <= 3; i++) graph.AddEdge(0, i); // minor anchor 0
            for (int i = 5; i <= 7; i++) graph.AddEdge(4, i); // anchor 4

            var options = AnchorOptions(8, new[] { 0, 4 }, new int[0]);
            TraceNames(options);
            TabLayout.Compute(graph, options);
            IsTrue(options.trace.Exists(line => line.StartsWith("batch [n0, n4]")), "as minors, the two anchors are batched together");

            options = AnchorOptions(8, new[] { 0, 4 }, new[] { 4 });
            TraceNames(options);
            var result = TabLayout.Compute(graph, options);
            IsTrue(options.trace.Exists(line => line.StartsWith("batch [n4]")), "the major anchor is batched alone");
            AreEqual(result.Layer[0], result.Layer[4], "the major anchor starts in the era's first column too");
        }

        private static void TraceNames(LayoutOptions options)
        {
            options.trace = new List<string>();
            options.nodeNames = new string[options.epoch.Length];
            for (int i = 0; i < options.nodeNames.Length; i++) options.nodeNames[i] = "n" + i;
        }

        /// <summary>A major anchor with a placed prerequisite sits right after it, without waiting for an unrelated chain to finish.</summary>
        private static void MajorAnchorFollowsItsPrerequisite()
        {
            var graph = new LayoutGraph(10);
            for (int i = 1; i <= 3; i++) graph.AddEdge(0, i); // minor anchor 0
            graph.AddEdge(3, 4); graph.AddEdge(4, 5);         // a chain running two columns further
            graph.AddEdge(1, 6);                              // major anchor 6 follows 0's first child
            for (int i = 7; i <= 9; i++) graph.AddEdge(6, i);

            var options = AnchorOptions(10, new[] { 0, 6 }, new[] { 6 });
            var result = TabLayout.Compute(graph, options);
            AreEqual(result.Layer[1] + 1, result.Layer[6], "major anchor sits right after its prerequisite");
            IsTrue(result.Layer[6] < result.Layer[5], "major anchor does not wait for the unrelated chain");
        }

        /// <summary>
        /// An anchor whose centered row is taken in the column after its prerequisite moves right
        /// instead of sitting off-center beside its followers (the Multi-analyzer case).
        /// </summary>
        private static void SharedColumnAnchorStaysCentered()
        {
            var graph = new LayoutGraph(22);
            for (int i = 1; i <= 9; i++) graph.AddEdge(0, i);       // anchor 0 fills the next column
            for (int i = 2; i <= 7; i++) graph.AddEdge(i, i + 8);   // its followers' own followers, nodes 10-15
            graph.AddEdge(1, 16);                                   // anchor 16 follows node 1
            for (int i = 17; i <= 21; i++) graph.AddEdge(16, i);

            var options = AnchorOptions(22, new[] { 0, 16 }, new int[0]);
            var result = TabLayout.Compute(graph, options);

            int minRow = int.MaxValue, maxRow = int.MinValue;
            for (int i = 17; i <= 21; i++)
            {
                int r = RowOf(result, i, options);
                if (r < minRow) minRow = r;
                if (r > maxRow) maxRow = r;
            }
            Console.WriteLine(string.Format("         followers span rows {0}-{1}, anchor sits at row {2}", minRow, maxRow, RowOf(result, 16, options)));
            AreEqual((minRow + maxRow) / 2, RowOf(result, 16, options), "anchor sits on its followers' center row");
        }

        /// <summary>
        /// An era finale (Starflight basics) is placed after every other anchor in its era, even
        /// one ordered and ready before them, with only its own descendants behind it.
        /// </summary>
        private static void FinaleLandsAfterOtherAnchors()
        {
            var graph = new LayoutGraph(14);
            for (int i = 1; i <= 3; i++) graph.AddEdge(0, i);  // finale 0
            graph.AddEdge(3, 12);                              // a descendant of the finale
            graph.AddEdge(2, 13); graph.AddEdge(6, 13);        // needs both the finale and anchor 4
            for (int i = 5; i <= 7; i++) graph.AddEdge(4, i);  // minor anchor 4
            graph.AddEdge(5, 8);                               // minor anchor 8 follows 4's first child
            for (int i = 9; i <= 11; i++) graph.AddEdge(8, i);

            var options = AnchorOptions(14, new[] { 0, 4, 8 }, new[] { 0 });
            options.isFinale = MarkAnchors(14, 0);
            var result = TabLayout.Compute(graph, options);

            AssertAloneInColumn(result, 0, "finale");
            for (int i = 4; i <= 11; i++)
                IsTrue(result.Layer[0] > result.Layer[i], string.Format("finale comes after project {0}", i));
            foreach (int i in new[] { 1, 2, 3, 12, 13 })
                IsTrue(result.Layer[i] > result.Layer[0], string.Format("finale's descendant {0} comes after it", i));
        }

        /// <summary>
        /// An anchor whose prerequisite is a starter sits right after that starter, inside the
        /// starter columns, rather than after every starter (the Standard mechtech case).
        /// </summary>
        private static void AnchorFollowsStarterPrerequisite()
        {
            var graph = new LayoutGraph(12);
            graph.AddEdge(0, 1); graph.AddEdge(1, 2); graph.AddEdge(2, 3); // a starter chain four columns long
            graph.AddEdge(4, 5);                                         // anchor 5 follows starter 4
            for (int i = 6; i <= 9; i++) graph.AddEdge(5, i);
            // 10 and 11 are loose starters.

            var options = AnchorOptions(12, new[] { 5 }, new int[0]);
            var result = TabLayout.Compute(graph, options);

            AreEqual(result.Layer[4] + 1, result.Layer[5], "anchor sits right after its starter prerequisite");
            IsTrue(result.Layer[5] < result.Layer[3], "anchor sits inside the starter columns");
        }

        /// <summary>
        /// A minor anchor with no prerequisites starts with the starters in the era's first column,
        /// not after all of them (the Smithing case).
        /// </summary>
        private static void RootMinorAnchorJoinsStarters()
        {
            var graph = new LayoutGraph(10);
            graph.AddEdge(0, 1); graph.AddEdge(1, 2); graph.AddEdge(2, 3); // a starter chain four columns long
            for (int i = 5; i <= 8; i++) graph.AddEdge(4, i);             // minor anchor 4, no prerequisites
            // 9 is a loose starter.

            var options = AnchorOptions(10, new[] { 4 }, new int[0]);
            var result = TabLayout.Compute(graph, options);

            AreEqual(0, result.Layer[4], "root minor anchor sits in the era's first column");
            for (int i = 5; i <= 8; i++) AreEqual(1, result.Layer[i], string.Format("follower {0} sits right after it", i));
        }

        private static LayoutOptions AnchorOptions(int count, int[] anchors, int[] majors)
        {
            var anchorOrder = new int[count];
            for (int i = 0; i < anchors.Length; i++) anchorOrder[anchors[i]] = i;
            return new LayoutOptions
            {
                maxNodesPerColumn = 10,
                epoch = new int[count],
                isAnchor = MarkAnchors(count, anchors),
                isMajorAnchor = MarkAnchors(count, majors),
                anchorOrder = anchorOrder,
                tieRank = Identity(count)
            };
        }

        private static void AssertAloneInColumn(LayoutResult result, int node, string name)
        {
            for (int i = 0; i < result.Layer.Length; i++)
            {
                if (i != node && result.Layer[i] == result.Layer[node])
                {
                    IsTrue(false, string.Format("{0} shares its column with project {1}", name, i));
                    return;
                }
            }
            IsTrue(true, name + " is alone in its column");
        }

        // ---- helpers --------------------------------------------------------------

        private static int RowOf(LayoutResult result, int node, LayoutOptions options)
        {
            return (int)Math.Round(result.Y[node] / options.yStep);
        }

        private static bool[] MarkAnchors(int count, params int[] anchors)
        {
            var flags = new bool[count];
            foreach (int a in anchors) flags[a] = true;
            return flags;
        }

        private static int[] Identity(int count)
        {
            var rank = new int[count];
            for (int i = 0; i < count; i++) rank[i] = i;
            return rank;
        }

        private static LayoutGraph MakeFan(int children)
        {
            var graph = new LayoutGraph(children + 1);
            for (int i = 1; i <= children; i++) graph.AddEdge(0, i);
            return graph;
        }

        private static LayoutGraph MakeLadder(int rungs)
        {
            var graph = new LayoutGraph(rungs * 2);
            for (int i = 0; i + 1 < rungs; i++) graph.AddEdge(i, i + 1);
            for (int i = 0; i < rungs; i++) graph.AddEdge(i, rungs + i);
            return graph;
        }

        private static LayoutGraph RandomDag(int nodes, int edges, int seed)
        {
            var random = new Random(seed);
            var graph = new LayoutGraph(nodes);

            int attempts = 0;
            while (graph.EdgeCount < edges && attempts++ < edges * 40)
            {
                int a = random.Next(nodes);
                int b = random.Next(nodes);
                if (a == b) continue;
                graph.AddEdge(Math.Min(a, b), Math.Max(a, b));
            }
            return graph;
        }

        private static void Run(string name, Action test)
        {
            tests++;
            try
            {
                int before = failures;
                test();
                Console.WriteLine((failures == before ? "  ok   " : "  FAIL ") + name);
            }
            catch (Exception ex)
            {
                failures++;
                Console.WriteLine("  FAIL " + name + " - threw " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        private static void IsTrue(bool condition, string message)
        {
            checks++;
            if (!condition)
            {
                failures++;
                Console.WriteLine("         assertion failed: " + message);
            }
        }

        private static void AreEqual(int expected, int actual, string message)
        {
            checks++;
            if (expected != actual)
            {
                failures++;
                Console.WriteLine(string.Format("         {0}: expected {1}, got {2}", message, expected, actual));
            }
        }

        private static void AreEqual(string expected, string actual, string message)
        {
            checks++;
            if (!string.Equals(expected, actual, StringComparison.Ordinal))
            {
                failures++;
                Console.WriteLine(string.Format("         {0}: expected {1}, got {2}", message, expected, actual));
            }
        }
    }
}
