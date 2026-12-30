using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace BeyondOurReach;

// Shared guard: vanilla despawns a pawn before TryAcceptThing, so a refused pawn is put back instead of vanishing.
public abstract class Building_TenebralCasket : Building_CryptosleepCasket
{
    public abstract AcceptanceReport CanAccept(Pawn pawn);

    public override bool Accepts(Thing thing) =>
        base.Accepts(thing) && !HasAnyContents && thing is Pawn pawn && CanAccept(pawn).Accepted;

    public override bool TryAcceptThing(Thing thing, bool allowSpecialEffects = true)
    {
        if (base.TryAcceptThing(thing, allowSpecialEffects))
        {
            OnAccepted((Pawn)thing);
            return true;
        }
        if (thing is Pawn pawn && !pawn.Spawned && pawn.holdingOwner == null && Spawned)
        {
            GenSpawn.Spawn(pawn, InteractionCell, Map);
        }
        return false;
    }

    protected virtual void OnAccepted(Pawn pawn)
    {
    }

    public Pawn? Occupant => ContainedThing as Pawn;

    public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn myPawn)
    {
        if (!HasAnyContents)
        {
            AcceptanceReport report = CanAccept(myPawn);
            if (!report.Accepted)
            {
                yield return new FloatMenuOption("CannotUseReason".Translate(report.Reason), null);
                yield break;
            }
        }
        foreach (FloatMenuOption option in base.GetFloatMenuOptions(myPawn))
        {
            yield return option;
        }
    }
}

// None: nobody has been ordered in. The pod only holds a mode while a pawn is inside or on the way, an operation is
// set up, or a transformation runs; otherwise it falls back to None.
public enum TenebralPodMode
{
    None,
    Stasis,
    Healing,
    Operating,
    Transformation
}

// The dark mirror's class (its pact comp and tab come from the def): bionic installator, healing pod, stasis pod and
// Umbral transformation chamber in one. In transformation mode a
// half-crystallized pawn is held for (100 - crystallized%)% of a year and released as an Umbral; there is no early exit.
// In healing mode an Umbral's lost parts grow back as well, since an Umbral takes no surgery.
public partial class Building_TenebralPod : Building_TenebralCasket
{
    private const int HealInterval = 60;
    private const float HealingMultiplier = 10f;
    private const float NaturalHealPerDay = 8f;
    // A day for each lost part: the Orientis pod's two days, halved as the mirror heals twice as fast (10x to its 5x).
    public const int RegrowTicks = GenDate.TicksPerDay;

    private TenebralPodMode mode = TenebralPodMode.None;
    private ThingOwner<Thing> ingredients;
    private RecipeDef? operation;
    private Pawn? operationTarget;
    private BodyPartRecord? operationPart;
    private float operationProgress;
    private int releaseTick = -1;
    private BodyPartRecord? regrowPart;
    private int regrowTicksDone;

