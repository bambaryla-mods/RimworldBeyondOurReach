using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace BeyondOurReach;

public class CompProperties_OrientisPodHealing : CompProperties
{
    // Meditation power drawn per day while a patient lies in the pod.
    public float powerPerDay = 1200f;

    // Injuries heal this many times faster than they would on their own.
    public float healingMultiplier = 5f;

    // How long one missing part takes to grow back.
    public int regrowTicks = 2 * GenDate.TicksPerDay;

    public CompProperties_OrientisPodHealing()
    {
        compClass = typeof(CompOrientisPodHealing);
    }
}

// The meditation pod's healing mode: an Orientis pawn laid inside has their injuries healed and their missing parts
// regrown, golden-scarred, for a heavy draw on the map's meditation power. The patient is held in the comp, not the
// building, so pods built before this existed gain it on load. A patient is not meditating: the pod makes no power and
// its shield stays down while they are inside.
public class CompOrientisPodHealing : ThingComp, IThingHolder
{
    private const int HealInterval = 60;
    private const float NaturalHealPerDay = 8f;

    private ThingOwner<Pawn> innerContainer;
    private BodyPartRecord? regrowPart;
    private int regrowTicksDone;

    public CompOrientisPodHealing()
    {
        innerContainer = new ThingOwner<Pawn>(this);
    }

    public CompProperties_OrientisPodHealing Props => (CompProperties_OrientisPodHealing)props;

    public Pawn? Patient => innerContainer.Count > 0 ? innerContainer[0] : null;

    // The part growing back right now, if any.
    public BodyPartRecord? Regrowing => Patient != null ? regrowPart : null;

    public float RegrowFraction => Mathf.Clamp01((float)regrowTicksDone / Mathf.Max(1, Props.regrowTicks));

    public ThingOwner GetDirectlyHeldThings() => innerContainer;

