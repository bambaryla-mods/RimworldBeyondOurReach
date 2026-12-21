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
    // A white copy of BOR's shockwave ring (the original is the Path of Light's gold), tinted the pale blue-white of the gate.
    // The texture ships in Mods/SkipGate, which is only loaded when the ending is.
    public static readonly Material Ring = SkipGateSettings.Active
        ? MaterialPool.MatFrom("BOR/SkipGate/GateRing", ShaderDatabase.MoteGlow, new Color(0.78f, 0.93f, 1f))
        : BaseContent.ClearMat;

    // The vanilla shadow of a falling ship chunk.
    public static readonly Material Shadow = MaterialPool.MatFrom("Things/Skyfaller/SkyfallerShadowRectangle", ShaderDatabase.Transparent);

    public static readonly MaterialPropertyBlock ShadowBlock = new();
}

// The launch as the player sees it: the ship, drawn from the parts it was built of, lifts off, the Skip Gate opens above it
// as a ring of light, and the ship shrinks into the ring. The real ship is already gone and its crew already in flight;
// this only shows it, then tells the mission the flight may be announced.
public class SkipGateShipLeaving : Thing
{
    public List<SkipGateShipPart> parts = new();
    public int ticksDone;

    private static FleckDef? riseFleck;
    private static FleckDef? burstFleck;

    private Vector3? center;
    private Vector2 footprint;

    private static int RiseTicks => SkipGateSettings.Def?.launchRiseTicks ?? 420;

    private static int JumpTicks => SkipGateSettings.Def?.launchJumpTicks ?? 60;

    private static float RiseHeight => SkipGateSettings.Def?.launchRiseHeight ?? 14f;

    public static int TotalTicks => RiseTicks + JumpTicks;

    private float RiseProgress => Mathf.Clamp01((float)ticksDone / RiseTicks);

    private float JumpProgress => Mathf.Clamp01((float)(ticksDone - RiseTicks) / JumpTicks);

    // Slow off the ground, faster as it goes.
    private float Height => RiseHeight * RiseProgress * RiseProgress;

    private float Scale => 1f - JumpProgress;

    // The middle of the ship as it stood on the ground.
    private Vector3 Center
    {
        get
        {
            if (center == null)
            {
                CellRect? bounds = null;
                foreach (SkipGateShipPart part in parts)
                {
                    CellRect rect = GenAdj.OccupiedRect(Position + part.offset, part.rot, part.def.size);
                    bounds = bounds == null ? rect : bounds.Value.Encapsulate(rect);
                }
                CellRect all = bounds ?? CellRect.SingleCell(Position);
                center = new Vector3((all.minX + all.maxX + 1) / 2f, 0f, (all.minZ + all.maxZ + 1) / 2f);
                footprint = new Vector2(all.Width, all.Height);
            }
            return center.Value;
        }
    }

    // Where a part is drawn now: its place in the ship, pulled towards the middle as the ship shrinks, lifted by the climb.
    private Vector3 DrawnPos(SkipGateShipPart part)
    {
        Vector3 ground = GenThing.TrueCenter(Position + part.offset, part.rot, part.def.size, 0f);
        Vector3 pos = Center + (ground - Center) * Scale;
        pos.z += Height;
        // Pods hang over the beams they are docked to.
        pos.y = AltitudeLayer.Skyfaller.AltitudeFor() + (part.def.altitudeLayer == AltitudeLayer.BuildingOnTop ? 0.05f : 0f);
        return pos;
    }

    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
        base.SpawnSetup(map, respawningAfterLoad);
        if (!respawningAfterLoad)
        {
            SoundDefOf.ShipTakeoff.PlayOneShotOnCamera(map);
            // Look at the middle of the climb, so both the ground it leaves and the gate it enters are in view.
            Vector3 view = Center;
            view.z += RiseHeight / 2f;
            IntVec3 cell = view.ToIntVec3();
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
            else if (ticksDone == RiseTicks)
            {
                Vector3 gate = Center;
                gate.z += RiseHeight;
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

    private void RiseEffects()
    {
        if (ticksDone % 3 == 0)
        {
            foreach (SkipGateShipPart part in parts)
            {
                if (part.def == ThingDefOf.Ship_Engine)
                {
                    Vector3 pos = DrawnPos(part);
                    FleckMaker.ThrowFireGlow(pos, Map, 1.5f);
                    if (ticksDone % 6 == 0)
                    {
                        FleckMaker.ThrowSmoke(pos, Map, 2f);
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
        float scale = Scale;
        if (scale > 0.01f)
        {
            foreach (SkipGateShipPart part in parts)
            {
                Graphic graphic = part.def.graphic;
                if (part.stuff != null)
                {
                    graphic = graphic.GetColoredVersion(graphic.Shader, part.def.GetColorForStuff(part.stuff), graphic.ColorTwo);
                }
                // As Graphic.DrawWorker places a building, with the shrink added.
                Vector3 pos = DrawnPos(part) + graphic.DrawOffset(part.rot) * scale;
                Matrix4x4 matrix = Matrix4x4.TRS(pos, graphic.QuatFromRot(part.rot), new Vector3(scale, 1f, scale));
                Graphics.DrawMesh(graphic.MeshAt(part.rot), matrix, graphic.MatAt(part.rot), 0);
            }
        }
        if (ticksDone < RiseTicks)
        {
            // The shadow on the ground shrinks as the ship climbs and fades with its height.
            Vector3 pos = Center;
            pos.y = AltitudeLayer.Shadows.AltitudeFor();
            float size = Mathf.Lerp(1f, 0.5f, RiseProgress);
            SkipGateLaunchTex.ShadowBlock.SetColor(ShaderPropertyIDs.Color, new Color(1f, 1f, 1f, 1f - RiseProgress * RiseProgress));
            Matrix4x4 matrix = Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(footprint.x * size, 1f, footprint.y * size));
            Graphics.DrawMesh(MeshPool.plane10Back, matrix, SkipGateLaunchTex.Shadow, 0, null, 0, SkipGateLaunchTex.ShadowBlock);
        }
        else
        {
            // The gate: a ring of light opening where the ship is, wide enough to take it.
            Vector3 gate = Center;
            gate.z += RiseHeight;
            float radius = Mathf.Max(footprint.x, footprint.y) * Mathf.Lerp(0.15f, 0.9f, JumpProgress);
            ShockwaveRing.Draw(Map, gate.ToIntVec3(), radius, SkipGateLaunchTex.Ring);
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
