using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace BeyondOurReach;

// Where a mission takes place and between whom, settled before its quest is made.
public class WarMissionPlan
{
    public PlanetTile tile;
    public Faction foe = null!;
    public Faction? friend;
}

// Finds the factions and the place for a mission, and puts people on its map.
public static class WarForces
{
    private static WarSettingsDef Settings => GameComponent_War.Settings;

    // ---- Factions ----

    // The home map missions are measured from; one on the ground if there is one.
    public static Map? Home => Find.Maps.Where(m => m.IsPlayerHome && !m.Tile.LayerDef.isSpace).OrderByDescending(m => m.mapPawns.FreeColonistsSpawnedCount).FirstOrDefault()
        ?? Find.AnyPlayerHomeMap;

    private static float Distance(Settlement s, PlanetTile from) => s.Tile.Layer == from.Layer ? Find.WorldGrid.ApproxDistanceInTiles(from, s.Tile) : float.MaxValue;

    private static bool CanStand(Faction? f) => f is { IsPlayer: false, defeated: false, temporary: false, deactivated: false };

    // The faction's settlement closest to home, and how far it is.
    private static (Settlement? town, float distance) Nearest(Faction f, PlanetTile from) => Find.WorldObjects.Settlements.Where(s => s.Faction == f && !s.HasMap)
        .Select(s => ((Settlement?)s, Distance(s, from))).OrderBy(s => s.Item2).FirstOrDefault((null, float.MaxValue));

    private static Faction? Nearest(IEnumerable<Faction> factions, PlanetTile from) => factions.OrderBy(f => Nearest(f, from).distance).FirstOrDefault();

    private static bool Pirates(Faction f) => Settings.pirates.Contains(f.def.defName);

    // Whether a faction can be this ally at all, whatever it thinks of the colony.
    private static bool CouldBe(WarAlly ally, Faction f) => CanStand(f) && ally switch
    {
        WarAlly.Outlanders => !f.Hidden && f.def.categoryTag == "Outlander",
        WarAlly.Solar => f.def.defName == "BOR_SolarRepublic",
        WarAlly.Kwazaari => f.def == BOR_KwazaariDefOf.BOR_KwazaarBazaar,
        WarAlly.Empire => f == Faction.OfEmpire,
        WarAlly.Pirates => !f.Hidden && Pirates(f),
        WarAlly.Tribals => !f.Hidden && f.def.categoryTag == "Tribal",
        _ => false
    };

    // Whether it would stand with the colony now. The Light's allies must not be its enemies. The Dark's may be.
    public static bool WouldStand(WarAlly ally, Faction? f) => f != null && CouldBe(ally, f)
        && (WarMissionRules.SideOf(ally) == WarSide.Dark || !f.HostileTo(Faction.OfPlayer));

    private static Faction? FriendFor(WarAlly ally, PlanetTile home)
    {
        // The Kwazaari are asked over the comm console.
        if (ally == WarAlly.Kwazaari && !Find.Maps.Any(m => m.IsPlayerHome && m.listerBuildings.allBuildingsColonist.Any(b => b.TryGetComp<CompKwazaariUplink>() != null && SignalUtility.Powered(b))))
        {
            return null;
        }
        return Nearest(Find.FactionManager.AllFactionsListForReading.Where(f => WouldStand(ally, f)), home);
    }

    private static Faction? FoeFor(WarMissionDef mission, Faction? friend, PlanetTile home)
    {
        Faction? Of(FactionDef def) => Find.FactionManager.FirstFactionOfDef(def);
        return mission.foe switch
        {
            WarFoe.Umbrals => Of(BOR_UmbralDefOf.BOR_Umbrals),
            WarFoe.Vanquishers => Of(BOR_WarDefOf.BOR_Tenebrites),
            WarFoe.Crusade => Of(BOR_WarDefOf.BOR_OrientisCrusade),
            WarFoe.Pirates => Nearest(Enemies().Where(Pirates), home) ?? Of(BOR_WarDefOf.BOR_Tenebrites),
            WarFoe.Town => Nearest(Enemies().Where(f => f != friend && Nearest(f, home).distance <= Settings.missionMaxTiles - 3f), home) ?? Of(BOR_WarDefOf.BOR_OrientisCrusade),
            _ => null
        };
    }

