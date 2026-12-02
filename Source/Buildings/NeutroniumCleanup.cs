using RimWorld;
using Verse;

namespace BeyondOurReach;

// Neutronium no longer lies in the deep resource grid: condensers scan for their own deposits. A map from an older
// save still holds the old deep neutronium, so it is cleared once. One letter explains it, however many maps had any.
public class MapComponent_NeutroniumCleanup : MapComponent
{
    // The game the letter was last sent in; maps cleared while it loads share that one letter.
    private static Game? letterSentIn;

    private bool cleaned;

    public MapComponent_NeutroniumCleanup(Map map) : base(map)
    {
    }

    public override void FinalizeInit()
    {
        base.FinalizeInit();
        if (cleaned)
        {
            return;
        }
        cleaned = true;
        ThingDef? neutronium = DefDatabase<ThingDef>.GetNamedSilentFail("BOR_Neutronium");
        if (neutronium == null)
        {
            return;
        }
        int removed = 0;
        foreach (IntVec3 cell in map.AllCells)
        {
            if (map.deepResourceGrid.ThingDefAt(cell) == neutronium)
            {
                map.deepResourceGrid.SetAt(cell, null, 0);
                removed++;
            }
        }
        if (removed > 0 && letterSentIn != Current.Game)
        {
            letterSentIn = Current.Game;
            Find.LetterStack.ReceiveLetter("BOR_Neutro_CleanupLabel".Translate(), "BOR_Neutro_CleanupText".Translate(),
                LetterDefOf.NeutralEvent);
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref cleaned, "borNeutroniumCleaned");
    }
}
