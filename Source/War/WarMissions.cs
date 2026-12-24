using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// What the war remembers of one ally.
public class WarAllyState : IExposable
{
    public WarAlly ally;
    public Faction? faction;
    public bool won;
    // Not asked again before this.
    public int nextTry;

    public void ExposeData()
    {
        Scribe_Values.Look(ref ally, "ally");
        Scribe_References.Look(ref faction, "faction");
        Scribe_Values.Look(ref won, "won");
        Scribe_Values.Look(ref nextTry, "nextTry");
    }
}

// Expeditions' board: whether a squad can be sent to a site now, and the way to the board.
public record WarBoard(Func<Site, bool> CanSend, Action<Site> Open);

// The war's missions: when the next one comes, what a finished one changes, and who has been won over. Each mission is a
// quest of its own. The open ones are read off the quests themselves, so one that goes missing can't hold the war up.
public class WarMissions : IExposable
{
    private int nextTick = -1;
    private int nextAllyTick = -1;
    private WarMissionDef? last;
    private List<WarAllyState> allies = new();
    // Prisoners who have told what they know, by thing id.
    private List<int> talked = new();

    private static GameComponent_War War => GameComponent_War.Instance;

    private static WarSettingsDef Settings => GameComponent_War.Settings;

    // Set by the Expeditions links; null without Expeditions.
    public static WarBoard? Board;

    public static IEnumerable<QuestPart_WarMission> Open => Find.QuestManager.QuestsListForReading.Where(q => q.State == QuestState.Ongoing)
        .SelectMany(q => q.PartsListForReading).OfType<QuestPart_WarMission>().Where(p => p.State == QuestPartState.Enabled);

    public static QuestPart_WarMission? For(Site? site) => site == null ? null : Open.FirstOrDefault(p => p.site == site);

    // ---- When they come ----

    public void Begin()
    {
        int now = Find.TickManager.TicksGame;
        nextTick = now + Ticks(Settings.firstMissionDays);
        nextAllyTick = now;
        last = null;
        allies.Clear();
        talked.Clear();
    }

    public void Forget()
    {
        foreach (QuestPart_WarMission part in Open.ToList())
        {
            part.Cancel();
        }
        nextTick = nextAllyTick = -1;
        last = null;
        allies.Clear();
        talked.Clear();
    }

    // The war is over. Who was won over is remembered, but no longer matters.
    public void Close()
    {
        foreach (QuestPart_WarMission part in Open.ToList())
        {
            part.Cancel();
        }
        nextTick = nextAllyTick = -1;
    }

    private static int Ticks(FloatRange days) => (int)(days.RandomInRange * GenDate.TicksPerDay);

    // Once an hour while the war runs.
    public void Update(int now)
    {
        // A war from before there were missions.
        if (nextTick < 0)
        {
            nextTick = now + Ticks(Settings.firstMissionDays);
            nextAllyTick = now;
        }
        // Their people are no more: someone else like them can be asked.
        allies.RemoveAll(a => a.won && (a.faction == null || a.faction.defeated));
        List<QuestPart_WarMission> open = Open.ToList();
        if (WarMissionRules.MissionDue(now, nextTick, open.Count(p => !p.mission.IsAlly), Settings.missionsAtOnce))
        {
            nextTick = now + (TryStartNext(open) ? Ticks(Settings.missionDays) : GenDate.TicksPerDay);
        }
        // Allies come on top, however many others are open.
        if (WarMissionRules.AllyDue(now, nextAllyTick, War.Chapter, Settings.allyChapter))
        {
            nextAllyTick = now + (TryAskAlly(open, now) ? (int)(Settings.allyGapDays * GenDate.TicksPerDay) : GenDate.TicksPerDay);
        }
    }

    private static IEnumerable<WarMissionDef> Mine => DefDatabase<WarMissionDef>.AllDefsListForReading.Where(d => d.side == War.Side);

    private bool TryStartNext(List<QuestPart_WarMission> open)
    {
        List<WarMissionDef> can = Mine.Where(d => !d.IsAlly && d.chapter <= War.Chapter && !open.Any(p => p.mission == d)).ToList();
        while (WarMissionRules.Pick(can.Select(d => new WarCandidate(d.defName, d.chapter)).ToList(), last?.defName, War.Chapter, Rand.Value) is string id)
        {
            WarMissionDef def = can.First(d => d.defName == id);
            if (TryStart(def))
            {
                last = def;
                return true;
            }
            can.Remove(def);
        }
        return false;
    }

    // One at a time, so a chapter doesn't open with all of them at the door.
    private bool TryAskAlly(List<QuestPart_WarMission> open, int now)
    {
        List<WarMissionDef> can = Mine.Where(d => d.IsAlly && d.chapter <= War.Chapter && !open.Any(p => p.mission == d)
            && (State(d.ally) is not { } s || !s.won && now >= s.nextTry)).InRandomOrder().ToList();
        return can.Any(TryStart);
    }

