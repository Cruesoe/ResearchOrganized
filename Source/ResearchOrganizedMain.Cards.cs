using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using ResearchOrganized.Queue;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace ResearchOrganized
{
    public static partial class ResearchOrganizedMain
    {
        private const float NormalBrightness = 0.5f;
        private const float UnavailableBrightness = 0.2f;

        /// <summary>Marks Node Research's foundation technologies with a triangle in the card's top-right corner.</summary>
        private static readonly Color FoundationGold = new Color(0.75f, 0.62f, 0.32f, 0.9f);
        private const float FoundationNotchSize = 12f;
        private const int FoundationNotchTextureSize = 32;
        private static readonly Texture2D FoundationNotchTex = BuildCornerNotchTexture(FoundationNotchTextureSize);

        private static readonly Dictionary<TechLevel, ColorSet> TabColors = new Dictionary<TechLevel, ColorSet>();
        private static readonly Dictionary<string, ColorSet> TabColorOverrides = new Dictionary<string, ColorSet>();
        private static readonly Dictionary<string, TechLevel> TabToThemeMap = new Dictionary<string, TechLevel>();

        private struct ColorSet
        {
            public Color unavailable;
            public Color normal;
            public Color finished;
        }

        public static void RefreshColors()
        {
            TabColors[TechLevel.Undefined] = GenerateColorSet(ResearchOrganizedMod.settings.colorUndefined);
            TabColors[TechLevel.Animal] = GenerateColorSet(ResearchOrganizedMod.settings.colorAnimal);
            TabColors[TechLevel.Neolithic] = GenerateColorSet(ResearchOrganizedMod.settings.colorNeolithic);
            TabColors[TechLevel.Medieval] = GenerateColorSet(ResearchOrganizedMod.settings.colorMedieval);
            TabColors[TechLevel.Industrial] = GenerateColorSet(ResearchOrganizedMod.settings.colorIndustrial);
            TabColors[TechLevel.Spacer] = GenerateColorSet(ResearchOrganizedMod.settings.colorSpacer);
            TabColors[TechLevel.Ultra] = GenerateColorSet(ResearchOrganizedMod.settings.colorUltra);
            TabColors[TechLevel.Archotech] = GenerateColorSet(ResearchOrganizedMod.settings.colorArchotech);
            TabColorOverrides[TabAnomalyDef] = GenerateColorSet(ResearchOrganizedMod.settings.colorAnomaly);
        }

        private static ColorSet GenerateColorSet(Color baseColor)
        {
            return new ColorSet
            {
                finished = baseColor,
                normal = new Color(baseColor.r * NormalBrightness, baseColor.g * NormalBrightness, baseColor.b * NormalBrightness, 1f),
                unavailable = new Color(baseColor.r * UnavailableBrightness, baseColor.g * UnavailableBrightness, baseColor.b * UnavailableBrightness, 1f)
            };
        }

        private static void InitTabThemes()
        {
            TabToThemeMap["TabAnimal"] = TechLevel.Animal;
            TabToThemeMap["TabNeolithic"] = TechLevel.Neolithic;
            TabToThemeMap["TabMedieval"] = TechLevel.Medieval;
            TabToThemeMap["TabIndustrial"] = TechLevel.Industrial;
            TabToThemeMap["TabHighIndustrial"] = TechLevel.Industrial;
            TabToThemeMap["TabLateIndustrial"] = TechLevel.Industrial;
            TabToThemeMap["TabSpacer"] = TechLevel.Spacer;
            TabToThemeMap["TabUltra"] = TechLevel.Ultra;
            TabToThemeMap["TabArchotech"] = TechLevel.Archotech;

            // The gravtech tab spans tech levels, so it is pinned to Spacer, by defName or by VGE's own extension; a config's tabThemes entry still wins, as LoadConfigs runs after this.
            foreach (var tab in DefDatabase<ResearchTabDef>.AllDefs)
            {
                if (IsGravtechTab(tab)) TabToThemeMap[tab.defName] = TechLevel.Spacer;
            }
        }

        public static IEnumerable<CodeInstruction> ColorTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var list = instructions.ToList();
            var targetMethod = AccessTools.GetDeclaredMethods(typeof(Widgets)).FirstOrDefault(m => m.Name == "CustomButtonText" && m.GetParameters().Length > 8) ?? AccessTools.Method(typeof(Widgets), "CustomButtonText");
            int idx = list.FindIndex(i => i.Calls(targetMethod));
            if (idx <= 2)
            {
                Log.Warning("[Research: Organized] Could not find the research card draw in the research window; cards keep vanilla colors.");
                return list;
            }
            list[idx].opcode = OpCodes.Call;
            list[idx].operand = AccessTools.Method(typeof(ResearchOrganizedMain), nameof(DrawCustomButtonText));
            if (list[idx - 1].labels.Count > 0) list[idx].labels.AddRange(list[idx - 1].labels);
            list.RemoveAt(idx - 1);
            return list;
        }


        public static bool DrawCustomButtonText(ref Rect rect, string label, Color bgColor, Color textColor, Color borderColor, Color unfilledBgColor, bool cacheHeight, float borderSize, bool doMouseOverSound, bool active, ResearchProjectDef project)
        {
            // Vanilla sizes the card from its label; every new card is the same fixed height.
            if (!CardMetrics.Classic) rect.height = CardMetrics.Height;
            if (!ResearchOrganizedMod.settings.disableCustomColors)
            {
                ColorSet set = ResolveColorSet(project);
                unfilledBgColor = project.IsFinished ? set.finished : !project.PrerequisitesCompleted ? set.unavailable : set.normal;
                bgColor = set.finished;
            }
            bool isFoundation = ResearchOrganizedLayout.IsFoundationTech(project);
            if (ResearchOrganizedLayout.cyclicNodes.Contains(project)) { borderColor = Color.red; borderSize = 2f; }
            bool result;
            // Vanilla passes an empty label and draws the card's text itself, so a Core face replaces only the button.
            if (DrawCoreCard(rect, unfilledBgColor, bgColor, project.ProgressPercent, borderColor, borderSize > 1f))
            {
                if (doMouseOverSound) MouseoverSounds.DoRegion(rect);
                result = active && Widgets.ButtonInvisible(rect, false);
            }
            else
            {
                result = Widgets.CustomButtonText(ref rect, label, bgColor, textColor, borderColor, unfilledBgColor, cacheHeight, borderSize, doMouseOverSound, active, project.ProgressPercent);
            }
            if (result) QueueUi.Clicked(project);
            if (!CardMetrics.Classic && Event.current.type == EventType.Repaint)
            {
                DrawCardContents(rect, project, textColor, new Color(borderColor.r, borderColor.g, borderColor.b, borderColor.a * 0.6f));
                QueueUi.DrawBadge(rect, project);
            }
            if (isFoundation)
            {
                var notch = new Rect(rect.xMax - FoundationNotchSize, rect.yMin, FoundationNotchSize, FoundationNotchSize);
                Color previous = GUI.color;
                GUI.color = FoundationGold;
                GUI.DrawTexture(notch, FoundationNotchTex);
                GUI.color = previous;
                TooltipHandler.TipRegion(rect, TranslationCache.Get("ResearchOrganized_FoundationTech"));
            }
            return result;
        }

        /// <summary>Built in code so the mod ships no texture; texture rows run bottom-up, so screen row r is texture row size - 1 - r.</summary>
        private static Texture2D BuildCornerNotchTexture(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            for (int row = 0; row < size; row++)
            {
                for (int column = 0; column < size; column++)
                {
                    float alpha = Mathf.Clamp01(column - row + 0.5f);
                    texture.SetPixel(column, size - 1 - row, new Color(1f, 1f, 1f, alpha));
                }
            }
            texture.Apply();
            return texture;
        }

        /// <summary>Sits on the CurTab side of ListProjects' line check and returns null to skip a line: between eras on the combined tab with "Lines Between Eras" off, or to an emergence node with "Suppress Emergence Lines" on unless an end is selected.</summary>
        public static ResearchTabDef PrerequisiteLineTab(ResearchTabDef curTab, MainTabWindow_Research window,
            ResearchProjectDef project, ResearchProjectDef prerequisite)
        {
            if (curTab == null) return curTab;
            if (curTab == activeCombinedTab && EraLineHidden(project, prerequisite)) return null;
            if (ResearchOrganizedMod.settings.suppressEmergenceLines
                && (ResearchOrganizedLayout.IsEraCapstone(project) || ResearchOrganizedLayout.IsEraCapstone(prerequisite)))
            {
                var selected = SelectedProject(window);
                if (selected != project && selected != prerequisite) return null;
            }
            return curTab;
        }

        private static bool EraLineHidden(ResearchProjectDef project, ResearchProjectDef prerequisite) =>
            !ResearchOrganizedMod.settings.crossEraLines && !ResearchOrganizedMod.settings.ignoreEras
            && ResearchOrganizedLayout.EraBucket(project) != ResearchOrganizedLayout.EraBucket(prerequisite);

        /// <summary>Matches <c>ldloc item; ldfld prerequisites</c>, then the first <c>ldloc prereq; ldfld tab; ldarg.0; call get_CurTab</c> after it, and routes it through <see cref="PrerequisiteLineTab"/>; leaves the method untouched, with a warning, if not found.</summary>
        public static IEnumerable<CodeInstruction> CrossEraLineTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var list = instructions.ToList();
            var prerequisitesField = AccessTools.Field(typeof(ResearchProjectDef), nameof(ResearchProjectDef.prerequisites));
            var tabField = AccessTools.Field(typeof(ResearchProjectDef), nameof(ResearchProjectDef.tab));
            var getCurTab = AccessTools.PropertyGetter(typeof(MainTabWindow_Research), nameof(MainTabWindow_Research.CurTab));
            var helper = AccessTools.Method(typeof(ResearchOrganizedMain), nameof(PrerequisiteLineTab));

            int prerequisitesIndex = list.FindIndex(i => i.LoadsField(prerequisitesField));
            if (prerequisitesIndex > 0 && list[prerequisitesIndex - 1].IsLdloc())
            {
                var loadProject = list[prerequisitesIndex - 1];
                for (int k = prerequisitesIndex; k + 3 < list.Count; k++)
                {
                    if (list[k].IsLdloc() && list[k + 1].LoadsField(tabField)
                        && list[k + 2].opcode == OpCodes.Ldarg_0 && list[k + 3].Calls(getCurTab))
                    {
                        list.InsertRange(k + 4, new[]
                        {
                            new CodeInstruction(OpCodes.Ldarg_0),
                            new CodeInstruction(loadProject.opcode, loadProject.operand),
                            new CodeInstruction(list[k].opcode, list[k].operand),
                            new CodeInstruction(OpCodes.Call, helper)
                        });
                        return list;
                    }
                }
            }

            Log.Warning("[Research: Organized] Could not find the prerequisite line check in the research window; " +
                        "lines between eras and to emergence nodes will still be drawn.");
            return list;
        }

        private static ColorSet ResolveColorSet(ResearchProjectDef project)
        {
            string tabName = project.tab?.defName;
            if (tabName != null && TabColorOverrides.TryGetValue(tabName, out var tabOverride)) return tabOverride;
            if (tabName != null && TabToThemeMap.TryGetValue(tabName, out var techLevel)) return TabColors[techLevel];
            if (TabColors.TryGetValue(project.techLevel, out var byTechLevel)) return byTechLevel;
            return TabColors[TechLevel.Undefined];
        }

    }
}
