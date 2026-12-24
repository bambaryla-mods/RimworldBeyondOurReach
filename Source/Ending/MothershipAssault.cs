using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace BeyondOurReach;

// Who defends the mothership: the garrison in the rooms, the turrets beside it and the mortars under the open roof.
public static class MothershipAssault
{
    private static float ThreatScale => Find.Storyteller?.difficulty?.threatScale ?? 1f;

    // What the whole garrison is worth, bosses included, at this game's difficulty.
    public static float GarrisonPoints => (SkipGateSettings.Def?.garrisonPoints ?? 0f) * ThreatScale;

    // What the close-range turrets are worth. The mortars come on top.
    public static float TurretPoints => (SkipGateSettings.Def?.turretPoints ?? 0f) * ThreatScale;

    // The rank and file: any fighting mechanoid the game would put in a cluster. The bosses are placed by name.
    public static bool KindAllowed(PawnKindDef kind) => kind.race?.race != null && kind.RaceProps.IsMechanoid && kind.isFighter
        && kind.allowInMechClusters && !kind.isBoss;

    // Mechanoids worth the given points, not yet placed anywhere. Cheap kinds are picked more often than dear ones, so
    // the points do not all go into a few centipedes.
    public static List<Pawn> MakeMechanoids(float points)
    {
        List<Pawn> made = new();
        Faction? faction = Faction.OfMechanoids;
        if (faction == null)
        {
            return made;
        }
        List<PawnKindDef> kinds = DefDatabase<PawnKindDef>.AllDefsListForReading.Where(k => KindAllowed(k) && k.combatPower > 0f).ToList();
        float left = points;
        while (kinds.Where(k => k.combatPower <= left).TryRandomElementByWeight(k => 1f / Mathf.Sqrt(k.combatPower), out PawnKindDef kind))
        {
            made.Add(PawnGenerator.GeneratePawn(kind, faction));
            left -= kind.combatPower;
        }
        return made;
    }

    // Wakes a new mechanoid or turret once it is at the mothership: one made after the mechanoid faction was switched off
    // comes out asleep, and there the faction's switch does not hold (see Patch_MothershipNeverDeactivated). The flag
    // cleared here is the mechanoid's own, which only Odyssey's cerebrex node sets, on one mechanoid at a time; a new one
    // never has it, so clearing it is only a precaution.
    public static void Activate(Thing thing)
    {
        CompMechanoid? comp = thing.TryGetComp<CompMechanoid>();
        if (comp == null)
        {
            return;
        }
        comp.deactivated = false;
        comp.WakeUp();
        (thing as Pawn)?.health.CheckForStateChange(null, null);
    }

    private static bool PlacePawn(Pawn pawn, Map map, LayoutRoom room)
    {
        if (!room.TryGetRandomCellInRoom(map, out IntVec3 cell, 1, 0, c => c.Standable(map)))
        {
            return false;
        }
        GenSpawn.Spawn(pawn, cell, map, Rot4.Random);
        Activate(pawn);
        return true;
    }

