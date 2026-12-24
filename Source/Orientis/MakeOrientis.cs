using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace BeyondOurReach;

public class CompProperties_MakeOrientis : CompProperties
{
    // How long someone works at the bench before the beam strikes.
    public int workTicks = 2500;

    // Whatever the caches hold is spent. With less than this in all of them together, nothing can be started or finished.
    public float minStoredPower = 1f;

    // How long the beam is on screen.
    public int beamTicks = 60;

    public SoundDef? beamSound;

    public CompProperties_MakeOrientis()
    {
        compClass = typeof(CompMakeOrientis);
    }
}

// The offerings bench's one job for a pawn: the player picks someone of the colony, a colonist works at the bench, and a
// golden beam makes the chosen pawn Orientis wherever on the map they are. It cannot fail, and it empties the caches.
public class CompMakeOrientis : ThingComp
{
    private Pawn? target;
    private int workDone;

    public CompProperties_MakeOrientis Props => (CompProperties_MakeOrientis)props;

    public Pawn? Target => target;

    public float Progress => (float)workDone / Props.workTicks;

    private bool HasPower => MapComponent_MeditationPower.Of(parent.Map).Stored >= Props.minStoredPower;

    // Anyone who belongs to the colony. An Umbral has no human left in them for the light to take, which is why the Path
    // of Light kills them. Quest lodgers belong to someone else.
    public static bool CanBecomeOrientis(Pawn? pawn) => pawn is { Dead: false, Destroyed: false } && pawn.RaceProps.Humanlike
        && pawn.Faction == Faction.OfPlayer && !pawn.IsQuestLodger() && !pawn.IsMutant && !Orientis.IsOrientis(pawn) && !Umbral.IsUmbral(pawn);

    // Null when there is work to do here now.
    public string? BlockedReason()
    {
        if (target == null || !CanBecomeOrientis(target))
        {
            return "BOR_MakeOrientisNobody".Translate();
        }
        if (!target.Spawned || target.Map != parent.Map)
        {
            return "BOR_MakeOrientisAway".Translate(target.LabelShortCap);
        }
        return HasPower ? null : "BOR_MakeOrientisNoPower".Translate();
    }

    public void Choose(Pawn pawn)
    {
        target = pawn;
        workDone = 0;
        Messages.Message("BOR_MakeOrientisChosen".Translate(pawn.LabelShortCap), new LookTargets(parent, pawn), MessageTypeDefOf.NeutralEvent, historical: false);
    }

    private void Clear()
    {
        target = null;
        workDone = 0;
    }

    // One tick of someone's work. True once the pawn has been struck.
    public bool Work()
    {
        if (++workDone < Props.workTicks)
        {
            return false;
        }
        Strike();
        return true;
    }

    private void Strike()
    {
        Pawn pawn = target!;
        Clear();
        foreach (CompMeditationCache cache in MapComponent_MeditationPower.Of(parent.Map).Caches)
        {
            cache.Empty();
        }
        pawn.Map.weatherManager.eventHandler.AddEvent(new WeatherEvent_GoldenBeam(pawn.Map, pawn.Position, Props.beamTicks, Props.beamSound));
        GameComponent_OrientisPath.Instance.Transform(pawn);
        Find.LetterStack.ReceiveLetter("BOR_MakeOrientisDoneLabel".Translate(), "BOR_MakeOrientisDoneText".Translate(pawn.LabelShortCap),
            LetterDefOf.PositiveEvent, pawn);
    }

