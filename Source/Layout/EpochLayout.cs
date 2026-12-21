using System;
using System.Collections.Generic;

namespace ResearchOrganized.Layout
{
    /// <summary>Places the cheap non-hub projects first, then the hubs one capacity-limited batch at a time, each batch's followers right after it with the hub centered on them. Needs an acyclic graph.</summary>
    public static class EpochLayout
    {
        public static void Compute(
            LayoutGraph graph,
            LayoutOptions options,
            int[] epoch,
            bool[] isAnchor,
            bool[] isMajorAnchor,
            bool[] isFinale,
            int[] anchorOrder,
            int[] tieRank,
            bool[] isCapstone,
            int[] column,
            int[] row)
        {
            int n = graph.NodeCount;
            int maxNodes = options.maxNodesPerColumn > 0 ? options.maxNodesPerColumn : int.MaxValue;

            var placed = new bool[n];
            var occupied = new HashSet<long>();
            var reserved = new HashSet<int>(); // columns held alone by an era finale
            int currentColumn = 0;

            var ancestorCache = new HashSet<int>[n];

            // An era finale is placed after every other anchor in its epoch and claims all of its own descendants.
            anchorOrder = (int[])anchorOrder.Clone();
            for (int node = 0; node < n; node++) if (isFinale[node] && isAnchor[node]) anchorOrder[node] = int.MaxValue;

            foreach (int epochValue in DistinctSorted(epoch))
            {
                // A capstone (an era's "advance to the next tech level" node, from mods like Node Research or Ascension) is placed once everything else in the era is down.
                var members = new List<int>();
                var capstones = new List<int>();
                for (int node = 0; node < n; node++)
                {
                    if (epoch[node] != epochValue) continue;
                    if (isCapstone[node]) capstones.Add(node); else members.Add(node);
                }

                var epochAnchors = new List<int>();
                foreach (int node in members) if (isAnchor[node]) epochAnchors.Add(node);
                epochAnchors.Sort(delegate (int a, int b) { return anchorOrder[a].CompareTo(anchorOrder[b]); });
                if (options.trace != null)
                {
                    var kinds = new List<string>();
                    foreach (int a in epochAnchors) kinds.Add(Name(options, a) + (isFinale[a] ? " (finale)" : isMajorAnchor[a] ? " (major)" : " (minor)"));
                    Trace(options, "-- epoch {0}: {1} projects; anchors in order: {2}", epochValue, members.Count, kinds.Count > 0 ? string.Join(", ", kinds.ToArray()) : "none");
                }

                // Projects that are neither anchors nor descendants of this epoch's anchors go first.
                // Leftmost column an anchor with a placed prerequisite may take: the epoch's first column.
                int anchorFloor = currentColumn;

                var starters = new List<int>();
                foreach (int node in members)
                {
                    if (isAnchor[node]) continue;
                    if (!DescendsFromAny(graph, node, epochAnchors, ancestorCache)) starters.Add(node);
                }

                if (starters.Count > 0)
                {
                    PlaceNodesDAG(starters, ref currentColumn, placed, column, row, occupied, reserved, graph, maxNodes, tieRank);
                    Trace(options, "starters: {0} projects in columns {1}-{2}", starters.Count, anchorFloor, currentColumn - 1);
                }

                var remainingAnchors = new List<int>();
                foreach (int a in epochAnchors) if (!placed[a]) remainingAnchors.Add(a);

                while (remainingAnchors.Count > 0)
                {
                    // A finale waits until it is the only anchor left.
                    var candidates = new List<int>();
                    foreach (int a in remainingAnchors) if (!isFinale[a]) candidates.Add(a);
                    if (candidates.Count == 0) candidates.AddRange(remainingAnchors);

                    var ready = new List<int>();
                    foreach (int a in candidates)
                    {
                        if (AllResolved(graph.ParentsOf(a), epoch, epochValue, placed)) ready.Add(a);
                    }

                    if (ready.Count == 0)
                    {
                        // Every remaining anchor depends on another still waiting: place whichever is closest to ready first.
                        int fallback = candidates[0];
                        int fewest = CountUnplacedSameEpoch(graph.ParentsOf(fallback), epoch, epochValue, placed);
                        for (int i = 1; i < candidates.Count; i++)
                        {
                            int count = CountUnplacedSameEpoch(graph.ParentsOf(candidates[i]), epoch, epochValue, placed);
                            if (count < fewest) { fewest = count; fallback = candidates[i]; }
                        }
                        ready.Add(fallback);
                    }

                    // The anchor that can sit furthest left goes first, then hub order; a batch takes only anchors that can start in its first anchor's column.
                    var earliest = new Dictionary<int, int>();
                    foreach (int a in ready)
                    {
                        int first = anchorFloor;
                        var parents = graph.ParentsOf(a);
                        for (int i = 0; i < parents.Count; i++) if (placed[parents[i]]) first = Math.Max(first, column[parents[i]] + 1);
                        earliest[a] = first;
                    }
                    var hubOrder = new List<int>(ready);
                    ready.Sort(delegate (int a, int b) { return earliest[a] != earliest[b] ? earliest[a].CompareTo(earliest[b]) : hubOrder.IndexOf(a).CompareTo(hubOrder.IndexOf(b)); });

                    // A node belongs to its deepest-ordered epoch-anchor ancestor, so a project needing Electricity and Machining reads as Machining's.
                    var claimedBy = new Dictionary<int, int>();
                    foreach (int node in members)
                    {
                        if (placed[node] || isAnchor[node]) continue;
                        int owner = DeepestAnchorAncestor(graph, node, epochAnchors, anchorOrder, ancestorCache);
                        if (owner >= 0) claimedBy[node] = owner;
                    }

                    var batch = new List<int>();
                    var dependentsByAnchor = new Dictionary<int, List<int>>();
                    int batchCapacity = 0;

                    foreach (int anchor in ready)
                    {
                        var dependents = new List<int>();
                        foreach (var pair in claimedBy) if (pair.Value == anchor) dependents.Add(pair.Key);

                        int directChildren = 0;
                        var children = graph.ChildrenOf(anchor);
                        for (int i = 0; i < children.Count; i++) if (claimedBy.TryGetValue(children[i], out int owner) && owner == anchor) directChildren++;

                        int required = Math.Max(directChildren, 1);
                        // A major anchor is never batched with another anchor.
                        if (batch.Count > 0 && (isMajorAnchor[anchor] || isMajorAnchor[batch[0]] || earliest[anchor] > earliest[batch[0]])) continue;
                        if (batch.Count == 0 || batchCapacity + required <= maxNodes)
                        {
                            batch.Add(anchor);
                            dependentsByAnchor[anchor] = dependents;
                            batchCapacity += required;
                        }
                    }

                    foreach (int a in batch) remainingAnchors.Remove(a);

                    // An anchor sits right after anything placed before it, in the first column with room for the batch, room for its followers in the next, and its centered row free; an era finale goes after everything, alone in its column.
                    bool followsPlaced = true;
                    int batchColumn = anchorFloor;
                    foreach (int anchor in batch)
                    {
                        bool hasPlacedParent = false;
                        var parents = graph.ParentsOf(anchor);
                        for (int i = 0; i < parents.Count; i++)
                        {
                            if (!placed[parents[i]]) continue;
                            hasPlacedParent = true;
                            batchColumn = Math.Max(batchColumn, column[parents[i]] + 1);
                        }
                        if (!hasPlacedParent) followsPlaced = false;
                    }
                    bool majorBatch = isMajorAnchor[batch[0]];
                    if (isFinale[batch[0]]) batchColumn = Math.Max(batchColumn, currentColumn);
                    if (options.trace != null)
                    {
                        var names = new List<string>();
                        foreach (int a in batch) names.Add(Name(options, a));
                        Trace(options, "batch [{0}]: {1} follower slot(s), follows placed prerequisite: {2}, major: {3}; first column tried {4}, next fresh column {5}",
                            string.Join(", ", names.ToArray()), batchCapacity, followsPlaced, majorBatch, batchColumn, currentColumn);
                    }

                    var allDependents = new List<int>();
                    var seenDependent = new HashSet<int>();
                    foreach (int anchor in batch)
                    {
                        foreach (int node in dependentsByAnchor[anchor]) if (seenDependent.Add(node)) allDependents.Add(node);
                    }

                    // A column shared with earlier cards is kept only if every anchor can sit centered on its followers there, levelled first and then stacked from the top; otherwise the batch moves one column right.
                    int dependentColumn;
                    bool levelAnchors = true;
                    int[] levelledPlacement = null;
                    int levelledScore = 0, levelledDependentColumn = 0;
                    var moved = new List<int>(batch);
                    moved.AddRange(allDependents);
                    while (true)
                    {
                        while (batchColumn < currentColumn)
                        {
                            string skip = reserved.Contains(batchColumn) ? "held by an era finale"
                                : CountInColumn(occupied, batchColumn) + batch.Count > maxNodes ? "no room for the batch"
                                : CountInColumn(occupied, batchColumn + 1) + Math.Min(batchCapacity, maxNodes) > maxNodes ? "no room for its followers in the next column"
                                : null;
                            if (skip == null) break;
                            Trace(options, "  column {0} skipped: {1}", batchColumn, skip);
                            batchColumn++;
                        }
                        bool sharedColumn = batchColumn < currentColumn;

                        // An anchor with a placed prerequisite starts level with it, the others stack from the top; each anchor's direct followers then get one block of free rows centered on it as near as possible.
                        var levelRow = new Dictionary<int, int>();
                        foreach (int anchor in batch)
                        {
                            // An era finale sits on the vertical middle of everything placed before it.
                            if (isFinale[anchor] && levelAnchors)
                            {
                                levelRow[anchor] = PlacedMiddleRow(placed, row);
                                continue;
                            }
                            var placedParents = new List<int>();
                            var parents = graph.ParentsOf(anchor);
                            for (int i = 0; i < parents.Count; i++) if (placed[parents[i]]) placedParents.Add(parents[i]);
                            if (!levelAnchors || placedParents.Count == 0) continue;
                            levelRow[anchor] = LevelRow(graph, anchor, placedParents, column, row);
                        }
                        var placingOrder = new List<int>();
                        foreach (int anchor in batch) if (!levelRow.ContainsKey(anchor)) placingOrder.Add(anchor);
                        var levelled = new List<int>();
                        foreach (int anchor in batch) if (levelRow.ContainsKey(anchor)) levelled.Add(anchor);
                        levelled.Sort(delegate (int a, int b) { return levelRow[a] != levelRow[b] ? levelRow[a].CompareTo(levelRow[b]) : batch.IndexOf(a).CompareTo(batch.IndexOf(b)); });
                        placingOrder.AddRange(levelled);

                        int cursor = 0;
                        var blockOwner = new Dictionary<int, int>();
                        var blockNext = new Dictionary<int, int>();
                        var blockEnd = new Dictionary<int, int>();
                        var blockRows = new HashSet<long>();
                        foreach (int anchor in placingOrder)
                        {
                            int anchorRow = NearestFreeRow(occupied, batchColumn, levelRow.TryGetValue(anchor, out int level) ? level : cursor, maxNodes);
                            column[anchor] = batchColumn;
                            row[anchor] = anchorRow;
                            occupied.Add(Key(batchColumn, anchorRow));
                            placed[anchor] = true;

                            var direct = new List<int>();
                            var children = graph.ChildrenOf(anchor);
                            for (int i = 0; i < children.Count; i++) if (claimedBy.TryGetValue(children[i], out int owner) && owner == anchor) direct.Add(children[i]);
                            cursor = anchorRow + Math.Max(direct.Count, 1);

                            // A follower that also needs a project still waiting lands further right, outside the block.
                            direct.RemoveAll(delegate (int child)
                            {
                                var childParents = graph.ParentsOf(child);
                                for (int i = 0; i < childParents.Count; i++) if (!placed[childParents[i]] && !batch.Contains(childParents[i])) return true;
                                return false;
                            });
                            // Followers past a full column's worth go on to the next column as before.
                            int blockSize = Math.Min(direct.Count, maxNodes);
                            int blockStart = FindBlock(occupied, blockRows, batchColumn, blockSize, anchorRow, maxNodes);
                            if (blockStart < 0) continue;
                            foreach (int child in direct) blockOwner[child] = anchor;
                            blockNext[anchor] = blockStart;
                            blockEnd[anchor] = blockStart + blockSize;
                            for (int r = blockStart; r < blockStart + blockSize; r++) blockRows.Add(Key(batchColumn + 1, r));
                            cursor = Math.Max(cursor, blockStart + blockSize);
                        }

                        dependentColumn = batchColumn + 1;
                        if (allDependents.Count > 0)
                            PlaceNodesDAG(allDependents, ref dependentColumn, placed, column, row, occupied, reserved, graph, maxNodes, tieRank,
                                blockOwner, blockNext, blockEnd, blockRows, batchColumn + 1);

                        // Anchors are lifted out, centered, then set back down clear of each other below.
                        foreach (int anchor in batch) occupied.Remove(Key(column[anchor], row[anchor]));

                        if (allDependents.Count > 0)
                        {
                            foreach (int anchor in batch)
                            {
                                int minRow = int.MaxValue, maxRow = int.MinValue;
                                foreach (int node in dependentsByAnchor[anchor])
                                {
                                    var children = graph.ChildrenOf(anchor);
                                    bool isDirectChild = false;
                                    for (int i = 0; i < children.Count; i++) if (children[i] == node) { isDirectChild = true; break; }
                                    if (!isDirectChild) continue;
                                    if (row[node] < minRow) minRow = row[node];
                                    if (row[node] > maxRow) maxRow = row[node];
                                }
                                if (minRow != int.MaxValue) row[anchor] = (minRow + maxRow) / 2;
                            }
                        }

                        bool fits = !sharedColumn || CenteredRowsFree(batch, column, row, occupied, maxNodes);
                        if (fits && (levelRow.Count == 0 || isFinale[batch[0]] || !isMajorAnchor[batch[0]]) && levelledPlacement == null) break;

                        // A minor batch keeps its levelled placement; a major one keeps it over the stacked one only when it crosses fewer links among the projects placed so far.
                        if (fits && levelledPlacement == null)
                        {
                            levelledPlacement = SavePlacement(moved, column, row);
                            levelledScore = PlacedCrossings(graph, placed, column, row, options);
                            levelledDependentColumn = dependentColumn;
                            Unplace(batch, allDependents, placed, column, row, occupied);
                            levelAnchors = false;
                            continue;
                        }
                        if (fits)
                        {
                            int stackedScore = PlacedCrossings(graph, placed, column, row, options);
                            Trace(options, "  levelled placement crosses {0} links, stacked {1}", levelledScore, stackedScore);
                            if (levelledScore < stackedScore)
                            {
                                Unplace(batch, allDependents, placed, column, row, occupied);
                                RestorePlacement(moved, levelledPlacement, batch, placed, column, row, occupied);
                                dependentColumn = levelledDependentColumn;
                            }
                            break;
                        }

                        if (options.trace != null)
                        {
                            var rows = new List<string>();
                            foreach (int a in batch) rows.Add(Name(options, a) + " row " + row[a]);
                            Trace(options, "  column {0} {1}: centered row taken or shared ({2})", batchColumn, levelRow.Count > 0 ? "levelled placement skipped" : levelledPlacement != null ? "stacked placement skipped, levelled kept" : "skipped", string.Join(", ", rows.ToArray()));
                        }
                        Unplace(batch, allDependents, placed, column, row, occupied);
                        if (levelledPlacement != null)
                        {
                            RestorePlacement(moved, levelledPlacement, batch, placed, column, row, occupied);
                            dependentColumn = levelledDependentColumn;
                            break;
                        }
                        if (levelRow.Count > 0)
                        {
                            levelAnchors = false;
                            continue;
                        }
                        levelAnchors = true;
                        batchColumn++;
                    }

                    if (isFinale[batch[0]]) reserved.Add(batchColumn);
                    Trace(options, "  placed in column {0}; {1} follower(s) in columns {2}-{3}", batchColumn, allDependents.Count, batchColumn + 1, dependentColumn - 1);
                    currentColumn = Math.Max(currentColumn, batchColumn + 1);
                    if (allDependents.Count > 0) currentColumn = Math.Max(currentColumn, dependentColumn);

                    // Centering can put two anchors on the same row, or onto a card in a shared column; keep them apart in their current order.
                    batch.Sort(delegate (int a, int b) { return row[a].CompareTo(row[b]); });
                    for (int i = 0; i < batch.Count; i++)
                    {
                        int anchor = batch[i];
                        if (i > 0 && row[anchor] <= row[batch[i - 1]]) row[anchor] = row[batch[i - 1]] + 1;
                        if (row[anchor] >= maxNodes || occupied.Contains(Key(column[anchor], row[anchor])))
                            row[anchor] = NearestFreeRow(occupied, column[anchor], row[anchor], maxNodes);
                        occupied.Add(Key(column[anchor], row[anchor]));
                    }
                }

                var orphaned = new List<int>();
                foreach (int node in members) if (!placed[node]) orphaned.Add(node);
                if (orphaned.Count > 0)
                {
                    Trace(options, "orphans: {0} project(s) placed from column {1}", orphaned.Count, currentColumn);
                    PlaceNodesDAG(orphaned, ref currentColumn, placed, column, row, occupied, reserved, graph, maxNodes, tieRank);
                }

                if (capstones.Count > 0)
                {
                    // Each capstone gets a column to itself at the end of the era, centered on the vertical middle of the rest of the era.
                    int minRow = int.MaxValue, maxRow = int.MinValue;
                    foreach (int node in members)
                    {
                        if (!placed[node]) continue;
                        if (row[node] < minRow) minRow = row[node];
                        if (row[node] > maxRow) maxRow = row[node];
                    }
                    int centerRow = minRow == int.MaxValue ? 0 : (minRow + maxRow) / 2;

                    foreach (int capstone in capstones)
                    {
                        Trace(options, "capstone {0} in column {1}", Name(options, capstone), currentColumn);
                        column[capstone] = currentColumn;
                        row[capstone] = centerRow;
                        occupied.Add(Key(currentColumn, centerRow));
                        placed[capstone] = true;
                        currentColumn++;
                    }
                }
            }
        }

