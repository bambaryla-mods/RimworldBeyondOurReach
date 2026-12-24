using RimWorld;
using RimWorld.BaseGen;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;
using Verse.AI;

namespace BeyondOurReach;

// The root of every mission's quest: puts the site on the world map, with a deadline, and hands over to the quest part
// that plays the mission.
public class QuestNode_Root_WarMission : QuestNode
{
    public const string PlanName = "warMissionPlan";

    public WarMissionDef mission = null!;

    protected override bool TestRunInt(Slate slate) => slate.Exists(PlanName) || GameComponent_War.Instance.Running && WarForces.Plan(mission) != null;

    protected override void RunInt()
    {
        Slate slate = QuestGen.slate;
        Quest quest = QuestGen.quest;
        WarMissionPlan plan = slate.Get<WarMissionPlan>(PlanName) ?? WarForces.Plan(mission) ?? throw new InvalidOperationException($"{mission} can't take place now");
        QuestPart_WarMission part = (QuestPart_WarMission)Activator.CreateInstance(mission.partClass!)!;
        part.mission = mission;
        part.foe = plan.foe;
        part.friend = plan.friend;
        part.points = WarForces.Points(mission);
        part.inSignalEnable = slate.Get<string>("inSignal");
        Site site = part.MakeSite(plan.tile, mission.siteLabel);
        QuestUtility.AddQuestTag(ref site.questTags, QuestGenUtility.HardcodedTargetQuestTagWithQuestID("site"));
        // Expeditions finds a quest's site by this part, so the site has to come from it.
        quest.AddPart(new QuestPart_SpawnWorldObject { worldObject = site, inSignal = part.inSignalEnable });
        // An ally's mission stays open until it is done.
        if (!mission.IsAlly)
        {
            quest.AddPart(QuestPart_WarMission.Deadline(site, part.inSignalEnable, QuestGenUtility.HardcodedSignalWithQuestID("site.MapGenerated")));
        }
        quest.AddPart(part);
        slate.Set("resolvedQuestName", mission.LabelCap.Resolve());
        slate.Set("resolvedQuestDescription", part.Description());
    }
}

// Plays one mission: what stands on its map, what the colony can do there, and when it is done or lost. Reports to the
// war once and ends its quest. Each kind of goal is a class of its own.
public abstract class QuestPart_WarMission : QuestPartActivable
{
    private const int CheckInterval = 60;

    public WarMissionDef mission = null!;
    public Site? site;
    public Faction? foe;
    public Faction? friend;
    public float points;

    // The middle of what there is to see, once the map is made.
    protected IntVec3 center = IntVec3.Invalid;
    // The colony has set foot on the site.
    protected bool entered;
    protected int enteredTick = -1;
    // After leaving the site with something to carry home: the day it has to be there.
    private int homeBy = -1;
    private int wavesSent;
    protected List<Pawn> attackers = new();
    private bool finished;
    // Its map couldn't be set up: there is nothing there to do.
    private bool broken;

    protected static WarSettingsDef Settings => GameComponent_War.Settings;

    protected Map? Map => site is { Destroyed: false, HasMap: true } ? site.Map : null;

    public bool Entered => entered;

    // Until the site is gone or things have to be home; -1 when there is no such day.
    public int TicksLeft => homeBy >= 0 ? homeBy - Find.TickManager.TicksGame
        : site is { Destroyed: false } ? site.WorldObjectTimeoutTicksLeft : -1;

    // ---- The quest ----

    public Site MakeSite(PlanetTile tile, string label)
    {
        site = SiteMaker.MakeSite(BOR_WarMissionDefOf.BOR_War_MissionSite, tile, SiteFaction, true, points);
        site.customLabel = label;
        return site;
    }

    // Whose the site is: the enemy's unless it is an ally's people who live there.
    protected virtual Faction? SiteFaction => foe;

    public static QuestPart_WorldObjectTimeout Deadline(Site site, string start, string stop) => new()
    {
        worldObject = site,
        delayTicks = (int)(Settings.missionLastsDays * GenDate.TicksPerDay),
        inSignalEnable = start,
        inSignalDisable = stop,
        expiryInfoPart = "BOR_War_MissionTimeLeft".Translate(),
        expiryInfoPartTip = "BOR_War_MissionTimeLeftTip".Translate()
    };

