using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using UnityEngine;
using Verse;
using Verse.AI;

namespace BeyondOurReach;

// Marks a research that only a pact of the light at the blessing bench can finish, and says what it grants.
// It sits on each project, never on their shared parent: a child's own extension would be appended after the parent's,
// and GetModExtension would then return the parent's empty one.
public class DefModExtension_LightPact : DefModExtension
{
    // Added to the capacity of every meditation cache.
    public float cacheBonus;

    // The quality the offerings bench makes its weapons and armor at. Normal is what it makes without any pact.
    public QualityCategory offeringQuality = QualityCategory.Normal;
}

[DefOf]
public static class BOR_LightPactDefOf
{
    public static QuestScriptDef BOR_LightPact = null!;
    public static JobDef BOR_LightPactCommune = null!;
    public static ReservationLayerDef BOR_BlessingBenchCommune = null!;

    static BOR_LightPactDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(BOR_LightPactDefOf));
    }
}

public static class LightPacts
{
    public static readonly Color Gold = new(1f, 0.8f, 0.25f);

    // Set by the Expeditions compat assembly, null without it: the label of an expedition site that can do this deed
    // right now, or null when none can. The settlement is the one an aid pact names, when there is one. The core never
    // references Expeditions itself.
    public static Func<LightPactObjective, Settlement?, string?>? ExpeditionSite;

    private static bool siteErrorLogged;

    // ExpeditionSite, safe to ask: a broken hook reads as "no expedition", once logged.
    public static string? SiteFor(LightPactObjective objective, Settlement? settlement = null)
    {
        if (ExpeditionSite == null)
        {
            return null;
        }
        try
        {
            return ExpeditionSite(objective, settlement);
        }
        catch (Exception e)
        {
            if (!siteErrorLogged)
            {
                siteErrorLogged = true;
                Log.Error("[Beyond Our Reach] The expedition check for light pacts failed; pacts carry on without it. " + e);
            }
            return null;
        }
    }

    // The pact under way, if any. Only one runs at a time, apart from the dark mirror's.
    public static QuestPart_LightPact? Active
    {
        get
        {
            List<Quest> quests = Find.QuestManager.ActiveQuestsListForReading;
            for (int i = 0; i < quests.Count; i++)
            {
                if (quests[i].State != QuestState.Ongoing)
                {
                    continue;
                }
                List<QuestPart> parts = quests[i].PartsListForReading;
                for (int j = 0; j < parts.Count; j++)
                {
                    if (parts[j] is QuestPart_LightPact { State: QuestPartState.Enabled } pact)
                    {
                        return pact;
                    }
                }
            }
            return null;
        }
    }

    // A broken pact's answer: a golden beam strikes every meditation cache on the bench's map and empties it. With the
    // bench gone, the caches of every home map are struck. Nothing is damaged. Returns one struck cache, or null.
    public static Thing? Punish(Thing? bench)
    {
        IEnumerable<Map> maps = bench is { Spawned: true } ? new[] { bench.Map } : Find.Maps.Where(m => m.IsPlayerHome);
        Thing? struck = null;
        foreach (Map map in maps.ToList())
        {
            foreach (CompMeditationCache cache in MapComponent_MeditationPower.Of(map).Caches)
            {
                map.weatherManager.eventHandler.AddEvent(new WeatherEvent_GoldenBeam(map, cache.parent.Position));
                cache.Empty();
                struck ??= cache.parent;
            }
        }
        return struck;
    }

    public static void Flash(Thing bench, float size)
    {
        if (!bench.Spawned)
        {
            return;
        }
        FleckCreationData glow = FleckMaker.GetDataStatic(bench.TrueCenter(), bench.Map, FleckDefOf.LightningGlow, size);
        glow.instanceColor = Gold;
        bench.Map.flecks.CreateFleck(glow);
    }

    private static List<ResearchProjectDef>? all;
    private static List<(ResearchProjectDef research, DefModExtension_LightPact grant)>? grants;

    // In DefDatabase order, which is stable for a given mod list.
    public static List<ResearchProjectDef> All => all ??= DefDatabase<ResearchProjectDef>.AllDefsListForReading
        .Where(r => r.HasModExtension<DefModExtension_LightPact>()).ToList();

    private static List<(ResearchProjectDef research, DefModExtension_LightPact grant)> Grants =>
        grants ??= All.Select(r => (r, r.GetModExtension<DefModExtension_LightPact>())).ToList();

    // What the finished cache pacts add to every meditation cache.
    public static float CacheBonus
    {
        get
        {
            float bonus = 0f;
            foreach ((ResearchProjectDef research, DefModExtension_LightPact grant) in Grants)
            {
                if (research.IsFinished)
                {
                    bonus += grant.cacheBonus;
                }
            }
            return bonus;
        }
    }