        /// <summary>Places the one most tied to what is placed next, one column past its furthest placed prerequisite and level with it, sliding to the nearest free row once a column is full.</summary>
        private static void PlaceNodesDAG(List<int> nodesToPlace, ref int currentColumn, bool[] placed,
            int[] column, int[] row, HashSet<long> occupied, HashSet<int> reserved, LayoutGraph graph, int maxNodes, int[] tieRank,
            Dictionary<int, int> blockOwner = null, Dictionary<int, int> blockNext = null, Dictionary<int, int> blockEnd = null, HashSet<long> blockRows = null, int blockColumn = -1)
        {
            int baseColumn = currentColumn;
            var unplaced = new HashSet<int>(nodesToPlace);

            while (unplaced.Count > 0)
            {
                // Only a node with no prerequisites still waiting in this batch, so it never lands left of an unplaced parent.
                var ready = new List<int>();
                foreach (int candidate in unplaced)
                {
                    if (AllParentsResolved(graph.ParentsOf(candidate), unplaced)) ready.Add(candidate);
                }
                if (ready.Count == 0) ready.Add(FirstOf(unplaced));

                int node = PickNext(ready, graph, placed, column, row, tieRank);
                unplaced.Remove(node);

                var placedParents = new List<int>();
                var parents = graph.ParentsOf(node);
                for (int i = 0; i < parents.Count; i++) if (placed[parents[i]]) placedParents.Add(parents[i]);

                int minColumn = baseColumn;
                int desiredRow = 0;
                if (placedParents.Count > 0)
                {
                    int maxParentColumn = 0;
                    for (int i = 0; i < placedParents.Count; i++) if (column[placedParents[i]] > maxParentColumn) maxParentColumn = column[placedParents[i]];
                    minColumn = Math.Max(baseColumn, maxParentColumn + 1);
                    desiredRow = LevelRow(graph, node, placedParents, column, row);
                }

                int chosenColumn = minColumn;
                bool inBlock = false;
                if (blockOwner != null && minColumn == blockColumn && blockOwner.TryGetValue(node, out int anchor) && blockNext[anchor] < blockEnd[anchor])
                {
                    inBlock = true;
                    desiredRow = blockNext[anchor];
                    blockNext[anchor] = desiredRow + 1;
                }
                int chosenRow = desiredRow;

                while (true)
                {
                    int countInColumn = 0;
                    foreach (long key in occupied) if (ColumnOf(key) == chosenColumn) countInColumn++;
                    if (countInColumn >= maxNodes || reserved.Contains(chosenColumn)) { chosenColumn++; chosenRow = desiredRow; continue; }

                    // Rows kept for an anchor's followers are left to them.
                    bool found = false;
                    for (int offset = 0; offset < maxNodes; offset++)
                    {
                        int testRow = chosenRow + offset;
                        if (testRow >= 0 && testRow < maxNodes && IsFree(occupied, blockRows, inBlock, chosenColumn, testRow)) { chosenRow = testRow; found = true; break; }
                        testRow = chosenRow - offset;
                        if (offset > 0 && testRow >= 0 && testRow < maxNodes && IsFree(occupied, blockRows, inBlock, chosenColumn, testRow)) { chosenRow = testRow; found = true; break; }
                    }
                    if (found) break;
                    chosenColumn++;
                }

                column[node] = chosenColumn;
                row[node] = chosenRow;
                occupied.Add(Key(chosenColumn, chosenRow));
                placed[node] = true;
            }

            int rightmost = baseColumn;
            foreach (long key in occupied) if (ColumnOf(key) >= baseColumn && ColumnOf(key) > rightmost) rightmost = ColumnOf(key);
            currentColumn = rightmost + 1;
        }

