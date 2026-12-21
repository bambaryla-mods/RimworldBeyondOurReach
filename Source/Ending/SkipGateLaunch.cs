using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.Sound;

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
        IntVec3 origin = core.Position;
        List<Building> parts = ShipUtility.ShipBuildingsAttachedTo(core).ToList();
        List<Building> pods = SkipGateShipUtility.DockedPods(core);
        if (pods.Count == 0)
        {
            Messages.Message("BOR_SkipGate_NoPods".Translate(), core, MessageTypeDefOf.RejectInput, false);
            return;
        }
        List<SkipGateShipPart> record = parts.Concat(pods)
            .Select(b => new SkipGateShipPart { def = b.def, stuff = b.Stuff, offset = b.Position - origin, rot = b.Rotation }).ToList();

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

        // The ship is shown leaving; when it is gone the mission announces the flight. The crossing is timed from now.
        ThingDef? leavingDef = DefDatabase<ThingDef>.GetNamedSilentFail("BOR_SkipGateShipLeaving");
        if (leavingDef == null)
        {
            mission.Notify_LaunchSequenceDone();
            return;
        }
        SkipGateShipLeaving leaving = (SkipGateShipLeaving)ThingMaker.MakeThing(leavingDef);
        leaving.parts = record.ToList();
        GenSpawn.Spawn(leaving, origin, map);
    }
}

// Materials must be made on the main thread, after loading.
[StaticConstructorOnStartup]
public static class SkipGateLaunchTex
{
    // The vanilla shadow of a falling ship chunk.
    public static readonly Material Shadow = MaterialPool.MatFrom("Things/Skyfaller/SkyfallerShadowRectangle", ShaderDatabase.Transparent);

    public static readonly MaterialPropertyBlock ShadowBlock = new();

    // The vanilla fire glow, for the engines' flames.
    public static readonly Material Flame = MaterialPool.MatFrom("Things/Mote/FireGlow", ShaderDatabase.MoteGlow);
}

// The launch as the player sees it: the ship, drawn from the parts it was built of, lifts off the way its engines push it,
// the Skip Gate opens ahead of it as a skip, the hole and bent air of the skip psycast at the size of a ship, and the ship
// shrinks into the hole. The real ship is already gone and its crew already in flight;
// this only shows it, then tells the mission the flight may be announced.
public class SkipGateShipLeaving : Thing
{
    public List<SkipGateShipPart> parts = new();
    public int ticksDone;

    private static FleckDef? riseFleck;
    private static FleckDef? burstFleck;

    private Vector3? center;
    private Vector2 footprint;
    private Rot4? heading;

    private static int RiseTicks => SkipGateSettings.Def?.launchRiseTicks ?? 420;

    private static int JumpTicks => SkipGateSettings.Def?.launchJumpTicks ?? 60;

    private static float RiseHeight => SkipGateSettings.Def?.launchRiseHeight ?? 14f;

    public static int TotalTicks => RiseTicks + JumpTicks;

    // How long before the jump the gate starts to open, so that it stands open when the ship reaches it.
    public const int GateOpenTicks = 18;

    // The gate's size for each cell of the ship's length. The skip's hole is 3.4 cells across at size 1, so this makes it
    // a quarter wider than the ship is long.
    private const float GateSize = 0.37f;

    private float RiseProgress => Mathf.Clamp01((float)ticksDone / RiseTicks);

    private float JumpProgress => Mathf.Clamp01((float)(ticksDone - RiseTicks) / JumpTicks);

    // Slow off the ground, faster as it goes.
    private float Height => RiseHeight * RiseProgress * RiseProgress;

    private float Scale => 1f - JumpProgress;

    // The way the ship leaves: the way its engines push it.
    private Rot4 Heading => heading ??= SkipGateShipDrawer.Heading(parts);

    // How far the ship has moved from where it stood.
    public Vector3 Lift => Heading.FacingCell.ToVector3() * Height;

    // Where the gate opens: where the climb ends.
    private Vector3 Gate => Center + Heading.FacingCell.ToVector3() * RiseHeight;

    // The middle of the ship as it stood on the ground.
    private Vector3 Center
    {
        get
        {
            if (center == null)
            {
                center = new Vector3(Position.x, 0f, Position.z) + SkipGateShipDrawer.CenterOffset(parts);
                footprint = SkipGateShipDrawer.Footprint(parts);
            }
            return center.Value;
        }
    }

