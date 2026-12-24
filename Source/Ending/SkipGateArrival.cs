using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace BeyondOurReach;

// The ship's last moments, as the team sees them from the mothership: it crosses the sky along the south edge, small and
// high, turned so its engines push it along, letting its pods go one after another, flies on past the far edge and is lost. The crew stays in the flight (so
// the game goes on counting them as colonists) until their own pod is dropped.
public class SkipGateShipFlyover : Thing
{
    // How far above its shadow the ship is drawn, and how long after it leaves the map the explosion comes.
    private const float FlyHeight = 8f;
    private const int AfterTicks = 90;

    public List<SkipGateShipPart> parts = new();
    public int ticksDone;
    public int podsDropped;

    private Vector2? footprint;
    private int? turn;

    private static SkipGateSettingsDef? Settings => SkipGateSettings.Def;

    private static int FlyTicks => Settings?.flyoverTicks ?? 600;

    private static float Scale => Settings?.flyoverScale ?? 0.5f;

    public static int TotalTicks => FlyTicks + AfterTicks;

    // Quarter turns clockwise from how the ship was built to how it is drawn here: it crosses from west to east.
    public static int TurnFor(List<SkipGateShipPart> parts) => SkipGateShipDrawer.TurnTo(SkipGateShipDrawer.Heading(parts), Rot4.East);

    private int Turn => turn ??= TurnFor(parts);

    private Vector2 Footprint => footprint ??= SkipGateShipDrawer.Footprint(parts, Turn);

    // The middle of the ship as it is drawn: high above the spot on the ground it is over.
    private Vector3 InSky => Ground + new Vector3(0f, 0f, FlyHeight);

    // The line the pods fall on.
    public static int DropLineZ(Map map) => Mathf.Clamp(Settings?.flyoverInset ?? 14, 2, map.Size.z - 3);

    // The spot on the ground under the middle of the ship: from beyond the west edge to beyond the east edge.
    private Vector3 Ground
    {
        get
        {
            float margin = Footprint.x * Scale / 2f + 2f;
            float x = Mathf.Lerp(-margin, Map.Size.x + margin, (float)ticksDone / FlyTicks);
            return new Vector3(x, 0f, DropLineZ(Map) + 0.5f);
        }
    }

    private WorldObject_SkipGateFlight? Flight => GameComponent_SkipGateMission.Instance.Flight;

    // Where pod number `index` of `total` is let go: evenly along the edge, clear of the corners.
    private float DropX(int index, int total) => Map.Size.x * (index + 1f) / (total + 1f);

    protected override void Tick()
    {
        base.Tick();
        ticksDone++;
        if (ticksDone <= FlyTicks)
        {
            WorldObject_SkipGateFlight? flight = Flight;
            int total = podsDropped + (flight?.Pods.Count ?? 0);
            // At the end of the pass whatever is still aboard goes at once: nobody is carried on into the explosion.
            while (flight != null && flight.Pods.Count > 0 && (Ground.x >= DropX(podsDropped, total) || ticksDone == FlyTicks))
            {
                DropNext(flight, DropX(podsDropped, total));
            }
            if (Map == Find.CurrentMap && !WorldRendererUtility.WorldRendered && ticksDone % 5 == 0)
            {
                Vector3 trail = InSky;
                if (trail.InBounds(Map))
                {
                    FleckMaker.ThrowSmoke(trail, Map, 2.5f);
                    FleckMaker.ThrowFireGlow(trail, Map, 1.2f);
                }
            }
        }
        if (ticksDone >= TotalTicks)
        {
            Finish();
        }
    }

    private void DropNext(WorldObject_SkipGateFlight flight, float x)
    {
        ActiveTransporterInfo pod = flight.Pods[0];
        flight.Pods.RemoveAt(0);
        // As TravellingTransporters does before it hands its pods to an arrival action.
        pod.savePawnsWithReferenceMode = false;
        pod.parent = null;
        IntVec3 under = new(Mathf.Clamp(Mathf.RoundToInt(x), 3, Map.Size.x - 4), 0, DropLineZ(Map));
        if (!DropCellFinder.TryFindDropSpotNear(under, Map, out IntVec3 cell, allowFogged: false, canRoofPunch: false))
        {
            cell = under;
        }
        DropPodUtility.MakeDropPodAt(cell, Map, pod);
        podsDropped++;
        if (flight.Pods.Count == 0)
        {
            flight.Destroy();
            GameComponent_SkipGateMission.Instance.Notify_FlightEmptied();
        }
    }

    // The ship is beyond the edge by now: a flash and a distant blast from where it went.
    private void Finish()
    {
        Map map = Map;
        if (map == Find.CurrentMap && !WorldRendererUtility.WorldRendered)
        {
            IntVec3 edge = new(map.Size.x - 1, 0, Mathf.Clamp(DropLineZ(map) + Mathf.RoundToInt(FlyHeight), 0, map.Size.z - 1));
            FleckMaker.Static(edge, map, FleckDefOf.ExplosionFlash, 24f);
            // Not played at the edge: from the landing that is too far to hear anything.
            DefDatabase<SoundDef>.GetNamedSilentFail("BOR_SkipGate_ShipExplosion")?.PlayOneShotOnCamera(map);
            Find.CameraDriver.shaker.DoShake(1.5f);
        }
        Destroy();
        GameComponent_SkipGateMission.Instance.Notify_FlyoverDone(map);
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        if (ticksDone > FlyTicks)
        {
            return;
        }
        SkipGateShipDrawer.Draw(parts, InSky, Scale, Turn);
        SkipGateShipDrawer.DrawFlames(parts, InSky, Scale, Turn);
        SkipGateShipDrawer.DrawShadow(Ground, Footprint * Scale, 0.6f);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref parts, "borParts", LookMode.Deep);
        Scribe_Values.Look(ref ticksDone, "borTicksDone");
        Scribe_Values.Look(ref podsDropped, "borPodsDropped");
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            parts ??= new List<SkipGateShipPart>();
            parts.RemoveAll(p => p?.def == null);
        }
    }
}
