using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// Stage 2 adds its states at the end, so saved values keep their meaning.
public enum SkipGateState
{
    None,
    Launching,
    InFlight,
    Countdown,
    Frenzy,
    // Stage 3. The last console is hacked and the mothership is coming apart.
    Shutdown,
    // The mission was won. It stays so: the Skip Gate does not open twice.
    Won,
}

// How a mission at the mothership ends.
public enum SkipGateEnd
{
    TeamLost,
    GivenUp,
    // All consoles hacked and the mothership's end seen through.
    Won,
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
    private int countdownEndTick;
    private int shutdownStartTick;

    // The arrival is worked out in a loading screen a moment after the flight reports; it must not be started twice.
    private bool arriving;
    private WorldObject_SkipGateFlight? pendingArrival;

    // The map the ship arrived at. Kept by reference: a mothership map made with the dev tool may be in the game as well.
    private Map? mothership;

    // A map whose arrival failed half-way. It is removed once the loading screen that made it is over: a map cannot be
    // taken apart inside the event that is still putting it together. Not saved; it lasts a frame.
    private Map? failedArrivalMap;

    // An ending found during a tick is carried out after it, once nothing is in the middle of using the map. Not saved:
    // what it rests on (the team dead, the consoles hacked) is found again after a load.
    private SkipGateEnd? pendingEnd;

    public GameComponent_SkipGateMission(Game game)
    {
    }

    public static GameComponent_SkipGateMission Instance => Current.Game.GetComponent<GameComponent_SkipGateMission>();

    public SkipGateState State => state;

    // Ticks until the ship arrives. Only meaningful while it is in flight.
    public int FlightTicksLeft => flight?.TicksLeft ?? 0;

    // The ship beyond the gate. At the mothership it stays until its last pod has been dropped.
    public WorldObject_SkipGateFlight? Flight => flight;

    // Ticks until the mechanoids at the mothership all attack.
    public int CountdownTicksLeft => state == SkipGateState.Countdown ? Mathf.Max(0, countdownEndTick - Find.TickManager.TicksGame) : 0;

    // Everyone who left with the ship.
    public List<Pawn> Crew => crew;

