using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI.Group;

namespace BeyondOurReach;

// Destroy what stands there. Others may come to its defence.
public class QuestPart_WarMission_Destroy : QuestPart_WarMission
{
    private Thing? target;

    protected override void SetUp(Map map)
    {
        target = Put(mission.thing!, map, foe, outside: true);
        Guards(map);
    }

    protected override void Check(Map? map)
    {
        if (!entered || map == null)
        {
            return;
        }
        if (target is not { Destroyed: false })
        {
            Finish(WarResult.Done);
            return;
        }
        RunWaves(map, enteredTick, null);
    }

    public override void ExposeData()
    {
        if (Scribe.mode == LoadSaveMode.Saving && target is { Destroyed: true })
        {
            target = null;
        }
        base.ExposeData();
        Scribe_References.Look(ref target, "target");
    }
}

// Raise something at a marked spot and keep it standing until the last wave has come and the time is up.
public class QuestPart_WarMission_Hold : QuestPart_WarMission
{
    private Thing? spot;
    private Thing? raised;
    private int raisedTick = -1;

    private bool Standing => raised is { Destroyed: false, Spawned: true };

    private int HoldLeft => Math.Max(0, raisedTick + mission.WaveTicks - Find.TickManager.TicksGame);

    // Nobody's ground.
    protected override Faction? SiteFaction => null;

    protected override void SetUp(Map map) => spot = Put(mission.thing!, map, null, outside: true);

    public override string? ActionOn(Thing thing) => thing == spot ? mission.action : null;

    public override void Acted(Thing thing, Pawn pawn)
    {
        Map map = thing.Map;
        IntVec3 cell = thing.Position;
        spot = null;
        thing.Destroy();
        raised = ThingMaker.MakeThing(mission.nextThing!);
        raised.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(raised, cell, map, WipeMode.Vanish);
        raisedTick = Find.TickManager.TicksGame;
        map.weatherManager.eventHandler.AddEvent(new WeatherEvent_LightningFlash(map));
        Messages.Message("BOR_War_MissionRaised".Translate(raised.LabelCap, mission.WaveTicks.ToStringTicksToPeriod()), raised, MessageTypeDefOf.ThreatBig);
    }

    protected override void Check(Map? map)
    {
        if (raisedTick < 0 || map == null)
        {
            return;
        }
        if (!Standing)
        {
            Finish(WarResult.Undone);
            return;
        }
        RunWaves(map, raisedTick, raised);
        if (HoldLeft <= 0)
        {
            Finish(WarResult.Done);
        }
    }

    public override string? Progress() => raisedTick >= 0 ? "BOR_War_MissionHold".Translate(HoldLeft.ToStringTicksToPeriod()) : base.Progress();

    public override AlertReport AlertReport => State == QuestPartState.Enabled && Standing ? AlertReport.CulpritIs(raised!) : AlertReport.Inactive;

    public override GlobalTargetInfo? AlertCulpritTarget => Standing ? raised : null;

    public override string AlertLabel => "BOR_War_MissionHold".Translate(HoldLeft.ToStringTicksToPeriod());

    public override string AlertExplanation => "BOR_War_MissionHoldTip".Translate(raised?.Label ?? "");

    public override void ExposeData()
    {
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            if (spot is { Destroyed: true })
            {
                spot = null;
            }
            if (raised is { Destroyed: true })
            {
                raised = null;
            }
        }
        base.ExposeData();
        Scribe_References.Look(ref spot, "spot");
        Scribe_References.Look(ref raised, "raised");
        Scribe_Values.Look(ref raisedTick, "raisedTick", -1);
    }
}

// Search what is there. It can lead to a second site, where the same is done again.
public class QuestPart_WarMission_Search : QuestPart_WarMission
{
    private Thing? target;
    private bool second;

    private bool Last => mission.nextThing == null || second;

    // When there are two sites, only the second is a camp.
    public override bool HasCamp => mission.camp && Last;

    protected override void SetUp(Map map)
    {
        target = Put(second ? mission.nextThing! : mission.thing!, map, null, outside: !HasCamp);
        Guards(map);
    }

    public override string? ActionOn(Thing thing) => thing == target && thing is { Spawned: true } ? mission.action : null;

    public override void Acted(Thing thing, Pawn pawn)
    {
        target = null;
        if (Last || !WarForces.TryFindTile(out PlanetTile tile))
        {
            Finish(WarResult.Done);
            return;
        }
        second = true;
        entered = false;
        center = IntVec3.Invalid;
        // The first site goes when they leave it. The second carries its tags, so its deadline stops the same way.
        List<string> tags = site!.questTags.ToList();
        Site next = MakeSite(tile, mission.nextSiteLabel);
        next.questTags = tags;
        string start = $"Quest{quest.id}.warSecondSite";
        quest.AddPart(new QuestPart_SpawnWorldObject { worldObject = next, inSignal = start });
        quest.AddPart(Deadline(next, start, tags[0] + ".MapGenerated"));
        Find.SignalManager.SendSignal(new Signal(start));
        Find.LetterStack.ReceiveLetter(LetterMaker.MakeLetter(mission.LabelCap, mission.found, BOR_WarDefOf.BOR_War_News, new LookTargets(next)));
    }

