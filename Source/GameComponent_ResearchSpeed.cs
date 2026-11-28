using System.Collections.Generic;
using RimWorld;
using Verse;

namespace ResearchOrganized
{
    /// <summary>
    /// Measures research speed for the cards' time to finish, as Semi Random Research does: every game hour it records how
    /// much progress each category gained (normal research, and each Anomaly knowledge category), keeps ten days of that,
    /// and averages it into points per day, idle hours included. Lifetime: one game; saved with it.
    /// </summary>
    public class GameComponent_ResearchSpeed : GameComponent
    {
        private const int SamplesPerDay = 24;
        private const int MaxSamples = SamplesPerDay * 10;
        /// <summary>A day of samples before any estimate is shown.</summary>
        private const int MinSamples = SamplesPerDay;
        private const string StandardKey = "Standard";

        private List<SpeedSeries> series = new List<SpeedSeries>();

        // Scratch totals per category, reused each sample.
        private readonly Dictionary<string, float> totals = new Dictionary<string, float>();

        /// <summary>Bumped on every sample, so cached time texts know to refresh.</summary>
        public static int SampleStamp { get; private set; }

        public static GameComponent_ResearchSpeed Instance => Current.Game?.GetComponent<GameComponent_ResearchSpeed>();

        public GameComponent_ResearchSpeed(Game game)
        {
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref series, "series", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && series == null) series = new List<SpeedSeries>();
        }

        public override void GameComponentTick()
        {
            if (Find.TickManager.TicksGame % GenDate.TicksPerHour == 0) Sample();
        }

        private static string KeyOf(ResearchProjectDef project) =>
            ModsConfig.AnomalyActive && project.knowledgeCategory != null ? project.knowledgeCategory.defName : StandardKey;

        private void Sample()
        {
            ResearchManager manager = Find.ResearchManager;
            if (manager == null) return;
            totals.Clear();
            foreach (ResearchProjectDef project in DefDatabase<ResearchProjectDef>.AllDefsListForReading)
            {
                string key = KeyOf(project);
                totals.TryGetValue(key, out float total);
                totals[key] = total + manager.GetProgress(project);
            }
            foreach (KeyValuePair<string, float> pair in totals)
            {
                SpeedSeries entry = SeriesFor(pair.Key);
                if (entry == null)
                {
                    entry = new SpeedSeries { key = pair.Key };
                    series.Add(entry);
                }
                // Progress that went down (a reset, dev mode or another mod) starts the history again.
                if (entry.lastTotal >= 0f && pair.Value < entry.lastTotal) entry.gains.Clear();
                else if (entry.lastTotal >= 0f)
                {
                    entry.gains.Add(pair.Value - entry.lastTotal);
                    if (entry.gains.Count > MaxSamples) entry.gains.RemoveAt(0);
                }
                entry.lastTotal = pair.Value;
            }
            SampleStamp++;
        }

        private SpeedSeries SeriesFor(string key)
        {
            foreach (SpeedSeries entry in series)
                if (entry.key == key) return entry;
            return null;
        }

        /// <summary>Average points per day for the project's category; 0 until a day has been measured.</summary>
        public float RatePerDay(ResearchProjectDef project)
        {
            SpeedSeries entry = SeriesFor(KeyOf(project));
            if (entry == null || entry.gains.Count < MinSamples) return 0f;
            float sum = 0f;
            foreach (float gain in entry.gains) sum += gain;
            return sum / entry.gains.Count * SamplesPerDay;
        }

        /// <summary>Days to finish the project at its category's average speed; negative when there's no estimate.</summary>
        public float DaysToFinish(ResearchProjectDef project)
        {
            if (project.IsFinished) return -1f;
            float rate = RatePerDay(project);
            float remaining = project.Cost - project.ProgressReal;
            if (rate <= 0f || remaining <= 0f) return -1f;
            float days = remaining / rate;
            return days > 100000f ? -1f : days;
        }
    }
}
