namespace BeyondOurReach;

// Who can be won over for the war. Saved by name: append only.
public enum WarAlly
{
    None,
    Outlanders,
    Solar,
    Kwazaari,
    Empire,
    Pirates,
    Tribals
}

// How a mission ended. Half is for a squad that only partly made it.
public enum WarResult
{
    Undone,
    Half,
    Done
}

// A mission that could come now.
public readonly record struct WarCandidate(string Id, int Chapter);

// The missions' arithmetic: which one comes, how strong its enemies are and what it is worth.
public static class WarMissionRules
{
    // The newest chapter's missions come most often, older ones still come, and none comes twice in a row if it can be
    // helped. Null when there is nothing to choose from.
    public static string? Pick(IReadOnlyList<WarCandidate> can, string? last, int chapter, double roll)
    {
        List<WarCandidate> list = can.Where(c => c.Id != last).ToList();
        if (list.Count == 0)
        {
            list = can.ToList();
        }
        if (list.Count == 0)
        {
            return null;
        }
        double left = Math.Clamp(roll, 0, 1) * list.Sum(c => Weight(c.Chapter, chapter));
        foreach (WarCandidate c in list)
        {
            left -= Weight(c.Chapter, chapter);
            if (left < 0)
            {
                return c.Id;
            }
        }
        return list[^1].Id;
    }

    // While as many are open as there may be, the next one waits, and comes as soon as there is room.
    public static bool MissionDue(int now, int next, int open, int atOnce) => now >= next && open < atOnce;

    public static bool AllyDue(int now, int next, int chapter, int fromChapter) => now >= next && chapter >= fromChapter;

    private static int Weight(int of, int chapter) => Math.Max(1, 3 - Math.Max(0, chapter - of));

    // The game's site points, for the chapter (the last number holds for every later one), up to maxExtra more at full
    // wrath, times the mission's own factor.
    public static double Points(double site, int chapter, IReadOnlyList<float> byChapter, double wrath, double maxExtra, double factor) =>
        site * (byChapter.Count == 0 ? 1 : byChapter[Math.Clamp(chapter, 1, byChapter.Count) - 1]) * (1 + maxExtra * Math.Clamp(wrath / WarRules.Max, 0, 1)) * factor;

    // Undone, the Dark only misses the gain. For the Light the enemy got its way: half the mission's value, upward.
    public static (float wrath, float intel) Worth(WarSide side, WarResult result, float wrath, float intel) => result switch
    {
        WarResult.Done => (wrath, intel),
        WarResult.Half => (wrath / 2f, intel / 2f),
        _ => (side == WarSide.Light && wrath != 0f ? -wrath / 2f : 0f, 0f)
    };

    public static WarSide SideOf(WarAlly ally) => ally switch
    {
        WarAlly.None => WarSide.None,
        WarAlly.Pirates or WarAlly.Tribals => WarSide.Dark,
        _ => WarSide.Light
    };

    // Waves stand in the middle of equal parts of the time: three come at a sixth, a half and five sixths of it.
    public static bool WaveDue(int sent, int waves, int ticks, int allTicks) =>
        sent < waves && ticks >= (long)allTicks * (2 * sent + 1) / (2 * waves);
}
