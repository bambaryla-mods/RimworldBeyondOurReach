using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using Verse;

namespace BeyondOurReach;

// Dev-mode shortcuts for testing the Skip Gate mission by hand.
public static class SkipGateDevTools
{
    // Half the side of the square the test ship is built in.
    private const int YardRadius = 14;

    [DebugAction("BOR", "Skip Gate: build test ship (clears 29x29)", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
    private static void BuildTestShipHere()
    {
        Building? core = BuildTestShip(UI.MouseCell(), Find.CurrentMap);
        Messages.Message(core != null
            ? "Skip Gate test ship built. Load colonists into the solar drop pods, then use the launch button on the computer core."
            : "Skip Gate test ship not built: Ideology and Biotech must be on, and the spot must be 16 cells from the map edge.",
            core, core != null ? MessageTypeDefOf.PositiveEvent : MessageTypeDefOf.RejectInput, false);
    }

    [DebugAction("BOR", "Skip Gate: generate mothership map (no crew)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
    private static void GenerateMothershipMap()
    {
        Map? map = SkipGateMothership.GenerateMap();
        if (map == null)
        {
            Messages.Message("Mothership map not made: Ideology and Biotech must be on.", MessageTypeDefOf.RejectInput, false);
            return;
        }
        Current.Game.CurrentMap = map;
        Find.CameraDriver.SetRootPosAndSize(map.Center.ToVector3Shifted(), 60f);
    }

    [DebugAction("BOR", "Skip Gate: hack next console", allowedGameStates = AllowedGameStates.PlayingOnMap)]
    private static void HackNextConsole()
    {
        // The mission's map, or failing that one made with the button above: the one on screen first.
        Map? map = GameComponent_SkipGateMission.Instance.MothershipMap
            ?? (SkipGateMothership.IsMothership(Find.CurrentMap) ? Find.CurrentMap : Find.Maps.FirstOrDefault(SkipGateMothership.IsMothership));
        Thing? console = map == null ? null : SkipGateMothership.Consoles(map).FirstOrDefault(c => c.TryGetComp<CompHackable>()?.IsHacked == false);
        if (console == null)
        {
            Messages.Message("No mothership console left to hack.", MessageTypeDefOf.RejectInput, false);
            return;
        }
        console.TryGetComp<CompHackable>().HackNow();
    }

    [DebugAction("BOR", "Skip Gate: end countdown", allowedGameStates = AllowedGameStates.Playing)]
    private static void EndCountdown()
    {
        GameComponent_SkipGateMission mission = GameComponent_SkipGateMission.Instance;
        if (mission.State != SkipGateState.Countdown)
        {
            Messages.Message("No Skip Gate countdown is running.", MessageTypeDefOf.RejectInput, false);
            return;
        }
        mission.DebugEndCountdown();
    }

    [DebugAction("BOR", "Skip Gate: win mission", allowedGameStates = AllowedGameStates.Playing)]
    private static void WinMission()
    {
        GameComponent_SkipGateMission mission = GameComponent_SkipGateMission.Instance;
        if (mission.State != SkipGateState.Countdown && mission.State != SkipGateState.Frenzy)
        {
            Messages.Message("No Skip Gate team is at the mothership.", MessageTypeDefOf.RejectInput, false);
            return;
        }
        mission.StartShutdown();
    }

    [DebugAction("BOR", "Skip Gate: lose mission", allowedGameStates = AllowedGameStates.Playing)]
    private static void LoseMission()
    {
        GameComponent_SkipGateMission mission = GameComponent_SkipGateMission.Instance;
        if (mission.State != SkipGateState.Countdown && mission.State != SkipGateState.Frenzy)
        {
            Messages.Message("No Skip Gate team is at the mothership.", MessageTypeDefOf.RejectInput, false);
            return;
        }
        mission.EndMission(SkipGateEnd.TeamLost);
    }

    [DebugAction("BOR", "Skip Gate: arrive now", allowedGameStates = AllowedGameStates.Playing)]
    private static void ArriveNow()
    {
        GameComponent_SkipGateMission mission = GameComponent_SkipGateMission.Instance;
        if (mission.State != SkipGateState.InFlight)
        {
            Messages.Message("No Skip Gate ship is in flight.", MessageTypeDefOf.RejectInput, false);
            return;
        }
        mission.DebugArriveNow();
    }

    // Clears a square around the cell and builds a complete ship there with a sunsteel docking beam and six solar drop
    // pods, its reactor already running. Grants the three findings and the pod research and leaves supplies by the pods,
    // so that the only thing the launch still lacks is a crew. Returns the ship's computer core.
    public static Building? BuildTestShip(IntVec3 center, Map map)
    {
        ThingDef? beamDef = DefDatabase<ThingDef>.GetNamedSilentFail("BOR_Ship_SunsteelBeam");
        ThingDef? podDef = DefDatabase<ThingDef>.GetNamedSilentFail("BOR_SolarDropPod");
        CellRect yard = CellRect.CenteredOn(center, YardRadius);
        if (!SkipGateSettings.Active || beamDef == null || podDef == null || !yard.ExpandedBy(2).InBounds(map))
        {
            return null;
        }
        foreach (IntVec3 c in yard)
        {
            foreach (Thing thing in c.GetThingList(map).ToList())
            {
                if (thing is not Pawn && !thing.Destroyed && thing.def.destroyable)
                {
                    thing.Destroy();
                }
            }
            map.terrainGrid.SetTerrain(c, TerrainDefOf.Concrete);
            map.roofGrid.SetRoof(c, null);
        }
        FloodFillerFog.FloodUnfog(center, map);

        // From the bottom up: sensor cluster, beam with the core on its left and the pods on its right, reactor, engines.
        Building? beam = Place(beamDef, center + new IntVec3(0, 0, -6), map);
        if (beam == null)
        {
            return null;
        }
        Building? core = Beside(ThingDefOf.Ship_ComputerCore, beam, Rot4.West, map);
        Building? reactor = Beside(ThingDefOf.Ship_Reactor, beam, Rot4.North, map);
        Beside(ThingDefOf.Ship_SensorCluster, beam, Rot4.South, map);
        if (core == null || reactor == null)
        {
            return null;
        }
        Beside(ThingDefOf.Ship_Engine, reactor, Rot4.West, map);
        Beside(ThingDefOf.Ship_Engine, reactor, Rot4.North, map);
        Beside(ThingDefOf.Ship_Engine, reactor, Rot4.East, map);
        foreach (IntVec3 c in SideCells(beam, Rot4.East, map))
        {
            Place(podDef, c, map);
        }
        // A new reactor takes days to warm up.
        foreach (Building part in ShipUtility.ShipBuildingsAttachedTo(core).ToList())
        {
            CompHibernatable? warmup = part.TryGetComp<CompHibernatable>();
            if (warmup != null)
            {
                warmup.State = HibernatableStateDefOf.Running;
            }
        }

        foreach (SkipGateFinding finding in System.Enum.GetValues(typeof(SkipGateFinding)))
        {
            CompMainframe.GrantFinding(finding);
        }
        ResearchProjectDef? pods = DefDatabase<ResearchProjectDef>.GetNamedSilentFail("BOR_Research_SolarDropPods");
        if (pods != null && !pods.IsFinished)
        {
            Find.ResearchManager.FinishProject(pods, doCompletionDialog: false, researcher: null, doCompletionLetter: false);
        }

        IntVec3 supplies = beam.OccupiedRect().CenterCell + new IntVec3(5, 0, 0);
        Drop(ThingDefOf.MealSurvivalPack, 40, supplies, map);
        Drop(ThingDefOf.MedicineIndustrial, 20, supplies, map);
        Drop(ThingDefOf.ComponentIndustrial, 20, supplies, map);
        return core;
    }

    private static bool Free(IntVec3 c, Map map) => c.InBounds(map) && c.GetEdifice(map) == null;

    private static Building? Place(ThingDef def, IntVec3 c, Map map)
    {
        if (!GenAdj.OccupiedRect(c, Rot4.North, def.size).Cells.All(cell => Free(cell, map)))
        {
            return null;
        }
        Thing thing = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
        thing.SetFactionDirect(Faction.OfPlayer);
        return (Building)GenSpawn.Spawn(thing, c, map, Rot4.North);
    }

    private static bool Touches(CellRect r, CellRect a, Rot4 side) =>
        side == Rot4.East ? r.minX == a.maxX + 1 && r.minZ <= a.maxZ && r.maxZ >= a.minZ
        : side == Rot4.West ? r.maxX == a.minX - 1 && r.minZ <= a.maxZ && r.maxZ >= a.minZ
        : side == Rot4.North ? r.minZ == a.maxZ + 1 && r.minX <= a.maxX && r.maxX >= a.minX
        : r.maxZ == a.minZ - 1 && r.minX <= a.maxX && r.maxX >= a.minX;

    // Builds the part so that it touches the anchor on the given side, as near the anchor's own cell as it fits.
    private static Building? Beside(ThingDef def, Thing anchor, Rot4 side, Map map)
    {
        CellRect a = anchor.OccupiedRect();
        foreach (IntVec3 c in GenRadial.RadialCellsAround(anchor.Position, 12f, true))
        {
            CellRect r = GenAdj.OccupiedRect(c, Rot4.North, def.size);
            if (Touches(r, a, side) && r.Cells.All(cell => Free(cell, map)))
            {
                return Place(def, c, map);
            }
        }
        return null;
    }

    private static List<IntVec3> SideCells(Thing thing, Rot4 side, Map map)
    {
        CellRect a = thing.OccupiedRect();
        return a.ExpandedBy(1).Cells.Where(c => Free(c, map) && Touches(CellRect.SingleCell(c), a, side)).ToList();
    }

    private static void Drop(ThingDef def, int count, IntVec3 near, Map map)
    {
        while (count > 0)
        {
            Thing stack = ThingMaker.MakeThing(def);
            stack.stackCount = System.Math.Min(count, def.stackLimit);
            count -= stack.stackCount;
            GenPlace.TryPlaceThing(stack, near, map, ThingPlaceMode.Near);
        }
    }
}
