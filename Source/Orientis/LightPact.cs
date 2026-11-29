using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace BeyondOurReach;

// Marks a research that only a pact of the light at the blessing bench can finish, and says what it grants.
// It sits on each project, never on their shared parent: a child's own extension would be appended after the parent's,
// and GetModExtension would then return the parent's empty one.
public class DefModExtension_LightPact : DefModExtension
{
    // Added to the capacity of every meditation cache.
    public float cacheBonus;

    // The quality the offerings bench makes its weapons and armor at. Normal is what it makes without any pact.
    public QualityCategory offeringQuality = QualityCategory.Normal;
}

public static class LightPacts
{
    private static List<ResearchProjectDef>? all;
    private static List<(ResearchProjectDef research, DefModExtension_LightPact grant)>? grants;

    // In DefDatabase order, which is stable for a given mod list.
    public static List<ResearchProjectDef> All => all ??= DefDatabase<ResearchProjectDef>.AllDefsListForReading
        .Where(r => r.HasModExtension<DefModExtension_LightPact>()).ToList();

    private static List<(ResearchProjectDef research, DefModExtension_LightPact grant)> Grants =>
        grants ??= All.Select(r => (r, r.GetModExtension<DefModExtension_LightPact>())).ToList();

    // What the finished cache pacts add to every meditation cache.
    public static float CacheBonus
    {
        get
        {
            float bonus = 0f;
            foreach ((ResearchProjectDef research, DefModExtension_LightPact grant) in Grants)
            {
                if (research.IsFinished)
                {
                    bonus += grant.cacheBonus;
                }
            }
            return bonus;
        }
    }

    // The best quality a finished offering quality pact grants; normal without any.
    public static QualityCategory OfferingQuality
    {
        get
        {
            QualityCategory quality = QualityCategory.Normal;
            foreach ((ResearchProjectDef research, DefModExtension_LightPact grant) in Grants)
            {
                if (research.IsFinished && grant.offeringQuality > quality)
                {
                    quality = grant.offeringQuality;
                }
            }
            return quality;
        }
    }

    public static bool IsBench(Thing thing) => thing.TryGetComp<CompBlessingBench>() != null;

    // The colony's blessing benches, where pacts of the light are made.
    public static IEnumerable<Thing> BenchesOn(Map map) => map.listerBuildings.allBuildingsColonist.Where(IsBench);
}