    public Building_TenebralPod()
    {
        ingredients = new ThingOwner<Thing>(this);
    }

    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
        base.SpawnSetup(map, respawningAfterLoad);
        MapComponent_WorkBuildings.Of(map).pods.Add(this);
    }

    public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
    {
        MapComponent_WorkBuildings.Of(Map).pods.Remove(this);
        base.DeSpawn(mode);
    }

    public TenebralPodMode Mode => mode;

    public bool InMode => mode != TenebralPodMode.None;

    // The pod runs on the mirror's power: without it nobody gets in, whoever is inside is put out, and the portal goes dark.
    public bool Powered => DarkPacts.Powered(this);

    // The pod half of the dark mirror wakes with tenebral medicine; the mirror itself comes earlier, for the pacts.
    public static bool PodUnlocked => BOR_TenebralDefOf.BOR_Research_Medicine_III.IsFinished;

    private static string LockedReason => "BOR_TenebralPodLocked".Translate(BOR_TenebralDefOf.BOR_Research_Medicine_III.LabelCap);

    public Pawn? OperationTarget => operationTarget;

    public RecipeDef? Operation => operation;

    public bool Transforming => releaseTick >= 0;

    // The part growing back right now, if any.
    public BodyPartRecord? Regrowing => mode == TenebralPodMode.Healing && Occupant != null ? regrowPart : null;

    public float RegrowFraction => Mathf.Clamp01((float)regrowTicksDone / RegrowTicks);

    public int RegrowTicksLeft => Mathf.Max(0, RegrowTicks - regrowTicksDone);

    // Releases the hold without making an Umbral, so the occupant can be ejected before the pod is destroyed.
    public void AbortTransformation() => releaseTick = -1;

    public override AcceptanceReport CanAccept(Pawn pawn) => CanAcceptFor(pawn, mode);

    // Whether the pawn could lie in the pod if it were set to the given mode.
    public AcceptanceReport CanAcceptFor(Pawn pawn, TenebralPodMode forMode)
    {
        if (!pawn.RaceProps.Humanlike)
        {
            return false;
        }
        if (!PodUnlocked)
        {
            return LockedReason;
        }
        if (!Powered)
        {
            return "NoPower".Translate();
        }
        if (forMode == TenebralPodMode.None)
        {
            return "BOR_TenebralPodNoMode".Translate();
        }
        // Healing is for the pawns dark medicine answers to: tenebral (implants or a crystallizing brain) or Umbral.
        if (forMode == TenebralPodMode.Healing && !DarkMedicine.IsAttuned(pawn))
        {
            return "BOR_TenebralPodNeedsTenebral".Translate();
        }
        if (forMode == TenebralPodMode.Operating && operation != null && operationTarget != null && !operationTarget.Dead && pawn != operationTarget)
        {
            return "BOR_TenebralPodReservedFor".Translate(operationTarget.LabelShortCap);
        }
        if (forMode == TenebralPodMode.Transformation)
        {
            if (Umbral.IsUmbral(pawn))
            {
                return "BOR_UmbralPodAlreadyUmbral".Translate();
            }
            if (!Crystallization.ReadyForPod(pawn))
            {
                return "BOR_UmbralPodNotCrystallized".Translate(Crystallization.Fraction(pawn).ToStringPercent("0.0"),
                    TenebralPsychosis.BreakSettings.podThreshold.ToStringPercent());
            }
        }
        return true;
    }

    public bool PodBusy(Pawn patient) => (HasAnyContents && Occupant != patient) || Transforming;

    // Sets the pod up from the window and sends the pawn in: walking, or carried by a colonist when they are a
    // prisoner or cannot walk. Returns a reason when nobody can bring them.
    public string? Order(Pawn patient, TenebralPodMode newMode, RecipeDef? recipe, BodyPartRecord? part)
    {
        Pawn? carrier = null;
        bool walks = patient != Occupant && !patient.IsPrisonerOfColony && !patient.Downed
            && patient.health.capacities.CapableOf(PawnCapacityDefOf.Moving) && patient.CanReach(this, PathEndMode.InteractionCell, Danger.Deadly);
        if (patient != Occupant && !walks)
        {
            carrier = patient.Map.mapPawns.FreeColonistsSpawned
                .Where(c => c != patient && !c.IsSlave && !c.Downed && c.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation)
                    && c.CanReserveAndReach(patient, PathEndMode.OnCell, Danger.Deadly) && c.CanReach(this, PathEndMode.InteractionCell, Danger.Deadly)
                    && c.CanReserve(this))
                .OrderBy(c => c.Position.DistanceToSquared(patient.Position)).FirstOrDefault();
            if (carrier == null)
            {
                return "BOR_PodNobodyToCarry".Translate(patient.LabelShortCap);
            }
        }
        // Checked before anything changes, so a refused order leaves the mode, operation and ingredients as they were.
        if (walks && !patient.CanReserve(this))
        {
            return "BOR_PodOrderRefused".Translate(patient.LabelShortCap);
        }
        SetMode(newMode);
        if (newMode == TenebralPodMode.Operating && recipe != null && part != null)
        {
            StartOperation(patient, recipe, part);
        }
        if (patient == Occupant)
        {
            OnAccepted(patient);
        }
        else if (carrier != null)
        {
            Job carry = JobMaker.MakeJob(JobDefOf.CarryToCryptosleepCasket, patient, this);
            carry.count = 1;
            if (!carrier.jobs.TryTakeOrderedJob(carry, JobTag.Misc))
            {
                RefreshMode();
                return "BOR_PodOrderRefused".Translate(carrier.LabelShortCap);
            }
        }
        else if (!patient.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.EnterCryptosleepCasket, this), JobTag.Misc))
        {
            RefreshMode();
            return "BOR_PodOrderRefused".Translate(patient.LabelShortCap);
        }
        return null;
    }

    protected override void OnAccepted(Pawn pawn)
    {
        if (mode == TenebralPodMode.Transformation)
        {
            float remaining = 1f - Crystallization.Fraction(pawn);
            releaseTick = Find.TickManager.TicksGame + Mathf.RoundToInt(remaining * GenDate.TicksPerYear);
            UmbralPacts.Notify_EnteredPod(pawn);
        }
    }

    public override bool CanOpen => !Transforming && base.CanOpen;

    // Operation recipes: anything installed from a tenebral organ or appendage. Not RecipeDef.IsSurgery, which is
    // only true for recipes linked to a race and so misses most of the tenebral installs. Checks workerClass, not Worker:
    // another mod's recipe can have a null workerClass, and Worker throws on it.
    public static bool IsTenebralOperation(RecipeDef recipe) =>
        recipe.addsHediff != null
        && (typeof(Recipe_InstallArtificialBodyPart).IsAssignableFrom(recipe.workerClass)
            || typeof(Recipe_InstallNaturalBodyPart).IsAssignableFrom(recipe.workerClass)
            || typeof(Recipe_InstallImplant).IsAssignableFrom(recipe.workerClass))
        && recipe.ingredients.Any(i => i.filter.Allows(BOR_TenebralDefOf.BOR_TenebralOrgan) || i.filter.Allows(BOR_TenebralDefOf.BOR_TenebralAppendage));

    public static string PrerequisitesLabel(RecipeDef recipe)
    {
        IEnumerable<ResearchProjectDef> unfinished = (recipe.researchPrerequisites ?? new List<ResearchProjectDef>())
            .Concat(recipe.researchPrerequisite != null ? new[] { recipe.researchPrerequisite } : System.Array.Empty<ResearchProjectDef>())
            .Where(r => !r.IsFinished);
        return unfinished.Select(r => r.LabelCap.ToString()).Distinct().ToCommaList();
    }

    private static List<RecipeDef>? operations;

    public static List<RecipeDef> Operations => operations ??= DefDatabase<RecipeDef>.AllDefs.Where(IsTenebralOperation).OrderBy(r => r.label).ToList();

    private static HashSet<RecipeDef>? operationSet;

    // Operations as a set, for the per-recipe check that hides them from the Operations tab.
    public static HashSet<RecipeDef> OperationSet => operationSet ??= new HashSet<RecipeDef>(Operations);

    // Whether the chosen part can take the operation on this pawn (already has it, missing parent, crystallized...).
    private bool OperationFits(Pawn pawn) =>
        operation != null && operationPart != null && operation.Worker.GetPartsToApplyOn(pawn, operation).Contains(operationPart);

    // The organ/appendage and femtoclusters the operation needs; other surgery ingredients are not used by the pod.
    public static IEnumerable<ThingDefCountClass> Requirements(RecipeDef recipe)
    {
        ThingDef[] allowed = { BOR_TenebralDefOf.BOR_TenebralOrgan, BOR_TenebralDefOf.BOR_TenebralAppendage, BOR_TenebralDefOf.BOR_Femtoclusters };
        foreach (IngredientCount ing in recipe.ingredients)
        {
            ThingDef? def = allowed.FirstOrDefault(d => ing.filter.Allows(d));
            if (def != null)
            {
                yield return new ThingDefCountClass(def, Mathf.Max(1, Mathf.RoundToInt(ing.GetBaseCount())));
            }
        }
    }

    public int Missing(ThingDef def)
    {
        if (operation == null)
        {
            return 0;
        }
        int needed = Requirements(operation).Where(r => r.thingDef == def).Sum(r => r.count);
        return Mathf.Max(0, needed - ingredients.TotalStackCountOfDef(def));
    }

    public IEnumerable<ThingDefCountClass> MissingIngredients()
    {
        if (operation == null)
        {
            yield break;
        }
        foreach (ThingDefCountClass r in Requirements(operation))
        {
            int missing = Missing(r.thingDef);
            if (missing > 0)
            {
                yield return new ThingDefCountClass(r.thingDef, missing);
            }
        }
    }

    public bool WantsIngredients => mode == TenebralPodMode.Operating && operation != null && MissingIngredients().Any();

    public void AddIngredient(Thing thing)
    {
        int take = Mathf.Min(thing.stackCount, Missing(thing.def));
        if (take <= 0)
        {
            return;
        }
        Thing part = thing.SplitOff(take);
        if (!ingredients.TryAdd(part))
        {
            GenPlace.TryPlaceThing(part, InteractionCell, Map, ThingPlaceMode.Near);
        }
    }

    private void DropIngredients()
    {
        if (Spawned)
        {
            ingredients.TryDropAll(InteractionCell, Map, ThingPlaceMode.Near);
        }
    }

    public void SetMode(TenebralPodMode newMode)
    {
        if (Transforming)
        {
            return;
        }
        if (mode != newMode)
        {
            ResetRegrowth();
        }
        mode = newMode;
        if (newMode != TenebralPodMode.Operating)
        {
            CancelOperation();
        }
    }

    private void CancelOperation()
    {
        operation = null;
        operationPart = null;
        operationTarget = null;
        operationProgress = 0f;
        DropIngredients();
    }

    // The pod ticks every tick (healing needs it), which never calls TickRare, so this runs from Tick on the rare interval.
    private void RareStep()
    {
        CheckGeneForge();
        RefreshMode();
        Pawn? pawn = Occupant;
        if (pawn != null && Transforming && Find.TickManager.TicksGame >= releaseTick)
        {
            Release(pawn);
            return;
        }
        if (pawn == null || mode != TenebralPodMode.Operating || operation == null || operationPart == null || MissingIngredients().Any() || !OperationFits(pawn))
        {
            return;
        }
        // One step, as long as the recipe's own work amount.
        operationProgress += GenTicks.TickRareInterval;
        if (operationProgress >= operation.workAmount)
        {
            Install(pawn);
        }
    }

    private void Release(Pawn pawn)
    {
        releaseTick = -1;
        Umbral.MakeUmbral(pawn);
        EjectContents();
        if (pawn.Faction == Faction.OfPlayer)
        {
            Find.LetterStack.ReceiveLetter("BOR_UmbralEmergedLabel".Translate(pawn.LabelShortCap),
                "BOR_UmbralEmergedText".Translate(pawn.Named("PAWN")), LetterDefOf.PositiveEvent, pawn);
        }
    }

    protected override void Tick()
    {
        base.Tick();
        if (HasAnyContents && !Powered)
        {
            PowerLost();
        }
        if (this.IsHashIntervalTick(GenTicks.TickRareInterval))
        {
            RareStep();
        }
        if (mode == TenebralPodMode.Healing && this.IsHashIntervalTick(HealInterval) && Occupant is Pawn pawn)
        {
            Heal(pawn);
        }
    }

    private static List<Hediff_Injury> Injuries(Pawn pawn)
    {
        List<Hediff_Injury> injuries = new();
        pawn.health.hediffSet.GetHediffs(ref injuries, h => h.CanHealNaturally() || h.Bleeding);
        return injuries;
    }

    // Whether healing mode still has something to do for the pawn: an injury to close or, for an Umbral, a part to regrow.
    public static bool NeedsHealing(Pawn pawn) => Injuries(pawn).Count > 0 || Umbral.LostParts(pawn).Any();

    // Each injury heals at ten times the natural rate, so more injuries heal more in total, and an Umbral's lost parts
    // grow back; the pod opens when nothing is left to do.
    private void Heal(Pawn pawn)
    {
        float amount = NaturalHealPerDay * HealingMultiplier * pawn.GetStatValue(StatDefOf.InjuryHealingFactor) * HealInterval / GenDate.TicksPerDay;
        foreach (Hediff_Injury injury in Injuries(pawn))
        {
            if (!injury.IsTended())
            {
                injury.Tended(1f, 1f);
            }
            injury.Heal(amount);
            // The pawn does not tick in the pod, so its own health tick never clears an injury healed to nothing.
            if (injury.ShouldRemove)
            {
                pawn.health.RemoveHediff(injury);
            }
        }
        // A fresh stump is no injury, but it would bleed again outside.
        foreach (Hediff_MissingPart stump in pawn.health.hediffSet.GetMissingPartsCommonAncestors().ToList())
        {
            if (stump.IsFresh)
            {
                stump.Tended(1f, 1f);
            }
        }
        Regrow(pawn);
        if (!NeedsHealing(pawn))
        {
            EjectContents();
        }
    }

    // One lost part at a time, the largest first.
    private void Regrow(Pawn pawn)
    {
        if (regrowPart == null || !pawn.health.hediffSet.PartIsMissing(regrowPart))
        {
            regrowPart = Umbral.LostParts(pawn).FirstOrDefault();
            regrowTicksDone = 0;
        }
        if (regrowPart == null)
        {
            return;
        }
        regrowTicksDone += HealInterval;
        if (regrowTicksDone < RegrowTicks)
        {
            return;
        }
        BodyPartRecord part = regrowPart;
        ResetRegrowth();
        Umbral.Regrow(pawn, part);
        Messages.Message("BOR_MirrorRegrown".Translate(pawn.LabelShortCap, part.Label), this, MessageTypeDefOf.PositiveEvent);
    }

    // Growth is not kept for later: a part still growing when the pawn comes out, or the mode changes, starts over.
    // It also keeps one pawn's part from being taken for the next pawn's, who has the same body.
    private void ResetRegrowth()
    {
        regrowPart = null;
        regrowTicksDone = 0;
    }

    private void Install(Pawn pawn)
    {
        RecipeDef recipe = operation!;
        BodyPartRecord part = operationPart!;
        if (recipe.addsHediff.hediffClass != null && typeof(Hediff_AddedPart).IsAssignableFrom(recipe.addsHediff.hediffClass))
        {
            MedicalRecipesUtility.RestorePartAndSpawnAllPreviousParts(pawn, part, InteractionCell, Map);
        }
        pawn.health.AddHediff(recipe.addsHediff, part);
        ingredients.ClearAndDestroyContents();
        operation = null;
        operationPart = null;
        operationTarget = null;
        operationProgress = 0f;
        Messages.Message("BOR_TenebralPodInstalled".Translate(pawn.LabelShortCap, recipe.addsHediff.label), this, MessageTypeDefOf.PositiveEvent);
        EjectContents();
    }

    // Called by the operation window. A different recipe drops what was loaded for the old one.
    public void StartOperation(Pawn target, RecipeDef recipe, BodyPartRecord part)
    {
        if (operation != recipe)
        {
            CancelOperation();
        }
        operation = recipe;
        operationPart = part;
        operationTarget = target;
        operationProgress = 0f;
    }

    // How many of a thing the colony has, counting what is already loaded in this pod.
    public int ColonyCount(ThingDef def) =>
        Map.listerThings.ThingsOfDef(def).Where(t => !t.IsForbidden(Faction.OfPlayer)).Sum(t => t.stackCount) + ingredients.TotalStackCountOfDef(def);

    public override IEnumerable<Gizmo> GetGizmos()
    {
        foreach (Gizmo g in base.GetGizmos())
        {
            if (Transforming && g is Command_Action eject && eject.defaultLabel == "CommandPodEject".Translate())
            {
                continue;
            }
            yield return g;
        }
        if (Faction != Faction.OfPlayer)
        {
            yield break;
        }
        Command_Action open = new()
        {
            defaultLabel = "BOR_TenebralPodMode".Translate(),
            defaultDesc = "BOR_TenebralPodModeDesc".Translate(),
            icon = BorIcons.Pod(mode),
            action = () => Find.WindowStack.Add(new Window_TenebralPod(this))
        };
        if (!PodUnlocked)
        {
            open.Disable(LockedReason);
        }
        else if (Transforming)
        {
            open.Disable("BOR_TenebralPodTransforming".Translate());
        }
        yield return open;
        if (Regrowing is BodyPartRecord regrowing)
        {
            yield return new Gizmo_MirrorRegrowth(this, regrowing);
        }
        if (DebugSettings.godMode && Regrowing != null)
        {
            yield return new Command_Action
            {
                defaultLabel = "DEV: finish regrowing part",
                defaultDesc = "God mode only. The part growing back in the mirror is done on the next healing step.",
                action = () => regrowTicksDone = RegrowTicks
            };
        }
        if (DebugSettings.godMode && Transforming)
        {
            yield return new Command_Action
            {
                defaultLabel = "DEV: finish in 100 ticks",
                defaultDesc = "God mode only. Sets the time left on the transformation to 100 ticks.",
                action = () => releaseTick = Find.TickManager.TicksGame + 100
            };
        }
        if (operation != null)
        {
            yield return new Command_Action
            {
                defaultLabel = "BOR_TenebralPodCancel".Translate(),
                defaultDesc = "BOR_TenebralPodCancelDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("UI/Designators/Cancel"),
                action = CancelOperation
            };
        }
    }

    // Only stasis is real cryptosleep; leaving after healing or an operation gives no cryptosleep sickness.
    // The chosen operation and its loaded ingredients stay for the next occupant.
    public override void EjectContents()
    {
        if (Transforming && !Destroyed)
        {
            return;
        }
        List<Pawn> pawns = innerContainer.OfType<Pawn>().ToList();
        base.EjectContents();
        operationProgress = 0f;
        ResetRegrowth();
        if (mode != TenebralPodMode.Stasis)
        {
            foreach (Pawn pawn in pawns)
            {
                Umbral.RemoveHediffs(pawn, HediffDefOf.CryptosleepSickness);
            }
        }
        RefreshMode();
    }

    // A transformation is aborted (the pawn comes out crystallized, not Umbral) so the eject isn't refused.
    private void PowerLost()
    {
        Pawn? pawn = Occupant;
        AbortTransformation();
        EjectContents();
        if (pawn != null)
        {
            Messages.Message("BOR_MirrorPowerLost".Translate(pawn.LabelShortCap), this, MessageTypeDefOf.NegativeEvent);
        }
    }

    // Drops back to no mode once nothing holds the pod: nobody inside or on the way, no operation set up, no
    // transformation. Sets the field directly, since SetMode would cancel the operation and drop its ingredients.
    private void RefreshMode()
    {
        if (InMode && !HasAnyContents && operation == null && !Transforming && !PawnOnTheWay())
        {
            mode = TenebralPodMode.None;
        }
    }

    // A player pawn walking in, or carrying someone in. Ordered jobs are queued first, so the queue counts too.
    private bool PawnOnTheWay()
    {
        if (!Spawned)
        {
            return false;
        }
        foreach (Pawn p in Map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer))
        {
            if (HeadsHere(p.CurJob) || p.jobs?.jobQueue != null && p.jobs.jobQueue.Any(q => HeadsHere(q.job)))
            {
                return true;
            }
        }
        return false;
    }

    private bool HeadsHere(Job? job) =>
        job != null
        && (job.def == JobDefOf.EnterCryptosleepCasket && job.targetA.Thing == this
            || job.def == JobDefOf.CarryToCryptosleepCasket && job.targetB.Thing == this);

    // The Path of Light ends a transformation by killing the pawn and destroying the pod. The hold is cleared first so
    // the corpse is ejected instead of being destroyed with the pod.
    public void DestroyWithOccupant()
    {
        releaseTick = -1;
        Occupant?.Kill(null);
        Kill();
    }

    public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
    {
        DropIngredients();
        DropForgeFemtoclusters();
        base.Destroy(mode);
    }

    public override string GetInspectString()
    {
        string text = base.GetInspectString();
        if (InMode)
        {
            text += "\n" + "BOR_TenebralPodModeInspect".Translate(("BOR_TenebralPodMode_" + mode).Translate());
        }
        if (Occupant != null && Transforming)
        {
            text += "\n" + "BOR_UmbralPodRemaining".Translate((releaseTick - Find.TickManager.TicksGame).ToStringTicksToPeriod());
        }
        if (Occupant is Pawn patient && Regrowing is BodyPartRecord regrowing)
        {
            text += "\n" + "BOR_MirrorRegrowing".Translate(regrowing.LabelCap, RegrowFraction.ToStringPercent(), RegrowTicksLeft.ToStringTicksToPeriod());
            int waiting = Umbral.LostParts(patient).Count() - 1;
            if (waiting > 0)
            {
                text += "\n" + "BOR_MirrorRegrowQueue".Translate(waiting);
            }
        }
        if (operation != null && operationPart != null)
        {
            text += "\n" + "BOR_TenebralPodOperation".Translate(operation.LabelCap, operationPart.LabelCap,
                (operationProgress / Mathf.Max(1f, operation.workAmount)).ToStringPercent());
            List<string> missing = MissingIngredients().Select(r => r.Label).ToList();
            if (missing.Count > 0)
            {
                text += "\n" + "BOR_TenebralPodMissing".Translate(missing.ToCommaList());
            }
            if (Occupant is Pawn pawn && !OperationFits(pawn))
            {
                text += "\n" + "BOR_TenebralPodDoesNotFit".Translate(pawn.LabelShortCap);
            }
            else if (Occupant == null)
            {
                text += "\n" + "BOR_TenebralPodWaitingForPatient".Translate();
            }
        }
        return text + GeneForgeInspect();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref mode, "podMode", TenebralPodMode.None);
        Scribe_Deep.Look(ref ingredients, "ingredients", this);
        Scribe_Defs.Look(ref operation, "operation");
        Scribe_References.Look(ref operationTarget, "operationTarget");
        Scribe_BodyParts.Look(ref operationPart, "operationPart");
        Scribe_Values.Look(ref operationProgress, "operationProgress");
        Scribe_Values.Look(ref releaseTick, "releaseTick", -1);
        Scribe_BodyParts.Look(ref regrowPart, "regrowPart");
        Scribe_Values.Look(ref regrowTicksDone, "regrowTicksDone");
        ExposeGeneForge();
        ingredients ??= new ThingOwner<Thing>(this);
    }
}