    // The best quality a finished offering quality pact grants; normal without any.
    public static QualityCategory OfferingQuality
    {
        get
        {
            QualityCategory quality = QualityCategory.Normal;
            foreach ((ResearchProjectDef research, DefModExtension_LightPact grant) in Grants)
            {
                if (research.IsFinished && grant.offeringQuality > quality)
                {
                    quality = grant.offeringQuality;
                }
            }
            return quality;
        }
    }

    public static bool IsBench(Thing thing) => thing.TryGetComp<CompBlessingBench>() != null;

    // The colony's blessing benches, where pacts of the light are made.
    public static IEnumerable<Thing> BenchesOn(Map map) => map.listerBuildings.allBuildingsColonist.Where(IsBench);
}

public class CompProperties_LightPact : CompProperties
{
    public CompProperties_LightPact()
    {
        compClass = typeof(CompLightPact);
    }
}

// The blessing bench's pacts of the light, driven from its Pacts tab (ITab_LightPacts). An Orientis pawn communes here
// for a light pact research or for the touch of the holy, and the light names a good deed as its price.
public class CompLightPact : ThingComp
{
    // What the pawn on their way here is asking for. One at a time.
    private Pawn? pendingPawn;
    private ResearchProjectDef? pendingResearch;
    private BodyPartRecord? pendingTouchPart;

    public Pawn? PendingPawn => pendingPawn;

    public ResearchProjectDef? PendingResearch => pendingResearch;

