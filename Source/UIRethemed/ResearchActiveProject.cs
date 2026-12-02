using ResearchOrganized;
using UIRethemed.Core;
using UnityEngine;
using Verse;

namespace ResearchOrganizedUIRethemed
{
    [StaticConstructorOnStartup]
    public static class ResearchActiveProject
    {
        static ResearchActiveProject()
        {
            ResearchOrganizedMain.CoreActiveProjectBoxDrawer = DrawBox;
            ResearchOrganizedMain.CoreProgressBarDrawer = DrawBar;
        }

        private static void DrawBox(Rect rect)
        {
            Rounded.BeginBatch();
            try
            {
                Rounded.Fill(rect, Theme.BGLight);
                Rounded.Border(rect, Theme.WindowOutline);
            }
            finally
            {
                Rounded.EndBatch();
            }
        }

        private static void DrawBar(Rect rect, float fillPercent)
        {
            Rounded.BeginBatch();
            try
            {
                Rounded.Fill(rect, Theme.BGDark);
                float width = Mathf.Round(rect.width * Mathf.Clamp01(fillPercent));
                if (width >= 1f)
                    Rounded.Fill(new Rect(rect.x, rect.y, width, rect.height), Theme.HighlightBlue,
                        width >= rect.width - Rounded.Radius ? Corners.All : Corners.TopLeft | Corners.BottomLeft);
                Rounded.Border(rect, Color.Lerp(Theme.BGDark, Theme.HighlightGray, 0.35f));
            }
            finally
            {
                Rounded.EndBatch();
            }
        }
    }
}