    // The garrison: a boss in each console's room, and the rest of the points in ordinary mechanoids spread over the
    // rooms, more of them in the larger ones. All of them hold their posts under one lord.
    public static List<Pawn> SpawnGarrison(Map map)
    {
        List<Pawn> garrison = new();
        SkipGateSettingsDef? settings = SkipGateSettings.Def;
        Faction? faction = Faction.OfMechanoids;
        if (settings == null || faction == null)
        {
            return garrison;
        }
        List<LayoutRoom> halls = SkipGateMothership.Rooms(map).Where(r => !SkipGateMothership.IsCorridor(r)).ToList();
        if (halls.Count == 0)
        {
            return garrison;
        }
        List<LayoutRoom> consoleRooms = SkipGateMothership.Consoles(map).Select(c => SkipGateMothership.RoomAt(map, c.Position))
            .OfType<LayoutRoom>().Distinct().ToList();
        float bossPower = 0f;
        for (int i = 0; i < settings.garrisonBosses.Count; i++)
        {
            PawnKindDef kind = settings.garrisonBosses[i];
            // One console each; with fewer consoles than bosses they double up, and with none they take any room.
            LayoutRoom room = consoleRooms.Count > 0 ? consoleRooms[i % consoleRooms.Count] : halls.RandomElement();
            Pawn boss = PawnGenerator.GeneratePawn(kind, faction);
            if (PlacePawn(boss, map, room) || PlacePawn(boss, map, halls.RandomElement()))
            {
                garrison.Add(boss);
                bossPower += kind.combatPower;
            }
            else
            {
                boss.Destroy();
            }
        }
        foreach (Pawn mech in MakeMechanoids(GarrisonPoints - bossPower))
        {
            bool placed = false;
            for (int attempt = 0; attempt < 8 && !placed; attempt++)
            {
                placed = PlacePawn(mech, map, halls.RandomElementByWeight(r => r.Area));
            }
            if (placed)
            {
                garrison.Add(mech);
            }
            else
            {
                mech.Destroy();
            }
        }
        if (garrison.Count > 0)
        {
            Lord lord = LordMaker.MakeNewLord(faction, new LordJob_MothershipGarrison(false), map, garrison);
            // What comes out of these joins the lord that owns them: it holds a post, attacks in the frenzy and counts
            // when it dies, like the rest of the garrison.
            foreach (Building sleeper in ClusterBuildings(map).Where(HoldsMechanoids).OfType<Building>())
            {
                lord.AddBuilding(sleeper);
            }
        }
        return garrison;
    }

    private static Thing? PlaceBuilding(ThingDef def, Map map, LayoutRoom room, Faction faction, Func<IntVec3, bool>? validator = null,
        bool mayHugWall = false)
    {
        // One clear cell all round: the turret touches no wall or door and blocks no way through the room. A small room
        // with a console in its middle has no such spot; there the turret may stand against a wall, as long as it keeps
        // a cell away from doors, the console and other turrets, so the console can still be walked up to.
        bool Apart(IntVec3 c) => !CellRect.CenteredOn(c, 1).Cells.Any(n => n.InBounds(map)
            && (n.GetDoor(map) != null || n.GetThingList(map).Any(x => x is Building_Turret || x.TryGetComp<CompHackable>() != null)));
        if (!room.TryGetRandomCellInRoom(def, map, out IntVec3 cell, Rot4.North, 1, 1, validator)
            && !(mayHugWall && room.TryGetRandomCellInRoom(def, map, out cell, Rot4.North, 1, 0, Apart)))
        {
            return null;
        }
        Thing turret = ThingMaker.MakeThing(def);
        turret.SetFaction(faction);
        if (turret.TryGetComp<CompPawnSpawnOnWakeup>() != null)
        {
            // A capsule or a beacon is made awake and would let its mechanoids out at the landing.
            turret.TryGetComp<CompCanBeDormant>()?.ToSleep();
            return GenSpawn.Spawn(turret, cell, map, Rot4.North);
        }
        GenSpawn.Spawn(turret, cell, map, Rot4.North);
        Activate(turret);
        return turret;
    }

    // How far apart the turrets outside stand.
    private const float OuterTurretSpacing = 12f;

