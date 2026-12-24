using LudeonTK;
using Verse;

namespace BeyondOurReach;

// Dev actions for testing the war without waiting for it.
public static class WarDebug
{
    private const string Category = "BOR War";

    private static GameComponent_War War => GameComponent_War.Instance;

    [DebugAction(Category, "Log the war", allowedGameStates = AllowedGameStates.Playing)]
    private static void Report() => Log.Message(War.DevReport());

    [DebugAction(Category, "Send the offer...", allowedGameStates = AllowedGameStates.Playing)]
    private static List<DebugActionNode> SendOffer() => Sides(side =>
    {
        War.DevForget();
        War.Offer(side);
    });

    [DebugAction(Category, "Start a war...", allowedGameStates = AllowedGameStates.Playing)]
    private static List<DebugActionNode> Start() => Sides(side =>
    {
        War.DevForget();
        War.Begin(side);
    });

    [DebugAction(Category, "Forget the war", allowedGameStates = AllowedGameStates.Playing)]
    private static void Forget() => War.DevForget();

    [DebugAction(Category, "Set wrath...", allowedGameStates = AllowedGameStates.Playing)]
    private static List<DebugActionNode> SetWrath() => Values(v => War.DevSet(v, War.Intel));

    [DebugAction(Category, "Set intel...", allowedGameStates = AllowedGameStates.Playing)]
    private static List<DebugActionNode> SetIntel() => Values(v => War.DevSet(War.Wrath, v));

    // By the value that opens it. Chapters never close, so this only goes forward.
    [DebugAction(Category, "Jump to chapter...", allowedGameStates = AllowedGameStates.Playing)]
    private static List<DebugActionNode> JumpToChapter() => Enumerable.Range(1, GameComponent_War.Settings.lastBuiltChapter)
        .Select(n => new DebugActionNode(n.ToString(), DebugActionType.Action, WhileRunning(() =>
        {
            float value = GameComponent_War.Settings.Chapters(War.Side)[n - 1];
            War.DevSet(War.Side == WarSide.Light ? War.Wrath : value, War.Side == WarSide.Light ? value : War.Intel);
        }))).ToList();

    [DebugAction(Category, "Omen now", allowedGameStates = AllowedGameStates.Playing)]
    private static void OmenNow() => WhileRunning(War.DevOmenNow)();

    [DebugAction(Category, "Next attack now", allowedGameStates = AllowedGameStates.Playing)]
    private static void AttackNow() => WhileRunning(War.DevAttackNow)();

    // On the current map, whatever the chapter. Logs when it can't happen here.
    [DebugAction(Category, "Send a hunter", allowedGameStates = AllowedGameStates.PlayingOnMap)]
    private static void Hunter() => WhileRunning(() => Report(War.Send(WarAttackKind.Hunter, Find.CurrentMap)))();

    [DebugAction(Category, "Send a raid", allowedGameStates = AllowedGameStates.PlayingOnMap)]
    private static void Raid() => WhileRunning(() => Report(War.Send(WarAttackKind.Raid, Find.CurrentMap)))();

    // ---- Missions ----

    [DebugAction(Category, "Force a mission...", allowedGameStates = AllowedGameStates.Playing)]
    private static List<DebugActionNode> ForceMission() => DefDatabase<WarMissionDef>.AllDefsListForReading
        .Select(def => new DebugActionNode(def.defName, DebugActionType.Action, WhileRunning(() =>
        {
            if (def.side != War.Side)
            {
                Log.Warning($"[BOR] {def} belongs to the other side.");
            }
            else if (!War.Missions.TryStart(def))
            {
                Log.Warning($"[BOR] {def} can't take place now: a faction it needs is missing, or there is no free tile in reach.");
            }
        }))).ToList();

    [DebugAction(Category, "Next missions now", allowedGameStates = AllowedGameStates.Playing)]
    private static void MissionsNow() => WhileRunning(War.Missions.DevNow)();

    [DebugAction(Category, "Finish open missions...", allowedGameStates = AllowedGameStates.Playing)]
    private static List<DebugActionNode> FinishMissions() => Enum.GetValues<WarResult>()
        .Select(r => new DebugActionNode(r.ToString(), DebugActionType.Action, WhileRunning(() => War.Missions.DevFinish(r)))).ToList();

    [DebugAction(Category, "Win an ally...", allowedGameStates = AllowedGameStates.Playing)]
    private static List<DebugActionNode> WinAlly() => Enum.GetValues<WarAlly>().Where(a => a != WarAlly.None)
        .Select(a => new DebugActionNode(a.ToString(), DebugActionType.Action, WhileRunning(() =>
        {
            if (WarMissionRules.SideOf(a) != War.Side || !War.Missions.DevWin(a))
            {
                Log.Warning($"[BOR] Nobody in this world can be won over as {a} by the {War.Side}.");
            }
        }))).ToList();

    // ---- The finale ----

    // Opens the last chapter, if it isn't open yet, with the wrath full.
    [DebugAction(Category, "Start the finale", allowedGameStates = AllowedGameStates.Playing)]
    private static void StartFinale() => WhileRunning(() => War.DevSet(War.Side == WarSide.Light ? War.Wrath : WarRules.Max, WarRules.Max))();

    [DebugAction(Category, "Start the upload now", allowedGameStates = AllowedGameStates.Playing)]
    private static void StartUpload() => WhileRunning(() =>
    {
        if (War.Side == WarSide.Light)
        {
            War.StartUpload();
        }
        else if (War.Finale is WarUpload upload && upload.StartBlocked() is not string)
        {
            upload.Light();
        }
        else
        {
            Log.Warning("[BOR] The spire can't be lit: " + ((War.Finale as WarUpload)?.StartBlocked() ?? "chapter 5 isn't open."));
        }
    })();

    [DebugAction(Category, "Next assault or reinforcements now", allowedGameStates = AllowedGameStates.Playing)]
    private static void NextAssault() => InFinale(f => f.DevNext())();

    [DebugAction(Category, "Skip to the last hour", allowedGameStates = AllowedGameStates.Playing)]
    private static void Skip() => InFinale(f => f.DevSkip())();

    [DebugAction(Category, "End the war...", allowedGameStates = AllowedGameStates.Playing)]
    private static List<DebugActionNode> EndWar() => (War.Side == WarSide.Light ? new[] { true, false } : new[] { true })
        .Select(won => new DebugActionNode(won ? "Won" : "Lost", DebugActionType.Action, () => War.End(won))).ToList();

    private static Action InFinale(Action<WarFinale> act) => () =>
    {
        if (War.Finale is { } finale)
        {
            act(finale);
        }
        else
        {
            Log.Warning("[BOR] The finale isn't open.");
        }
    };

    private static void Report(bool sent)
    {
        if (!sent)
        {
            Log.Warning("[BOR] The attack couldn't happen on this map now.");
        }
    }

    private static List<DebugActionNode> Values(Action<float> set) => Enumerable.Range(0, 21).Select(i => i * 5f)
        .Select(v => new DebugActionNode(v.ToString("0"), DebugActionType.Action, WhileRunning(() => set(v)))).ToList();

    private static List<DebugActionNode> Sides(Action<WarSide> act) => new[] { WarSide.Dark, WarSide.Light }
        .Select(side => new DebugActionNode(side.ToString(), DebugActionType.Action, () => act(side))).ToList();

    private static Action WhileRunning(Action act) => () =>
    {
        if (War.Running)
        {
            act();
        }
        else
        {
            Log.Warning("[BOR] No war is running. Start one first.");
        }
    };
}
