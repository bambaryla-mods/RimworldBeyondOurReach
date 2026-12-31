using HarmonyLib;
using RimWorld;
using RimWorld.QuestGen;
using Verse;
using Verse.AI;

namespace BeyondOurReach;

// Marks the research a war pact names as its reward: finished when the war starts, never shown in the research screen.
public class DefModExtension_WarPactReward : DefModExtension
{
}

// A dark pact that pays only in wrath. The price is rolled from the ordinary pact's numbers, so tuning those tunes this.
public class QuestNode_Root_WarPactDark : QuestNode_Root_DarkPact
{
    protected override void RunInt()
    {
        QuestNode_Root_DarkPact o = Settings;
        (people, animals, guests, organs, corpses) = (o.people, o.animals, o.guests, o.organs, o.corpses);
        (ossuaryRadius, durationDays, maxSettlementDistance) = (o.ossuaryRadius, o.durationDays, o.maxSettlementDistance);
        base.RunInt();
    }
}

// A pact of the light that pays only in the war. Its deed is rolled from the ordinary pact's numbers.
public class QuestNode_Root_WarPactLight : QuestNode_Root_LightPact
{
    protected override void RunInt()
    {
        QuestNode_Root_LightPact o = Settings;
        (enemies, prisoners, giftValue, animals, installs) = (o.enemies, o.prisoners, o.giftValue, o.animals, o.installs);
        (burials, aidValue, durationDays, maxSettlementDistance) = (o.burials, o.aidValue, o.durationDays, o.maxSettlementDistance);
        base.RunInt();
    }
}

// The war pact: asked for on the war screen, made at a dark mirror or a blessing bench, and as often as the colony likes. It shares
// the one-pact-at-a-time limit with the ordinary pacts of its side, because it is one of them.
public static class WarPact
{
    private static WarSide Side => GameComponent_War.Instance.Side;

    public static ResearchProjectDef Reward(WarSide side) => side == WarSide.Light ? BOR_WarDefOf.BOR_War_PactLight : BOR_WarDefOf.BOR_War_PactDark;

    private static JobDef Job(WarSide side) => side == WarSide.Light ? BOR_WarDefOf.BOR_War_LightPactCommune : BOR_WarDefOf.BOR_War_DarkMirrorPact;

    // The colony's dark mirrors or blessing benches, on every home map.
    public static List<Thing> Altars(WarSide side) => Find.Maps.Where(m => m.IsPlayerHome)
        .SelectMany(m => side == WarSide.Light ? LightPacts.BenchesOn(m) : DarkPacts.MirrorsOn(m)).ToList();

    // The war pact under way, if there is one.
    public static QuestPartActivable? Active => Side == WarSide.Light
        ? LightPacts.Active is { } light && light.research == Reward(WarSide.Light) ? light : null
        : DarkPacts.Active is { } dark && dark.research == Reward(WarSide.Dark) ? dark : null;