    public override void CompTickInterval(int delta)
    {
        base.CompTickInterval(delta);
        // Dead, gone from the colony or already Orientis by some other way.
        if (target != null && parent.IsHashIntervalTick(60, delta) && !CanBecomeOrientis(target))
        {
            Clear();
        }
    }

    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        foreach (Gizmo gizmo in base.CompGetGizmosExtra())
        {
            yield return gizmo;
        }
        if (parent.Faction != Faction.OfPlayer)
        {
            yield break;
        }
        if (target != null)
        {
            yield return new Command_Action
            {
                defaultLabel = "BOR_MakeOrientisCancel".Translate(),
                defaultDesc = "BOR_MakeOrientisCancelDesc".Translate(target.LabelShortCap),
                icon = ContentFinder<Texture2D>.Get("UI/Designators/Cancel"),
                action = Clear
            };
            if (DebugSettings.ShowDevGizmos)
            {
                yield return new Command_Action
                {
                    defaultLabel = "DEV: Finish making Orientis",
                    action = () =>
                    {
                        if (BlockedReason() == null)
                        {
                            Strike();
                        }
                    }
                };
            }
            yield break;
        }
        Command_Target command = new()
        {
            defaultLabel = "BOR_MakeOrientis".Translate(),
            defaultDesc = "BOR_MakeOrientisDesc".Translate(),
            icon = BorIcons.OrientisBlessing,
            targetingParams = new TargetingParameters
            {
                canTargetBuildings = false,
                canTargetAnimals = false,
                canTargetMechs = false,
                validator = t => CanBecomeOrientis(t.Thing as Pawn)
            },
            action = t => Choose(t.Pawn)
        };
        if (!HasPower)
        {
            command.Disable("BOR_MakeOrientisNoPower".Translate());
        }
        yield return command;
    }

    public override string? CompInspectStringExtra()
    {
        if (target == null)
        {
            return null;
        }
        string line = "BOR_MakeOrientisProgress".Translate(target.LabelShortCap, Progress.ToStringPercent());
        return BlockedReason() is { } reason ? line + "\n" + reason : line;
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_References.Look(ref target, "makeOrientisTarget");
        Scribe_Values.Look(ref workDone, "makeOrientisWork");
    }
}

public class WorkGiver_MakeOrientis : WorkGiver_Scanner
{
    public override ThingRequest PotentialWorkThingRequest => ThingRequest.ForDef(BOR_OrientisDefOf.BOR_Orientis_OfferingsBench);

    public override PathEndMode PathEndMode => PathEndMode.InteractionCell;

    // A dark pawn is kept off by the bench being forbidden to them, as with every Orientis building.
    public override Job? JobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        CompMakeOrientis? comp = t.TryGetComp<CompMakeOrientis>();
        if (comp?.Target == null || t.Faction != pawn.Faction || t.IsForbidden(pawn) || !pawn.CanReserve(t, 1, -1, null, forced))
        {
            return null;
        }
        // It takes someone else: the chosen pawn cannot call the light onto themselves.
        string? reason = comp.Target == pawn ? "BOR_MakeOrientisNotSelf".Translate().ToString() : comp.BlockedReason();
        if (reason != null)
        {
            JobFailReason.Is(reason);
            return null;
        }
        return JobMaker.MakeJob(BOR_OrientisDefOf.BOR_MakeOrientis, t);
    }
}

// The progress is the bench's, so whoever comes next carries on from where the last one stopped.
public class JobDriver_MakeOrientis : JobDriver
{
    private Thing Bench => job.GetTarget(TargetIndex.A).Thing;

    private CompMakeOrientis Comp => Bench.TryGetComp<CompMakeOrientis>();

    public override bool TryMakePreToilReservations(bool errorOnFailed) =>
        pawn.Reserve(Bench, job, 1, -1, null, errorOnFailed);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOn(() => Comp.Target == pawn || Comp.BlockedReason() != null);
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.InteractionCell);

        Toil work = ToilMaker.MakeToil("MakeOrientis");
        work.tickAction = () =>
        {
            pawn.rotationTracker.FaceTarget(Bench);
            if (Comp.Work())
            {
                EndJobWith(JobCondition.Succeeded);
            }
        };
        work.defaultCompleteMode = ToilCompleteMode.Never;
        work.WithProgressBar(TargetIndex.A, () => Comp.Progress);
        work.handlingFacing = true;
        yield return work;
    }
}
