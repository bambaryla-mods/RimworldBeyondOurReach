using HarmonyLib;
using RimWorld;
using Verse;

namespace BeyondOurReach;

public class CompProperties_SolarPodTransporter : CompProperties_Transporter
{
    public CompProperties_SolarPodTransporter() => compClass = typeof(CompSolarPodTransporter);
}

// A transporter with no launcher: the solar drop pod is loaded like a transport pod, then leaves with the ship it hangs from.
public class CompSolarPodTransporter : CompTransporter
{
    public override bool RequiresFuelingPort => false;
}

public class PlaceWorker_DockedToSunsteelBeam : PlaceWorker
{
    public override AcceptanceReport AllowsPlacing(BuildableDef checkingDef, IntVec3 loc, Rot4 rot, Map map, Thing? thingToIgnore = null,
        Thing? thing = null)
    {
        foreach (IntVec3 c in GenAdj.CellsAdjacentCardinal(loc, rot, checkingDef.Size))
        {
            if (c.InBounds(map) && c.GetEdifice(map) is { } edifice && SkipGateShipUtility.IsSunsteelBeam(edifice.def))
            {
                return true;
            }
        }
        return "BOR_SkipGate_NeedsDockingBeam".Translate();
    }
}

public static class SkipGateShipUtility
{
    private const string SunsteelBeam = "BOR_Ship_SunsteelBeam";
    private const string Pod = "BOR_SolarDropPod";

    public static bool IsSunsteelBeam(ThingDef def) => def.defName == SunsteelBeam;

    public static bool IsBeam(ThingDef def) => def == ThingDefOf.Ship_Beam || IsSunsteelBeam(def);

    // Every solar drop pod hanging from a sunsteel beam of the ship this part belongs to.
    public static List<Building> DockedPods(Building root)
    {
        List<Building> pods = new();
        // The game's search would walk out from any building, so a pod beside a ship must not count as that ship's root.
        if (root == null || !root.Spawned || !root.def.building.shipPart)
        {
            return pods;
        }
        // ShipBuildingsAttachedTo hands out its own working list.
        foreach (Building part in ShipUtility.ShipBuildingsAttachedTo(root).ToList())
        {
            if (!IsSunsteelBeam(part.def))
            {
                continue;
            }
            foreach (IntVec3 c in GenAdj.CellsAdjacentCardinal(part))
            {
                if (c.InBounds(part.Map) && c.GetEdifice(part.Map) is { } edifice && edifice.def.defName == Pod && !pods.Contains(edifice))
                {
                    pods.Add(edifice);
                }
            }
        }
        return pods;
    }
}

// The vanilla ship report asks for a Ship_Beam by def. A sunsteel docking beam is one, so its "missing beam" line is dropped.
// Patched via the assembly-wide PatchAll in SettingsWindowPatch.
[HarmonyPatch(typeof(ShipUtility), nameof(ShipUtility.LaunchFailReasons))]
public static class ShipUtility_LaunchFailReasons_Patch
{
    public static IEnumerable<string> Postfix(IEnumerable<string> __result, Building rootBuilding)
    {
        string? beamLine = null;
        if (SkipGateSettings.Active && ShipUtility.ShipBuildingsAttachedTo(rootBuilding).Any(p => SkipGateShipUtility.IsSunsteelBeam(p.def)))
        {
            // Rebuilt exactly as ShipUtility.LaunchFailReasons builds it for one missing beam out of one.
            beamLine = string.Format("{0}: {1}x {2} ({3} {4})", "ShipReportMissingPart".Translate(), 1, ThingDefOf.Ship_Beam.label,
                "ShipReportMissingPartRequires".Translate(), 1);
        }
        foreach (string reason in __result)
        {
            if (reason != beamLine)
            {
                yield return reason;
            }
        }
    }
}
