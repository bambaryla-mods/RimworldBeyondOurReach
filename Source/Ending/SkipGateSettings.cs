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

// So many of one mech cluster building.
public class ClusterBuildingEntry
{
    public ThingDef? def;
    public int count = 1;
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

    // The mothership map. The complex is a square grid of generated blocks: one of 130, or four of 60 with a cross of
    // open ground between them.
    public int mapSize = 250;
    public int complexBlocksPerSide = 1;
    public int complexBlockSize = 130;
    public int complexBlockGap;
    public int consoleCount = 3;
    public float consoleHackDefence = 10000f;
    public int consoleWallMargin = 12;

    // The garrison's points are multiplied by the difficulty's threat scale and by nothing else. The bosses are always
    // there and are paid for out of those points; the turrets are on top.
    public float garrisonPoints = 10000f;
    public List<PawnKindDef> garrisonBosses = new();
    public float garrisonPostRadius = 9f;
    public float turretPoints = 2500f;
    public List<ThingDef> turretDefs = new();
    // The share of the turret points spent on turrets outside, against the hull.
    public float outerTurretShare = 0.3f;
    // Ship engines stand in a row along the west face of the hull, this many cells apart; none at 0.
    public int engineSpacing = 10;
    public ThingDef? mortarDef;
    public int mortarCount = 4;
    public float mortarDelayHours = 1f;
    // The buildings of the game's mech clusters, scattered over the rooms in this order. The count of those with a
    // combat power is multiplied by the difficulty's threat scale.
    public List<ClusterBuildingEntry> clusterBuildings = new();
    // Stands in the room of each cluster building that is asleep, and wakes it when someone comes near.
    public ThingDef? clusterAlarmDef;

    public float countdownHours = 24f;
    public float hoursPerKill = 1f;
    // Share of the garrison's points dropped beside each console when it is hacked; the last console drops nothing.
    public List<float> dropShares = new();

    // The ship's pass along the south edge, dropping the pods.
    public int flyoverTicks = 600;
    public int flyoverInset = 14;
    public float flyoverScale = 0.5f;

    // The mothership's end, from the last console to the white screen: how long it lasts, how much of that is the fade,
    // and how often and how widely the complex blows up.
    public int shutdownTicks = 480;
    public int shutdownFadeTicks = 180;
    public int shutdownBlastInterval = 30;
    public float shutdownBlastRadius = 7.9f;

    public SkipGateFindingEntry? Entry(SkipGateFinding finding) => findings.FirstOrDefault(e => e.finding == finding);
}

public static class SkipGateSettings
{
    private static SkipGateSettingsDef? def;
    private static bool missing;

    // Null when the load folder is off; every part of the mission checks Active first.
    public static SkipGateSettingsDef? Def
    {
        get
        {
            if (def == null && !missing)
            {
                def = DefDatabase<SkipGateSettingsDef>.GetNamedSilentFail("BOR_SkipGateSettings");
                // A miss is remembered only once every def is loaded: before that the def may simply not be in yet.
                missing = def == null && PlayDataLoader.Loaded;
            }
            return def;
        }
    }

    public static bool Active => Def != null;
}
