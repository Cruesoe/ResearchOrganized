namespace ResearchOrganized.Queue
{
    public static class QueueSettings
    {
        public static bool Enabled => ResearchOrganizedMod.settings.researchQueue && !ResearchOrganizedMain.SemiRandomResearchRestricts;
    }
}
