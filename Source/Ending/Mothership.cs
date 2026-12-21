using HarmonyLib;
using RimWorld;
using Verse;

namespace BeyondOurReach;

// The mechanoid mothership: a pocket map that belongs to no colony, with a generated plasteel complex in the middle.
public static class SkipGateMothership
{
    public const string GeneratorName = "BOR_Mothership";
    public const string LayoutName = "BOR_MothershipComplex";
    public const string CorridorName = "BOR_MothershipCorridor";

    public static bool IsCorridor(LayoutRoom room) => room.requiredDef?.defName == CorridorName;

    // A new, empty mothership map. Null when the feature is off.
    public static Map? GenerateMap()
    {
        SkipGateSettingsDef? settings = SkipGateSettings.Def;
        MapGeneratorDef? generator = DefDatabase<MapGeneratorDef>.GetNamedSilentFail(GeneratorName);
        if (settings == null || generator == null)
        {
            return null;
        }
        // No source map: the mothership must outlive the colony that sent the ship.
        return PocketMapUtility.GeneratePocketMap(new IntVec3(settings.mapSize, 1, settings.mapSize), generator, null, null);
    }

    public static bool IsMothership(Map? map) => map?.generatorDef != null && map.generatorDef.defName == GeneratorName;

    // The square that holds every block of the complex, centred on the map.
    public static CellRect ComplexRect(Map map)
    {
        SkipGateSettingsDef? s = SkipGateSettings.Def;
        if (s == null)
        {
            return CellRect.Empty;
        }
        int side = s.complexBlocksPerSide * s.complexBlockSize + (s.complexBlocksPerSide - 1) * s.complexBlockGap;
        return new CellRect((map.Size.x - side) / 2, (map.Size.z - side) / 2, side, side);
    }

    public static List<CellRect> Blocks(Map map)
    {
        List<CellRect> blocks = new();
        SkipGateSettingsDef? s = SkipGateSettings.Def;
        if (s == null)
        {
            return blocks;
        }
        CellRect all = ComplexRect(map);
        int step = s.complexBlockSize + s.complexBlockGap;
        for (int x = 0; x < s.complexBlocksPerSide; x++)
        {
            for (int z = 0; z < s.complexBlocksPerSide; z++)
            {
                blocks.Add(new CellRect(all.minX + x * step, all.minZ + z * step, s.complexBlockSize, s.complexBlockSize));
            }
        }
        return blocks;
    }

    public static List<Thing> Consoles(Map map)
    {
        ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(MothershipConsole.DefName);
        return def == null ? new List<Thing>() : map.listerThings.ThingsOfDef(def).ToList();
    }

    // The room of the complex this cell is in. A cell in a wall between two rooms belongs to either.
    public static LayoutRoom? RoomAt(Map map, IntVec3 c) => Rooms(map).FirstOrDefault(r => r.Contains(c));

    public static List<LayoutRoom> Rooms(Map map) => map.layoutStructureSketches
        .Where(s => s.layoutDef?.defName == LayoutName && s.structureLayout != null)
        .SelectMany(s => s.structureLayout.Rooms).ToList();
}

// Bare rock from edge to edge, with nothing on it.
public class GenStep_MothershipGround : GenStep
{
    public override int SeedPart => 772310541;

    public override void Generate(Map map, GenStepParams parms)
    {
        TerrainDef rock = DefDatabase<TerrainDef>.GetNamed("Slate_Rough");
        foreach (IntVec3 c in map.AllCells)
        {
            map.terrainGrid.SetTerrain(c, rock);
        }
        // The south edge is where the pods come down; the fog is lifted from there.
        MapGenerator.PlayerStartSpot = new IntVec3(map.Size.x / 2, 0, SkipGateSettings.Def?.flyoverInset ?? 14);
    }
}

// The complex itself, built by the game's layout worker from BOR's own layout.
public class GenStep_MothershipComplex : GenStep
{
    public override int SeedPart => 772310542;

    public override void Generate(Map map, GenStepParams parms)
    {
        LayoutDef? layout = DefDatabase<LayoutDef>.GetNamedSilentFail(SkipGateMothership.LayoutName);
        if (layout == null)
        {
            return;
        }
        Faction mechanoids = Faction.OfMechanoids;
        foreach (CellRect block in SkipGateMothership.Blocks(map))
        {
            LayoutStructureSketch sketch = layout.Worker.GenerateStructureSketch(new StructureGenParams
            {
                size = new IntVec2(block.Width, block.Height),
                faction = mechanoids,
            });
            map.layoutStructureSketches.Add(sketch);
            layout.Worker.Spawn(sketch, map, block.Min, null, null, roofs: true, canReuseSketch: false, mechanoids);
        }
        MothershipConsole.PlaceConsoles(map);
    }
}

// The vanilla complex worker, without the loot crates and the comms console it adds at the end.
public class LayoutWorker_MothershipComplex : LayoutWorkerComplex
{
    public LayoutWorker_MothershipComplex(LayoutDef def)
        : base(def)
    {
    }

    protected override void PostSpawnStructure(List<LayoutRoom> rooms, Map map, List<Thing> allSpawnedThings)
    {
    }
}

// A corridor with outer doors, as in the vanilla complex, but the doors it adds belong to the complex's owner.
public class RoomContents_MothershipCorridor : RoomContents_Corridor
{
    public override void FillRoom(Map map, LayoutRoom room, Faction faction, float? threatPoints = null)
    {
        base.FillRoom(map, room, faction, threatPoints);
        if (faction == null)
        {
            return;
        }
        foreach (CellRect rect in room.rects)
        {
            foreach (IntVec3 c in rect)
            {
                Building_Door? door = c.InBounds(map) ? c.GetDoor(map) : null;
                if (door != null && door.Faction == null)
                {
                    door.SetFaction(faction);
                }
            }
        }
    }
}

// The game works out raid points for a pocket map from the map it was entered from. The mothership has none, and
// without this the lookup throws for anything that asks. Patched via the assembly-wide PatchAll in SettingsWindowPatch.
[HarmonyPatch(typeof(StorytellerUtility), nameof(StorytellerUtility.DefaultThreatPointsNow))]
public static class Patch_MothershipThreatPoints
{
    public static bool Prefix(IIncidentTarget target, ref float __result)
    {
        SkipGateSettingsDef? settings = SkipGateSettings.Def;
        if (settings == null || target is not Map map || !SkipGateMothership.IsMothership(map) || map.PocketMapParent?.sourceMap != null)
        {
            return true;
        }
        __result = settings.garrisonPoints;
        return false;
    }
}
