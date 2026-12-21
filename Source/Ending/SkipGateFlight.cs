using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// The ship while it is beyond the Skip Gate. It is the game's own "pods in flight" object, so the game goes on counting the
// crew as living colonists, but it goes nowhere: it waits out the crossing and then tells the mission.
// Time is stopped aboard. Pawns are suspended as in cryptosleep, and nothing inside is ticked, so food does not spoil.
public class WorldObject_SkipGateFlight : TravellingTransporters, ISuspendableThingHolder, IThingHolderTickable
{
    public int arrivalTick = -1;

    public bool IsContentsSuspended => true;

    public bool ShouldTickContents => false;

    public int TicksLeft => Mathf.Max(0, arrivalTick - Find.TickManager.TicksGame);

    // The pods with their contents. The base class keeps this list private; see the Publicize line in the project file.
    public List<ActiveTransporterInfo> Pods => transporters;

    // Not a thing on the world map: never drawn, never selected.
    public override bool SelectableNow => false;

    // Drawn with the map's other fixed objects, as nothing. A dynamically drawn object would be picked ahead of the colony
    // under the cursor, and pods could not be sent home while the ship is away.
    public override Material Material => BaseContent.ClearMat;

    public override void Draw()
    {
    }

    public override void Print(LayerSubMesh subMesh)
    {
    }

    // The base class would fly the pods to their destination tile and land them. This flight only waits.
    protected override void TickInterval(int delta)
    {
        if (arrivalTick >= 0 && Find.TickManager.TicksGame >= arrivalTick)
        {
            GameComponent_SkipGateMission.Instance.Notify_FlightArrived(this);
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref arrivalTick, "borArrivalTick", -1);
    }
}