// Shown on the mirror while an Umbral's lost part grows back: the part, and a bar with how far along it is.
public class Gizmo_MirrorRegrowth : Gizmo
{
    private const float Width = 212f;

    private readonly Building_TenebralPod pod;
    private readonly BodyPartRecord part;

    public Gizmo_MirrorRegrowth(Building_TenebralPod pod, BodyPartRecord part)
    {
        this.pod = pod;
        this.part = part;
        Order = -100f;
    }

    public override float GetWidth(float maxWidth) => Width;

    public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
    {
        Rect rect = new(topLeft.x, topLeft.y, Width, Height);
        Widgets.DrawWindowBackground(rect);
        Rect inner = rect.ContractedBy(6f);
        Text.Font = GameFont.Small;
        Text.Anchor = TextAnchor.UpperLeft;
        string title = "BOR_MirrorRegrowGizmo".Translate(part.LabelCap);
        Widgets.Label(new Rect(inner.x, inner.y, inner.width, 24f), title.Truncate(inner.width));
        Rect bar = new(inner.x, inner.yMax - 28f, inner.width, 28f);
        Widgets.FillableBar(bar, pod.RegrowFraction);
        Text.Anchor = TextAnchor.MiddleCenter;
        Widgets.Label(bar, pod.RegrowFraction.ToStringPercent() + " · " + pod.RegrowTicksLeft.ToStringTicksToPeriod());
        Text.Anchor = TextAnchor.UpperLeft;
        if (pod.Occupant is Pawn patient)
        {
            TooltipHandler.TipRegion(rect, "BOR_MirrorRegrowGizmoTip".Translate(patient.LabelShortCap, part.Label,
                Umbral.LostParts(patient).Count(), Building_TenebralPod.RegrowTicks.ToStringTicksToPeriod()));
        }
        return new GizmoResult(GizmoState.Clear);
    }
}

