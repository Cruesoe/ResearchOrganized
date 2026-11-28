using System.Collections.Generic;
using Verse;

namespace ResearchOrganized
{
    /// <summary>One research category's hourly progress: the last total seen and up to ten days of hourly gains.</summary>
    public class SpeedSeries : IExposable
    {
        public string key;
        public float lastTotal = -1f;
        public List<float> gains = new List<float>();

        public void ExposeData()
        {
            Scribe_Values.Look(ref key, "key");
            Scribe_Values.Look(ref lastTotal, "lastTotal", -1f);
            Scribe_Collections.Look(ref gains, "gains", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && gains == null) gains = new List<float>();
        }
    }
}
