using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using Verse;

namespace ResearchOrganized
{
    /// <summary>Reads the cost level Research: Costs tags each project with (its ResearchLevelExtension), by type and field
    /// name so there is no reference to that mod. Inert without it: no project has a level. Lifetime: session.</summary>
    public static class ResearchLevels
    {
        public const string PackageId = "cruesoe.research.costs";
        private const string ExtensionTypeName = "ResearchCosts.ResearchLevelExtension";

        private static bool resolved;
        private static Type extensionType;
        private static FieldInfo levelField;
        private static FieldInfo levelsField;

        // Level and level count per project; (0, 0) for a project without a level.
        private static readonly Dictionary<ResearchProjectDef, (int level, int levels)> cache = new Dictionary<ResearchProjectDef, (int, int)>();

        public static bool Available
        {
            get
            {
                Resolve();
                return extensionType != null;
            }
        }

        public static bool ShowLevels => ResearchOrganizedMod.settings.showResearchLevels && Available;

        /// <summary>The project's level and its era's level count, when Research: Costs set it.</summary>
        public static bool TryGet(ResearchProjectDef project, out int level, out int levels)
        {
            level = levels = 0;
            if (project == null || !Available) return false;
            if (!cache.TryGetValue(project, out var entry))
            {
                entry = Read(project);
                cache[project] = entry;
            }
            level = entry.level;
            levels = entry.levels;
            return levels > 0;
        }

        private static (int, int) Read(ResearchProjectDef project)
        {
            if (project.modExtensions == null) return (0, 0);
            foreach (DefModExtension extension in project.modExtensions)
            {
                if (extension == null || extension.GetType() != extensionType) continue;
                int level = levelField.GetValue(extension) is int l ? l : 0;
                int levels = levelsField.GetValue(extension) is int c ? c : 0;
                if (level >= 1 && level <= levels && levels <= CardMetrics.MaxPips) return (level, levels);
            }
            return (0, 0);
        }

        private static void Resolve()
        {
            if (resolved) return;
            resolved = true;
            if (!ModsConfig.IsActive(PackageId)) return;
            Type type = GenTypes.GetTypeInAnyAssembly(ExtensionTypeName);
            FieldInfo level = type?.GetField("level", BindingFlags.Instance | BindingFlags.Public);
            FieldInfo levels = type?.GetField("levels", BindingFlags.Instance | BindingFlags.Public);
            if (level == null || levels == null || level.FieldType != typeof(int) || levels.FieldType != typeof(int))
            {
                if (type != null) Log.Warning("[Research: Organized] Research: Costs' level tag has changed shape; levels aren't shown.");
                return;
            }
            extensionType = type;
            levelField = level;
            levelsField = levels;
        }
    }
}
