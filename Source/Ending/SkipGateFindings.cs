using RimWorld;
using Verse;

namespace BeyondOurReach;

// Corpse defs are generated in code, so XML cannot give the three boss corpses their analysis. Registered in BorMod's
// constructor: corpse defs are made during def loading, before the assembly-wide PatchAll runs.
public static class SkipGateFindings
{
    private const string Array = "BOR_Research_Unlocker_I";

    // Postfix of ThingDefGenerator_Corpses.GenerateCorpseDef.
    public static void AddAnalysisToCorpse(ThingDef __result, ThingDef pawnDef)
    {
        // The cached accessor would remember "absent" from a call made before the settings def is loaded.
        SkipGateSettingsDef? settings = DefDatabase<SkipGateSettingsDef>.GetNamedSilentFail("BOR_SkipGateSettings");
        SkipGateFindingEntry? entry = settings?.findings.FirstOrDefault(e => e.boss == pawnDef.defName);
        ThingDef? array = DefDatabase<ThingDef>.GetNamedSilentFail(Array);
        // A hot reload reuses the def, which then already has its analysis.
        if (settings == null || entry == null || array == null || __result.HasComp<CompAnalyzableUnlockResearch>())
        {
            return;
        }
        string finding = entry.finding.ToString();
        __result.comps.Add(new CompProperties_CompAnalyzableUnlockResearch
        {
            analysisID = entry.analysisID,
            requiresMechanitor = false,
            analysisDurationHours = settings.analysisHours,
            destroyedOnAnalyzed = false,
            completedLetterLabel = ("BOR_SkipGate_Found_" + finding + "_Label").Translate(),
            completedLetter = ("BOR_SkipGate_Found_" + finding + "_Text").Translate(),
            completedLetterDef = LetterDefOf.PositiveEvent,
            activateTexPath = "UI/Icons/Study",
            activateLabelString = "BOR_SkipGate_AnalyzeLabel".Translate(),
            activateDescString = "BOR_SkipGate_AnalyzeDesc".Translate(pawnDef.label),
            jobString = "BOR_SkipGate_AnalyzeJob".Translate(pawnDef.label),
            guiLabelString = "BOR_SkipGate_AnalyzeChoose".Translate(),
            inspectString = "BOR_SkipGate_AnalyzeInspect".Translate(array.label),
            targetingParameters = new TargetingParameters
            {
                canTargetBuildings = false,
                canTargetAnimals = false,
                canTargetMechs = false,
                onlyTargetControlledPawns = true,
            },
        });
        __result.modExtensions ??= new List<DefModExtension>();
        __result.modExtensions.Add(new DefModExtension_AnalysisBench { benches = { array } });
    }
}
