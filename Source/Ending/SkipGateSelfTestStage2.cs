#if DEBUG
using System.Diagnostics;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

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

    private static SkipGateShipPart Part(ThingDef def, int x, int z, Rot4 rot) => new() { def = def, offset = new IntVec3(x, 0, z), rot = rot };

    private static bool Near(Vector3 a, Vector3 b) => Mathf.Abs(a.x - b.x) < 0.01f && Mathf.Abs(a.z - b.z) < 0.01f;

    // A core with one engine behind it, for a ship that flies the given way.
    private static List<SkipGateShipPart> ShipFlying(Rot4 heading) => new()
    {
        Part(ThingDefOf.Ship_ComputerCore, 0, 0, Rot4.North),
        Part(ThingDefOf.Ship_Engine, -heading.FacingCell.x * 8, -heading.FacingCell.z * 8, heading),
    };

    // The ship moves the way its engines push it, at the launch and over the mothership, with a flame over each nozzle.
    private static void ShipHeading(GameComponent_SkipGateSelfTest t)
    {
        SkipGateSettingsDef settings = SkipGateSettings.Def!;
        t.Step("a ship flies the way most of its engines face, north when it has none", () =>
        {
            ThingDef engine = ThingDefOf.Ship_Engine;
            List<SkipGateShipPart> mostlyEast = new() { Part(engine, 0, 0, Rot4.North), Part(engine, 6, 0, Rot4.East), Part(engine, 12, 0, Rot4.East) };
            List<SkipGateShipPart> none = new() { Part(ThingDefOf.Ship_ComputerCore, 0, 0, Rot4.South) };
            string got = string.Join(", ", new[] { mostlyEast, ShipFlying(Rot4.South), ShipFlying(Rot4.West), ShipFlying(Rot4.North), none }
                .Select(p => SkipGateShipDrawer.Heading(p).ToStringHuman()));
            string want = string.Join(", ", new[] { Rot4.East, Rot4.South, Rot4.West, Rot4.North, Rot4.North }.Select(r => r.ToStringHuman()));
            return got == want ? null : "headings: " + got + "; expected " + want;
        });
        t.Step("the leaving ship climbs the way its engines push", () =>
        {
            foreach (Rot4 heading in new[] { Rot4.North, Rot4.East, Rot4.South, Rot4.West })
            {
                SkipGateShipLeaving leaving = (SkipGateShipLeaving)ThingMaker.MakeThing(ThingDef.Named("BOR_SkipGateShipLeaving"));
                leaving.parts = ShipFlying(heading);
                leaving.ticksDone = settings.launchRiseTicks;
                Vector3 want = heading.FacingCell.ToVector3() * settings.launchRiseHeight;
                if (!Near(leaving.Lift, want))
                {
                    return $"engines facing {heading.ToStringHuman()}: the ship has moved {leaving.Lift}, expected {want}";
                }
            }
            return null;
        });
        t.Step("over the mothership the ship is drawn turned to fly east, its engines behind it", () =>
        {
            foreach (Rot4 heading in new[] { Rot4.North, Rot4.East, Rot4.South, Rot4.West })
            {
                List<SkipGateShipPart> parts = ShipFlying(heading);
                int turn = SkipGateShipFlyover.TurnFor(parts);
                Vector3 center = new(100f, 0f, 50f);
                Vector3 core = SkipGateShipDrawer.PartPos(parts, parts[0], center, 1f, turn);
                Vector3 engine = SkipGateShipDrawer.PartPos(parts, parts[1], center, 1f, turn);
                Vector2 built = SkipGateShipDrawer.Footprint(parts, 0);
                Vector2 drawn = SkipGateShipDrawer.Footprint(parts, turn);
                bool lengthwise = drawn.x == Mathf.Max(built.x, built.y) && drawn.y == Mathf.Min(built.x, built.y);
                if (engine.x > core.x - 4f || Mathf.Abs(engine.z - core.z) > 1.01f || !lengthwise)
                {
                    return $"built to fly {heading.ToStringHuman()}, turn {turn}: core at {core}, engine at {engine}, footprint {built} drawn as {drawn}";
                }
            }
            return null;
        });
        t.Step("the gate is the game's skip, opening as the ship comes up to it and open until the ship is through", () =>
        {
            float lead = SkipGateShipLeaving.GateOpenTicks / 60f;
            float open = lead + settings.launchJumpTicks / 60f;
            foreach ((string name, string shader) in new[] { ("BOR_SkipGateInner", "MotePsychicSkipInner"), ("BOR_SkipGateRing", "MotePsychicSkipRing") })
            {
                FleckDef? def = DefDatabase<FleckDef>.GetNamedSilentFail(name);
                if (def == null)
                {
                    return "no " + name;
                }
                float Param(string p) => def.graphicData.shaderParameters?.Select(s => HarmonyLib.Traverse.Create(s))
                    .Where(s => s.Field<string>("name").Value == p).Select(s => (float?)s.Field<Vector4>("value").Value.x).FirstOrDefault() ?? -1f;
                float opening = Param("_inTime");
                float stays = Param("_solidTime");
                if (def.graphicData.shaderType?.defName != shader || def.Lifetime < open - 0.001f || Mathf.Abs(opening - lead) > 0.001f || opening + stays < open - 0.001f)
                {
                    return $"{name}: shader {def.graphicData.shaderType?.defName}, lives {def.Lifetime} s, opens over {opening} s and stays {stays} s; "
                        + $"the ship needs it open {lead} s before the jump and for {open} s in all";
                }
            }
            return null;
        });
        t.Step("the ship and its flames are drawn after the gate's hole, so they show over it", () =>
        {
            Material hole = DefDatabase<FleckDef>.GetNamed("BOR_SkipGateInner").graphicData.Graphic.MatSingle;
            Material part = ThingDefOf.Ship_ComputerCore.graphic.MatAt(Rot4.North);
            Material flame = SkipGateLaunchTex.Flame;
            Material overPart = SkipGateShipDrawer.OverGate(part);
            Material overFlame = SkipGateShipDrawer.OverGate(flame);
            return overPart.renderQueue > hole.renderQueue && overFlame.renderQueue > hole.renderQueue && overPart.mainTexture == part.mainTexture ? null
                : $"hole {hole.shader.name} at {hole.renderQueue}; ship part {part.shader.name} at {part.renderQueue}, over the gate {overPart.renderQueue}; "
                    + $"flame {flame.shader.name} at {flame.renderQueue}, over the gate {overFlame.renderQueue}; "
                    + $"ground at {Find.CurrentMap.terrainGrid.TerrainAt(0).DrawMatSingle.renderQueue}";
        });
        t.Step("each engine burns two flames, one over each of its nozzles: a quarter of its length towards its back, a third of its width to either side", () =>
        {
            // An engine is 3 by 4 cells and pushes the way it faces: its two nozzles are one cell towards its back and one
            // cell to the left and to the right of its middle.
            foreach (float scale in new[] { 1f, 0.5f })
            {
                foreach (Rot4 heading in new[] { Rot4.North, Rot4.East, Rot4.South, Rot4.West })
                {
                    List<SkipGateShipPart> parts = ShipFlying(heading);
                    Vector3 center = new(100f, 0f, 50f);
                    Vector3 engine = SkipGateShipDrawer.PartPos(parts, parts[1], center, scale, 0);
                    foreach (int side in new[] { -1, 1 })
                    {
                        Vector3 flame = SkipGateShipDrawer.FlamePos(parts, parts[1], side, center, scale, 0);
                        Vector3 want = engine - heading.FacingCell.ToVector3() * scale + heading.RighthandCell.ToVector3() * (side * scale);
                        if (!Near(flame, want) || flame.y <= engine.y)
                        {
                            return $"engine facing {heading.ToStringHuman()} at scale {scale}, side {side}: engine at {engine}, flame at {flame}, expected {want} and above the engine";
                        }
                    }
                }
                // Turned to fly east, a north-built engine's nozzle end is to the west, its right-hand nozzle to the south.
                List<SkipGateShipPart> north = ShipFlying(Rot4.North);
                Vector3 turnedEngine = SkipGateShipDrawer.PartPos(north, north[1], Vector3.zero, scale, 1);
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 turnedFlame = SkipGateShipDrawer.FlamePos(north, north[1], side, Vector3.zero, scale, 1);
                    if (!Near(turnedFlame, turnedEngine + new Vector3(-scale, 0f, -side * scale)))
                    {
                        return $"turned east at scale {scale}, side {side}: engine at {turnedEngine}, flame at {turnedFlame}";
                    }
                }
            }
            return null;
        });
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
        ShipHeading(t);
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
        t.Step("the rooms hold the mothership's machinery: rechargers, generators and comms consoles, all of it the mechanoids' and none of it in front of a door", () =>
        {
            Map m = mother!;
            List<Thing> machines = m.listerThings.AllThings.Where(x => x.def.category == ThingCategory.Building && x.def != ThingDefOf.Wall
                && x is not Building_Door && x.def.defName != MothershipConsole.DefName && x.def != ThingDefOf.Ship_Engine).ToList();
            int rechargers = machines.Count(x => x is Building_MechCharger);
            int generators = machines.Count(x => x.TryGetComp<CompPowerPlant>() != null);
            int comms = machines.Count(x => x is Building_CommsConsole);
            List<LayoutRoom> halls = SkipGateMothership.Rooms(m).Where(r => !SkipGateMothership.IsCorridor(r)).ToList();
            int furnished = halls.Count(r => machines.Any(x => r.Contains(x.Position)));
            if (rechargers < 3 || generators < 3 || comms < 1 || furnished < halls.Count / 3 || furnished == halls.Count)
            {
                return $"rechargers {rechargers}, generators {generators}, comms consoles {comms}; {furnished} of {halls.Count} rooms furnished (some must stay bare)";
            }
            foreach (Thing machine in machines)
            {
                LayoutRoom? room = RoomOf(m, machine.Position);
                if (room == null || SkipGateMothership.IsCorridor(room) || (Faction.OfMechanoids != null && machine.def.CanHaveFaction && machine.Faction != Faction.OfMechanoids))
                {
                    return $"{machine} at {machine.Position}: in a room {room != null}, in a corridor {room != null && SkipGateMothership.IsCorridor(room)}, faction {machine.Faction?.Name ?? "none"}";
                }
                // The cell in front of a door stays free; beside that cell a machine may stand.
                if (machine.OccupiedRect().Cells.Any(c => GenAdj.CardinalDirections.Any(d => (c + d).GetDoor(m) != null)))
                {
                    return $"{machine} at {machine.Position} stands in front of a door";
                }
            }
            return null;
        });
        t.Step("a bank of engines lines the west face of the hull, nozzles outward", () =>
        {
            Map m = mother!;
            List<Thing> engines = m.listerThings.ThingsOfDef(ThingDefOf.Ship_Engine).OrderBy(x => x.Position.z).ToList();
            if (engines.Count < 4)
            {
                return "engines: " + engines.Count;
            }
            for (int i = 0; i < engines.Count; i++)
            {
                Thing engine = engines[i];
                CellRect rect = engine.OccupiedRect();
                bool onHull = rect.Cells.Any(c => RoomOf(m, c) != null);
                bool againstWall = Enumerable.Range(rect.minZ, rect.Height).All(z => new IntVec3(rect.maxX + 1, 0, z).GetEdifice(m)?.def == ThingDefOf.Wall);
                bool byDoor = rect.ExpandedBy(1).Cells.Any(c => c.InBounds(m) && c.GetDoor(m) != null);
                bool crowded = i > 0 && engine.Position.z - engines[i - 1].Position.z < settings.engineSpacing;
                // An engine pushes the way it faces: facing east, its nozzle end is to the west, away from the hull.
                if (engine.Rotation != Rot4.East || onHull || !againstWall || byDoor || crowded || rect.maxX >= m.Center.x)
                {
                    return $"engine at {engine.Position} facing {engine.Rotation.ToStringHuman()}: on the hull {onHull}, against its wall {againstWall}, by a door {byDoor}, "
                        + $"closer than {settings.engineSpacing} cells to the last {crowded}";
                }
            }
            return null;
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
        // For the close-ups the rooms are shown as they are: no fog over them and no darkness under the roof.
        t.Step("", () =>
        {
            mother!.fogGrid.ClearAllFog();
            DebugViewSettings.drawLightingOverlay = false;
            LookAt(mother!, mother!.Center, 24f);
            return null;
        });
        t.Frames(20);
        t.Shot("mothership-rooms");
        t.Step("", () =>
        {
            CellRect complex = SkipGateMothership.ComplexRect(mother!);
            LookAt(mother!, new IntVec3(complex.minX + 14, 0, mother!.Center.z), 24f);
            return null;
        });
        t.Frames(20);
        t.Shot("mothership-engines");
        t.Step("", () =>
        {
            DebugViewSettings.drawLightingOverlay = true;
            return null;
        });
        t.Step("a console's room too crowded for a free-standing turret still gets one, clear of the console and the doors", () =>
        {
            Map map = mother!;
            Thing console = SkipGateMothership.Consoles(map)[0];
            LayoutRoom room = RoomOf(map, console.Position)!;
            // A pillar in every 4x4 block of the room: nowhere is left for a turret with a clear cell all round it.
            foreach (IntVec3 c in Inside(room).Where(c => c.x % 4 == 0 && c.z % 4 == 0 && c.GetEdifice(map) == null && c != console.InteractionCell).ToList())
            {
                GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.Steel), c, map);
            }
            MothershipAssault.SpawnTurrets(map);
            Thing? turret = MothershipAssault.Turrets(map).FirstOrDefault(x => RoomOf(map, x.Position) == room);
            if (turret == null)
            {
                return "no turret in the console's room";
            }
            CellRect around = turret.OccupiedRect().ExpandedBy(1);
            IntVec3 start = new(map.Size.x / 2, 0, 2);
            bool reachable = map.reachability.CanReach(start, console.InteractionCell, PathEndMode.OnCell, TraverseParms.For(TraverseMode.PassDoors));
            return !around.Cells.Any(c => c.GetDoor(map) != null) && !around.Overlaps(console.OccupiedRect()) && reachable ? null
                : $"turret at {turret.Position}, console at {console.Position}: by a door {around.Cells.Any(c => c.GetDoor(map) != null)}, against the console {around.Overlaps(console.OccupiedRect())}, console reachable {reachable}";
        });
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
        t.Step("the arrival letter gives the number of consoles from the settings", () =>
        {
            string label = "BOR_SkipGate_Arrived_Label".Translate();
            string text = Find.LetterStack.LettersListForReading.OfType<ChoiceLetter>().LastOrDefault(l => l.Label.ToString() == label)?.Text.ToString() ?? "";
            string want = "BOR_SkipGate_Arrived_Text".Translate(Mathf.RoundToInt(settings.countdownHours * 2500f).ToStringTicksToPeriod(), settings.consoleCount);
            string other = "BOR_SkipGate_Arrived_Text".Translate("", 7);
            return text == want && other.Contains("7") ? null : $"letter: {text}; with 7 consoles the text would say: {other}";
        });
        t.StopPoint("arrival");
        GarrisonAtLanding(t);
        ClusterBuildingsAtLanding(t);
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
        t.Step("a distant explosion is heard as the ship is lost", () =>
        {
            List<string> playing = Find.SoundRoot.oneShotManager.PlayingOneShots.Select(x => x.subDef.parentDef.defName).ToList();
            return playing.Contains("BOR_SkipGate_ShipExplosion") ? null : "playing: " + playing.ToCommaList();
        });
        t.Step("the mainframe says where the team is", () =>
        {
            string expected = "BOR_SkipGate_AtMothership".Translate(Mission.CountdownTicksLeft.ToStringTicksToPeriod());
            return SkipGateUtility.MissionStatusText() == expected ? null : "says: " + SkipGateUtility.MissionStatusText();
        });
        GarrisonCountdown(t);
        t.Reload("borselftest-countdown");
    }

    private static void AfterCountdownReload(GameComponent_SkipGateSelfTest t)
    {
        SkipGateSettingsDef settings = SkipGateSettings.Def!;
        t.Step("a save made during the countdown loads with the same time left, the posts kept and the turrets in place", () =>
        {
            if (Mission.State != SkipGateState.Countdown || Mathf.Abs(Mission.CountdownTicksLeft - savedCountdown) > 600)
            {
                return "state " + Mission.State + ", countdown " + Mission.CountdownTicksLeft + ", saved at " + savedCountdown;
            }
            if (MothershipAssault.Turrets(MotherMap!).Count != savedTurrets || Mechs().Count != savedMechs)
            {
                return $"turrets {MothershipAssault.Turrets(MotherMap!).Count} of {savedTurrets}, mechanoids {Mechs().Count} of {savedMechs}";
            }
            Lord? lord = Mechs().Select(m => m.GetLord()).FirstOrDefault(l => l?.LordJob is LordJob_MothershipGarrison);
            return lord?.CurLordToil is LordToil_HoldPosts ? null : "the garrison's lord is doing " + lord?.CurLordToil?.GetType().Name;
        });
        t.Wait(600);
        t.Step("after the load the garrison still holds its posts", () => OffPost(settings));
        t.Step("the countdown is on screen", () =>
        {
            Alert_SkipGateCountdown alert = new();
            string period = Mission.CountdownTicksLeft.ToStringTicksToPeriod();
            if (!alert.GetReport().active || !alert.GetLabel().Contains(period))
            {
                return "active " + alert.GetReport().active + ", label " + alert.GetLabel();
            }
            return alert.GetExplanation().ToString().Contains(settings.consoleCount.ToString()) ? null : "explanation: " + alert.GetExplanation();
        });
        t.Step("the countdown alert is critical and points at the mothership", () =>
        {
            Alert_SkipGateCountdown alert = new();
            List<GlobalTargetInfo> culprits = alert.GetReport().AllCulprits.ToList();
            return alert.Priority == AlertPriority.Critical && culprits.Count > 0 && culprits.All(c => c.Map == MotherMap) ? null
                : $"priority {alert.Priority}, points at {culprits.Select(c => c.ToString()).ToCommaList()}";
        });
        t.Step("", () =>
        {
            // The fog is lifted for the picture and stays lifted: nothing the mechanoids do depends on it.
            MotherMap!.fogGrid.ClearAllFog();
            LookAt(MotherMap!, MotherMap!.Center, 40f);
            return null;
        });
        t.Frames(20);
        t.Shot("garrison");
        Assault(t);
        t.Reload("borselftest-frenzy");
    }

    private static void AfterFrenzyReload(GameComponent_SkipGateSelfTest t)
    {
        t.Step("a save made during the frenzy loads still attacking", () =>
        {
            Evade();
            if (Mission.State != SkipGateState.Frenzy || Mission.ConsolesHacked != 2)
            {
                return "state " + Mission.State + ", consoles hacked " + Mission.ConsolesHacked;
            }
            Pawn? idle = Mechs().FirstOrDefault(m => !Assaulting(m));
            return idle == null ? null : idle.LabelShort + " at " + idle.Position + " is doing " + (idle.GetLord()?.CurLordToil?.GetType().Name ?? "nothing, with no lord");
        });
        SkipGateSettingsDef settings = SkipGateSettings.Def!;
        List<Pawn> team = new();
        int drops = 0;
        t.Step("the third console starts the shutdown, at normal speed, with no drop", () =>
        {
            Evade();
            drops = CountLetters("BOR_SkipGate_Drop_Label");
            lostLettersBefore = CountLetters("BOR_SkipGate_Lost_Label") + CountLetters("BOR_SkipGate_GivenUp_Label");
            team = Mission.Crew.ToList();
            // One more of the team, who falls before the last console; the credits must still name them.
            Pawn fallen = Recruit();
            GenSpawn.Spawn(fallen, team.First(p => p.Spawned).Position, MotherMap!);
            Mission.Crew.Add(fallen);
            team.Add(fallen);
            fallen.Kill(null);
            // Kept through the reload: the credits must name these, whatever the save brings back.
            teamNames = team.Where(p => p.RaceProps.Humanlike && p.Faction == Faction.OfPlayer).Select(p => p.LabelCap.ToString()).ToList();
            fallenName = fallen.LabelCap;
            // Looking at the world, with the mothership the map behind it.
            Current.Game.CurrentMap = MotherMap;
            CameraJumper.TryShowWorld();
            Find.TickManager.CurTimeSpeed = TimeSpeed.Ultrafast;
            NextConsole().TryGetComp<CompHackable>().HackNow();
            worldAfterHack = WorldRendererUtility.WorldSelected;
            return Mission.State == SkipGateState.Shutdown && Find.TickManager.CurTimeSpeed == TimeSpeed.Normal && Find.MusicManagerPlay.NextSongTimer >= 30f
                && CountLetters("BOR_SkipGate_Drop_Label") == drops ? null
                : $"state {Mission.State}, speed {Find.TickManager.CurTimeSpeed}, next song in {Find.MusicManagerPlay.NextSongTimer:F0} s, drop letters {drops} -> {CountLetters("BOR_SkipGate_Drop_Label")}";
        });
        t.Step("hacked with the world on screen, the view goes to the mothership", () =>
            !worldAfterHack && Find.CurrentMap == MotherMap ? null : $"the world still on screen {worldAfterHack}, the mothership the current map {Find.CurrentMap == MotherMap}");
        t.Step("while it shuts down nobody can give up, no alert counts down and the mainframe says so", () =>
        {
            string giveUp = "BOR_SkipGate_GiveUp_Label".Translate();
            bool offered = team.Where(p => !p.Dead && p.Spawned).Any(p => p.GetGizmos().OfType<Command_Action>().Any(c => c.defaultLabel == giveUp));
            string? status = SkipGateUtility.MissionStatusText();
            string line = "BOR_SkipGate_AtMothership_Shutdown".Translate();
            return !SkipGateUtility.CanGiveUp && !offered && !new Alert_SkipGateCountdown().GetReport().active && status == line && !line.Contains("BOR_SkipGate") ? null
                : $"can give up {SkipGateUtility.CanGiveUp}, command on a colonist {offered}, alert {new Alert_SkipGateCountdown().GetReport().active}, mainframe says {status}";
        });
        t.Until("the complex blows up around the team first", 100,
            () => Blasts().Any(e => team.Any(p => !p.Dead && p.Spawned && p.Position.InHorDistOf(e.Position, 20f))),
            () => "explosions at " + Blasts().Select(e => e.Position.ToString()).ToCommaList() + ", team at " + team.Where(p => p.Spawned).Select(p => p.Position.ToString()).ToCommaList());
        t.Step("the blasts are set beside the team while it lives, and in the rooms when it does not", () =>
        {
            Map map = MotherMap!;
            List<Pawn> alive = team.Where(p => !p.Dead && p.Spawned).ToList();
            IntVec3 near = MothershipShutdown.BlastCell(map, 0, team);
            IntVec3 room = MothershipShutdown.BlastCell(map, 1, team);
            IntVec3 alone = MothershipShutdown.BlastCell(map, 0, new List<Pawn>());
            bool nearOk = alive.Count == 0 || (near.InBounds(map) && alive.Any(p => p.Position.InHorDistOf(near, 18.5f) && !p.Position.InHorDistOf(near, 5.5f)));
            return nearOk && room.InBounds(map) && RoomOf(map, room) != null && alone.InBounds(map) && RoomOf(map, alone) != null ? null
                : $"beside the team {near} (team at {alive.Select(p => p.Position.ToString()).ToCommaList()}), in a room {room}, with nobody left {alone}";
        });
        int seen = 0;
        t.Step("", () =>
        {
            foreach (Pawn pawn in team.Where(p => !p.Dead))
            {
                pawn.Kill(null);
            }
            seen = Patch_SelfTestCountBlasts.count;
            return null;
        });
        t.Wait(70);
        t.Until("with the team dead the complex goes on blowing up", 100, () => Patch_SelfTestCountBlasts.count > seen);
        t.Step("the team dying now does not lose the mission", () =>
            Mission.State == SkipGateState.Shutdown && !HasLetter("BOR_SkipGate_Lost_Label") ? null
                : "state " + Mission.State + ", lost letter " + HasLetter("BOR_SkipGate_Lost_Label"));
        t.Step("", () =>
        {
            LookAt(MotherMap!, SkipGateMothership.ComplexRect(MotherMap!).CenterCell, 40f);
            seen = Patch_SelfTestCountBlasts.count;
            return null;
        });
        // A blast still on screen for the picture.
        t.Until("", 100, () => Patch_SelfTestCountBlasts.count > seen && Blasts().Count > 0);
        t.Shot("shutdown");
        t.Step("", () =>
        {
            savedShutdownTicks = Mission.ShutdownTicksDone;
            return null;
        });
        t.Reload("borselftest-shutdown");
    }

    private static int savedShutdownTicks;
    private static int lostLettersBefore;
    private static bool worldAfterHack;
    private static List<string> teamNames = new();
    private static string fallenName = "";

    private static string CreditsText(Screen_Credits credits) =>
        HarmonyLib.Traverse.Create(credits).Field("creds").GetValue<List<CreditsEntry>>().OfType<CreditRecord_Text>().First().text;

    private static bool LaunchOffered(Thing core) => ((Building)core).GetGizmos().OfType<Command>().Any(c => c.defaultLabel == "BOR_SkipGate_Launch_Label".Translate());

    private static void AfterWonReload(GameComponent_SkipGateSelfTest t)
    {
        t.Step("a save made after the win loads still won", () =>
        {
            Building? core = Home.listerBuildings.AllBuildingsColonistOfDef(ThingDefOf.Ship_ComputerCore).FirstOrDefault();
            string closing = "BOR_SkipGate_Closing".Translate(Faction.OfPlayer.Name);
            return Mission.State == SkipGateState.Won && Faction.OfMechanoids.deactivated && SkipGateUtility.MissionStatusText() == closing && core != null && !LaunchOffered(core)
                ? null
                : $"state {Mission.State}, mechanoids off {Faction.OfMechanoids.deactivated}, mainframe says {SkipGateUtility.MissionStatusText()}, ship there {core != null}, launch offered {core != null && LaunchOffered(core)}";
        });
        t.Step("", () =>
        {
            // The rest of the run needs live mechanoids and another mission.
            Faction.OfMechanoids.deactivated = false;
            Mission.DebugReset();
            return null;
        });
        t.Step("the dev reset clears the win, and the game may send mech clusters and ship parts again", () =>
        {
            string? held = MechIncidents.FirstOrDefault(i => WouldFire(i) == false);
            return Mission.State == SkipGateState.None && held == null ? null : $"state {Mission.State}, still held back: {held}";
        });
        AfterMission(t);
    }

    // Set by a step: the game's own kill, asked of this pawn with no cause given, throws. See Patch_SelfTestUnkillable.
    public static Pawn? KillThrowsFor;

    private static List<ScenPart> ScenarioParts() => HarmonyLib.Traverse.Create(Find.Scenario).Field("parts").GetValue<List<ScenPart>>();

    private static readonly string[] MechIncidents = { "MechCluster", "DefoliatorShipPartCrash", "PsychicEmanatorShipPartCrash" };

    // Whether the storyteller could send this at the colony now; null when the incident is not in this game.
    private static bool? WouldFire(string incident)
    {
        IncidentDef? def = DefDatabase<IncidentDef>.GetNamedSilentFail(incident);
        if (def == null)
        {
            return null;
        }
        IncidentParms parms = StorytellerUtility.DefaultParmsNow(def.category, Home);
        return HarmonyLib.Traverse.Create(def.Worker).Method("CanFireNowSub", new[] { typeof(IncidentParms) }, new object[] { parms }).GetValue<bool>();
    }

    private static List<Thing> Blasts() => MotherMap?.listerThings.ThingsOfDef(ThingDefOf.Explosion) ?? new List<Thing>();

    // The colour the game's fade overlay is at, or is heading for.
    private static Color FadeColor() => HarmonyLib.Traverse.Create(typeof(ScreenFader)).Field<Color>("targetColor").Value;

    private static void AfterShutdownReload(GameComponent_SkipGateSelfTest t)
    {
        SkipGateSettingsDef settings = SkipGateSettings.Def!;
        List<Pawn> team = new();
        t.Step("a save made during the shutdown carries on from the same moment", () =>
        {
            team = Mission.Crew.ToList();
            return Mission.State == SkipGateState.Shutdown && Mission.ShutdownTicksDone >= savedShutdownTicks && Mission.ShutdownTicksDone - savedShutdownTicks <= 30 ? null
                : $"state {Mission.State}, {Mission.ShutdownTicksDone} ticks into it, saved at {savedShutdownTicks}";
        });
        bool musicHeard = false;
        t.Until("", settings.shutdownTicks, () =>
        {
            MusicManagerPlay music = Find.MusicManagerPlay;
            musicHeard |= music.IsPlaying && music.State != MusicManagerPlay.MusicManagerState.Fadeout;
            return Mission.ShutdownTicksDone > settings.shutdownTicks - settings.shutdownFadeTicks / 2;
        });
        t.Step("after the load the music stays silent to the end", () =>
            !musicHeard && Find.MusicManagerPlay.NextSongTimer >= 30f ? null
                : $"music heard {musicHeard}, playing {Find.MusicManagerPlay.IsPlaying} ({Find.MusicManagerPlay.CurrentSong?.defName}, {Find.MusicManagerPlay.State}), next song in {Find.MusicManagerPlay.NextSongTimer:F0} s");
        float alpha = 0f;
        int ticks = 0;
        t.Step("near the end the screen is going white", () =>
        {
            Color c = FadeColor();
            alpha = c.a;
            ticks = Mission.ShutdownTicksDone;
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            return c.r == 1f && c.g == 1f && c.b == 1f && c.a > 0f && c.a < 1f ? null : $"the overlay is {c}, {ticks} ticks into the shutdown";
        });
        t.Step("leaving for the main menu now would take the white off the screen", () =>
        {
            System.Reflection.MethodInfo? patch = HarmonyLib.Harmony.GetPatchInfo(HarmonyLib.AccessTools.Method(typeof(Root_Entry), nameof(Root_Entry.Start)))?.Postfixes
                .Select(x => x.PatchMethod).FirstOrDefault(m => m.DeclaringType?.Assembly == typeof(SkipGateSettings).Assembly);
            if (patch == null)
            {
                return "nothing of this mod runs when the main menu starts";
            }
            patch.Invoke(null, null);
            return FadeColor().a == 0f ? null : "the overlay is still " + FadeColor();
        });
        t.Frames(30);
        Pawn? unkillable = null;
        ScenPart_PursuingMechanoids? pursuit = null;
        t.Step("and the white holds while the game is paused", () =>
        {
            float now = FadeColor().a;
            int ticksNow = Mission.ShutdownTicksDone;
            // For the win: one of the colony's whom the game will refuse to kill, and Odyssey's pursuit still running.
            unkillable = Recruit();
            GenSpawn.Spawn(unkillable, CellFinder.RandomClosewalkCellNear(SkipGateMothership.ComplexRect(MotherMap!).CenterCell, MotherMap!, 10), MotherMap!);
            KillThrowsFor = unkillable;
            GameComponent_SkipGateSelfTest.ExpectedErrors.Add("could not be killed with the mothership");
            pursuit = new ScenPart_PursuingMechanoids { def = DefDatabase<ScenPartDef>.AllDefs.FirstOrDefault(d => d.scenPartClass == typeof(ScenPart_PursuingMechanoids)) };
            ScenarioParts().Add(pursuit);
            Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            return Mathf.Abs(now - alpha) < 0.001f && ticksNow == ticks ? null : $"alpha {alpha} -> {now}, ticks {ticks} -> {ticksNow}";
        });
        float whitest = 0f;
        t.Until("when the sequence ends the mission is won", settings.shutdownTicks + 120, () =>
        {
            if (Mission.State == SkipGateState.Shutdown)
            {
                whitest = Mathf.Max(whitest, FadeColor().a);
            }
            return Mission.State == SkipGateState.Won;
        }, () => "state " + Mission.State);
        t.Step("the win: by then the screen was white, the team is dead, the mothership is gone and the game is back at the colony", () =>
        {
            Pawn? alive = team.FirstOrDefault(p => !p.Dead);
            bool flight = Find.WorldObjects.AllWorldObjects.Any(o => o is WorldObject_SkipGateFlight);
            int lost = CountLetters("BOR_SkipGate_Lost_Label") + CountLetters("BOR_SkipGate_GivenUp_Label");
            float start = MothershipShutdown.FadeAlpha(0, settings);
            float end = MothershipShutdown.FadeAlpha(settings.shutdownTicks, settings);
            return whitest >= 0.9f && start == 0f && end == 1f && MotherMap == null && !flight && alive == null && lost == lostLettersBefore && Find.CurrentMap?.IsPlayerHome == true ? null
                : $"whitest {whitest}, fade from {start} to {end}, map closed {MotherMap == null}, a flight left {flight}, still alive: {alive?.LabelShort}, "
                    + $"letters of a loss {lostLettersBefore} -> {lost}, at the colony {Find.CurrentMap?.IsPlayerHome}";
        });
        t.Step("after the win the white heads back to clear", () => FadeColor().a == 0f ? null : "the overlay is heading for " + FadeColor());
        t.Step("one colonist the game would not kill does not hold the win up, and it is logged", () =>
        {
            KillThrowsFor = null;
            // The game rightly reports the one who lived as lost with the map. Later steps look for that letter after other endings.
            TakeLetter("LetterLabelPawnsLostBecauseMapClosed_Home");
            TakeLetter("LetterLabelPawnsLostBecauseMapClosed_Caravan");
            bool logged = Log.Messages.Any(m => m.type == LogMessageType.Error && m.text.Contains("could not be killed with the mothership"));
            return logged && unkillable != null && !unkillable.Spawned ? null : $"the refusal was logged {logged}, the colonist is still on a map {unkillable?.Spawned}";
        });
        t.Step("Odyssey's pursuing mechanoids are called off, and no mech cluster or ship part will be sent any more", () =>
        {
            bool calledOff = HarmonyLib.Traverse.Create(pursuit).Field("questCompleted").GetValue<bool>();
            ScenarioParts().Remove(pursuit!);
            string? fires = MechIncidents.FirstOrDefault(i => WouldFire(i) == true);
            return calledOff && fires == null ? null : $"the pursuit called off {calledOff}, would still fire: {fires}";
        });
        t.Step("the mechanoids are switched off, and the colony's own keep working", () =>
        {
            Pawn own = PawnGenerator.GeneratePawn(PawnKindDef.Named("Mech_Lifter"), Faction.OfPlayer);
            GenSpawn.Spawn(own, CellFinder.RandomClosewalkCellNear(Home.Center, Home, 10), Home);
            bool off = own.IsDeactivated();
            own.Destroy();
            return Faction.OfMechanoids.deactivated && !off ? null : $"mechanoid faction off {Faction.OfMechanoids.deactivated}, the colony's own lifter off {off}";
        });
        t.Step("the credits roll over the game and name the faction, the whole team and those who stayed", () =>
        {
            Screen_Credits? credits = Find.WindowStack.WindowOfType<Screen_Credits>();
            if (credits == null)
            {
                return "no credits on screen";
            }
            string text = CreditsText(credits);
            // Compared with the names kept from before the reload, so a team member lost by the save shows.
            string? unnamed = teamNames.FirstOrDefault(n => !text.Contains(n));
            Pawn stayer = Home.mapPawns.FreeColonistsSpawned.First();
            int teamAt = text.IndexOf("BOR_SkipGate_Credits_Team".Translate());
            int stayedAt = text.IndexOf("BOR_SkipGate_Credits_Stayed".Translate());
            return credits.wonGame && !credits.exitToMainMenu && credits.endCreditsSong == SongDefOf.EndCreditsSong && teamNames.Count > 1 && unnamed == null
                && text.Contains(Faction.OfPlayer.Name) && text.Contains(stayer.LabelCap) && teamAt >= 0 && stayedAt > teamAt && !text.Contains("BOR_SkipGate") ? null
                : $"won {credits.wonGame}, to the main menu {credits.exitToMainMenu}, song {credits.endCreditsSong?.defName}, team of {teamNames.Count}, not named: {unnamed}, "
                    + $"team heading at {teamAt}, stayed heading at {stayedAt}, text: {text}";
        });
        t.Step("a colonist at the mothership who did not fly is named with the team, and nobody of the team twice", () =>
        {
            string text = CreditsText(Find.WindowStack.WindowOfType<Screen_Credits>()!);
            List<string> lines = text.Split('\n').Select(l => l.Trim()).ToList();
            int teamAt = lines.IndexOf("BOR_SkipGate_Credits_Team".Translate());
            int stayedAt = lines.IndexOf("BOR_SkipGate_Credits_Stayed".Translate());
            int joinerAt = lines.IndexOf(unkillable!.LabelCap);
            string? twice = teamNames.FirstOrDefault(n => lines.Count(l => l == n) != 1);
            return teamAt >= 0 && joinerAt > teamAt && joinerAt < stayedAt && twice == null && lines.Contains(fallenName) ? null
                : $"team heading at line {teamAt}, the joiner {unkillable.LabelCap} at {joinerAt}, stayed heading at {stayedAt}; "
                    + $"not named exactly once: {twice} ({lines.Count(l => l == twice)} times); text: {text}";
        });
        // The credits fade the white out over three seconds: the picture is taken once it is gone, without the log that
        // the expected error above opened.
        t.Until("", 600, () => Time.realtimeSinceStartup > Screen_Credits.creationRealtime + 3.5f);
        t.Step("", () =>
        {
            Find.WindowStack.TryRemove(typeof(LudeonTK.EditWindow_Log));
            return null;
        });
        t.Shot("credits");
        t.Step("", () =>
        {
            Find.WindowStack.WindowOfType<Screen_Credits>()?.Close();
            return null;
        });
        t.Step("those at home remember it", () =>
        {
            ThoughtDef? memory = DefDatabase<ThoughtDef>.GetNamedSilentFail("BOR_SkipGate_MechSlayers");
            Pawn? without = memory == null ? null : Home.mapPawns.FreeColonistsSpawned.FirstOrDefault(p =>
                p.needs?.mood != null && p.needs.mood.thoughts.memories.GetFirstMemoryOfDef(memory) == null);
            return memory != null && without == null && memory.stages[0].baseMoodEffect > 0f ? null : $"the memory exists {memory != null}; without it: {without?.LabelShort}";
        });
        t.Step("the mainframe has its closing line and the Skip Gate launch is gone", () =>
        {
            Building core = Home.listerBuildings.AllBuildingsColonistOfDef(ThingDefOf.Ship_ComputerCore).FirstOrDefault()
                ?? SkipGateDevTools.BuildTestShip(Home.Center, Home)!;
            string closing = "BOR_SkipGate_Closing".Translate(Faction.OfPlayer.Name);
            bool found = GameComponent_SkipGateMission.HasFinding(SkipGateFinding.Mothership) && GameComponent_SkipGateMission.HasFinding(SkipGateFinding.SkipGate);
            bool vanilla = core.GetGizmos().OfType<Command>().Any(c => c.defaultLabel == "CommandShipLaunch".Translate());
            return SkipGateUtility.MissionStatusText() == closing && !closing.Contains("BOR_SkipGate") && closing.Contains(Faction.OfPlayer.Name) && found && vanilla && !LaunchOffered(core)
                ? null
                : $"mainframe says {SkipGateUtility.MissionStatusText()}, both findings {found}, vanilla launch there {vanilla}, Skip Gate launch offered {LaunchOffered(core)}";
        });
        t.Reload("borselftest-won");
    }

    private static int CountLetters(string key)
    {
        string label = key.Translate();
        return Find.LetterStack.LettersListForReading.Count(l => l.Label.ToString() == label);
    }

    // The newest letter with this label, taken off the stack so a later check cannot mistake it for a new one.
    private static ChoiceLetter? TakeLetter(string key)
    {
        string label = key.Translate();
        Letter? letter = Find.LetterStack.LettersListForReading.LastOrDefault(l => l.Label.ToString() == label);
        if (letter != null)
        {
            Find.LetterStack.RemoveLetter(letter);
        }
        return letter as ChoiceLetter;
    }

    private static Map Home => Find.Maps.First(m => m.IsPlayerHome);

    private static int countdownAtArrival;

    // A ship built with the dev tool leaves the colony with a crew made for the occasion and arrives. Ends with that crew
    // on the ground at the mothership, or, with land false, still aboard the ship overhead.
    private static void FlyOut(GameComponent_SkipGateSelfTest t, string what, Func<List<Pawn>> makeCrew, Action? onArrival = null, bool failFirstArrival = false,
        bool land = true)
    {
        SkipGateSettingsDef settings = SkipGateSettings.Def!;
        List<Pawn> crew = new();
        t.Step("", () =>
        {
            Map home = Home;
            Current.Game.CurrentMap = home;
            Building? core = home.listerBuildings.AllBuildingsColonistOfDef(ThingDefOf.Ship_ComputerCore).FirstOrDefault()
                ?? SkipGateDevTools.BuildTestShip(home.Center, home);
            crew = makeCrew();
            ThingOwner hold = SkipGateShipUtility.DockedPods(core!)[0].GetComp<CompTransporter>().GetDirectlyHeldThings();
            foreach (Pawn pawn in crew)
            {
                hold.TryAdd(pawn);
            }
            SkipGateLaunch.Launch((Building_ShipComputerCore)core!);
            return null;
        });
        t.Until("", SkipGateShipLeaving.TotalTicks + 600, () => Mission.State == SkipGateState.InFlight);
        if (failFirstArrival)
        {
            // The garrison cannot be made: a boss kind is missing.
            t.Step("", () =>
            {
                GameComponent_SkipGateSelfTest.ExpectedErrors.Add("could not arrive");
                GameComponent_SkipGateSelfTest.ExpectedErrors.Add("Error while generating pawn");
                settings.garrisonBosses.Add(null!);
                Mission.DebugArriveNow();
                return null;
            });
            t.Until("", 3000, () => Flight() != null && Flight()!.TicksLeft > 2500);
            t.Frames(5);
            t.Step("an arrival that fails leaves no map behind, and the ship tries again later", () =>
            {
                settings.garrisonBosses.RemoveAll(k => k == null);
                Find.WindowStack.TryRemove(typeof(LudeonTK.EditWindow_Log));
                int maps = Find.Maps.Count(SkipGateMothership.IsMothership) + Find.World.pocketMaps.Count(p => SkipGateMothership.IsMothership(p.Map));
                return maps == 0 && Mission.State == SkipGateState.InFlight && Mission.Crew.All(p => !p.Dead) ? null
                    : $"mothership maps left {maps}, state {Mission.State}";
            });
        }
        t.Step("", () =>
        {
            Mission.DebugArriveNow();
            return null;
        });
        t.Until(what, 3000, () => Mission.State == SkipGateState.Countdown && MotherMap != null, () => "state " + Mission.State);
        t.Step("", () =>
        {
            countdownAtArrival = Mission.CountdownTicksLeft;
            onArrival?.Invoke();
            return null;
        });
        if (!land)
        {
            return;
        }
        t.Until("", settings.flyoverTicks + 900, () => crew.All(p => p.Spawned && p.Map == MotherMap));
        t.Step("", () =>
        {
            SuitUp();
            return null;
        });
    }

    // The colony's mainframe. The dev ship's yard may have swallowed the one built earlier; then another is put up beside it.
    private static CompMainframe? Mainframe()
    {
        Map home = Home;
        CompMainframe? comp = home.listerThings.AllThings.Select(x => x.TryGetComp<CompMainframe>()).FirstOrDefault(c => c != null);
        if (comp != null)
        {
            return comp;
        }
        ThingDef def = DefDatabase<ThingDef>.GetNamed("BOR_Research_Unlocker_I");
        Thing array = ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
        array.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(array, home.Center + new IntVec3(24, 0, 0), home, WipeMode.Vanish);
        return array.TryGetComp<CompMainframe>();
    }

    private static Pawn Recruit() => PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);

    // The ways a mission ends short of the last console, each on a mission of its own.
    private static void Endings(GameComponent_SkipGateSelfTest t)
    {
        SkipGateSettingsDef settings = SkipGateSettings.Def!;
        FlyOut(t, "a ship sent after the first mission ended arrives", () => new List<Pawn> { Recruit() }, failFirstArrival: true);
        // The reset is used in the middle of the white.
        t.Step("", () =>
        {
            Mission.StartShutdown();
            return null;
        });
        t.Until("", settings.shutdownTicks, () => Mission.ShutdownTicksDone > settings.shutdownTicks - 60);
        float whiteBefore = 0f;
        t.Step("", () =>
        {
            whiteBefore = FadeColor().a;
            Current.Game.CurrentMap = Home;
            Mission.DebugReset();
            return null;
        });
        t.Frames(5);
        t.Step("the dev reset closes the mothership too, and in the middle of the shutdown takes the white off", () =>
        {
            // The dev reset leaves the crew to the game, which reports them lost with the map. A real ending must not.
            TakeLetter("LetterLabelPawnsLostBecauseMapClosed_Home");
            TakeLetter("LetterLabelPawnsLostBecauseMapClosed_Caravan");
            return Mission.State == SkipGateState.None && MotherMap == null && whiteBefore > 0.5f && FadeColor().a == 0f ? null
                : $"state {Mission.State}, mothership map {MotherMap != null}, the overlay {whiteBefore} before the reset and {FadeColor().a} after";
        });

        // A mothership taken away in the middle of the countdown, by another mod or a dev tool, while the team is still
        // aboard the ship overhead: nobody is handed to the world, and the mission must still end.
        Pawn? stranded = null;
        int lostLetters = 0;
        int givenUpLetters = 0;
        FlyOut(t, "a ship sent to see a countdown interrupted arrives", () => new List<Pawn> { (stranded = Recruit()) }, () =>
        {
            lostLetters = CountLetters("BOR_SkipGate_Lost_Label");
            givenUpLetters = CountLetters("BOR_SkipGate_GivenUp_Label");
            Current.Game.CurrentMap = Home;
            PocketMapUtility.DestroyPocketMap(MotherMap!);
        }, land: false);
        t.Until("a mission whose map is taken away before the last console ends, with the team still aboard the ship", 300,
            () => Mission.State == SkipGateState.None, () => "state " + Mission.State + ", the team aboard " + (Flight()?.PodsHaveAnyFreeColonist == true));
        t.Step("it ends as given up, with nobody named as dead who did not die, and nothing left in flight", () =>
        {
            int lost = CountLetters("BOR_SkipGate_Lost_Label") - lostLetters;
            int givenUp = CountLetters("BOR_SkipGate_GivenUp_Label") - givenUpLetters;
            TakeLetter("BOR_SkipGate_GivenUp_Label");
            return lost == 0 && givenUp == 1 && stranded!.Dead && Flight() == null ? null
                : $"lost letters {lost}, given-up letters {givenUp}, {stranded!.LabelShort} dead {stranded.Dead}, a flight left {Flight() != null}";
        });

        // A shutdown that loses its map half way, to another mod or a dev tool, must still end, and not leave the screen white.
        FlyOut(t, "a ship sent to see a shutdown interrupted arrives", () => new List<Pawn> { Recruit() });
        t.Step("", () =>
        {
            Mission.StartShutdown();
            return null;
        });
        t.Until("", settings.shutdownTicks, () => Mission.ShutdownTicksDone > settings.shutdownTicks - 60);
        t.Step("", () =>
        {
            PocketMapUtility.DestroyPocketMap(MotherMap!);
            return null;
        });
        t.Until("a shutdown whose map is taken away still ends in the win, and the white clears", 300,
            () => Mission.State == SkipGateState.Won && FadeColor().a == 0f, () => $"state {Mission.State}, the overlay is {FadeColor()}");
        t.Step("", () =>
        {
            Find.WindowStack.WindowOfType<Screen_Credits>()?.Close();
            Faction.OfMechanoids.deactivated = false;
            Current.Game.CurrentMap = Home;
            Mission.DebugReset();
            TakeLetter("LetterLabelPawnsLostBecauseMapClosed_Home");
            TakeLetter("LetterLabelPawnsLostBecauseMapClosed_Caravan");
            return null;
        });

        Pawn? first = null;
        int firstMap = -1;
        int shipLostLetters = 0;
        // The ship overhead is lost before it has let anyone go.
        FlyOut(t, "the next ship arrives", () => new List<Pawn> { (first = Recruit()) }, () =>
        {
            shipLostLetters = CountLetters("BOR_SkipGate_ShipLost_Label");
            Flyover()!.Destroy();
        });
        t.Wait(900);
        t.Step("a ship lost in mid-pass is replaced once: the team still comes down and the ship's end is told once", () =>
        {
            int letters = CountLetters("BOR_SkipGate_ShipLost_Label") - shipLostLetters;
            return first!.Spawned && first.Map == MotherMap && Flight() == null && Flyover() == null && letters == 1 ? null
                : $"team landed {first.Spawned}, flight left {Flight() != null}, ship overhead {Flyover() != null}, letters {letters}";
        });
        t.Step("", () =>
        {
            firstMap = MotherMap!.uniqueID;
            HealthUtility.DamageUntilDowned(first!, false);
            return null;
        });
        t.Wait(600);
        t.Step("a downed team is not a lost team", () =>
            first!.Downed && !first.Dead && Mission.State == SkipGateState.Countdown && MotherMap != null ? null
                : $"downed {first.Downed}, dead {first.Dead}, state {Mission.State}, map there {MotherMap != null}");
        t.Step("a colonist at the mothership can give the mission up from there, even when down; one at the colony cannot", () =>
        {
            string label = "BOR_SkipGate_GiveUp_Label".Translate();
            Command_Action? give = first!.GetGizmos().OfType<Command_Action>().FirstOrDefault(c => c.defaultLabel == label);
            bool atHome = Home.mapPawns.FreeColonistsSpawned.Any(p => p.GetGizmos().OfType<Command_Action>().Any(c => c.defaultLabel == label));
            if (give == null || atHome)
            {
                return "command on the downed colonist " + (give != null) + ", on a colonist at home " + atHome;
            }
            give.action();
            Dialog_MessageBox? box = Find.WindowStack.WindowOfType<Dialog_MessageBox>();
            bool asked = box != null && box.text.ToString().Contains(first.LabelShort);
            box?.Close();
            return asked && Mission.State == SkipGateState.Countdown ? null : "asked first " + asked + ", state " + Mission.State;
        });
        t.Step("", () =>
        {
            Current.Game.CurrentMap = MotherMap;
            first!.Kill(null);
            return null;
        });
        t.Until("when the last colonist there dies the mission is lost", 300, () => Mission.State == SkipGateState.None, () => "state " + Mission.State);
        t.Step("the mothership is closed while on screen, and one letter names the dead", () =>
        {
            if (MotherMap != null || Find.World.pocketMaps.Any(parent => SkipGateMothership.IsMothership(parent.Map)))
            {
                return "the mothership map is still there";
            }
            string text = TakeLetter("BOR_SkipGate_Lost_Label")?.Text.ToString() ?? "";
            if (!text.Contains(first!.LabelShort) || !first.Dead)
            {
                return "dead " + first.Dead + ", letter: " + text;
            }
            if (HasLetter("LetterLabelPawnsLostBecauseMapClosed_Home") || HasLetter("LetterLabelPawnsLostBecauseMapClosed_Caravan"))
            {
                return "the game reported pawns lost with the map";
            }
            return Find.CurrentMap?.IsPlayerHome == true ? null : "the screen is not back at the colony";
        });

        Pawn? second = null;
        Pawn? pet = null;
        Pawn? captive = null;
        Map? stray = null;
        t.Step("", () =>
        {
            // As the dev tool leaves one: a mothership map with no mission.
            stray = SkipGateMothership.GenerateMap();
            return stray == null ? "no stray map" : null;
        });
        FlyOut(t, "after a loss another ship can be sent, and arrives", () =>
        {
            second = Recruit();
            pet = PawnGenerator.GeneratePawn(PawnKindDef.Named("Husky"), Faction.OfPlayer);
            Faction other = Find.FactionManager.AllFactions.First(f => !f.IsPlayer && !f.Hidden && f.def.humanlikeFaction && !f.temporary);
            captive = PawnGenerator.GeneratePawn(other.RandomPawnKind(), other);
            captive.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);
            return new List<Pawn> { second, pet, captive };
        });
        t.Step("a mothership map with no mission does not take the mission's place", () =>
        {
            Map? map = Mission.MothershipMap;
            if (map == null || map == stray || second!.Map != map)
            {
                return $"the mission's map is the stray one {map == stray}, the team is on it {second!.Map == map}";
            }
            int drops = CountLetters("BOR_SkipGate_Drop_Label");
            int mechs = stray!.mapPawns.AllPawnsSpawned.Count;
            Thing console = SkipGateMothership.Consoles(stray).First();
            console.TryGetComp<CompHackable>().Hack(console.TryGetComp<CompHackable>().defence, null);
            bool quiet = Mission.ConsolesHacked == 0 && CountLetters("BOR_SkipGate_Drop_Label") == drops && stray.mapPawns.AllPawnsSpawned.Count == mechs
                && !stray.listerThings.AllThings.Any(x => x is Skyfaller);
            PocketMapUtility.DestroyPocketMap(stray);
            return quiet && Mission.MothershipMap == map && Mission.State == SkipGateState.Countdown ? null
                : $"hacking a console on the stray map: consoles hacked {Mission.ConsolesHacked}, drop letters {CountLetters("BOR_SkipGate_Drop_Label") - drops}, state {Mission.State}";
        });
        t.Step("a second attempt starts clean", () =>
        {
            Map map = MotherMap!;
            float worth = Mechs().Sum(m => m.kindDef.combatPower);
            int lords = map.lordManager.lords.Count(l => l.LordJob is LordJob_MothershipGarrison);
            int full = Mathf.RoundToInt(settings.countdownHours * 2500f);
            return map.uniqueID != firstMap && Mission.ConsolesHacked == 0 && Mathf.Abs(countdownAtArrival - full) <= 600 && lords == 1
                && worth <= MothershipAssault.GarrisonPoints && worth >= MothershipAssault.GarrisonPoints * 0.9f ? null
                : $"map {map.uniqueID} after {firstMap}, consoles hacked {Mission.ConsolesHacked}, countdown at arrival {countdownAtArrival} of {full}, garrison lords {lords}, garrison worth {worth}";
        });
        t.Step("", () =>
        {
            Current.Game.CurrentMap = Home;
            Find.WindowStack.Add(new Window_Mainframe(Home.mapPawns.FreeColonistsSpawned.First()));
            return null;
        });
        t.Frames(30);
        t.Shot("mainframe-give-up");
        t.Step("the mainframe's window stays open during a mission, with the give-up button", () =>
        {
            bool open = Find.WindowStack.IsOpen<Window_Mainframe>();
            Find.WindowStack.TryRemove(typeof(Window_Mainframe));
            return open && SkipGateUtility.CanGiveUp ? null : "window open " + open + ", can give up " + SkipGateUtility.CanGiveUp;
        });
        t.Step("a team can give the mission up from the mainframe, after a warning that names who is there", () =>
        {
            SuitUp();
            Current.Game.CurrentMap = MotherMap;
            string label = "BOR_SkipGate_GiveUp_Label".Translate();
            CompMainframe? mainframe = Mainframe();
            Command_Action? give = mainframe?.CompGetGizmosExtra().OfType<Command_Action>().FirstOrDefault(c => c.defaultLabel == label);
            if (give == null)
            {
                return "no give-up command on the mainframe (mainframe there: " + (mainframe != null) + ")";
            }
            if (second!.Dead || pet!.Dead || captive!.Dead)
            {
                return $"dead before the mission was given up: colonist {second.Dead}, animal {pet!.Dead}, prisoner {captive!.Dead}";
            }
            give.action();
            Dialog_MessageBox? box = Find.WindowStack.WindowOfType<Dialog_MessageBox>();
            if (box == null || !box.text.ToString().Contains(second.LabelShort) || Mission.State != SkipGateState.Countdown)
            {
                box?.Close();
                return "state " + Mission.State + ", confirmation: " + box?.text.ToString();
            }
            box.buttonAAction();
            box.Close();
            bool letter = TakeLetter("BOR_SkipGate_GivenUp_Label") != null;
            return Mission.State == SkipGateState.None && MotherMap == null && second.Dead && pet.Dead && captive.Dead && letter && Find.CurrentMap?.IsPlayerHome == true ? null
                : $"state {Mission.State}, map closed {MotherMap == null}, dead: colonist {second.Dead}, animal {pet.Dead}, prisoner {captive.Dead}; letter {letter}; at the colony {Find.CurrentMap?.IsPlayerHome}";
        });
        t.Step("no give-up command is offered once the mission is over", () =>
        {
            string label = "BOR_SkipGate_GiveUp_Label".Translate();
            CompMainframe? mainframe = Mainframe();
            // The last ship is for the colony's own end.
            SkipGateDevTools.BuildTestShip(Home.Center, Home);
            return mainframe != null && !mainframe.CompGetGizmosExtra().OfType<Command_Action>().Any(c => c.defaultLabel == label) ? null : "the command is still there";
        });
    }

    private static Thing NextConsole() => SkipGateMothership.Consoles(MotherMap!).First(c => c.TryGetComp<CompHackable>().IsHacked == false);

    private static bool Assaulting(Pawn mech) => mech.GetLord()?.CurLordToil is LordToil_AssaultColony;

    // The test's crew has to outlive what it sets off. Whenever a mechanoid comes within 60 cells, the crew is moved to
    // the corner of the map farthest from all of them.
    private static void Evade()
    {
        Map map = MotherMap!;
        List<Pawn> crew = Mission.Crew.Where(p => p.Spawned && p.Map == map).ToList();
        List<Pawn> mechs = Mechs();
        if (crew.Count == 0 || mechs.Count == 0 || !crew.Any(p => mechs.Any(m => m.Position.InHorDistOf(p.Position, 60f))))
        {
            return;
        }
        int far = map.Size.x - 5;
        IntVec3 corner = new[] { new IntVec3(4, 0, 4), new IntVec3(far, 0, 4), new IntVec3(4, 0, far), new IntVec3(far, 0, far) }
            .MaxBy(c => mechs.Min(m => m.Position.DistanceToSquared(c)));
        foreach (Pawn pawn in crew)
        {
            pawn.Position = corner;
            pawn.Notify_Teleported();
        }
    }

    private static void WaitSafely(GameComponent_SkipGateSelfTest t, int ticks)
    {
        int until = 0;
        t.Step("", () =>
        {
            until = Find.TickManager.TicksGame + ticks;
            return null;
        });
        t.Until("", ticks + 200, () =>
        {
            Evade();
            return Find.TickManager.TicksGame >= until;
        });
    }

    // Consoles hacked and the countdown run out, with the team out of reach.
    private static void Assault(GameComponent_SkipGateSelfTest t)
    {
        SkipGateSettingsDef settings = SkipGateSettings.Def!;
        HashSet<int> before = new();
        Thing? console = null;
        // New since the hack, but for what a war queen lets out herself once she has someone to fight.
        HashSet<PawnKindDef> released = DefDatabase<ThingDef>.AllDefs.Select(d => d.GetCompProperties<CompProperties_MechCarrier>()?.spawnPawnKind)
            .OfType<PawnKindDef>().ToHashSet();
        List<Pawn> Dropped() => Mechs().Where(m => !before.Contains(m.thingIDNumber) && !released.Contains(m.kindDef)).ToList();
        float Worth() => Dropped().Sum(m => m.kindDef.combatPower);
        void Hack()
        {
            before = Mechs().Select(m => m.thingIDNumber).ToHashSet();
            // A dead mechanoid an apocriton brings back later was here before the drop too.
            before.UnionWith(MotherMap!.listerThings.ThingsInGroup(ThingRequestGroup.Corpse).OfType<Corpse>()
                .Where(c => c.InnerPawn != null).Select(c => c.InnerPawn.thingIDNumber));
            console = NextConsole();
            console.TryGetComp<CompHackable>().HackNow();
        }
        t.Step("pods come down beside a hacked console, through a roof opened for them", () =>
        {
            Hack();
            List<Thing> pods = MotherMap!.listerThings.AllThings.Where(x => x is DropPodIncoming).ToList();
            Thing? stray = pods.FirstOrDefault(x => !x.Position.InHorDistOf(console!.Position, 20f));
            Thing? roofed = pods.FirstOrDefault(x => x.Position.Roofed(MotherMap!));
            return pods.Count > 0 && stray == null && roofed == null ? null
                : $"pods {pods.Count}; one at {stray?.Position}, the console at {console!.Position}; under a roof that would be punched through: {roofed?.Position}";
        });
        t.Until("the first console brings a quarter of the garrison down", 600, () =>
        {
            Evade();
            return Worth() >= MothershipAssault.GarrisonPoints * 0.22f;
        }, () => $"new mechanoids worth {Worth()} of {MothershipAssault.GarrisonPoints}");
        t.Step("no more than a quarter, no boss among them, with a letter", () =>
            Worth() <= MothershipAssault.GarrisonPoints * settings.dropShares[0] && Dropped().All(m => MothershipAssault.KindAllowed(m.kindDef)) && HasLetter("BOR_SkipGate_Drop_Label")
                ? null : $"worth {Worth()} of {MothershipAssault.GarrisonPoints}; kinds {Dropped().Select(m => m.kindDef.defName).Distinct().ToCommaList()}; letter {HasLetter("BOR_SkipGate_Drop_Label")}");
        t.Step("the drop attacks at once and its deaths shorten the countdown", () =>
        {
            Pawn? idle = Dropped().FirstOrDefault(m => !Assaulting(m));
            Pawn? left = Mechs().FirstOrDefault(m => posts.ContainsKey(m.thingIDNumber) && m.GetLord()?.CurLordToil is not LordToil_HoldPosts);
            if (idle != null || left != null)
            {
                return $"a dropped mechanoid not attacking: {idle?.LabelShort}; a garrison mechanoid off its post: {left?.LabelShort}"
                    + (left == null ? "" : $" (downed {left.Downed}, lord {left.GetLord()?.CurLordToil?.GetType().Name ?? "none"})");
            }
            int was = Mission.CountdownTicksLeft;
            Dropped().First().Kill(null);
            int hour = Mathf.RoundToInt(settings.hoursPerKill * 2500f);
            return Mathf.Abs(was - Mission.CountdownTicksLeft - hour) <= 5 ? null : $"countdown {was} -> {Mission.CountdownTicksLeft}";
        });
        t.Step("", () =>
        {
            Mission.DebugEndCountdown();
            return null;
        });
        t.Until("when the countdown ends the frenzy begins", 120, () =>
        {
            Evade();
            return Mission.State == SkipGateState.Frenzy;
        }, () => "state " + Mission.State);
        t.Step("then every mechanoid attacks, and the team is told", () =>
        {
            Pawn? idle = Mechs().FirstOrDefault(m => !Assaulting(m));
            if (idle != null)
            {
                return idle.LabelShort + " at " + idle.Position + " is doing " + (idle.GetLord()?.CurLordToil?.GetType().Name ?? "nothing, with no lord");
            }
            Alert_SkipGateCountdown alert = new();
            string label = "BOR_SkipGate_Alert_Frenzy".Translate();
            string line = "BOR_SkipGate_AtMothership_Frenzy".Translate();
            return HasLetter("BOR_SkipGate_Frenzy_Label") && alert.GetReport().active && alert.GetLabel() == label && SkipGateUtility.MissionStatusText() == line ? null
                : $"letter {HasLetter("BOR_SkipGate_Frenzy_Label")}, alert active {alert.GetReport().active} with label {alert.GetLabel()}, mainframe says {SkipGateUtility.MissionStatusText()}";
        });
        t.Step("during the frenzy a mechanoid brought back to life attacks with the rest", () =>
        {
            Pawn mech = Mechs().First(m => !settings.garrisonBosses.Contains(m.kindDef));
            mech.Kill(null);
            ResurrectionUtility.TryResurrect(mech);
            Lord? lord = mech.GetLord();
            return lord?.LordJob is LordJob_MothershipGarrison && Assaulting(mech) ? null
                : $"back to life, {mech.LabelShort} is with {lord?.LordJob?.GetType().Name ?? "no lord"}, doing {lord?.CurLordToil?.GetType().Name}";
        });
        t.Until("the garrison comes out of the complex after the team", 3000, () =>
        {
            Evade();
            CellRect near = SkipGateMothership.ComplexRect(MotherMap!).ExpandedBy(10);
            return Mechs().Any(m => posts.ContainsKey(m.thingIDNumber) && !near.Contains(m.Position));
        });
        bool wasOff = false;
        t.Step("", () =>
        {
            wasOff = Faction.OfMechanoids.deactivated;
            Faction.OfMechanoids.deactivated = true;
            Hack();
            return null;
        });
        t.Until("the second console brings 40% down, after the mechanoid faction was switched off", 600, () =>
        {
            Evade();
            return Worth() >= MothershipAssault.GarrisonPoints * 0.36f;
        }, () => $"new mechanoids worth {Worth()} of {MothershipAssault.GarrisonPoints}");
        WaitSafely(t, 120);
        t.Step("that drop is awake and attacking", () =>
        {
            try
            {
                Pawn? asleep = Dropped().FirstOrDefault(m => !AwakeAndUp(m));
                Pawn? idle = Dropped().FirstOrDefault(m => !Assaulting(m));
                return Worth() <= MothershipAssault.GarrisonPoints * settings.dropShares[1] && asleep == null && idle == null ? null
                    : $"worth {Worth()} of {MothershipAssault.GarrisonPoints}; switched off: {asleep?.LabelShort}; not attacking: {idle?.LabelShort}; kinds "
                        + Dropped().GroupBy(m => m.kindDef).Select(g => g.Count() + " " + g.Key.defName).ToCommaList();
            }
            finally
            {
                Faction.OfMechanoids.deactivated = wasOff;
            }
        });
    }

    private static readonly Dictionary<int, IntVec3> posts = new();
    private static int savedArrivalTick;
    private static int savedCountdown;
    private static int savedTurrets;
    private static int savedMechs;

    private static float ThreatScale => Find.Storyteller.difficulty.threatScale;

    private static List<Pawn> Mechs() => MotherMap!.mapPawns.AllPawnsSpawned.Where(p => p.RaceProps.IsMechanoid && p.Faction == Faction.OfMechanoids).ToList();

    private static bool AwakeAndUp(Pawn p) => !p.Downed && !p.IsDeactivated() && p.TryGetComp<CompCanBeDormant>()?.Awake != false;

    private static int Quarter(Map map, IntVec3 c)
    {
        IntVec3 middle = SkipGateMothership.ComplexRect(map).CenterCell;
        return (c.x > middle.x ? 1 : 0) + (c.z > middle.z ? 2 : 0);
    }

    // A mechanoid that has left its post, if any.
    private static string? OffPost(SkipGateSettingsDef settings)
    {
        CellRect complex = SkipGateMothership.ComplexRect(MotherMap!);
        foreach (Pawn mech in Mechs())
        {
            if (!posts.TryGetValue(mech.thingIDNumber, out IntVec3 post))
            {
                continue;
            }
            // One that brings the dead back walks to them and home again; it still stays inside.
            bool mayRoam = mech.abilities?.GetAbility(AbilityDefOf.ResurrectionMech) != null;
            // One posted beside an outer door may wander its five cells out through it.
            if (!complex.ExpandedBy(6).Contains(mech.Position) || (!mayRoam && mech.Position.DistanceTo(post) > settings.garrisonPostRadius + 2f))
            {
                return $"{mech.LabelShort} is at {mech.Position}, {mech.Position.DistanceTo(post):F0} cells from its post";
            }
        }
        return posts.Count > 0 ? null : "no posts on record";
    }

    // Right after the arrival, before anyone is on the ground.
    private static void GarrisonAtLanding(GameComponent_SkipGateSelfTest t)
    {
        SkipGateSettingsDef settings = SkipGateSettings.Def!;
        t.Step("the garrison is at full strength, bosses included", () =>
        {
            List<Pawn> mechs = Mechs();
            float budget = settings.garrisonPoints * ThreatScale;
            Pawn? odd = mechs.FirstOrDefault(m => !MothershipAssault.KindAllowed(m.kindDef) && !settings.garrisonBosses.Contains(m.kindDef));
            if (odd != null)
            {
                return "unexpected kind: " + odd.kindDef.defName;
            }
            float total = mechs.Sum(m => m.kindDef.combatPower);
            if (total > budget || total < budget * 0.9f)
            {
                return $"combat power {total} of {budget} ({mechs.Count} mechanoids, threat scale {ThreatScale})";
            }
            float was = Find.Storyteller.difficulty.threatScale;
            Find.Storyteller.difficulty.threatScale = was / 2f;
            List<Pawn> half = MothershipAssault.MakeMechanoids(MothershipAssault.GarrisonPoints);
            Find.Storyteller.difficulty.threatScale = was;
            float halfTotal = half.Sum(m => m.kindDef.combatPower);
            foreach (Pawn pawn in half)
            {
                pawn.Destroy();
            }
            return halfTotal <= budget / 2f && halfTotal >= budget / 2f * 0.9f ? null : $"at half the threat scale: {halfTotal} of {budget / 2f}";
        });
        t.Step("each boss guards a console", () =>
        {
            List<LayoutRoom?> consoleRooms = SkipGateMothership.Consoles(MotherMap!).Select(c => RoomOf(MotherMap!, c.Position)).ToList();
            List<LayoutRoom?> taken = new();
            foreach (PawnKindDef kind in settings.garrisonBosses)
            {
                List<Pawn> bosses = Mechs().Where(m => m.kindDef == kind).ToList();
                if (bosses.Count != 1)
                {
                    return bosses.Count + " of " + kind.defName;
                }
                LayoutRoom? room = RoomOf(MotherMap!, bosses[0].Position);
                if (room == null || !consoleRooms.Contains(room) || taken.Contains(room))
                {
                    return kind.defName + " at " + bosses[0].Position + " is not alone in a console's room";
                }
                taken.Add(room);
            }
            return settings.garrisonBosses.Count == 3 ? null : "bosses in the settings: " + settings.garrisonBosses.Count;
        });
        t.Step("the garrison starts inside, awake, in many rooms", () =>
        {
            CellRect complex = SkipGateMothership.ComplexRect(MotherMap!);
            List<Pawn> mechs = Mechs();
            Pawn? bad = mechs.FirstOrDefault(m => !complex.Contains(m.Position) || !AwakeAndUp(m));
            if (bad != null)
            {
                return $"{bad.LabelShort} at {bad.Position}: awake and up {AwakeAndUp(bad)}";
            }
            int rooms = mechs.Select(m => RoomOf(MotherMap!, m.Position)).Distinct().Count();
            int halls = SkipGateMothership.Rooms(MotherMap!).Count(r => !SkipGateMothership.IsCorridor(r));
            if (rooms < Mathf.Min(mechs.Count / 2, halls / 3))
            {
                return $"{mechs.Count} mechanoids in {rooms} rooms, of {halls} halls";
            }
            posts.Clear();
            foreach (Pawn mech in mechs)
            {
                posts[mech.thingIDNumber] = mech.Position;
            }
            savedArrivalTick = Find.TickManager.TicksGame;
            return mechs.All(m => m.GetLord()?.LordJob is LordJob_MothershipGarrison) ? null : "a mechanoid is not under the garrison's orders";
        });
        t.Step("charge and inferno turrets stand in the rooms, and a share of them outside against the hull", () =>
        {
            Map m = MotherMap!;
            List<Thing> all = MothershipAssault.Turrets(m);
            float budget = settings.turretPoints * ThreatScale;
            float total = all.Sum(x => x.def.building.combatPower);
            if (total > budget || total < budget * 0.85f || settings.turretDefs.Any(d => all.All(x => x.def != d)))
            {
                return $"turret power {total} of {budget}: " + all.GroupBy(x => x.def.defName).Select(g => g.Key + " x" + g.Count()).ToCommaList();
            }
            foreach (Thing turret in all)
            {
                if (!settings.turretDefs.Contains(turret.def) || turret.Faction != Faction.OfMechanoids || turret.TryGetComp<CompCanBeDormant>()?.Awake == false)
                {
                    return $"{turret} at {turret.Position}: faction {turret.Faction?.Name}, awake {turret.TryGetComp<CompCanBeDormant>()?.Awake}";
                }
                if (turret.OccupiedRect().ExpandedBy(1).Cells.Any(c => c.GetDoor(m) != null))
                {
                    return "turret at " + turret.Position + " touches a door";
                }
            }
            IntVec3 start = new(m.Size.x / 2, 0, 2);
            List<Thing> outside = all.Where(x => x.OccupiedRect().Cells.All(c => RoomOf(m, c) == null)).ToList();
            List<Thing> turrets = all.Except(outside).ToList();
            float outerBudget = budget * settings.outerTurretShare;
            float outer = outside.Sum(x => x.def.building.combatPower);
            if (outer > outerBudget || outer < outerBudget - settings.turretDefs.Max(d => d.building.combatPower))
            {
                return $"turret power outside {outer} of {outerBudget}: " + outside.GroupBy(x => x.def.defName).Select(g => g.Key + " x" + g.Count()).ToCommaList();
            }
            foreach (Thing turret in outside)
            {
                CellRect rect = turret.OccupiedRect();
                bool touching = rect.ExpandedBy(1).Cells.Any(c => RoomOf(m, c) != null || c.GetEdifice(m) is { } e && e != turret);
                bool near = rect.ExpandedBy(3).Cells.Any(c => RoomOf(m, c) != null);
                // In the open: the ground beside it can be walked to from the landing without opening a door.
                bool open = m.reachability.CanReach(start, turret, PathEndMode.Touch, TraverseParms.For(TraverseMode.NoPassClosedDoors));
                bool crowded = outside.Any(x => x != turret && x.Position.InHorDistOf(turret.Position, 10f));
                if (touching || !near || !open || crowded || turret.Position.Roofed(m))
                {
                    return $"turret outside at {turret.Position}: touching the hull or a building {touching}, within 3 cells of the hull {near}, in the open {open}, "
                        + $"within 10 cells of another {crowded}, roofed {turret.Position.Roofed(m)}";
                }
            }
            foreach (Thing console in SkipGateMothership.Consoles(m))
            {
                if (!turrets.Any(x => RoomOf(m, x.Position) == RoomOf(m, console.Position)))
                {
                    return "no turret in the room of the console at " + console.Position;
                }
                if (!m.reachability.CanReach(start, console.InteractionCell, PathEndMode.OnCell, TraverseParms.For(TraverseMode.PassDoors)))
                {
                    return "the console at " + console.Position + " cannot be reached any more";
                }
            }
            return turrets.GroupBy(x => RoomOf(m, x.Position)).Any(g => g.Count() > 2) ? "more than two turrets in one room" : null;
        });
        t.Step("four mortars stand under open sky inside the complex, one in each quarter, silent at first", () =>
        {
            Map m = MotherMap!;
            List<Thing> mortars = MothershipAssault.Mortars(m);
            if (mortars.Count != settings.mortarCount || settings.mortarCount != 4)
            {
                return "mortars: " + mortars.Count;
            }
            if (mortars.Select(x => Quarter(m, x.Position)).Distinct().Count() != 4)
            {
                return "quarters: " + mortars.Select(x => Quarter(m, x.Position).ToString()).ToCommaList();
            }
            foreach (Thing mortar in mortars)
            {
                LayoutRoom? room = RoomOf(m, mortar.Position);
                if (room == null || mortar.Faction != Faction.OfMechanoids || SkipGateMothership.Consoles(m).Any(c => RoomOf(m, c.Position) == room))
                {
                    return "mortar at " + mortar.Position + ": in a room " + (room != null) + ", faction " + mortar.Faction?.Name;
                }
                if (mortar.OccupiedRect().ExpandedBy(1).Cells.Any(c => c.Roofed(m)))
                {
                    return "mortar at " + mortar.Position + " is under a roof";
                }
                if (mortar.TryGetComp<CompInitiatable>().Initiated)
                {
                    return "mortar at " + mortar.Position + " may fire at once";
                }
            }
            IntVec3 start = new(m.Size.x / 2, 0, 2);
            LayoutRoom? cut = SkipGateMothership.Rooms(m).FirstOrDefault(room => !Inside(room).Any(c => c.Standable(m)
                && m.reachability.CanReach(start, c, PathEndMode.OnCell, TraverseParms.For(TraverseMode.PassDoors))));
            return cut == null ? null : "no way into the room at " + cut.Boundary;
        });
    }

    private static void ClusterBuildingsAtLanding(GameComponent_SkipGateSelfTest t)
    {
        SkipGateSettingsDef settings = SkipGateSettings.Def!;
        t.Step("the mech cluster buildings are scattered through the rooms, each one's full number, out of the way", () =>
        {
            Map m = MotherMap!;
            List<Thing> all = MothershipAssault.ClusterBuildings(m);
            foreach (ClusterBuildingEntry entry in settings.clusterBuildings)
            {
                int count = all.Count(x => x.def == entry.def);
                if (entry.def == null || count != MothershipAssault.ClusterCount(entry))
                {
                    return $"{count} of {entry.def?.defName ?? "a missing def"}, wanted {MothershipAssault.ClusterCount(entry)}";
                }
            }
            if (ModsConfig.RoyaltyActive != all.Any(MothershipAssault.HoldsMechanoids) || settings.clusterBuildings.Count != (ModsConfig.RoyaltyActive ? 8 : 2))
            {
                return $"kinds: {settings.clusterBuildings.Count}, Royalty {ModsConfig.RoyaltyActive}";
            }
            List<LayoutRoom> halls = SkipGateMothership.Rooms(m).Where(r => !SkipGateMothership.IsCorridor(r)).ToList();
            foreach (Thing thing in all)
            {
                LayoutRoom? room = RoomOf(m, thing.Position);
                if (room == null || SkipGateMothership.IsCorridor(room) || (thing.def.CanHaveFaction && thing.Faction != Faction.OfMechanoids)
                    || SkipGateMothership.Consoles(m).Any(c => RoomOf(m, c.Position) == room)
                    || thing.OccupiedRect().ExpandedBy(1).Cells.Any(c => c.GetEdifice(m) is { } e && e != thing))
                {
                    return $"{thing} at {thing.Position} is in a corridor, a console's room or against something";
                }
                if (MothershipAssault.HoldsMechanoids(thing) && (thing as Building)?.GetLord()?.LordJob is not LordJob_MothershipGarrison)
                {
                    return thing + " does not belong to the garrison";
                }
                if (MothershipAssault.Asleep(thing) != (thing.TryGetComp<CompPawnSpawnOnWakeup>() != null))
                {
                    return thing + " asleep: " + MothershipAssault.Asleep(thing);
                }
                if (MothershipAssault.Asleep(thing) && !all.Any(x => x.def == settings.clusterAlarmDef && RoomOf(m, x.Position) == room))
                {
                    return thing + " has no alarm in its room";
                }
            }
            int used = all.Select(x => RoomOf(m, x.Position)).Distinct().Count();
            Log.Message($"[BOR self-test] {all.Count} cluster buildings in {used} of {halls.Count} rooms");
            return used >= Mathf.Min(all.Count, halls.Count) / 2 ? null : $"{all.Count} buildings in only {used} of {halls.Count} rooms";
        });
    }

    // Late in the countdown. Leaves no cluster building that could add mechanoids to the counts of later steps.
    private static void ClusterBuildingsWake(GameComponent_SkipGateSelfTest t)
    {
        SkipGateSettingsDef settings = SkipGateSettings.Def!;
        List<Thing> Holding() => MothershipAssault.ClusterBuildings(MotherMap!).Where(MothershipAssault.HoldsMechanoids).ToList();
        HashSet<int> known = new();
        List<Pawn> Released() => Mechs().Where(m => !known.Contains(m.thingIDNumber)).ToList();
        Pawn? visitor = null;
        t.Step("a birther's mechanoid joins the garrison", () =>
        {
            foreach (CompSpawnerPawn birther in Holding().Select(x => x.TryGetComp<CompSpawnerPawn>()).Where(x => x != null))
            {
                if (birther.nextPawnSpawnTick <= Find.TickManager.TicksGame - 60 || birther.nextPawnSpawnTick > savedArrivalTick + 60000 * 3)
                {
                    return "the next one is due at " + birther.nextPawnSpawnTick + ", landed at " + savedArrivalTick;
                }
                birther.nextPawnSpawnTick = Find.TickManager.TicksGame;
            }
            return null;
        });
        t.Wait(120);
        t.Step("", () =>
        {
            foreach (Thing birther in Holding().Where(x => x.TryGetComp<CompSpawnerPawn>() != null))
            {
                Pawn? made = birther.TryGetComp<CompSpawnerPawn>().spawnedPawns.FirstOrDefault();
                if (made == null || !AwakeAndUp(made) || made.GetLord() != (birther as Building)?.GetLord() || made.mindState.duty?.def != DutyDefOf.Defend)
                {
                    return $"made {made}, lord {made?.GetLord()?.LordJob}, duty {made?.mindState.duty?.def}";
                }
            }
            Map m = MotherMap!;
            Thing? alarm = m.listerThings.AllThings.FirstOrDefault(x => settings.clusterAlarmDef != null && x.def == settings.clusterAlarmDef);
            if (alarm == null)
            {
                return ModsConfig.RoyaltyActive ? "no alarm" : null;
            }
            known = Mechs().Select(x => x.thingIDNumber).ToHashSet();
            // Beacons only drop where the map has been seen, as it would be with the team walking through.
            m.fogGrid.ClearAllFog();
            // Someone nobody there wants to shoot.
            visitor = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist);
            GenSpawn.Spawn(visitor, GenAdj.CellsAdjacent8Way(alarm).First(c => c.Standable(m)), m);
            LookAt(m, alarm.Position, 24f);
            return null;
        });
        t.Frames(20);
        t.Shot("cluster-buildings");
        t.Until("someone near an alarm sets off the capsules and beacons around it", 1500,
            () => !ModsConfig.RoyaltyActive || Holding().Any(x => !MothershipAssault.Asleep(x) && x.TryGetComp<CompPawnSpawnOnWakeup>() != null),
            () => Holding().Count + " still asleep");
        t.Step("", () =>
        {
            if (visitor is { Destroyed: false })
            {
                visitor.Destroy();
            }
            // The rest, so that both kinds are seen at work.
            foreach (Thing sleeper in Holding())
            {
                sleeper.TryGetComp<CompCanBeDormant>()?.WakeUp();
            }
            return null;
        });
        t.Wait(900);
        string? CheckReleased()
        {
            Thing? still = Holding().FirstOrDefault(x => MothershipAssault.Asleep(x) || x.TryGetComp<CompPawnSpawnOnWakeup>() is { CanSpawn: true });
            if (still != null || (ModsConfig.RoyaltyActive && Released().Sum(p => p.kindDef.combatPower) < 1000f))
            {
                return $"unopened: {still}; released: {Released().ToStringSafeEnumerable()}";
            }
            Pawn? wrong = Released().FirstOrDefault(p => !AwakeAndUp(p) || p.GetLord()?.LordJob is not LordJob_MothershipGarrison || p.mindState.duty?.def != DutyDefOf.Defend
                || !p.Position.InHorDistOf(p.mindState.duty.focus.Cell, settings.garrisonPostRadius + 2f));
            if (wrong != null)
            {
                return $"{wrong} at {wrong.Position}: awake {AwakeAndUp(wrong)}, lord {wrong.GetLord()?.LordJob}, duty {wrong.mindState.duty?.def} at {wrong.mindState.duty?.focus}";
            }
            if (Released().FirstOrDefault() is { } victim)
            {
                int before = Mission.CountdownTicksLeft;
                victim.Kill(null);
                if (Mathf.Abs(before - Mission.CountdownTicksLeft - Mathf.RoundToInt(settings.hoursPerKill * 2500f)) > 5)
                {
                    return "its death did not shorten the countdown";
                }
            }
            return null;
        }
        t.Step("what comes out of capsules and beacons is awake, holds a post and counts as the garrison", CheckReleased);
        t.Step("", () =>
        {
            // Once more, as after Odyssey's cerebrex core was destroyed.
            Faction.OfMechanoids.deactivated = true;
            known = Mechs().Select(x => x.thingIDNumber).ToHashSet();
            foreach (Thing holder in Holding())
            {
                if (holder.TryGetComp<CompPawnSpawnOnWakeup>() is { } opened)
                {
                    opened.points = 410f;
                }
                if (holder.TryGetComp<CompSpawnerPawn>() is { } birther)
                {
                    birther.nextPawnSpawnTick = Find.TickManager.TicksGame;
                }
            }
            return null;
        });
        t.Wait(900);
        t.Step("capsules, beacons and birthers work even after the mechanoid faction was switched off", () =>
        {
            string? result = CheckReleased() ?? (Holding().Select(x => x.TryGetComp<CompSpawnerPawn>()).Any(x => x != null && x.pawnsLeftToSpawn != 2) ? "a birther made nothing" : null);
            Faction.OfMechanoids.deactivated = false;
            foreach (Thing done in Holding())
            {
                done.Destroy();
            }
            return result;
        });
    }

    // With Odyssey the mothership is in vacuum. The test's crew did not pack for it; a player's would.
    private static void SuitUp()
    {
        foreach (Pawn pawn in Mission.Crew.Where(p => !p.Dead))
        {
            foreach (Hediff hediff in pawn.health.hediffSet.hediffs.Where(h => h.def.defName.StartsWith("Vacuum")).ToList())
            {
                pawn.health.RemoveHediff(hediff);
            }
            if (!pawn.RaceProps.Humanlike)
            {
                continue;
            }
            foreach (string name in new[] { "Apparel_Vacsuit", "Apparel_VacsuitHelmet" })
            {
                ThingDef? suit = DefDatabase<ThingDef>.GetNamedSilentFail(name);
                if (suit != null && !pawn.apparel.WornApparel.Any(a => a.def == suit))
                {
                    pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(suit, GenStuff.DefaultStuffFor(suit)), false);
                }
            }
        }
    }

    // With the team on the ground at the south edge.
    private static void GarrisonCountdown(GameComponent_SkipGateSelfTest t)
    {
        SkipGateSettingsDef settings = SkipGateSettings.Def!;
        List<Building_TurretGun> Mortars() => MothershipAssault.Mortars(MotherMap!).OfType<Building_TurretGun>().ToList();
        t.Step("", () =>
        {
            SuitUp();
            return null;
        });
        t.Step("the mortars came through the save still waiting", () =>
            Mortars().Count == settings.mortarCount && Mortars().All(x => x.GetComp<CompInitiatable>().initiationDelayTicksOverride == Mathf.RoundToInt(settings.mortarDelayHours * 2500f))
                ? null : "mortars " + Mortars().Count + ", delays " + Mortars().Select(x => x.GetComp<CompInitiatable>().initiationDelayTicksOverride.ToString()).ToCommaList());
        t.Until("", 3000, () => Find.TickManager.TicksGame >= savedArrivalTick + 2000);
        t.Step("during the countdown the garrison holds its posts", () => OffPost(settings));
        t.Until("an hour after landing the mortars come alive", 2000, () => Mortars().All(x => x.GetComp<CompInitiatable>().Initiated),
            () => "ticks since arrival " + (Find.TickManager.TicksGame - savedArrivalTick));
        t.Step("the mortars were silent for the whole of that hour", () =>
            Find.TickManager.TicksGame - savedArrivalTick >= settings.mortarDelayHours * 2500f ? null : "alive after " + (Find.TickManager.TicksGame - savedArrivalTick) + " ticks");
        t.Until("then they shell the team", 900, () => Mortars().Any(x => x.CurrentTarget.IsValid),
            () => "no mortar has a target; crew: " + Mission.Crew.Select(p => $"{p.LabelShort} at {p.PositionHeld} spawned {p.Spawned} downed {p.Downed} dead {p.Dead} [{p.health.hediffSet.hediffs.Select(h => h.def.defName + " " + h.Severity.ToString("F2")).ToCommaList()}]").ToCommaList()
                + "; mortars: " + Mortars().Select(x => $"at {x.Position} active {x.Active} roofed {x.Position.Roofed(x.Map)} verb ready {x.AttackVerb.Available()}").ToCommaList());
        t.Step("a mortar's target is the team or what it brought", () =>
        {
            Building_TurretGun aimed = Mortars().First(x => x.CurrentTarget.IsValid);
            Thing? target = aimed.CurrentTarget.Thing;
            string? result = target != null && (target.Faction == Faction.OfPlayer || Mission.Crew.Contains(target)) ? null : "target: " + (target?.ToString() ?? aimed.CurrentTarget.ToString());
            // The rest of the test needs its one crewman alive.
            foreach (Building_TurretGun mortar in Mortars())
            {
                mortar.Destroy();
            }
            return result;
        });
        t.Step("each mechanoid that dies takes an hour off the countdown, and a turret does not", () =>
        {
            int hour = Mathf.RoundToInt(settings.hoursPerKill * 2500f);
            int Left() => Mission.CountdownTicksLeft;
            int before = Left();
            Mechs().First(m => !settings.garrisonBosses.Contains(m.kindDef)).Kill(null);
            int afterKill = Left();
            Pawn second = Mechs().First(m => !settings.garrisonBosses.Contains(m.kindDef));
            // Shot to pieces, not removed by decree.
            for (int i = 0; i < 300 && !second.Dead; i++)
            {
                second.TakeDamage(new DamageInfo(DamageDefOf.Bomb, 300f, 999f));
            }
            int afterDamage = Left();
            if (!second.Dead || Mathf.Abs(before - afterKill - hour) > 5 || Mathf.Abs(afterKill - afterDamage - hour) > 5)
            {
                return $"countdown {before} -> {afterKill} -> {afterDamage}, second dead {second.Dead}";
            }
            // Not the war queen: she is needed below.
            Mechs().First(m => settings.garrisonBosses.Contains(m.kindDef) && m.TryGetComp<CompMechCarrier>() == null).Kill(null);
            int afterBoss = Left();
            MothershipAssault.Turrets(MotherMap!).First().Destroy();
            int afterTurret = Left();
            Pawn own = PawnGenerator.GeneratePawn(Mechs().First(m => !settings.garrisonBosses.Contains(m.kindDef)).kindDef, Faction.OfPlayer);
            GenSpawn.Spawn(own, Mission.Crew[0].Position, MotherMap!);
            own.Kill(null);
            int afterOwn = Left();
            return Mathf.Abs(afterDamage - afterBoss - hour) <= 5 && afterTurret == afterBoss && afterOwn == afterBoss ? null
                : $"boss {afterDamage} -> {afterBoss}, turret -> {afterTurret}, the team's own mechanoid -> {afterOwn}";
        });
        t.Step("a mechanoid brought back to life holds a post again, and its next death counts", () =>
        {
            // As an apocriton brings one back.
            Pawn mech = Mechs().First(m => !settings.garrisonBosses.Contains(m.kindDef));
            mech.Kill(null);
            int before = Mission.CountdownTicksLeft;
            if (!ResurrectionUtility.TryResurrect(mech))
            {
                return mech.LabelShort + " could not be brought back";
            }
            Lord? lord = mech.GetLord();
            if (lord?.LordJob is not LordJob_MothershipGarrison || lord.CurLordToil is not LordToil_HoldPosts)
            {
                return $"back to life, {mech.LabelShort} is with {lord?.LordJob?.GetType().Name ?? "no lord"}, doing {lord?.CurLordToil?.GetType().Name}";
            }
            posts[mech.thingIDNumber] = mech.Position;
            mech.Kill(null);
            int hour = Mathf.RoundToInt(settings.hoursPerKill * 2500f);
            return Mathf.Abs(before - Mission.CountdownTicksLeft - hour) <= 5 ? null : $"its second death: countdown {before} -> {Mission.CountdownTicksLeft}";
        });
        Pawn? switchedOff = null;
        t.Step("", () =>
        {
            // As Odyssey's cerebrex node switches off one mechanoid.
            switchedOff = Mechs().First(m => !settings.garrisonBosses.Contains(m.kindDef));
            switchedOff.GetComp<CompMechanoid>().Deactivate();
            return null;
        });
        t.Wait(120);
        t.Step("a mechanoid switched off by Odyssey's cerebrex node stays off at the mothership", () =>
        {
            Pawn mech = switchedOff!;
            return mech.IsDeactivated() && !AwakeAndUp(mech) ? null : $"{mech.LabelShort}: switched off {mech.IsDeactivated()}, awake and up {AwakeAndUp(mech)}";
        });
        t.Step("a garrison mechanoid that went down without dying stays in the garrison, and its death takes an hour off", () =>
        {
            Pawn mech = switchedOff!;
            bool kept = mech.GetLord()?.LordJob is LordJob_MothershipGarrison;
            int before = Mission.CountdownTicksLeft;
            mech.Kill(null);
            int hour = Mathf.RoundToInt(settings.hoursPerKill * 2500f);
            return kept && Mathf.Abs(before - Mission.CountdownTicksLeft - hour) <= 5 ? null
                : $"downed {mech.Downed}, kept in the garrison {kept}; its death: countdown {before} -> {Mission.CountdownTicksLeft}";
        });
        bool wasOff = false;
        t.Step("", () =>
        {
            wasOff = Faction.OfMechanoids.deactivated;
            Faction.OfMechanoids.deactivated = true;
            return null;
        });
        t.Wait(300);
        t.Step("with the mechanoid faction switched off a war queen still releases her urchins", () =>
        {
            Pawn? queen = Mechs().FirstOrDefault(m => m.TryGetComp<CompMechCarrier>() != null);
            CompMechCarrier? carrier = queen?.TryGetComp<CompMechCarrier>();
            if (queen == null || carrier == null || carrier.MaxCanSpawn <= 0)
            {
                return "no carrier ready in the garrison: " + (queen?.LabelShort ?? "none") + ", can release " + carrier?.MaxCanSpawn;
            }
            HashSet<int> known = Mechs().Select(m => m.thingIDNumber).ToHashSet();
            try
            {
                carrier.TrySpawnPawns();
            }
            catch (Exception e)
            {
                return "releasing them failed: " + e.Message.Split('\n')[0];
            }
            List<Pawn> urchins = Mechs().Where(m => !known.Contains(m.thingIDNumber)).ToList();
            bool fine = urchins.Count > 0 && urchins.All(u => AwakeAndUp(u) && u.GetLord() == queen.GetLord());
            string result = fine ? "" : $"{urchins.Count} released, awake and up {urchins.Count(AwakeAndUp)}, with the queen's lord {urchins.Count(u => u.GetLord() == queen.GetLord())}";
            foreach (Pawn urchin in urchins)
            {
                urchin.Destroy();
            }
            return fine ? null : result;
        });
        t.Step("the garrison and the turrets are awake even after the mechanoid faction was switched off", () =>
        {
            try
            {
                Pawn? asleep = Mechs().FirstOrDefault(m => !AwakeAndUp(m));
                if (asleep != null)
                {
                    return asleep.LabelShort + " at " + asleep.Position + " is switched off";
                }
                Thing? dormant = MothershipAssault.Turrets(MotherMap!).FirstOrDefault(x => x.TryGetComp<CompCanBeDormant>()?.Awake == false);
                if (dormant != null)
                {
                    return "turret at " + dormant.Position + " is dormant";
                }
                // Made while the faction is off, as the whole garrison is when the core was destroyed before the launch.
                Pawn made = MothershipAssault.MakeMechanoids(200f).First();
                GenSpawn.Spawn(made, Mechs().First().Position, MotherMap!);
                MothershipAssault.Activate(made);
                bool madeAwake = AwakeAndUp(made);
                made.Destroy();
                // Control: anywhere else the same faction's mechanoids are switched off.
                Map home = Find.Maps.First(x => x.IsPlayerHome);
                Pawn control = PawnGenerator.GeneratePawn(Mechs().First().kindDef, Faction.OfMechanoids);
                GenSpawn.Spawn(control, home.Center, home);
                bool controlOff = control.IsDeactivated();
                control.Destroy();
                return madeAwake && controlOff ? null : $"a new mechanoid at the mothership is awake {madeAwake}; one at the colony is switched off {controlOff}";
            }
            finally
            {
                Faction.OfMechanoids.deactivated = wasOff;
            }
        });
        ClusterBuildingsWake(t);
        t.Step("", () =>
        {
            savedCountdown = Mission.CountdownTicksLeft;
            savedTurrets = MothershipAssault.Turrets(MotherMap!).Count;
            savedMechs = Mechs().Count;
            return null;
        });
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
        t.Step("with no colony and no mainframe left, the team can still give the mission up", () =>
        {
            string label = "BOR_SkipGate_GiveUp_Label".Translate();
            return last!.GetGizmos().OfType<Command_Action>().Any(c => c.defaultLabel == label) ? null : "no give-up command on the colonist at the mothership";
        });
        t.Step("", () =>
        {
            // As Odyssey's cerebrex core leaves them.
            Faction.OfMechanoids.deactivated = true;
            Mission.StartShutdown();
            return null;
        });
        t.Until("with no colony left and the mechanoids already switched off, the mission can still be won", settings.shutdownTicks + 120,
            () => Mission.State == SkipGateState.Won, () => "state " + Mission.State);
        t.Step("then no map is left, the credits name nobody as staying, and the game may end", () =>
        {
            Screen_Credits? credits = Find.WindowStack.WindowOfType<Screen_Credits>();
            string text = credits == null ? "" : CreditsText(credits);
            bool teamNamed = text.Contains("BOR_SkipGate_Credits_Team".Translate()) && text.Contains(last!.LabelCap);
            bool stayed = text.Contains("BOR_SkipGate_Credits_Stayed".Translate());
            credits?.Close();
            return Find.Maps.Count == 0 && credits != null && teamNamed && !stayed && last!.Dead && Faction.OfMechanoids.deactivated && GameWouldEndWithNobodyHome() ? null
                : $"maps {Find.Maps.Count}, credits {credits != null}, team named {teamNamed}, a stayed heading {stayed}, the colonist dead {last!.Dead}, "
                    + $"mechanoids off {Faction.OfMechanoids.deactivated}, game ending {Find.GameEnder.gameEnding}";
        });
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
            // The placement spreads them as far as the layout allows; on this map that has always been more than this.
            const float farApart = 45f;
            List<Thing> consoles = Consoles();
            for (int i = 0; i < consoles.Count; i++)
            {
                for (int j = i + 1; j < consoles.Count; j++)
                {
                    float dist = consoles[i].Position.DistanceTo(consoles[j].Position);
                    if (dist < farApart || RoomOf(mother!, consoles[i].Position) == RoomOf(mother!, consoles[j].Position))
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
            // This map has no mission: the count is the map's own.
            int Hacked() => GameComponent_SkipGateMission.ConsolesHackedOn(mother!);
            int before = Hacked();
            CompHackable hackable = Consoles()[0].TryGetComp<CompHackable>();
            hackable.HackNow();
            int once = Hacked();
            hackable.HackNow();
            int twice = Hacked();
            string message = "BOR_SkipGate_ConsoleHacked".Translate(1, settings.consoleCount);
            int told = Find.Archive.ArchivablesListForReading.Count(a => a.ArchivedLabel == message);
            return before == 0 && once == 1 && twice == 1 && told == 1 ? null : $"hacked count {before}, {once}, {twice}; told {told} times";
        });
    }
}

// For the self-test alone: a pawn the game cannot kill when told to with no cause given, as the mission's end tells it.
// Anything else that would kill that pawn is ignored, so it is still alive when the end comes.
// Counts the explosions that go off on a mothership. One lasts about a dozen ticks, which a slow frame can step over
// before a check sees it on the map.
[HarmonyLib.HarmonyPatch(typeof(Explosion), nameof(Explosion.SpawnSetup))]
public static class Patch_SelfTestCountBlasts
{
    public static int count;

    public static void Postfix(Explosion __instance)
    {
        if (SkipGateMothership.IsMothership(__instance.Map))
        {
            count++;
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
public static class Patch_SelfTestUnkillable
{
    public static bool Prefix(Pawn __instance, DamageInfo? dinfo, Hediff exactCulprit)
    {
        if (__instance != SkipGateSelfTestSteps.KillThrowsFor)
        {
            return true;
        }
        if (dinfo == null && exactCulprit == null)
        {
            throw new System.InvalidOperationException("BOR self-test: this pawn cannot be killed");
        }
        return false;
    }
}
#endif
