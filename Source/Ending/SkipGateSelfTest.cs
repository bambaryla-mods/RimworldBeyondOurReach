#if DEBUG
using System.Text;
using RimWorld;
using Verse;

namespace BeyondOurReach;

// Scripted in-game checks for the Skip Gate mission. Debug builds only, so it is never in the released assembly.
// Start the game with -quicktest -borselftest -borselftestout=<file>: once the test map is up it runs every check,
// writes one PASS/FAIL line each plus any errors the game logged, and quits. -borselftestexpect=inactive is for a mod
// list without Ideology or Biotech, where the feature must be absent.
public class GameComponent_SkipGateSelfTest : GameComponent
{
    private readonly List<(string name, Func<string?> check)> steps = new();
    private readonly StringBuilder report = new();
    private int next;
    private int waitUntilTick;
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

    public void Step(string name, Func<string?> check) => steps.Add((name, check));

    // Lets the game run for this many ticks before the next step.
    public void Wait(int ticks) => steps.Add(("", () =>
    {
        waitUntilTick = Find.TickManager.TicksGame + ticks;
        Find.TickManager.CurTimeSpeed = TimeSpeed.Ultrafast;
        return null;
    }));

    public override void GameComponentUpdate()
    {
        // The first frames belong to map generation and the letters it sends.
        if (!Requested || done || Find.CurrentMap == null || ++frames < 120 || Find.TickManager.TicksGame < waitUntilTick)
        {
            return;
        }
        if (next >= steps.Count)
        {
            Finish();
            return;
        }
        (string name, Func<string?> check) = steps[next++];
        string? failure;
        try
        {
            failure = check();
        }
        catch (Exception e)
        {
            failure = "threw " + e;
        }
        if (name != "")
        {
            report.AppendLine(failure == null ? "PASS " + name : "FAIL " + name + ": " + failure);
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
    public static void Add(GameComponent_SkipGateSelfTest t, bool expectActive)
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
}
#endif