    protected override void Check(Map? map)
    {
        if (entered && map != null && target is not { Destroyed: false, Spawned: true })
        {
            Finish(WarResult.Undone);
        }
    }

    public override string? Progress() => second ? "BOR_War_MissionSecondSite".Translate(mission.nextSiteLabel) : base.Progress();

    public override void ExposeData()
    {
        if (Scribe.mode == LoadSaveMode.Saving && target is { Destroyed: true })
        {
            target = null;
        }
        base.ExposeData();
        Scribe_References.Look(ref target, "target");
        Scribe_Values.Look(ref second, "second");
    }
}

// Carry something home. It is used up once it is there.
public class QuestPart_WarMission_Item : QuestPart_WarMission
{
    private Thing? item;

    protected override void SetUp(Map map)
    {
        item = Put(mission.thing!, map, null);
        Guards(map);
    }

    // On some map, or carried by someone. Left behind on a map that is gone, it is neither.
    private bool Held => item is { Destroyed: false } && (item.Spawned || item.ParentHolder != null);

    protected override bool CanStillDo() => Held;

    protected override void Check(Map? map)
    {
        if (!entered)
        {
            return;
        }
        if (!Held)
        {
            Finish(WarResult.Undone);
            return;
        }
        if (item!.MapHeld?.IsPlayerHome == true)
        {
            Thing brought = item;
            item = null;
            brought.Destroy();
            Finish(WarResult.Done);
        }
    }

    public override void ExposeData()
    {
        if (Scribe.mode == LoadSaveMode.Saving && !Held)
        {
            item = null;
        }
        base.ExposeData();
        Scribe_References.Look(ref item, "item");
    }
}

// Catch one of them, and question them at home. Any prisoner of theirs will do, wherever they were caught, but each of them
// has only one story to tell.
public class QuestPart_WarMission_Question : QuestPart_WarMission
{
    protected override void SetUp(Map map)
    {
        foreach (Pawn guard in Guards(map))
        {
            // Beaten, they live: there has to be someone to take.
            guard.health.overrideDeathOnDownedChance = 0f;
        }
    }

    private bool OneOfThem(Pawn p) => !p.Dead && p.IsPrisonerOfColony && p.Faction != null && p.Faction == foe && !GameComponent_War.Instance.Missions.HasTalked(p);

    public override string? ActionOn(Thing thing) => thing is Pawn { Spawned: true } p && OneOfThem(p) && p.Map.IsPlayerHome ? mission.action.Formatted(p.LabelShortCap).Resolve() : null;

    public override void Acted(Thing thing, Pawn pawn)
    {
        GameComponent_War.Instance.Missions.Talked((Pawn)thing);
        Finish(WarResult.Done);
    }

    protected override bool CanStillDo() => PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_PrisonersOfColony.Any(OneOfThem);

    protected override void Check(Map? map)
    {
    }
}

// A beast that only an Umbral of the colony may kill.
public class QuestPart_WarMission_Beast : QuestPart_WarMission
{
    private Pawn? beast;
    private bool killed;
    private bool byUmbral;

    // Nobody's ground.
    protected override Faction? SiteFaction => null;

    protected override void SetUp(Map map)
    {
        beast = PawnGenerator.GeneratePawn(new PawnGenerationRequest(mission.kinds.RandomElement(), null, forceGenerateNewPawn: true));
        GenSpawn.Spawn(beast, WarForces.NearBy(map, center, 9), map);
        beast.health.AddHediff(BOR_WarMissionDefOf.BOR_War_GreatBeast);
        beast.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, forced: true);
    }

    protected override IEnumerable<Pawn?> Needed => new[] { beast };

    protected override bool SquadFits(List<Pawn> squad) => squad.Any(Umbral.IsUmbral);

    public override void Notify_PawnKilled(Pawn pawn, DamageInfo? dinfo)
    {
        base.Notify_PawnKilled(pawn, dinfo);
        if (beast != null && pawn == beast)
        {
            killed = true;
            byUmbral = dinfo?.Instigator is Pawn killer && killer.Faction == Faction.OfPlayer && Umbral.IsUmbral(killer);
        }
    }

    protected override void Check(Map? map)
    {
        if (!entered)
        {
            return;
        }
        if (killed)
        {
            Finish(byUmbral ? WarResult.Done : WarResult.Undone);
        }
        else if (map != null && beast is not { Dead: false, Spawned: true })
        {
            Finish(WarResult.Undone);
        }
    }

    public override void ExposeData()
    {
        if (Scribe.mode == LoadSaveMode.Saving && beast is { Destroyed: true } or { Dead: true })
        {
            beast = null;
        }
        base.ExposeData();
        Scribe_References.Look(ref beast, "beast");
        Scribe_Values.Look(ref killed, "killed");
        Scribe_Values.Look(ref byUmbral, "byUmbral");
    }
}