// Carries a tenebral organ, appendage or femtoclusters into a Tenebral Pod waiting on an operation.
public class JobDriver_LoadTenebralPod : JobDriver
{
    private const TargetIndex ItemInd = TargetIndex.A;
    private const TargetIndex PodInd = TargetIndex.B;

    private Building_TenebralPod Pod => (Building_TenebralPod)job.GetTarget(PodInd).Thing;

    public override bool TryMakePreToilReservations(bool errorOnFailed) =>
        pawn.Reserve(job.GetTarget(ItemInd), job, 1, job.count, null, errorOnFailed);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(PodInd);
        this.FailOn(() => !Pod.WantsIngredients);
        yield return Toils_Goto.GotoThing(ItemInd, PathEndMode.ClosestTouch).FailOnDespawnedNullOrForbidden(ItemInd);
        yield return Toils_Haul.StartCarryThing(ItemInd, subtractNumTakenFromJobCount: true);
        yield return Toils_Goto.GotoThing(PodInd, PathEndMode.InteractionCell);
        Toil deposit = ToilMaker.MakeToil("LoadTenebralPod");
        deposit.initAction = () =>
        {
            Thing? carried = pawn.carryTracker.CarriedThing;
            if (carried == null)
            {
                return;
            }
            Pod.AddIngredient(carried);
            // A whole stack moves into the pod and leaves the pawn's hands, so look at what is still carried.
            if (pawn.carryTracker.CarriedThing != null)
            {
                pawn.carryTracker.TryDropCarriedThing(pawn.Position, ThingPlaceMode.Near, out _);
            }
        };
        deposit.defaultCompleteMode = ToilCompleteMode.Instant;
        yield return deposit;
    }
}