    // A turret outside: in the open two or three cells from the hull, with a clear cell all round it, away from the
    // doorways and from the other turrets outside. Null when no such place is left.
    private static Thing? PlaceOutside(ThingDef def, Map map, HashSet<IntVec3> hull, List<Thing> others, Faction faction)
    {
        IntVec3 landing = new(map.Size.x / 2, 0, 2);
        bool Fits(IntVec3 c)
        {
            CellRect rect = GenAdj.OccupiedRect(c, Rot4.North, def.size);
            CellRect around = rect.ExpandedBy(1);
            if (!around.InBounds(map) || others.Any(o => o.Position.InHorDistOf(c, OuterTurretSpacing)))
            {
                return false;
            }
            if (around.Cells.Any(x => hull.Contains(x) || x.GetEdifice(map) != null || !x.Standable(map) || x.Roofed(map)))
            {
                return false;
            }
            if (!rect.ExpandedBy(3).Cells.Any(hull.Contains) || rect.ExpandedBy(4).Cells.Any(x => x.InBounds(map) && x.GetDoor(map) != null))
            {
                return false;
            }
            // Not in a yard closed in by the complex, where it could shoot at nothing.
            return map.reachability.CanReach(landing, c, PathEndMode.OnCell, TraverseParms.For(TraverseMode.NoPassClosedDoors));
        }
        foreach (IntVec3 c in SkipGateMothership.ComplexRect(map).ExpandedBy(5).ClipInsideMap(map).Cells.InRandomOrder())
        {
            if (!hull.Contains(c) && Fits(c))
            {
                Thing turret = ThingMaker.MakeThing(def);
                turret.SetFaction(faction);
                GenSpawn.Spawn(turret, c, map, Rot4.North);
                Activate(turret);
                return turret;
            }
        }
        return null;
    }

    // The fixed defences. The mortars go in first, one in each quarter of the complex under a hole in the roof, and stay
    // silent for a while after the landing. Then charge and inferno turrets are bought with the turret points: a share
    // of them outside against the hull, then one for each console's room, the rest in any room.
    public static List<Thing> SpawnTurrets(Map map)
    {
        List<Thing> placed = new();
        SkipGateSettingsDef? settings = SkipGateSettings.Def;
        Faction? faction = Faction.OfMechanoids;
        if (settings == null || faction == null)
        {
            return placed;
        }
        List<LayoutRoom> halls = SkipGateMothership.Rooms(map).Where(r => !SkipGateMothership.IsCorridor(r)).ToList();
        List<LayoutRoom> consoleRooms = SkipGateMothership.Consoles(map).Select(c => SkipGateMothership.RoomAt(map, c.Position))
            .OfType<LayoutRoom>().Distinct().ToList();
        List<LayoutRoom> mortarRooms = new();
        CellRect complex = SkipGateMothership.ComplexRect(map);
        IntVec3 middle = complex.CenterCell;
        if (settings.mortarDef != null)
        {
            for (int i = 0; i < settings.mortarCount; i++)
            {
                bool east = i % 2 == 1;
                bool north = i / 2 % 2 == 1;
                IntVec3 quarter = new(complex.minX + complex.Width * (east ? 3 : 1) / 4, 0, complex.minZ + complex.Height * (north ? 3 : 1) / 4);
                // The whole footprint and the cells around it stay inside the quarter.
                bool InQuarter(IntVec3 c) => c.x > middle.x == east && c.z > middle.z == north;
                foreach (LayoutRoom room in halls.Where(r => !consoleRooms.Contains(r) && !mortarRooms.Contains(r))
                    .OrderBy(r => r.Boundary.CenterCell.DistanceToSquared(quarter)).Take(12))
                {
                    Thing? mortar = PlaceBuilding(settings.mortarDef, map, room, faction, InQuarter);
                    if (mortar == null)
                    {
                        continue;
                    }
                    foreach (IntVec3 c in mortar.OccupiedRect().ExpandedBy(1))
                    {
                        map.roofGrid.SetRoof(c, null);
                    }
                    CompInitiatable? fuse = mortar.TryGetComp<CompInitiatable>();
                    if (fuse != null)
                    {
                        fuse.initiationDelayTicksOverride = Mathf.RoundToInt(settings.mortarDelayHours * GenDate.TicksPerHour);
                    }
                    // The game's mortar also waits two minutes once it is live; the delay above is the only wait here.
                    if (mortar is Building_TurretGun gun)
                    {
                        gun.burstCooldownTicksLeft = 0;
                    }
                    mortarRooms.Add(room);
                    placed.Add(mortar);
                    break;
                }
            }
        }
        List<ThingDef> defs = settings.turretDefs.Where(d => d.building != null && d.building.combatPower > 0f).ToList();
        Dictionary<LayoutRoom, int> perRoom = new();
        Queue<LayoutRoom> first = new(consoleRooms);
        float left = TurretPoints;
        int next = Rand.Range(0, 100);
        float outerLeft = TurretPoints * settings.outerTurretShare;
        HashSet<IntVec3> hull = SkipGateMothership.Hull(map);
        List<Thing> outer = new();
        while (defs.Any(d => d.building.combatPower <= outerLeft))
        {
            ThingDef def = defs[next % defs.Count];
            if (def.building.combatPower > outerLeft)
            {
                def = defs.First(d => d.building.combatPower <= outerLeft);
            }
            Thing? turret = PlaceOutside(def, map, hull, outer, faction);
            if (turret == null)
            {
                break;
            }
            outerLeft -= def.building.combatPower;
            left -= def.building.combatPower;
            next++;
            outer.Add(turret);
            placed.Add(turret);
        }
        int failures = 0;
        while (failures < 30 && defs.Any(d => d.building.combatPower <= left))
        {
            // The kinds take turns, as long as the next one can still be paid for.
            ThingDef def = defs[next % defs.Count];
            if (def.building.combatPower > left)
            {
                def = defs.First(d => d.building.combatPower <= left);
            }
            bool consoleRoom = first.Count > 0;
            LayoutRoom? room = consoleRoom ? first.Dequeue()
                : halls.Where(r => !mortarRooms.Contains(r) && perRoom.TryGetValue(r, 0) < 2).RandomElementWithFallback();
            if (room == null)
            {
                break;
            }
            Thing? turret = PlaceBuilding(def, map, room, faction, null, consoleRoom);
            if (turret == null)
            {
                failures++;
                continue;
            }
            perRoom[room] = perRoom.TryGetValue(room, 0) + 1;
            left -= def.building.combatPower;
            next++;
            placed.Add(turret);
        }
        return placed;
    }

