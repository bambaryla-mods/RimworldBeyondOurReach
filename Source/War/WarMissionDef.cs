using RimWorld;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// Who stands against the colony in a mission.
public enum WarFoe
{
    Umbrals,
    Vanquishers,
    Crusade,
    // The nearest hostile town's people, or the crusade where there is none.
    Town,
    Pirates
}

// One mission of the war: its numbers, its texts, and which quest part plays it. What each number does is told in
// War_Missions.xml.
public class WarMissionDef : Def
{
    public WarSide side;
    public int chapter = 1;
    public WarAlly ally;
    public QuestScriptDef? quest;
    public Type? partClass;

    // Worth when done.
    public float wrath;
    public float intel;

    public WarFoe foe;
    public float strength = 1f;
    public bool camp;
    public int campSize = 18;
    // With Anomaly, its creatures are part of the guards.
    public bool creatures;
    // The site stands beside the foe's town or the ally's, if there is one in reach.
    public bool nearSettlement;

    public int waves;
    public float waveStrength = 0.5f;
    public float waveHours;

    public ThingDef? thing;
    public ThingDef? nextThing;
    public List<PawnKindDef> kinds = new();
    public int people;
    public int goal = 1;
    public float actHours = 0.5f;

    [MustTranslate] public string siteLabel = "";
    [MustTranslate] public string nextSiteLabel = "";
    // Said on reaching the site.
    [MustTranslate] public string arrived = "";
    // The right-click option of the mission's own action; {0} is what it is done to.
    [MustTranslate] public string action = "";
    // Said when the first site leads to a second.
    [MustTranslate] public string found = "";
    [MustTranslate] public string done = "";
    [MustTranslate] public string undone = "";

    public bool IsAlly => ally != WarAlly.None;

    public int ActTicks => Mathf.Max(60, (int)(actHours * GenDate.TicksPerHour));

    public int WaveTicks => (int)(waveHours * GenDate.TicksPerHour);

    public override IEnumerable<string> ConfigErrors()
    {
        foreach (string error in base.ConfigErrors())
        {
            yield return error;
        }
        if (side == WarSide.None)
        {
            yield return "no side";
        }
        if (IsAlly && WarMissionRules.SideOf(ally) != side)
        {
            yield return $"{ally} can't be won by the side {side}";
        }
        if (partClass == null || partClass.IsAbstract || !typeof(QuestPart_WarMission).IsAssignableFrom(partClass))
        {
            yield return $"partClass {partClass} is not a mission's quest part";
        }
        if (quest?.root is not QuestNode_Root_WarMission root || root.mission != this)
        {
            yield return "its quest doesn't lead back to it";
        }
        if (waves > 0 && waveHours <= 0f)
        {
            yield return "waves without waveHours";
        }
    }
}

[DefOf]
public static class BOR_WarMissionDefOf
{
    public static SitePartDef BOR_War_MissionSite = null!;
    public static JobDef BOR_War_MissionJob = null!;
    public static HediffDef BOR_War_Trance = null!;
    public static HediffDef BOR_War_Bound = null!;
    public static HediffDef BOR_War_GreatBeast = null!;
    public static LetterDef BOR_War_Guest = null!;

    static BOR_WarMissionDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(BOR_WarMissionDefOf));
    }
}
