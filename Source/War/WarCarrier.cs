using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace BeyondOurReach;

// On a ship that brings fighters: what is seen of it on the way down and on the way up.
public class DefModExtension_WarCarrier : DefModExtension
{
    public ThingDef? incoming;
    public ThingDef? leaving;

    public override IEnumerable<string> ConfigErrors()
    {
        foreach (string error in base.ConfigErrors())
        {
            yield return error;
        }
        if (incoming == null || leaving == null)
        {
            yield return "a carrier needs incoming and leaving";
        }
    }
}

// A ship of the last battle: lands, lets everyone out, and is gone.
public class Building_WarCarrier : Building
{
    private const int UnloadTicks = 60;
    private const int UnloadRadius = 7;

    private List<Pawn> passengers = new();
    // Whose they are when they come to fight for the colony; null when they come against it.
    private Faction? lentBy;
    private int wait = UnloadTicks;
    private bool departed;

    // Where a ship could set down near a cell and its people walk on from.
    public static bool TryFindSpot(ThingDef ship, Map map, IntVec3 near, int radius, out IntVec3 spot) =>
        CellFinder.TryFindRandomCellNear(near, map, radius, c => SignalUtility.ShuttleFits(c, map, ship.size)
            && map.reachability.CanReach(GenAdj.OccupiedRect(c, Rot4.North, ship.size).ExpandedBy(1).EdgeCells.First(), near,
                PathEndMode.Touch, TraverseMode.PassDoors, Danger.Deadly), out spot);

    public static void Send(ThingDef ship, List<Pawn> pawns, Faction? lentBy, IntVec3 cell, Map map)
    {
        Building_WarCarrier carrier = (Building_WarCarrier)ThingMaker.MakeThing(ship);
        carrier.passengers = pawns;
        carrier.lentBy = lentBy;
        SkyfallerMaker.SpawnSkyfaller(ship.GetModExtension<DefModExtension_WarCarrier>().incoming, carrier, cell, map);
    }

    public override AcceptanceReport DeconstructibleBy(Faction faction) => false;

    public override AcceptanceReport ClaimableBy(Faction by) => false;

    protected override void Tick()
    {
        base.Tick();
        if (departed || !Spawned || --wait > 0)
        {
            return;
        }
        // The battle ended while it was on its way: nobody gets out.
        if (GameComponent_War.Instance.Finale is { Fighting: true } finale)
        {
            Unload(finale);
        }
        Depart();
    }

    private void Unload(WarFinale finale)
    {
        List<Pawn> landed = passengers;
        passengers = new List<Pawn>();
        CellRect hull = this.OccupiedRect();
        foreach (Pawn pawn in landed)
        {
            IntVec3 cell = CellFinder.TryFindRandomCellNear(Position, Map, UnloadRadius, c => c.Standable(Map) && !hull.Contains(c), out IntVec3 found)
                ? found : hull.ExpandedBy(1).EdgeCells.FirstOrFallback(c => c.InBounds(Map) && c.Standable(Map), Position);
            GenSpawn.Spawn(pawn, cell, Map);
        }
        if (lentBy != null)
        {
            finale.Join(lentBy, landed);
        }
        else if (landed.Count > 0)
        {
            LordMaker.MakeNewLord(landed[0].Faction, new LordJob_AssaultColony(landed[0].Faction, canKidnap: false, canTimeoutOrFlee: false, canSteal: false), Map, landed);
            finale.Landed(landed);
        }
    }

    private void Depart()
    {
        departed = true;
        Map map = Map;
        IntVec3 pos = Position;
        ThingDef leaving = def.GetModExtension<DefModExtension_WarCarrier>().leaving!;
        foreach (Pawn pawn in passengers)
        {
            Find.WorldPawns.PassToWorld(pawn, RimWorld.Planet.PawnDiscardDecideMode.Discard);
        }
        passengers.Clear();
        Destroy(DestroyMode.Vanish);
        SkyfallerMaker.SpawnSkyfaller(leaving, pos, map);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref passengers, "passengers", LookMode.Deep);
        Scribe_References.Look(ref lentBy, "lentBy");
        Scribe_Values.Look(ref wait, "wait", UnloadTicks);
        Scribe_Values.Look(ref departed, "departed");
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            passengers ??= new List<Pawn>();
            passengers.RemoveAll(p => p == null);
        }
    }
}
