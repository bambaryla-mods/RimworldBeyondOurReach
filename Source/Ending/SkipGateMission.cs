using RimWorld;
using Verse;

namespace BeyondOurReach;

// Stage 2 adds its states at the end, so saved values keep their meaning.
public enum SkipGateState
{
    None,
    Launching,
    InFlight,
}

// Where the Skip Gate mission stands. The three findings are not kept here: they are the game's own analysis records.
public class GameComponent_SkipGateMission : GameComponent
{
    private SkipGateState state;
    public bool firstTalkDone;

    public GameComponent_SkipGateMission(Game game)
    {
    }

    public static GameComponent_SkipGateMission Instance => Current.Game.GetComponent<GameComponent_SkipGateMission>();

    public SkipGateState State => state;

    // Ticks until the ship arrives. Only meaningful while it is in flight.
    public int FlightTicksLeft => 0;

    public static ThingDef? CorpseDef(SkipGateFinding finding)
    {
        string? boss = SkipGateSettings.Def?.Entry(finding)?.boss;
        return boss == null ? null : DefDatabase<ThingDef>.GetNamedSilentFail(boss)?.race?.corpseDef;
    }

    public static bool HasFinding(SkipGateFinding finding)
    {
        ThingDef? corpse = CorpseDef(finding);
        return corpse != null && SignalUtility.Analyzed(corpse);
    }

    // The mechanoids were already shut down some other way (Odyssey's cerebrex core), so no boss can be called any more.
    public static bool TrailCold => Faction.OfMechanoids?.deactivated ?? false;

    public override void ExposeData()
    {
        Scribe_Values.Look(ref state, "borSkipGateState");
        Scribe_Values.Look(ref firstTalkDone, "borSkipGateFirstTalk");
    }
}
