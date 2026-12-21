using UnityEngine;
using RimWorld;
using Verse;

namespace BeyondOurReach;

public class CompProperties_MothershipConsole : CompProperties
{
    public CompProperties_MothershipConsole()
    {
        compClass = typeof(CompMothershipConsole);
    }
}

// Sits beside the console's hackable part: sets how long the hack takes, and tells the mission when it is done.
public class CompMothershipConsole : ThingComp
{
    private bool reported;

    public override void PostSpawnSetup(bool respawningAfterLoad)
    {
        base.PostSpawnSetup(respawningAfterLoad);
        SkipGateSettingsDef? settings = SkipGateSettings.Def;
        CompHackable? hackable = parent.GetComp<CompHackable>();
        // The hackable part has just copied its own def's number; the settings def has the last word.
        if (!respawningAfterLoad && settings != null && hackable != null)
        {
            hackable.defence = settings.consoleHackDefence;
        }
    }

    public override void ReceiveCompSignal(string signal)
    {
        if (signal != CompHackable.HackedSignal || reported || SkipGateSettings.Def == null)
        {
            return;
        }
        reported = true;
        GameComponent_SkipGateMission.Instance?.Notify_ConsoleHacked(parent);
    }

    public override void PostExposeData()
    {
        Scribe_Values.Look(ref reported, "borConsoleReported");
    }
}

public static class MothershipConsole
{
    public const string DefName = "BOR_MothershipConsole";

    private static IntVec3 Middle(LayoutRoom room) => room.Boundary.CenterCell;

    // The smallest distance between any two of these rooms.
    private static float Spread(List<LayoutRoom> rooms)
    {
        float least = float.MaxValue;
        for (int i = 0; i < rooms.Count; i++)
        {
            for (int j = i + 1; j < rooms.Count; j++)
            {
                least = Mathf.Min(least, Middle(rooms[i]).DistanceTo(Middle(rooms[j])));
            }
        }
        return least;
    }

    // Rooms for the consoles: away from the outer wall and as far from each other as the layout allows. From a first
    // room, each next one is the room farthest from those already taken; several first rooms are tried.
    public static List<LayoutRoom> PickRooms(Map map, int count, int wallMargin)
    {
        CellRect inner = SkipGateMothership.ComplexRect(map).ContractedBy(wallMargin);
        List<LayoutRoom> halls = SkipGateMothership.Rooms(map).Where(r => !SkipGateMothership.IsCorridor(r) && r.Area >= 49).ToList();
        List<LayoutRoom> candidates = halls.Where(r => r.rects.All(rect => rect.minX >= inner.minX && rect.maxX <= inner.maxX
            && rect.minZ >= inner.minZ && rect.maxZ <= inner.maxZ)).ToList();
        if (candidates.Count < count)
        {
            // A layout too small to keep the margin still gets its consoles.
            candidates = halls;
        }
        List<LayoutRoom> best = new();
        float bestSpread = -1f;
        foreach (LayoutRoom first in candidates.InRandomOrder().Take(12))
        {
            List<LayoutRoom> taken = new() { first };
            while (taken.Count < count && taken.Count < candidates.Count)
            {
                taken.Add(candidates.Where(r => !taken.Contains(r)).MaxBy(r => taken.Min(x => Middle(x).DistanceTo(Middle(r)))));
            }
            float spread = Spread(taken);
            if (spread > bestSpread)
            {
                bestSpread = spread;
                best = taken;
            }
        }
        return best;
    }

    public static void PlaceConsoles(Map map)
    {
        SkipGateSettingsDef? settings = SkipGateSettings.Def;
        ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(DefName);
        if (settings == null || def == null)
        {
            return;
        }
        foreach (LayoutRoom room in PickRooms(map, settings.consoleCount, settings.consoleWallMargin))
        {
            // Kept off the walls, so the cell a hacker stands on is inside the room.
            if (room.TryGetRandomCellInRoom(def, map, out IntVec3 cell, Rot4.South, 2, 1) || room.TryGetRandomCellInRoom(def, map, out cell, Rot4.South, 1))
            {
                GenSpawn.Spawn(ThingMaker.MakeThing(def), cell, map, Rot4.South);
            }
            else
            {
                Log.Error("[BOR] No place for a mothership console in the room at " + room.Boundary);
            }
        }
    }
}