    // Visible people the colony is already at war with, who can field fighters. Not the Vanquishers: they serve the Dark
    // Archotechs themselves, and the least of them is too strong for a mission that doesn't ask for them by name.
    private static IEnumerable<Faction> Enemies() => Find.FactionManager.AllFactionsListForReading.Where(f => CanStand(f) && !f.Hidden && f.def.humanlikeFaction && f.def != BOR_WarDefOf.BOR_Tenebrites
        && f.HostileTo(Faction.OfPlayer) && !GameComponent_War.Instance.Missions.InTruce(f) && f.def.pawnGroupMakers?.Any(g => g.kindDef == PawnGroupKindDefOf.Combat) == true);

    // ---- Place ----

    // Null when the mission can't take place now: someone it needs isn't there, or there is no room on the map.
    public static WarMissionPlan? Plan(WarMissionDef mission)
    {
        if (Home is not Map home)
        {
            return null;
        }
        Faction? friend = mission.IsAlly ? FriendFor(mission.ally, home.Tile) : null;
        Faction? foe = FoeFor(mission, friend, home.Tile);
        if (foe == null || mission.IsAlly && friend == null)
        {
            return null;
        }
        Faction beside = mission.foe == WarFoe.Town ? foe : friend ?? foe;
        Settlement? town = mission.nearSettlement ? Nearest(beside, home.Tile) is var (s, d) && d <= Settings.missionMaxTiles - 3f ? s : null : null;
        return TryFindTile(home.Tile, town, out PlanetTile tile) ? new WarMissionPlan { tile = tile, foe = foe, friend = friend } : null;
    }

    public static bool TryFindTile(PlanetTile home, Settlement? town, out PlanetTile tile)
    {
        bool InReach(PlanetTile t) => t.Layer != home.Layer || Find.WorldGrid.ApproxDistanceInTiles(home, t) <= Settings.missionMaxTiles;
        if (town != null && TileFinder.TryFindPassableTileWithTraversalDistance(town.Tile, 1, 4, out tile,
                t => InReach(t) && !Find.WorldObjects.AnyWorldObjectAt(t) && TileFinder.IsValidTileForNewSettlement(t)))
        {
            return true;
        }
        return TileFinder.TryFindNewSiteTile(out tile, home, Settings.missionTiles.min, Settings.missionTiles.max, validator: InReach);
    }

    // Whether a colony can still get to a site on this tile. Allows a little more than where sites are placed, so a small
    // move doesn't shift them. On another layer of the world the way isn't measured.
    public static bool InReach(PlanetTile tile)
    {
        List<PlanetTile> homes = Find.Maps.Where(m => m.IsPlayerHome).Select(m => m.Tile).ToList();
        return homes.Count == 0 || homes.Any(h => h.Layer != tile.Layer || Find.WorldGrid.ApproxDistanceInTiles(h, tile) <= Settings.missionMaxTiles + 5f);
    }

    // As the crow flies from the closest home map; null when there is none on the same layer of the world.
    public static int? TilesFromHome(PlanetTile tile)
    {
        List<PlanetTile> homes = Find.Maps.Where(m => m.IsPlayerHome && m.Tile.Layer == tile.Layer).Select(m => m.Tile).ToList();
        return homes.Count == 0 ? null : (int)Math.Round(homes.Min(h => Find.WorldGrid.ApproxDistanceInTiles(h, tile)));
    }

    // From the colony, for a second site of the same mission.
    public static bool TryFindTile(out PlanetTile tile)
    {
        tile = PlanetTile.Invalid;
        return Home is Map home && TryFindTile(home.Tile, null, out tile);
    }

    public static float Points(WarMissionDef mission) => (float)WarMissionRules.Points(StorytellerUtility.DefaultSiteThreatPointsNow(),
        GameComponent_War.Instance.Chapter, Settings.missionStrength, GameComponent_War.Instance.Wrath, Settings.missionExtra, mission.strength);

    // ---- On the map ----

    // An enemy's or ally's walled camp, while the map is being made. Its middle, or an invalid cell when there was no room.
    public static IntVec3 Camp(Map map, Faction faction, int size)
    {
        GenStep_Outpost outpost = new()
        {
            size = size,
            settlementDontGeneratePawns = true,
            generateLoot = false,
            allowGeneratingFarms = false,
            allowGeneratingThronerooms = false,
            overrideFaction = faction
        };
        int before = MapGenerator.UsedRects.Count;
        outpost.Generate(map, default);
        return MapGenerator.UsedRects.Count > before ? MapGenerator.UsedRects[^1].CenterCell : IntVec3.Invalid;
    }

