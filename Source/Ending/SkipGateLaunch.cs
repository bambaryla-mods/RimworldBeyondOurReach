using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// One building of the ship as it stood at launch, kept so the ship can be drawn again when it arrives.
public class SkipGateShipPart : IExposable
{
    public ThingDef def = null!;
    public ThingDef? stuff;

    // From the computer core's position.
    public IntVec3 offset;
    public Rot4 rot;

    public void ExposeData()
    {
        Scribe_Defs.Look(ref def, "def");
        Scribe_Defs.Look(ref stuff, "stuff");
        Scribe_Values.Look(ref offset, "offset");
        Scribe_Values.Look(ref rot, "rot");
    }
}

public static class SkipGateLaunch
{
    // Sends the ship this core belongs to through the Skip Gate: its docked pods' contents leave the map, the ship is gone.
    // The caller has checked SkipGateShipUtility.LaunchFailReasons; the dev launch skips that, so the basics are checked again.
    public static void Launch(Building_ShipComputerCore core)
    {
        GameComponent_SkipGateMission mission = GameComponent_SkipGateMission.Instance;
        WorldObjectDef? flightDef = DefDatabase<WorldObjectDef>.GetNamedSilentFail("BOR_SkipGateFlight");
        if (!SkipGateSettings.Active || flightDef == null || !core.Spawned)
        {
            return;
        }
        if (mission.State != SkipGateState.None)
        {
            Messages.Message("BOR_SkipGate_MissionRunning".Translate(), core, MessageTypeDefOf.RejectInput, false);
            return;
        }
        Map map = core.Map;
        List<Building> parts = ShipUtility.ShipBuildingsAttachedTo(core).ToList();
        List<Building> pods = SkipGateShipUtility.DockedPods(core);
        if (pods.Count == 0)
        {
            Messages.Message("BOR_SkipGate_NoPods".Translate(), core, MessageTypeDefOf.RejectInput, false);
            return;
        }
        List<SkipGateShipPart> record = parts.Concat(pods)
            .Select(b => new SkipGateShipPart { def = b.def, stuff = b.Stuff, offset = b.Position - core.Position, rot = b.Rotation }).ToList();

        WorldObject_SkipGateFlight flight = (WorldObject_SkipGateFlight)WorldObjectMaker.MakeWorldObject(flightDef);
        flight.SetFaction(Faction.OfPlayer);
        flight.Tile = map.Tile;
        flight.destinationTile = map.Tile;
        flight.arrivalTick = Find.TickManager.TicksGame + Mathf.RoundToInt(SkipGateSettings.Def!.flightDays * GenDate.TicksPerDay);
        Find.WorldObjects.Add(flight);

        // As CompLaunchable.TryLaunch empties a transport pod. The pod must be empty before it is destroyed, or it drops its cargo.
        List<Pawn> crew = new();
        foreach (Building pod in pods)
        {
            CompTransporter transporter = pod.GetComp<CompTransporter>();
            transporter.TryRemoveLord(map);
            ActiveTransporterInfo info = new();
            info.innerContainer.TryAddRangeOrTransfer(transporter.GetDirectlyHeldThings(), canMergeWithExistingStacks: true, destroyLeftover: true);
            crew.AddRange(info.innerContainer.OfType<Pawn>());
            transporter.CleanUpLoadingVars(map);
            flight.AddTransporter(info, justLeftTheMap: true);
        }
        foreach (Building pod in pods)
        {
            pod.Destroy();
        }
        foreach (Building part in parts)
        {
            // A casket destroyed this way would take its occupant with it. The launch checks refuse an occupied casket; this
            // covers the dev launch.
            if (part is Building_CryptosleepCasket { HasAnyContents: true } casket)
            {
                casket.EjectContents();
            }
            if (!part.Destroyed)
            {
                part.Destroy();
            }
        }
        mission.Notify_Launched(flight, crew, record);
        Find.LetterStack.ReceiveLetter("BOR_SkipGate_Launched_Label".Translate(),
            "BOR_SkipGate_Launched_Text".Translate(crew.Select(p => p.LabelShortCap).ToCommaList(useAnd: true), flight.TicksLeft.ToStringTicksToPeriod()),
            LetterDefOf.NeutralEvent, new TargetInfo(core.Position, map));
    }
}