public class WorkGiver_LoadTenebralPod : WorkGiver_Scanner
{
    public override PathEndMode PathEndMode => PathEndMode.InteractionCell;

    public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
    {
        foreach (Building_TenebralPod pod in MapComponent_WorkBuildings.Of(pawn.Map).pods)
        {
            if (pod.Faction == Faction.OfPlayer && pod.WantsIngredients)
            {
                yield return pod;
            }
        }
    }

    public override bool ShouldSkip(Pawn pawn, bool forced = false) => !PotentialWorkThingsGlobal(pawn).Any();

    public override Job? JobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        if (t is not Building_TenebralPod pod || !pod.WantsIngredients || t.IsForbidden(pawn) || !pawn.CanReach(t, PathEndMode.InteractionCell, Danger.Some))
        {
            return null;
        }
        foreach (ThingDefCountClass need in pod.MissingIngredients())
        {
            Thing? item = GenClosest.ClosestThingReachable(pawn.Position, pawn.Map, ThingRequest.ForDef(need.thingDef), PathEndMode.ClosestTouch,
                TraverseParms.For(pawn), 9999f, x => !x.IsForbidden(pawn) && pawn.CanReserve(x, 1, -1, null, forced));
            if (item == null)
            {
                continue;
            }
            Job job = JobMaker.MakeJob(BOR_TenebralDefOf.BOR_LoadTenebralPod, item, pod);
            job.count = Mathf.Min(need.count, item.stackCount);
            return job;
        }
        return null;
    }
}

