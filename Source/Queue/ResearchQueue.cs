using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.Sound;

namespace ResearchOrganized.Queue
{
    /// <summary>The player's research queue, one list for every research kind; numbering and advancing work within each knowledge category. Lifetime: game.</summary>
    public class ResearchQueue : GameComponent
    {
        private const int CheckInterval = 250;

        private static ResearchQueue instance;
        private readonly Game game;

        private List<ResearchProjectDef> projects = new List<ResearchProjectDef>();

        // Position within its own category, from 1; rebuilt when the list changes.
        private readonly Dictionary<ResearchProjectDef, int> positions = new Dictionary<ResearchProjectDef, int>();
        private readonly Dictionary<KnowledgeCategoryDef, int> categoryCounts = new Dictionary<KnowledgeCategoryDef, int>();
        private readonly HashSet<ResearchProjectDef> stuckNotified = new HashSet<ResearchProjectDef>();
        private readonly HashSet<ResearchProjectDef> visiting = new HashSet<ResearchProjectDef>();
        // Categories whose next project starts on the next tick, after other mods' FinishProject patches have run.
        private readonly List<KnowledgeCategoryDef> pendingStarts = new List<KnowledgeCategoryDef>();
        private readonly HashSet<ResearchProjectDef> removing = new HashSet<ResearchProjectDef>();
        private readonly List<string> reasons = new List<string>();

        public ResearchQueue(Game game)
        {
            this.game = game;
            instance = this;
        }

        /// <summary>Null outside a game, and while Semi Random Research picks projects or the setting is off.</summary>
        public static ResearchQueue Active =>
            QueueSettings.Enabled && instance != null && instance.game == Current.Game ? instance : null;

        /// <summary>Releases the previous game when it is unloaded.</summary>
        public static void ClearInstance()
        {
            instance?.pendingStarts.Clear();
            instance = null;
        }

        public static bool CanQueue(ResearchProjectDef project) =>
            project != null && !project.IsFinished && !project.IsHidden && !Find.ResearchManager.IsCurrentProject(project);

        public bool Contains(ResearchProjectDef project) => positions.ContainsKey(project);

        /// <summary>0 when not queued.</summary>
        public int Position(ResearchProjectDef project) => positions.TryGetValue(project, out int position) ? position : 0;

        public void Toggle(ResearchProjectDef project)
        {
            if (Contains(project))
            {
                Remove(project);
                SoundDefOf.Tick_Low.PlayOneShotOnCamera();
            }
            else if (CanQueue(project))
            {
                Add(project);
                SoundDefOf.Tick_High.PlayOneShotOnCamera();
            }
        }

        /// <summary>Queues the project's unfinished prerequisites first, each after its own.</summary>
        public void Add(ResearchProjectDef project)
        {
            visiting.Clear();
            AddWithPrerequisites(project);
            Changed();
            TryStart(project.knowledgeCategory);
        }

        private void AddWithPrerequisites(ResearchProjectDef project)
        {
            if (!visiting.Add(project) || !CanQueue(project) || projects.Contains(project)) return;
            AddPrerequisites(project.prerequisites);
            AddPrerequisites(project.hiddenPrerequisites);
            projects.Add(project);
        }

        private void AddPrerequisites(List<ResearchProjectDef> prerequisites)
        {
            if (prerequisites == null) return;
            for (int i = 0; i < prerequisites.Count; i++) AddWithPrerequisites(prerequisites[i]);
        }

        /// <summary>Also removes the queued projects that need it.</summary>
        public void Remove(ResearchProjectDef project)
        {
            removing.Clear();
            removing.Add(project);
            for (int i = 0; i < projects.Count; i++)
            {
                visiting.Clear();
                if (projects[i] != project && Needs(projects[i], removing)) removing.Add(projects[i]);
            }
            projects.RemoveAll(removing.Contains);
            Changed();
        }

        private bool Needs(ResearchProjectDef project, HashSet<ResearchProjectDef> targets) =>
            NeedsAny(project.prerequisites, targets) || NeedsAny(project.hiddenPrerequisites, targets);

        private bool NeedsAny(List<ResearchProjectDef> prerequisites, HashSet<ResearchProjectDef> targets)
        {
            if (prerequisites == null) return false;
            for (int i = 0; i < prerequisites.Count; i++)
            {
                ResearchProjectDef prerequisite = prerequisites[i];
                if (prerequisite.IsFinished || !visiting.Add(prerequisite)) continue;
                if (targets.Contains(prerequisite) || Needs(prerequisite, targets)) return true;
            }
            return false;
        }