    // Those that make or call mechanoids once they wake.
    public static bool HoldsMechanoids(Thing thing) => thing.TryGetComp<CompPawnSpawnOnWakeup>() != null || thing.TryGetComp<CompSpawnerPawn>() != null;

    // A capsule or a beacon that nobody has set off yet.
    public static bool Asleep(Thing thing) => thing.TryGetComp<CompCanBeDormant>()?.Awake == false;

    // How many of a cluster building there should be at this game's difficulty.
    public static int ClusterCount(ClusterBuildingEntry entry) => entry.def?.building is { combatPower: > 0f }
        ? Mathf.RoundToInt(entry.count * ThreatScale) : entry.count;

    // The buildings of the game's mech clusters, one after another into whichever rooms hold the fewest of them so far.
    // The consoles' rooms are left alone: they have a boss, a turret and the reinforcements to come. Called before the
    // garrison, which takes in the ones with mechanoids inside.
    public static List<Thing> SpawnClusterBuildings(Map map)
    {
        List<Thing> placed = new();
        SkipGateSettingsDef? settings = SkipGateSettings.Def;
        Faction? faction = Faction.OfMechanoids;
        if (settings == null || faction == null)
        {
            return placed;
        }
        HashSet<LayoutRoom> consoleRooms = SkipGateMothership.Consoles(map).Select(c => SkipGateMothership.RoomAt(map, c.Position))
            .OfType<LayoutRoom>().ToHashSet();
        Dictionary<LayoutRoom, int> perRoom = SkipGateMothership.Rooms(map)
            .Where(r => !SkipGateMothership.IsCorridor(r) && !consoleRooms.Contains(r)).ToDictionary(r => r, _ => 0);
        foreach (ClusterBuildingEntry entry in settings.clusterBuildings)
        {
            for (int i = entry.def == null ? 0 : ClusterCount(entry); i > 0; i--)
            {
                foreach (LayoutRoom room in perRoom.Keys.InRandomOrder().OrderBy(r => perRoom[r]).ToList())
                {
                    if (PlaceBuilding(entry.def!, map, room, faction) is not { } thing)
                    {
                        continue;
                    }
                    perRoom[room]++;
                    placed.Add(thing);
                    // A birther takes a day over each mechanoid. It is awake, like the turrets, and was already at work
                    // before the team came.
                    thing.TryGetComp<CompSpawnerPawn>()?.CalculateNextPawnSpawnTick(Rand.Range(0.1f, 1f) * GenDate.TicksPerDay);
                    if (settings.clusterAlarmDef != null && Asleep(thing)
                        && PlaceBuilding(settings.clusterAlarmDef, map, room, faction) is { } alarm)
                    {
                        placed.Add(alarm);
                    }
                    break;
                }
            }
        }
        return placed;
    }