    public string Description()
    {
        List<string> parts = new() { mission.description.Formatted(friend.NameOrEmpty(), foe.NameOrEmpty()).Resolve() };
        if (mission.IsAlly)
        {
            parts.Add("BOR_War_MissionOpenEnded".Translate());
        }
        else
        {
            parts.Add("BOR_War_MissionWorth".Translate(WarLook.Amounts(mission.wrath, mission.intel)));
            if (mission.side == WarSide.Light && mission.wrath != 0f)
            {
                parts.Add("BOR_War_MissionUndoneWorth".Translate(WarLook.Amounts(WarMissionRules.Worth(mission.side, WarResult.Undone, mission.wrath, 0f).wrath, 0f)));
            }
        }
        return string.Join("\n\n", parts);
    }

    public override IEnumerable<GlobalTargetInfo> QuestLookTargets
    {
        get
        {
            if (site is { Destroyed: false, Spawned: true })
            {
                yield return site;
            }
        }
    }

    public override IEnumerable<Faction> InvolvedFactions
    {
        get
        {
            if (friend != null)
            {
                yield return friend;
            }
        }
    }

    public override string DescriptionPart => State == QuestPartState.Enabled ? Progress()! : null!;

    // How far along it is, for the quest and the war screen; null when there is nothing to say.
    public virtual string? Progress() => homeBy >= 0 ? "BOR_War_MissionHomeBy".Translate(TicksLeft.ToStringTicksToPeriod()) : null;

    // Pawns the mission still needs are not cleared away while they are off the map.
    protected virtual IEnumerable<Pawn?> Needed => Enumerable.Empty<Pawn?>();

    public override bool QuestPartReserves(Pawn p) => State == QuestPartState.Enabled && Needed.Contains(p);

    public override bool QuestPartReserves(Faction f) => State == QuestPartState.Enabled && (f == friend || f == foe);

    public override void Notify_FactionRemoved(Faction faction)
    {
        if (friend == faction)
        {
            friend = null;
        }
        if (foe == faction)
        {
            foe = null;
        }
    }

    // ---- The map ----

    // Whether the enemy or the ally has a walled camp here.
    public virtual bool HasCamp => mission.camp;

    protected virtual Faction CampFaction => foe!;

    // While the map is being made.
    public void BuildCamp(Map map) => center = WarForces.Camp(map, CampFaction, mission.campSize);

    // Right after the map is made, before anyone walks onto it.
    public void Enter(Map map)
    {
        entered = true;
        enteredTick = Find.TickManager.TicksGame;
        wavesSent = 0;
        center = WarForces.Middle(map, center, mission.campSize);
        SetUp(map);
    }

    // Puts people and things on the map.
    protected abstract void SetUp(Map map);

    // Called off at the next check, not now: the map is still being made.
    public void Broken() => broken = true;

    protected List<Pawn> Guards(Map map) => mission.creatures ? WarCreatures.Garrison(foe!, points, map, center) : WarForces.Guards(foe!, points, map, center);

    // A building or an item near the middle of the site, on ground people can reach, with nothing in its way.
    protected Thing Put(ThingDef def, Map map, Faction? faction, bool outside = false) => WarForces.Put(def, map, center, faction, mission.campSize, outside);

    // ---- Waves ----

    protected bool AllWavesSent => wavesSent >= mission.waves;

    protected bool AttackersLeft => attackers.Any(WarForces.Standing);

    // Sends the attackers that are due. `since` is when the mission's time began to run.
    protected void RunWaves(Map map, int since, Thing? target)
    {
        attackers.RemoveAll(p => p == null || p.Dead || p.Destroyed || !p.Spawned);
        if (foe == null || !WarMissionRules.WaveDue(wavesSent, mission.waves, Find.TickManager.TicksGame - since, mission.WaveTicks))
        {
            return;
        }
        wavesSent++;
        List<Pawn> wave = WarForces.Wave(foe, points * mission.waveStrength, map, target);
        attackers.AddRange(wave);
        Messages.Message("BOR_War_MissionWave".Translate(foe.def.pawnsPlural.CapitalizeFirst()), wave, MessageTypeDefOf.ThreatBig);
        Find.TickManager.slower.SignalForceNormalSpeedShort();
    }