        /// <summary>Most placed parents first, then nearest the average row of its nearest-column parents, then a stable tie-break.</summary>
        private static int PickNext(List<int> candidates, LayoutGraph graph, bool[] placed, int[] column, int[] row, int[] tieRank)
        {
            int best = -1;
            int bestPlacedCount = -1;
            double bestAvgRow = 0;

            foreach (int node in candidates)
            {
                var parents = graph.ParentsOf(node);
                var placedParents = new List<int>();
                for (int i = 0; i < parents.Count; i++) if (placed[parents[i]]) placedParents.Add(parents[i]);

                int placedCount = placedParents.Count;
                double avgRow = 0;
                if (placedCount > 0)
                {
                    avgRow = LevelRow(graph, node, placedParents, column, row);
                }

                if (best < 0 || placedCount > bestPlacedCount
                    || (placedCount == bestPlacedCount && avgRow < bestAvgRow)
                    || (placedCount == bestPlacedCount && avgRow == bestAvgRow && tieRank[node] < tieRank[best]))
                {
                    best = node;
                    bestPlacedCount = placedCount;
                    bestAvgRow = avgRow;
                }
            }

            return best;
        }

        /// <summary>The row to sit level with: the average of the nearest-column prerequisites, counting only those with a drawn line when any are placed.</summary>
        private static int LevelRow(LayoutGraph graph, int node, List<int> placedParents, int[] column, int[] row)
        {
            var drawn = new List<int>();
            foreach (int parent in placedParents) if (graph.IsDrawn(parent, node)) drawn.Add(parent);
            var levelWith = drawn.Count > 0 ? drawn : placedParents;
            int nearestColumn = 0;
            foreach (int parent in levelWith) nearestColumn = Math.Max(nearestColumn, column[parent]);
            return NearestColumnAverageRow(levelWith, nearestColumn, column, row);
        }

