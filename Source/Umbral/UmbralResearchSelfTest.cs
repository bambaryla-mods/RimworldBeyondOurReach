#if DEBUG
using RimWorld;
using Verse;
using Verse.AI;

namespace BeyondOurReach;

// In-game checks of the Umbral research precept, run by the harness in SkipGateSelfTest.cs: start the game as described
// there and add -borselftestonly=umbralresearch. Debug builds only.
public static class UmbralResearchSelfTest
{
    private const string Save = "borselftest-umbralresearch";

    private static ResearchProjectDef Dark => DefDatabase<ResearchProjectDef>.GetNamed("BOR_Research_Production_IV");
    // Runs at any bench, the spire included, so only the precept can stop an Umbral from working on it.
    private static ResearchProjectDef Plain => Simple(0);
    private static PreceptDef None => DefDatabase<PreceptDef>.GetNamed("Research_None");
    private static Ideo Ideo => Find.FactionManager.FirstFactionOfDef(BOR_UmbralDefOf.BOR_Umbrals).ideos.PrimaryIdeo;
    private static Ideo Colony => Faction.OfPlayer.ideos.PrimaryIdeo;

    private static string Held(Ideo ideo) => ideo.name + ": " + string.Join(", ", ideo.PreceptsListForReading.Where(p => p.def.issue == None.issue).Select(p => p.def.defName));

    private static string? Holds(Ideo ideo, PreceptDef def) =>
        ideo.PreceptsListForReading.Where(p => p.def.issue == None.issue).Select(p => p.def).SequenceEqual(new[] { def }) ? null : Held(ideo);

    private static void Replace(Ideo ideo, PreceptDef def)
    {
        foreach (Precept p in ideo.PreceptsListForReading.Where(p => p.def.issue == def.issue).ToList())
        {
            ideo.RemovePrecept(p, replacing: true);
        }
        ideo.AddPrecept(PreceptMaker.MakePrecept(def), init: true);
    }