    // Why no war pact can be made anywhere right now, or null if one can.
    public static string? BlockReason()
    {
        if (!GameComponent_War.Instance.Running)
        {
            return "BOR_War_PactNoWar".Translate();
        }
        List<Thing> altars = Altars(Side);
        if (altars.Count == 0)
        {
            return ("BOR_War_PactNoAltar_" + Side).Translate();
        }
        if (altars.Any(a => a.Map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer).Any(p => p.CurJobDef == Job(Side))))
        {
            return "BOR_War_PactCommuning".Translate();
        }
        // The altar's own reasons: a pact under way, someone communing, no power.
        string? reason = null;
        foreach (Thing altar in altars)
        {
            reason = AltarBlockReason(altar, null);
            if (reason == null)
            {
                return null;
            }
        }
        return reason;
    }

    private static string? AltarBlockReason(Thing altar, Pawn? pawn) => Side == WarSide.Light
        ? altar.TryGetComp<CompLightPact>()?.BlockReason(BOR_WarDefOf.BOR_War_PactLight, pawn)
        : altar.TryGetComp<CompDarkPact>()?.BlockReason(BOR_WarDefOf.BOR_War_PactDark);

    // Why this pawn can't make it at this altar, or null.
    private static string? PawnBlockReason(Pawn pawn, Thing altar)
    {
        if (Side == WarSide.Light && altar.TryGetComp<CompLightPact>()?.PawnBlockReason(pawn, false) is string light)
        {
            return light;
        }
        if (pawn.Downed)
        {
            return "BOR_DarkPact_PawnDowned".Translate();
        }
        return pawn.CanReach(altar, PathEndMode.InteractionCell, Danger.Deadly) ? null : "NoPath".Translate();
    }

    // Who communes: anyone on a map with an altar (Orientis only, for the light), each sent to the nearest altar they can use.
    public static void ChoosePawn()
    {
        if (BlockReason() is string blocked)
        {
            Messages.Message(blocked, MessageTypeDefOf.RejectInput, false);
            return;
        }
        List<FloatMenuOption> options = new();
        foreach (IGrouping<Map, Thing> mapAltars in Altars(Side).GroupBy(a => a.Map))
        {
            IEnumerable<Pawn> pawns = mapAltars.Key.mapPawns.FreeColonistsSpawned.Where(p => Side != WarSide.Light || Orientis.IsOrientis(p));
            foreach (Pawn pawn in pawns)
            {
                Pawn p = pawn;
                List<(Thing altar, string? reason)> tries = mapAltars.OrderBy(a => a.Position.DistanceToSquared(p.Position))
                    .Select(a => (a, AltarBlockReason(a, p) ?? PawnBlockReason(p, a))).ToList();
                Thing? altar = tries.FirstOrDefault(t => t.reason == null).altar;
                options.Add(altar == null
                    ? new FloatMenuOption(p.LabelShortCap + " (" + tries[0].reason + ")", null)
                    : new FloatMenuOption(p.LabelShortCap, () => Confirm(p, altar)));
            }
        }
        if (options.Count == 0)
        {
            options.Add(new FloatMenuOption(("BOR_War_PactNobody_" + Side).Translate(), null));
        }
        Find.WindowStack.Add(new FloatMenu(options));
    }

    private static void Confirm(Pawn pawn, Thing altar)
    {
        string text = Side == WarSide.Light
            ? "BOR_LightPact_Confirm".Translate(pawn.LabelShortCap, Reward(Side).LabelCap, QuestNode_Root_LightPact.DurationLabel)
            : "BOR_DarkPact_Confirm".Translate(pawn.LabelShortCap, Reward(Side).LabelCap, QuestNode_Root_DarkPact.DurationLabel);
        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(text, () =>
        {
            if (!pawn.Dead && pawn.Spawned && altar.Spawned && BlockReason() == null && PawnBlockReason(pawn, altar) == null)
            {
                pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(Job(Side), altar), JobTag.Misc);
            }
        }, destructive: false));
    }

    // The communion is over: the price is named.
    public static void Start(Pawn pawn, Thing altar)
    {
        if (!GameComponent_War.Instance.Running)
        {
            return;
        }
        // Something changed while they walked there: another pact, another communion, the power.
        if (AltarBlockReason(altar, pawn) is string blocked)
        {
            Messages.Message(blocked, altar, MessageTypeDefOf.RejectInput, historical: false);
            return;
        }
        Slate slate = new();
        slate.Set("research", Reward(Side));
        slate.Set("pawn", pawn);
        slate.Set(Side == WarSide.Light ? "bench" : "mirror", altar);
        Quest quest = QuestUtility.GenerateQuestAndMakeAvailable(Side == WarSide.Light ? BOR_WarDefOf.BOR_War_LightPact : BOR_WarDefOf.BOR_War_DarkPact, slate);
        if (quest == null)
        {
            return;
        }
        QuestUtility.SendLetterQuestAvailable(quest);
        if (Side == WarSide.Light)
        {
            LightPacts.Flash(altar, 6f);
        }
        else
        {
            DarkPulse.Flash(altar.Map, altar.TrueCenter(), 4f);
        }
    }

    // A pact of either side was kept. Only pacts of the colony's own side count; the war pact counts for more.
    public static void Kept(QuestPart part)
    {
        GameComponent_War war = GameComponent_War.Instance;
        (WarSide side, ResearchProjectDef? research) = part switch
        {
            QuestPart_DarkPact dark => (WarSide.Dark, dark.research),
            QuestPart_UmbralPact => (WarSide.Dark, null),
            QuestPart_LightPact light => (WarSide.Light, light.research),
            _ => (WarSide.None, null)
        };
        if (!war.Running || side != war.Side)
        {
            return;
        }
        WarPactKind kind = research == Reward(side) ? WarPactKind.War : WarPactKind.Ordinary;
        (float wrath, float intel) = WarRules.PactValue(side, kind, GameComponent_War.Settings.PactValues);
        war.Change(kind == WarPactKind.War ? "BOR_War_Reason_WarPact" : "BOR_War_Reason_Pact", wrath, intel);
    }
}