        /// <summary>Starting a project by hand, or the queue starting it, takes it off the queue.</summary>
        public void Notify_Started(ResearchProjectDef project)
        {
            if (!Find.ResearchManager.IsCurrentProject(project)) return;
            if (projects.Remove(project)) Changed();
            ClearStuck(project.knowledgeCategory);
        }

        public void Notify_Finished(ResearchProjectDef project)
        {
            if (projects.Remove(project)) Changed();
            if (!pendingStarts.Contains(project.knowledgeCategory)) pendingStarts.Add(project.knowledgeCategory);
        }

        public override void GameComponentTick()
        {
            while (pendingStarts.Count > 0)
            {
                KnowledgeCategoryDef category = pendingStarts[0];
                pendingStarts.RemoveAt(0);
                TryStart(category);
            }
            if (Find.TickManager.TicksGame % CheckInterval != 0 || projects.Count == 0 || !QueueSettings.Enabled) return;
            if (projects.RemoveAll(p => p.IsFinished) > 0) Changed();
            for (int i = 0; i < projects.Count; i++)
            {
                KnowledgeCategoryDef category = projects[i].knowledgeCategory;
                if (Find.ResearchManager.GetProject(category) == null) TryStart(category);
            }
        }

        /// <summary>Starts the first project of the category that can start, if nothing of that kind is being researched.</summary>
        private void TryStart(KnowledgeCategoryDef category)
        {
            if (!QueueSettings.Enabled || Find.ResearchManager.GetProject(category) != null) return;
            ResearchProjectDef first = null, blocked = null;
            for (int i = 0; i < projects.Count; i++)
            {
                ResearchProjectDef project = projects[i];
                if (project.knowledgeCategory != category) continue;
                if (project.CanStartNow)
                {
                    Find.ResearchManager.SetCurrentProject(project);
                    if (Find.ResearchManager.IsCurrentProject(project)) return;
                    continue;
                }
                if (first == null) first = project;
                if (blocked == null && project.PrerequisitesCompleted && !project.IsFinished) blocked = project;
            }
            ResearchProjectDef stuck = blocked ?? first;
            if (stuck == null || !stuckNotified.Add(stuck)) return;
            Messages.Message("ResearchOrganized_QueueStuck".Translate(stuck.LabelCap, BlockedReasons(stuck)), MessageTypeDefOf.RejectInput, false);
        }

        private void ClearStuck(KnowledgeCategoryDef category) => stuckNotified.RemoveWhere(p => p.knowledgeCategory == category);

        /// <summary>The reasons vanilla's start button gives.</summary>
        private string BlockedReasons(ResearchProjectDef project)
        {
            reasons.Clear();
            if (!project.PrerequisitesCompleted) reasons.Add("PrerequisitesNotCompleted".Translate());
            if (!project.TechprintRequirementMet) reasons.Add("InsufficientTechprintsApplied".Translate(project.TechprintsApplied, project.TechprintCount));
            if (project.knowledgeCategory == null && !project.PlayerHasAnyAppropriateResearchBench) reasons.Add("MissingRequiredResearchFacilities".Translate());
            if (!project.PlayerMechanitorRequirementMet) reasons.Add("MissingRequiredMechanitor".Translate());
            if (!project.InspectionRequirementsMet) reasons.Add("MissingGravEngineInspection".Translate());
            if (!project.AnalyzedThingsRequirementsMet)
                for (int i = 0; i < project.requiredAnalyzed.Count; i++) reasons.Add("NotStudied".Translate(project.requiredAnalyzed[i].LabelCap));
            return reasons.ToCommaList();
        }

        private void Changed()
        {
            positions.Clear();
            categoryCounts.Clear();
            int normal = 0;
            for (int i = 0; i < projects.Count; i++)
            {
                KnowledgeCategoryDef category = projects[i].knowledgeCategory;
                int position;
                if (category == null) position = ++normal;
                else
                {
                    categoryCounts.TryGetValue(category, out position);
                    categoryCounts[category] = ++position;
                }
                positions[projects[i]] = position;
            }
            stuckNotified.Clear();
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref projects, "researchOrganizedQueue", LookMode.Def);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (projects == null) projects = new List<ResearchProjectDef>();
                projects.RemoveAll(p => p == null);
                Changed();
            }
        }
    }
}