        private static int NearestColumnAverageRow(List<int> placedParents, int nearestColumn, int[] column, int[] row)
        {
            int sum = 0, count = 0;
            for (int i = 0; i < placedParents.Count; i++)
            {
                if (column[placedParents[i]] != nearestColumn) continue;
                sum += row[placedParents[i]];
                count++;
            }
            return count == 0 ? 0 : (int)Math.Round((double)sum / count);
        }

        private static bool AllParentsResolved(IReadOnlyList<int> parents, HashSet<int> unplaced)
        {
            for (int i = 0; i < parents.Count; i++) if (unplaced.Contains(parents[i])) return false;
            return true;
        }

        private static int FirstOf(HashSet<int> set)
        {
            foreach (int node in set) return node;
            return -1;
        }

        private static bool AllResolved(IReadOnlyList<int> parents, int[] epoch, int epochValue, bool[] placed)
        {
            for (int i = 0; i < parents.Count; i++)
            {
                if (epoch[parents[i]] == epochValue && !placed[parents[i]]) return false;
            }
            return true;
        }

        private static int CountUnplacedSameEpoch(IReadOnlyList<int> parents, int[] epoch, int epochValue, bool[] placed)
        {
            int count = 0;
            for (int i = 0; i < parents.Count; i++) if (epoch[parents[i]] == epochValue && !placed[parents[i]]) count++;
            return count;
        }

