using RimWorld;
using Verse;

namespace BeyondOurReach;

public enum SkipGateFinding
{
    DropPods,
    Mothership,
    SkipGate,
}

public class SkipGateFindingEntry
{
    public SkipGateFinding finding;

    // The boss pawn's defName, as text: the corpse patch reads it while defs are still loading, before references resolve.
    public string boss = "";

    public int analysisID;
}

// Numbers of the Skip Gate mission. The one def lives in Mods/SkipGate, which loads only with Ideology and Biotech.
public class SkipGateSettingsDef : Def
{
    public List<SkipGateFindingEntry> findings = new();
    public float analysisHours = 4f;
    public float flightDays = 3f;
    public int launchRiseTicks = 420;
    public int launchJumpTicks = 60;
    public float launchRiseHeight = 14f;

    public SkipGateFindingEntry? Entry(SkipGateFinding finding) => findings.FirstOrDefault(e => e.finding == finding);
}

public static class SkipGateSettings
{
    private static SkipGateSettingsDef? def;

    // Null when the load folder is off; every part of the mission checks Active first.
    public static SkipGateSettingsDef? Def => def ??= DefDatabase<SkipGateSettingsDef>.GetNamedSilentFail("BOR_SkipGateSettings");

    public static bool Active => Def != null;
}
