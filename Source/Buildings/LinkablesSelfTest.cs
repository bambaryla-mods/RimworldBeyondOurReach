#if DEBUG
using RimWorld;
using Verse;

namespace BeyondOurReach;

// Scripted in-game checks of the buildings that link to benches and reactors. Run the self-test of
// GameComponent_SkipGateSelfTest as described there and add -borselftestonly=linkables. Debug builds only. The parts for
// Even More Linkables and Combat Extended are checked when those mods are loaded.
public static class LinkablesSelfTest
{
    private const int MeasureTicks = 2500;

    private static Thing reactor = null!;
    private static float fuelBefore;

    private static ThingDef Def(string name) => DefDatabase<ThingDef>.GetNamed(name);

    private static Thing Place(string def, int x, int z) => GenSpawn.Spawn(Def(def), Find.CurrentMap.Center + new IntVec3(x, 0, z), Find.CurrentMap);

    private static int Links(Thing thing, string def) =>
        thing.TryGetComp<CompAffectedByFacilities>()?.LinkedFacilitiesListForReading.Count(f => f.def.defName == def) ?? 0;

    private static bool HasComp(Thing thing, string type) => ((ThingWithComps)thing).AllComps.Any(c => c.GetType().Name == type);

    private static string? Same(float expected, float actual, float tolerance) =>
        Math.Abs(expected - actual) <= tolerance ? null : $"expected {expected}, got {actual}";

    private static void View(GameComponent_SkipGateSelfTest t, int x, int z)
    {
        t.Step("", () =>
        {
            Find.CameraDriver.SetRootPosAndSize((Find.CurrentMap.Center + new IntVec3(x, 0, z)).ToVector3Shifted(), 11f);
            return null;
        });
        t.Frames(30);
    }

    // Vanilla's burn over the measured time, times the factor. Fuel is a float, so allow a few percent of rounding.
    private static void Burns(GameComponent_SkipGateSelfTest t, string name, float factor)
    {
        t.Wait(120);
        t.Step("", () =>
        {
            fuelBefore = reactor.TryGetComp<CompRefuelable>().Fuel;
            return null;
        });
        t.Wait(MeasureTicks);
        t.Step(name, () =>
        {
            float full = 1000f * MeasureTicks / GenDate.TicksPerDay;
            return Same(full * factor, fuelBefore - reactor.TryGetComp<CompRefuelable>().Fuel, full * 0.03f);
        });
    }