// Patched via the assembly-wide PatchAll in SettingsWindowPatch.
public static class TenebralPodPatches
{
    // Vanilla picks the first casket def with a free casket; skip pods that would refuse the pawn.
    [HarmonyPatch(typeof(Building_CryptosleepCasket), nameof(Building_CryptosleepCasket.FindCryptosleepCasketFor))]
    public static class FindCryptosleepCasketFor_Patch
    {
        public static void Postfix(Pawn p, Pawn traveler, bool ignoreOtherReservations, ref Building_CryptosleepCasket? __result)
        {
            if (__result == null || __result.Accepts(p))
            {
                return;
            }
            __result = null;
            float best = float.MaxValue;
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefs.Where(d => d.IsCryptosleepCasket))
            {
                foreach (Thing t in p.MapHeld.listerThings.ThingsOfDef(def))
                {
                    if (t is not Building_CryptosleepCasket casket || casket.HasAnyContents || !casket.Accepts(p)
                        || !traveler.CanReserveAndReach(casket, PathEndMode.InteractionCell, Danger.Deadly, 1, -1, null, ignoreOtherReservations))
                    {
                        continue;
                    }
                    float dist = casket.Position.DistanceToSquared(p.PositionHeld);
                    if (dist < best)
                    {
                        best = dist;
                        __result = casket;
                    }
                }
            }
        }
    }
}
