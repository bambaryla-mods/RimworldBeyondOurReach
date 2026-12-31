using RimWorld;
using Verse;

namespace BeyondOurReach;

// The fighters an ally lends for one job.
public class WarTroops
{
    public WarJob job;
    public List<WarTroop> kinds = new();
}

// A name, not a def: some kinds belong to DLCs that may not be there.
public class WarTroop
{
    public string kind = "";
    public int count = 1;
}

// Every number of the war; see War_Settings.xml for what each one means.
public class WarSettingsDef : Def
{
    public ResearchProjectDef? darkResearch;
    public int lightPactsNeeded = 3;

    public float darkStartWrath;
    public float lightStartWrath = 10f;
    public float lightWrathPerDay = 0.8f;
    public float lightWarningWrath = 80f;
    public List<float> darkChapters = new();
    public List<float> lightChapters = new();
    public int lastBuiltChapter = 5;

    public float darkPactWrath = 1f;
    public float darkWarPactWrath = 2f;
    public float lightPactWrath = -2f;
    public float lightWarPactWrath = -4f;
    public float lightWarPactIntel = 1f;
    public float lightHunterWrath = -2f;
    public float lightRaidWrath = -4f;
    public float darkWreckedWrath = -1f;
    public int darkWreckedPerAttack = 5;

    public FloatRange omenDays = new(25f, 35f);
    public FloatRange omenLastsDays = new(1f, 2f);
    public float hunterDaysCalm = 25f;
    public float hunterDaysFurious = 20f;
    public float raidDaysCalm = 20f;
    public float raidDaysFurious = 15f;
    public float bigRaidDaysCalm = 15f;
    public float bigRaidDaysFurious = 10f;
    public float attackJitterDays = 1f;
    public float hunterChance = 0.25f;
    public float bigRaidExtra = 0.6f;
    public float threatGapDays = 2f;
    public int maxWaits = 3;
    public int giveUpAfterDays = 8;

    public FloatRange firstMissionDays = new(2f, 4f);
    public FloatRange missionDays = new(9f, 11f);
    public int missionsAtOnce = 2;
    public float missionLastsDays = 15f;
    public float missionHomeDays = 15f;
    public IntRange missionTiles = new(5, 20);
    public float missionMaxTiles = 25f;
    public List<float> missionStrength = new();
    public float missionExtra = 0.5f;
    public int allyChapter = 3;
    public float allyGapDays = 5f;
    public float allyRetryDays = 10f;
    // Names, not defs: some belong to DLCs that may not be there.
    public List<string> pirates = new();

    public float lightingWrath = 100f;
    public float uploadHours = 72f;
    public float bloodRiteHours = 12f;
    public float assaultHours = 10f;
    public float assaultFreeHours = 2f;
    public float assaultFirst = 0.6f;
    public float assaultLast = 1f;
    public float warbandStrength = 0.4f;
    public float fallenWrath = 60f;
    public float strikeDays = 10f;
    public float strikePauseHours = 24f;
    public int uploadCampSize = 26;
    public float garrisonStrength = 0.5f;
    public float garrisonExtra = 0.6f;
    public float garrisonReturns = 0.5f;
    public FloatRange creatureShare = new(0.33f, 0.5f);
    public List<WarCreature> creatures = new();
    public float reinforceHours = 2f;
    public float reinforceStrength = 0.1f;
    public float reinforceExtra = 1f;
    public float allyRestDays = 5f;
    public float sabotage = 0.25f;
    public float sabotageLeast = 0.1f;
    public int orbitalStrikes = 3;
    public float carryHomeHours = 1f;
    public List<ThingDefCountClass> supplies = new();
    public List<WarTroops> troops = new();

    public WarPactValues PactValues => new(darkPactWrath, darkWarPactWrath, lightPactWrath, lightWarPactWrath, lightWarPactIntel);

    public List<float> Chapters(WarSide side) => side == WarSide.Light ? lightChapters : darkChapters;

    public override IEnumerable<string> ConfigErrors()
    {
        foreach (string error in base.ConfigErrors())
        {
            yield return error;
        }
        if (darkResearch == null)
        {
            yield return "no darkResearch";
        }
        if (missionStrength.Count == 0)
        {
            yield return "no missionStrength";
        }
        foreach (WarJob job in new[] { WarJob.GroundTroops, WarJob.CataphractGuard, WarJob.RaidingParty }.Where(j => !troops.Any(t => t.job == j && t.kinds.Count > 0)))
        {
            yield return $"no troops for {job}";
        }
        if (uploadHours - bloodRiteHours - assaultFreeHours < assaultHours || assaultHours <= 0f || reinforceHours <= 0f)
        {
            yield return "the upload leaves no time for an assault, or assaults and reinforcements no time between them";
        }
        foreach (List<float> chapters in new[] { darkChapters, lightChapters })
        {
            if (chapters.Count < lastBuiltChapter || chapters[0] != 0f || chapters.Zip(chapters.Skip(1)).Any(p => p.First >= p.Second))
            {
                yield return "chapter thresholds must start at 0, rise, and reach lastBuiltChapter";
            }
        }
    }
}

[DefOf]
public static class BOR_WarDefOf
{
    public static WarSettingsDef BOR_WarSettings = null!;
    public static LetterDef BOR_War_Offer = null!;
    public static LetterDef BOR_War_News = null!;
    public static LetterDef BOR_War_Threat = null!;
    public static ResearchProjectDef BOR_War_PactDark = null!;
    public static ResearchProjectDef BOR_War_PactLight = null!;
    public static FactionDef BOR_OrientisCrusade = null!;
    public static FactionDef BOR_Tenebrites = null!;
    public static QuestScriptDef BOR_War_DarkPact = null!;
    public static QuestScriptDef BOR_War_LightPact = null!;
    public static JobDef BOR_War_DarkMirrorPact = null!;
    public static JobDef BOR_War_LightPactCommune = null!;
    public static ThingDef BOR_War_Console = null!;

    static BOR_WarDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(BOR_WarDefOf));
    }
}
