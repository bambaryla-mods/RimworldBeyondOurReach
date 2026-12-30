#if DEBUG
using HarmonyLib;
using RimWorld;
using Verse;

namespace BeyondOurReach;

// In-game checks of the dark mirror's healing mode, run by the harness in SkipGateSelfTest.cs: start the game as
// described there and add -borselftestonly=mirror. Debug builds only.
public static class MirrorHealingSelfTest
{
    private const string UmbralArm = "BOR_UmbralBionicArm";

    private static BodyPartRecord Part(Pawn pawn, string def) => pawn.RaceProps.body.GetPartsWithDef(DefDatabase<BodyPartDef>.GetNamed(def))[0];

    // Lost the way a hit takes a part: fresh, so it bleeds.
    private static void Lose(Pawn pawn, BodyPartRecord part)
    {
        Hediff_MissingPart missing = (Hediff_MissingPart)HediffMaker.MakeHediff(HediffDefOf.MissingBodyPart, pawn, part);
        missing.lastInjury = HediffDefOf.Cut;
        missing.IsFresh = true;
        pawn.health.AddHediff(missing, part);
    }

    private static void Cut(Pawn pawn, float severity)
    {
        BodyPartRecord torso = pawn.RaceProps.body.corePart;
        Hediff_Injury cut = (Hediff_Injury)HediffMaker.MakeHediff(HediffDefOf.Cut, pawn, torso);
        cut.Severity = severity;
        pawn.health.AddHediff(cut, torso);
    }

    private static bool Hurt(Pawn pawn) => pawn.health.hediffSet.hediffs.Any(h => h is Hediff_Injury);

    private static bool Has(Pawn pawn, string hediff, BodyPartRecord part) => pawn.health.hediffSet.hediffs.Any(h => h.def.defName == hediff && h.Part == part);

    // The test mirror stands on no power net, so nothing else switches it on.
    private static bool On(Building_TenebralPod mirror)
    {
        mirror.TryGetComp<CompPowerTrader>().PowerOn = true;
        return true;
    }

    private static string State(Pawn pawn, Building_TenebralPod mirror) =>
        $"inside {mirror.Occupant}, mode {mirror.Mode}, regrowing {mirror.Regrowing?.Label} {mirror.RegrowFraction}, spawned {pawn.Spawned}, job {pawn.CurJobDef}, "
        + $"bleeding {pawn.health.hediffSet.BleedRateTotal}, " + string.Join("+", pawn.health.hediffSet.hediffs.Select(h => h.def.defName + "@" + h.Part?.Label + "=" + h.Severity));

    public static void Add(GameComponent_SkipGateSelfTest t, int stage)
    {
        if (stage > 0)
        {
            return;
        }
        Building_TenebralPod mirror = null!;
        Pawn wounded = null!, umbral = null!;
        BodyPartRecord arm = null!, nose = null!;
        t.ClearGround(20);
        t.Step("", () =>
        {
            Find.ResearchManager.FinishProject(BOR_TenebralDefOf.BOR_Research_Medicine_III, doCompletionLetter: false);
            mirror = (Building_TenebralPod)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("BOR_Research_Unlocker_III"));
            mirror.SetFactionDirect(Faction.OfPlayer);
            GenPlace.TryPlaceThing(mirror, Find.CurrentMap.Center, Find.CurrentMap, ThingPlaceMode.Near);
            return null;
        });

        t.Step("a wounded tenebral pawn is sent into the mirror to heal", () =>
        {
            wounded = DarknessSelfTest.Make(DarknessSelfTest.Ordinary, "Wounded");
            DarknessSelfTest.Install(wounded);
            Cut(wounded, 4f);
            On(mirror);
            return mirror.Order(wounded, TenebralPodMode.Healing, null, null);
        });
        t.Until("they lie down inside", 3000, () => On(mirror) && mirror.Occupant == wounded, () => State(wounded, mirror));
        t.Until("the mirror puts them out when the wound has closed", 6000, () => On(mirror) && wounded.Spawned, () => State(wounded, mirror));
        t.Step("healed, and the mirror is free again", () => !Hurt(wounded) && mirror.Occupant == null && !mirror.InMode ? null : State(wounded, mirror));

