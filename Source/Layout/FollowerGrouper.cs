using System;
using System.Collections.Generic;

namespace ResearchOrganized.Layout
{
    /// <summary>Moves a card that splits a hub's stack of follow-ups to just outside the stack. Columns never change, and a move that adds a crossing or splits another stack is not made.</summary>
    public static class FollowerGrouper
    {
        public static void Group(LayoutGraph graph, LayoutOptions options, bool[] isAnchor, int[] column, int[] row)
        {
            var hubs = new List<int>();
            for (int node = 0; node < graph.NodeCount; node++) if (isAnchor[node]) hubs.Add(node);
            hubs.Sort(delegate (int a, int b) { return column[a] != column[b] ? column[a].CompareTo(column[b]) : row[a].CompareTo(row[b]); });

            foreach (int hub in hubs)
            {
                var intruders = Intruders(graph, hub, column, row);
                if (intruders.Count == 0) continue;

                int splits = CountSplits(graph, hubs, column, row);
                int crossings = CrossingCounter.Count(graph, column, row, options.xStep, options.yStep);
                int[] best = null;
                int bestSplits = splits, bestCrossings = crossings;
                long bestSpan = long.MaxValue;
                for (int above = 0; above <= intruders.Count; above++)
                {
                    foreach (bool shiftFans in new[] { false, true })
                    {
                        var candidate = Arrange(graph, options, isAnchor, column, row, hub, intruders, above, shiftFans);
                        int candidateSplits = CountSplits(graph, hubs, column, candidate);
                        if (candidateSplits >= splits) continue;
                        int candidateCrossings = CrossingCounter.Count(graph, column, candidate, options.xStep, options.yStep);
                        if (candidateCrossings > crossings) continue;
                        long span = VerticalSpan(graph, candidate);
                        bool better = best == null || (candidateSplits != bestSplits ? candidateSplits < bestSplits
                            : candidateCrossings != bestCrossings ? candidateCrossings < bestCrossings : span < bestSpan);
                        if (!better) continue;
                        best = candidate;
                        bestSplits = candidateSplits;
                        bestCrossings = candidateCrossings;
                        bestSpan = span;
                    }
                }
                if (best != null) Array.Copy(best, row, row.Length);
            }
        }

        /// <summary>The rows with <paramref name="above"/> of the intruders over the stack and the rest under it.</summary>
        private static int[] Arrange(LayoutGraph graph, LayoutOptions options, bool[] isAnchor, int[] column, int[] row,
            int hub, List<int> intruders, int above, bool shiftFans)
        {
            var result = (int[])row.Clone();
            var followers = Followers(graph, hub, column, row);
            var order = new List<int>(intruders.GetRange(0, above));
            order.AddRange(followers);
            order.AddRange(intruders.GetRange(above, intruders.Count - above));
            int next = row[followers[0]];
            foreach (int node in order) result[node] = next++;

            if (shiftFans)
            {
                foreach (int intruder in intruders)
                {
                    if (isAnchor[intruder]) ShiftFan(graph, options, column, result, intruder);
                }
            }
            CenterOnFollowers(graph, column, result, hub);
            return result;
        }

        /// <summary>Slides the columns after <paramref name="hub"/> up or down to center its followers on it, each as far as it has room, when they hold nothing but its descendants.</summary>
        private static void ShiftFan(LayoutGraph graph, LayoutOptions options, int[] column, int[] row, int hub)
        {
            var followers = Followers(graph, hub, column, row);
            if (followers.Count == 0) return;
            int shift = row[hub] - (row[followers[0]] + row[followers[followers.Count - 1]]) / 2;
            if (shift == 0) return;

            var descendants = Descendants(graph, hub);
            var byColumn = new SortedDictionary<int, List<int>>();
            for (int node = 0; node < graph.NodeCount; node++)
            {
                if (column[node] <= column[hub]) continue;
                if (!byColumn.TryGetValue(column[node], out var nodes)) byColumn[column[node]] = nodes = new List<int>();
                nodes.Add(node);
            }

            foreach (var nodes in byColumn.Values)
            {
                int top = int.MaxValue, bottom = int.MinValue;
                foreach (int node in nodes)
                {
                    if (!descendants.Contains(node)) return;
                    top = Math.Min(top, row[node]);
                    bottom = Math.Max(bottom, row[node]);
                }
                int room = options.maxNodesPerColumn > 0 ? options.maxNodesPerColumn - 1 - bottom : int.MaxValue;
                int move = shift > 0 ? Math.Min(shift, Math.Max(room, 0)) : Math.Max(shift, -top);
                foreach (int node in nodes) row[node] += move;
            }
        }

        private static void CenterOnFollowers(LayoutGraph graph, int[] column, int[] row, int hub)
        {
            var followers = Followers(graph, hub, column, row);
            int middle = (row[followers[0]] + row[followers[followers.Count - 1]]) / 2;
            for (int node = 0; node < graph.NodeCount; node++)
                if (node != hub && column[node] == column[hub] && row[node] == middle) return;
            row[hub] = middle;
        }

        /// <summary>The hub's direct follow-ups in the next column, top to bottom.</summary>
        private static List<int> Followers(LayoutGraph graph, int hub, int[] column, int[] row)
        {
            var followers = new List<int>();
            var children = graph.ChildrenOf(hub);
            for (int i = 0; i < children.Count; i++) if (column[children[i]] == column[hub] + 1) followers.Add(children[i]);
            followers.Sort(delegate (int a, int b) { return row[a].CompareTo(row[b]); });
            return followers;
        }

        /// <summary>Cards between the hub's follow-ups that are not follow-ups themselves, top to bottom.</summary>
        private static List<int> Intruders(LayoutGraph graph, int hub, int[] column, int[] row)
        {
            var intruders = new List<int>();
            var followers = Followers(graph, hub, column, row);
            if (followers.Count < 2) return intruders;
            int top = row[followers[0]], bottom = row[followers[followers.Count - 1]];
            for (int node = 0; node < graph.NodeCount; node++)
                if (column[node] == column[hub] + 1 && row[node] > top && row[node] < bottom && !followers.Contains(node)) intruders.Add(node);
            intruders.Sort(delegate (int a, int b) { return row[a].CompareTo(row[b]); });
            return intruders;
        }

        private static int CountSplits(LayoutGraph graph, List<int> hubs, int[] column, int[] row)
        {
            int splits = 0;
            foreach (int hub in hubs) splits += Intruders(graph, hub, column, row).Count;
            return splits;
        }

        private static long VerticalSpan(LayoutGraph graph, int[] row)
        {
            long span = 0;
            foreach (var edge in graph.AllEdges()) span += Math.Abs(row[edge.Parent] - row[edge.Child]);
            return span;
        }

        private static HashSet<int> Descendants(LayoutGraph graph, int node)
        {
            var seen = new HashSet<int>();
            var stack = new Stack<int>();
            stack.Push(node);
            while (stack.Count > 0)
            {
                var children = graph.ChildrenOf(stack.Pop());
                for (int i = 0; i < children.Count; i++) if (seen.Add(children[i])) stack.Push(children[i]);
            }
            return seen;
        }
    }
}