    // Reinforcements for a hacked console: a share of the garrison's points in ordinary mechanoids, coming down in pods
    // through the roof beside it and attacking as soon as they are out.
    public static List<Pawn> DropReinforcements(Map map, Thing console, float share)
    {
        Faction? faction = Faction.OfMechanoids;
        if (faction == null || share <= 0f)
        {
            return new List<Pawn>();
        }
        List<Pawn> pawns = MakeMechanoids(GarrisonPoints * share);
        if (pawns.Count == 0)
        {
            return pawns;
        }
        foreach (Pawn pawn in pawns)
        {
            if (!DropCellFinder.TryFindDropSpotNear(console.Position, map, out IntVec3 cell, true, true))
            {
                cell = CellFinderLoose.RandomCellWith(c => c.Standable(map) && !(c.GetRoof(map)?.isThickRoof ?? false), map);
            }
            // The mothership opens its roof for the pod. Punched through, the roof would come down on the garrison, the
            // turrets and the hacker beside the console, and a mechanoid killed that way would shorten the countdown.
            map.roofGrid.SetRoof(cell, null);
            ActiveTransporterInfo info = new() { openDelay = 110, leaveSlag = false };
            info.innerContainer.TryAdd(pawn);
            DropPodUtility.MakeDropPodAt(cell, map, info, faction);
            // In its pod the mechanoid is already at the mothership, where nothing is switched off.
            Activate(pawn);
        }
        LordMaker.MakeNewLord(faction, new LordJob_MothershipGarrison(true), map, pawns);
        return pawns;
    }

    // The frenzy: the garrison leaves its posts, and any mechanoid of theirs with no orders is given the same ones.
    // Safe to call again; mechanoids already attacking are left as they are.
    public static void Frenzy(Map map)
    {
        Faction? faction = Faction.OfMechanoids;
        if (faction == null)
        {
            return;
        }
        foreach (Lord lord in map.lordManager.lords.ToList())
        {
            if (lord.LordJob is LordJob_MothershipGarrison)
            {
                lord.ReceiveMemo(LordJob_MothershipGarrison.FrenzyMemo);
            }
        }
        List<Pawn> loose = map.mapPawns.AllPawnsSpawned.Where(p => p.RaceProps.IsMechanoid && p.Faction == faction && !p.Dead && !p.Downed
            && p.GetLord() == null).ToList();
        if (loose.Count > 0)
        {
            LordMaker.MakeNewLord(faction, new LordJob_MothershipGarrison(true), map, loose);
        }
    }

    // A mechanoid that is back with no orders (an apocriton brought it back to life) goes back to what the others are
    // doing: holding a post where it stands, or attacking once the frenzy has begun or the mothership is coming apart.
    public static void Rejoin(Pawn mech)
    {
        Map? map = mech.Map;
        if (map == null || mech.Faction == null || mech.GetLord() != null)
        {
            return;
        }
        bool attack = GameComponent_SkipGateMission.Instance.State is SkipGateState.Frenzy or SkipGateState.Shutdown;
        Lord? lord = map.lordManager.lords.FirstOrDefault(l => l.LordJob is LordJob_MothershipGarrison && l.faction == mech.Faction
            && l.CurLordToil is LordToil_HoldPosts != attack);
        if (lord != null)
        {
            lord.AddPawn(mech);
        }
        else
        {
            LordMaker.MakeNewLord(mech.Faction, new LordJob_MothershipGarrison(attack), map, Gen.YieldSingle(mech));
        }
    }