    public void GetChildHolders(List<IThingHolder> outChildren) =>
        ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());

    // Missing parts as the health tab lists them (only the topmost of a lost limb), largest first.
    public static IEnumerable<BodyPartRecord> MissingParts(Pawn pawn) =>
        pawn.health.hediffSet.GetMissingPartsCommonAncestors().Select(h => h.Part).OrderByDescending(p => Orientis.MaxHealth(p, pawn));

    private static bool Heals(Hediff_Injury injury) => injury.CanHealNaturally() || injury.Bleeding;

    public static bool NeedsHealing(Pawn pawn)
    {
        List<Hediff_Injury> injuries = new();
        pawn.health.hediffSet.GetHediffs(ref injuries, Heals);
        return injuries.Count > 0 || MissingParts(pawn).Any();
    }

    public AcceptanceReport CanAccept(Pawn pawn)
    {
        if (!pawn.RaceProps.Humanlike || !Orientis.IsOrientis(pawn))
        {
            return "BOR_OrientisPodOrientisOnly".Translate();
        }
        if (Patient != null)
        {
            return "BOR_OrientisPodOccupied".Translate(Patient.LabelShortCap);
        }
        if (!parent.Spawned || MapComponent_MeditationPower.Of(parent.Map).Stored <= 0f)
        {
            return "BOR_OrientisPodNoPower".Translate();
        }
        if (!NeedsHealing(pawn))
        {
            return "BOR_OrientisPodNothingToHeal".Translate(pawn.LabelShortCap);
        }
        return true;
    }

    // Takes the pawn in, walking or carried. A pawn the pod will not take is put back on the map instead of vanishing.
    public bool TryAccept(Pawn pawn)
    {
        if (!CanAccept(pawn).Accepted)
        {
            return false;
        }
        bool selected = pawn.DeSpawnOrDeselect();
        if (pawn.holdingOwner != null)
        {
            pawn.holdingOwner.TryTransferToContainer(pawn, innerContainer);
        }
        else
        {
            innerContainer.TryAdd(pawn);
        }
        if (!innerContainer.Contains(pawn))
        {
            if (!pawn.Spawned && pawn.holdingOwner == null)
            {
                GenSpawn.Spawn(pawn, parent.InteractionCell, parent.Map);
            }
            return false;
        }
        regrowPart = null;
        regrowTicksDone = 0;
        if (selected)
        {
            Find.Selector.Select(pawn, false, false);
        }
        return true;
    }

    public void Eject()
    {
        if (parent.Spawned)
        {
            innerContainer.TryDropAll(parent.InteractionCell, parent.Map, ThingPlaceMode.Near);
        }
        regrowPart = null;
        regrowTicksDone = 0;
    }

    // Destroyed, deconstructed or minified: whoever is inside steps out where the pod stood.
    public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
    {
        innerContainer.TryDropAll(parent.Position, map, ThingPlaceMode.Near);
        regrowPart = null;
        regrowTicksDone = 0;
        base.PostDeSpawn(map, mode);
    }

    public override void CompTick()
    {
        base.CompTick();
        if (!parent.IsHashIntervalTick(HealInterval) || Patient is not Pawn pawn)
        {
            return;
        }
        if (!MapComponent_MeditationPower.Of(parent.Map).TryDraw(Props.powerPerDay * HealInterval / GenDate.TicksPerDay))
        {
            Eject();
            Messages.Message("BOR_OrientisPodPowerOut".Translate(pawn.LabelShortCap), pawn, MessageTypeDefOf.NegativeEvent);
            return;
        }
        Heal(pawn);
        Regrow(pawn);
        if (!NeedsHealing(pawn))
        {
            Eject();
            Messages.Message("BOR_OrientisPodDone".Translate(pawn.LabelShortCap), pawn, MessageTypeDefOf.PositiveEvent);
        }
    }

    // Each injury heals at the multiplied natural rate, so more injuries heal more in total.
    private void Heal(Pawn pawn)
    {
        List<Hediff_Injury> injuries = new();
        pawn.health.hediffSet.GetHediffs(ref injuries, Heals);
        float amount = NaturalHealPerDay * Props.healingMultiplier * pawn.GetStatValue(StatDefOf.InjuryHealingFactor) * HealInterval / GenDate.TicksPerDay;
        foreach (Hediff_Injury injury in injuries)
        {
            if (!injury.IsTended())
            {
                injury.Tended(1f, 1f);
            }
            injury.Heal(amount);
        }
    }

    // One missing part at a time. The restored part comes back whole but marked: a permanent golden scar.
    private void Regrow(Pawn pawn)
    {
        if (regrowPart == null || !pawn.health.hediffSet.PartIsMissing(regrowPart))
        {
            regrowPart = MissingParts(pawn).FirstOrDefault();
            regrowTicksDone = 0;
        }
        if (regrowPart == null)
        {
            return;
        }
        regrowTicksDone += HealInterval;
        if (regrowTicksDone < Props.regrowTicks)
        {
            return;
        }
        BodyPartRecord part = regrowPart;
        pawn.health.RestorePart(part);
        Orientis.AddScar(pawn, part);
        regrowPart = null;
        regrowTicksDone = 0;
        Messages.Message("BOR_OrientisPodRegrown".Translate(pawn.LabelShortCap, part.Label), pawn, MessageTypeDefOf.PositiveEvent);
    }

    public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
    {
        foreach (FloatMenuOption option in base.CompFloatMenuOptions(selPawn))
        {
            yield return option;
        }
        AcceptanceReport report = CanAccept(selPawn);
        if (!report.Accepted)
        {
            yield return new FloatMenuOption("BOR_OrientisPodHealOption".Translate() + ": " + report.Reason, null);
            yield break;
        }
        if (!selPawn.CanReach(parent, PathEndMode.InteractionCell, Danger.Deadly))
        {
            yield return new FloatMenuOption("BOR_OrientisPodHealOption".Translate() + ": " + "NoPath".Translate().CapitalizeFirst(), null);
            yield break;
        }
        yield return new FloatMenuOption("BOR_OrientisPodHealOption".Translate(),
            () => selPawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(BOR_OrientisDefOf.BOR_EnterOrientisPod, parent), JobTag.Misc),
            BorIcons.OrientisMeditate, Color.white);
    }

    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        foreach (Gizmo gizmo in base.CompGetGizmosExtra())
        {
            yield return gizmo;
        }
        if (DebugSettings.godMode && Regrowing != null)
        {
            yield return new Command_Action
            {
                defaultLabel = "DEV: finish regrowing part",
                action = () => regrowTicksDone = Props.regrowTicks
            };
        }
    }

    public override string CompInspectStringExtra()
    {
        if (Patient is not Pawn pawn)
        {
            return null!;
        }
        string text = "BOR_OrientisPodPatient".Translate(pawn.LabelShortCap, Props.powerPerDay.ToString("F0"));
        if (Regrowing is BodyPartRecord part)
        {
            text += "\n" + "BOR_OrientisPodRegrowing".Translate(part.LabelCap, RegrowFraction.ToStringPercent());
        }
        return text;
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Deep.Look(ref innerContainer, "podPatient", this);
        Scribe_BodyParts.Look(ref regrowPart, "podRegrowPart");
        Scribe_Values.Look(ref regrowTicksDone, "podRegrowTicksDone");
        innerContainer ??= new ThingOwner<Pawn>(this);
    }
}

// An Orientis pawn walks to the pod and lies down in it to be healed.
public class JobDriver_EnterOrientisPod : JobDriver
{
    private const int EnterTicks = 60;

    private CompOrientisPodHealing Comp => job.GetTarget(TargetIndex.A).Thing.TryGetComp<CompOrientisPodHealing>();

    public override bool TryMakePreToilReservations(bool errorOnFailed) =>
        pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOn(() => !Comp.CanAccept(pawn).Accepted);
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.InteractionCell);
        Toil wait = Toils_General.Wait(EnterTicks);
        wait.FailOnCannotTouch(TargetIndex.A, PathEndMode.InteractionCell);
        wait.WithProgressBarToilDelay(TargetIndex.A);
        yield return wait;
        Toil enter = ToilMaker.MakeToil("EnterOrientisPod");
        enter.initAction = () => Comp.TryAccept(pawn);
        enter.defaultCompleteMode = ToilCompleteMode.Instant;
        yield return enter;
    }
}
