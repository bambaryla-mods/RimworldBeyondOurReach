#if DEBUG
using System.Diagnostics;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;

namespace BeyondOurReach;

// The self-test's checks for the mission's second stage: the mothership map and the assault on it.
public static partial class SkipGateSelfTestSteps
{
    private static Map? mother;
    private static Map? homeMap;

    // Cells inside a room's walls.
    private static IEnumerable<IntVec3> Inside(LayoutRoom room) => room.rects.SelectMany(r => r.ContractedBy(1).Cells).Distinct();

    private static void LookAt(Map map, IntVec3 cell, float size)
    {
        Current.Game.CurrentMap = map;
        Find.CameraDriver.SetRootPosAndSize(cell.ToVector3Shifted(), size);
    }

    // The map alone, with nobody on it: made, checked and removed again before the ship is built.
    private static void Mothership(GameComponent_SkipGateSelfTest t, bool expectActive)
    {
        if (!expectActive)
        {
            t.Step("without the feature there is no mothership map to make", () =>
                DefDatabase<MapGeneratorDef>.GetNamedSilentFail("BOR_Mothership") == null && DefDatabase<BiomeDef>.GetNamedSilentFail("BOR_Mothership") == null
                    && SkipGateMothership.GenerateMap() == null ? null : "a mothership def or map exists");
            return;
        }
        SkipGateSettingsDef settings = SkipGateSettings.Def!;
        double seconds = 0;
        t.Step("the mothership map is made", () =>
        {
            homeMap = Find.CurrentMap;
            Stopwatch watch = Stopwatch.StartNew();
            mother = SkipGateMothership.GenerateMap();
            seconds = watch.Elapsed.TotalSeconds;
            if (mother == null)
            {
                return "no map";
            }
            if (mother.Size.x != settings.mapSize || mother.Size.z != settings.mapSize || !mother.IsPocketMap || !SkipGateMothership.IsMothership(mother)
                || mother.Biome.defName != "BOR_Mothership")
            {
                return $"size {mother.Size}, pocket {mother.IsPocketMap}, mothership {SkipGateMothership.IsMothership(mother)}, biome {mother.Biome.defName}";
            }
            // A warning is listed in the report without failing the run.
            Log.Warning("BOR self-test: the mothership map took " + seconds.ToString("F1") + " s to make, with " + SkipGateMothership.Rooms(mother).Count + " rooms");
            return seconds < 20 ? null : "took " + seconds.ToString("F1") + " s";
        });
        t.Step("nothing lives there", () =>
        {
            Map m = mother!;
            int plants = m.listerThings.ThingsInGroup(ThingRequestGroup.Plant).Count;
            int pawns = m.mapPawns.AllPawnsSpawned.Count;
            if (plants > 0 || pawns > 0 || m.Biome.plantDensity != 0f || m.Biome.animalDensity != 0f)
            {
                return $"plants {plants}, pawns {pawns}, plant density {m.Biome.plantDensity}";
            }
            if (m.weatherManager.curWeather != WeatherDefOf.Clear || m.Biome.baseWeatherCommonalities.Any(w => w.weather != WeatherDefOf.Clear))
            {
                return "weather " + m.weatherManager.curWeather.defName;
            }
            return m.IncidentTargetTags().Any() ? "incident tags: " + m.IncidentTargetTags().Select(x => x.defName).ToCommaList() : null;
        });
        t.Step("the ground is barren rock and the complex stands in the middle", () =>
        {
            Map m = mother!;
            CellRect complex = SkipGateMothership.ComplexRect(m);
            int side = settings.complexBlocksPerSide * settings.complexBlockSize + (settings.complexBlocksPerSide - 1) * settings.complexBlockGap;
            if (complex.Width != side || complex.Height != side || Mathf.Abs(complex.CenterCell.x - m.Center.x) > 2 || Mathf.Abs(complex.CenterCell.z - m.Center.z) > 2)
            {
                return "complex rect " + complex + ", expected side " + side;
            }
            TerrainDef rock = DefDatabase<TerrainDef>.GetNamed("Slate_Rough");
            foreach (IntVec3 c in m.AllCells)
            {
                if (!complex.Contains(c) && (c.GetTerrain(m) != rock || c.Roofed(m)))
                {
                    return $"{c}: terrain {c.GetTerrain(m).defName}, roofed {c.Roofed(m)}";
                }
            }
            return null;
        });
        t.Step("the complex is plasteel, roofed and big enough", () =>
        {
            Map m = mother!;
            CellRect complex = SkipGateMothership.ComplexRect(m);
            List<LayoutRoom> rooms = SkipGateMothership.Rooms(m);
            if (rooms.Count < 12)
            {
                return "rooms: " + rooms.Count;
            }
            int walls = 0;
            int doors = 0;
            foreach (Thing thing in m.listerThings.AllThings)
            {
                if (thing.def != ThingDefOf.Wall && thing is not Building_Door)
                {
                    continue;
                }
                if (!complex.Contains(thing.Position) || thing.Stuff != ThingDefOf.Plasteel)
                {
                    return $"{thing} at {thing.Position}: stuff {thing.Stuff?.defName}";
                }
                if (thing is Building_Door)
                {
                    doors++;
                    if (Faction.OfMechanoids != null && thing.Faction != Faction.OfMechanoids)
                    {
                        return $"door at {thing.Position} belongs to {thing.Faction?.Name ?? "nobody"}";
                    }
                }
                else
                {
                    walls++;
                }
            }
            if (walls < 500 || doors < rooms.Count / 2)
            {
                return $"walls {walls}, doors {doors}, rooms {rooms.Count}";
            }
            HashSet<IntVec3> covered = new(rooms.SelectMany(r => r.rects).SelectMany(r => r.Cells));
            foreach (LayoutRoom room in rooms)
            {
                IntVec3 open = Inside(room).FirstOrFallback(c => !c.Roofed(m), IntVec3.Invalid);
                if (open.IsValid)
                {
                    return "room cell without a roof at " + open;
                }
            }
            float share = covered.Count / (float)complex.Area;
            return share >= 0.6f ? null : "rooms cover " + share.ToStringPercent() + " of the complex";
        });
        t.Step("every room can be reached", () =>
        {
            Map m = mother!;
            IntVec3 start = new(m.Size.x / 2, 0, 2);
            foreach (LayoutRoom room in SkipGateMothership.Rooms(m))
            {
                if (!Inside(room).Any(c => c.Standable(m) && m.reachability.CanReach(start, c, PathEndMode.OnCell, TraverseParms.For(TraverseMode.PassDoors))))
                {
                    return "no way into the room at " + room.Boundary;
                }
            }
            return null;
        });
        t.Step("the inside is hidden", () =>
        {
            Map m = mother!;
            List<IntVec3> inside = SkipGateMothership.Rooms(m).SelectMany(Inside).Distinct().ToList();
            int fogged = inside.Count(c => c.Fogged(m));
            if (fogged < inside.Count * 0.9f)
            {
                return $"fogged {fogged} of {inside.Count}";
            }
            return new IntVec3(m.Size.x / 2, 0, 2).Fogged(m) ? "the south edge is fogged" : null;
        });
        t.Step("nothing of value is inside", () =>
        {
            Map m = mother!;
            Thing? item = m.listerThings.AllThings.FirstOrDefault(x => x.def.category == ThingCategory.Item);
            if (item != null)
            {
                return "item on the map: " + item;
            }
            Thing? shelf = m.listerThings.AllThings.FirstOrDefault(x => x is Building_Storage);
            if (shelf != null)
            {
                return "storage on the map: " + shelf + " at " + shelf.Position;
            }
            return m.listerThings.AllThings.Any(x => x.def.defName == "AncientCommsConsole") ? "an ancient comms console was placed" : null;
        });
        t.Step("vacuum only with Odyssey", () =>
            mother!.Biome.inVacuum == ModsConfig.OdysseyActive ? null : "inVacuum " + mother.Biome.inVacuum + ", Odyssey " + ModsConfig.OdysseyActive);
        t.Step("asking for threat points at the mothership does not throw", () =>
        {
            float points = StorytellerUtility.DefaultThreatPointsNow(mother!);
            return points > 0f ? null : "points " + points;
        });
        MothershipConsoles(t);
        t.Step("", () =>
        {
            DebugViewSettings.drawFog = false;
            LookAt(mother!, mother!.Center, 60f);
            return null;
        });
        t.Frames(20);
        t.Shot("mothership-map");
        t.Step("the map can be removed again without a trace", () =>
        {
            DebugViewSettings.drawFog = true;
            Current.Game.CurrentMap = homeMap;
            PocketMapUtility.DestroyPocketMap(mother);
            mother = null;
            return Find.Maps.Any(SkipGateMothership.IsMothership) || Find.World.pocketMaps.Any(p => p.Map == null || SkipGateMothership.IsMothership(p.Map))
                ? "a mothership map is still there" : null;
        });
        t.Frames(5);
    }

