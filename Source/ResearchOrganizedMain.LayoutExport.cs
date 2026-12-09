using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using RimWorld;
using Verse;

namespace ResearchOrganized
{
    /// <summary>
    /// Off unless the game is started with -ResearchOrganizedLayoutExport: each layout pass then writes every project's final position
    /// to ResearchOrganized_Layout.json in the Config folder. With =quit the game closes once the layout the player sees is written;
    /// with -quicktest as well, that is after the research window has opened in a game, so full screen's rows are measured.
    /// </summary>
    public static partial class ResearchOrganizedMain
    {
        private const string ExportArg = "ResearchOrganizedLayoutExport";
        private const string ExportFileName = "ResearchOrganized_Layout.json";

        private static readonly bool exportLayout = GenCommandLine.CommandLineArgPassed(ExportArg) || GenCommandLine.TryGetCommandLineArg(ExportArg, out _);
        private static readonly bool exportThenQuit = GenCommandLine.TryGetCommandLineArg(ExportArg, out string exportMode) && exportMode == "quit";

        private struct ExportPlacement
        {
            public int column;
            public int row;
            public string hub;
        }

        /// <summary>Lifetime: one layout pass.</summary>
        private static readonly Dictionary<ResearchProjectDef, ExportPlacement> exportPlacements = new Dictionary<ResearchProjectDef, ExportPlacement>();
        private static readonly List<string> exportTabs = new List<string>();
        private static int exportPass;
        private static bool exportWindowOpened;

        internal static bool ExportingLayout => exportLayout;

        internal static void RecordExportTab(string tabName, int projects, float xStep, float yStep, int maxNodesPerColumn)
        {
            exportTabs.Add("{\"tab\":" + Quote(tabName) + ",\"projects\":" + projects + ",\"xStep\":" + Num(xStep) + ",\"yStep\":" + Num(yStep) +
                ",\"maxPerColumn\":" + maxNodesPerColumn + "}");
        }

        internal static void RecordExportPlacement(ResearchProjectDef def, int column, int row, string hub)
        {
            exportPlacements[def] = new ExportPlacement { column = column, row = row, hub = hub };
        }

        private static void ClearExport()
        {
            exportPlacements.Clear();
            exportTabs.Clear();
        }

        private static bool ExportNeedsFullScreenPass => exportThenQuit && layoutTreeHeight <= 0f && WantedLayoutTreeHeight > 0f;

        private static void ExportLayoutPass()
        {
            if (!exportLayout) return;
            exportPass++;
            bool inGame = Current.ProgramState == ProgramState.Playing;
            bool waitForFullScreen = ResearchOrganizedMod.settings.fullScreenResearch && layoutTreeHeight <= 0f;
            bool final = inGame ? !waitForFullScreen : !GenCommandLine.CommandLineArgPassed("quicktest");
            string stage = !inGame ? "startup" : layoutTreeHeight > 0f ? "fullscreen" : "game";
            int pass = exportPass;

            // At startup the file waits until every other mod's start-up code has run, so costs they change are included.
            if (inGame) FinishExport(BuildExport(pass, stage, final), stage, final);
            else LongEventHandler.ExecuteWhenFinished(() => FinishExport(BuildExport(pass, stage, final), stage, final));

            if (inGame && waitForFullScreen && exportThenQuit && !exportWindowOpened)
            {
                exportWindowOpened = true;
                LongEventHandler.ExecuteWhenFinished(() => Find.MainTabsRoot.SetCurrentTab(MainButtonDefOf.Research, false));
            }
        }

        private static void FinishExport(string json, string stage, bool final)
        {
            string path = Path.Combine(GenFilePaths.ConfigFolderPath, ExportFileName);
            File.WriteAllText(path, json);
            Log.Message($"[Research: Organized] Layout ({stage}) written to {path}");
            if (final && exportThenQuit) Root.Shutdown();
        }

