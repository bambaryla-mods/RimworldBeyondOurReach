using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace BeyondOurReach;

// Why a pawn is a bad choice for tenebral parts: shown on their card in the dark mirror and before their first part.
public static class TenebralWarnings
{
    public static List<string> For(Pawn pawn)
    {
        List<string> warnings = new();
        if (!pawn.IsFreeNonSlaveColonist || Umbral.IsUmbral(pawn) || Orientis.IsOrientis(pawn))
        {
            return warnings;
        }
        if (pawn.WorkTagIsDisabled(WorkTags.Violent))
        {
            warnings.Add("BOR_WarnPacifist".Translate(pawn.LabelShortCap, BOR_MurderDefOf.BOR_MurderUnfulfilled.stages[0].baseMoodEffect.ToString("0")));
        }
        // Told by the pain they can take and not by the Wimp trait, so implants and genes that change it count too.
        // Crystallized pawns have no darkness need.
        float threshold = pawn.GetStatValue(StatDefOf.PainShockThreshold);
        int stage = DarknessRules.DowningStage(threshold, BOR_DarknessDefOf.BOR_DarknessRejection.stages.Select(s => s.painOffset).ToList());
        if (stage > 0 && !Crystallization.ReadyForPod(pawn))
        {
            float days = BOR_DarknessDefOf.BOR_Darkness.GetModExtension<DefModExtension_Darkness>().stageDays[stage - 1];
            warnings.Add("BOR_WarnWimp".Translate(pawn.LabelShortCap, threshold.ToStringPercent(), days.ToString("0")));
        }
        return warnings;
    }
}