    // Set once the colony is gone: from then on the test runs with no map on screen.
    public static bool AllowNoMap;

    private static GameComponent_SkipGateMission Mission => GameComponent_SkipGateMission.Instance;

    private static Map? MotherMap => Mission.MothershipMap;

    private static SkipGateShipFlyover? Flyover() => MotherMap?.listerThings.AllThings.OfType<SkipGateShipFlyover>().FirstOrDefault();

    private static bool HasLetter(string key)
    {
        string label = key.Translate();
        return Find.LetterStack.LettersListForReading.Any(l => l.Label.ToString() == label);
    }

    // Where pods were seen coming down, gathered while the test waits.
    private static readonly HashSet<IntVec3> podCells = new();
    private static int savedFlyoverTicks;
    private static int savedPods;

    private static void WatchPods()
    {
        Map? m = MotherMap;
        if (m != null)
        {
            podCells.AddRange(m.listerThings.AllThings.Where(x => x is Skyfaller || x is ActiveTransporter).Select(x => x.Position));
        }
    }

    // The flight has just been told to arrive.
    private static void Arrival(GameComponent_SkipGateSelfTest t)
    {
        SkipGateSettingsDef settings = SkipGateSettings.Def!;
        t.Until("the flight ends at the mothership", 3000, () => Mission.State == SkipGateState.Countdown && MotherMap != null,
            () => "state " + Mission.State + ", mothership map " + (MotherMap != null));
        t.Step("on arrival the mothership is on screen, the game is paused and a letter explains the countdown", () =>
        {
            if (Find.CurrentMap != MotherMap || !Find.TickManager.Paused)
            {
                return "on screen " + (Find.CurrentMap == MotherMap) + ", paused " + Find.TickManager.Paused;
            }
            int full = Mathf.RoundToInt(settings.countdownHours * 2500f);
            if (Mission.CountdownTicksLeft > full || Mission.CountdownTicksLeft < full - 120)
            {
                return "countdown " + Mission.CountdownTicksLeft + " of " + full;
            }
            return HasLetter("BOR_SkipGate_Arrived_Label") ? null : "no arrival letter";
        });
        t.Step("the crew is still counted while the pods are aboard", () =>
        {
            WorldObject_SkipGateFlight? flight = Flight();
            if (flight == null || !flight.PodsHaveAnyFreeColonist || Flyover() == null)
            {
                return "flight " + (flight != null) + ", colonists aboard " + flight?.PodsHaveAnyFreeColonist + ", ship overhead " + (Flyover() != null);
            }
            savedPods = flight.Pods.Count;
            return GameWouldEndWithNobodyHome() ? "the game began its game-over countdown" : null;
        });
        t.Step("", () =>
        {
            podCells.Clear();
            Find.CameraDriver.SetRootPosAndSize(new Vector3(MotherMap!.Size.x * 0.3f, 0f, settings.flyoverInset + 8f), 40f);
            Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            return null;
        });
        t.Until("the ship crosses the edge of the map and lets its first pod go", settings.flyoverTicks, () =>
        {
            WatchPods();
            return Flyover() != null && Flyover()!.podsDropped >= 1;
        }, () => "pods dropped " + Flyover()?.podsDropped);
        t.Step("", () =>
        {
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            return null;
        });
        t.Frames(10);
        t.Shot("flyover");
        t.Step("the ship has let only some of its pods go so far", () =>
        {
            SkipGateShipFlyover fly = Flyover()!;
            savedFlyoverTicks = fly.ticksDone;
            return savedPods >= 2 && fly.podsDropped < savedPods && Flight() != null && Flight()!.Pods.Count == savedPods - fly.podsDropped ? null
                : $"pods {savedPods}, dropped {fly.podsDropped}, still aboard {Flight()?.Pods.Count}";
        });
        t.Reload("borselftest-flyover");
    }

