using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI.Group;

namespace BeyondOurReach;

// Wake someone who has heard the call and bring them home, before the other side's party gets in the way.
public class QuestPart_WarMission_Person : QuestPart_WarMission
{
    private Pawn? person;

    // Nobody's ground.
    protected override Faction? SiteFaction => null;

    protected override void SetUp(Map map)
    {
        person = PawnGenerator.GeneratePawn(new PawnGenerationRequest(mission.kinds.RandomElement(), null, forceGenerateNewPawn: true, canGeneratePawnRelations: false));
        GenSpawn.Spawn(person, center, map);
        Hediff psychosis = HediffMaker.MakeHediff(BOR_TenebralDefOf.BOR_TenebralPsychosis, person);
        psychosis.Severity = TenebralPsychosis.PsychoticSeverity + 0.1f;
        person.health.AddHediff(psychosis);
        person.health.AddHediff(BOR_WarMissionDefOf.BOR_War_Trance);
    }

    protected override IEnumerable<Pawn?> Needed => new[] { person };

    private static bool Alive(Pawn? p) => p is { Dead: false, Destroyed: false };

    private static bool Ours(Pawn? p) => Alive(p) && (p!.Faction == Faction.OfPlayer || p.HostFaction == Faction.OfPlayer);

    public override string? ActionOn(Thing thing) => thing is Pawn { Dead: false, Spawned: true } p && p == person && p.health.hediffSet.HasHediff(BOR_WarMissionDefOf.BOR_War_Trance)
        ? mission.action.Formatted(p.LabelShortCap).Resolve() : null;

    public override void Acted(Thing thing, Pawn pawn)
    {
        Pawn p = (Pawn)thing;
        Cure(p, BOR_WarMissionDefOf.BOR_War_Trance);
        // One of the colony for now, so they can walk, fight and travel with whoever came for them.
        RecruitUtility.Recruit(p, Faction.OfPlayer, pawn);
        Messages.Message("BOR_War_MissionWoken".Translate(p.LabelShortCap), p, MessageTypeDefOf.PositiveEvent);
    }

    private static void Cure(Pawn p, HediffDef def)
    {
        if (p.health.hediffSet.GetFirstHediffOfDef(def) is Hediff hediff)
        {
            p.health.RemoveHediff(hediff);
        }
    }

    protected override bool CanStillDo() => Ours(person);

    protected override void Check(Map? map)
    {
        if (!entered)
        {
            return;
        }
        if (!Alive(person))
        {
            Finish(WarResult.Undone);
            return;
        }
        if (Ours(person) && person!.MapHeld?.IsPlayerHome == true)
        {
            Finish(WarResult.Done);
            return;
        }
        if (map != null)
        {
            RunWaves(map, enteredTick, null);
        }
    }

    protected override void OnFinished(WarResult result)
    {
        // Nobody else can wake them once the mission is over.
        if (Alive(person))
        {
            Cure(person!, BOR_WarMissionDefOf.BOR_War_Trance);
        }
        // Done without anyone there when a squad did it, or a dev action.
        if (result == WarResult.Undone || !Ours(person))
        {
            return;
        }
        Pawn p = person!;
        if (mission.side == WarSide.Dark)
        {
            // Half crystal, ready for the mirror.
            Crystallization.Set(p, TenebralPsychosis.BreakSettings.podThreshold);
            Crystallization.SyncKills(p);
        }
        else
        {
            Cure(p, BOR_TenebralDefOf.BOR_TenebralPsychosis);
        }
        if (p.Faction == Faction.OfPlayer)
        {
            Find.LetterStack.ReceiveLetter(ChoiceLetter_WarGuest.Make(p, mission.side));
        }
    }

    protected override Thing? LookAfter() => Ours(person) ? person : null;

    public override void ExposeData()
    {
        if (Scribe.mode == LoadSaveMode.Saving && !Alive(person))
        {
            person = null;
        }
        base.ExposeData();
        Scribe_References.Look(ref person, "person");
    }
}

// Whether the one brought home stays.
public class ChoiceLetter_WarGuest : ChoiceLetter
{
    private Pawn? guest;

    public override bool CanDismissWithRightClick => false;

    public override bool CanShowInLetterStack => base.CanShowInLetterStack && Here;

    private bool Here => guest is { Dead: false, Destroyed: false } && guest.Faction == Faction.OfPlayer;

    private bool Open => Here && !ArchivedOnly;

    public static ChoiceLetter_WarGuest Make(Pawn guest, WarSide side)
    {
        ChoiceLetter_WarGuest letter = (ChoiceLetter_WarGuest)LetterMaker.MakeLetter("BOR_War_GuestLabel".Translate(guest.LabelShortCap),
            ("BOR_War_GuestText_" + side).Translate(guest.LabelShortCap), BOR_WarMissionDefOf.BOR_War_Guest, guest);
        letter.guest = guest;
        return letter;
    }

