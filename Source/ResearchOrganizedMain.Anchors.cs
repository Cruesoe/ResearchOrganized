using System.Collections.Generic;
using System.Linq;
using ResearchOrganized.Layout;
using RimWorld;
using Verse;

namespace ResearchOrganized
{
    public static partial class ResearchOrganizedMain
    {
        /// <summary>A project with enough same-group follow-ups is a hub, and its children then stop counting toward its ancestors; evaluated deepest first, once per layout group.</summary>
        /// <param name="combinedTab">Its era blocks are each their own group.</param>
        /// <param name="majorAnchors">The anchors that are major hubs, each placed alone in a new column.</param>
        private static HashSet<ResearchProjectDef> FindAnchors(ResearchTabDef combinedTab, out Dictionary<ResearchProjectDef, int> anchorOrder,
            out HashSet<ResearchProjectDef> majorAnchors)
        {
            var anchors = new HashSet<ResearchProjectDef>();
            anchorOrder = new Dictionary<ResearchProjectDef, int>();
            majorAnchors = new HashSet<ResearchProjectDef>();

            foreach (var group in GroupProjectsForLayout(combinedTab))
            {
                FindAnchorsInGroup(group, anchors, anchorOrder, majorAnchors);
            }

            return anchors;
        }

        /// <summary>One tab, or one era block of the combined tab.</summary>
        private static List<List<ResearchProjectDef>> GroupProjectsForLayout(ResearchTabDef combinedTab)
        {
            if (ResearchOrganizedMod.settings.ignoreEras) combinedTab = null;
            var byTab = new Dictionary<ResearchTabDef, Dictionary<int, List<ResearchProjectDef>>>();
            foreach (var project in DefDatabase<ResearchProjectDef>.AllDefsListForReading)
            {
                if (project.tab == null) continue;
                int era = project.tab == combinedTab ? ResearchOrganizedLayout.EraBucket(project) : 0;

                if (!byTab.TryGetValue(project.tab, out var byEra)) byTab[project.tab] = byEra = new Dictionary<int, List<ResearchProjectDef>>();
                if (!byEra.TryGetValue(era, out var members)) byEra[era] = members = new List<ResearchProjectDef>();
                members.Add(project);
            }

            var groups = new List<List<ResearchProjectDef>>();
            foreach (var byEra in byTab.Values) groups.AddRange(byEra.Values);
            return groups;
        }

        /// <summary>Projects that are always major anchors when they have follow-ups in their group, whatever the thresholds.</summary>
        private static readonly HashSet<string> ForcedMajorAnchors = new HashSet<string> { "ShipBasics" };

        /// <summary>Counts only links within the group; order is numbered per group, as <see cref="EpochLayout"/> only compares anchors in the same block.</summary>
        private static void FindAnchorsInGroup(List<ResearchProjectDef> group,
            HashSet<ResearchProjectDef> anchors, Dictionary<ResearchProjectDef, int> anchorOrder, HashSet<ResearchProjectDef> majors)
        {
            var inGroup = new HashSet<ResearchProjectDef>(group);

            var childrenMap = new Dictionary<ResearchProjectDef, List<ResearchProjectDef>>();
            var parentMap = new Dictionary<ResearchProjectDef, List<ResearchProjectDef>>();
            foreach (var proj in group)
            {
                foreach (var pre in ResearchOrganizedLayout.GetDirectPrereqs(proj))
                {
                    if (!inGroup.Contains(pre)) continue;

                    if (!parentMap.TryGetValue(proj, out var parents)) parentMap[proj] = parents = new List<ResearchProjectDef>();
                    parents.Add(pre);

                    if (ResearchOrganizedLayout.IsEraCapstone(proj)) continue; // never counts toward another project's hub status
                    if (!childrenMap.TryGetValue(pre, out var children)) childrenMap[pre] = children = new List<ResearchProjectDef>();
                    children.Add(proj);
                }
            }

            var ancestorCounts = new Dictionary<ResearchProjectDef, int>(group.Count);
            foreach (var proj in group) ancestorCounts[proj] = CountAncestorsInGroup(proj, parentMap);

            var bottomUp = new List<ResearchProjectDef>(group);
            bottomUp.Sort((a, b) => ancestorCounts[b].CompareTo(ancestorCounts[a]));

            int minorThreshold = ResearchOrganizedMod.settings.minorAnchorChildThreshold;
            int majorThreshold = ResearchOrganizedMod.settings.majorAnchorChildThreshold;

            var majorAnchors = new HashSet<ResearchProjectDef>();
            var minorAnchors = new HashSet<ResearchProjectDef>();

            foreach (var proj in bottomUp)
            {
                if (ResearchOrganizedLayout.IsEraCapstone(proj)) continue; // never itself a hub - it always goes last, not off to the side with a fan of its own
                if (!childrenMap.TryGetValue(proj, out var children)) continue;
                if (ForcedMajorAnchors.Contains(proj.defName)) { majorAnchors.Add(proj); continue; }

                int nonMajorChildren = children.Count(c => !majorAnchors.Contains(c));
                if (majorThreshold > 0 && nonMajorChildren >= majorThreshold) { majorAnchors.Add(proj); continue; }

                int nonAnchorChildren = children.Count(c => !majorAnchors.Contains(c) && !minorAnchors.Contains(c));
                if (minorThreshold > 0 && nonAnchorChildren >= minorThreshold) minorAnchors.Add(proj);
            }

            var anchorList = new List<ResearchProjectDef>(majorAnchors);
            anchorList.AddRange(minorAnchors);
            anchorList.Sort((a, b) =>
            {
                int byDepth = ancestorCounts[a].CompareTo(ancestorCounts[b]);
                if (byDepth != 0) return byDepth;
                int byTier = (majorAnchors.Contains(a) ? 1 : 0).CompareTo(majorAnchors.Contains(b) ? 1 : 0); // minor hubs before major ones at equal depth
                if (byTier != 0) return byTier;
                return string.CompareOrdinal(a.defName, b.defName);
            });

            for (int i = 0; i < anchorList.Count; i++)
            {
                anchors.Add(anchorList[i]);
                anchorOrder[anchorList[i]] = i;
            }
            majors.UnionWith(majorAnchors);
        }

        private static int CountAncestorsInGroup(ResearchProjectDef node,
            Dictionary<ResearchProjectDef, List<ResearchProjectDef>> parentMap)
        {
            var ancestors = new HashSet<ResearchProjectDef>();
            var stack = new Stack<ResearchProjectDef>();
            stack.Push(node);

            while (stack.Count > 0)
            {
                if (!parentMap.TryGetValue(stack.Pop(), out var parents)) continue;
                foreach (var parent in parents) if (ancestors.Add(parent)) stack.Push(parent);
            }
            return ancestors.Count;
        }

    }
}