    private static void AfterFlyoverReload(GameComponent_SkipGateSelfTest t)
    {
        SkipGateSettingsDef settings = SkipGateSettings.Def!;
        Pawn? crewman = null;
        t.Step("a save made mid-flyover loads with the ship still crossing and the rest of the pods aboard", () =>
        {
            SkipGateShipFlyover? fly = Flyover();
            if (Mission.State != SkipGateState.Countdown || fly == null || Mission.Crew.Count != 1)
            {
                return "state " + Mission.State + ", ship overhead " + (fly != null) + ", crew " + Mission.Crew.Count;
            }
            crewman = Mission.Crew[0];
            if (fly.ticksDone < savedFlyoverTicks || fly.ticksDone > savedFlyoverTicks + 120 || fly.parts.Count != savedParts)
            {
                return "ticks done " + fly.ticksDone + ", saved at " + savedFlyoverTicks + ", parts " + fly.parts.Count + " of " + savedParts;
            }
            return Flight() != null && Flight()!.Pods.Count == savedPods - fly.podsDropped && fly.podsDropped >= 1 ? null
                : $"pods {savedPods}, dropped {fly.podsDropped}, still aboard {Flight()?.Pods.Count}";
        });
        t.Until("every pod comes down and the crew and cargo are out on the mothership", settings.flyoverTicks + 900, () =>
        {
            WatchPods();
            return crewman!.Spawned && crewman.Map == MotherMap && MotherMap!.listerThings.ThingsOfDef(ThingDefOf.MealSimple).Any(m => m.Spawned);
        }, () => "crewman spawned " + crewman?.Spawned + ", pods seen at " + podCells.Count + " cells");
        t.Step("the pods came down in a line along the south edge", () =>
        {
            if (podCells.Count < savedPods)
            {
                return "pods seen at " + podCells.Count + " cells, of " + savedPods;
            }
            IntVec3 off = podCells.FirstOrFallback(c => c.z > settings.flyoverInset + 6 || c.z < 2, IntVec3.Invalid);
            if (off.IsValid)
            {
                return "a pod came down at " + off;
            }
            int span = podCells.Max(c => c.x) - podCells.Min(c => c.x);
            return savedPods < 4 || span >= 20 ? null : "the pods span only " + span + " cells";
        });
        t.Step("the crew and cargo arrive as they left", () =>
        {
            if (crewman!.Dead || crewman.Downed)
            {
                return "the crewman is dead or down";
            }
            if (Mathf.Abs(crewman.needs.food.CurLevel - savedFood) > 0.02f || Mathf.Abs(crewman.needs.rest.CurLevel - savedRest) > 0.02f)
            {
                return $"food {savedFood} -> {crewman.needs.food.CurLevel}, rest {savedRest} -> {crewman.needs.rest.CurLevel}";
            }
            Thing meal = MotherMap!.listerThings.ThingsOfDef(ThingDefOf.MealSimple).First(m => m.Spawned);
            return meal.TryGetComp<CompRottable>().RotProgress - savedRot < 4000f ? null : "the meal aged by " + (meal.TryGetComp<CompRottable>().RotProgress - savedRot);
        });
        t.Until("the ship is gone: it flies on past the edge, the flight is over and a letter says there is no way back", settings.flyoverTicks + 600,
            () => Flyover() == null && Flight() == null && HasLetter("BOR_SkipGate_ShipLost_Label"),
            () => "ship overhead " + (Flyover() != null) + ", flight " + (Flight() != null));
        t.Step("the mainframe says where the team is", () =>
        {
            string expected = "BOR_SkipGate_AtMothership".Translate(Mission.CountdownTicksLeft.ToStringTicksToPeriod());
            return SkipGateUtility.MissionStatusText() == expected ? null : "says: " + SkipGateUtility.MissionStatusText();
        });
        t.Step("", () =>
        {
            Current.Game.CurrentMap = Find.Maps.First(m => m.IsPlayerHome);
            Mission.DebugReset();
            return null;
        });
        t.Frames(5);
        t.Step("the dev reset closes the mothership too", () =>
            Mission.State == SkipGateState.None && MotherMap == null ? null : "state " + Mission.State + ", mothership map " + (MotherMap != null));
        AfterMission(t);
    }

