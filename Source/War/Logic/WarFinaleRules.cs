namespace BeyondOurReach;

// What an ally does in the last battle. Saved by name: append only.
public enum WarJob
{
    None,
    HoldRoad,
    SupplyRun,
    InterceptShips,
    OrbitalFire,
    GroundTroops,
    Sabotage,
    ShuttleAssault,
    CataphractGuard,
    AmbushRoad,
    RaidingParty,
    Warband,
    BloodRite
}

// How reinforcements reach the dark spire.
public enum WarRoute
{
    Road,
    Air
}

// The last battle's arithmetic: who does what, when the enemy comes and how many there are.
public static class WarFinaleRules
{
    // The two things each ally can do. The first is what it does when nobody has told it anything.
    public static (WarJob first, WarJob second) Jobs(WarAlly ally) => ally switch
    {
        WarAlly.Outlanders => (WarJob.HoldRoad, WarJob.SupplyRun),
        WarAlly.Solar => (WarJob.InterceptShips, WarJob.OrbitalFire),
        WarAlly.Kwazaari => (WarJob.GroundTroops, WarJob.Sabotage),
        WarAlly.Empire => (WarJob.ShuttleAssault, WarJob.CataphractGuard),
        WarAlly.Pirates => (WarJob.AmbushRoad, WarJob.RaidingParty),
        WarAlly.Tribals => (WarJob.Warband, WarJob.BloodRite),
        _ => (WarJob.None, WarJob.None)
    };

    public static WarJob JobOr(WarAlly ally, WarJob chosen)
    {
        (WarJob first, WarJob second) = Jobs(ally);
        return chosen == second ? second : first;
    }

    // How many assaults fit into the upload, one every so often and none in its last hours.
    public static int Assaults(int uploadTicks, int everyTicks, int lastGapTicks) => Math.Max(0, (uploadTicks - lastGapTicks) / everyTicks);

    public static bool AssaultDue(int sent, int count, int elapsed, int everyTicks) => sent < count && elapsed >= (long)(sent + 1) * everyTicks;

    // What the colony's storyteller points are multiplied by, for the first assault to the last. Numbers start at 1.
    public static double AssaultStrength(int number, int count, double first, double last, bool ambushed)
    {
        double part = count <= 1 ? 1 : Math.Clamp((number - 1) / (double)(count - 1), 0, 1);
        return (first + (last - first) * part) * (ambushed ? 2 / 3.0 : 1);
    }

    // Reinforcements come by road and by air in turn. A closed route is a gap: the other one isn't used any more often.
    public static WarRoute Route(int number) => number % 2 == 0 ? WarRoute.Road : WarRoute.Air;

    public static bool Closed(WarRoute route, IReadOnlyCollection<WarJob> jobs) => jobs.Contains(route == WarRoute.Road ? WarJob.HoldRoad : WarJob.InterceptShips);

    // How many come at once. At least one, and more as the wrath grows, however weak the colony is.
    public static int Reinforcements(double points, double power, double wrath, double extra) =>
        (int)Math.Round(Math.Max(1, points / power) * (1 + extra * Math.Clamp(wrath / WarRules.Max, 0, 1)), MidpointRounding.AwayFromZero);

    // How much of the enemy's strength is creatures.
    public static double CreatureShare(double wrath, double calm, double furious) => calm + (furious - calm) * Math.Clamp(wrath / WarRules.Max, 0, 1);

    // The garrison left after a strike that failed, as part of a full one: some of the fallen are replaced.
    public static double Garrison(int sent, int standing, double before, double returns)
    {
        if (sent <= 0)
        {
            return before;
        }
        double left = Math.Clamp(standing / (double)sent, 0, 1);
        return before * (left + (1 - left) * returns);
    }

    // The spire's health after sabotage, as a part of its full health. Sabotage alone never brings it down.
    public static double Sabotaged(double health, double part, double least) => Math.Max(Math.Min(health, least), health - part);

    // How hard the strike would be, in a word: 0 fair, 1 hard, 2 brutal.
    public static int Difficulty(double wrath) => wrath < 30 ? 0 : wrath < 70 ? 1 : 2;
}
