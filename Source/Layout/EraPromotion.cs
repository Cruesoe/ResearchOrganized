namespace ResearchOrganized.Layout
{
    /// <summary>Raises each node to its highest parent's era, transitively, so a follow-up never sits in an earlier era than its prerequisite.</summary>
    public static class EraPromotion
    {
        /// <param name="unranked">No tech level: neither raises a follow-up nor is raised.</param>
        public static int[] Raise(LayoutGraph graph, int[] era, int unranked)
        {
            var result = (int[])era.Clone();

            // Passes only raise values toward a finite maximum, so this settles; the cap guards against a mistake (n nodes need at most n passes).
            bool changed = true;
            for (int pass = 0; changed && pass <= graph.NodeCount; pass++)
            {
                changed = false;
                for (int node = 0; node < graph.NodeCount; node++)
                {
                    if (result[node] == unranked) continue;
                    var parents = graph.ParentsOf(node);
                    for (int i = 0; i < parents.Count; i++)
                    {
                        int parentEra = result[parents[i]];
                        if (parentEra != unranked && parentEra > result[node])
                        {
                            result[node] = parentEra;
                            changed = true;
                        }
                    }
                }
            }

            return result;
        }
    }
}
