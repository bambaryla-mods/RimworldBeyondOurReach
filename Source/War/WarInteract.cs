using RimWorld;
using Verse;
using Verse.AI;

namespace BeyondOurReach;

// Finds the open mission that has a use for a thing, if any.
public static class WarInteract
{
    public static (QuestPart_WarMission part, string label)? For(Thing thing)
    {
        if (!GameComponent_War.Instance.InProgress)
        {
            return null;
        }
        foreach (QuestPart_WarMission part in WarMissions.Open)
        {
            if (part.ActionOn(thing) is string label)
            {
                return (part, label);
            }
        }
        return null;
    }
}

// "Wake them", "plant the crystal" and the rest: one right-click option, whatever the mission.
public class FloatMenuOptionProvider_WarMission : FloatMenuOptionProvider
{
    protected override bool Drafted => true;

    protected override bool Undrafted => true;

    protected override bool Multiselect => false;

    protected override bool RequiresManipulation => true;

    // People come twice, as things and as pawns.
    protected override FloatMenuOption? GetSingleOptionFor(Thing clickedThing, FloatMenuContext context) => clickedThing is Pawn ? null : Option(clickedThing, context.FirstSelectedPawn);

    protected override FloatMenuOption? GetSingleOptionFor(Pawn clickedPawn, FloatMenuContext context) => Option(clickedPawn, context.FirstSelectedPawn);

    private static FloatMenuOption? Option(Thing thing, Pawn? pawn)
    {
        if (pawn == null || !pawn.RaceProps.Humanlike || !pawn.IsFreeColonist || WarInteract.For(thing) is not var (_, label))
        {
            return null;
        }
        if (!pawn.CanReach(thing, PathEndMode.Touch, Danger.Deadly))
        {
            return new FloatMenuOption(label + ": " + "NoPath".Translate().CapitalizeFirst(), null);
        }
        return FloatMenuUtility.DecoratePrioritizedTask(new FloatMenuOption(label, () =>
        {
            Job job = JobMaker.MakeJob(BOR_WarMissionDefOf.BOR_War_MissionJob, thing);
            job.playerForced = true;
            pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        }, MenuOptionPriority.High), pawn, thing);
    }
}

// Walks up and does what the mission asks, for as long as it takes.
public class JobDriver_WarMission : JobDriver
{
    private int ticks;
    // Found once: looking through every quest on every tick would be a waste.
    private QuestPart_WarMission? part;

    private Thing Target => job.GetTarget(TargetIndex.A).Thing;

    private QuestPart_WarMission? Part => part ??= WarInteract.For(Target)?.part;

    private bool StillWanted => Part is { State: QuestPartState.Enabled } p && p.ActionOn(Target) != null;

    public override bool TryMakePreToilReservations(bool errorOnFailed) => pawn.Reserve(Target, job, 1, -1, null, errorOnFailed);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedOrNull(TargetIndex.A);
        this.FailOn(() => !StillWanted);
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
        Toil work = ToilMaker.MakeToil("WarMission");
        work.initAction = () => pawn.pather.StopDead();
        work.tickIntervalAction = delta =>
        {
            ticks += delta;
            pawn.rotationTracker.FaceTarget(Target);
            if (ticks >= Needed())
            {
                ReadyForNextToil();
            }
        };
        work.defaultCompleteMode = ToilCompleteMode.Never;
        work.handlingFacing = true;
        work.WithProgressBar(TargetIndex.A, () => (float)ticks / Needed());
        yield return work;
        yield return Toils_General.Do(() => Part?.Acted(Target, pawn));
    }

    private int Needed() => Part?.mission.ActTicks ?? 60;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref ticks, "ticks");
    }
}
