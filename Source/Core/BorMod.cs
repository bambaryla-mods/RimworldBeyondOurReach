using HarmonyLib;
using Verse;

namespace BeyondOurReach;

// BOR's mod class. Its constructor runs before any def is loaded, which is the only way to hook the end of def loading:
// that step comes before every [StaticConstructorOnStartup] and every action other mods queue for when loading ends.
// It has no settings window; the mod settings come from Vanilla Expanded Framework (see BorSettings).
public sealed class BorMod : Mod
{
    public BorMod(ModContentPack content) : base(content)
    {
        try
        {
            new Harmony("bambaryla.bor.redux.originalstacks").Patch(
                AccessTools.Method(typeof(ShortHashGiver), nameof(ShortHashGiver.GiveAllShortHashes)),
                postfix: new HarmonyMethod(typeof(ForgeMath), nameof(ForgeMath.RecordOriginalStacks)));
        }
        catch (System.Exception e)
        {
            Log.Error("[BOR] Could not hook def loading; forges will use the current stack sizes. " + e);
        }
        try
        {
            new Harmony("bambaryla.bor.redux.skipgatefindings").Patch(
                AccessTools.Method(typeof(RimWorld.ThingDefGenerator_Corpses), "GenerateCorpseDef"),
                postfix: new HarmonyMethod(typeof(SkipGateFindings), nameof(SkipGateFindings.AddAnalysisToCorpse)));
        }
        catch (System.Exception e)
        {
            Log.Error("[BOR] Could not hook corpse defs; boss corpses cannot be analyzed for the Skip Gate mission. " + e);
        }
    }
}
