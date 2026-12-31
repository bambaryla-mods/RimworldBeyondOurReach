#if DEBUG
using System.Text;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// Scripted in-game checks for the Skip Gate mission. Debug builds only, so it is never in the released assembly.
// Start the game with -quicktest -borselftest -borselftestout=<file>: once the test map is up it runs every check,
// writes one PASS/FAIL line each plus any errors the game logged, and quits. -borselftestexpect=inactive is for a mod
// list without Ideology or Biotech, where the feature must be absent. -borselfteststop=<name> ends the test at the stop
// point of that name instead ("arrival": the ship has just reached the mothership): the report so far is written and
// the game is left running, paused, for a person to play on from there.
public class GameComponent_SkipGateSelfTest : GameComponent
{
    private sealed class TestStep
    {
        public string name = "";
        public Func<string?>? check;
        public Func<bool>? until;
        public int maxTicks;
        public int deadline = -1;
        public Func<string>? detail;
    }

    private readonly List<TestStep> steps = new();
    // Static: the report and the stage outlive the game instance when the test loads a save.
    private static readonly StringBuilder report = new();
    private static int stage;
    private int next;
    private int waitUntilTick;
    private int waitFrames;
    private int frames;
    private int nextClearTick;
    private int noMapFrames;
    private const int NoMapFrameLimit = 600;
    private bool done;

    // Set once the test has handed the game over at a stop point: from then on it does nothing, in this game or in one
    // loaded later.
    private static bool stopped;

    private static bool Requested => GenCommandLine.CommandLineArgPassed("borselftest") && !stopped;

    private static bool ExpectActive =>
        !GenCommandLine.TryGetCommandLineArg("borselftestexpect", out string value) || value != "inactive";

    public GameComponent_SkipGateSelfTest(Game game)
    {
        if (Requested && GenCommandLine.TryGetCommandLineArg("borselftestonly", out string only) && only == "darkness")
        {
            DarknessSelfTest.Add(this, stage);
        }
        else if (Requested && GenCommandLine.TryGetCommandLineArg("borselftestonly", out only) && only == "umbralresearch")
        {
            UmbralResearchSelfTest.Add(this, ExpectActive, stage);
        }
        else if (Requested && GenCommandLine.TryGetCommandLineArg("borselftestonly", out only) && only == "mirror")
        {
            MirrorHealingSelfTest.Add(this, stage);
        }
        else if (Requested && GenCommandLine.TryGetCommandLineArg("borselftestonly", out only) && only == "linkables")
        {
            LinkablesSelfTest.Add(this);
        }
        else if (Requested && GenCommandLine.TryGetCommandLineArg("borselftestonly", out only) && only == "warconsole")
        {
            WarConsoleSelfTest.Add(this);
        }
        else if (Requested)
        {
            SkipGateSelfTestSteps.Add(this, ExpectActive, stage);
        }
    }

    // Passes when the check returns null; anything else is the failure text.
    public void Step(string name, Func<string?> check) => steps.Add(new TestStep { name = name, check = check });

    // Lets the game run until the condition holds; fails after maxTicks.
    public void Until(string name, int maxTicks, Func<bool> condition, Func<string>? detail = null) =>
        steps.Add(new TestStep { name = name, until = condition, maxTicks = maxTicks, detail = detail });

    // Lets this many frames be drawn before the next step; works while a window has the game paused.
    public void Frames(int count) => steps.Add(new TestStep { check = () =>
    {
        waitFrames = count;
        return null;
    } });

    // Saves the game, loads that save and carries on with the after-reload steps in the new game instance.
    public void Reload(string saveName) => steps.Add(new TestStep { check = () =>
    {
        GameDataSaveLoader.SaveGame(saveName);
        stage++;
        done = true;
        GameDataSaveLoader.LoadGame(saveName);
        return null;
    } });

    // Saves what is on screen next to the result file, for a person to look at.
    public void Shot(string name)
    {
        steps.Add(new TestStep { check = () =>
        {
            if (GenCommandLine.TryGetCommandLineArg("borselftestout", out string path))
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(Path.GetDirectoryName(path)!, name + ".png"));
            }
            return null;
        } });
        Frames(5);
    }

    // A place where a person can take the game over: see -borselfteststop above.
    public void StopPoint(string name) => steps.Add(new TestStep { check = () =>
    {
        if (GenCommandLine.TryGetCommandLineArg("borselfteststop", out string at) && at == name)
        {
            report.AppendLine("STOPPED at " + name + ": the game is left running");
            Finish(false);
            stopped = true;
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        }
        return null;
    } });

    // Open floor around the map's center. The map is random: rock or water there can keep pawns from what a test places.
    public void ClearGround(int radius) => Step("", () =>
    {
        Map map = Find.CurrentMap;
        foreach (IntVec3 cell in CellRect.CenteredOn(map.Center, radius).ClipInsideMap(map))
        {
            foreach (Thing thing in cell.GetThingList(map).Where(t => t is not Pawn && t.def.destroyable).ToList())
            {
                thing.Destroy();
            }
            map.roofGrid.SetRoof(cell, null);
            map.terrainGrid.SetTerrain(cell, TerrainDefOf.Concrete);
            map.fogGrid.Unfog(cell);
        }
        return null;
    });

    // Lets the game run for this many ticks before the next step.
    public void Wait(int ticks) => steps.Add(new TestStep { check = () =>
    {
        waitUntilTick = Find.TickManager.TicksGame + ticks;
        return null;
    } });

    // The colony's map is random and the storyteller is running: an ancient danger opened by the test's building work,
    // or a raid, has killed the test's colony before. The mothership's map is left alone: its mechanoids are the test.
    private void ClearColonyOfThreats()
    {
        if (Find.TickManager.TicksGame < nextClearTick)
        {
            return;
        }
        nextClearTick = Find.TickManager.TicksGame + 60;
        foreach (Map map in Find.Maps.Where(m => m.IsPlayerHome && !SkipGateMothership.IsMothership(m)))
        {
            // Not the map's own list of pawns: the game keeps the inactive ones of an ancient danger off it, and so
            // forgets them when the map is removed, which it then logs as an error.
            foreach (Pawn pawn in map.listerThings.ThingsInGroup(ThingRequestGroup.Pawn).OfType<Pawn>().Where(SkipGateSelfTestSteps.ColonyThreat).ToList())
            {
                pawn.Destroy();
            }
        }
    }

    public override void GameComponentUpdate()
    {
        // The first frames belong to map generation and the letters it sends. After a reload there is nothing to wait for,
        // and waiting would let a ship that was saved in mid-air fly on unobserved.
        if (!Requested || done)
        {
            return;
        }
        ClearColonyOfThreats();
        if (Find.CurrentMap == null && !SkipGateSelfTestSteps.AllowNoMap)
        {
            // No step can go on without a map, and none is coming: say so instead of waiting for ever.
            if (++noMapFrames >= NoMapFrameLimit)
            {
                report.AppendLine("FAIL the test was left without a map to work on, at step " + next + " of stage " + stage
                    + (next < steps.Count && steps[next].name != "" ? " (" + steps[next].name + ")" : ""));
                Finish();
            }
            return;
        }
        noMapFrames = 0;
        if (++frames < (stage == 0 ? 120 : 10))
        {
            return;
        }
        if (waitFrames > 0)
        {
            waitFrames--;
            return;
        }
        if (Find.TickManager.TicksGame < waitUntilTick)
        {
            Find.TickManager.CurTimeSpeed = TimeSpeed.Ultrafast;
            return;
        }
        if (next >= steps.Count)
        {
            Finish();
            return;
        }
        TestStep step = steps[next];
        string? failure;
        try
        {
            if (step.until != null)
            {
                if (step.deadline < 0)
                {
                    step.deadline = Find.TickManager.TicksGame + step.maxTicks;
                }
                if (step.until())
                {
                    failure = null;
                }
                else if (Find.TickManager.TicksGame < step.deadline)
                {
                    Find.TickManager.CurTimeSpeed = TimeSpeed.Ultrafast;
                    return;
                }
                else
                {
                    failure = "still not true after " + step.maxTicks + " ticks" + (step.detail == null ? "" : "; " + step.detail());
                }
            }
            else
            {
                failure = step.check!();
            }
        }
        catch (Exception e)
        {
            failure = "threw " + e.GetType().Name + ": " + e.Message + " at " + e.StackTrace?.Split('\n').FirstOrDefault()?.Trim();
        }
        next++;
        if (step.name != "")
        {
            report.AppendLine(failure == null ? "PASS " + step.name : "FAIL " + step.name + ": " + failure);
        }
    }

    // Errors a step sets off on purpose. Any other logged error fails the run.
    public static readonly List<string> ExpectedErrors = new();

    private void Finish(bool shutDown = true)
    {
        done = true;
        foreach (LogMessage m in Log.Messages)
        {
            if (m.type == LogMessageType.Error && ExpectedErrors.Any(m.text.Contains))
            {
                report.AppendLine("expected error: " + m.text.Split('\n')[0]);
            }
            else if (m.type == LogMessageType.Error)
            {
                report.AppendLine("LOGGED ERROR: " + m.text);
            }
            else if (m.type == LogMessageType.Warning && !m.text.StartsWith("Mod "))
            {
                // Shown for a person to judge; warnings alone do not fail the run.
                report.AppendLine("logged warning: " + m.text.Split('\n')[0]);
            }
        }
        report.AppendLine("log messages kept: " + Log.Messages.Count());
        report.AppendLine("END");
        if (GenCommandLine.TryGetCommandLineArg("borselftestout", out string path))
        {
            File.WriteAllText(path, report.ToString());
        }
        if (shutDown)
        {
            Root.Shutdown();
        }
    }
}

