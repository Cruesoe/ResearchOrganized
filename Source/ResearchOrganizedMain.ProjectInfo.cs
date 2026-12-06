using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace ResearchOrganized
{
    public static partial class ResearchOrganizedMain
    {
        private static readonly System.Func<MainTabWindow_Research, ResearchProjectDef, List<Pair<ResearchPrerequisitesUtility.UnlockedHeader, List<Def>>>> UnlockGroups =
            AccessTools.MethodDelegate<System.Func<MainTabWindow_Research, ResearchProjectDef, List<Pair<ResearchPrerequisitesUtility.UnlockedHeader, List<Def>>>>>(
                AccessTools.Method(typeof(MainTabWindow_Research), "UnlockedDefsGroupedByPrerequisites"));

        // The project's own unlocks, without the groups that also need a later project. Lifetime: one window open.
        private static readonly Dictionary<ResearchProjectDef, List<Pair<ResearchPrerequisitesUtility.UnlockedHeader, List<Def>>>> ownUnlocks =
            new Dictionary<ResearchProjectDef, List<Pair<ResearchPrerequisitesUtility.UnlockedHeader, List<Def>>>>();

        private static readonly List<Pair<ResearchPrerequisitesUtility.UnlockedHeader, List<Def>>> NoUnlocks =
            new List<Pair<ResearchPrerequisitesUtility.UnlockedHeader, List<Def>>>();

        private static bool IsResearchWindow(MainTabWindow_Research window) => window != null && window.GetType() == typeof(MainTabWindow_Research);

        /// <summary>DrawResearchPrerequisites prefix: the prerequisites list is left out; the tree shows them.</summary>
        public static bool SkipPrerequisitesList(MainTabWindow_Research __instance) => !IsResearchWindow(__instance);

        /// <summary>Stands in for the window's grouped unlocks in DrawUnlockableHyperlinks: only what the project unlocks by itself, not the "Unlocked with" groups.</summary>
        public static List<Pair<ResearchPrerequisitesUtility.UnlockedHeader, List<Def>>> OwnUnlockGroups(MainTabWindow_Research window, ResearchProjectDef project)
        {
            if (!IsResearchWindow(window)) return UnlockGroups(window, project);
            if (ownUnlocks.TryGetValue(project, out var own)) return own;
            own = new List<Pair<ResearchPrerequisitesUtility.UnlockedHeader, List<Def>>>();
            foreach (var group in UnlockGroups(window, project).OrElseEmptyEnumerable())
                if (group.First?.unlockedBy == null || group.First.unlockedBy.Count == 0) own.Add(group);
            return ownUnlocks[project] = own.Count > 0 ? own : NoUnlocks;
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

        private static void ClearOwnUnlocks() => ownUnlocks.Clear();
    }
}
