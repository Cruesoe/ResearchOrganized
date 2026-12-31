using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ResearchOrganized
{
    public static partial class ResearchOrganizedMain
    {
        private static readonly System.Func<MainTabWindow_Research, ResearchProjectDef, List<Pair<ResearchPrerequisitesUtility.UnlockedHeader, List<Def>>>> UnlockGroups =
            AccessTools.MethodDelegate<System.Func<MainTabWindow_Research, ResearchProjectDef, List<Pair<ResearchPrerequisitesUtility.UnlockedHeader, List<Def>>>>>(
                AccessTools.Method(typeof(MainTabWindow_Research), "UnlockedDefsGroupedByPrerequisites"));

        // The project's own unlocks, without items that still wait on a later unfinished project unless it has no others. Lifetime: one window open.
        private static readonly Dictionary<ResearchProjectDef, List<Pair<ResearchPrerequisitesUtility.UnlockedHeader, List<Def>>>> ownUnlocks =
            new Dictionary<ResearchProjectDef, List<Pair<ResearchPrerequisitesUtility.UnlockedHeader, List<Def>>>>();

        // Prerequisite list text by defName, the heading under "". Lifetime: one window open.
        private static readonly Dictionary<string, string> prerequisiteLines = new Dictionary<string, string>();

        // Lifetime: session; prerequisites and recipes are fixed once defs load.
        private static readonly Dictionary<ResearchProjectDef, HashSet<ResearchProjectDef>> projectAncestors = new Dictionary<ResearchProjectDef, HashSet<ResearchProjectDef>>();
        private static Dictionary<ThingDef, List<RecipeDef>> recipesByProduct;

        private static readonly List<Pair<ResearchPrerequisitesUtility.UnlockedHeader, List<Def>>> NoUnlocks =
            new List<Pair<ResearchPrerequisitesUtility.UnlockedHeader, List<Def>>>();

        private static bool IsResearchWindow(MainTabWindow_Research window) => window != null && window.GetType() == typeof(MainTabWindow_Research);

        /// <summary>DrawResearchPrerequisites prefix: lists only the unfinished prerequisites the tree draws no line to.</summary>
        public static bool DrawPrerequisitesNotInTree(MainTabWindow_Research __instance, Rect rect, ref float y, ResearchProjectDef project)
        {
            if (!IsResearchWindow(__instance)) return true;
            if (project.IsFinished) return false;
            bool any = false;
            if (project.prerequisites != null)
                foreach (var prerequisite in project.prerequisites)
                    if (!prerequisite.IsFinished && !LineDrawn(project, prerequisite)) DrawPrerequisite(ref rect, ref y, prerequisite, ref any);
            // The tree never draws lines to hidden prerequisites.
            if (project.hiddenPrerequisites != null)
                foreach (var prerequisite in project.hiddenPrerequisites)
                    if (!prerequisite.IsFinished) DrawPrerequisite(ref rect, ref y, prerequisite, ref any);
            GUI.color = Color.white;
            return false;
        }

        private static bool LineDrawn(ResearchProjectDef project, ResearchProjectDef prerequisite) =>
            project.tab == prerequisite.tab && !(project.tab == activeCombinedTab && EraLineHidden(project, prerequisite));

        private static void DrawPrerequisite(ref Rect rect, ref float y, ResearchProjectDef prerequisite, ref bool any)
        {
            if (!any)
            {
                any = true;
                if (!prerequisiteLines.TryGetValue("", out var heading))
                    prerequisiteLines[""] = heading = "Prerequisites".Translate() + ":";
                Widgets.Label(rect, ref y, heading);
                rect.xMin += 6f;
                GUI.color = ColorLibrary.RedReadable;
            }
            if (!prerequisiteLines.TryGetValue(prerequisite.defName, out var line))
                prerequisiteLines[prerequisite.defName] = line = "- " + prerequisite.LabelCap;
            Widgets.Label(rect, ref y, line);
        }

        /// <summary>DrawContentSource prefix: the "Source" line shows only in dev mode.</summary>
        public static bool SkipContentSourceOutsideDevMode(MainTabWindow_Research __instance) => Prefs.DevMode || !IsResearchWindow(__instance);

        /// <summary>Stands in for the window's grouped unlocks in DrawUnlockableHyperlinks: an item shared with other projects is listed only under the project that finishes its unlock (see IsLastOfRoute), unless that leaves this project with nothing listed.</summary>
        public static List<Pair<ResearchPrerequisitesUtility.UnlockedHeader, List<Def>>> OwnUnlockGroups(MainTabWindow_Research window, ResearchProjectDef project)
        {
            if (!IsResearchWindow(window)) return UnlockGroups(window, project);
            if (ownUnlocks.TryGetValue(project, out var own)) return own;
            own = new List<Pair<ResearchPrerequisitesUtility.UnlockedHeader, List<Def>>>();
            var all = UnlockGroups(window, project);
            foreach (var group in all.OrElseEmptyEnumerable())
            {
                if (group.First?.unlockedBy == null || group.First.unlockedBy.Count == 0)
                {
                    own.Add(group);
                    continue;
                }
                var kept = new List<Def>();
                foreach (var def in group.Second)
                    if (UnlockedByFinishing(project, def)) kept.Add(def);
                if (kept.Count > 0) own.Add(new Pair<ResearchPrerequisitesUtility.UnlockedHeader, List<Def>>(group.First, kept));
            }
            return ownUnlocks[project] = own.Count > 0 ? own : all ?? NoUnlocks;
        }

        /// <summary>True when one of the def fields naming the project unlocks the def with the project as its last open requirement. A def reached some other way (another mod's patch) stays listed.</summary>
        private static bool UnlockedByFinishing(ResearchProjectDef project, Def def)
        {
            bool anyRoute = false;
            switch (def)
            {
                case ThingDef thing:
                    if (RecipesByProduct().TryGetValue(thing, out var recipes))
                        foreach (var recipe in recipes)
                        {
                            if (recipe.researchPrerequisite != project && (recipe.researchPrerequisites == null || !recipe.researchPrerequisites.Contains(project))) continue;
                            anyRoute = true;
                            if (IsLastOfRoute(project, recipe.researchPrerequisites, recipe.researchPrerequisite)) return true;
                        }
                    if (thing.researchPrerequisites != null && thing.researchPrerequisites.Contains(project))
                    {
                        anyRoute = true;
                        if (IsLastOfRoute(project, thing.researchPrerequisites, null)) return true;
                    }
                    var sow = thing.plant?.sowResearchPrerequisites;
                    if (sow != null && sow.Contains(project))
                    {
                        anyRoute = true;
                        if (IsLastOfRoute(project, sow, null)) return true;
                    }
                    break;
                case TerrainDef terrain when terrain.researchPrerequisites != null && terrain.researchPrerequisites.Contains(project):
                    anyRoute = true;
                    if (IsLastOfRoute(project, terrain.researchPrerequisites, null)) return true;
                    break;
                case RecipeDef surgery when surgery.IsSurgery && surgery.researchPrerequisites != null && surgery.researchPrerequisites.Contains(project):
                    anyRoute = true;
                    if (IsLastOfRoute(project, surgery.researchPrerequisites, null)) return true;
                    break;
            }
            return !anyRoute;
        }

        /// <summary>True when every other project the route needs is finished or comes before this one, so finishing it completes the unlock (or, with all of them open, it is the one finished last).</summary>
        private static bool IsLastOfRoute(ResearchProjectDef project, List<ResearchProjectDef> required, ResearchProjectDef alsoRequired)
        {
            if (alsoRequired != null && alsoRequired != project && !alsoRequired.IsFinished && CompareUnlockOrder(alsoRequired, project) > 0) return false;
            if (required == null) return true;
            foreach (var other in required)
                if (other != null && other != project && !other.IsFinished && CompareUnlockOrder(other, project) > 0) return false;
            return true;
        }

        /// <summary>Positive when a comes after b: a project after its prerequisites, then by era, prerequisite count, position on a shared tab, cost and defName.</summary>
        private static int CompareUnlockOrder(ResearchProjectDef a, ResearchProjectDef b)
        {
            var ancestorsA = Ancestors(a);
            var ancestorsB = Ancestors(b);
            if (ancestorsA.Contains(b)) return 1;
            if (ancestorsB.Contains(a)) return -1;
            int order = a.techLevel.CompareTo(b.techLevel);
            if (order == 0) order = ancestorsA.Count.CompareTo(ancestorsB.Count);
            if (order == 0 && a.tab == b.tab) order = a.ResearchViewX.CompareTo(b.ResearchViewX);
            if (order == 0) order = a.Cost.CompareTo(b.Cost);
            return order != 0 ? order : string.CompareOrdinal(a.defName, b.defName);
        }

        private static HashSet<ResearchProjectDef> Ancestors(ResearchProjectDef project)
        {
            if (projectAncestors.TryGetValue(project, out var ancestors)) return ancestors;
            ancestors = new HashSet<ResearchProjectDef>();
            var stack = new Stack<ResearchProjectDef>();
            stack.Push(project);
            while (stack.Count > 0)
            {
                var node = stack.Pop();
                if (node.prerequisites != null)
                    foreach (var parent in node.prerequisites)
                        if (parent != null && parent != project && ancestors.Add(parent)) stack.Push(parent);
                if (node.hiddenPrerequisites != null)
                    foreach (var parent in node.hiddenPrerequisites)
                        if (parent != null && parent != project && ancestors.Add(parent)) stack.Push(parent);
            }
            return projectAncestors[project] = ancestors;
        }

        private static Dictionary<ThingDef, List<RecipeDef>> RecipesByProduct()
        {
            if (recipesByProduct != null) return recipesByProduct;
            recipesByProduct = new Dictionary<ThingDef, List<RecipeDef>>();
            foreach (var recipe in DefDatabase<RecipeDef>.AllDefs)
            {
                if (recipe.products == null) continue;
                foreach (var product in recipe.products)
                {
                    if (product?.thingDef == null) continue;
                    if (!recipesByProduct.TryGetValue(product.thingDef, out var list)) recipesByProduct[product.thingDef] = list = new List<RecipeDef>();
                    if (!list.Contains(recipe)) list.Add(recipe);
                }
            }
            return recipesByProduct;
        }

        public static IEnumerable<CodeInstruction> OwnUnlocksTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var target = AccessTools.Method(typeof(MainTabWindow_Research), "UnlockedDefsGroupedByPrerequisites");
            var replacement = AccessTools.Method(typeof(ResearchOrganizedMain), nameof(OwnUnlockGroups));
            var list = new List<CodeInstruction>(instructions);
            int found = 0;
            foreach (var instruction in list)
            {
                if (target == null || !instruction.Calls(target)) continue;
                instruction.opcode = System.Reflection.Emit.OpCodes.Call;
                instruction.operand = replacement;
                found++;
            }
            if (found == 0) Log.Warning("[Research: Organized] Could not find the unlock list in the research window; later unlocks stay listed.");
            return list;
        }

        private static void ClearProjectInfo()
        {
            ownUnlocks.Clear();
            prerequisiteLines.Clear();
        }
    }
}