        private static bool DescendsFromAny(LayoutGraph graph, int node, List<int> anchors, HashSet<int>[] cache)
        {
            if (anchors.Count == 0) return false;
            var ancestors = Ancestors(graph, node, cache);
            for (int i = 0; i < anchors.Count; i++) if (ancestors.Contains(anchors[i])) return true;
            return false;
        }

        private static int DeepestAnchorAncestor(LayoutGraph graph, int node, List<int> epochAnchors, int[] anchorOrder, HashSet<int>[] cache)
        {
            var ancestors = Ancestors(graph, node, cache);
            int best = -1;
            for (int i = 0; i < epochAnchors.Count; i++)
            {
                int anchor = epochAnchors[i];
                if (!ancestors.Contains(anchor)) continue;
                if (best < 0 || anchorOrder[anchor] > anchorOrder[best]) best = anchor;
            }
            return best;
        }

        private static HashSet<int> Ancestors(LayoutGraph graph, int node, HashSet<int>[] cache)
        {
            if (cache[node] != null) return cache[node];

            var ancestors = new HashSet<int>();
            var stack = new List<int>();
            stack.Add(node);

            while (stack.Count > 0)
            {
                int current = stack[stack.Count - 1];
                stack.RemoveAt(stack.Count - 1);

                var parents = graph.ParentsOf(current);
                for (int i = 0; i < parents.Count; i++)
                {
                    if (ancestors.Add(parents[i])) stack.Add(parents[i]);
                }
            }

            return cache[node] = ancestors;
        }

