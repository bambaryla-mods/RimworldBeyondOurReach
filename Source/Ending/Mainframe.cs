using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace BeyondOurReach;

public class CompProperties_Mainframe : CompProperties
{
    public CompProperties_Mainframe() => compClass = typeof(CompMainframe);
}

// The solar array's mainframe: a colonist walks over and asks what it has learned about the mechanoids.
// Added to the array by Mods/SkipGate/Patches/SkipGate_Mainframe.xml.
public class CompMainframe : ThingComp
{
    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        foreach (Gizmo g in base.CompGetGizmosExtra())
        {
            yield return g;
        }
        JobDef? talk = SkipGateUtility.TalkJob;
        // Without a mechanoid faction there are no bosses to study and nothing to strike at.
        if (!SkipGateSettings.Active || talk == null || !parent.Spawned || parent.Faction != Faction.OfPlayer || Faction.OfMechanoids == null)
        {
            yield break;
        }
        Command_Action cmd = new()
        {
            defaultLabel = "BOR_SkipGate_Talk_Label".Translate(),
            defaultDesc = "BOR_SkipGate_Talk_Desc".Translate(),
            icon = BorIcons.Get("StrangeBroadcast_Kwazaari"),
            action = () => SignalUtility.OpenPawnMenu(parent, talk, 0),
        };
        if (!SignalUtility.Powered(parent))
        {
            cmd.Disable("NoPower".Translate());
        }
        yield return cmd;

        // Needs nobody at the array: the whole colony may be aboard the mothership.
        if (SkipGateUtility.CanGiveUp)
        {
            yield return SkipGateUtility.GiveUpCommand();
        }

        if (!DebugSettings.ShowDevGizmos)
        {
            yield break;
        }
        foreach (SkipGateFinding finding in Enum.GetValues<SkipGateFinding>())
        {
            if (!GameComponent_SkipGateMission.HasFinding(finding))
            {
                SkipGateFinding f = finding;
                yield return new Command_Action { defaultLabel = "DEV: Grant finding " + f, action = () => GrantFinding(f) };
            }
        }
        yield return new Command_Action { defaultLabel = "DEV: Forget findings", action = ForgetFindings };
        GameComponent_SkipGateMission mission = GameComponent_SkipGateMission.Instance;
        if (mission.State == SkipGateState.InFlight)
        {
            yield return new Command_Action { defaultLabel = "DEV: Arrive now", action = mission.DebugArriveNow };
        }
        if (mission.State != SkipGateState.None)
        {
            yield return new Command_Action { defaultLabel = "DEV: Reset mission (crew in flight is lost)", action = mission.DebugReset };
        }
    }

    // Records the boss's analysis as done, as if its corpse had been studied.
    public static void GrantFinding(SkipGateFinding finding)
    {
        SkipGateFindingEntry? entry = SkipGateSettings.Def?.Entry(finding);
        if (entry != null)
        {
            Find.AnalysisManager.ForceCompleteAnalysisProgress(entry.analysisID);
        }
    }

    public static void ForgetFindings()
    {
        foreach (SkipGateFindingEntry entry in SkipGateSettings.Def?.findings ?? new List<SkipGateFindingEntry>())
        {
            Find.AnalysisManager.RemoveAnalysisDetails(entry.analysisID);
        }
        GameComponent_SkipGateMission.Instance.firstTalkDone = false;
    }
}

public class JobDriver_TalkToMainframe : JobDriver
{
    private Thing Array => job.GetTarget(TargetIndex.A).Thing;

    public override bool TryMakePreToilReservations(bool errorOnFailed) => pawn.Reserve(Array, job, 1, -1, null, errorOnFailed);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOn(() => !SignalUtility.Powered(Array));
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.InteractionCell);
        yield return Toils_General.Do(() => Find.WindowStack.Add(new Window_Mainframe(pawn)));
    }
}

public class Window_Mainframe : BorWindow
{
    private const float RowHeight = 52f;
    private const float Gap = 12f;

    private readonly Pawn pawn;
    private readonly bool firstTalk;

    public Window_Mainframe(Pawn pawn)
    {
        this.pawn = pawn;
        GameComponent_SkipGateMission mission = GameComponent_SkipGateMission.Instance;
        firstTalk = !mission.firstTalkDone;
        mission.firstTalkDone = true;
        doCloseX = true;
        forcePause = true;
        absorbInputAroundWindow = true;
        closeOnClickedOutside = true;
    }

    public override Vector2 InitialSize => new Vector2(640f, 540f);

    protected override string Title => "BOR_SkipGate_Title".Translate();

    protected override BorUISchemeDef Scheme => BOR_UISchemeDefOf.BOR_UIScheme_Solar;