    // The colony is abandoned while its ship is in flight. Run last: nothing is left of the test colony afterwards.
    private static void NoColony(GameComponent_SkipGateSelfTest t)
    {
        SkipGateSettingsDef settings = SkipGateSettings.Def!;
        Pawn? last = null;
        t.Step("", () =>
        {
            Building core = Map.listerBuildings.AllBuildingsColonistOfDef(ThingDefOf.Ship_ComputerCore).First();
            last = Map.mapPawns.FreeColonistsSpawned.First(p => !p.Downed);
            last.DeSpawn();
            SkipGateShipUtility.DockedPods(core)[0].GetComp<CompTransporter>().GetDirectlyHeldThings().TryAdd(last);
            SkipGateLaunch.Launch((Building_ShipComputerCore)core);
            return null;
        });
        t.Until("", SkipGateShipLeaving.TotalTicks + 600, () => Mission.State == SkipGateState.InFlight);
        t.Step("with the colony abandoned, the crew in flight still keeps the game going", () =>
        {
            AllowNoMap = true;
            Map.Parent.Abandon(false);
            Find.GameEnder.CheckOrUpdateGameOver();
            if (Find.Maps.Count != 0 || Find.GameEnder.gameEnding)
            {
                return "maps left " + Find.Maps.Count + ", game ending " + Find.GameEnder.gameEnding;
            }
            Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            Mission.DebugArriveNow();
            return null;
        });
        t.Until("arrival works with no colony left", 3000, () => Mission.State == SkipGateState.Countdown && MotherMap != null && Find.CurrentMap == MotherMap,
            () => "state " + Mission.State + ", mothership map " + (MotherMap != null));
        t.Until("and the team lands there", settings.flyoverTicks + 900, () => last!.Spawned && last.Map == MotherMap, () => "spawned " + last?.Spawned);
    }

