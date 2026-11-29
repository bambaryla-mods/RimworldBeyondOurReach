using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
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

    // An injury healed to nothing is only cleared by the pawn's own health tick, which does not run inside the pod.
    private static bool Heals(Hediff_Injury injury) => !injury.ShouldRemove && (injury.CanHealNaturally() || injury.Bleeding);

    public static bool NeedsHealing(Pawn pawn)
    {
        List<Hediff_Injury> injuries = new();
        pawn.health.hediffSet.GetHediffs(ref injuries, Heals);
        return injuries.Count > 0 || MissingParts(pawn).Any() || pawn.health.hediffSet.HasHediff(HediffDefOf.BloodLoss);
    }

    // What one healing step draws from the caches.
    private float DrawPerStep => Props.powerPerDay * HealInterval / GenDate.TicksPerDay;

    // Stored power a pawn needs to be let in: an hour of healing, so nobody walks in only to be put straight back out.
    private float MinPowerToEnter => Props.powerPerDay / GenDate.HoursPerDay;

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
        if (!parent.Spawned || MapComponent_MeditationPower.Of(parent.Map).Stored < MinPowerToEnter)
        {
            return "BOR_OrientisPodNoPower".Translate(MinPowerToEnter.ToString("F0"));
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

    // Destroyed, deconstructed or minified: whoever is inside steps out where the pod stood. A pod that is only being
    // moved (a gravship taking off despawns its buildings with WillReplace) keeps its patient, who travels inside it
    // like a pawn in any vanilla pod; put out here, they would be left behind on the old map.
    public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
    {
        if (mode != DestroyMode.WillReplace)
        {
            DropAt(map);
        }
        base.PostDeSpawn(map, mode);
    }

    // A pod destroyed while still holding someone (replaced outright) puts them out on the map it stood on.
    public override void PostDestroy(DestroyMode mode, Map previousMap)
    {
        if (previousMap != null)
        {
            DropAt(previousMap);
        }
        base.PostDestroy(mode, previousMap);
    }

    private void DropAt(Map map)
    {
        if (innerContainer.Count == 0)
        {
            return;
        }
        innerContainer.TryDropAll(parent.Position, map, ThingPlaceMode.Near);
        regrowPart = null;
        regrowTicksDone = 0;
    }

    public override void CompTick()
    {
        base.CompTick();
        if (!parent.IsHashIntervalTick(HealInterval) || Patient is not Pawn pawn)
        {
            return;
        }
        if (!MapComponent_MeditationPower.Of(parent.Map).TryDraw(DrawPerStep))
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

    // Blood loss recovers this much a day on its own when the def does not say.
    private const float BloodLossRecoveryPerDay = 0.33f;

    // Each injury heals at the multiplied natural rate, so more injuries heal more in total. The pawn does not tick in
    // here, so what its own health tick would do is done by hand: healed injuries are cleared, and lost blood comes
    // back at the same multiplied rate once nothing bleeds.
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
            if (injury.ShouldRemove)
            {
                pawn.health.RemoveHediff(injury);
            }
        }
        Hediff? bloodLoss = pawn.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.BloodLoss);
        if (bloodLoss != null && pawn.health.hediffSet.BleedRateTotal <= 0f)
        {
            float perDay = Mathf.Abs(HediffDefOf.BloodLoss.CompProps<HediffCompProperties_SeverityPerDay>()?.severityPerDay ?? BloodLossRecoveryPerDay);
            bloodLoss.Severity -= perDay * Props.healingMultiplier * HealInterval / GenDate.TicksPerDay;
            if (bloodLoss.ShouldRemove)
            {
                pawn.health.RemoveHediff(bloodLoss);
            }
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
        yield return new FloatMenuOption("BOR_OrientisPodHealOption".Translate(), () => OrderOrExplain(selPawn), BorIcons.OrientisMeditate, Color.white);
    }

    public void OrderOrExplain(Pawn patient)
    {
        string? refused = Order(patient);
        if (refused != null)
        {
            Messages.Message(refused, parent, MessageTypeDefOf.RejectInput, false);
        }
    }

    // True while an order is being placed, so a meditator stood up by it does not sit straight back down.
    private bool ordering;

    // A player pawn walking in, or carrying someone in. Ordered jobs are queued first, so the queue counts too.
    public bool Expecting
    {
        get
        {
            if (ordering)
            {
                return true;
            }
            if (!parent.Spawned)
            {
                return false;
            }
            foreach (Pawn p in parent.Map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer))
            {
                if (HeadsHere(p.CurJob) || p.jobs?.jobQueue != null && p.jobs.jobQueue.Any(q => HeadsHere(q.job)))
                {
                    return true;
                }
            }
            return false;
        }
    }

    private bool HeadsHere(Job? job) =>
        job != null
        && (job.def == BOR_OrientisDefOf.BOR_EnterOrientisPod && job.targetA.Thing == parent
            || job.def == BOR_OrientisDefOf.BOR_CarryToOrientisPod && job.targetB.Thing == parent);

    private bool MeditatingHere(Pawn? p) =>
        p != null && p.CurJobDef == BOR_OrientisDefOf.BOR_OrientisMeditate && p.CurJob.targetA.Thing == parent;

    // Whoever is meditating here, or on the way to, stands up: a patient ordered in comes first.
    private void EndMeditation()
    {
        foreach (Pawn p in parent.Map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer).ToList())
        {
            if (MeditatingHere(p))
            {
                p.jobs.EndCurrentJob(JobCondition.InterruptForced);
            }
        }
    }

    // Whether this pawn could reserve the pod once the meditators have stood up. Checked before anyone is disturbed, so
    // an order that cannot go through leaves the meditation alone.
    private bool PodFreeFor(Pawn actor) =>
        actor.CanReserve(parent) || MeditatingHere(parent.Map.reservationManager.FirstRespectedReserver(parent, actor));

    // Sends the pawn in: walking, or carried by a colonist when they are a prisoner or cannot walk. Returns the reason
    // when the order cannot be placed.
    public string? Order(Pawn patient)
    {
        AcceptanceReport report = CanAccept(patient);
        if (!report.Accepted)
        {
            return report.Reason.CapitalizeFirst();
        }
        if (!patient.Spawned || patient.Map != parent.Map)
        {
            return "BOR_PodOrderRefused".Translate(patient.LabelShortCap);
        }
        bool walks = !patient.IsPrisonerOfColony && !patient.Downed
            && patient.health.capacities.CapableOf(PawnCapacityDefOf.Moving) && patient.CanReach(parent, PathEndMode.InteractionCell, Danger.Deadly);
        Pawn? carrier = null;
        if (!walks)
        {
            carrier = patient.Map.mapPawns.FreeColonistsSpawned
                .Where(c => c != patient && !c.IsSlave && !c.Downed && c.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation)
                    && c.CanReserveAndReach(patient, PathEndMode.OnCell, Danger.Deadly) && c.CanReach(parent, PathEndMode.InteractionCell, Danger.Deadly)
                    && PodFreeFor(c))
                .OrderBy(c => c.Position.DistanceToSquared(patient.Position)).FirstOrDefault();
            if (carrier == null)
            {
                return "BOR_OrientisPodNobodyToCarry".Translate(patient.LabelShortCap);
            }
        }
        else if (!PodFreeFor(patient))
        {
            return "BOR_PodOrderRefused".Translate(patient.LabelShortCap);
        }
        ordering = true;
        try
        {
            EndMeditation();
            Pawn actor = carrier ?? patient;
            if (!actor.CanReserve(parent))
            {
                return "BOR_PodOrderRefused".Translate(actor.LabelShortCap);
            }
            Job job = carrier != null
                ? JobMaker.MakeJob(BOR_OrientisDefOf.BOR_CarryToOrientisPod, patient, parent)
                : JobMaker.MakeJob(BOR_OrientisDefOf.BOR_EnterOrientisPod, parent);
            job.count = 1;
            if (!actor.jobs.TryTakeOrderedJob(job, JobTag.Misc))
            {
                return "BOR_PodOrderRefused".Translate(actor.LabelShortCap);
            }
        }
        finally
        {
            ordering = false;
        }
        return null;
    }

    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        foreach (Gizmo gizmo in base.CompGetGizmosExtra())
        {
            yield return gizmo;
        }
        if (parent.Faction == Faction.OfPlayer)
        {
            Command_Action heal = new()
            {
                defaultLabel = "BOR_OrientisPodHealGizmo".Translate(),
                defaultDesc = "BOR_OrientisPodHealGizmoDesc".Translate(Props.powerPerDay.ToString("F0")),
                icon = BorIcons.Pod(TenebralPodMode.Healing),
                action = () => Find.WindowStack.Add(new Window_OrientisPod(this))
            };
            if (Patient != null)
            {
                heal.Disable("BOR_OrientisPodOccupied".Translate(Patient.LabelShortCap).CapitalizeFirst());
            }
            yield return heal;
            if (Patient != null)
            {
                yield return new Command_Action
                {
                    defaultLabel = "BOR_OrientisPodEject".Translate(),
                    defaultDesc = "BOR_OrientisPodEjectDesc".Translate(),
                    icon = ContentFinder<Texture2D>.Get("UI/Commands/PodEject"),
                    action = Eject
                };
            }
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

// A colonist carries an Orientis pawn who cannot walk, or a prisoner, to the pod and lays them in it.
public class JobDriver_CarryToOrientisPod : JobDriver
{
    private const TargetIndex TakeeInd = TargetIndex.A;
    private const TargetIndex PodInd = TargetIndex.B;
    private const int EnterTicks = 60;

    private Pawn Takee => (Pawn)job.GetTarget(TakeeInd).Thing;

    private CompOrientisPodHealing Comp => job.GetTarget(PodInd).Thing.TryGetComp<CompOrientisPodHealing>();

    public override bool TryMakePreToilReservations(bool errorOnFailed) =>
        pawn.Reserve(Takee, job, 1, -1, null, errorOnFailed) && pawn.Reserve(job.GetTarget(PodInd), job, 1, -1, null, errorOnFailed);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDestroyedOrNull(TakeeInd);
        this.FailOnDespawnedNullOrForbidden(PodInd);
        this.FailOnAggroMentalState(TakeeInd);
        this.FailOn(() => !Comp.CanAccept(Takee).Accepted);
        Toil goToTakee = Toils_Goto.GotoThing(TakeeInd, PathEndMode.OnCell).FailOnDestroyedNullOrForbidden(TakeeInd)
            .FailOn(() => !pawn.CanReach(Takee, PathEndMode.OnCell, Danger.Deadly))
            .FailOnSomeonePhysicallyInteracting(TakeeInd);
        Toil startCarrying = Toils_Haul.StartCarryThing(TakeeInd);
        Toil goToPod = Toils_Goto.GotoThing(PodInd, PathEndMode.InteractionCell);
        yield return Toils_Jump.JumpIf(goToPod, () => pawn.IsCarryingPawn(Takee));
        yield return goToTakee;
        yield return startCarrying;
        yield return goToPod;
        Toil wait = Toils_General.Wait(EnterTicks, PodInd);
        wait.FailOnCannotTouch(PodInd, PathEndMode.InteractionCell);
        wait.WithProgressBarToilDelay(PodInd);
        yield return wait;
        Toil lay = ToilMaker.MakeToil("CarryToOrientisPod");
        lay.initAction = () =>
        {
            if (!Comp.TryAccept(Takee) && pawn.carryTracker.CarriedThing != null)
            {
                pawn.carryTracker.TryDropCarriedThing(pawn.Position, ThingPlaceMode.Near, out _);
            }
        };
        lay.defaultCompleteMode = ToilCompleteMode.Instant;
        yield return lay;
    }
}

// Vanilla counts colonists inside pods it knows (caskets, transporters, biosculpters) as still present. The meditation
// pod's patient sits in a comp it does not know, so a colony whose only free colonist is healing would get the
// "everyone is gone" letter, and the map could be removed from under them.
// Patched via the assembly-wide PatchAll in SettingsWindowPatch.
[HarmonyPatch(typeof(MapPawns), "PlayerEjectablePodHolder")]
public static class MapPawns_PlayerEjectablePodHolder_Patch
{
    public static void Postfix(Thing thing, ref IThingHolder __result)
    {
        if (__result == null && thing.TryGetComp<CompOrientisPodHealing>() is { } pod)
        {
            __result = pod;
        }
    }
}
