namespace BeyondOurReach;

// Saved by name: append only.
public enum WarAttackKind
{
    None,
    Omen,
    Hunter,
    Raid
}

// When the enemy comes, as what, and how many. The chapter decides the kind; wrath decides size and frequency.
public static class WarSchedule
{
    // Omens have their own clock, so they are not in here.
    public static WarAttackKind KindFor(int chapter, bool bigThreats, double roll, double hunterChance)
    {
        if (!bigThreats || chapter < 2)
        {
            return WarAttackKind.None;
        }
        return chapter == 2 || roll < hunterChance ? WarAttackKind.Hunter : WarAttackKind.Raid;
    }

    // Days between attacks, from the calm end at no wrath to the furious end at full wrath.
    public static double Days(double calm, double furious, double wrath) =>
        calm + (furious - calm) * Math.Clamp(wrath / WarRules.Max, 0, 1);

    // What storyteller points are multiplied by.
    public static double SizeFactor(int chapter, double wrath, double maxExtra) =>
        chapter < 4 ? 1 : 1 + maxExtra * Math.Clamp(wrath / WarRules.Max, 0, 1);

    // Whether to put an attack off because another big threat came recently. Only so many times, or a hard storyteller
    // would hold the war up for good. A negative tick means there never was one.
    public static bool MustWait(int now, int lastBigThreat, int gapTicks, int waits, int maxWaits) =>
        waits < maxWaits && lastBigThreat >= 0 && now - lastBigThreat < gapTicks;

    // An attack is beaten when at least half of those sent were killed, downed or caught.
    public static bool Beaten(int sent, int stopped) => sent > 0 && stopped * 2 >= sent;

    // How the war screen says when the next attack comes: 0 any day now, 1 within days, 2 within weeks, 3 not for a while.
    // Never the exact time.
    public static int RoughWhen(double daysLeft) => daysLeft < 2 ? 0 : daysLeft < 7 ? 1 : daysLeft < 15 ? 2 : 3;
}