    // Where a part is drawn now: its place in the ship, pulled towards the middle as the ship shrinks, carried by the climb.
    private Vector3 DrawnPos(SkipGateShipPart part) => SkipGateShipDrawer.PartPos(parts, part, Center + Lift, Scale);

    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
        base.SpawnSetup(map, respawningAfterLoad);
        if (!respawningAfterLoad)
        {
            SoundDefOf.ShipTakeoff.PlayOneShotOnCamera(map);
            // Look at the middle of the climb, so both the ground it leaves and the gate it enters are in view.
            IntVec3 cell = ((Center + Gate) / 2f).ToIntVec3();
            CameraJumper.TryJump(new GlobalTargetInfo(cell.InBounds(map) ? cell : Position, map));
            Find.TickManager.slower.SignalForceNormalSpeed();
        }
    }

    protected override void Tick()
    {
        base.Tick();
        // Effects are for whoever is watching; the sequence itself runs to its end either way.
        if (Map == Find.CurrentMap && !WorldRendererUtility.WorldRendered)
        {
            if (ticksDone < RiseTicks)
            {
                RiseEffects();
            }
            if (ticksDone == Mathf.Max(0, RiseTicks - GateOpenTicks))
            {
                OpenGate();
            }
            if (ticksDone == RiseTicks)
            {
                Vector3 gate = Gate;
                burstFleck ??= DefDatabase<FleckDef>.GetNamedSilentFail("BOR_HarbingerWarpBurst");
                if (burstFleck != null && gate.ShouldSpawnMotesAt(Map))
                {
                    FleckMaker.Static(gate, Map, burstFleck, Mathf.Max(footprint.x, footprint.y) / 6f);
                }
            }
        }
        ticksDone++;
        if (ticksDone >= TotalTicks)
        {
            Destroy();
            GameComponent_SkipGateMission.Instance.Notify_LaunchSequenceDone();
        }
    }

    // The gate: the game's skip, as large as the ship, with the skip's flash and sound.
    private void OpenGate()
    {
        Vector3 gate = Gate;
        if (!gate.ShouldSpawnMotesAt(Map))
        {
            return;
        }
        float size = Mathf.Max(footprint.x, footprint.y) * GateSize;
        foreach (string name in new[] { "PsycastSkipFlashEntry", "BOR_SkipGateRing", "BOR_SkipGateInner" })
        {
            FleckDef? fleck = DefDatabase<FleckDef>.GetNamedSilentFail(name);
            if (fleck != null)
            {
                FleckMaker.Static(gate, Map, fleck, size);
            }
        }
        DefDatabase<SoundDef>.GetNamedSilentFail("Psycast_Skip_Entry")?.PlayOneShot(new TargetInfo(gate.ToIntVec3(), Map));
    }

    private void RiseEffects()
    {
        // The flames are drawn with the ship; the smoke they leave stays behind.
        if (ticksDone % 6 == 0)
        {
            foreach (SkipGateShipPart part in parts)
            {
                if (part.def == ThingDefOf.Ship_Engine)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 pos = SkipGateShipDrawer.FlamePos(parts, part, side, Center + Lift, Scale);
                        if (pos.InBounds(Map))
                        {
                            FleckMaker.ThrowSmoke(pos, Map, 1.5f);
                        }
                    }
                }
            }
        }
        // The air ripples around the ship, more often the closer it is to the gate.
        int interval = Mathf.RoundToInt(Mathf.Lerp(24f, 5f, RiseProgress));
        if (ticksDone % interval == 0 && parts.Count > 0)
        {
            riseFleck ??= DefDatabase<FleckDef>.GetNamedSilentFail("BOR_HarbingerWarpRise");
            Vector3 pos = DrawnPos(parts.RandomElement());
            if (riseFleck != null && pos.ShouldSpawnMotesAt(Map))
            {
                FleckMaker.Static(pos, Map, riseFleck, Rand.Range(1.5f, 3f));
            }
        }
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        // From the moment the gate opens the ship is drawn over it.
        bool overGate = ticksDone >= RiseTicks - GateOpenTicks;
        SkipGateShipDrawer.Draw(parts, Center + Lift, Scale, 0, overGate);
        SkipGateShipDrawer.DrawFlames(parts, Center + Lift, Scale, 0, overGate);
        if (ticksDone < RiseTicks)
        {
            // The shadow on the ground shrinks as the ship climbs and fades with its height.
            SkipGateShipDrawer.DrawShadow(Center, footprint * Mathf.Lerp(1f, 0.5f, RiseProgress), 1f - RiseProgress * RiseProgress);
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref parts, "borParts", LookMode.Deep);
        Scribe_Values.Look(ref ticksDone, "borTicksDone");
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            parts ??= new List<SkipGateShipPart>();
            parts.RemoveAll(p => p?.def == null);
        }
    }
}
