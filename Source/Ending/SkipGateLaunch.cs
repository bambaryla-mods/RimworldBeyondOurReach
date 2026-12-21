using RimWorld;
using Verse;

namespace BeyondOurReach;

public static class SkipGateLaunch
{
    public static void Launch(Building_ShipComputerCore core) =>
        Messages.Message("The Skip Gate launch is not built yet.", MessageTypeDefOf.RejectInput, false);
}
