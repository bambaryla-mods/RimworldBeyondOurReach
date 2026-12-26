using BeyondOurReach;

namespace BeyondOurReach.Tests;

public class WarFinaleRulesTests
{
    const int Hour = 2500;

    static IEnumerable<WarAlly> Allies => Enum.GetValues<WarAlly>().Where(a => a != WarAlly.None);

    [Fact]
    public void Every_ally_has_two_jobs_of_its_own()
    {
        List<WarJob> jobs = Allies.Select(WarFinaleRules.Jobs).SelectMany(j => new[] { j.first, j.second }).ToList();
        Assert.Equal(12, jobs.Distinct().Count());
        Assert.DoesNotContain(WarJob.None, jobs);
        Assert.Equal(Enum.GetValues<WarJob>().Length - 1, jobs.Count);
    }

    [Fact]
    public void A_job_that_is_not_theirs_becomes_their_first()
    {
        Assert.Equal(WarJob.SupplyRun, WarFinaleRules.JobOr(WarAlly.Outlanders, WarJob.SupplyRun));
        Assert.Equal(WarJob.HoldRoad, WarFinaleRules.JobOr(WarAlly.Outlanders, WarJob.None));
        Assert.Equal(WarJob.InterceptShips, WarFinaleRules.JobOr(WarAlly.Solar, WarJob.HoldRoad));
    }

    [Theory]
    [InlineData(72, 7)]
    [InlineData(60, 5)]
    [InlineData(12, 1)]
    [InlineData(11, 0)]
    public void Assaults_leave_the_last_hours_alone(int hours, int assaults) =>
        Assert.Equal(assaults, WarFinaleRules.Assaults(hours * Hour, 10 * Hour, 2 * Hour));

    [Fact]
    public void Assaults_are_due_every_ten_hours()
    {
        Assert.False(WarFinaleRules.AssaultDue(0, 7, 10 * Hour - 1, 10 * Hour));
        Assert.True(WarFinaleRules.AssaultDue(0, 7, 10 * Hour, 10 * Hour));
        Assert.False(WarFinaleRules.AssaultDue(1, 7, 10 * Hour, 10 * Hour));
        Assert.True(WarFinaleRules.AssaultDue(6, 7, 70 * Hour, 10 * Hour));
        Assert.False(WarFinaleRules.AssaultDue(7, 7, 200 * Hour, 10 * Hour));
    }

    [Fact]
    public void Assaults_grow_to_the_last()
    {
        Assert.Equal(0.6, WarFinaleRules.AssaultStrength(1, 7, 0.6, 1, false), 6);
        Assert.Equal(0.8, WarFinaleRules.AssaultStrength(4, 7, 0.6, 1, false), 6);
        Assert.Equal(1, WarFinaleRules.AssaultStrength(7, 7, 0.6, 1, false), 6);
        Assert.Equal(2 / 3.0, WarFinaleRules.AssaultStrength(7, 7, 0.6, 1, true), 6);
        Assert.Equal(1, WarFinaleRules.AssaultStrength(1, 1, 0.6, 1, false), 6);
    }

    [Fact]
    public void Reinforcements_take_the_road_and_the_air_in_turn()
    {
        Assert.Equal([WarRoute.Road, WarRoute.Air, WarRoute.Road, WarRoute.Air], Enumerable.Range(0, 4).Select(WarFinaleRules.Route));
    }

    [Fact]
    public void Each_route_has_one_job_that_closes_it()
    {
        Assert.True(WarFinaleRules.Closed(WarRoute.Road, [WarJob.HoldRoad]));
        Assert.False(WarFinaleRules.Closed(WarRoute.Air, [WarJob.HoldRoad]));
        Assert.True(WarFinaleRules.Closed(WarRoute.Air, [WarJob.Sabotage, WarJob.InterceptShips]));
        Assert.False(WarFinaleRules.Closed(WarRoute.Road, [WarJob.InterceptShips]));
        Assert.False(WarFinaleRules.Closed(WarRoute.Road, []));
    }

    // An Umbral is worth 1000, and they get a tenth of the storyteller's points.
    [Theory]
    [InlineData(1000, 0, 1)]
    [InlineData(1000, 49, 1)]
    [InlineData(1000, 100, 2)]
    [InlineData(5000, 0, 1)]
    [InlineData(5000, 100, 2)]
    [InlineData(10000, 0, 1)]
    [InlineData(20000, 0, 2)]
    [InlineData(20000, 100, 4)]
    [InlineData(20000, 300, 4)]
    public void Reinforcements_grow_with_wrath(double threat, double wrath, int count) => Assert.Equal(count, WarFinaleRules.Reinforcements(threat * 0.1, 1000, wrath, 1));

    [Fact]
    public void Creatures_are_a_third_to_a_half()
    {
        Assert.Equal(1 / 3.0, WarFinaleRules.CreatureShare(0, 1 / 3.0, 0.5), 6);
        Assert.Equal(0.5, WarFinaleRules.CreatureShare(100, 1 / 3.0, 0.5), 6);
        Assert.Equal(0.5, WarFinaleRules.CreatureShare(300, 1 / 3.0, 0.5), 6);
    }

    [Fact]
    public void Half_of_the_fallen_are_replaced()
    {
        Assert.Equal(0.7, WarFinaleRules.Garrison(10, 4, 1, 0.5), 6);
        Assert.Equal(1, WarFinaleRules.Garrison(10, 10, 1, 0.5), 6);
        // A weakened one can't grow past what it was.
        Assert.Equal(0.35, WarFinaleRules.Garrison(10, 4, 0.5, 0.5), 6);
        Assert.Equal(0.7, WarFinaleRules.Garrison(0, 0, 0.7, 0.5), 6);
        Assert.Equal(1, WarFinaleRules.Garrison(10, 14, 1, 0.5), 6);
    }

    [Fact]
    public void Sabotage_never_takes_the_last_of_the_spire()
    {
        Assert.Equal(0.75, WarFinaleRules.Sabotaged(1, 0.25, 0.1), 6);
        Assert.Equal(0.1, WarFinaleRules.Sabotaged(0.2, 0.25, 0.1), 6);
        Assert.Equal(0.05, WarFinaleRules.Sabotaged(0.05, 0.25, 0.1), 6);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(29.9, 0)]
    [InlineData(30, 1)]
    [InlineData(69.9, 1)]
    [InlineData(70, 2)]
    [InlineData(100, 2)]
    public void Wrath_makes_the_fight_harder(double wrath, int difficulty) => Assert.Equal(difficulty, WarFinaleRules.Difficulty(wrath));
}