    // Where a site's things belong once the map is ready: the middle of its camp, or open ground near the middle of the map.
    public static IntVec3 Middle(Map map, IntVec3 camp, int campSize)
    {
        if (!camp.IsValid || !camp.InBounds(map))
        {
            bool Open(IntVec3 c) => c.Standable(map) && !c.Roofed(map) && map.reachability.CanReachMapEdge(c, TraverseParms.For(TraverseMode.NoPassClosedDoors));
            return RCellFinder.TryFindRandomCellNearTheCenterOfTheMapWith(Open, map, out IntVec3 found) ? found : map.Center;
        }
        // The middle of a camp can be inside a wall.
        return !camp.Standable(map) && CellFinder.StandableCellNear(camp, map, campSize / 2f) is { IsValid: true } near ? near : camp;
    }

    // A building or an item near the middle of a site, on ground people can reach, with nothing in its way.
    public static Thing Put(ThingDef def, Map map, IntVec3 center, Faction? faction, int campSize, bool outside)
    {
        bool Fits(IntVec3 c) => GenAdj.OccupiedRect(c, Rot4.North, def.size).ExpandedBy(def.category == ThingCategory.Building ? 1 : 0).Cells
            .All(x => x.InBounds(map) && x.Standable(map) && x.GetEdifice(map) == null && (!outside || !x.Roofed(map)) && x.GetAffordances(map).Contains(TerrainAffordanceDefOf.Light))
            && map.reachability.CanReachMapEdge(c, TraverseParms.For(TraverseMode.PassDoors));
        if (!CellFinder.TryFindRandomCellNear(center, map, outside ? campSize : 8, Fits, out IntVec3 cell) && !CellFinder.TryFindRandomCellNear(center, map, 40, Fits, out cell)
            && !CellFinderLoose.TryFindRandomNotEdgeCellWith(10, Fits, map, out cell))
        {
            // No room anywhere: make some.
            cell = center;
            foreach (Thing t in GenAdj.OccupiedRect(cell, Rot4.North, def.size).Cells.Where(c => c.InBounds(map)).SelectMany(c => c.GetThingList(map)).Where(t => t is Building or Plant).Distinct().ToList())
            {
                t.Destroy();
            }
        }
        Thing thing = ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
        if (faction != null && def.CanHaveFaction)
        {
            thing.SetFaction(faction);
        }
        return GenSpawn.Spawn(thing, cell, map);
    }

    // ---- People ----

    // Fighters worth these points, never fewer than one, however few the points.
    public static List<Pawn> Make(Faction faction, float points, PlanetTile tile)
    {
        PawnGroupMakerParms parms = new()
        {
            groupKind = PawnGroupKindDefOf.Combat,
            tile = tile,
            faction = faction,
            points = points,
            generateFightersOnly = true
        };
        parms.points = Math.Max(points, faction.def.MinPointsToGeneratePawnGroup(PawnGroupKindDefOf.Combat, parms) * 1.05f);
        return PawnGroupMakerUtility.GeneratePawns(parms, warnOnZeroResults: false).ToList();
    }

    // Puts them down around a cell, on ground that can be walked to from there.
    public static void Place(IEnumerable<Pawn> pawns, Map map, IntVec3 around, int radius = 9)
    {
        foreach (Pawn pawn in pawns)
        {
            GenSpawn.Spawn(pawn, NearBy(map, around, radius), map);
        }
    }

    public static IntVec3 NearBy(Map map, IntVec3 around, int radius) =>
        CellFinder.TryFindRandomCellNear(around, map, radius, c => c.Standable(map) && c.GetDoor(map) == null && map.reachability.CanReach(around, c, PathEndMode.OnCell, TraverseMode.PassDoors, Danger.Deadly), out IntVec3 cell)
            ? cell : CellFinder.StandableCellNear(around, map, radius * 2f) is { IsValid: true } near ? near : around;

    public static List<Pawn> Guards(Faction faction, float points, Map map, IntVec3 center)
    {
        List<Pawn> guards = Make(faction, points, map.Tile);
        Place(guards, map, center);
        LordMaker.MakeNewLord(faction, new LordJob_DefendBase(faction, center, GenDate.TicksPerDay / 2), map, guards);
        return guards;
    }