    // ---- What people can do ----

    // What this pawn could do to the thing for the mission, or null when the thing means nothing to it. A reason stands in
    // for the action while it can't be done.
    public virtual string? ActionOn(Thing thing) => null;

    public virtual void Acted(Thing thing, Pawn pawn)
    {
    }

    // ---- The clock ----

    public override void QuestPartTick()
    {
        if (Find.TickManager.TicksGame % CheckInterval != 0)
        {
            return;
        }
        if (site is { Destroyed: true })
        {
            site = null;
        }
        if (!GameComponent_War.Instance.InProgress)
        {
            Cancel();
            return;
        }
        // Someone it needs is gone or has changed sides: the ally has turned on the colony, or the foe has made peace with it.
        if (broken || foe == null || !foe.HostileTo(Faction.OfPlayer) || mission.IsAlly && !WarForces.WouldStand(mission.ally, friend))
        {
            // Not a failure: the war asks again later.
            if (mission.IsAlly)
            {
                GameComponent_War.Instance.Missions.Report(mission, friend, WarResult.Undone);
            }
            Messages.Message("BOR_War_MissionOff".Translate(mission.LabelCap), MessageTypeDefOf.NeutralEvent);
            Cancel();
            return;
        }
        Map? map = Map;
        Check(map);
        if (finished || map != null || site != null)
        {
            return;
        }
        // The site is gone. What is left is to get home with what was taken there, if anything was.
        if (!entered || !CanStillDo())
        {
            Finish(WarResult.Undone);
        }
        else if (homeBy < 0)
        {
            homeBy = Find.TickManager.TicksGame + (int)(Settings.missionHomeDays * GenDate.TicksPerDay);
        }
        else if (Find.TickManager.TicksGame > homeBy)
        {
            Finish(WarResult.Undone);
        }
    }

    // Once a second while the mission is open. The map is the site's, while there is one.
    protected abstract void Check(Map? map);

    // Whether the mission can still be done once the site is gone.
    protected virtual bool CanStillDo() => false;

    // ---- The end ----

    // What it leaves behind: lent fighters go, people are let go.
    protected virtual void OnFinished(WarResult result)
    {
    }

    // Reports to the war and ends the quest. Only the first call counts.
    public void Finish(WarResult result) => Finish(result, squad: false);

    // A squad of Expeditions did it, out of sight: nobody and nothing of the mission comes home with them.
    public void FinishBySquad(WarResult result, List<Pawn> squad) => Finish(SquadFits(squad) ? result : WarResult.Undone, squad: true);

    // Whether these people could have done it at all.
    protected virtual bool SquadFits(List<Pawn> squad) => true;

    private void Finish(WarResult result, bool squad)
    {
        if (finished || State != QuestPartState.Enabled)
        {
            return;
        }
        // Nobody is half won over.
        if (mission.IsAlly && result == WarResult.Half)
        {
            result = WarResult.Undone;
        }
        finished = true;
        OnFinished(result);
        GameComponent_War.Instance.Missions.Report(mission, friend, result);
        Tell(result, squad);
        End(result == WarResult.Undone ? QuestEndOutcome.Fail : QuestEndOutcome.Success);
    }

    // Ends without a word and without changing the war.
    public void Cancel()
    {
        if (finished)
        {
            return;
        }
        finished = true;
        OnFinished(WarResult.Undone);
        End(QuestEndOutcome.Unknown);
    }

    // Ended from outside, by the game or another mod: everything the mission has put into the world still has to go.
    public override void Cleanup()
    {
        base.Cleanup();
        if (finished || State != QuestPartState.Enabled)
        {
            return;
        }
        finished = true;
        OnFinished(WarResult.Undone);
        QuestPart_DestroyWorldObject.TryRemove(site);
        site = null;
    }

    private void End(QuestEndOutcome outcome)
    {
        Site? place = site;
        site = null;
        quest.End(outcome, sendLetter: false, playSound: false);
        // With people still on it, it goes when they have left.
        QuestPart_DestroyWorldObject.TryRemove(place);
    }