        private static string BuildExport(int pass, string stage, bool final)
        {
            var settings = ResearchOrganizedMod.settings;
            var sb = new StringBuilder();
            sb.Append("{\"pass\":").Append(pass)
                .Append(",\"stage\":").Append(Quote(stage))
                .Append(",\"final\":").Append(Bool(final))
                .Append(",\"game\":").Append(Quote(VersionControl.CurrentVersionStringWithRev))
                .Append(",\"activeMods\":").Append(ModsConfig.ActiveModsInLoadOrder.Count())
                .Append(",\"ui\":{\"width\":").Append(UI.screenWidth).Append(",\"height\":").Append(UI.screenHeight).Append(",\"scale\":").Append(Num(Prefs.UIScale)).Append('}')
                .Append(",\"card\":{\"width\":").Append(Num(CardMetrics.Width)).Append(",\"height\":").Append(Num(CardMetrics.Height)).Append('}')
                .Append(",\"fullScreenTreeHeight\":").Append(Num(layoutTreeHeight))
                .Append(",\"settings\":{")
                .Append("\"combineAllTabs\":").Append(Bool(settings.combineAllTabs))
                .Append(",\"combineIndustrial\":").Append(Bool(settings.combineIndustrial))
                .Append(",\"ignoreEras\":").Append(Bool(settings.ignoreEras))
                .Append(",\"separateEras\":").Append(Bool(settings.separateEras))
                .Append(",\"minorAnchorChildThreshold\":").Append(settings.minorAnchorChildThreshold)
                .Append(",\"majorAnchorChildThreshold\":").Append(settings.majorAnchorChildThreshold)
                .Append(",\"hideUnavailableProjects\":").Append(Bool(settings.hideUnavailableProjects))
                .Append(",\"hideFutureTechLevels\":").Append(Bool(settings.hideFutureTechLevels))
                .Append(",\"fullScreenResearch\":").Append(Bool(settings.fullScreenResearch))
                .Append(",\"showProjectIcons\":").Append(Bool(settings.showProjectIcons))
                .Append(",\"classicCards\":").Append(Bool(settings.classicCards))
                .Append('}')
                .Append(",\"tabs\":[").Append(string.Join(",", exportTabs)).Append(']')
                .Append(",\"projects\":[");

            bool first = true;
            foreach (var def in DefDatabase<ResearchProjectDef>.AllDefs.OrderBy(d => d.tab?.defName).ThenBy(d => d.defName))
            {
                if (!first) sb.Append(',');
                first = false;
                bool placed = exportPlacements.TryGetValue(def, out var placement);
                VirtualPrereqsCache.TryGetValue(def, out var virtualPrereqs);
                sb.Append("{\"defName\":").Append(Quote(def.defName))
                    .Append(",\"label\":").Append(Quote(def.label))
                    .Append(",\"tab\":").Append(Quote(def.tab?.defName))
                    .Append(",\"techLevel\":").Append(Quote(def.techLevel.ToString()))
                    .Append(",\"cost\":").Append(Num(def.Cost))
                    .Append(",\"knowledgeCategory\":").Append(Quote(def.knowledgeCategory?.defName))
                    .Append(",\"x\":").Append(Num(def.ResearchViewX))
                    .Append(",\"y\":").Append(Num(def.ResearchViewY))
                    .Append(",\"column\":").Append(placed ? placement.column.ToString(CultureInfo.InvariantCulture) : "null")
                    .Append(",\"row\":").Append(placed ? placement.row.ToString(CultureInfo.InvariantCulture) : "null")
                    .Append(",\"hub\":").Append(Quote(placed ? placement.hub : null))
                    .Append(",\"prerequisites\":").Append(Names(def.prerequisites))
                    .Append(",\"hiddenPrerequisites\":").Append(Names(def.hiddenPrerequisites))
                    .Append(",\"virtualPrerequisites\":").Append(Names(virtualPrereqs))
                    .Append(",\"mod\":").Append(Quote(def.modContentPack?.PackageId))
                    .Append('}');
            }
            sb.Append("]}");
            return sb.ToString();
        }

        private static string Names(List<ResearchProjectDef> defs) =>
            defs == null ? "[]" : "[" + string.Join(",", defs.Where(d => d != null).Select(d => Quote(d.defName))) + "]";

        private static string Bool(bool value) => value ? "true" : "false";

        private static string Num(float value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static string Quote(string value)
        {
            if (value == null) return "null";
            var sb = new StringBuilder(value.Length + 2).Append('"');
            foreach (char c in value)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }
    }
}
