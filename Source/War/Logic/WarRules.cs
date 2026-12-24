namespace BeyondOurReach;

// Saved by name: append only.
public enum WarSide
{
    None,
    Dark,
    Light
}

// Saved by name: append only.
public enum WarState
{
    NotOffered,
    Offered,
    Running,
    Upload,
    Won,
    Lost
}

public enum WarPactKind
{
    Ordinary,
    War
}

// What a kept pact is worth, by side.
public readonly record struct WarPactValues(float DarkOrdinary, float DarkWar, float LightOrdinary, float LightWar, float LightWarIntel);

// The rules of the war that are only arithmetic. Nothing under War/Logic may use the game's types: the tests compile
// these files on their own.
public static class WarRules
{
    public const float Max = 100f;

    public static float Clamp(float value) => Math.Clamp(value, 0f, Max);

    // The chapter a value has reached. A chapter never closes again, and none opens past the last one built.
    public static int Chapter(float value, IReadOnlyList<float> thresholds, int reached, int lastBuilt)
    {
        int open = 0;
        while (open < thresholds.Count && value >= thresholds[open])
        {
            open++;
        }
        return Math.Max(reached, Math.Min(open, lastBuilt));
    }

    // The thresholds worth marking on a bar: those of chapters already open. The first one is the start of the bar.
    public static IEnumerable<float> PassedMarks(IReadOnlyList<float> thresholds, int reached) =>
        thresholds.Take(reached).Where(t => t > 0f);

    public static bool Qualifies(WarSide path, int umbrals, bool ultimatePactDone, int keptLightPacts, int pactsNeeded) => path switch
    {
        WarSide.Dark => umbrals > 0 && ultimatePactDone,
        WarSide.Light => keptLightPacts >= pactsNeeded,
        _ => false
    };

    // What a kept pact does to the war, for the side whose pact it was.
    public static (float wrath, float intel) PactValue(WarSide side, WarPactKind kind, WarPactValues values) => (side, kind) switch
    {
        (WarSide.Dark, WarPactKind.Ordinary) => (values.DarkOrdinary, 0f),
        (WarSide.Dark, WarPactKind.War) => (values.DarkWar, 0f),
        (WarSide.Light, WarPactKind.Ordinary) => (values.LightOrdinary, 0f),
        (WarSide.Light, WarPactKind.War) => (values.LightWar, values.LightWarIntel),
        _ => (0f, 0f)
    };
}
