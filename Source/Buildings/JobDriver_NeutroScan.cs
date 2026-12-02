using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace BeyondOurReach;

// The pawn the player sent from the Neutro tab works the condenser's console for as long as the tab stays open. They
// leave when it closes, when a deposit is found, when the power goes, when they get urgently hungry or very tired, or
// when an enemy comes near: the job is player-ordered, so vanilla's hostility response would not pull them away.
// Drafting and mental breaks interrupt it as they would any job.
public class JobDriver_NeutroScan : JobDriver
{
    private const TargetIndex CondenserInd = TargetIndex.A;
    private const float DangerRadius = 25f;
    private const int DangerCheckInterval = 60;

    private Thing Condenser => job.GetTarget(CondenserInd).Thing;

    private CompNeutroCondenser? Comp => Condenser?.TryGetComp<CompNeutroCondenser>();

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        return pawn.Reserve(Condenser, job, 1, -1, null, errorOnFailed);
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(CondenserInd);
        AddEndCondition(() =>
        {
            CompNeutroCondenser? comp = Comp;
            if (comp == null || !comp.Powered)
            {
                return JobCondition.Incompletable;
            }
            if (!comp.TabOpen || comp.HasDeposit || NeedsBreak())
            {
                return JobCondition.Succeeded;
            }
            return JobCondition.Ongoing;
        });

        yield return Toils_Goto.GotoThing(CondenserInd, PathEndMode.InteractionCell);

        Toil scan = ToilMaker.MakeToil("NeutroScan");
        scan.tickAction = () =>
        {
            pawn.rotationTracker.FaceTarget(Condenser);
            Comp?.NotifyScanning(pawn);
        };
        scan.defaultCompleteMode = ToilCompleteMode.Never;
        scan.WithEffect(EffecterDefOf.Research, CondenserInd);
        yield return scan;
    }

    private bool NeedsBreak()
    {
        return (pawn.needs?.food != null && pawn.needs.food.CurCategory >= HungerCategory.UrgentlyHungry)
            || (pawn.needs?.rest != null && pawn.needs.rest.CurCategory >= RestCategory.VeryTired)
            || (pawn.IsHashIntervalTick(DangerCheckInterval) && GenAI.EnemyIsNear(pawn, DangerRadius));
    }
}
