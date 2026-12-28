using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace BeyondOurReach;

// The Umbral ideoligion's research precept (Mods/Ideology/Defs/ResearchPrecepts.xml): umbral projects only.
public static class UmbralResearch
{
    // Umbral projects are the ones that require the umbral spire, compat projects included.
    public static bool IsUmbral(ResearchProjectDef? project) =>
        project != null && project.requiredResearchBuilding == BOR_UmbralDefOf.BOR_Research_Unlocker_IV;

    // The pawn's ideoligion forbids the project under way. Checked every tick of a research job.
    public static bool Refuses(Pawn pawn) =>
        BOR_UmbralDefOf.BOR_Research_UmbralOnly != null && Find.ResearchManager.GetProject() is ResearchProjectDef project && !IsUmbral(project)
        && pawn.Ideo?.HasPrecept(BOR_UmbralDefOf.BOR_Research_UmbralOnly) == true;

    // Saves from before the precept hold Research_None in the Umbral ideoligion. Colonists who turned Umbral share that
    // ideoligion, so this covers them. Returns whether anything was swapped.
    public static bool SwapOldPrecept()
    {
        // In classic mode every faction holds the player's ideoligion.
        if (!ModsConfig.IdeologyActive || BOR_UmbralDefOf.BOR_Research_UmbralOnly == null || Find.IdeoManager.classicMode)
        {
            return false;
        }
        Ideo? ideo = Find.FactionManager.FirstFactionOfDef(BOR_UmbralDefOf.BOR_Umbrals)?.ideos?.PrimaryIdeo;
        Precept? old = ideo?.PreceptsListForReading.FirstOrDefault(p => p.def.defName == "Research_None");
        if (old == null || !BOR_UmbralDefOf.BOR_Umbrals.allowedCultures.Contains(ideo!.culture))
        {
            return false;
        }
        // Without replacing, the game would fill the issue with a random research precept.
        ideo.RemovePrecept(old, replacing: true);
        if (!ideo.HasPrecept(BOR_UmbralDefOf.BOR_Research_UmbralOnly))
        {
            ideo.AddPrecept(PreceptMaker.MakePrecept(BOR_UmbralDefOf.BOR_Research_UmbralOnly), init: true);
        }
        Log.Message($"[BOR] {ideo.name}: Research_None replaced with BOR_Research_UmbralOnly.");
        return true;
    }
}

public class GameComponent_UmbralResearchSwap : GameComponent
{
    public GameComponent_UmbralResearchSwap(Game game)
    {
    }

    public override void FinalizeInit()
    {
        base.FinalizeInit();
        UmbralResearch.SwapOldPrecept();
    }
}

public class PreceptComp_UmbralResearchOnly : PreceptComp_UnwillingToDo
{
    public override bool MemberWillingToDo(HistoryEvent ev) =>
        UmbralResearch.IsUmbral(Find.ResearchManager.GetProject()) || base.MemberWillingToDo(ev);

    // Vanilla would name the event, which reads as a ban on all research.
    public override IEnumerable<string> GetDescriptions()
    {
        yield return "UnwillingToDoIdeoAction".Translate() + ": " + description;
    }
}

// Vanilla asks the precepts only when the job starts, so a project switched midway would be worked on until the job
// runs out. Patched via the assembly-wide PatchAll in SettingsWindowPatch.
[HarmonyPatch(typeof(JobDriver_Research), "MakeNewToils")]
public static class JobDriver_Research_UmbralOnly_Patch
{
    public static void Postfix(JobDriver_Research __instance) => __instance.AddFailCondition(() => UmbralResearch.Refuses(__instance.pawn));
}