    private static List<Thing> Standing(Map map, IEnumerable<ThingDef?> defs) => defs.OfType<ThingDef>().Distinct()
        .SelectMany(d => map.listerThings.ThingsOfDef(d)).Where(t => t.Faction != null && t.Faction == Faction.OfMechanoids).ToList();

    // The mechanoids' close-range turrets still standing.
    public static List<Thing> Turrets(Map map) => SkipGateSettings.Def is { } s ? Standing(map, s.turretDefs) : new List<Thing>();

    // The mech cluster buildings still standing, alarms included.
    public static List<Thing> ClusterBuildings(Map map) => SkipGateSettings.Def is { } s
        ? Standing(map, s.clusterBuildings.Select(e => e.def).Append(s.clusterAlarmDef)) : new List<Thing>();

    public static List<Thing> Mortars(Map map) => SkipGateSettings.Def is { } s ? Standing(map, new[] { s.mortarDef }) : new List<Thing>();
}

// The mothership's mechanoids. They hold their posts until the mission calls the frenzy, then attack and never fall
// back. Reinforcements start out attacking.
public class LordJob_MothershipGarrison : LordJob
{
    public const string FrenzyMemo = "BOR_Frenzy";

    private bool assaultNow;

    public LordJob_MothershipGarrison()
    {
    }

    public LordJob_MothershipGarrison(bool assaultNow)
    {
        this.assaultNow = assaultNow;
    }

    // Mechanoids at the mothership never retreat.
    public override bool AddFleeToil => false;

    // One that goes down without dying (switched off by a cerebrex node, say) stays in the garrison, so that its death
    // later still counts.
    public override bool ShouldRemovePawn(Pawn p, PawnLostCondition reason) => reason != PawnLostCondition.Incapped;

    public override StateGraph CreateGraph()
    {
        StateGraph graph = new();
        LordToil_AssaultColony assault = new();
        if (assaultNow)
        {
            graph.AddToil(assault);
            return graph;
        }
        LordToil_HoldPosts hold = new();
        graph.AddToil(hold);
        graph.AddToil(assault);
        Transition frenzy = new(hold, assault);
        frenzy.AddTrigger(new Trigger_Memo(FrenzyMemo));
        graph.AddTransition(frenzy);
        return graph;
    }

    // One that a cluster building has just made comes out asleep if the mechanoid faction was switched off before.
    public override void Notify_PawnAdded(Pawn p)
    {
        base.Notify_PawnAdded(p);
        MothershipAssault.Activate(p);
    }

    public override void Notify_PawnLost(Pawn p, PawnLostCondition condition)
    {
        if (condition == PawnLostCondition.Killed)
        {
            GameComponent_SkipGateMission.Instance?.Notify_MechanoidDied(p);
        }
    }

    public override void ExposeData()
    {
        Scribe_Values.Look(ref assaultNow, "borAssaultNow");
    }
}

// Every mechanoid defends the spot it was standing on when the toil began, and keeps that spot for as long as it lasts.
public class LordToil_HoldPosts : LordToil
{
    // Short enough that an idle mechanoid stays in its own room.
    private const float WanderRadius = 5f;

    public override void UpdateAllDuties()
    {
        float radius = SkipGateSettings.Def?.garrisonPostRadius ?? 9f;
        foreach (Pawn pawn in lord.ownedPawns)
        {
            // One a drop beacon has called is still in its pod: its post is where the pod comes down.
            if (pawn.mindState == null || !pawn.SpawnedOrAnyParentSpawned || pawn.mindState.duty?.def == DutyDefOf.Defend)
            {
                continue;
            }
            pawn.mindState.duty = new PawnDuty(DutyDefOf.Defend, pawn.PositionHeld)
            {
                focusSecond = pawn.PositionHeld,
                radius = radius,
                wanderRadius = Mathf.Min(radius, WanderRadius),
            };
        }
    }
}

// The time left before the mechanoids all attack, on screen for as long as the team is at the mothership. A click on it
// shows the mothership.
public class Alert_SkipGateCountdown : Alert
{
    public Alert_SkipGateCountdown()
    {
        defaultPriority = AlertPriority.Critical;
    }

