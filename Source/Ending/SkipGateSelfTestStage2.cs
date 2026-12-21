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
