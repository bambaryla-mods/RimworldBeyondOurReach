using RimWorld;
using RimWorld.Planet;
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
    private List<Pawn> crew = new();
    private List<SkipGateShipPart> shipParts = new();
    private WorldObject_SkipGateFlight? flight;
    private int launchingUntilTick;

    public GameComponent_SkipGateMission(Game game)
    {
    }

    public static GameComponent_SkipGateMission Instance => Current.Game.GetComponent<GameComponent_SkipGateMission>();

    public SkipGateState State => state;

    // Ticks until the ship arrives. Only meaningful while it is in flight.
    public int FlightTicksLeft => flight?.TicksLeft ?? 0;

    // Everyone who left with the ship.
    public List<Pawn> Crew => crew;

    // The ship as it stood at launch, for drawing it again on arrival.
    public List<SkipGateShipPart> ShipParts => shipParts;

    public void Notify_Launched(WorldObject_SkipGateFlight flight, List<Pawn> crew, List<SkipGateShipPart> parts)
    {
        this.flight = flight;
        this.crew = crew;
        shipParts = parts;
        state = SkipGateState.Launching;
        launchingUntilTick = Find.TickManager.TicksGame + SkipGateShipLeaving.TotalTicks + GenTicks.TickRareInterval;
    }

    // The ship has been seen to leave: the flight is announced.
    public void Notify_LaunchSequenceDone()
    {
        if (state != SkipGateState.Launching)
        {
            return;
        }
        state = SkipGateState.InFlight;
        Find.LetterStack.ReceiveLetter("BOR_SkipGate_Launched_Label".Translate(),
            "BOR_SkipGate_Launched_Text".Translate(crew.Select(p => p.LabelShortCap).ToCommaList(useAnd: true), FlightTicksLeft.ToStringTicksToPeriod()),
            LetterDefOf.NeutralEvent);
    }

    public override void GameComponentTick()
    {
        // The leaving ship reports its own end. If it never does (its map was abandoned under it), the flight begins anyway.
        if (state == SkipGateState.Launching && Find.TickManager.TicksGame > launchingUntilTick)
        {
            Notify_LaunchSequenceDone();
        }
    }

    // Stage 2 replaces this body with the arrival at the mothership. Until the mothership exists, the pods come back home.
    public void Notify_FlightArrived(WorldObject_SkipGateFlight arrived)
    {
        Map? home = Find.Maps.FirstOrDefault(m => m.IsPlayerHome && m.Tile == arrived.Tile) ?? Find.AnyPlayerHomeMap;
        if (home == null)
        {
            // Nowhere to land; look again tomorrow.
            arrived.arrivalTick = Find.TickManager.TicksGame + GenDate.TicksPerDay;
            return;
        }
        // As TravellingTransporters does before it hands its pods to an arrival action.
        List<ActiveTransporterInfo> pods = arrived.Pods.ToList();
        foreach (ActiveTransporterInfo pod in pods)
        {
            pod.savePawnsWithReferenceMode = false;
            pod.parent = null;
        }
        arrived.Pods.Clear();
        TransportersArrivalActionUtility.DropTravellingDropPods(pods, DropCellFinder.TradeDropSpot(home), home);
        arrived.Destroy();
        Find.LetterStack.ReceiveLetter("BOR_SkipGate_Stage1Return_Label".Translate(), "BOR_SkipGate_Stage1Return_Text".Translate(),
            LetterDefOf.NeutralEvent, new TargetInfo(DropCellFinder.TradeDropSpot(home), home));
        Reset();
    }

    // The mothership map of the mission under way, if the ship has arrived.
    public Map? MothershipMap => Find.Maps.FirstOrDefault(SkipGateMothership.IsMothership);

    // Counted on the map itself, so there is nothing to keep in step with it.
    public int ConsolesHacked
    {
        get
        {
            Map? map = MothershipMap;
            return map == null ? 0 : SkipGateMothership.Consoles(map).Count(c => c.TryGetComp<CompHackable>()?.IsHacked == true);
        }
    }

    public void Notify_ConsoleHacked(Thing console)
    {
        SkipGateSettingsDef? settings = SkipGateSettings.Def;
        if (settings == null)
        {
            return;
        }
        Messages.Message("BOR_SkipGate_ConsoleHacked".Translate(ConsolesHacked, settings.consoleCount), console, MessageTypeDefOf.PositiveEvent);
    }

    public void Reset()
    {
        state = SkipGateState.None;
        crew = new List<Pawn>();
        shipParts = new List<SkipGateShipPart>();
        flight = null;
    }

    // Dev: the ship arrives at the next tick of the flight.
    public void DebugArriveNow()
    {
        if (flight != null)
        {
            flight.arrivalTick = Find.TickManager.TicksGame;
        }
    }

    // Dev: drops the mission where it stands. Whoever is in flight is lost with it.
    public void DebugReset()
    {
        if (flight != null && !flight.Destroyed)
        {
            flight.Destroy();
        }
        Reset();
    }

    public override void FinalizeInit()
    {
        // A flight that did not load (its def is gone when Ideology or Biotech is switched off) leaves nothing to wait for.
        if (state != SkipGateState.None && flight == null)
        {
            Log.Warning("[BOR] The Skip Gate mission was under way, but its ship is not in this save. The mission has been reset.");
            Reset();
        }
    }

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
        Scribe_Collections.Look(ref crew, "borSkipGateCrew", LookMode.Reference);
        Scribe_Collections.Look(ref shipParts, "borSkipGateShipParts", LookMode.Deep);
        Scribe_References.Look(ref flight, "borSkipGateFlight");
        Scribe_Values.Look(ref launchingUntilTick, "borSkipGateLaunchUntil");
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            crew ??= new List<Pawn>();
            crew.RemoveAll(p => p == null);
            shipParts ??= new List<SkipGateShipPart>();
            shipParts.RemoveAll(p => p?.def == null);
        }
    }
}