    public static void Add(GameComponent_SkipGateSelfTest t)
    {
        t.ClearGround(20);
        t.Step("reactor takes four recyclers out of five", () =>
        {
            reactor = Place("BOR_Reactor_II", 0, 0);
            reactor.TryGetComp<CompRefuelable>().Refuel(3000f);
            for (int i = 0; i < 5; i++)
            {
                Place("BOR_NeutroniumRecycler_II", -4 + 2 * i, 4);
            }
            int links = Links(reactor, "BOR_NeutroniumRecycler_II");
            return links == 4 ? null : links + " linked";
        });
        View(t, 0, 2);
        t.Shot("linkables-reactor");
        t.Step("the solar reactor and a bench take none", () =>
        {
            Thing solar = Place("BOR_Reactor_I", 0, 8);
            Thing bench = Place("BOR_Bench_II", 6, 6);
            return Links(solar, "BOR_NeutroniumRecycler_II") + Links(bench, "BOR_NeutroniumRecycler_II") == 0 ? null : "linked";
        });
        t.Step("the reactor has one link list", () =>
            ((ThingWithComps)reactor).AllComps.Count(c => c is CompAffectedByFacilities) == 1 ? null : "not one");
        t.Step("four recyclers leave 40% of the fuel use", () =>
            Same(0.4f, reactor.GetStatValue(ReactorFuelDefOf.BOR_FuelConsumptionFactor), 0.001f));
        t.Step("the time left counts the recyclers", () =>
        {
            CompRefuelable fuel = reactor.TryGetComp<CompRefuelable>();
            string expected = "(" + ((int)(fuel.Fuel / 1000f * GenDate.TicksPerDay / 0.4f)).ToStringTicksToPeriod() + ")";
            string text = fuel.CompInspectStringExtra();
            return text.Contains(expected) ? null : $"no {expected} in: {text}";
        });
        Burns(t, "four recyclers: 40% burned", 0.4f);
        t.Step("", () =>
        {
            foreach (Thing thing in Find.CurrentMap.listerThings.ThingsOfDef(Def("BOR_NeutroniumRecycler_II")).ToList().Skip(1))
            {
                thing.Destroy();
            }
            return null;
        });
        Burns(t, "one recycler: 85% burned", 0.85f);
        t.Step("", () =>
        {
            Find.CurrentMap.listerThings.ThingsOfDef(Def("BOR_NeutroniumRecycler_II")).ToList().ForEach(r => r.Destroy());
            return null;
        });
        Burns(t, "no recyclers: all burned", 1f);
        t.Step("umbral dissector: every tier's forge analyzes three times as fast, a bench doesn't link", () =>
        {
            Pawn pawn = Find.CurrentMap.mapPawns.FreeColonistsSpawned.First();
            List<Thing> forges = [Place("BOR_Forge_I", -4, 13), Place("BOR_Forge_II", 4, 13), Place("BOR_Forge_IV", -4, 17), Place("BOR_Forge_V", 4, 17)];
            List<int> before = forges.Select(f => ForgeMath.AnalysisTicks(ThingDefOf.ComponentSpacer, pawn, f)).ToList();
            Place("BOR_ForgeDissector_IV", -5, 15);
            Place("BOR_ForgeDissector_IV", 0, 17);
            Thing bench = Place("BOR_Bench_IV", 7, 14);
            for (int i = 0; i < forges.Count; i++)
            {
                int links = Links(forges[i], "BOR_ForgeDissector_IV");
                string? wrong = links != 1 ? links + " linked" : Same(before[i] / 3f, ForgeMath.AnalysisTicks(ThingDefOf.ComponentSpacer, pawn, forges[i]), 1f);
                if (wrong != null)
                {
                    return forges[i].def.defName + ": " + wrong;
                }
            }
            return Links(bench, "BOR_ForgeDissector_IV") == 0 ? null : "linked to a bench";
        });
        View(t, 0, 14);
        t.Shot("linkables-dissector");
        t.Step("five umbral manufacturers speed a bench up by 337.5%", () =>
        {
            Thing bench = Place("BOR_Bench_IV", -14, 0);
            float before = bench.GetStatValue(StatDefOf.WorkTableWorkSpeedFactor);
            for (int i = 0; i < 6; i++)
            {
                Place("BOR_ToolCabinet_IV", -14, 2 + i);
            }
            // The bench stands outdoors, and that penalty multiplies the bonus too.
            // Even More Linkables gives them a robot mode, in which they are no boost, and they start in it.
            return HasComp(Find.CurrentMap.listerThings.ThingsOfDef(Def("BOR_ToolCabinet_IV")).First(), "CompWorkHelper")
                ? (Links(bench, "BOR_ToolCabinet_IV") == 5 ? null : "not five linked")
                : Same(before * (1f + 3.375f), bench.GetStatValue(StatDefOf.WorkTableWorkSpeedFactor), 0.001f);
        });
        if (ModsConfig.IsActive("hobbes.bamba.evenmorelinkables16"))
        {
            t.Step("Even More Linkables: cabinets and the robot assistant link to a BOR bench, with their second jobs", () =>
            {
                Thing bench = Place("BOR_Bench_I", -10, -10);
                Thing holotool = Place("BOR_ToolCabinet_I", -11, -10);
                Thing kwaazbinet = Place("BOR_ToolCabinet_II", -10, -14);
                Thing umbral = Place("BOR_ToolCabinet_IV", -10, -16);
                Place("HobbesLink_RobotAssistant", -7, -10);
                string missing = string.Join(", ", new[] { "BOR_ToolCabinet_I", "BOR_ToolCabinet_II", "BOR_ToolCabinet_IV", "HobbesLink_RobotAssistant" }
                    .Where(d => Links(bench, d) != 1));
                return missing != "" ? "not linked: " + missing
                    : !HasComp(holotool, "CompQualityOffset") ? "no quality on the holotool cabinet"
                    : !HasComp(kwaazbinet, "CompWorkHelper") || !HasComp(umbral, "CompWorkHelper") ? "no robot mode" : null;
            });
        }
        if (ModsConfig.IsActive("ceteam.combatextended"))
        {
            t.Step("Combat Extended: the ammo assembler links to the loading bench only", () =>
            {
                Thing loading = GenSpawn.Spawn(ThingMaker.MakeThing(Def("AmmoBench"), ThingDefOf.Steel), Find.CurrentMap.Center + new IntVec3(10, 0, -10), Find.CurrentMap);
                Thing bench = Place("BOR_Bench_I", 13, -10);
                Place("BOR_AmmoAssembler_I", 12, -10);
                return Links(loading, "BOR_AmmoAssembler_I") != 1 ? "not linked" : Links(bench, "BOR_AmmoAssembler_I") != 0 ? "linked to a BOR bench" : null;
            });
        }
        // Lets the new buildings tick, so that an error of theirs reaches the report.
        t.Wait(2100);
        View(t, 0, -12);
        t.Shot("linkables-benches");
    }
}
#endif
