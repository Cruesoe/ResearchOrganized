using ResearchOrganized;
using RimWorld;
using UIRethemed.Core;
using UnityEngine;
using Verse;

namespace ResearchOrganizedUIRethemed
{
    /// <summary>Draws the research window's project cards as Core cards: rounded fill and progress, outline and hover glow. Text stays vanilla's.</summary>
    [StaticConstructorOnStartup]
    public static class ResearchCard
    {
        private const int HoverSalt = 52941;

        static ResearchCard()
        {
            ResearchOrganizedMain.CoreCardDrawer = Draw;
        }

        private static void Draw(Rect rect, Color fill, Color progressFill, float progress, Color outline, bool thickOutline)
        {
            float hover = ThemeMotion.Hover(rect, HoverSalt, Mouse.IsOver(rect));
            // Vanilla's plain grey outline becomes a lighter edge of the card's own color; highlight outlines keep their color.
            Color edge = outline == TexUI.DefaultBorderResearchColor ? Color.Lerp(fill, Color.white, 0.25f) : outline;
            Rounded.BeginBatch();
            try
            {
                Rounded.Fill(rect, fill);
                if (progress > 0f)
                {
                    float width = Mathf.Round(rect.width * Mathf.Clamp01(progress));
                    if (width >= 1f)
                        Rounded.Fill(new Rect(rect.x, rect.y, width, rect.height), progressFill,
                            width >= rect.width - Rounded.Radius ? Corners.All : Corners.TopLeft | Corners.BottomLeft);
                }
                if (hover > 0f)
                    Rounded.Fill(rect.ContractedBy(2f), new Color(1f, 1f, 1f, 0.06f * hover));
                Rounded.Border(rect, edge);
                if (thickOutline)
                    Rounded.Border(rect.ContractedBy(1f), Faces.Fade(edge, 0.8f));
            }
            finally
            {
                Rounded.EndBatch();
            }
            if (hover > 0f)
                CoreWidgets.EdgeGlow(rect, Color.Lerp(progressFill, Color.white, 0.3f));
        }
    }
}