// The war pacts' rewards are bookkeeping, not research anyone can do.
[HarmonyPatch(typeof(MainTabWindow_Research), nameof(MainTabWindow_Research.VisibleResearchProjects), MethodType.Getter)]
public static class MainTabWindow_Research_HideWarRewards_Patch
{
    private static void Postfix(List<ResearchProjectDef> __result) => __result.RemoveAll(r => r.HasModExtension<DefModExtension_WarPactReward>());
}

// Communing at the dark mirror for a war pact. Same as for a research pact, but asks the war for its price.
public class JobDriver_DarkMirrorWarPact : JobDriver_DarkMirrorPact
{
    protected override bool Invalid => !DarkPacts.Powered(Mirror) || DarkPacts.Active != null || !GameComponent_War.Instance.Running;

    protected override void Conclude() => WarPact.Start(pawn, Mirror);
}

// Communing with the light at the blessing bench for a war pact. Same as for any pact of the light.
public class JobDriver_LightWarPact : JobDriver
{
    private const TargetIndex BenchInd = TargetIndex.A;
    private const int WorkTicks = 600;
    private const int FlashInterval = 60;
    private const int CheckInterval = 30;

    private int ticksDone;

    private Thing Bench => job.GetTarget(BenchInd).Thing;

    // On the communion layer, so it never blocks a blessing at the same bench.
    public override bool TryMakePreToilReservations(bool errorOnFailed) =>
        pawn.Reserve(Bench, job, 1, -1, BOR_LightPactDefOf.BOR_BlessingBenchCommune, errorOnFailed);

    // The block reasons scan quests and pawns, so they are checked twice a second.
    private bool Invalid => pawn.IsHashIntervalTick(CheckInterval)
        && (!GameComponent_War.Instance.Running || Bench.TryGetComp<CompLightPact>()?.BlockReason(BOR_WarDefOf.BOR_War_PactLight, pawn) != null);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(BenchInd);
        this.FailOn(() => Invalid);

        yield return Toils_Goto.GotoThing(BenchInd, PathEndMode.InteractionCell);

        Toil commune = ToilMaker.MakeToil("LightWarPactCommune");
        commune.initAction = () => ticksDone = 0;
        commune.tickAction = () =>
        {
            ticksDone++;
            pawn.rotationTracker.FaceTarget(Bench);
            Bench.TryGetComp<CompBlessingBench>()?.NotifyBlessing();
            if (ticksDone % FlashInterval == 0)
            {
                LightPacts.Flash(Bench, 1.5f + 2f * ticksDone / WorkTicks);
            }
            if (ticksDone >= WorkTicks)
            {
                ReadyForNextToil();
            }
        };
        commune.defaultCompleteMode = ToilCompleteMode.Never;
        commune.handlingFacing = true;
        commune.WithProgressBar(BenchInd, () => (float)ticksDone / WorkTicks);
        yield return commune;

        yield return Toils_General.Do(() => WarPact.Start(pawn, Bench));
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref ticksDone, "ticksDone");
    }
}