public static partial class SkipGateSelfTestSteps
{
    private static Map Map => Find.CurrentMap;

    // What would kill the test's colony if left on its map: the sleepers of an ancient danger or an insect hive on the
    // random map, a raid from the storyteller, an animal turned manhunter. A prisoner of the colony is not one.
    public static bool ColonyThreat(Pawn p) => p.Faction != Faction.OfPlayer && !p.IsPrisonerOfColony
        && (p.Faction?.HostileTo(Faction.OfPlayer) == true || p.HostileTo(Faction.OfPlayer));

    // Colonists who get tired or hungry drop the job a check is waiting on.
    private static void KeepFresh()
    {
        foreach (Pawn pawn in Map.mapPawns.FreeColonistsSpawned)
        {
            foreach (Need need in pawn.needs.AllNeeds)
            {
                need.CurLevel = need.MaxLevel;
            }
        }
    }

    // Research speed sets how long an analysis takes, so the test colonist gets a fixed skill.
    private static Pawn Researcher
    {
        get
        {
            Pawn? pawn = Map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => !StatDefOf.ResearchSpeed.Worker.IsDisabledFor(p) && !p.Downed);
            // A random start can hand out three colonists who all refuse to research: then one who can joins.
            for (int i = 0; pawn == null && i < 40; i++)
            {
                Pawn made = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
                if (StatDefOf.ResearchSpeed.Worker.IsDisabledFor(made))
                {
                    made.Destroy();
                    continue;
                }
                pawn = (Pawn)GenSpawn.Spawn(made, CellFinder.RandomClosewalkCellNear(Map.Center, Map, 12), Map);
            }
            if (pawn == null)
            {
                throw new System.InvalidOperationException("no colonist can research");
            }
            pawn.skills.GetSkill(SkillDefOf.Intellectual).Level = 10;
            return pawn;
        }
    }

    private static ThingDef Def(string name) => DefDatabase<ThingDef>.GetNamed(name);

    // A clear spot near the colonists for a thing of this size, with a cell of room around it.
    private static IntVec3 FreeSpot(IntVec2 size)
    {
        IntVec3 origin = Map.mapPawns.FreeColonistsSpawned.First().Position;
        foreach (IntVec3 c in GenRadial.RadialCellsAround(origin, 40f, true))
        {
            CellRect rect = GenAdj.OccupiedRect(c, Rot4.North, size).ExpandedBy(1);
            if (rect.InBounds(Map) && rect.Cells.All(x => x.Standable(Map) && x.GetEdifice(Map) == null && x.GetFirstPawn(Map) == null
                && x.GetFirstItem(Map) == null && !x.Fogged(Map)))
            {
                return c;
            }
        }
        throw new InvalidOperationException("no free spot of " + size);
    }

    private static Thing Build(string defName, ThingDef? stuff = null)
    {
        ThingDef def = Def(defName);
        Thing thing = ThingMaker.MakeThing(def, def.MadeFromStuff ? stuff ?? GenStuff.DefaultStuffFor(def) : null);
        thing.SetFactionDirect(Faction.OfPlayer);
        return GenSpawn.Spawn(thing, FreeSpot(def.size), Map, Rot4.North);
    }

    private static Corpse KillOne(string raceDefName)
    {
        PawnKindDef kind = DefDatabase<PawnKindDef>.AllDefs.First(k => k.race?.defName == raceDefName);
        Pawn pawn = PawnGenerator.GeneratePawn(kind, Faction.OfMechanoids);
        GenSpawn.Spawn(pawn, FreeSpot(new IntVec2(3, 3)), Map);
        pawn.Kill(null);
        return pawn.Corpse ?? throw new InvalidOperationException(raceDefName + " left no corpse");
    }

    public static void Add(GameComponent_SkipGateSelfTest t, bool expectActive, int stage)
    {
        // Each save and load in the middle of the test moves on to the next of these.
        Action<GameComponent_SkipGateSelfTest>[] afterReload = { AfterLaunchReload, AfterReload, AfterFlyoverReload, AfterCountdownReload, AfterFrenzyReload, AfterShutdownReload, AfterWonReload };
        if (stage >= 1)
        {
            afterReload[stage - 1](t);
            return;
        }
        // The harness keeps the colony's map clear of whatever would kill the colony (see ColonyThreat). This shows it does,
        // for a mechanoid that turns up in the middle of the run and is asleep.
        Pawn? sleeper = null;
        t.Step("a sleeping mechanoid on the colony's map counts as a threat to the test's colony", () =>
        {
            sleeper = PawnGenerator.GeneratePawn(PawnKindDef.Named("Mech_Scyther"), Faction.OfMechanoids);
            GenSpawn.Spawn(sleeper, FreeSpot(new IntVec2(3, 3)), Map);
            Verse.AI.Group.LordMaker.MakeNewLord(Faction.OfMechanoids, new LordJob_SleepThenAssaultColony(Faction.OfMechanoids, false), Map, new[] { sleeper });
            CompCanBeDormant? dormant = sleeper.TryGetComp<CompCanBeDormant>();
            dormant?.ToSleep();
            return dormant?.Awake == false && ColonyThreat(sleeper) ? null : $"asleep {dormant?.Awake == false}, a threat {ColonyThreat(sleeper)}";
        });
        Pawn? unlisted = null;
        t.Step("so does one the game keeps off the map's list of pawns, as it does those of an ancient danger", () =>
        {
            unlisted = PawnGenerator.GeneratePawn(PawnKindDef.Named("Mech_Militor"), Faction.OfMechanoids);
            unlisted.mindState.Active = false;
            GenSpawn.Spawn(unlisted, FreeSpot(new IntVec2(3, 3)), Map);
            bool listed = Map.mapPawns.AllPawnsSpawned.Contains(unlisted);
            return unlisted.Spawned && !listed && ColonyThreat(unlisted) ? null : $"spawned {unlisted.Spawned}, on the map's list {listed}, a threat {ColonyThreat(unlisted)}";
        });
        t.Wait(150);
        t.Step("hostile creatures that turn up on the colony's map are taken off it, sleeping and unlisted ones too", () =>
        {
            if (sleeper!.Destroyed && unlisted!.Destroyed)
            {
                return null;
            }
            string left = $"left there: the sleeping scyther {!sleeper.Destroyed}, the unlisted militor {!unlisted!.Destroyed}";
            foreach (Pawn pawn in new[] { sleeper, unlisted }.Where(p => !p.Destroyed))
            {
                pawn.Destroy();
            }
            return left;
        });
        Tracker(t, expectActive);
        Findings(t, expectActive);
        Mainframe(t, expectActive);
        Mothership(t, expectActive);
        Ship(t, expectActive);
    }

    private static void Tracker(GameComponent_SkipGateSelfTest t, bool expectActive)
    {
        t.Step("settings def " + (expectActive ? "loaded" : "absent"), () =>
            SkipGateSettings.Active == expectActive ? null : "Active = " + SkipGateSettings.Active);
        t.Step("mission tracker exists and is idle", () =>
            GameComponent_SkipGateMission.Instance?.State == SkipGateState.None ? null : "state " + GameComponent_SkipGateMission.Instance?.State);
        t.Step("no finding on a new colony", () =>
            Enum.GetValues<SkipGateFinding>().Any(GameComponent_SkipGateMission.HasFinding) ? "a finding is already known" : null);
        t.Step("trail is not cold while mechanoids are active", () => GameComponent_SkipGateMission.TrailCold ? "TrailCold" : null);
        if (!expectActive)
        {
            // Every part of the mission asks for the settings def, many times a second; without it, nobody should go
            // through the whole def database each time to find it is still not there.
            t.Step("without the feature the settings def is not looked for again once it was found missing", () =>
            {
                bool absent = SkipGateSettings.Def == null;
                bool remembered = HarmonyLib.Traverse.Create(typeof(SkipGateSettings)).Field<bool>("missing").Value;
                return absent && remembered ? null : $"absent {absent}, the miss remembered {remembered}";
            });
            return;
        }
        t.Step("settings name the three bosses", () =>
        {
            foreach (SkipGateFinding f in Enum.GetValues<SkipGateFinding>())
            {
                if (GameComponent_SkipGateMission.CorpseDef(f) == null)
                {
                    return "no corpse def for " + f;
                }
            }
            return null;
        });
    }

    private static void Findings(GameComponent_SkipGateSelfTest t, bool expectActive)
    {
        ResearchProjectDef? Research() => DefDatabase<ResearchProjectDef>.GetNamedSilentFail("BOR_Research_SolarDropPods");
        // Without Biotech the boss corpses do not exist at all.
        CompProperties_CompAnalyzableUnlockResearch? Props(string corpse) =>
            DefDatabase<ThingDef>.GetNamedSilentFail(corpse)?.GetCompProperties<CompProperties_CompAnalyzableUnlockResearch>();

        if (!expectActive)
        {
            t.Step("without the feature, boss corpses are plain and the research is absent", () =>
                Props("Corpse_Mech_Diabolus") != null ? "diabolus corpse is analyzable"
                : Research() != null ? "research def is loaded" : null);
            return;
        }

        t.Step("the three boss corpses carry their analysis", () =>
        {
            (string corpse, int id)[] expected =
                { ("Corpse_Mech_Diabolus", 839427201), ("Corpse_Mech_Warqueen", 839427202), ("Corpse_Mech_Apocriton", 839427203) };
            foreach ((string corpse, int id) in expected)
            {
                CompProperties_CompAnalyzableUnlockResearch? p = Props(corpse);
                if (p == null)
                {
                    return corpse + " has no analysis";
                }
                if (p.analysisID != id || p.destroyedOnAnalyzed || p.requiresMechanitor || !Mathf.Approximately(p.analysisDurationHours, 4f))
                {
                    return corpse + $": id {p.analysisID}, destroyed {p.destroyedOnAnalyzed}, mechanitor {p.requiresMechanitor}, hours {p.analysisDurationHours}";
                }
                if (Def(corpse).GetModExtension<DefModExtension_AnalysisBench>()?.benches.Contains(Def("BOR_Research_Unlocker_I")) != true)
                {
                    return corpse + " is not tied to the solar array";
                }
                foreach (string? s in new[] { p.activateLabelString, p.activateDescString, p.jobString, p.guiLabelString, p.inspectString,
                             p.completedLetterLabel, p.completedLetter })
                {
                    if (s.NullOrEmpty() || s!.StartsWith("BOR_SkipGate"))
                    {
                        return corpse + " has a missing text: " + s;
                    }
                }
            }
            return null;
        });
        t.Step("a centipede corpse has no analysis", () => Props("Corpse_Mech_CentipedeBlaster") == null ? null : "it has");
        t.Step("solar drop pod research is locked behind the diabolus", () =>
        {
            ResearchProjectDef? r = Research();
            if (r == null)
            {
                return "no research def";
            }
            if (r.requiredAnalyzed?.Contains(Def("Corpse_Mech_Diabolus")) != true)
            {
                return "does not require the diabolus corpse";
            }
            return r.AnalyzedThingsRequirementsMet ? "already unlocked" : null;
        });

        Corpse? corpse = null;
        Thing? array = null;
        Pawn? researcher = null;
        CompAnalyzableUnlockResearch Comp() => corpse!.GetComp<CompAnalyzableUnlockResearch>();
        void KeepPowered()
        {
            CompPowerTrader? power = array?.TryGetComp<CompPowerTrader>();
            if (power != null && !power.PowerOn)
            {
                power.PowerOn = true;
            }
        }

        t.Step("with no solar array the analysis is refused", () =>
        {
            corpse = KillOne("Mech_Diabolus");
            researcher = Researcher;
            if (Comp() == null)
            {
                return "the corpse has no analysis comp";
            }
            // A killed enemy's corpse starts forbidden, and the game refuses orders on forbidden things: allow it, as a player would.
            corpse.SetForbidden(false);
            AcceptanceReport report = Comp().CanInteract(researcher);
            return report.Accepted ? "accepted" : report.Reason == "NoResearchBench".Translate() ? null : "refused for another reason: " + report.Reason;
        });
        t.Step("with a powered solar array a colonist takes the analysis job", () =>
        {
            DebugSettings.unlimitedPower = true;
            array = Build("BOR_Research_Unlocker_I");
            KeepPowered();
            AcceptanceReport report = Comp().CanInteract(researcher);
            if (!report.Accepted)
            {
                return "refused: " + report.Reason;
            }
            Comp().OrderForceTarget(researcher);
            return researcher!.CurJobDef == JobDefOf.AnalyzeItem ? null : "job is " + researcher.CurJobDef;
        });
        t.Until("the colonist finishes and the drop pod finding is recorded", 40000, () =>
        {
            KeepPowered();
            KeepFresh();
            if (researcher!.CurJobDef != JobDefOf.AnalyzeItem && !GameComponent_SkipGateMission.HasFinding(SkipGateFinding.DropPods))
            {
                Comp().OrderForceTarget(researcher);
            }
            return GameComponent_SkipGateMission.HasFinding(SkipGateFinding.DropPods);
        }, () => $"researcher job {researcher?.CurJobDef}, downed {researcher?.Downed}, mental {researcher?.MentalStateDef}, array power {array?.TryGetComp<CompPowerTrader>()?.PowerOn}, corpse at {corpse?.PositionHeld} held by {corpse?.ParentHolder}");
        t.Step("the corpse is kept, the research opens and the letter arrives", () =>
        {
            if (corpse!.Destroyed)
            {
                return "corpse destroyed";
            }
            if (!Research()!.AnalyzedThingsRequirementsMet)
            {
                return "research still locked";
            }
            string label = "BOR_SkipGate_Found_DropPods_Label".Translate();
            List<string> labels = Find.LetterStack.LettersListForReading.Select(l => l.Label.ToString()).ToList();
            return labels.Contains(label) ? null : "no letter labelled " + label + "; letters: " + string.Join(" | ", labels);
        });
        t.Step("the same corpse cannot be analyzed twice", () => Comp().CanInteract(researcher).Accepted ? "accepted again" : null);
        t.Step("war queen and apocriton corpses give the other two findings", () =>
        {
            KillOne("Mech_Warqueen").GetComp<CompAnalyzableUnlockResearch>().OnAnalyzed(researcher);
            if (!GameComponent_SkipGateMission.HasFinding(SkipGateFinding.Mothership) || GameComponent_SkipGateMission.HasFinding(SkipGateFinding.SkipGate))
            {
                return "war queen did not give exactly the mothership";
            }
            KillOne("Mech_Apocriton").GetComp<CompAnalyzableUnlockResearch>().OnAnalyzed(researcher);
            return GameComponent_SkipGateMission.HasFinding(SkipGateFinding.SkipGate) ? null : "apocriton did not give the Skip Gate";
        });
    }
    private static void Mainframe(GameComponent_SkipGateSelfTest t, bool expectActive)
    {
        Thing? array = null;
        Pawn? talker = null;
        Command? Talk() => array!.GetGizmos().OfType<Command>().FirstOrDefault(c => c.defaultLabel == "BOR_SkipGate_Talk_Label".Translate());

        if (!expectActive)
        {
            t.Step("without the feature, the array has no mainframe", () =>
                Build("BOR_Research_Unlocker_I").TryGetComp<CompMainframe>() == null ? null : "it has");
            return;
        }

        t.Step("forgetting the findings clears all three and the first talk", () =>
        {
            GameComponent_SkipGateMission.Instance.firstTalkDone = true;
            CompMainframe.ForgetFindings();
            return Enum.GetValues<SkipGateFinding>().Any(GameComponent_SkipGateMission.HasFinding) ? "a finding is still known"
                : GameComponent_SkipGateMission.Instance.firstTalkDone ? "first talk still marked done" : null;
        });
        t.Step("the launch needs the mothership and the Skip Gate, not the drop pods", () =>
        {
            if (SkipGateUtility.LaunchMissing().Count() != 2)
            {
                return "with nothing found: " + SkipGateUtility.LaunchMissing().Count() + " lines";
            }
            CompMainframe.GrantFinding(SkipGateFinding.DropPods);
            if (!GameComponent_SkipGateMission.HasFinding(SkipGateFinding.DropPods) || SkipGateUtility.LaunchMissing().Count() != 2)
            {
                return "after granting drop pods: " + SkipGateUtility.LaunchMissing().Count() + " lines";
            }
            CompMainframe.GrantFinding(SkipGateFinding.Mothership);
            if (SkipGateUtility.LaunchMissing().Count() != 1)
            {
                return "after granting the mothership: " + SkipGateUtility.LaunchMissing().Count() + " lines";
            }
            CompMainframe.GrantFinding(SkipGateFinding.SkipGate);
            return SkipGateUtility.LaunchMissing().Any() ? "still missing: " + SkipGateUtility.LaunchMissing().First() : null;
        });
        t.Step("a powered array offers the talk button; unpowered, it is greyed out", () =>
        {
            CompMainframe.ForgetFindings();
            array = Map.listerBuildings.AllBuildingsColonistOfDef(Def("BOR_Research_Unlocker_I")).First();
            DebugSettings.unlimitedPower = true;
            CompPowerTrader power = array.TryGetComp<CompPowerTrader>();
            power.PowerOn = true;
            Command? talk = Talk();
            if (talk == null)
            {
                return "no button";
            }
            if (talk.Disabled)
            {
                return "disabled while powered: " + talk.disabledReason;
            }
            power.PowerOn = false;
            bool greyed = Talk()?.Disabled == true;
            power.PowerOn = true;
            return greyed ? null : "not disabled without power";
        });
        t.Step("a colonist is sent to talk", () =>
        {
            JobDef? job = DefDatabase<JobDef>.GetNamedSilentFail("BOR_TalkToMainframe");
            if (job == null)
            {
                return "no job def";
            }
            talker = Researcher;
            // The test array stands alone with no power net, so the game switches it off again between frames.
            array!.TryGetComp<CompPowerTrader>().PowerOn = true;
            // The game may put a one-tick wait in front of an ordered job, so the order being accepted is what is checked here;
            // the next step waits for the job's result.
            return talker.jobs.TryTakeOrderedJob(JobMaker.MakeJob(job, array), Verse.AI.JobTag.Misc) ? null : "order refused";
        });
        t.Until("the mainframe window opens when the colonist arrives", 5000, () =>
        {
            array!.TryGetComp<CompPowerTrader>().PowerOn = true;
            return Find.WindowStack.IsOpen<Window_Mainframe>();
        }, () => "job " + talker?.CurJobDef);
        t.Frames(30);
        t.Shot("mainframe-first-talk");
        t.Step("the first talk is remembered, and the window draws with nothing found", () =>
        {
            bool open = Find.WindowStack.IsOpen<Window_Mainframe>();
            Find.WindowStack.TryRemove(typeof(Window_Mainframe));
            return !open ? "window closed itself" : GameComponent_SkipGateMission.Instance.firstTalkDone ? null : "first talk not recorded";
        });
        t.Step("the window draws with everything found and the mechanoids gone silent", () =>
        {
            CompMainframe.GrantFinding(SkipGateFinding.Mothership);
            CompMainframe.GrantFinding(SkipGateFinding.DropPods);
            Faction.OfMechanoids.deactivated = true;
            if (!GameComponent_SkipGateMission.TrailCold)
            {
                return "trail not cold with the mechanoid faction deactivated";
            }
            Find.WindowStack.Add(new Window_Mainframe(talker!));
            return null;
        });
        t.Frames(30);
        t.Shot("mainframe-trail-cold");
        t.Step("the talk button stays after the mechanoids go silent, so the window can explain", () =>
        {
            Find.WindowStack.TryRemove(typeof(Window_Mainframe));
            bool there = Talk() != null;
            Faction.OfMechanoids.deactivated = false;
            CompMainframe.ForgetFindings();
            return there ? null : "button missing";
        });
    }

    // A cleared, concreted, roofless square near the map centre to build test ships on.
    private static CellRect? yard;

    private static CellRect Yard()
    {
        if (yard != null)
        {
            return yard.Value;
        }
        CellRect rect = CellRect.CenteredOn(Map.Center, 14);
        foreach (IntVec3 c in rect)
        {
            foreach (Thing thing in c.GetThingList(Map).ToList())
            {
                if (thing is not Pawn && !thing.Destroyed && thing.def.destroyable)
                {
                    thing.Destroy();
                }
            }
            Map.terrainGrid.SetTerrain(c, TerrainDefOf.Concrete);
            Map.roofGrid.SetRoof(c, null);
        }
        FloodFillerFog.FloodUnfog(rect.CenterCell, Map);
        yard = rect;
        return rect;
    }

    private static bool Free(IntVec3 c) => c.InBounds(Map) && c.GetEdifice(Map) == null && c.Standable(Map);

    private static Building BuildAt(string defName, IntVec3 c)
    {
        ThingDef def = Def(defName);
        Thing thing = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
        thing.SetFactionDirect(Faction.OfPlayer);
        return (Building)GenSpawn.Spawn(thing, c, Map, Rot4.North);
    }

    private static bool Touches(CellRect r, CellRect a, Rot4 side) =>
        side == Rot4.East ? r.minX == a.maxX + 1 && r.minZ <= a.maxZ && r.maxZ >= a.minZ
        : side == Rot4.West ? r.maxX == a.minX - 1 && r.minZ <= a.maxZ && r.maxZ >= a.minZ
        : side == Rot4.North ? r.minZ == a.maxZ + 1 && r.minX <= a.maxX && r.maxX >= a.minX
        : r.maxZ == a.minZ - 1 && r.minX <= a.maxX && r.maxX >= a.minX;

    // Builds the thing so that it touches the anchor on the given side.
    private static Building BuildBeside(string defName, Thing anchor, Rot4 side)
    {
        ThingDef def = Def(defName);
        CellRect a = anchor.OccupiedRect();
        foreach (IntVec3 c in GenRadial.RadialCellsAround(anchor.Position, 14f, true))
        {
            CellRect r = GenAdj.OccupiedRect(c, Rot4.North, def.size);
            if (Touches(r, a, side) && r.Cells.All(Free))
            {
                return BuildAt(defName, c);
            }
        }
        throw new InvalidOperationException("no room for " + defName + " beside " + anchor);
    }

    // Free cells just outside the thing on the given side.
    private static List<IntVec3> SideCells(Thing thing, Rot4 side)
    {
        CellRect a = thing.OccupiedRect();
        return a.ExpandedBy(1).Cells.Where(c => Free(c) && Touches(CellRect.SingleCell(c), a, side)).ToList();
    }

    private static void Ship(GameComponent_SkipGateSelfTest t, bool expectActive)
    {
        if (!expectActive)
        {
            t.Step("without the feature, there is no sunsteel beam or solar drop pod", () =>
                DefDatabase<ThingDef>.GetNamedSilentFail("BOR_Ship_SunsteelBeam") != null ? "beam def loaded"
                : DefDatabase<ThingDef>.GetNamedSilentFail("BOR_SolarDropPod") != null ? "pod def loaded" : null);
            return;
        }

        const string Beam = "BOR_Ship_SunsteelBeam";
        const string Pod = "BOR_SolarDropPod";
        ThingDef? PodDef() => DefDatabase<ThingDef>.GetNamedSilentFail(Pod);
        Building? core = null;
        Building? beam = null;
        Building? steelBeam = null;
        List<Building> pods = new();
        Building? strayPod = null;
        Thing? steel = null;
        Pawn? passenger = null;
        string MissingBeamLine() => string.Format("{0}: {1}x {2} ({3} {4})", "ShipReportMissingPart".Translate(), 1,
            ThingDefOf.Ship_Beam.label, "ShipReportMissingPartRequires".Translate(), 1);
        List<CompTransporter> Comps() => pods.Select(p => p.GetComp<CompTransporter>()).ToList();

        t.Step("the beam and the pod are defined as designed", () =>
        {
            ThingDef? beamDef = DefDatabase<ThingDef>.GetNamedSilentFail(Beam);
            ThingDef? podDef = PodDef();
            if (beamDef == null || podDef == null)
            {
                return "missing def: beam " + (beamDef != null) + ", pod " + (podDef != null);
            }
            ThingDef vanilla = ThingDefOf.Ship_Beam;
            if (!beamDef.building.shipPart || beamDef.size != vanilla.size || beamDef.graphicData.texPath != vanilla.graphicData.texPath
                || beamDef.designationCategory != vanilla.designationCategory || !beamDef.HasComp<CompPowerTransmitter>())
            {
                return "the beam does not match the vanilla beam";
            }
            if (beamDef.CostList.FirstOrDefault(c => c.thingDef.defName == "BOR_Sunsteel")?.count != 34 || beamDef.CostList.Any(c => c.thingDef == ThingDefOf.Steel))
            {
                return "beam cost: " + beamDef.CostList.Select(c => c.ToString()).ToCommaList();
            }
            if (!beamDef.researchPrerequisites.Any(r => r.defName == "BOR_Research_SolarDropPods") || !beamDef.researchPrerequisites.Any(r => r.defName == "ShipBasics")
                || beamDef.IsResearchFinished)
            {
                return "beam research gate is wrong";
            }
            CompProperties_Transporter? tp = podDef.GetCompProperties<CompProperties_Transporter>();
            if (tp == null || tp.compClass != typeof(CompSolarPodTransporter) || !Mathf.Approximately(tp.massCapacity, 450f))
            {
                return "pod transporter: " + tp?.compClass + ", " + tp?.massCapacity + " kg";
            }
            if (podDef.building.shipPart || podDef.HasComp<CompLaunchable>() || podDef.size != IntVec2.One
                || podDef.designationCategory != vanilla.designationCategory || podDef.IsResearchFinished)
            {
                return "pod is a ship part, launchable, the wrong size or category, or not research-gated";
            }
            return null;
        });
        t.Step("a ship with only a sunsteel beam is not told it lacks a structural beam", () =>
        {
            core = BuildAt("Ship_ComputerCore", Yard().CenterCell);
            if (!ShipUtility.LaunchFailReasons(core).Contains(MissingBeamLine()))
            {
                return "the bare core does not report the missing beam, so this check proves nothing";
            }
            beam = BuildBeside(Beam, core, Rot4.East);
            List<string> reasons = ShipUtility.LaunchFailReasons(core).ToList();
            if (reasons.Contains(MissingBeamLine()))
            {
                return "still reports the missing beam";
            }
            return reasons.Any(r => r.Contains(ThingDefOf.Ship_CryptosleepCasket.label)) ? null : "the missing casket line is gone too";
        });
        t.Step("a pod can be placed only against a sunsteel beam, on any side", () =>
        {
            ThingDef podDef = PodDef()!;
            steelBeam = BuildBeside("Ship_Beam", core!, Rot4.West);
            AcceptanceReport open = GenConstruct.CanPlaceBlueprintAt(podDef, Yard().Min + new IntVec3(1, 0, 1), Rot4.North, Map);
            if (open.Accepted || open.Reason != "BOR_SkipGate_NeedsDockingBeam".Translate())
            {
                return "open ground: accepted " + open.Accepted + ", reason " + open.Reason;
            }
            IntVec3 bySteel = SideCells(steelBeam, Rot4.West).First();
            if (GenConstruct.CanPlaceBlueprintAt(podDef, bySteel, Rot4.North, Map).Accepted)
            {
                return "accepted next to a vanilla beam";
            }
            foreach (Rot4 side in new[] { Rot4.North, Rot4.East, Rot4.South })
            {
                AcceptanceReport report = GenConstruct.CanPlaceBlueprintAt(podDef, SideCells(beam!, side).First(), Rot4.North, Map);
                if (!report.Accepted)
                {
                    return "refused on the " + side.ToStringHuman() + " side: " + report.Reason;
                }
            }
            return null;
        });
        t.Step("the ship's docked pods are the ones on its sunsteel beam, each once", () =>
        {
            List<IntVec3> east = SideCells(beam!, Rot4.East);
            pods.Add(BuildAt(Pod, east[0]));
            pods.Add(BuildAt(Pod, east[2]));
            pods.Add(BuildAt(Pod, SideCells(beam!, Rot4.North).First()));
            pods.Add(BuildAt(Pod, SideCells(beam!, Rot4.South).First()));
            strayPod = BuildAt(Pod, SideCells(steelBeam!, Rot4.West).First());
            List<Building> docked = SkipGateShipUtility.DockedPods(core!);
            if (docked.Count != 4 || pods.Any(p => !docked.Contains(p)))
            {
                return docked.Count + " docked, expected the 4 on the sunsteel beam";
            }
            return SkipGateShipUtility.DockedPods(strayPod).Count == 0 ? null : "a pod that is no ship part has docked pods";
        });
        t.Step("", () =>
        {
            Find.CameraDriver.SetRootPosAndSize(beam!.Position.ToVector3Shifted(), 12f);
            return null;
        });
        t.Frames(20);
        t.Shot("ship-docked-pods");
        t.Step("a pod has a load button, no launcher, and four pods hold 1800 kg", () =>
        {
            if (!pods[0].GetGizmos().OfType<Command_LoadToTransporter>().Any())
            {
                return "no load button";
            }
            if (pods[0].GetComp<CompLaunchable>() != null)
            {
                return "has a launchable comp";
            }
            float capacity = Comps().Sum(c => c.MassCapacity);
            return Mathf.Approximately(capacity, 1800f) ? null : "capacity " + capacity;
        });
        t.Step("four pods take one load order", () =>
        {
            steel = GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Steel), Yard().Min + new IntVec3(2, 0, 2), Map);
            steel.stackCount = 60;
            steel.SetForbidden(false);
            passenger = Map.mapPawns.FreeColonistsSpawned.First(p => !p.Downed);
            List<CompTransporter> comps = Comps();
            TransporterUtility.InitiateLoading(comps);
            TransferableOneWay cargo = new();
            cargo.things.Add(steel);
            comps[0].AddToTheToLoadList(cargo, 60);
            TransferableOneWay rider = new();
            rider.things.Add(passenger);
            comps[1].AddToTheToLoadList(rider, 1);
            TransporterUtility.MakeLordsAsAppropriate(new List<Pawn> { passenger }, comps, Map);
            int group = comps[0].groupID;
            return group >= 0 && comps.All(c => c.groupID == group) && comps[0].TransportersInGroup(Map).Count == 4 ? null : "pods are not one group";
        });
        t.Until("colonists haul the cargo in and the passenger boards", 20000,
            () =>
            {
                KeepFresh();
                return Comps().Sum(c => c.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)) == 60 && Comps().Any(c => c.innerContainer.Contains(passenger!));
            },
            () => "steel aboard " + Comps().Sum(c => c.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)) + ", passenger job " + passenger?.CurJobDef
                + ", passenger spawned " + passenger?.Spawned);
        t.Step("cancelling the load puts everything back out", () =>
        {
            Comps()[0].CancelLoad(Map);
            return Comps().Any(c => c.innerContainer.Any) ? "something is still inside" : passenger!.Spawned ? null : "the passenger is not back on the map";
        });

        // ---- Task 5: the Skip Gate launch button and its checks. The ship from the steps above is completed here.
        Building? reactor = null;
        Building? casket = null;
        Pawn? sleeper = null;
        List<string> Reasons() => SkipGateShipUtility.LaunchFailReasons(core!).ToList();
        string Line(string key) => key.Translate();
        Command? LaunchButton() => core!.GetGizmos().OfType<Command>().FirstOrDefault(c => c.defaultLabel == "BOR_SkipGate_Launch_Label".Translate());

        t.Step("launch reasons start with what the mainframe lacks, then the missing parts, and never ask for a casket", () =>
        {
            CompMainframe.ForgetFindings();
            List<string> reasons = Reasons();
            List<string> missing = SkipGateUtility.LaunchMissing().ToList();
            if (reasons.Count < 5 || reasons[0] != missing[0] || reasons[1] != missing[1])
            {
                return "first lines: " + reasons.Take(2).ToCommaList();
            }
            if (!reasons[2].Contains("1x " + ThingDefOf.Ship_Reactor.label) || !reasons[3].Contains("3x " + ThingDefOf.Ship_Engine.label)
                || !reasons[4].Contains("1x " + ThingDefOf.Ship_SensorCluster.label))
            {
                return "part lines: " + reasons.Skip(2).Take(3).ToCommaList();
            }
            return reasons.Any(r => r.Contains(ThingDefOf.Ship_CryptosleepCasket.label) || r.Contains(ThingDefOf.Ship_Beam.label))
                ? "asks for a casket or a beam" : null;
        });
        t.Step("the launch button stays hidden until the mothership and the Skip Gate are both found", () =>
        {
            if (LaunchButton() != null)
            {
                return "shown with nothing found";
            }
            CompMainframe.GrantFinding(SkipGateFinding.Mothership);
            if (LaunchButton() != null)
            {
                return "shown with only the mothership found";
            }
            CompMainframe.GrantFinding(SkipGateFinding.SkipGate);
            Command? button = LaunchButton();
            if (button == null)
            {
                return "not shown with both found (dev mode " + Prefs.DevMode + ")";
            }
            if (!button.Disabled || button.disabledReason != Reasons().First())
            {
                return "not disabled with the first reason: " + button.disabledReason;
            }
            return core!.GetGizmos().OfType<Command>().Any(c => c.defaultLabel == "CommandShipLaunch".Translate()) ? null : "the vanilla launch button is gone";
        });
        t.Step("with dev mode off the launch button is still there", () =>
        {
            // Turning dev mode off turns god mode off with it.
            bool god = DebugSettings.godMode;
            Prefs.DevMode = false;
            try
            {
                return LaunchButton() != null ? null : "no launch button without dev mode";
            }
            finally
            {
                Prefs.DevMode = true;
                DebugSettings.godMode = god;
            }
        });
        t.Step("a cold reactor is reported, then a reactor still warming up", () =>
        {
            reactor = BuildBeside("Ship_Reactor", steelBeam!, Rot4.North);
            BuildBeside("Ship_Engine", reactor, Rot4.West);
            BuildBeside("Ship_Engine", reactor, Rot4.North);
            BuildBeside("Ship_Engine", reactor, Rot4.East);
            BuildBeside("Ship_SensorCluster", steelBeam!, Rot4.South);
            CompHibernatable warmup = reactor.GetComp<CompHibernatable>();
            List<string> cold = Reasons();
            if (cold.Count == 0 || !cold[0].StartsWith("ShipReportHibernating".Translate()))
            {
                return "cold: " + cold.ToCommaList();
            }
            warmup.Startup();
            List<string> warming = Reasons();
            if (warming.Count == 0 || !warming[0].StartsWith("ShipReportNotReady".Translate()))
            {
                return "warming: " + warming.ToCommaList();
            }
            warmup.State = HibernatableStateDefOf.Running;
            return null;
        });
        t.Step("a complete ship with empty pods lacks only a crew", () =>
            Reasons().SequenceEqual(new[] { Line("BOR_SkipGate_NoCrew") }) ? null : Reasons().ToCommaList());
        t.Step("while colonists are still loading, the launch is refused", () =>
        {
            if (steel == null || steel.Destroyed || !steel.Spawned)
            {
                steel = GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Steel), Yard().Min + new IntVec3(2, 0, 2), Map);
                steel.stackCount = 60;
            }
            steel.SetForbidden(false);
            List<CompTransporter> comps = Comps();
            TransporterUtility.InitiateLoading(comps);
            TransferableOneWay cargo = new();
            cargo.things.Add(steel);
            comps[0].AddToTheToLoadList(cargo, steel.stackCount);
            return Reasons().Contains(Line("BOR_SkipGate_StillLoading")) ? null : Reasons().ToCommaList();
        });
        t.Until("cargo alone is not a crew", 20000,
            () => Reasons().SequenceEqual(new[] { Line("BOR_SkipGate_NoCrew") }) && Comps().Any(c => c.innerContainer.Any),
            () => Reasons().ToCommaList());
        t.Step("", () =>
        {
            List<CompTransporter> comps = Comps();
            TransferableOneWay rider = new();
            rider.things.Add(passenger!);
            comps[1].AddToTheToLoadList(rider, 1);
            TransporterUtility.MakeLordsAsAppropriate(new List<Pawn> { passenger! }, comps, Map);
            return null;
        });
        t.Until("with a colonist aboard and nothing left to load, the ship may launch", 20000,
            () => Reasons().Count == 0, () => Reasons().ToCommaList() + "; passenger job " + passenger?.CurJobDef);
        t.Step("the crew is whoever is in the docked pods, and the button is live", () =>
        {
            List<Pawn> crew = SkipGateShipUtility.Crew(core!);
            if (crew.Count != 1 || crew[0] != passenger)
            {
                return "crew: " + crew.Select(p => p.LabelShort).ToCommaList();
            }
            return LaunchButton()?.Disabled == false ? null : "button disabled: " + LaunchButton()?.disabledReason;
        });
        t.Step("a colonist asleep in one of the ship's caskets blocks the launch", () =>
        {
            casket = BuildBeside("Ship_CryptosleepCasket", reactor!, Rot4.South);
            sleeper = Map.mapPawns.FreeColonistsSpawned.First(p => p != passenger);
            sleeper.DeSpawn();
            if (!((Building_CryptosleepCasket)casket).TryAcceptThing(sleeper))
            {
                return "the casket refused the colonist";
            }
            if (!Reasons().SequenceEqual(new[] { Line("BOR_SkipGate_CasketsOccupied") }))
            {
                return Reasons().ToCommaList();
            }
            ((Building_CryptosleepCasket)casket).EjectContents();
            return Reasons().Count == 0 ? null : "after emptying the casket: " + Reasons().ToCommaList();
        });
        t.Step("the confirmation warns when nobody aboard can hack", () =>
        {
            string warning = "BOR_SkipGate_Confirm_NoHacker".Translate();
            Pawn p = passenger!;
            bool Warned() => SkipGateShipUtility.ConfirmText(core!).Contains(warning);
            void Refresh()
            {
                p.Notify_DisabledWorkTypesChanged();
                p.skills.Notify_SkillDisablesChanged();
            }
            BackstoryDef was = p.story.Childhood;
            BackstoryDef? able = DefDatabase<BackstoryDef>.AllDefs.FirstOrDefault(b => b.slot == BackstorySlot.Childhood && b.workDisables == WorkTags.None);
            BackstoryDef? unable = DefDatabase<BackstoryDef>.AllDefs.FirstOrDefault(b => b.slot == BackstorySlot.Childhood && (b.workDisables & WorkTags.Intellectual) != 0);
            if (able == null || unable == null)
            {
                return "no backstory to test with";
            }
            p.story.Childhood = unable;
            Refresh();
            bool unableWarned = Warned();
            bool unableCan = SkipGateShipUtility.CanAnyoneHack(new[] { p });
            p.story.Childhood = was;
            Refresh();
            bool ableCan = SkipGateShipUtility.CanAnyoneHack(SkipGateShipUtility.Crew(core!));
            bool ableWarned = Warned();
            if (!unableWarned || unableCan)
            {
                return $"with nobody able: warned {unableWarned}, can hack {unableCan}";
            }
            // The passenger as the game made them may be unable too; the warning must follow the answer either way.
            if (ableWarned == ableCan)
            {
                return $"as boarded: warned {ableWarned}, can hack {ableCan}";
            }
            return SkipGateShipUtility.CanAnyoneHack(new[] { p, Researcher }) ? null : "a crew with an able colonist is told nobody can hack";
        });
        t.Step("the confirmation names the crew and the cargo mass, and going back changes nothing", () =>
        {
            string text = SkipGateShipUtility.ConfirmText(core!);
            if (!text.Contains(passenger!.LabelShort) || !text.Contains("kg"))
            {
                return "text: " + text;
            }
            SkipGateShipUtility.ConfirmLaunch((Building_ShipComputerCore)core!);
            return Find.WindowStack.IsOpen<Dialog_NodeTree>() ? null : "no dialog";
        });
        t.Frames(30);
        t.Shot("launch-confirmation");
        t.Step("", () =>
        {
            Find.WindowStack.TryRemove(typeof(Dialog_NodeTree));
            return null;
        });
        t.Step("after going back the crew is still aboard and the mission has not started", () =>
            SkipGateShipUtility.Crew(core!).Contains(passenger!) && GameComponent_SkipGateMission.Instance.State == SkipGateState.None
                ? null : "state " + GameComponent_SkipGateMission.Instance.State);

        // ---- Tasks 6 and 7: launch, the ship rising through the gate, flight and coming home.
        t.Step("the launch takes the ship, its docked pods and what is in them, and nothing else", () =>
        {
            Building core2 = BuildAt("Ship_ComputerCore", Yard().Min + new IntVec3(4, 0, 4));
            Building beam2 = BuildBeside(Beam, core2, Rot4.East);
            Building pod2 = BuildAt(Pod, SideCells(beam2, Rot4.East).First());
            Thing silver = ThingMaker.MakeThing(ThingDefOf.Silver);
            silver.stackCount = 25;
            pod2.GetComp<CompTransporter>().innerContainer.TryAdd(silver);
            Thing meal = ThingMaker.MakeThing(ThingDefOf.MealSimple);
            Comps()[2].innerContainer.TryAdd(meal);
            List<Building> shipParts = ShipUtility.ShipBuildingsAttachedTo(core!).ToList();
            savedParts = shipParts.Count + pods.Count;
            savedFood = passenger!.needs.food.CurLevel;
            savedRest = passenger.needs.rest.CurLevel;
            savedRot = meal.TryGetComp<CompRottable>().RotProgress;
            passengerName = passenger.LabelShort;
            savedLaunchTick = Find.TickManager.TicksGame;
            SkipGateLaunch.Launch((Building_ShipComputerCore)core!);
            if (shipParts.Any(p => !p.Destroyed) || pods.Any(p => !p.Destroyed))
            {
                return "a ship part or docked pod is still standing";
            }
            if (strayPod!.Destroyed || core2.Destroyed || pod2.Destroyed || beam2.Destroyed)
            {
                return "something outside the ship was taken";
            }
            if (pod2.GetComp<CompTransporter>().innerContainer.TotalStackCountOfDef(ThingDefOf.Silver) != 25)
            {
                return "the other ship's pod lost its cargo";
            }
            return Map.listerThings.ThingsOfDef(ThingDefOf.MealSimple).Any() ? "cargo was dropped on the ground" : null;
        });
        t.Step("the ship is shown leaving before the flight begins", () =>
        {
            if (GameComponent_SkipGateMission.Instance.State != SkipGateState.Launching)
            {
                return "state " + GameComponent_SkipGateMission.Instance.State;
            }
            SkipGateShipLeaving? leaving = Leaving();
            if (leaving == null || leaving.parts.Count != savedParts)
            {
                return "leaving ship: " + (leaving == null ? "none" : leaving.parts.Count + " parts of " + savedParts);
            }
            string label = "BOR_SkipGate_Launched_Label".Translate();
            return Find.LetterStack.LettersListForReading.Any(l => l.Label.ToString() == label) ? "the letter came before the ship was gone" : null;
        });
        t.Until("", 400, () => Leaving()?.ticksDone >= 200);
        t.Step("", () =>
        {
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            savedLeavingTicks = Leaving()!.ticksDone;
            return null;
        });
        t.Frames(10);
        t.Step("", () => { Find.CameraDriver.SetRootPosAndSize(Find.CameraDriver.MapPosition.ToVector3Shifted(), 26f); return null; });
        t.Frames(3);
        t.Shot("launch-rising");
        t.Reload("borselftest-launch");
    }

    private static SkipGateShipLeaving? Leaving() => Map.listerThings.AllThings.OfType<SkipGateShipLeaving>().FirstOrDefault();

    private static WorldObject_SkipGateFlight? Flight() => Find.WorldObjects.AllWorldObjects.OfType<WorldObject_SkipGateFlight>().FirstOrDefault();

    // Values carried across the saves and loads in the middle of the test.
    private static int savedParts;
    private static int savedTicksLeft;
    private static int savedLaunchTick;
    private static int savedLeavingTicks;
    private static float savedFood;
    private static float savedRest;
    private static float savedRot;
    private static string passengerName = "";

    // What the game concludes when no colonist is left on any map: everyone who stayed is taken off the map for one check.
    private static bool GameWouldEndWithNobodyHome()
    {
        var home = Find.Maps.SelectMany(m => m.mapPawns.FreeColonistsSpawned).Select(p => (pawn: p, map: p.Map, pos: p.Position)).ToList();
        foreach (var h in home)
        {
            h.pawn.DeSpawn();
        }
        Find.GameEnder.CheckOrUpdateGameOver();
        bool ending = Find.GameEnder.gameEnding;
        foreach (var h in home)
        {
            GenSpawn.Spawn(h.pawn, h.pos, h.map);
        }
        Find.GameEnder.CheckOrUpdateGameOver();
        return ending;
    }

    private static void AfterLaunchReload(GameComponent_SkipGateSelfTest t)
    {
        GameComponent_SkipGateMission Mission() => GameComponent_SkipGateMission.Instance;
        SkipGateSettingsDef settings = SkipGateSettings.Def!;
        Pawn? passenger = null;
        Thing? meal = null;

        t.Step("a save made mid-launch loads with the ship still rising from where it was", () =>
        {
            if (Mission().State != SkipGateState.Launching)
            {
                return "state " + Mission().State;
            }
            SkipGateShipLeaving? leaving = Leaving();
            if (leaving == null)
            {
                return "no leaving ship on the map";
            }
            if (leaving.parts.Count != savedParts || leaving.parts.Any(p => p.def == null))
            {
                return "parts: " + leaving.parts.Count + " of " + savedParts;
            }
            return leaving.ticksDone >= savedLeavingTicks && leaving.ticksDone < savedLeavingTicks + 120 ? null
                : "ticks done " + leaving.ticksDone + ", saved at " + savedLeavingTicks;
        });
        t.Until("", 600, () => Leaving() == null || Leaving()!.ticksDone >= settings.launchRiseTicks + settings.launchJumpTicks / 2);
        t.Step("", () =>
        {
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            return null;
        });
        t.Frames(10);
        t.Step("", () => { Find.CameraDriver.SetRootPosAndSize(Find.CameraDriver.MapPosition.ToVector3Shifted(), 26f); return null; });
        t.Frames(3);
        t.Shot("launch-gate");
        // The player looks away at the world map: the launch must still finish, without errors.
        t.Step("", () => { Find.TickManager.CurTimeSpeed = TimeSpeed.Normal; CameraJumper.TryShowWorld(); return null; });
        t.Until("the ship jumps through the gate and the flight begins, even while the world map is shown", 600,
            () => Mission().State == SkipGateState.InFlight, () => "state " + Mission().State);
        t.Step("", () => { CameraJumper.TryHideWorld(); return null; });
        t.Step("the leaving ship is gone, the letter arrives, and the crossing is timed from the launch", () =>
        {
            if (Leaving() != null)
            {
                return "the leaving ship is still on the map";
            }
            string label = "BOR_SkipGate_Launched_Label".Translate();
            if (!Find.LetterStack.LettersListForReading.Any(l => l.Label.ToString() == label))
            {
                return "no launch letter";
            }
            int expected = savedLaunchTick + Mathf.RoundToInt(settings.flightDays * 60000f) - Find.TickManager.TicksGame;
            return Mathf.Abs(Mission().FlightTicksLeft - expected) <= 5 ? null : "ticks left " + Mission().FlightTicksLeft + ", expected " + expected;
        });
        t.Step("the crew is in flight: off the map, alive, suspended and still counted as colonists", () =>
        {
            GameComponent_SkipGateMission m = Mission();
            List<WorldObject_SkipGateFlight> flights = Find.WorldObjects.AllWorldObjects.OfType<WorldObject_SkipGateFlight>().ToList();
            if (flights.Count != 1)
            {
                return flights.Count + " flights in the world";
            }
            if (m.Crew.Count != 1 || m.Crew[0]?.LabelShort != passengerName || m.ShipParts.Count != savedParts)
            {
                return $"crew {m.Crew.Count}, parts {m.ShipParts.Count} of {savedParts}";
            }
            passenger = m.Crew[0];
            meal = flights[0].Pods.SelectMany(p => p.innerContainer).FirstOrDefault(x => x.def == ThingDefOf.MealSimple);
            if (passenger.Spawned || passenger.Dead || passenger.Destroyed)
            {
                return $"passenger spawned {passenger.Spawned}, dead {passenger.Dead}, destroyed {passenger.Destroyed}";
            }
            if (!passenger.Suspended)
            {
                return "the passenger is not suspended";
            }
            if (meal == null)
            {
                return "the meal is not aboard";
            }
            return flights[0].PodsHaveAnyFreeColonist ? null : "the game would not count the crew as living colonists";
        });
        t.Step("a second ship is told a mission is already running", () =>
        {
            Building core2 = Map.listerBuildings.AllBuildingsColonistOfDef(ThingDefOf.Ship_ComputerCore).First();
            return SkipGateShipUtility.LaunchFailReasons(core2).Contains("BOR_SkipGate_MissionRunning".Translate().ToString()) ? null : "not reported";
        });
        t.Step("with every colonist aboard and nobody left at home, the game does not call the colony lost", () =>
            GameWouldEndWithNobodyHome() ? "the game began its game-over countdown" : null);
        // Close zoom, where the colony has no floating icon and the game goes by what is nearest the cursor.
        bool icons = true;
        t.Step("", () =>
        {
            icons = Find.PlaySettings.showImportantExpandingIcons;
            Find.PlaySettings.showImportantExpandingIcons = false;
            CameraJumper.TryJump(new GlobalTargetInfo(Map.Tile));
            return null;
        });
        // The world camera takes a moment to swing round to the colony, longer on a busy machine: look a few times.
        string? inFront = "not looked at";
        for (int attempt = 0; attempt < 6; attempt++)
        {
            t.Frames(20);
            t.Step("", () =>
            {
                if (inFront == null)
                {
                    return null;
                }
                WorldObject_SkipGateFlight? flight = Flight();
                if (flight == null || !WorldRendererUtility.WorldRendered)
                {
                    inFront = "flight " + (flight != null) + ", world shown " + WorldRendererUtility.WorldRendered;
                    return null;
                }
                Vector2 cursor = (Vector2)Find.WorldCamera.WorldToScreenPoint(flight.DrawPos) / Prefs.UIScale;
                List<WorldObject> under = GenWorldUI.WorldObjectsUnderMouse(cursor);
                inFront = under.Count == 0 ? "nothing under the cursor" : under[0] == Map.Parent ? null : "first under the cursor: " + under[0].GetType().Name;
                return null;
            });
        }
        t.Step("on the world map the flight does not sit in front of the colony, so pods and shuttles can still be sent home", () =>
        {
            Find.PlaySettings.showImportantExpandingIcons = icons;
            CameraJumper.TryHideWorld();
            return inFront;
        });
        t.Frames(5);
        t.Wait(5000);
        t.Step("no time passes aboard: hunger, rest and food freshness are what they were at launch", () =>
        {
            savedTicksLeft = Mission().FlightTicksLeft;
            return Mathf.Approximately(passenger!.needs.food.CurLevel, savedFood) && Mathf.Approximately(passenger.needs.rest.CurLevel, savedRest)
                && Mathf.Approximately(meal!.TryGetComp<CompRottable>().RotProgress, savedRot)
                ? null : $"food {savedFood} -> {passenger.needs.food.CurLevel}, rest {savedRest} -> {passenger.needs.rest.CurLevel}, rot {savedRot} -> {meal!.TryGetComp<CompRottable>().RotProgress}";
        });
        t.Reload("borselftest-flight");
    }

    private static void AfterReload(GameComponent_SkipGateSelfTest t)
    {
        GameComponent_SkipGateMission Mission() => GameComponent_SkipGateMission.Instance;
        Pawn? crewman = null;

        t.Step("a save made in flight loads with the mission, crew, ship record and time left intact", () =>
        {
            GameComponent_SkipGateMission m = Mission();
            if (m.State != SkipGateState.InFlight)
            {
                return "state " + m.State;
            }
            if (m.Crew.Count != 1 || m.Crew[0] == null || m.Crew[0].LabelShort != passengerName)
            {
                return "crew: " + m.Crew.Select(p => p?.LabelShort ?? "null").ToCommaList();
            }
            crewman = m.Crew[0];
            if (crewman.Spawned || crewman.Dead || !crewman.Suspended)
            {
                return $"crewman spawned {crewman.Spawned}, dead {crewman.Dead}, suspended {crewman.Suspended}";
            }
            if (Mathf.Abs(m.FlightTicksLeft - savedTicksLeft) > 600)
            {
                return "ticks left " + m.FlightTicksLeft + ", was " + savedTicksLeft;
            }
            if (m.ShipParts.Count != savedParts || m.ShipParts.Any(p => p.def == null))
            {
                return "ship record: " + m.ShipParts.Count + " of " + savedParts;
            }
            return Mathf.Approximately(crewman.needs.food.CurLevel, savedFood) ? null : "food " + savedFood + " -> " + crewman.needs.food.CurLevel;
        });
        t.Wait(2500);
        t.Step("", () =>
        {
            Mission().DebugArriveNow();
            return null;
        });
        Arrival(t);
    }

    // Back at the colony, with the mission over.
    private static void AfterMission(GameComponent_SkipGateSelfTest t)
    {
        GameComponent_SkipGateMission Mission() => GameComponent_SkipGateMission.Instance;

        t.Step("with the mission over, the second ship is no longer told one is running", () =>
        {
            Building core2 = Map.listerBuildings.AllBuildingsColonistOfDef(ThingDefOf.Ship_ComputerCore).First();
            return SkipGateShipUtility.LaunchFailReasons(core2).Contains("BOR_SkipGate_MissionRunning".Translate().ToString()) ? "still reported" : null;
        });
        t.Step("a load group that reaches beyond the ship: while anything in the group is still to be loaded, the launch is refused", () =>
        {
            Building core2 = Map.listerBuildings.AllBuildingsColonistOfDef(ThingDefOf.Ship_ComputerCore).First();
            List<Building> docked = SkipGateShipUtility.DockedPods(core2);
            Building? loose = Map.listerBuildings.AllBuildingsColonistOfDef(Def("BOR_SolarDropPod")).FirstOrDefault(p => !docked.Contains(p));
            if (docked.Count == 0 || loose == null)
            {
                return "docked pods " + docked.Count + ", loose pod " + (loose != null);
            }
            CompTransporter onShip = docked[0].GetComp<CompTransporter>();
            CompTransporter offShip = loose.GetComp<CompTransporter>();
            TransporterUtility.InitiateLoading(new[] { onShip, offShip });
            Thing steel = ThingMaker.MakeThing(ThingDefOf.Steel);
            steel.stackCount = 10;
            GenPlace.TryPlaceThing(steel, loose.Position, Map, ThingPlaceMode.Near);
            TransferableOneWay load = new();
            load.things.Add(steel);
            offShip.AddToTheToLoadList(load, steel.stackCount);
            bool refused = SkipGateShipUtility.LaunchFailReasons(core2).Contains("BOR_SkipGate_StillLoading".Translate().ToString());
            onShip.CancelLoad();
            steel.Destroy();
            return refused ? null : "the launch was allowed with cargo for the group still on the ground";
        });
        Pawn? rider = null;
        t.Step("a second launch begins", () =>
        {
            Building core2 = Map.listerBuildings.AllBuildingsColonistOfDef(ThingDefOf.Ship_ComputerCore).First();
            rider = Map.mapPawns.FreeColonistsSpawned.First(p => !p.Downed);
            rider.DeSpawn();
            SkipGateShipUtility.DockedPods(core2)[0].GetComp<CompTransporter>().GetDirectlyHeldThings().TryAdd(rider);
            SkipGateLaunch.Launch((Building_ShipComputerCore)core2);
            if (Mission().State != SkipGateState.Launching || Leaving() == null)
            {
                return "state " + Mission().State + ", leaving ship " + (Leaving() != null);
            }
            // The leaving ship is lost before it can report, as when its map is abandoned under it.
            Leaving()!.Destroy();
            return null;
        });
        t.Until("a launch whose leaving ship was lost still becomes a flight", SkipGateShipLeaving.TotalTicks + 600,
            () => Mission().State == SkipGateState.InFlight, () => "state " + Mission().State);
        t.Step("with no mothership to go to, the ship turns back and the mission ends", () =>
        {
            Mission().ReturnHome(Flight()!);
            string label = "BOR_SkipGate_TurnedBack_Label".Translate();
            if (Mission().State != SkipGateState.None || Flight() != null)
            {
                return "state " + Mission().State + ", flight " + (Flight() != null);
            }
            return Find.LetterStack.LettersListForReading.Any(l => l.Label.ToString() == label) ? null : "no letter";
        });
        t.Until("its pods land at the colony with whoever was aboard", 4000, () => rider!.Spawned && rider.Map.IsPlayerHome,
            () => "rider spawned " + rider?.Spawned);
        t.Step("control: with no flight and nobody at home, the game does call the colony lost", () =>
            GameWouldEndWithNobodyHome() ? null : "the nobody-home check cannot tell the difference");

        // What was there before must be untouched.
        t.Step("a ship of vanilla parts alone is still told it lacks a structural beam, and keeps the vanilla launch button", () =>
        {
            IntVec3 spot = CellFinder.RandomClosewalkCellNear(Map.Center + new IntVec3(40, 0, 0), Map, 8, c => c.Standable(Map) && c.GetEdifice(Map) == null);
            Building core = BuildAt("Ship_ComputerCore", spot);
            if (!ShipUtility.LaunchFailReasons(core).Any(r => r.Contains(ThingDefOf.Ship_Beam.label)))
            {
                return "reasons: " + ShipUtility.LaunchFailReasons(core).ToCommaList();
            }
            string launch = "CommandShipLaunch".Translate();
            bool vanillaButton = core.GetGizmos().OfType<Command>().Any(c => c.defaultLabel == launch);
            core.Destroy();
            return vanillaButton ? null : "no vanilla launch button";
        });
        t.Step("the array keeps its strange-signals part next to the mainframe, and an ordinary transport pod is unchanged", () =>
        {
            ThingDef array = Def("BOR_Research_Unlocker_I");
            if (!array.comps.OfType<CompProperties_StrangeSignals>().Any() || array.comps.Count(c => c is CompProperties_Mainframe) != 1)
            {
                return "the array's comps: " + array.comps.Select(c => c.GetType().Name).ToCommaList();
            }
            ThingDef pod = ThingDefOf.TransportPod;
            return pod.GetCompProperties<CompProperties_Transporter>()?.compClass == typeof(CompTransporter) && pod.HasComp<CompLaunchable>() ? null
                : "the vanilla transport pod's parts changed";
        });

        t.Step("the dev tool builds a ship with the findings and the research, lacking only a crew; with a colonist aboard it may launch", () =>
        {
            CompMainframe.ForgetFindings();
            Building? core = SkipGateDevTools.BuildTestShip(Map.Center, Map);
            if (core == null)
            {
                return "no ship built";
            }
            List<string> reasons = SkipGateShipUtility.LaunchFailReasons(core).ToList();
            if (reasons.Count != 1 || reasons[0] != "BOR_SkipGate_NoCrew".Translate())
            {
                return "reasons: " + reasons.ToCommaList();
            }
            List<Building> docked = SkipGateShipUtility.DockedPods(core);
            if (docked.Count < 4)
            {
                return "docked pods: " + docked.Count;
            }
            foreach (SkipGateFinding finding in System.Enum.GetValues(typeof(SkipGateFinding)))
            {
                if (!GameComponent_SkipGateMission.HasFinding(finding))
                {
                    return "finding not granted: " + finding;
                }
            }
            if (DefDatabase<ResearchProjectDef>.GetNamed("BOR_Research_SolarDropPods").IsFinished == false)
            {
                return "solar drop pod research not finished";
            }
            if (!Map.listerThings.ThingsOfDef(ThingDefOf.MealSurvivalPack).Any(m => m.Position.InHorDistOf(core.Position, 16f)))
            {
                return "no supplies by the ship";
            }
            Pawn crewman = Map.mapPawns.FreeColonistsSpawned.First();
            IntVec3 was = crewman.Position;
            crewman.DeSpawn();
            ThingOwner hold = docked[0].GetComp<CompTransporter>().GetDirectlyHeldThings();
            hold.TryAdd(crewman);
            List<string> manned = SkipGateShipUtility.LaunchFailReasons(core).ToList();
            hold.TryDrop(crewman, was, Map, ThingPlaceMode.Near, out _);
            Find.CameraDriver.SetRootPosAndSize(core.Position.ToVector3Shifted() + new Vector3(0f, 0f, 6f), 24f);
            return manned.Count == 0 ? null : "with a colonist aboard: " + manned.ToCommaList();
        });
        t.Frames(30);
        t.Shot("dev-ship");
        Endings(t);
        NoColony(t);
    }
}
#endif
