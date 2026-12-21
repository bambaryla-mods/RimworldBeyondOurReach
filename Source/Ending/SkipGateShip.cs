using HarmonyLib;
using RimWorld;
using UnityEngine;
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

    // What a Skip Gate ship needs: the vanilla ship without a casket, and with either kind of beam.
    private static IEnumerable<(ThingDef def, int count)> RequiredParts()
    {
        yield return (ThingDefOf.Ship_ComputerCore, 1);
        yield return (ThingDefOf.Ship_Reactor, 1);
        yield return (ThingDefOf.Ship_Engine, 3);
        yield return (ThingDefOf.Ship_SensorCluster, 1);
        yield return (ThingDefOf.Ship_Beam, 1);
    }

    // Why this ship cannot go through the Skip Gate yet, most basic reason first. Empty when it can.
    public static IEnumerable<string> LaunchFailReasons(Building root)
    {
        foreach (string missing in SkipGateUtility.LaunchMissing())
        {
            yield return missing;
        }
        List<Building> parts = ShipUtility.ShipBuildingsAttachedTo(root).ToList();
        foreach ((ThingDef def, int count) in RequiredParts())
        {
            int have = parts.Count(p => def == ThingDefOf.Ship_Beam ? IsBeam(p.def) : p.def == def);
            if (have < count)
            {
                // Worded as the vanilla ship report words it.
                yield return string.Format("{0}: {1}x {2} ({3} {4})", "ShipReportMissingPart".Translate(), count - have, def.label,
                    "ShipReportMissingPartRequires".Translate(), count);
            }
        }
        foreach (Building part in parts)
        {
            CompHibernatable? warmup = part.TryGetComp<CompHibernatable>();
            if (warmup != null && warmup.State == HibernatableStateDefOf.Hibernating)
            {
                yield return string.Format("{0}: {1}", "ShipReportHibernating".Translate(), part.LabelCap);
            }
            else if (warmup != null && !warmup.Running)
            {
                yield return string.Format("{0}: {1}", "ShipReportNotReady".Translate(), part.LabelCap);
            }
        }
        List<Building> pods = DockedPods(root);
        if (pods.Count == 0)
        {
            yield return "BOR_SkipGate_NoPods".Translate();
        }
        // Pods are loaded in groups, and a group can reach past this ship. Launching breaks the group up, so anything still
        // on its way to any pod of it, a colonist included, would be left behind.
        if (pods.Any(p => p.GetComp<CompTransporter>()?.AnyInGroupHasAnythingLeftToLoad == true))
        {
            yield return "BOR_SkipGate_StillLoading".Translate();
        }
        if (!Crew(root).Any(p => p.IsColonist && p.HostFaction == null))
        {
            yield return "BOR_SkipGate_NoCrew".Translate();
        }
        // The caskets are destroyed with the ship; nobody may be left in one.
        if (parts.OfType<Building_CryptosleepCasket>().Any(c => c.HasAnyContents))
        {
            yield return "BOR_SkipGate_CasketsOccupied".Translate();
        }
        if (GameComponent_SkipGateMission.Instance.State != SkipGateState.None)
        {
            yield return "BOR_SkipGate_MissionRunning".Translate();
        }
    }

    // Every pawn inside the ship's docked pods.
    public static List<Pawn> Crew(Building root) =>
        DockedPods(root).SelectMany(p => p.GetComp<CompTransporter>()?.innerContainer.OfType<Pawn>() ?? Enumerable.Empty<Pawn>()).ToList();

    // Whether anyone in this crew can hack; the consoles at the mothership need it.
    public static bool CanAnyoneHack(IEnumerable<Pawn> crew) => crew.Any(p => p.IsColonist && HackUtility.IsCapableOfHacking(p));

    public static string ConfirmText(Building root)
    {
        List<Pawn> crew = Crew(root);
        float mass = DockedPods(root).Sum(p => p.GetComp<CompTransporter>()?.MassUsage ?? 0f);
        string text = "BOR_SkipGate_Confirm_Text".Translate(crew.Select(p => p.LabelShortCap).ToLineList("  - "), mass.ToStringMass());
        // The game's own test for who is hurt by vacuum; false for everyone without Odyssey.
        List<Pawn> exposed = crew.Where(p => p.HarmedByVacuum).ToList();
        if (exposed.Count > 0)
        {
            text += "\n\n" + "BOR_SkipGate_Confirm_NoVacuum".Translate(exposed.Select(p => p.LabelShortCap).ToCommaList(useAnd: true));
        }
        if (!CanAnyoneHack(crew))
        {
            text += "\n\n" + "BOR_SkipGate_Confirm_NoHacker".Translate();
        }
        return text;
    }

    public static void ConfirmLaunch(Building_ShipComputerCore core)
    {
        DiaNode node = new(ConfirmText(core));
        node.options.Add(new DiaOption("BOR_SkipGate_Confirm_Go".Translate()) { action = () => SkipGateLaunch.Launch(core), resolveTree = true });
        node.options.Add(new DiaOption("GoBack".Translate()) { resolveTree = true });
        Find.WindowStack.Add(new Dialog_NodeTree(node, delayInteractivity: true));
    }
}

// Adds the Skip Gate launch to the ship computer core, beside the vanilla launch.
// Patched via the assembly-wide PatchAll in SettingsWindowPatch.
[HarmonyPatch(typeof(Building_ShipComputerCore), nameof(Building_ShipComputerCore.GetGizmos))]
public static class Building_ShipComputerCore_GetGizmos_Patch
{
    public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Building_ShipComputerCore __instance)
    {
        foreach (Gizmo gizmo in __result)
        {
            yield return gizmo;
        }
        if (!SkipGateSettings.Active || __instance.Faction != Faction.OfPlayer)
        {
            yield break;
        }
        // Hidden until both findings are made, so the button does not give the story away, and gone for good once a
        // mission has been won: the Skip Gate does not open twice.
        if (GameComponent_SkipGateMission.Instance.State != SkipGateState.Won
            && GameComponent_SkipGateMission.HasFinding(SkipGateFinding.Mothership) && GameComponent_SkipGateMission.HasFinding(SkipGateFinding.SkipGate))
        {
            Command_Action launch = new()
            {
                defaultLabel = "BOR_SkipGate_Launch_Label".Translate(),
                defaultDesc = "BOR_SkipGate_Launch_Desc".Translate(),
                icon = ContentFinder<Texture2D>.Get("UI/Commands/LaunchShip"),
                action = () => SkipGateShipUtility.ConfirmLaunch(__instance),
            };
            string? reason = SkipGateShipUtility.LaunchFailReasons(__instance).FirstOrDefault();
            if (reason != null)
            {
                launch.Disable(reason);
            }
            else if (ShipCountdown.CountingDown)
            {
                launch.Disable();
            }
            yield return launch;
        }
        if (DebugSettings.ShowDevGizmos)
        {
            yield return new Command_Action
            {
                defaultLabel = "DEV: Skip Gate launch, no checks",
                action = () =>
                {
                    if (SkipGateShipUtility.DockedPods(__instance).Count == 0)
                    {
                        Messages.Message("Needs at least one solar drop pod docked to a sunsteel beam of this ship.", MessageTypeDefOf.RejectInput, false);
                    }
                    else
                    {
                        SkipGateLaunch.Launch(__instance);
                    }
                },
            };
        }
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