        private static List<int> DistinctSorted(int[] values)
        {
            var seen = new HashSet<int>(values);
            var list = new List<int>(seen);
            list.Sort();
            return list;
        }

        /// <summary>Whether every anchor in <paramref name="batch"/> has its centered row free, in range and unshared within the batch.</summary>
        private static bool CenteredRowsFree(List<int> batch, int[] column, int[] row, HashSet<long> occupied, int maxNodes)
        {
            var taken = new HashSet<int>();
            foreach (int anchor in batch)
            {
                if (row[anchor] < 0 || row[anchor] >= maxNodes) return false;
                if (occupied.Contains(Key(column[anchor], row[anchor]))) return false;
                if (!taken.Add(row[anchor])) return false;
            }
            return true;
        }

        private static void Trace(LayoutOptions options, string format, params object[] args)
        {
            if (options.trace != null) options.trace.Add(string.Format(format, args));
        }

        private static string Name(LayoutOptions options, int node)
        {
            return options.nodeNames != null && node < options.nodeNames.Length ? options.nodeNames[node] : "#" + node;
        }

        private static int PlacedMiddleRow(bool[] placed, int[] row)
        {
            int minRow = int.MaxValue, maxRow = int.MinValue;
            for (int node = 0; node < placed.Length; node++)
            {
                if (!placed[node]) continue;
                minRow = Math.Min(minRow, row[node]);
                maxRow = Math.Max(maxRow, row[node]);
            }
            return minRow == int.MaxValue ? 0 : (minRow + maxRow) / 2;
        }