    // Makes the mission's quest and tells the player. False when it can't take place now.
    public bool TryStart(WarMissionDef def)
    {
        if (WarForces.Plan(def) is not WarMissionPlan plan)
        {
            return false;
        }
        Slate slate = new();
        slate.Set(QuestNode_Root_WarMission.PlanName, plan);
        Quest? quest = QuestUtility.GenerateQuestAndMakeAvailable(def.quest, slate);
        if (quest == null)
        {
            return false;
        }
        QuestUtility.SendLetterQuestAvailable(quest);
        return true;
    }

    // ---- What comes of them ----

    // Called once by every mission that ends by its own rules.
    public void Report(WarMissionDef def, Faction? friend, WarResult result)
    {
        if (def.IsAlly)
        {
            if (result == WarResult.Done && friend != null)
            {
                Win(def.ally, friend);
            }
            else
            {
                Put(def.ally).nextTry = Find.TickManager.TicksGame + (int)(Settings.allyRetryDays * GenDate.TicksPerDay);
            }
            return;
        }
        (float wrath, float intel) = WarMissionRules.Worth(War.Side, result, def.wrath, def.intel);
        War.Change(result == WarResult.Undone ? "BOR_War_Reason_MissionUndone" : "BOR_War_Reason_Mission", wrath, intel, def);
    }

    public bool HasTalked(Pawn pawn) => talked.Contains(pawn.thingIDNumber);

    public void Talked(Pawn pawn) => talked.Add(pawn.thingIDNumber);

    // ---- Allies ----

    private WarAllyState? State(WarAlly ally) => allies.FirstOrDefault(a => a.ally == ally);

    private WarAllyState Put(WarAlly ally)
    {
        if (State(ally) is not { } state)
        {
            allies.Add(state = new WarAllyState { ally = ally });
        }
        return state;
    }

    public void Win(WarAlly ally, Faction faction)
    {
        WarAllyState state = Put(ally);
        state.won = true;
        state.faction = faction;
    }

    // Everyone won over, with whether they would stand with the colony now: one who turned hostile is lost until the
    // quarrel is mended.
    public IEnumerable<(WarAlly ally, Faction faction, bool stands)> Won =>
        allies.Where(a => a.won && a.faction != null).Select(a => (a.ally, a.faction!, WarForces.WouldStand(a.ally, a.faction)));

    // The Dark's bands and tribes leave the colony alone while the war runs.
    public bool InTruce(Faction f) => War.InProgress && War.Side == WarSide.Dark && allies.Any(a => a.won && a.faction == f);

    // ---- Dev ----

    public void DevNow() => nextTick = nextAllyTick = Find.TickManager.TicksGame;

    // Ends every open mission this way.
    public void DevFinish(WarResult result)
    {
        foreach (QuestPart_WarMission part in Open.ToList())
        {
            part.Finish(result);
        }
    }

    public bool DevWin(WarAlly ally)
    {
        Faction? f = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(x => WarForces.WouldStand(ally, x));
        if (f == null)
        {
            return false;
        }
        Win(ally, f);
        return true;
    }

    public string DevReport() => $"Missions: next at {nextTick}, next ally at {nextAllyTick}, last {last?.defName ?? "none"}. Open: "
        + string.Join("; ", Open.Select(p => p.DevReport())) + ". Allies: "
        + string.Join("; ", allies.Select(a => $"{a.ally} {(a.won ? "won" : "not won")} {a.faction?.Name} retry {a.nextTry}")) + ".";

    public void ExposeData()
    {
        Scribe_Values.Look(ref nextTick, "nextTick", -1);
        Scribe_Values.Look(ref nextAllyTick, "nextAllyTick", -1);
        Scribe_Defs.Look(ref last, "last");
        Scribe_Collections.Look(ref allies, "allies", LookMode.Deep);
        Scribe_Collections.Look(ref talked, "talked", LookMode.Value);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            allies ??= new List<WarAllyState>();
            allies.RemoveAll(a => a == null);
            talked ??= new List<int>();
        }
    }
}

// The same for a raid that comes with its faction already chosen: someone else is found for it. One that belongs to a quest
// the player has taken is left alone, because the quest has said whose it is.
[HarmonyPatch(typeof(IncidentWorker_RaidEnemy), "TryResolveRaidFaction")]
public static class IncidentWorker_RaidEnemy_TryResolveRaidFaction_War_Patch
{
    private static void Prefix(IncidentParms parms)
    {
        if (parms.faction != null && parms.quest == null && !parms.forced && GameComponent_War.Instance.Missions.InTruce(parms.faction))
        {
            parms.faction = null;
        }
    }
}

// A band or tribe won over by the Dark sends no raids while the war runs.
[HarmonyPatch(typeof(IncidentWorker_RaidEnemy), nameof(IncidentWorker_RaidEnemy.FactionCanBeGroupSource))]
public static class IncidentWorker_RaidEnemy_FactionCanBeGroupSource_War_Patch
{
    private static void Postfix(Faction f, ref bool __result)
    {
        if (__result && GameComponent_War.Instance.Missions.InTruce(f))
        {
            __result = false;
        }
    }
}