    private static LayoutRoom? RoomOf(Map map, IntVec3 c) => SkipGateMothership.Rooms(map).FirstOrDefault(r => r.Contains(c));

    private static void MothershipConsoles(GameComponent_SkipGateSelfTest t)
    {
        SkipGateSettingsDef settings = SkipGateSettings.Def!;
        List<Thing> Consoles() => SkipGateMothership.Consoles(mother!);
        t.Step("three consoles stand in the complex", () =>
        {
            CellRect inner = SkipGateMothership.ComplexRect(mother!).ContractedBy(settings.consoleWallMargin);
            if (Consoles().Count != settings.consoleCount || settings.consoleCount != 3)
            {
                return "consoles: " + Consoles().Count;
            }
            Thing? outside = Consoles().FirstOrDefault(c => !inner.Contains(c.Position));
            return outside == null ? null : "console at " + outside.Position + " is outside " + inner;
        });
        t.Step("the consoles are far apart", () =>
        {
            List<Thing> consoles = Consoles();
            for (int i = 0; i < consoles.Count; i++)
            {
                for (int j = i + 1; j < consoles.Count; j++)
                {
                    float dist = consoles[i].Position.DistanceTo(consoles[j].Position);
                    if (dist < settings.consoleMinSpacing || RoomOf(mother!, consoles[i].Position) == RoomOf(mother!, consoles[j].Position))
                    {
                        return $"consoles at {consoles[i].Position} and {consoles[j].Position} are {dist:F0} apart";
                    }
                }
            }
            return consoles.Any(c => RoomOf(mother!, c.Position) == null || SkipGateMothership.IsCorridor(RoomOf(mother!, c.Position)!)) ? "a console is in no room, or in a corridor" : null;
        });
        t.Step("a console cannot be destroyed", () =>
        {
            Thing console = Consoles()[0];
            if (console.def.useHitPoints || console.def.destroyable || console.def.building.claimable)
            {
                return $"useHitPoints {console.def.useHitPoints}, destroyable {console.def.destroyable}, claimable {console.def.building.claimable}";
            }
            console.TakeDamage(new DamageInfo(DamageDefOf.Bomb, 10000f));
            return console.Spawned && !console.Destroyed ? null : "the console is gone";
        });
        t.Step("a console takes twice an ancient terminal to hack, and a colonist standing at it may hack it", () =>
        {
            Thing console = Consoles()[0];
            CompHackable hackable = console.TryGetComp<CompHackable>();
            float terminal = DefDatabase<ThingDef>.GetNamed("AncientTerminal").GetCompProperties<CompProperties_Hackable>().defence;
            if (hackable.defence != settings.consoleHackDefence || hackable.defence != terminal * 2f)
            {
                return "defence " + hackable.defence + ", ancient terminal " + terminal;
            }
            Pawn hacker = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
            for (int i = 0; i < 40 && !HackUtility.IsCapableOfHacking(hacker); i++)
            {
                hacker.Destroy();
                hacker = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
            }
            GenSpawn.Spawn(hacker, console.InteractionCell, mother!);
            AcceptanceReport may = hackable.CanHackNow(hacker);
            hacker.Destroy();
            return may.Accepted ? null : "refused: " + may.Reason;
        });
        t.Step("a hacked console is counted once", () =>
        {
            GameComponent_SkipGateMission mission = GameComponent_SkipGateMission.Instance;
            int before = mission.ConsolesHacked;
            CompHackable hackable = Consoles()[0].TryGetComp<CompHackable>();
            hackable.HackNow();
            int once = mission.ConsolesHacked;
            hackable.HackNow();
            int twice = mission.ConsolesHacked;
            string message = "BOR_SkipGate_ConsoleHacked".Translate(1, settings.consoleCount);
            int told = Find.Archive.ArchivablesListForReading.Count(a => a.ArchivedLabel == message);
            return before == 0 && once == 1 && twice == 1 && told == 1 ? null : $"hacked count {before}, {once}, {twice}; told {told} times";
        });
    }
}
#endif