    // Someone other than this pawn is communing with the light, at any bench on the map.
    private bool CommuningOtherThan(Pawn? self) => parent.Map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer)
        .Any(p => p != self && p.CurJobDef == BOR_LightPactDefOf.BOR_LightPactCommune);

    // Why this pact cannot be made right now, or null if it can. A null research is the touch of the holy.
    public string? BlockReason(ResearchProjectDef? research, Pawn? self = null)
    {
        if (research != null && !research.PrerequisitesCompleted)
        {
            IEnumerable<ResearchProjectDef> missing = (research.prerequisites ?? new List<ResearchProjectDef>())
                .Concat(research.hiddenPrerequisites ?? new List<ResearchProjectDef>()).Where(p => !p.IsFinished);
            return "BOR_LightPact_NeedsPact".Translate(missing.Select(p => p.LabelCap.Resolve()).ToCommaList());
        }
        if (LightPacts.Active is QuestPart_LightPact active)
        {
            return "BOR_LightPact_Active".Translate(active.RewardLabel);
        }
        if (CommuningOtherThan(self))
        {
            return "BOR_LightPact_Communing".Translate();
        }
        return null;
    }

    // Why this pawn cannot make the pact, or null if they can. The touch goes to the pawn who asks, once per pawn.
    public string? PawnBlockReason(Pawn pawn, bool touch)
    {
        if (!Orientis.IsOrientis(pawn))
        {
            return "BOR_LightPact_OrientisOnly".Translate();
        }
        if (pawn.Downed)
        {
            return "BOR_DarkPact_PawnDowned".Translate();
        }
        if (!pawn.Spawned || pawn.Map != parent.Map || !pawn.CanReach(parent, PathEndMode.InteractionCell, Danger.Deadly))
        {
            return "NoPath".Translate();
        }
        if (touch && Blessings.HasTouch(pawn))
        {
            return "BOR_LightPact_AlreadyTouched".Translate();
        }
        if (touch && !TouchParts(pawn).Any())
        {
            return "BOR_LightPact_NoPart".Translate();
        }
        return null;
    }

    // The parts the light could touch on this pawn: what a blessing bench can bless.
    public static IEnumerable<BodyPartRecord> TouchParts(Pawn pawn) => Blessings.Blessable(pawn, Blessings.BenchParts);

    // Sends the pawn to commune. A null research asks for the touch of the holy on the given part.
    public void Order(Pawn pawn, ResearchProjectDef? research, BodyPartRecord? touchPart)
    {
        bool touch = research == null;
        if (BlockReason(research) != null || PawnBlockReason(pawn, touch) != null || (research?.IsFinished ?? false)
            || touch && (touchPart == null || !TouchParts(pawn).Contains(touchPart)))
        {
            return;
        }
        pendingPawn = pawn;
        pendingResearch = research;
        pendingTouchPart = touchPart;
        if (!pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(BOR_LightPactDefOf.BOR_LightPactCommune, parent), JobTag.Misc))
        {
            ClearPending();
        }
    }

    private void ClearPending()
    {
        pendingPawn = null;
        pendingResearch = null;
        pendingTouchPart = null;
    }

    // The communion is over: the light names its deed.
    public void StartPact(Pawn pawn)
    {
        ResearchProjectDef? research = pendingResearch;
        BodyPartRecord? touchPart = pendingTouchPart;
        bool mine = pawn == pendingPawn;
        ClearPending();
        if (!mine || LightPacts.Active != null || (research?.IsFinished ?? false) || research == null && touchPart == null)
        {
            return;
        }
        Slate slate = new();
        if (research != null)
        {
            slate.Set("research", research);
        }
        else
        {
            slate.Set("touchPart", touchPart);
        }
        slate.Set("pawn", pawn);
        slate.Set("bench", (Thing)parent);
        Quest quest = QuestUtility.GenerateQuestAndMakeAvailable(BOR_LightPactDefOf.BOR_LightPact, slate);
        if (quest == null)
        {
            return;
        }
        QuestUtility.SendLetterQuestAvailable(quest);
        LightPacts.Flash(parent, 6f);
    }

    public static void ConfirmAbandon() =>
        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("BOR_LightPact_AbandonConfirm".Translate(),
            () => LightPacts.Active?.Fail("BOR_LightPact_Reason_Abandoned".Translate()), true));

    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        foreach (Gizmo gizmo in base.CompGetGizmosExtra())
        {
            yield return gizmo;
        }
        if (!DebugSettings.godMode || parent.Faction != Faction.OfPlayer)
        {
            yield break;
        }
        QuestPart_LightPact? active = LightPacts.Active;
        if (active == null)
        {
            // The next pact made asks for the chosen deed, if its guard lets it.
            yield return new Command_Action
            {
                defaultLabel = "DEV: next light pact deed" + (QuestNode_Root_LightPact.forcedObjective is { } forced ? ": " + forced : ""),
                action = () => Find.WindowStack.Add(new FloatMenu(((LightPactObjective[])Enum.GetValues(typeof(LightPactObjective)))
                    .Select(o => new FloatMenuOption(o.ToString(), () => QuestNode_Root_LightPact.forcedObjective = o)).ToList()))
            };
            yield break;
        }
        yield return new Command_Action { defaultLabel = "DEV: complete light pact", action = () => active.Succeed() };
        yield return new Command_Action { defaultLabel = "DEV: fail light pact", action = () => active.Fail("BOR_LightPact_Reason_Expired".Translate()) };
        yield return new Command_Action { defaultLabel = "DEV: 100 ticks left", action = () => active.DevSetTicksLeft(100) };
    }

    public override string CompInspectStringExtra()
    {
        QuestPart_LightPact? active = LightPacts.Active;
        if (active == null)
        {
            return null!;
        }
        return "BOR_LightPact_Inspect".Translate(active.RewardLabel, active.StatusLine, active.TicksLeft.ToStringTicksToPeriod());
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_References.Look(ref pendingPawn, "lightPactPawn");
        Scribe_Defs.Look(ref pendingResearch, "lightPactResearch");
        Scribe_BodyParts.Look(ref pendingTouchPart, "lightPactTouchPart");
    }
}

// An Orientis pawn communing with the light at the blessing bench, for what the bench holds pending for them.
public class JobDriver_LightPactCommune : JobDriver
{
    private const TargetIndex BenchInd = TargetIndex.A;
    private const int WorkTicks = 600;
    private const int FlashInterval = 60;
    private const int CheckInterval = 30;

    private int ticksDone;

    private Thing Bench => job.GetTarget(BenchInd).Thing;

    private CompLightPact? Comp => Bench.TryGetComp<CompLightPact>();

    // On its own layer, so communing never blocks a blessing at the same bench.
    public override bool TryMakePreToilReservations(bool errorOnFailed) =>
        pawn.Reserve(Bench, job, 1, -1, BOR_LightPactDefOf.BOR_BlessingBenchCommune, errorOnFailed);

    // The block reasons scan quests and pawns, so they are checked twice a second, not every tick.
    private bool Invalid => pawn.IsHashIntervalTick(CheckInterval)
        && (Comp is not CompLightPact comp || comp.PendingPawn != pawn || comp.BlockReason(comp.PendingResearch, pawn) != null);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(BenchInd);
        this.FailOn(() => Invalid);

        yield return Toils_Goto.GotoThing(BenchInd, PathEndMode.InteractionCell);

        Toil commune = ToilMaker.MakeToil("LightPactCommune");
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

        yield return Toils_General.Do(() => Comp?.StartPact(pawn));
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref ticksDone, "ticksDone");
    }
}
