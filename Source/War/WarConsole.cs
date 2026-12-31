using RimWorld;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// The umbral war console: a colony of the Dark follows the war here. The Light has its blessing bench for that.
public class Building_WarConsole : Building
{
    public override IEnumerable<Gizmo> GetGizmos()
    {
        foreach (Gizmo g in base.GetGizmos())
        {
            yield return g;
        }
        if (Faction == Faction.OfPlayer && WarConsole.Needed && Window_War.CanOpen)
        {
            yield return new Command_Action
            {
                defaultLabel = "BOR_War_TabScreen".Translate(),
                defaultDesc = "BOR_War_ConsoleDesc".Translate(),
                icon = WarLook.Emblem(WarSide.Dark),
                action = Window_War.Open
            };
        }
    }
}

public static class WarConsole
{
    private static GameComponent_War War => GameComponent_War.Instance;

    // The Dark has accepted the war: from now on its screen is at the console.
    public static bool Needed => War.Side == WarSide.Dark && War.State is not (WarState.NotOffered or WarState.Offered);

    public static bool Stands => Find.Maps.Any(m => m.listerThings.ThingsOfDef(BOR_WarDefOf.BOR_War_Console).Any(t => t.Faction == Faction.OfPlayer));

    public static bool Missing => Needed && !Stands;

    // Puts a new one under the cursor.
    public static void Place()
    {
        ThingDef def = BOR_WarDefOf.BOR_War_Console;
        if (!def.IsResearchFinished)
        {
            Messages.Message("BOR_War_ConsoleResearch".Translate(def.researchPrerequisites[0].LabelCap), MessageTypeDefOf.RejectInput, false);
            return;
        }
        Find.DesignatorManager.Select(new Designator_Build(def));
    }
}

public class PlaceWorker_WarConsole : PlaceWorker
{
    public override bool IsBuildDesignatorVisible(BuildableDef def) => WarConsole.Needed;
}