    protected override void Contents(Rect inRect)
    {
        BorSkin skin = BorSkin.Current;
        float y = inRect.y;

        string intro = firstTalk
            ? "BOR_SkipGate_Intro_First".Translate(pawn.LabelShort, BossLabel(SkipGateFinding.DropPods), BossLabel(SkipGateFinding.Mothership),
                BossLabel(SkipGateFinding.SkipGate))
            : "BOR_SkipGate_Intro".Translate();
        y = Paragraph(inRect, y, intro, Color.white) + Gap;

        bool anyMissing = false;
        int index = 0;
        foreach (SkipGateFinding finding in Enum.GetValues<SkipGateFinding>())
        {
            bool found = GameComponent_SkipGateMission.HasFinding(finding);
            anyMissing |= !found;
            Rect row = new Rect(inRect.x, y, inRect.width, RowHeight);
            skin.Row(row, selected: false, hoverable: false, alternate: index++ % 2 == 1);
            Rect text = row.ContractedBy(8f, 4f);
            Text.Anchor = TextAnchor.UpperLeft;
            Widgets.Label(new Rect(text.x, text.y, 130f, 22f), BossLabel(finding).CapitalizeFirst());
            GUI.color = found ? skin.ToneColor(BorTone.Good) : skin.TextDim;
            Widgets.Label(new Rect(text.x + 130f, text.y, text.width - 130f, 22f),
                found ? "BOR_SkipGate_Finding_Done".Translate() : "BOR_SkipGate_Finding_Needs".Translate(BossLabel(finding)));
            GUI.color = found ? Color.white : skin.TextDim;
            Widgets.Label(new Rect(text.x + 130f, text.y + 22f, text.width - 130f, 22f),
                found ? ("BOR_SkipGate_Finding_" + finding).Translate() : "BOR_SkipGate_Finding_Unknown".Translate());
            GUI.color = Color.white;
            y += RowHeight;
        }
        y += Gap;

        GameComponent_SkipGateMission mission = GameComponent_SkipGateMission.Instance;
        string? status = SkipGateUtility.MissionStatusText();
        if (status != null)
        {
            y = Paragraph(inRect, y, status, skin.ToneColor(BorTone.Info)) + Gap;
        }
        else
        {
            List<string> missing = SkipGateUtility.LaunchMissing().ToList();
            if (missing.Count == 0)
            {
                y = Paragraph(inRect, y, "BOR_SkipGate_LaunchReady".Translate(), skin.ToneColor(BorTone.Good)) + Gap;
            }
            else
            {
                y = Paragraph(inRect, y, "BOR_SkipGate_LaunchNeeds".Translate() + "\n" + missing.ToLineList("  - "), Color.white) + Gap;
            }
        }
        // After a win the mechanoids are off because of it, and the closing line has said so.
        if (anyMissing && GameComponent_SkipGateMission.TrailCold && mission.State != SkipGateState.Won)
        {
            Paragraph(inRect, y, "BOR_SkipGate_TrailCold".Translate(), skin.TextWarn);
        }

        if (SkipGateUtility.CanGiveUp && skin.Button(new Rect(inRect.x, inRect.yMax - 36f, 200f, 36f), "BOR_SkipGate_GiveUp_Label".Translate()))
        {
            SkipGateUtility.ConfirmGiveUp();
        }
        if (skin.Button(new Rect(inRect.xMax - 160f, inRect.yMax - 36f, 160f, 36f), "CloseButton".Translate()))
        {
            Close();
        }
    }

    private static string BossLabel(SkipGateFinding finding)
    {
        string? boss = SkipGateSettings.Def?.Entry(finding)?.boss;
        return (boss == null ? null : DefDatabase<ThingDef>.GetNamedSilentFail(boss)?.label) ?? "?";
    }

    private static float Paragraph(Rect inRect, float y, string text, Color color)
    {
        float height = Text.CalcHeight(text, inRect.width);
        GUI.color = color;
        Widgets.Label(new Rect(inRect.x, y, inRect.width, height), text);
        GUI.color = Color.white;
        return y + height;
    }
}