    private void Stay() => Find.LetterStack.RemoveLetter(this);

    // Away with a caravan, they can't be sent off: the letter waits for them.
    private void Leave()
    {
        if (guest is not { Spawned: true })
        {
            Messages.Message("BOR_War_GuestAway".Translate(guest?.LabelShortCap ?? ""), MessageTypeDefOf.RejectInput, historical: false);
            return;
        }
        Find.LetterStack.RemoveLetter(this);
        WarForces.SendOff(new[] { guest });
    }

    public override void OpenLetter()
    {
        WarSide side = GameComponent_War.Instance.Side;
        if (side == WarSide.None)
        {
            base.OpenLetter();
            return;
        }
        List<(string, bool, Action?)> choices = Open
            ? new() { ("BOR_War_GuestLeave".Translate(), false, Leave), ("BOR_War_GuestStay".Translate(), true, Stay) }
            : new() { ("Close".Translate(), false, null) };
        Find.WindowStack.Add(new Window_WarLetter(side, Label.Resolve(), Text.Resolve(), choices));
    }

    public override IEnumerable<DiaOption> Choices
    {
        get
        {
            if (!Open)
            {
                yield return Option_Close;
                yield break;
            }
            yield return new DiaOption("BOR_War_GuestStay".Translate()) { action = Stay, resolveTree = true };
            yield return new DiaOption("BOR_War_GuestLeave".Translate()) { action = Leave, resolveTree = true };
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref guest, "guest");
    }
}

// People who can't get away by themselves. The Dark takes them home, the Light lets them go.
public class QuestPart_WarMission_Captives : QuestPart_WarMission
{
    private List<Pawn> captives = new();
    private int freed;

    private bool Dark => mission.side == WarSide.Dark;

    protected override void SetUp(Map map)
    {
        Guards(map);
        captives.Clear();
        for (int i = 0; i < mission.people; i++)
        {
            captives.Add(PawnGenerator.GeneratePawn(new PawnGenerationRequest(mission.kinds.RandomElement(), null, forceGenerateNewPawn: true, canGeneratePawnRelations: false)));
        }
        WarForces.Place(captives, map, center, 5);
        foreach (Pawn p in captives)
        {
            p.equipment?.DestroyAllEquipment();
            p.health.AddHediff(BOR_WarMissionDefOf.BOR_War_Bound);
        }
    }

    protected override IEnumerable<Pawn?> Needed => captives;

    private static Hediff? Bonds(Pawn p) => p.health.hediffSet.GetFirstHediffOfDef(BOR_WarMissionDefOf.BOR_War_Bound);

    private static bool Alive(Pawn? p) => p is { Dead: false, Destroyed: false };

    private static bool Ours(Pawn p) => Alive(p) && (p.HostFaction == Faction.OfPlayer || p.Faction == Faction.OfPlayer);

    private static bool Home(Pawn p) => Ours(p) && p.MapHeld?.IsPlayerHome == true;

    public override string? ActionOn(Thing thing) => thing is Pawn { Dead: false, Spawned: true } p && captives.Contains(p) && Bonds(p) != null && !Ours(p)
        ? mission.action.Formatted(p.LabelShortCap).Resolve() : null;

    public override void Acted(Thing thing, Pawn pawn)
    {
        Pawn p = (Pawn)thing;
        if (Dark)
        {
            // Still bound, so they can't run while the others are gathered.
            p.guest.CapturedBy(Faction.OfPlayer, pawn);
            return;
        }
        p.health.RemoveHediff(Bonds(p)!);
        captives.Remove(p);
        freed++;
        WarForces.SendOff(new[] { p });
    }

    private int Count => Dark ? captives.Count(Home) : freed;

    // How many there can still be.
    private int Possible(bool onSite) => Dark ? captives.Count(p => Alive(p) && (onSite || Ours(p))) : freed + (onSite ? captives.Count(Alive) : 0);

    protected override bool CanStillDo() => Possible(false) >= mission.goal;

    protected override void Check(Map? map)
    {
        if (!entered)
        {
            return;
        }
        foreach (Pawn p in captives)
        {
            // Away from the site they walk again, or a caravan would have to carry them all.
            if (Alive(p) && (p.MapHeld == null || p.MapHeld != map) && Bonds(p) is Hediff bonds)
            {
                p.health.RemoveHediff(bonds);
            }
        }
        if (Count >= mission.goal)
        {
            Finish(WarResult.Done);
        }
        else if (Possible(map != null) < mission.goal)
        {
            Finish(WarResult.Undone);
        }
    }

    // However it ends, nobody stays bound: there is no one left to free them. Those the Light hasn't got to yet walk out
    // with the others, and the Dark's prisoners are prisoners like any other from here on.
    protected override void OnFinished(WarResult result)
    {
        foreach (Pawn p in captives.Where(Alive))
        {
            if (Bonds(p) is Hediff bonds)
            {
                p.health.RemoveHediff(bonds);
            }
        }
        WarForces.SendOff(captives.Where(p => Alive(p) && !Ours(p)));
    }