        /// <summary>Column and row of each of <paramref name="nodes"/>, interleaved.</summary>
        private static int[] SavePlacement(List<int> nodes, int[] column, int[] row)
        {
            var saved = new int[nodes.Count * 2];
            for (int i = 0; i < nodes.Count; i++) { saved[2 * i] = column[nodes[i]]; saved[2 * i + 1] = row[nodes[i]]; }
            return saved;
        }

        /// <summary>Anchors stay out of <paramref name="occupied"/>, as they are after centering.</summary>
        private static void RestorePlacement(List<int> nodes, int[] saved, List<int> batch, bool[] placed, int[] column, int[] row, HashSet<long> occupied)
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                int node = nodes[i];
                column[node] = saved[2 * i];
                row[node] = saved[2 * i + 1];
                placed[node] = true;
                if (!batch.Contains(node)) occupied.Add(Key(column[node], row[node]));
            }
        }

        private static void Unplace(List<int> batch, List<int> dependents, bool[] placed, int[] column, int[] row, HashSet<long> occupied)
        {
            foreach (int anchor in batch) placed[anchor] = false;
            foreach (int node in dependents)
            {
                occupied.Remove(Key(column[node], row[node]));
                placed[node] = false;
            }
        }

        private static int PlacedCrossings(LayoutGraph graph, bool[] placed, int[] column, int[] row, LayoutOptions options)
        {
            var index = new int[graph.NodeCount];
            var nodes = new List<int>();
            for (int node = 0; node < graph.NodeCount; node++) { index[node] = placed[node] ? nodes.Count : -1; if (placed[node]) nodes.Add(node); }

            var sub = new LayoutGraph(nodes.Count);
            var subColumn = new int[nodes.Count];
            var subRow = new int[nodes.Count];
            for (int i = 0; i < nodes.Count; i++)
            {
                subColumn[i] = column[nodes[i]];
                subRow[i] = row[nodes[i]];
                var children = graph.ChildrenOf(nodes[i]);
                for (int c = 0; c < children.Count; c++)
                    if (index[children[c]] >= 0) sub.AddEdge(i, index[children[c]], graph.IsDrawn(nodes[i], children[c]));
            }
            return CrossingCounter.Count(sub.DrawnOnly(), subColumn, subRow, options.xStep, options.yStep);
        }

        private static bool IsFree(HashSet<long> occupied, HashSet<long> blockRows, bool inBlock, int col, int testRow)
        {
            long key = Key(col, testRow);
            return !occupied.Contains(key) && (inBlock || blockRows == null || !blockRows.Contains(key));
        }

        /// <summary>First row of the free run of <paramref name="count"/> rows in the column after <paramref name="anchorColumn"/> whose middle is nearest <paramref name="anchorRow"/>, preferring one whose middle is free beside the anchor; -1 if there is none.</summary>
        private static int FindBlock(HashSet<long> occupied, HashSet<long> blockRows, int anchorColumn, int count, int anchorRow, int maxNodes)
        {
            if (count == 0) return -1;
            int col = anchorColumn + 1;
            int best = -1, bestCost = int.MaxValue;
            for (int start = 0; start + count <= maxNodes; start++)
            {
                bool free = true;
                for (int r = start; r < start + count && free; r++) free = IsFree(occupied, blockRows, false, col, r);
                if (!free) continue;

                int middle = (2 * start + count - 1) / 2;
                int cost = Math.Abs(middle - anchorRow);
                if (middle != anchorRow && occupied.Contains(Key(anchorColumn, middle))) cost += maxNodes;
                if (cost < bestCost) { bestCost = cost; best = start; }
            }
            return best;
        }

        private static int CountInColumn(HashSet<long> occupied, int col)
        {
            int count = 0;
            foreach (long key in occupied) if (ColumnOf(key) == col) count++;
            return count;
        }

        /// <summary>Tries below before above.</summary>
        private static int NearestFreeRow(HashSet<long> occupied, int col, int desired, int maxNodes)
        {
            if (desired >= maxNodes) desired = maxNodes - 1;
            for (int offset = 0; offset < maxNodes; offset++)
            {
                int testRow = desired + offset;
                if (testRow < maxNodes && !occupied.Contains(Key(col, testRow))) return testRow;
                testRow = desired - offset;
                if (offset > 0 && testRow >= 0 && !occupied.Contains(Key(col, testRow))) return testRow;
            }
            return desired;
        }

        private static long Key(int col, int row) { return ((long)col << 32) ^ (uint)row; }
        private static int ColumnOf(long key) { return (int)(key >> 32); }
    }
}