    // Whether any colonist of the team still lives. One who is down still counts.
    public bool TeamAlive => crew.Any(p => p != null && !p.Dead && !p.Destroyed && p.IsColonist);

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
        if (state == SkipGateState.Countdown && Find.TickManager.TicksGame >= countdownEndTick)
        {
            StartFrenzy();
        }
        if ((state == SkipGateState.Countdown || state == SkipGateState.Frenzy) && pendingEnd == null && Find.TickManager.TicksGame % 60 == 0)
        {
            SkipGateSettingsDef? settings = SkipGateSettings.Def;
            if (settings != null && ConsolesHacked >= settings.consoleCount)
            {
                // Found here after a load, or after a hack that reported to nobody.
                StartShutdown();
            }
            else if (MothershipMap == null)
            {
                // The map went some other way (a dev tool, another mod). Those on it were handed to the world, which gives
                // them to another faction; any still aboard the ship would wait for ever. Nobody died there to be named,
                // so the mission ends as one given up.
                pendingEnd = SkipGateEnd.GivenUp;
            }
            else if (!TeamAlive)
            {
                pendingEnd = SkipGateEnd.TeamLost;
            }
        }
        if (state == SkipGateState.Shutdown)
        {
            ShutdownTick();
        }
        if ((state is SkipGateState.Countdown or SkipGateState.Frenzy or SkipGateState.Shutdown) && Find.TickManager.TicksGame % 250 == 0)
        {
            // A mechanoid that turns up later with no orders (one brought back by an apocriton, say) joins the attack.
            // Once the mothership is coming apart they all attack, whether the countdown had run out or not.
            if (state != SkipGateState.Countdown && MothershipMap != null)
            {
                MothershipAssault.Frenzy(MothershipMap);
            }
            // The ship overhead drops the pods. If it is lost with pods still aboard, another takes its place and lets
            // them all go: nobody may be left in the flight.
            Map? map = MothershipMap;
            if (map != null && flight != null && !map.listerThings.AllThings.Any(t => t is SkipGateShipFlyover))
            {
                // One tick short of the end of its pass: on that last tick everything still aboard is let go.
                SpawnFlyover(map, Mathf.Max(0, (SkipGateSettings.Def?.flyoverTicks ?? 1) - 1));
            }
        }
    }

    private void SpawnFlyover(Map map, int ticksDone)
    {
        ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail("BOR_SkipGateShipFlyover");
        if (def == null)
        {
            return;
        }
        SkipGateShipFlyover flyover = (SkipGateShipFlyover)ThingMaker.MakeThing(def);
        flyover.parts = shipParts.ToList();
        flyover.ticksDone = ticksDone;
        GenSpawn.Spawn(flyover, new IntVec3(map.Size.x / 2, 0, SkipGateShipFlyover.DropLineZ(map)), map);
    }

    // The flight is over. The mothership map is made in a loading screen, so this only starts it.
    public void Notify_FlightArrived(WorldObject_SkipGateFlight arrived)
    {
        if (state != SkipGateState.InFlight || arriving)
        {
            return;
        }
        arriving = true;
        pendingArrival = arrived;
    }

    public override void GameComponentUpdate()
    {
        // Set from the tick count every frame: a pause holds the white where it is, and a load finds it again.
        if (state == SkipGateState.Shutdown && SkipGateSettings.Def is { } shutdown)
        {
            MothershipShutdown.ShowVeil(MothershipShutdown.FadeAlpha(ShutdownTicksDone, shutdown));
            // The silence too: it is not saved, and a game loaded in the middle of it would bring the battle music back.
            Find.MusicManagerPlay?.ForceFadeoutAndSilenceFor(60f, 2f, preventDangerTransition: true);
        }
        else
        {
            // However the shutdown ended, the white does not outlast it.
            MothershipShutdown.DropVeil();
        }
        if (pendingEnd is { } how)
        {
            pendingEnd = null;
            EndMission(how);
        }
        if (failedArrivalMap != null && !LongEventHandler.AnyEventNowOrWaiting)
        {
            Map failed = failedArrivalMap;
            failedArrivalMap = null;
            if (Find.Maps.Contains(failed))
            {
                CloseMap(failed);
            }
        }
        // The loading screen is asked for here, after the frame's drawing, and only when no other is waiting. With the
        // world map on screen the game may owe the world a redraw of its own; queued around the arrival, it would try to
        // draw a half-made world.
        if (pendingArrival == null || LongEventHandler.AnyEventNowOrWaiting)
        {
            return;
        }
        WorldObject_SkipGateFlight arrived = pendingArrival;
        pendingArrival = null;
        LongEventHandler.QueueLongEvent(() =>
        {
            try
            {
                Arrive(arrived);
            }
            catch (Exception e)
            {
                Log.Error("[BOR] The Skip Gate ship could not arrive; it will try again tomorrow. " + e);
                arrived.arrivalTick = Find.TickManager.TicksGame + GenDate.TicksPerDay;
            }
            finally
            {
                arriving = false;
            }
        }, "BOR_SkipGate_Generating", false, null);
    }

    private void Arrive(WorldObject_SkipGateFlight arrived)
    {
        SkipGateSettingsDef? settings = SkipGateSettings.Def;
        // With no mechanoids in this world there is no mothership to find.
        Map? map = settings == null || Faction.OfMechanoids == null ? null : SkipGateMothership.GenerateMap();
        if (settings == null || map == null)
        {
            ReturnHome(arrived);
            return;
        }
        try
        {
            // The buildings first: the garrison then takes the room that is left.
            MothershipAssault.SpawnTurrets(map);
            MothershipAssault.SpawnClusterBuildings(map);
            MothershipAssault.SpawnGarrison(map);
        }
        catch
        {
            // The ship tries again later, with a map of its own; this one must not be left behind.
            failedArrivalMap = map;
            throw;
        }
        mothership = map;
        countdownEndTick = Find.TickManager.TicksGame + Mathf.RoundToInt(settings.countdownHours * GenDate.TicksPerHour);
        state = SkipGateState.Countdown;
        SpawnFlyover(map, 0);
        IntVec3 landing = new(map.Size.x / 2, 0, SkipGateShipFlyover.DropLineZ(map));
        CameraJumper.TryJump(new GlobalTargetInfo(landing, map));
        Find.TickManager.Pause();
        Find.LetterStack.ReceiveLetter("BOR_SkipGate_Arrived_Label".Translate(),
            "BOR_SkipGate_Arrived_Text".Translate(CountdownTicksLeft.ToStringTicksToPeriod(), settings.consoleCount), LetterDefOf.ThreatBig,
            new TargetInfo(landing, map));
    }

    // The gate led nowhere: the pods come down at the colony and the mission is over.
    public void ReturnHome(WorldObject_SkipGateFlight arrived)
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
        Find.LetterStack.ReceiveLetter("BOR_SkipGate_TurnedBack_Label".Translate(), "BOR_SkipGate_TurnedBack_Text".Translate(),
            LetterDefOf.NeutralEvent, new TargetInfo(DropCellFinder.TradeDropSpot(home), home));
        Reset();
    }

    // The last pod is out and the flight is gone from the world.
    public void Notify_FlightEmptied()
    {
        flight = null;
    }

    // The ship has flown on past the edge of the mothership and is lost.
    public void Notify_FlyoverDone(Map map)
    {
        Find.LetterStack.ReceiveLetter("BOR_SkipGate_ShipLost_Label".Translate(), "BOR_SkipGate_ShipLost_Text".Translate(),
            LetterDefOf.NeutralEvent, new TargetInfo(new IntVec3(map.Size.x / 2, 0, SkipGateShipFlyover.DropLineZ(map)), map));
    }

    // The mothership map of the mission under way, if the ship has arrived.
    public Map? MothershipMap => mothership != null && Find.Maps.Contains(mothership) ? mothership : null;

    // Counted on the map itself, so there is nothing to keep in step with it.
    public int ConsolesHacked => MothershipMap is { } map ? ConsolesHackedOn(map) : 0;

    public static int ConsolesHackedOn(Map map) => SkipGateMothership.Consoles(map).Count(c => c.TryGetComp<CompHackable>()?.IsHacked == true);

    // Removes a mothership map. If it was on screen, the view goes back to the colony; with none left, to the world.
    private static void CloseMap(Map map)
    {
        bool onScreen = Find.CurrentMap == map;
        PocketMapUtility.DestroyPocketMap(map);
        if (!onScreen)
        {
            return;
        }
        Map? home = Find.AnyPlayerHomeMap ?? Find.Maps.FirstOrDefault();
        if (home != null)
        {
            Current.Game.CurrentMap = home;
        }
        else
        {
            Find.World.renderer.wantedMode = WorldRenderMode.Planet;
        }
    }

    public void Notify_ConsoleHacked(Thing console)
    {
        SkipGateSettingsDef? settings = SkipGateSettings.Def;
        if (settings == null)
        {
            return;
        }
        Map? map = console.MapHeld;
        if (map == null || map != MothershipMap || (state != SkipGateState.Countdown && state != SkipGateState.Frenzy))
        {
            // A console on a map with no mission (made with the dev tool): nothing answers.
            Messages.Message("BOR_SkipGate_ConsoleHacked".Translate(map == null ? 0 : ConsolesHackedOn(map), settings.consoleCount), console,
                MessageTypeDefOf.PositiveEvent);
            return;
        }
        int hacked = ConsolesHacked;
        if (hacked >= settings.consoleCount)
        {
            StartShutdown();
            return;
        }
        float share = hacked >= 1 && hacked <= settings.dropShares.Count ? settings.dropShares[hacked - 1] : 0f;
        MothershipAssault.DropReinforcements(map, console, share);
        Find.LetterStack.ReceiveLetter("BOR_SkipGate_Drop_Label".Translate(), "BOR_SkipGate_Drop_Text".Translate(hacked, settings.consoleCount),
            LetterDefOf.ThreatBig, new TargetInfo(console.Position, map));
    }

    // The countdown has run out: every mechanoid at the mothership attacks, and none will fall back.
    public void StartFrenzy()
    {
        if (state != SkipGateState.Countdown)
        {
            return;
        }
        state = SkipGateState.Frenzy;
        Map? map = MothershipMap;
        if (map == null)
        {
            return;
        }
        MothershipAssault.Frenzy(map);
        Find.LetterStack.ReceiveLetter("BOR_SkipGate_Frenzy_Label".Translate(), "BOR_SkipGate_Frenzy_Text".Translate(), LetterDefOf.ThreatBig,
            new TargetInfo(map.Center, map));
    }

    // Ticks since the last console was hacked. 0 when the mothership is not shutting down.
    public int ShutdownTicksDone => state == SkipGateState.Shutdown ? Mathf.Max(0, Find.TickManager.TicksGame - shutdownStartTick) : 0;

    // Every console is hacked: the mothership comes apart over the next seconds, and then the mission is over. The hack
    // ends inside the hacker's own job, so nothing blows up here; the first blast is on the next tick.
    public void StartShutdown()
    {
        if (SkipGateSettings.Def == null || (state != SkipGateState.Countdown && state != SkipGateState.Frenzy))
        {
            return;
        }
        state = SkipGateState.Shutdown;
        shutdownStartTick = Find.TickManager.TicksGame;
        Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
        Find.MusicManagerPlay?.ForceFadeoutAndSilenceFor(60f, 2f, preventDangerTransition: true);
        Map? map = MothershipMap;
        // From the world map too, which may have the mothership behind it as the current map.
        if (map != null && (Find.CurrentMap != map || WorldRendererUtility.WorldSelected))
        {
            Pawn? someone = crew.FirstOrDefault(p => p != null && !p.Dead && p.Spawned && p.Map == map);
            CameraJumper.TryJump(new GlobalTargetInfo(someone?.Position ?? map.Center, map));
        }
    }

    private void ShutdownTick()
    {
        SkipGateSettingsDef? settings = SkipGateSettings.Def;
        Map? map = MothershipMap;
        if (settings == null)
        {
            return;
        }
        if (map == null)
        {
            // The map went some other way, by a dev tool or another mod. Nothing is left to blow up, and the mission
            // must still end: left as it is, the screen would go white and stay white.
            pendingEnd ??= SkipGateEnd.Won;
            return;
        }
        if (Find.TickManager.CurTimeSpeed > TimeSpeed.Normal)
        {
            Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
        }
        int done = ShutdownTicksDone;
        if (done >= settings.shutdownTicks)
        {
            // Not saved: a save made on the last tick finds its way here again.
            pendingEnd ??= SkipGateEnd.Won;
            return;
        }
        int interval = Mathf.Max(1, settings.shutdownBlastInterval);
        if (done >= 1 && (done - 1) % interval == 0)
        {
            MothershipShutdown.Blast(map, MothershipShutdown.BlastCell(map, (done - 1) / interval, crew));
        }
    }

    // The team's humans, for the letters: those still alive, or those who are not.
    public string TeamNames(bool alive) => crew.Where(p => p != null && p.RaceProps.Humanlike && p.Faction == Faction.OfPlayer && p.Dead != alive)
        .Select(p => p.LabelShortCap).ToCommaList(useAnd: true);

    // The mission at the mothership is over. Whoever the colony still has there dies, the map closes, and what the
    // mainframe learned stays, so another ship can be sent. Must not be called from inside a map's tick.
    public void EndMission(SkipGateEnd how)
    {
        // A win comes only at the end of the shutdown, and from then on the team can neither lose nor give up.
        if (how == SkipGateEnd.Won ? state != SkipGateState.Shutdown : state != SkipGateState.Countdown && state != SkipGateState.Frenzy)
        {
            return;
        }
        Map? map = MothershipMap;
        // Written while the team's list and the maps are still there to be read.
        string? credits = how == SkipGateEnd.Won ? SkipGateUtility.VictoryCredits(this) : null;
        List<Pawn> doomed = new();
        if (map != null)
        {
            // Spawned, carried, or still in a pod on its way down.
            doomed.AddRange(map.mapPawns.AllPawns.Where(p => p.Faction == Faction.OfPlayer || p.HostFaction == Faction.OfPlayer));
        }
        if (flight != null)
        {
            // Not dropped yet.
            doomed.AddRange(flight.Pods.SelectMany(pod => pod.innerContainer.OfType<Pawn>()));
        }
        foreach (Pawn pawn in doomed.Distinct().ToList())
        {
            if (!pawn.Dead && !pawn.Destroyed)
            {
                // One pawn the game cannot kill must not leave the mission half ended, to be ended again every frame.
                try
                {
                    pawn.Kill(null);
                }
                catch (Exception e)
                {
                    Log.Error($"[BOR] {pawn.LabelShort} could not be killed with the mothership. " + e);
                }
            }
        }
        string names = TeamNames(alive: false);
        try
        {
            if (flight != null && !flight.Destroyed)
            {
                flight.Destroy();
            }
            if (map != null)
            {
                CloseMap(map);
            }
        }
        catch (Exception e)
        {
            Log.Error("[BOR] The mothership could not be closed cleanly. " + e);
        }
        Reset();
        switch (how)
        {
            case SkipGateEnd.TeamLost:
                Find.LetterStack.ReceiveLetter("BOR_SkipGate_Lost_Label".Translate(), "BOR_SkipGate_Lost_Text".Translate(names), LetterDefOf.NegativeEvent);
                break;
            case SkipGateEnd.GivenUp:
                Find.LetterStack.ReceiveLetter("BOR_SkipGate_GivenUp_Label".Translate(), "BOR_SkipGate_GivenUp_Text".Translate(), LetterDefOf.NegativeEvent);
                break;
            default:
                Win(credits ?? "");
                break;
        }
    }

    // The mothership is gone and the team with it. The mechanoids shut down everywhere, as Odyssey's cerebrex core does
    // it; the colony's own are not of that faction and keep working. The credits clear the white screen themselves.
    private void Win(string credits)
    {
        state = SkipGateState.Won;
        try
        {
            if (Faction.OfMechanoids != null)
            {
                Faction.OfMechanoids.deactivated = true;
            }
            // Odyssey's gravship scenario sends its raids whether the faction is switched off or not; the core calls
            // them off when it is destroyed, and so does this.
            foreach (ScenPart_PursuingMechanoids pursuit in Find.Scenario.AllParts.OfType<ScenPart_PursuingMechanoids>())
            {
                pursuit.Notify_QuestCompleted();
            }
            ThoughtDef? memory = DefDatabase<ThoughtDef>.GetNamedSilentFail("BOR_SkipGate_MechSlayers");
            if (memory != null)
            {
                foreach (Pawn pawn in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction)
                {
                    pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(memory);
                }
            }
        }
        catch (Exception e)
        {
            // The credits must still come: they are what takes the white off the screen.
            Log.Error("[BOR] The Skip Gate win could not be finished cleanly. " + e);
        }
        GameVictoryUtility.ShowCredits(credits, SongDefOf.EndCreditsSong, exitToMainMenu: false);
    }

    // One of the mothership's mechanoids is dead. While they still hold their posts, each death brings the attack closer.
    public void Notify_MechanoidDied(Pawn mechanoid)
    {
        SkipGateSettingsDef? settings = SkipGateSettings.Def;
        if (settings == null || state != SkipGateState.Countdown)
        {
            return;
        }
        countdownEndTick -= Mathf.RoundToInt(settings.hoursPerKill * GenDate.TicksPerHour);
    }

    public void Reset()
    {
        state = SkipGateState.None;
        crew = new List<Pawn>();
        shipParts = new List<SkipGateShipPart>();
        flight = null;
        mothership = null;
        countdownEndTick = 0;
        shutdownStartTick = 0;
        pendingEnd = null;
    }

    // Dev: the ship arrives at the next tick of the flight.
    public void DebugArriveNow()
    {
        if (flight != null)
        {
            flight.arrivalTick = Find.TickManager.TicksGame;
        }
    }

    // Dev: the countdown runs out at the next tick.
    public void DebugEndCountdown()
    {
        if (state == SkipGateState.Countdown)
        {
            countdownEndTick = Find.TickManager.TicksGame + 1;
        }
    }

    // Dev: drops the mission where it stands. Whoever is in flight or at the mothership is lost with it.
    public void DebugReset()
    {
        if (flight != null && !flight.Destroyed)
        {
            flight.Destroy();
        }
        Map? map = MothershipMap;
        if (map != null)
        {
            PocketMapUtility.DestroyPocketMap(map);
        }
        if (state == SkipGateState.Shutdown)
        {
            ScreenFader.SetColor(Color.clear);
        }
        Reset();
    }

    public override void FinalizeInit()
    {
        // A flight or a mothership that did not load (their defs are gone when Ideology or Biotech is switched off)
        // leaves nothing to wait for.
        bool atMothership = state is SkipGateState.Countdown or SkipGateState.Frenzy or SkipGateState.Shutdown;
        if (atMothership && mothership == null)
        {
            // A save from before the map was kept by reference.
            mothership = Find.Maps.FirstOrDefault(SkipGateMothership.IsMothership);
        }
        // A mission that was won has no ship and no map left to look for.
        if (state != SkipGateState.None && state != SkipGateState.Won && (atMothership ? MothershipMap == null : flight == null))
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
        // The dead count as destroyed, and the team's fallen must still be named after a load: saved as a pawn's
        // relations save theirs. One the game has thrown away altogether cannot be found again, and is left out.
        List<Pawn> savedCrew = Scribe.mode == LoadSaveMode.Saving ? crew.Where(p => p != null && !p.Discarded).ToList() : crew;
        Scribe_Collections.Look(ref savedCrew, "borSkipGateCrew", saveDestroyedThings: true, LookMode.Reference);
        if (Scribe.mode != LoadSaveMode.Saving)
        {
            crew = savedCrew;
        }
        Scribe_Collections.Look(ref shipParts, "borSkipGateShipParts", LookMode.Deep);
        Scribe_References.Look(ref flight, "borSkipGateFlight");
        Scribe_References.Look(ref mothership, "borSkipGateMap");
        Scribe_Values.Look(ref launchingUntilTick, "borSkipGateLaunchUntil");
        Scribe_Values.Look(ref countdownEndTick, "borSkipGateCountdownEnd");
        Scribe_Values.Look(ref shutdownStartTick, "borSkipGateShutdownStart");
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            crew ??= new List<Pawn>();
            crew.RemoveAll(p => p == null);
            shipParts ??= new List<SkipGateShipPart>();
            shipParts.RemoveAll(p => p?.def == null);
        }
    }
}
