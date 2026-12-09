using ResearchOrganized;
using UIRethemed.Core;
using Verse;

namespace ResearchOrganizedUIRethemed
{
    [StaticConstructorOnStartup]
    public static class ResearchButton
    {
        static ResearchButton()
        {
            ResearchOrganizedMain.CoreButtonDrawer = (rect, label) => CoreWidgets.Button(rect, label);
        }
    }
}