    private static GameComponent_SkipGateMission? Mission => Current.Game?.GetComponent<GameComponent_SkipGateMission>();

    private static bool InFrenzy => Mission?.State == SkipGateState.Frenzy;

    public override AlertReport GetReport() =>
        SkipGateSettings.Def != null && (Mission?.State == SkipGateState.Countdown || InFrenzy) && Mission?.MothershipMap is { } map
            ? AlertReport.CulpritIs(new GlobalTargetInfo(map.Center, map))
            : AlertReport.Inactive;

    public override string GetLabel() => InFrenzy ? "BOR_SkipGate_Alert_Frenzy".Translate()
        : "BOR_SkipGate_Alert_Countdown".Translate((Mission?.CountdownTicksLeft ?? 0).ToStringTicksToPeriod());

    public override TaggedString GetExplanation()
    {
        SkipGateSettingsDef? settings = SkipGateSettings.Def;
        if (settings == null || Mission == null)
        {
            return "";
        }
        if (InFrenzy)
        {
            return "BOR_SkipGate_Alert_Frenzy_Desc".Translate(Mission.ConsolesHacked, settings.consoleCount);
        }
        return "BOR_SkipGate_Alert_Countdown_Desc".Translate(Mission.ConsolesHacked, settings.consoleCount,
            Mathf.RoundToInt(settings.hoursPerKill * GenDate.TicksPerHour).ToStringTicksToPeriod());
    }
}

// Odyssey's cerebrex core switches every mechanoid of the faction off for good. The mothership is where they are still
// running: there the faction's switch does not hold. One switched off on its own, by a cerebrex node, stays off.
// Patched via the assembly-wide PatchAll in SettingsWindowPatch.
[HarmonyPatch(typeof(CompMechanoid), nameof(CompMechanoid.Deactivated), MethodType.Getter)]
public static class Patch_MothershipNeverDeactivated
{
    public static void Postfix(CompMechanoid __instance, ref bool __result)
    {
        if (__result && !__instance.deactivated && SkipGateSettings.Def != null && SkipGateMothership.IsMothership(__instance.parent.MapHeld))
        {
            __result = false;
        }
    }
}

// With the mechanoid faction switched off, every new mechanoid counts as downed, and the generator refuses the ones that
// capsules, birthers and beacons ask for, with an error each tick. During a mission it lets them through; they wake up
// as they join the garrison.
[HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), typeof(PawnGenerationRequest))]
public static class Patch_MothershipMakesMechanoids
{
    public static void Prefix(ref PawnGenerationRequest request)
    {
        if (request.Faction is { deactivated: true } faction && faction == Faction.OfMechanoids && SkipGateSettings.Def != null
            && GameComponent_SkipGateMission.Instance?.MothershipMap != null)
        {
            request.AllowDowned = true;
        }
    }
}

// The game gives a hostile pawn brought back to life a raid of its own. A mechanoid brought back at the mothership goes
// back to the garrison instead: it holds a post or attacks as the others do, and its death counts like theirs.
[HarmonyPatch(typeof(ResurrectionUtility), nameof(ResurrectionUtility.TryResurrect))]
public static class Patch_MothershipResurrection
{
    public static void Prefix(Pawn pawn, ref ResurrectionParams parms, out bool __state)
    {
        __state = SkipGateSettings.Def != null && pawn != null && pawn.RaceProps.IsMechanoid && pawn.Faction != null
            && pawn.Faction == Faction.OfMechanoids && SkipGateMothership.IsMothership(pawn.MapHeld);
        if (__state)
        {
            // As the game treats no options at all, but for the raid.
            parms ??= new ResurrectionParams { removeDiedThoughts = false };
            parms.noLord = true;
        }
    }

    public static void Postfix(Pawn pawn, bool __result, bool __state)
    {
        if (__state && __result)
        {
            MothershipAssault.Rejoin(pawn);
        }
    }
}
