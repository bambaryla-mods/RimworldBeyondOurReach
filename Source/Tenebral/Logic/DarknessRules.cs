namespace BeyondOurReach;

// The arithmetic of the darkness need, free of game types so the tests can run it.
public static class DarknessRules
{
    // How many stages have started after this many days without a new part; 0 while the pawn is still satisfied.
    public static int Stage(float days, IReadOnlyList<float> from)
    {
        int stage = 0;
        while (stage < from.Count && days >= from[stage])
        {
            stage++;
        }
        return stage;
    }

    // The first stage whose pain alone downs a pawn who goes down at this much pain, or 0 when none does.
    public static int DowningStage(float painShockThreshold, IReadOnlyList<float> pain)
    {
        for (int i = 0; i < pain.Count; i++)
        {
            if (pain[i] >= painShockThreshold)
            {
                return i + 1;
            }
        }
        return 0;
    }

    // The need bar: full at a new part, empty when the first stage starts.
    public static float Level(float days, float fullDays) => Math.Clamp(1f - days / fullDays, 0f, 1f);
}