        t.Step("an Umbral who lost an Umbral arm and a nose is sent in", () =>
        {
            umbral = DarknessSelfTest.Make(DarknessSelfTest.Ordinary, "Shade");
            Umbral.MakeUmbral(umbral);
            arm = Part(umbral, "Shoulder");
            nose = Part(umbral, "Nose");
            umbral.health.AddHediff(DefDatabase<HediffDef>.GetNamed(UmbralArm), arm);
            Lose(umbral, arm);
            Lose(umbral, nose);
            List<BodyPartRecord> lost = Umbral.LostParts(umbral).ToList();
            if (Has(umbral, UmbralArm, arm) || lost.Count != 2 || lost[0] != arm || umbral.health.hediffSet.BleedRateTotal <= 0f)
            {
                return State(umbral, mirror);
            }
            On(mirror);
            return mirror.Order(umbral, TenebralPodMode.Healing, null, null);
        });
        t.Until("the Umbral lies down inside", 3000, () => On(mirror) && mirror.Occupant == umbral, () => State(umbral, mirror));
        t.Wait(130);
        t.Step("the arm grows first, and the mirror shows its progress", () =>
        {
            Find.Selector.ClearSelection();
            Find.Selector.Select(mirror);
            CameraJumper.TryJump(mirror);
            string inspect = mirror.GetInspectString();
            bool gizmo = mirror.GetGizmos().OfType<Gizmo_MirrorRegrowth>().Any();
            return mirror.Regrowing == arm && gizmo && inspect.Contains(arm.LabelCap) && mirror.RegrowFraction > 0f && mirror.RegrowFraction < 0.05f
                ? null : $"gizmo {gizmo}, inspect {inspect} | " + State(umbral, mirror);
        });
        t.Frames(10);
        t.Shot("mirror-regrowing");
        t.Wait(Building_TenebralPod.RegrowTicks / 2);
        t.Step("half a day later the arm is half grown and still missing", () =>
            mirror.Occupant == umbral && mirror.RegrowFraction > 0.45f && mirror.RegrowFraction < 0.6f && umbral.health.hediffSet.PartIsMissing(arm)
                ? null : State(umbral, mirror));
        t.Shot("mirror-regrowing-half");
        t.Until("within the day the arm is back as an Umbral arm", Building_TenebralPod.RegrowTicks, () => On(mirror) && Has(umbral, UmbralArm, arm),
            () => State(umbral, mirror));
        t.Wait(130);
        t.Step("the nose is next, and the Umbral stays inside", () => mirror.Occupant == umbral && mirror.Regrowing == nose ? null : State(umbral, mirror));
        t.Step("", () =>
        {
            // What the dev gizmo does: the rest of the day is not what is tested here.
            Traverse.Create(mirror).Field("regrowTicksDone").SetValue(Building_TenebralPod.RegrowTicks);
            return null;
        });
        t.Until("the mirror puts the Umbral out when nothing is left to regrow", 600, () => On(mirror) && umbral.Spawned, () => State(umbral, mirror));
        t.Step("whole again: the nose as it was, nothing bleeding, the mirror free", () =>
            // The parts under an added part stay marked missing, as under any bionic arm; the health tab lists none of them.
            !Umbral.LostParts(umbral).Any() && !umbral.health.hediffSet.hediffs.Any(h => h.Part == nose) && Has(umbral, UmbralArm, arm)
            && umbral.health.hediffSet.BleedRateTotal <= 0f && mirror.Occupant == null && mirror.Regrowing == null
                ? null : State(umbral, mirror));

        t.Step("a tenebral pawn who lost a nose and took a wound is sent in", () =>
        {
            nose = Part(wounded, "Nose");
            Lose(wounded, nose);
            Cut(wounded, 2f);
            if (wounded.health.hediffSet.BleedRateTotal <= 0f || Umbral.LostParts(wounded).Any())
            {
                return State(wounded, mirror);
            }
            On(mirror);
            return mirror.Order(wounded, TenebralPodMode.Healing, null, null);
        });
        t.Until("they lie down inside again", 3000, () => On(mirror) && mirror.Occupant == wounded, () => State(wounded, mirror));
        t.Step("nothing regrows for them", () => mirror.Regrowing == null ? null : State(wounded, mirror));
        t.Until("the mirror puts them out when the wound has closed, not held for the nose", 4000, () => On(mirror) && wounded.Spawned, () => State(wounded, mirror));
        t.Step("the nose stays lost, but its stump no longer bleeds", () =>
            wounded.health.hediffSet.PartIsMissing(nose) && !Hurt(wounded) && wounded.health.hediffSet.BleedRateTotal <= 0f ? null : State(wounded, mirror));
    }
}
#endif
