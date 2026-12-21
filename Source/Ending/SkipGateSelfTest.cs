#if DEBUG
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// Scripted in-game checks for the Skip Gate mission. Debug builds only, so it is never in the released assembly.
// Start the game with -quicktest -borselftest -borselftestout=<file>: once the test map is up it runs every check,
// writes one PASS/FAIL line each plus any errors the game logged, and quits. -borselftestexpect=inactive is for a mod
// list without Ideology or Biotech, where the feature must be absent.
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
    private readonly StringBuilder report = new();
    private int next;
    private int waitUntilTick;
    private int waitFrames;
    private int frames;
    private bool done;

    private static bool Requested => GenCommandLine.CommandLineArgPassed("borselftest");

    private static bool ExpectActive =>
        !GenCommandLine.TryGetCommandLineArg("borselftestexpect", out string value) || value != "inactive";

    public GameComponent_SkipGateSelfTest(Game game)
    {
        if (Requested)
        {
            SkipGateSelfTestSteps.Add(this, ExpectActive);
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

    // Lets the game run for this many ticks before the next step.
    public void Wait(int ticks) => steps.Add(new TestStep { check = () =>
    {
        waitUntilTick = Find.TickManager.TicksGame + ticks;
        return null;
    } });

    public override void GameComponentUpdate()
    {
        // The first frames belong to map generation and the letters it sends.
        if (!Requested || done || Find.CurrentMap == null || ++frames < 120)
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

    private void Finish()
    {
        done = true;
        foreach (LogMessage m in Log.Messages)
        {
            if (m.type == LogMessageType.Error)
            {
                report.AppendLine("LOGGED ERROR: " + m.text);
            }
        }
        report.AppendLine("log messages kept: " + Log.Messages.Count());
        report.AppendLine("END");
        if (GenCommandLine.TryGetCommandLineArg("borselftestout", out string path))
        {
            File.WriteAllText(path, report.ToString());
        }
        Root.Shutdown();
    }
}

public static class SkipGateSelfTestSteps
{
    private static Map Map => Find.CurrentMap;

    // Research speed sets how long an analysis takes, so the test colonist gets a fixed skill.
    private static Pawn Researcher
    {
        get
        {
            Pawn pawn = Map.mapPawns.FreeColonistsSpawned.First(p => !StatDefOf.ResearchSpeed.Worker.IsDisabledFor(p) && !p.Downed);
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

    public static void Add(GameComponent_SkipGateSelfTest t, bool expectActive)
    {
        Tracker(t, expectActive);
        Findings(t, expectActive);
        Mainframe(t, expectActive);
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
        CompProperties_CompAnalyzableUnlockResearch? Props(string corpse) =>
            Def(corpse).GetCompProperties<CompProperties_CompAnalyzableUnlockResearch>();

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
}
#endif
