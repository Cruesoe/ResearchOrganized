using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace ResearchOrganized
{
    /// <summary>Points Node Research's remembered tabs and collapse at this mod's layout, so both its window and the vanilla one work. Reflective: with Node Research absent or renamed, every call is a no-op.</summary>
    internal static class NodeResearchCompat
    {
        private const string StartupTypeName = "BetterResearchMenu.Startup";

        private static bool resolved;
        private static FieldInfo originalTabsField;
        private static FieldInfo isCollapsedField;

        /// <summary>The tab each project was routed to by the last pass, before Node Research could move it.</summary>
        private static readonly Dictionary<ResearchProjectDef, ResearchTabDef> organizedTabs = new Dictionary<ResearchProjectDef, ResearchTabDef>();

        public static bool Active
        {
            get { Resolve(); return originalTabsField != null && isCollapsedField != null; }
        }

        /// <summary>Called before anything else can touch the tabs.</summary>
        public static void RecordRouting()
        {
            if (!Active) return;
            organizedTabs.Clear();
            foreach (var project in DefDatabase<ResearchProjectDef>.AllDefs) organizedTabs[project] = project.tab;
        }

        /// <summary>Also clears its collapsed flag so its next window open re-collapses.</summary>
        public static void SyncTabs()
        {
            if (!Active) return;
            try
            {
                var remembered = (Dictionary<ResearchProjectDef, ResearchTabDef>)originalTabsField.GetValue(null);
                if (remembered != null)
                {
                    foreach (var entry in organizedTabs) remembered[entry.Key] = entry.Value;
                }
                isCollapsedField.SetValue(null, false);
            }
            catch (Exception ex) { Log.Error($"[Research: Organized] Node Research sync error: {ex.Message}"); }
        }

        /// <summary>Postfix on Node Research's restore (its "open the vanilla menu" button): puts every project back on this mod's tab.</summary>
        public static void AfterRestore()
        {
            try
            {
                foreach (var entry in organizedTabs)
                {
                    if (entry.Value != null) entry.Key.tab = entry.Value;
                }
            }
            catch (Exception ex) { Log.Error($"[Research: Organized] Node Research restore error: {ex.Message}"); }
        }

        private static void Resolve()
        {
            if (resolved) return;
            resolved = true;
            var startupType = AccessTools.TypeByName(StartupTypeName);
            if (startupType == null) return;
            var tabs = AccessTools.Field(startupType, "originalTabs");
            var collapsed = AccessTools.Field(startupType, "isCollapsed");
            if (tabs == null || tabs.FieldType != typeof(Dictionary<ResearchProjectDef, ResearchTabDef>)) return;
            if (collapsed == null || collapsed.FieldType != typeof(bool)) return;

            // Reading its fields runs Node Research's static constructor, which moves every project to Main; run it now, before this pass routes anything.
            System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(startupType.TypeHandle);
            originalTabsField = tabs;
            isCollapsedField = collapsed;

            var restore = AccessTools.Method(startupType, "Restore");
            if (restore != null)
            {
                new Harmony(ResearchOrganizedMain.HarmonyId).Patch(restore,
                    postfix: new HarmonyMethod(typeof(NodeResearchCompat), nameof(AfterRestore)));
            }
        }
    }
}
