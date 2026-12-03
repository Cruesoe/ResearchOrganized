using System;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace ResearchOrganized
{
    /// <summary>Draws Research: Unified's symbols in place of a project's cost by calling its LevelStars by name; inert without it. Lifetime: session.</summary>
    public static class ResearchLevels
    {
        public const string PackageId = "cruesoe.research.unified";
        private const string LevelStarsTypeName = "ResearchUnified.LevelStars";
        public const float SymbolSize = 13f;

        private delegate bool TryGetLevelFn(ResearchProjectDef project, out int level);

        private static bool resolved;
        private static TryGetLevelFn tryGetLevel;
        private static Func<Rect, ResearchProjectDef, float, bool> draw;
        private static Func<float, float> widthFor;

        public static bool Available
        {
            get
            {
                Resolve();
                return draw != null;
            }
        }

        public static bool HasLevel(ResearchProjectDef project) => project != null && Available && tryGetLevel(project, out _);

        /// <summary>Research: Unified shows costs as numbers in dev mode, for testing.</summary>
        public static bool HidesCosts => Available && !Prefs.DevMode;

        public static bool HidesCost(ResearchProjectDef project) => !Prefs.DevMode && HasLevel(project);

        public static float Width => Available ? widthFor(SymbolSize) : 0f;

        /// <summary>False, drawing nothing, for a project without a level.</summary>
        public static bool Draw(Rect rect, ResearchProjectDef project) => project != null && Available && draw(rect, project, SymbolSize);

        private static void Resolve()
        {
            if (resolved) return;
            resolved = true;
            if (!ModsConfig.IsActive(PackageId)) return;
            Type type = GenTypes.GetTypeInAnyAssembly(LevelStarsTypeName);
            var get = Bind<TryGetLevelFn>(type, "TryGetLevel");
            var drawer = Bind<Func<Rect, ResearchProjectDef, float, bool>>(type, "Draw");
            var width = Bind<Func<float, float>>(type, "WidthFor");
            if (get == null || drawer == null || width == null)
            {
                Log.Warning("[Research: Organized] Research: Unified's symbols couldn't be found; cards show the cost.");
                return;
            }
            tryGetLevel = get;
            draw = drawer;
            widthFor = width;
        }

        private static T Bind<T>(Type type, string name) where T : Delegate
        {
            MethodInfo method = type?.GetMethod(name, BindingFlags.Public | BindingFlags.Static);
            return method == null ? null : (T)Delegate.CreateDelegate(typeof(T), method, false);
        }
    }
}