public static class SkipGateUtility
{
    // What the credits say after a win: the faction by name, everyone who flew (those who fell on the way among them),
    // then those who stayed, then the game's own list of the colony's dead. Anyone of the colony at the mothership who
    // did not fly (born there, or joined there) is named with the team, and nobody of the team is named twice.
    public static string VictoryCredits(GameComponent_SkipGateMission mission)
    {
        List<Pawn> team = mission.Crew.Where(p => p != null && p.RaceProps.Humanlike && p.Faction == Faction.OfPlayer).ToList();
        if (mission.MothershipMap is { } map)
        {
            team.AddRange(map.mapPawns.FreeColonists.Where(p => !team.Contains(p)));
        }
        System.Text.StringBuilder text = new();
        text.AppendLine("BOR_SkipGate_Credits_Intro".Translate(Faction.OfPlayer.Name));
        text.AppendLine();
        text.AppendLine("BOR_SkipGate_Credits_Team".Translate());
        foreach (Pawn pawn in team)
        {
            text.AppendLine("   " + pawn.LabelCap);
        }
        string stayed = GameVictoryUtility.PawnsLeftBehind(mission.Crew.Concat(team).ToList());
        if (!stayed.NullOrEmpty())
        {
            text.AppendLine();
            text.AppendLine("BOR_SkipGate_Credits_Stayed".Translate());
            text.Append(stayed);
        }
        text.AppendLine();
        // As GameVictoryUtility.InMemoryOfSection, without the team's fallen: they are named above.
        List<Pawn> dead = Find.WorldPawns.AllPawnsDead.Where(p => p.IsColonist && !team.Contains(p)).ToList();
        if (dead.Count > 0)
        {
            text.AppendLine("GameOverInMemoryOf".Translate());
            foreach (Pawn pawn in dead)
            {
                text.AppendLine("   " + pawn.LabelCap);
            }
        }
        return text.ToString();
    }

    // What the mainframe says about a mission under way; null when there is none.
    public static string? MissionStatusText()
    {
        GameComponent_SkipGateMission mission = GameComponent_SkipGateMission.Instance;
        return mission.State switch
        {
            SkipGateState.InFlight => "BOR_SkipGate_InFlight".Translate(mission.FlightTicksLeft.ToStringTicksToPeriod()),
            SkipGateState.Countdown => "BOR_SkipGate_AtMothership".Translate(mission.CountdownTicksLeft.ToStringTicksToPeriod()),
            SkipGateState.Frenzy => "BOR_SkipGate_AtMothership_Frenzy".Translate(),
            SkipGateState.Shutdown => "BOR_SkipGate_AtMothership_Shutdown".Translate(),
            SkipGateState.Won => "BOR_SkipGate_Closing".Translate(Faction.OfPlayer.Name),
            _ => null,
        };
    }

    // A mission at the mothership can be called off for as long as it lasts.
    public static bool CanGiveUp => GameComponent_SkipGateMission.Instance.State is SkipGateState.Countdown or SkipGateState.Frenzy;

    public static Command_Action GiveUpCommand() => new()
    {
        defaultLabel = "BOR_SkipGate_GiveUp_Label".Translate(),
        defaultDesc = "BOR_SkipGate_GiveUp_Desc".Translate(),
        icon = TexCommand.ClearPrioritizedWork,
        action = ConfirmGiveUp,
    };

    // Asks first: giving up kills everyone the colony has at the mothership.
    public static void ConfirmGiveUp()
    {
        GameComponent_SkipGateMission mission = GameComponent_SkipGateMission.Instance;
        if (!CanGiveUp)
        {
            return;
        }
        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("BOR_SkipGate_GiveUp_Confirm".Translate(mission.TeamNames(alive: true)),
            () => mission.EndMission(SkipGateEnd.GivenUp), destructive: true));
    }

    private static JobDef? talkJob;

    public static JobDef? TalkJob => talkJob ??= DefDatabase<JobDef>.GetNamedSilentFail("BOR_TalkToMainframe");

    // What the mainframe still has to learn before a ship can be sent. The ship's own shortcomings are reported at the ship.
    public static IEnumerable<string> LaunchMissing()
    {
        if (!GameComponent_SkipGateMission.HasFinding(SkipGateFinding.Mothership))
        {
            yield return "BOR_SkipGate_Missing_Mothership".Translate();
        }
        if (!GameComponent_SkipGateMission.HasFinding(SkipGateFinding.SkipGate))
        {
            yield return "BOR_SkipGate_Missing_SkipGate".Translate();
        }
    }
}

// The mainframe may be gone, with the colony or without it, while a team that cannot win is still at the mothership. Every
// colonist there, standing or down, carries the same way out. Patched via the assembly-wide PatchAll in SettingsWindowPatch.
[HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
public static class Patch_GiveUpAtMothership
{
    public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Pawn __instance) =>
        SkipGateSettings.Def == null ? __result : WithGiveUp(__result, __instance);

    private static IEnumerable<Gizmo> WithGiveUp(IEnumerable<Gizmo> gizmos, Pawn pawn)
    {
        foreach (Gizmo g in gizmos)
        {
            yield return g;
        }
        if (pawn.IsColonist && SkipGateUtility.CanGiveUp && pawn.MapHeld is { } map && map == GameComponent_SkipGateMission.Instance.MothershipMap)
        {
            yield return SkipGateUtility.GiveUpCommand();
        }
    }
}
