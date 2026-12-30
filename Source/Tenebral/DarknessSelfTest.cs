#if DEBUG
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace BeyondOurReach;

// In-game checks of the darkness need and the dark mirror's warnings, run by the harness in SkipGateSelfTest.cs: start
// the game as described there and add -borselftestonly=darkness. Debug builds only.
public static class DarknessSelfTest
{
    private const string Save = "borselftest-darkness";

    public static void Add(GameComponent_SkipGateSelfTest t, int stage)
    {
        if (stage == 0)
        {
            BeforeReload(t);
        }
        else
        {
            AfterReload(t);
        }
    }

    // Static: names survive the reload in the middle, pawns do not.
    private const string Late = "Late", Old = "Oldsave";

    internal static Pawn Make(Predicate<Pawn> fits, string? name = null, DevelopmentalStage age = DevelopmentalStage.Adult, bool colonist = true, TraitDef? trait = null)
    {
        for (int i = 0; i < 300; i++)
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, colonist ? Faction.OfPlayer : null,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, developmentalStages: age, forcedTraits: trait == null ? null : new[] { trait }));
            // Old scars or an illness would add to the pain the test measures and can down a pawn early.
            if (!fits(pawn) || pawn.health.hediffSet.hediffs.Any(h => h.def.isBad))
            {
                pawn.Destroy();
                continue;
            }
            if (name != null)
            {
                pawn.Name = new NameSingle(name);
            }
            return (Pawn)GenSpawn.Spawn(pawn, CellFinder.RandomClosewalkCellNear(Find.CurrentMap.Center, Find.CurrentMap, 12), Find.CurrentMap);
        }
        throw new InvalidOperationException("no pawn fits");
    }

    internal static bool Ordinary(Pawn p) => !p.WorkTagIsDisabled(WorkTags.Violent) && p.GetStatValue(StatDefOf.PainShockThreshold) > 0.7f;

    private static Pawn Named(string name) => Find.CurrentMap.mapPawns.FreeColonistsSpawned.First(p => p.Name.ToStringShort == name);

    // Puts in the first tenebral limb that fits, as the pod does: through AddHediff with the recipe's hediff.
    internal static BodyPartRecord Install(Pawn pawn)
    {
        foreach (RecipeDef recipe in Building_TenebralPod.Operations.Where(r => typeof(Hediff_AddedPart).IsAssignableFrom(r.addsHediff.hediffClass)))
        {
            BodyPartRecord? part = recipe.Worker.GetPartsToApplyOn(pawn, recipe).FirstOrDefault(p => p.def == BodyPartDefOf.Shoulder || p.def == BodyPartDefOf.Leg || p.def == BodyPartDefOf.Arm);
            if (part != null)
            {
                pawn.health.RestorePart(part);
                pawn.health.AddHediff(recipe.addsHediff, part);
                return part;
            }
        }
        throw new InvalidOperationException("no tenebral limb fits");
    }

    private static Need_Darkness? Need(Pawn p) => p.needs.TryGetNeed<Need_Darkness>();

    private static bool Bloodlust(Pawn p) => p.needs.TryGetNeed<Need_Murder>() != null;

    private static Hediff? Pain(Pawn p) => p.health.hediffSet.GetFirstHediffOfDef(BOR_DarknessDefOf.BOR_DarknessRejection);

    private static float Mood(Pawn p)
    {
        List<Thought> thoughts = new();
        p.needs.mood.thoughts.GetAllMoodThoughts(thoughts);
        return thoughts.Where(x => x.def.defName == "BOR_DarknessUnfulfilled").Sum(x => x.MoodOffset());
    }

    private static string State(Pawn p) => $"need {Need(p) != null}, days {Need(p)?.Days}, stage {Need(p)?.Stage}, bar {Need(p)?.CurLevel}, "
        + $"bloodlust {Bloodlust(p)}, pain {Pain(p)?.CurStage?.painOffset}, mood {Mood(p)}, downed {p.Downed}, "
        + string.Join("+", p.health.hediffSet.hediffs.Select(h => h.def.defName));

    private static string? Expect(Pawn p, bool ok) => ok ? null : State(p);

    private static bool Free(Pawn p) => Need(p) == null && Pain(p) == null && Mood(p) == 0f;

    private static bool AtStage(Pawn p, int stage, float pain, float mood) => Need(p)?.Stage == stage
        && Mathf.Approximately(Pain(p)?.CurStage?.painOffset ?? 0f, pain) && Mathf.Approximately(Mood(p), mood);

    private static void MakeLate(Pawn p) => Need(p)!.Advance(60 * GenDate.TicksPerDay);

    private static void BeforeReload(GameComponent_SkipGateSelfTest t)
    {
        Pawn late = null!, old = null!;
        t.ClearGround(20);
        t.Step("a pawn without tenebral parts has neither need", () =>
        {
            late = Make(Ordinary, Late);
            return Expect(late, Free(late) && !Bloodlust(late));
        });
        t.Step("the first part brings both needs, full", () =>
        {
            Install(late);
            return Expect(late, Bloodlust(late) && AtStage(late, 0, 0f, 0f) && Need(late)!.CurLevel == 1f);
        });
        t.Wait(1000);
        t.Step("the clock runs by itself", () => Expect(late, Need(late)!.Days > 0.01f && Need(late)!.CurLevel < 1f));
        (float pain, float mood)[] stages = { (0.05f, -5f), (0.15f, -15f), (0.35f, -30f), (0.5f, -50f), (0.5f, -50f) };
        for (int i = 0; i < stages.Length; i++)
        {
            int stage = Math.Min(i + 1, 4);
            (float pain, float mood) = stages[i];
            t.Step("", () =>
            {
                DarknessDebug.AdvanceDarkness(late);
                return null;
            });
            t.Wait(200);
            t.Step($"after {(i + 1) * 15} days: stage {stage}, pain {pain}, mood {mood}, on their feet", () =>
                Expect(late, AtStage(late, stage, pain, mood) && !late.Downed && Need(late)!.CurLevel == 0f));
        }
        t.Step("the tooltip gives the days", () => Need(late)!.GetTipString().Contains("75.") ? null : Need(late)!.GetTipString());
        t.Step("a pawn as an old save has it: a part and no darkness need", () =>
        {
            old = Make(Ordinary, Old);
            Install(old);
            old.needs.AllNeeds.Remove(Need(old));
            return Expect(old, Need(old) == null);
        });
        t.Reload(Save);
    }

    private static void AfterReload(GameComponent_SkipGateSelfTest t)
    {
        Pawn pawn = null!;
        t.Wait(200);
        t.Step("the clock and the stage survive a save and load", () => Expect(Named(Late), AtStage(Named(Late), 4, 0.5f, -50f) && Need(Named(Late))!.Days is > 75f and < 76f));
        t.Step("a pawn from an old save gets the need at day 0", () => Expect(Named(Old), AtStage(Named(Old), 0, 0f, 0f) && Need(Named(Old))!.Days < 0.1f));
        t.Step("another part clears the pain and fills the bar at once", () =>
        {
            Install(Named(Late));
            return Expect(Named(Late), Pain(Named(Late)) == null && Need(Named(Late)) is { Stage: 0, CurLevel: 1f });
        });
        t.Wait(200);
        t.Step("and the mood", () => Expect(Named(Late), Mood(Named(Late)) == 0f));

        t.Step("the kill before 50% crystallization leaves the need", () =>
        {
            pawn = Named(Late);
            MakeLate(pawn);
            Hediff_TenebralBreaks counter = TenebralPsychosis.BreakCounter(pawn);
            counter.kills = Hediff_TenebralBreaks.KillsToPod(pawn) - 2;
            counter.Notify_Kill();
            return Expect(pawn, Need(pawn)?.Stage == 4 && Pain(pawn) != null && !Crystallization.ReadyForPod(pawn));
        });
        t.Step("the kill that reaches it takes the need and the pain, and leaves bloodlust", () =>
        {
            TenebralPsychosis.BreakCounter(pawn).Notify_Kill();
            return Expect(pawn, Crystallization.ReadyForPod(pawn) && Need(pawn) == null && Pain(pawn) == null && Bloodlust(pawn));
        });
        t.Wait(200);
        t.Step("and the mood goes with them", () => Expect(pawn, Free(pawn)));

        BodyPartRecord part = null!;
        t.Step("destroying the only part takes both needs and the pain", () =>
        {
            pawn = Make(Ordinary);
            part = Install(pawn);
            MakeLate(pawn);
            if (Pain(pawn) == null)
            {
                return "no pain to begin with: " + State(pawn);
            }
            // In ordinary hits: one far past the part's health kills the pawn.
            for (int i = 0; i < 100 && !pawn.Dead && !pawn.health.hediffSet.PartIsMissing(part); i++)
            {
                pawn.TakeDamage(new DamageInfo(DamageDefOf.Cut, 15f, 999f, -1f, null, part));
            }
            if (pawn.Dead)
            {
                return "the pawn died of it";
            }
            return Expect(pawn, pawn.health.hediffSet.PartIsMissing(part) && Need(pawn) == null && Pain(pawn) == null && !Bloodlust(pawn));
        });
        t.Step("becoming Orientis takes them", () =>
        {
            pawn = Make(Ordinary);
            Install(pawn);
            MakeLate(pawn);
            GameComponent_OrientisPath.Instance.Transform(pawn);
            return Expect(pawn, Orientis.IsOrientis(pawn) && Need(pawn) == null && Pain(pawn) == null && !Bloodlust(pawn));
        });
        t.Step("becoming Umbral takes them", () =>
        {
            pawn = Make(Ordinary);
            Install(pawn);
            MakeLate(pawn);
            Umbral.MakeUmbral(pawn);
            return Expect(pawn, Umbral.IsUmbral(pawn) && Need(pawn) == null && Pain(pawn) == null && !Bloodlust(pawn));
        });
        t.Step("a child and a stranger with a part do not have the need", () =>
        {
            Pawn stranger = Make(_ => true, colonist: false);
            Install(stranger);
            if (!ModsConfig.BiotechActive)
            {
                return Expect(stranger, Need(stranger) == null);
            }
            Pawn child = Make(_ => true, age: DevelopmentalStage.Child);
            Install(child);
            return Expect(child, Need(child) == null) ?? Expect(stranger, Need(stranger) == null);
        });
        Warnings(t);
    }

    // Draws the pawn's card the way hovering does, which needs a window to draw from.
    private sealed class CardHolder : Window
    {
        public Pawn pawn = null!;

        public override Vector2 InitialSize => new(60f, 60f);

        public override void DoWindowContents(Rect inRect) => TenebralPodPawnCard.Show(pawn, "Colonist", null, "");
    }

    private static void Warnings(GameComponent_SkipGateSelfTest t)
    {
        Pawn both = null!;
        Building_TenebralPod mirror = null!;
        Window_TenebralPod window = null!;
        Window card = null!;
        t.Step("an ordinary colonist has no warning", () =>
        {
            List<string> w = TenebralWarnings.For(Make(Ordinary));
            return w.Count == 0 ? null : string.Join(" | ", w);
        });
        t.Step("a Wimp is warned about pain only: 30%, 45 days", () =>
        {
            List<string> w = TenebralWarnings.For(Make(p => !p.WorkTagIsDisabled(WorkTags.Violent), trait: TraitDefOf.Wimp));
            return w.Count == 1 && w[0].Contains("30%") && w[0].Contains("45") ? null : string.Join(" | ", w);
        });
        t.Step("a pacifist is warned about bloodlust only", () =>
        {
            List<string> w = TenebralWarnings.For(Make(p => p.WorkTagIsDisabled(WorkTags.Violent) && p.GetStatValue(StatDefOf.PainShockThreshold) > 0.7f));
            return w.Count == 1 && w[0].Contains("-50") ? null : string.Join(" | ", w);
        });
        t.Step("a pacifist Wimp is warned about both", () =>
        {
            both = Make(p => p.WorkTagIsDisabled(WorkTags.Violent), "Engie", trait: TraitDefOf.Wimp);
            return TenebralWarnings.For(both).Count == 2 ? null : string.Join(" | ", TenebralWarnings.For(both));
        });
        t.Step("the card draws", () =>
        {
            Find.WindowStack.Add(card = new CardHolder { pawn = both });
            return null;
        });
        t.Frames(10);
        t.Shot("darkness-card");
        t.Step("ordering a first part asks before anything is ordered", () =>
        {
            card.Close(false);
            mirror = (Building_TenebralPod)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("BOR_Research_Unlocker_III"));
            mirror.SetFactionDirect(Faction.OfPlayer);
            GenPlace.TryPlaceThing(mirror, both.Position, both.Map, ThingPlaceMode.Near);
            Find.WindowStack.Add(window = new Window_TenebralPod(mirror));
            Traverse w = Traverse.Create(window);
            w.Field("action").SetValue(TenebralPodMode.Operating);
            w.Method("SelectPawn", both).GetValue();
            object option = ((System.Collections.IEnumerable)w.Field("options").GetValue()).Cast<object>().First();
            w.Method("SelectOption", option).GetValue();
            w.Field("part").SetValue(Traverse.Create(option).Field<List<BodyPartRecord>>("Parts").Value[0]);
            w.Method("Accept").GetValue();
            return Find.WindowStack.WindowOfType<Dialog_MessageBox>() != null && mirror.Operation == null ? null : "operation " + mirror.Operation;
        });
        t.Frames(10);
        t.Shot("darkness-confirm");
        t.Step("confirming places the order", () =>
        {
            Dialog_MessageBox dialog = Find.WindowStack.WindowOfType<Dialog_MessageBox>();
            dialog.buttonAAction();
            dialog.Close(false);
            return mirror.OperationTarget == both && !Find.WindowStack.IsOpen(window) ? null
                : $"target {mirror.OperationTarget}; refused: {mirror.Order(both, TenebralPodMode.Operating, null, null)}; {both.Position} to {mirror.InteractionCell}, "
                    + $"downed {both.Downed}, job {both.CurJobDef}, reach {both.CanReach(mirror, PathEndMode.InteractionCell, Danger.Deadly)}, standable {mirror.InteractionCell.Standable(mirror.Map)}";
        });
    }
}
#endif