    // Enemies on foot from the edge of the map, after one thing or after everyone.
    public static List<Pawn> Wave(Faction faction, float points, Map map, Thing? target)
    {
        if (!RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, 0.5f, allowFogged: true))
        {
            entry = CellFinder.RandomEdgeCell(map);
        }
        List<Pawn> wave = Make(faction, points, map.Tile);
        Place(wave, map, entry, 8);
        LordJob job = target != null
            ? new LordJob_AssaultThings(faction, new List<Thing> { target })
            : new LordJob_AssaultColony(faction, canKidnap: false, canTimeoutOrFlee: false, canSteal: false);
        LordMaker.MakeNewLord(faction, job, map, wave);
        return wave;
    }

    // ---- Fighters lent to the colony ----

    // The game's own rules for quest helpers: they follow the player's orders and belong to their own people all along.
    // Those rules need a quest that is under way, and a name for the signal that isn't used in it yet. They must be on a
    // map already.
    public static void Lend(Quest quest, string name, Faction home, List<Pawn> pawns)
    {
        string start = $"Quest{quest.id}.{name}";
        QuestPart_ExtraFaction part = new()
        {
            extraFaction = new ExtraFaction(home, ExtraFactionType.HomeFaction),
            affectedPawns = pawns.ToList(),
            areHelpers = true,
            inSignalEnable = start
        };
        quest.AddPart(part);
        // The game lists these parts when a quest is added or loaded. This one comes later, and unlisted it does nothing.
        Find.QuestManager.ExtraFactionQuestParts.Add(part);
        Find.SignalManager.SendSignal(new Signal(start));
        foreach (Pawn pawn in pawns)
        {
            pawn.SetFaction(Faction.OfPlayer);
            pawn.apparel?.LockAll();
        }
    }

    // Takes back those who aren't on the ground any more: gone with a caravan, in a pod, carried. They keep nothing of the
    // colony's, and go to their own people from where they are.
    public static void TakeBack(IEnumerable<Pawn> pawns, Faction? home)
    {
        foreach (Pawn pawn in pawns.Where(p => p is { Dead: false, Destroyed: false, Spawned: false }).ToList())
        {
            if (pawn.GetCaravan() is Caravan caravan)
            {
                CaravanInventoryUtility.MoveAllInventoryToSomeoneElse(pawn, caravan.PawnsListForReading);
                caravan.RemovePawn(pawn);
            }
            else
            {
                pawn.holdingOwner?.Remove(pawn);
            }
            pawn.apparel?.UnlockAll();
            if (pawn.Faction == Faction.OfPlayer)
            {
                pawn.SetFaction(home ?? Faction.OfAncients);
            }
            if (!pawn.IsWorldPawn())
            {
                Find.WorldPawns.PassToWorld(pawn);
            }
        }
    }

    // The colony's own, who can fight or give orders: colonists, slaves and mechanoids.
    public static bool Ours(Pawn p) => !p.Dead && p.Faction == Faction.OfPlayer && (p.RaceProps.Humanlike || p.RaceProps.IsMechanoid);

    // They walk off the map, nobody's enemies. Those who can't walk stay where they lie.
    public static void SendOff(IEnumerable<Pawn> pawns)
    {
        foreach (IGrouping<Map, Pawn> group in pawns.Where(p => p is { Dead: false, Destroyed: false, Spawned: true }).ToList().GroupBy(p => p.Map))
        {
            List<Pawn> leaving = group.ToList();
            foreach (Pawn pawn in leaving)
            {
                pawn.GetLord()?.Notify_PawnLost(pawn, PawnLostCondition.ForcedToJoinOtherLord);
                pawn.guest?.SetGuestStatus(null);
                pawn.apparel?.UnlockAll();
                // Neutral ground: their own people may be at war with the colony, and would be shot on the way out.
                if (pawn.Faction != Faction.OfAncients)
                {
                    pawn.SetFaction(Faction.OfAncients);
                }
            }
            LordMaker.MakeNewLord(Faction.OfAncients, new LordJob_ExitMapBest(LocomotionUrgency.Jog, canDig: false, canDefendSelf: true), group.Key, leaving);
        }
    }

    public static bool Standing(Pawn? p) => p is { Dead: false, Downed: false, Destroyed: false, Spawned: true };
}