    private void Tell(WarResult result, bool squad)
    {
        // The mission's own words are about what the colony saw and brought home.
        string text = squad && result != WarResult.Undone
            ? (mission.IsAlly ? "BOR_War_MissionSquadAlly" : "BOR_War_MissionSquad").Translate(friend.NameOrEmpty())
            : (result == WarResult.Undone ? mission.undone : mission.done).Formatted(friend.NameOrEmpty(), foe.NameOrEmpty()).Resolve();
        if (result == WarResult.Half)
        {
            text += "\n\n" + "BOR_War_MissionHalf".Translate();
        }
        (float wrath, float intel) = WarMissionRules.Worth(mission.side, result, mission.wrath, mission.intel);
        if (wrath != 0f || intel != 0f)
        {
            text += "\n\n" + WarLook.Amounts(wrath, intel);
        }
        LookTargets look = LookAfter() is { } target ? new LookTargets(target) : LookTargets.Invalid;
        Find.LetterStack.ReceiveLetter(LetterMaker.MakeLetter((result == WarResult.Undone ? "BOR_War_MissionUndoneLabel" : "BOR_War_MissionDoneLabel").Translate(mission.LabelCap),
            text, BOR_WarDefOf.BOR_War_News, look));
    }

    // What the last letter points at.
    protected virtual Thing? LookAfter() => null;

    public string DevReport() => $"{mission.defName} (entered {entered}, left {TicksLeft}, waves {wavesSent}/{mission.waves}, points {points:0}, foe {foe?.Name}, friend {friend?.Name})";

    public override void ExposeData()
    {
        base.ExposeData();
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            // Nothing gone is ever saved: it couldn't be found again.
            if (site is { Destroyed: true })
            {
                site = null;
            }
            attackers.RemoveAll(p => p == null || p.Dead || p.Destroyed || !p.Spawned);
        }
        Scribe_Defs.Look(ref mission!, "mission");
        Scribe_References.Look(ref site, "site");
        Scribe_References.Look(ref foe, "foe");
        Scribe_References.Look(ref friend, "friend");
        Scribe_Values.Look(ref points, "points");
        Scribe_Values.Look(ref center, "center", IntVec3.Invalid);
        Scribe_Values.Look(ref entered, "entered");
        Scribe_Values.Look(ref enteredTick, "enteredTick", -1);
        Scribe_Values.Look(ref homeBy, "homeBy", -1);
        Scribe_Values.Look(ref wavesSent, "wavesSent");
        Scribe_Collections.Look(ref attackers, "attackers", LookMode.Reference);
        Scribe_Values.Look(ref finished, "finished");
        Scribe_Values.Look(ref broken, "broken");
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            attackers ??= new List<Pawn>();
            attackers.RemoveAll(p => p == null);
        }
    }
}

public static class WarNames
{
    public static string NameOrEmpty(this Faction? f) => f == null ? "" : f.HasName ? f.Name : f.def.label;
}

// The one kind of site missions use. What stands on it is the quest part's business.
public class SitePartWorker_WarMission : SitePartWorker
{
    public override void PostMapGenerate(Map map)
    {
        base.PostMapGenerate(map);
        if (WarMissions.For(map.Parent as Site) is not { } part)
        {
            return;
        }
        try
        {
            part.Enter(map);
        }
        catch (Exception e)
        {
            Log.Error($"[BOR] Could not set up the mission {part.mission}: {e}");
            part.Broken();
        }
    }

    public override string GetArrivedLetterPart(Map map, out LetterDef preferredLetterDef, out LookTargets lookTargets)
    {
        preferredLetterDef = BOR_WarDefOf.BOR_War_News;
        lookTargets = new LookTargets(map.Parent);
        return WarMissions.For(map.Parent as Site) is { } part ? part.mission.arrived.Formatted(part.friend.NameOrEmpty(), part.foe.NameOrEmpty()).Resolve() : "";
    }
}

// The camp, when the mission has one.
public class GenStep_WarMission : GenStep
{
    public override int SeedPart => 720415533;

    public override void Generate(Map map, GenStepParams parms)
    {
        if (WarMissions.For(map.Parent as Site) is { HasCamp: true } part)
        {
            part.BuildCamp(map);
        }
    }
}