    public override string? Progress()
    {
        if (!entered)
        {
            return base.Progress();
        }
        string count = (Dark ? "BOR_War_MissionBrought" : "BOR_War_MissionFreed").Translate(Count, mission.goal);
        return base.Progress() is string days ? count + " " + days : count;
    }

    public override void ExposeData()
    {
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            captives.RemoveAll(p => !Alive(p));
        }
        base.ExposeData();
        Scribe_Collections.Look(ref captives, "captives", LookMode.Reference);
        Scribe_Values.Look(ref freed, "freed");
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            captives ??= new List<Pawn>();
            captives.RemoveAll(p => p == null);
        }
    }
}

// Stand with an ally's people until every wave is broken. One of them has to be on their feet at the end.
public class QuestPart_WarMission_Defend : QuestPart_WarMission
{
    private List<Pawn> defenders = new();

    protected override Faction? SiteFaction => friend;

    protected override Faction CampFaction => friend!;

    protected override void SetUp(Map map)
    {
        defenders = WarForces.Make(friend!, points * mission.waveStrength, map.Tile);
        WarForces.Place(defenders, map, center, 8);
        LordMaker.MakeNewLord(friend, new LordJob_DefendPoint(center, wanderRadius: 8f, defendRadius: 20f, addFleeToil: false), map, defenders);
    }

    protected override IEnumerable<Pawn?> Needed => defenders;

    protected override void Check(Map? map)
    {
        if (!entered || map == null)
        {
            return;
        }
        if (!defenders.Any(WarForces.Standing))
        {
            Finish(WarResult.Undone);
            return;
        }
        RunWaves(map, enteredTick, null);
        if (AllWavesSent && !AttackersLeft)
        {
            Finish(WarResult.Done);
        }
    }

    public override void ExposeData()
    {
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            defenders.RemoveAll(p => p == null || p.Dead || p.Destroyed);
        }
        base.ExposeData();
        Scribe_Collections.Look(ref defenders, "defenders", LookMode.Reference);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            defenders ??= new List<Pawn>();
            defenders.RemoveAll(p => p == null);
        }
    }
}

// Take a place together with an ally's fighters. They follow the player's orders while it lasts, by the game's own rules
// for helpers: they can't be taken home, and they go when it is over.
public class QuestPart_WarMission_Raid : QuestPart_WarMission
{
    private List<Pawn> guards = new();
    private List<Pawn> helpers = new();
    private bool helpersCame;

    protected override void SetUp(Map map) => guards = Guards(map);

    protected override IEnumerable<Pawn?> Needed => helpers;

    // Beside the colony's own people, once those are on the map.
    private void Join(Map map, Pawn beside)
    {
        helpersCame = true;
        helpers = WarForces.Make(friend!, points * mission.waveStrength, map.Tile);
        WarForces.Place(helpers, map, beside.Position, 8);
        WarForces.Lend(quest, "warHelpers", friend!, helpers);
        Messages.Message("BOR_War_MissionHelpers".Translate(friend.NameOrEmpty()), helpers, MessageTypeDefOf.PositiveEvent);
    }

    protected override void Check(Map? map)
    {
        if (!entered || map == null)
        {
            return;
        }
        // One who has been led off the map isn't the colony's to keep.
        WarForces.TakeBack(helpers.Where(p => p.MapHeld != map), friend);
        Pawn? own = map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer).FirstOrDefault(p => WarForces.Ours(p) && !helpers.Contains(p));
        if (!helpersCame)
        {
            if (own != null)
            {
                Join(map, own);
            }
            return;
        }
        if (!guards.Any(WarForces.Standing))
        {
            Finish(WarResult.Done);
        }
        else if (own == null)
        {
            // Left to fight alone, they go home.
            Finish(WarResult.Undone);
        }
    }

    // Before the quest ends: after it, they would be colonists like any other.
    protected override void OnFinished(WarResult result)
    {
        WarForces.TakeBack(helpers, friend);
        WarForces.SendOff(helpers);
    }

    public override void ExposeData()
    {
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            guards.RemoveAll(p => p == null || p.Dead || p.Destroyed || !p.Spawned);
            helpers.RemoveAll(p => p == null || p.Dead || p.Destroyed);
        }
        base.ExposeData();
        Scribe_Collections.Look(ref guards, "guards", LookMode.Reference);
        Scribe_Collections.Look(ref helpers, "helpers", LookMode.Reference);
        Scribe_Values.Look(ref helpersCame, "helpersCame");
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            guards ??= new List<Pawn>();
            guards.RemoveAll(p => p == null);
            helpers ??= new List<Pawn>();
            helpers.RemoveAll(p => p == null);
        }
    }
}