    private static Pawn Make()
    {
        Pawn pawn;
        do
        {
            pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer, forceGenerateNewPawn: true, canGeneratePawnRelations: false));
        }
        while (pawn.WorkTagIsDisabled(WorkTags.Intellectual));
        return (Pawn)GenSpawn.Spawn(pawn, CellFinder.RandomClosewalkCellNear(Find.CurrentMap.Center, Find.CurrentMap, 12), Find.CurrentMap);
    }

    private static Thing Bench(string def, Pawn near)
    {
        Thing bench = ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed(def), DefDatabase<ThingDef>.GetNamed(def).MadeFromStuff ? ThingDefOf.WoodLog : null);
        bench.SetFactionDirect(Faction.OfPlayer);
        GenPlace.TryPlaceThing(bench, near.Position, near.Map, ThingPlaceMode.Near);
        return bench;
    }

    private static bool Willing(Pawn p, ResearchProjectDef project)
    {
        Find.ResearchManager.SetCurrentProject(project);
        return new HistoryEvent(HistoryEventDefOf.Researching, p.Named(HistoryEventArgsNames.Doer)).DoerWillingToDo();
    }

    private static bool Offered(Pawn p, Thing bench, ResearchProjectDef project)
    {
        Find.ResearchManager.SetCurrentProject(project);
        return new WorkGiver_Researcher().HasJobOnThing(p, bench, forced: true);
    }

    private static bool Working(Pawn p) => p.CurJobDef == JobDefOf.Research;

    private static bool AtBench(Pawn p) => Working(p) && p.Position == p.CurJob.targetA.Thing.InteractionCell;

    public static void Add(GameComponent_SkipGateSelfTest t, bool active, int stage)
    {
        if (!active)
        {
            t.Step("without Ideology nobody refuses", () =>
            {
                Pawn pawn = Make();
                Umbral.MakeUmbral(pawn);
                Find.ResearchManager.SetCurrentProject(Plain);
                return BOR_UmbralDefOf.BOR_Research_UmbralOnly == null && !UmbralResearch.Refuses(pawn) && !UmbralResearch.SwapOldPrecept() ? null : "refuses";
            });
            return;
        }
        if (stage > 0)
        {
            t.Step("after load " + stage + " the Umbral ideoligion holds only the new precept", () => Holds(Ideo, BOR_UmbralDefOf.BOR_Research_UmbralOnly));
            t.Step("after load " + stage + " the colony's ideoligion keeps Research_None", () => Holds(Colony, None));
            if (stage == 1)
            {
                t.Step("a colonist who turned Umbral before the load follows the new rule", () =>
                {
                    Pawn umbral = Find.CurrentMap.mapPawns.FreeColonistsSpawned.First(Umbral.IsUmbral);
                    return umbral.Ideo == Ideo && Willing(umbral, Dark) && !Willing(umbral, Plain) ? null : Held(umbral.Ideo);
                });
                t.Reload(Save);
            }
            return;
        }
        Pawn dark = null!, plain = null!;
        Thing spire = null!, bench = null!;
        t.ClearGround(20);
        t.Step("a new world's Umbral ideoligion holds the precept", () => Find.IdeoManager.classicMode ? "classic mode" : Holds(Ideo, BOR_UmbralDefOf.BOR_Research_UmbralOnly));
        t.Step("an Umbral does umbral research and refuses the rest", () =>
        {
            dark = Make();
            Umbral.MakeUmbral(dark);
            return dark.Ideo == Ideo && Willing(dark, Dark) && !Willing(dark, Plain) ? null : $"{dark.Ideo.name}, umbral {Willing(dark, Dark)}, plain {Willing(dark, Plain)}";
        });
        t.Step("the precept's card names what is forbidden", () =>
        {
            string tip = Ideo.PreceptsListForReading.First(p => p.def == BOR_UmbralDefOf.BOR_Research_UmbralOnly).GetTip();
            return tip.Contains(BOR_UmbralDefOf.BOR_Research_UmbralOnly.comps[0].description) ? null : tip;
        });
        t.Step("a colonist of another ideoligion does both", () =>
        {
            plain = Make();
            Replace(Colony, DefDatabase<PreceptDef>.GetNamed("Research_Normal"));
            plain.ideo.SetIdeo(Colony);
            return Willing(plain, Dark) && Willing(plain, Plain) ? null : plain.Ideo.name;
        });
        t.Step("an ordered Umbral is offered the spire for umbral research only", () =>
        {
            // The million watts and the linked buildings are not what is tested here.
            Dark.requiredResearchFacilities = null;
            spire = Bench("BOR_Research_Unlocker_IV", dark);
            spire.TryGetComp<CompPowerTrader>().PowerOn = true;
            bench = Bench("SimpleResearchBench", plain);
            if (!Plain.CanBeResearchedAt((Building_ResearchBench)spire, false) || !Offered(plain, bench, Plain))
            {
                return Plain.defName + " cannot be researched here by anyone, so a refusal would prove nothing";
            }
            bool plainOffered = Offered(dark, spire, Plain) || Offered(dark, bench, Plain);
            return Offered(dark, spire, Dark) && !plainOffered ? null : $"umbral {Offered(dark, spire, Dark)}, plain {plainOffered}";
        });
        t.Step("", () =>
        {
            Find.ResearchManager.SetCurrentProject(Dark);
            dark.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Research, spire), JobCondition.InterruptForced);
            return null;
        });
        t.Until("the Umbral works at the spire", 3000, () => AtBench(dark), () => "job " + dark.CurJobDef);
        t.Wait(60);
        t.Step("and is still there a moment later", () => Working(dark) ? null : "job " + dark.CurJobDef);
        t.Step("", () =>
        {
            Find.ResearchManager.SetCurrentProject(Plain);
            return null;
        });
        t.Wait(30);
        t.Step("the Umbral stops when the project turns ordinary", () => !Plain.CanBeResearchedAt((Building_ResearchBench)spire, false) ? "the spire cannot run it anyway"
            : !Working(dark) ? null : "still researching");
        t.Step("", () =>
        {
            // Basic projects need no special bench, so the simple bench does.
            Find.ResearchManager.SetCurrentProject(Simple(0));
            plain.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Research, bench), JobCondition.InterruptForced);
            return null;
        });
        t.Until("a colonist works at a bench", 3000, () => AtBench(plain), () => "job " + plain.CurJobDef);
        t.Step("", () =>
        {
            Find.ResearchManager.SetCurrentProject(Simple(1));
            return null;
        });
        t.Wait(30);
        t.Step("the colonist keeps working through a switch", () => Working(plain) ? null : "job " + plain.CurJobDef);
        t.Step("the old precept is back in both ideoligions, as in an old save", () =>
        {
            Replace(Ideo, None);
            Replace(Colony, None);
            return Holds(Ideo, None) ?? Holds(Colony, None) ?? (Willing(dark, Dark) ? "still willing" : null);
        });
        t.Reload(Save);
    }

    private static ResearchProjectDef Simple(int i) => DefDatabase<ResearchProjectDef>.AllDefsListForReading
        .Where(r => r.requiredResearchBuilding == null && r.requiredResearchFacilities.NullOrEmpty() && r.baseCost > 0f && r.CanStartNow).ElementAt(i);
}
#endif
