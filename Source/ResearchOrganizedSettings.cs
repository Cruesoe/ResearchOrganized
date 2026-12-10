using UnityEngine;
using Verse;

namespace ResearchOrganized
{
    public class ResearchOrganizedSettings : ModSettings
    {
        public bool combineAllTabs = false;
        public bool combineIndustrial = false;
        public bool ignoreEras = false;
        public bool separateEras = false;
        public bool crossEraLines = true;
        public int minorAnchorChildThreshold = 3;
        public int majorAnchorChildThreshold = 7;
        public bool disableCustomColors = false;
        public bool showTabProjectCounts = false;
        public bool suppressEmergenceLines = true;
        public bool writeLayoutLog = false;
        public bool hideUnavailableProjects = false;
        public bool hideFutureTechLevels = false;
        public bool fullScreenResearch = false;
        public bool showProjectIcons = true;
        public bool classicCards = false;
        public bool researchQueue = true;
        // Tallest tree that fits on screen, last measured: caps columns outside full screen until the window has drawn, and feeds the layout export.
        public float fullScreenTreeHeight = 0f;

        public Color colorUndefined = new Color(0.60f, 0.60f, 0.60f);
        public Color colorAnimal = new Color(0.45f, 0.33f, 0.24f);
        public Color colorNeolithic = new Color(0.40f, 0.00f, 0.00f);
        public Color colorMedieval = new Color(0.40f, 0.40f, 0.00f);
        public Color colorIndustrial = new Color(0.00f, 0.40f, 0.00f);
        public Color colorSpacer = new Color(0.00f, 0.40f, 0.40f);
        public Color colorUltra = new Color(0.00f, 0.00f, 0.40f);
        public Color colorArchotech = new Color(0.60f, 0.30f, 0.60f);
        public Color colorAnomaly = new Color(0.30f, 0.00f, 0.30f);

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref combineAllTabs, "combineAllTabs", false);
            Scribe_Values.Look(ref combineIndustrial, "combineIndustrial", false);
            Scribe_Values.Look(ref ignoreEras, "ignoreEras", false);
            Scribe_Values.Look(ref separateEras, "separateEras", false);
            Scribe_Values.Look(ref crossEraLines, "crossEraLines", true);
            Scribe_Values.Look(ref minorAnchorChildThreshold, "minorAnchorChildThreshold", 3);
            Scribe_Values.Look(ref majorAnchorChildThreshold, "majorAnchorChildThreshold", 7);
            Scribe_Values.Look(ref disableCustomColors, "disableCustomColors", false);
            Scribe_Values.Look(ref showTabProjectCounts, "showTabProjectCounts", false);
            Scribe_Values.Look(ref suppressEmergenceLines, "suppressEmergenceLines", true);
            Scribe_Values.Look(ref writeLayoutLog, "writeLayoutLog", false);
            Scribe_Values.Look(ref hideUnavailableProjects, "hideUnavailableProjects", false);
            Scribe_Values.Look(ref hideFutureTechLevels, "hideFutureTechLevels", false);
            Scribe_Values.Look(ref fullScreenResearch, "fullScreenResearch", false);
            Scribe_Values.Look(ref showProjectIcons, "showProjectIcons", true);
            Scribe_Values.Look(ref classicCards, "classicCards", false);
            Scribe_Values.Look(ref researchQueue, "researchQueue", true);
            Scribe_Values.Look(ref fullScreenTreeHeight, "fullScreenTreeHeight", 0f);
            Scribe_Values.Look(ref colorUndefined, "colorUndefined", new Color(0.60f, 0.60f, 0.60f));
            Scribe_Values.Look(ref colorAnimal, "colorAnimal", new Color(0.45f, 0.33f, 0.24f));
            Scribe_Values.Look(ref colorNeolithic, "colorNeolithic", new Color(0.40f, 0.00f, 0.00f));
            Scribe_Values.Look(ref colorMedieval, "colorMedieval", new Color(0.40f, 0.40f, 0.00f));
            Scribe_Values.Look(ref colorIndustrial, "colorIndustrial", new Color(0.00f, 0.40f, 0.00f));
            Scribe_Values.Look(ref colorSpacer, "colorSpacer", new Color(0.00f, 0.40f, 0.40f));
            Scribe_Values.Look(ref colorUltra, "colorUltra", new Color(0.00f, 0.00f, 0.40f));
            Scribe_Values.Look(ref colorArchotech, "colorArchotech", new Color(0.60f, 0.30f, 0.60f));
            Scribe_Values.Look(ref colorAnomaly, "colorAnomaly", new Color(0.30f, 0.00f, 0.30f));
        }

        public void CopyFrom(ResearchOrganizedSettings defaults)
        {
            combineAllTabs = defaults.combineAllTabs;
            combineIndustrial = defaults.combineIndustrial;
            ignoreEras = defaults.ignoreEras;
            separateEras = defaults.separateEras;
            crossEraLines = defaults.crossEraLines;
            minorAnchorChildThreshold = defaults.minorAnchorChildThreshold;
            majorAnchorChildThreshold = defaults.majorAnchorChildThreshold;
            disableCustomColors = defaults.disableCustomColors;
            showTabProjectCounts = defaults.showTabProjectCounts;
            suppressEmergenceLines = defaults.suppressEmergenceLines;
            writeLayoutLog = defaults.writeLayoutLog;
            hideUnavailableProjects = defaults.hideUnavailableProjects;
            hideFutureTechLevels = defaults.hideFutureTechLevels;
            fullScreenResearch = defaults.fullScreenResearch;
            showProjectIcons = defaults.showProjectIcons;
            classicCards = defaults.classicCards;
            researchQueue = defaults.researchQueue;
            colorUndefined = defaults.colorUndefined;
            colorAnimal = defaults.colorAnimal;
            colorNeolithic = defaults.colorNeolithic;
            colorMedieval = defaults.colorMedieval;
            colorIndustrial = defaults.colorIndustrial;
            colorSpacer = defaults.colorSpacer;
            colorUltra = defaults.colorUltra;
            colorArchotech = defaults.colorArchotech;
            colorAnomaly = defaults.colorAnomaly;
        }
    }
}
