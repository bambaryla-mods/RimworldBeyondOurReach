namespace BeyondOurReach.Tests;

public class WarMissionRulesTests
{
    static readonly WarCandidate Seeding = new("Seeding", 1);
    static readonly WarCandidate Calling = new("Calling", 2);
    static readonly WarCandidate Harvest = new("Harvest", 3);

    [Fact]
    public void Nothing_to_pick_picks_nothing() =>
        Assert.Null(WarMissionRules.Pick([], null, 1, 0.5));

    [Theory]
    [InlineData(0)]
    [InlineData(0.5)]
    [InlineData(0.999)]
    public void The_last_mission_does_not_come_twice_in_a_row(double roll) =>
        Assert.Equal("Calling", WarMissionRules.Pick([Seeding, Calling], "Seeding", 2, roll));

    [Fact]
    public void The_only_mission_repeats() =>
        Assert.Equal("Seeding", WarMissionRules.Pick([Seeding], "Seeding", 1, 0.5));

    // In chapter 3 the weights are 1, 2 and 3 out of 6.
    [Theory]
    [InlineData(0.0, "Seeding")]
    [InlineData(0.16, "Seeding")]
    [InlineData(0.17, "Calling")]
    [InlineData(0.49, "Calling")]
    [InlineData(0.51, "Harvest")]
    [InlineData(1.0, "Harvest")]
    public void Newer_missions_come_more_often(double roll, string id) =>
        Assert.Equal(id, WarMissionRules.Pick([Seeding, Calling, Harvest], null, 3, roll));

    // However old, a mission can still come: in chapter 4 the first chapter's weighs as much as the second's.
    [Theory]
    [InlineData(0.0, "Seeding")]
    [InlineData(0.24, "Seeding")]
    [InlineData(0.26, "Calling")]
    [InlineData(0.49, "Calling")]
    [InlineData(0.51, "Harvest")]
    public void Old_missions_still_come(double roll, string id) =>
        Assert.Equal(id, WarMissionRules.Pick([Seeding, Calling, Harvest], null, 4, roll));

    [Fact]
    public void The_highest_roll_never_picks_the_last_mission() =>
        Assert.Equal("Calling", WarMissionRules.Pick([Seeding, Calling, Harvest], "Harvest", 3, 1.0));

    [Theory]
    [InlineData(99, 0, false)]
    [InlineData(100, 0, true)]
    [InlineData(100, 1, true)]
    [InlineData(100, 2, false)]
    [InlineData(500, 3, false)]
    public void A_mission_waits_for_room(int now, int open, bool due) =>
        Assert.Equal(due, WarMissionRules.MissionDue(now, 100, open, 2));

    [Theory]
    [InlineData(99, 3, false)]
    [InlineData(100, 3, true)]
    [InlineData(100, 5, true)]
    [InlineData(100, 2, false)]
    public void Allies_are_asked_from_their_chapter_on(int now, int chapter, bool due) =>
        Assert.Equal(due, WarMissionRules.AllyDue(now, 100, chapter, 3));

    static readonly float[] ByChapter = [0.6f, 0.75f, 0.9f, 1.1f];

    [Theory]
    [InlineData(1, 0, 600)]
    [InlineData(1, 100, 900)]
    [InlineData(4, 0, 1100)]
    [InlineData(4, 50, 1375)]
    [InlineData(5, 0, 1100)]
    [InlineData(0, 0, 600)]
    [InlineData(1, -20, 600)]
    [InlineData(1, 250, 900)]
    public void Strength_grows_with_chapter_and_wrath(int chapter, double wrath, double points) =>
        Assert.Equal(points, WarMissionRules.Points(1000, chapter, ByChapter, wrath, 0.5, 1), 1);

    [Fact]
    public void Without_numbers_for_the_chapters_the_games_own_points_hold() =>
        Assert.Equal(1000, WarMissionRules.Points(1000, 3, [], 0, 0.5, 1), 1);

    [Fact]
    public void A_missions_own_strength_counts() =>
        Assert.Equal(300, WarMissionRules.Points(1000, 1, ByChapter, 0, 0.5, 0.5), 1);

    [Theory]
    [InlineData(WarSide.Dark, WarResult.Done, 4, 0, 4, 0)]
    [InlineData(WarSide.Dark, WarResult.Half, 4, 0, 2, 0)]
    [InlineData(WarSide.Dark, WarResult.Undone, 4, 0, 0, 0)]
    [InlineData(WarSide.Light, WarResult.Done, -9, 3, -9, 3)]
    [InlineData(WarSide.Light, WarResult.Half, -9, 3, -4.5, 1.5)]
    [InlineData(WarSide.Light, WarResult.Undone, -9, 3, 4.5, 0)]
    [InlineData(WarSide.Light, WarResult.Undone, 0, 8, 0, 0)]
    [InlineData(WarSide.Light, WarResult.Half, 0, 8, 0, 4)]
    public void A_mission_is_worth_what_came_of_it(WarSide side, WarResult result, float wrath, float intel, float wrathWorth, float intelWorth) =>
        Assert.Equal((wrathWorth, intelWorth), WarMissionRules.Worth(side, result, wrath, intel));

    [Theory]
    [InlineData(WarAlly.None, WarSide.None)]
    [InlineData(WarAlly.Outlanders, WarSide.Light)]
    [InlineData(WarAlly.Solar, WarSide.Light)]
    [InlineData(WarAlly.Kwazaari, WarSide.Light)]
    [InlineData(WarAlly.Empire, WarSide.Light)]
    [InlineData(WarAlly.Pirates, WarSide.Dark)]
    [InlineData(WarAlly.Tribals, WarSide.Dark)]
    public void Each_ally_has_a_side(WarAlly ally, WarSide side) => Assert.Equal(side, WarMissionRules.SideOf(ally));

    [Theory]
    [InlineData(0, 19999, false)]
    [InlineData(0, 20000, true)]
    [InlineData(1, 59999, false)]
    [InlineData(1, 60000, true)]
    [InlineData(2, 100000, true)]
    [InlineData(3, 120000, false)]
    public void Waves_are_spread_over_the_time(int sent, int ticks, bool due) =>
        Assert.Equal(due, WarMissionRules.WaveDue(sent, 3, ticks, 120000));

    [Theory]
    [InlineData(0, 2, 24999, false)]
    [InlineData(0, 2, 25000, true)]
    [InlineData(1, 2, 74999, false)]
    [InlineData(1, 2, 75000, true)]
    [InlineData(2, 2, 100000, false)]
    [InlineData(0, 0, 100000, false)]
    public void Two_waves_come_at_the_quarters_and_none_never(int sent, int waves, int ticks, bool due) =>
        Assert.Equal(due, WarMissionRules.WaveDue(sent, waves, ticks, 100000));

    [Fact]
    public void Without_any_time_every_wave_comes_at_once() => Assert.True(WarMissionRules.WaveDue(1, 2, 0, 0));

    [Fact]
    public void A_single_wave_comes_halfway()
    {
        Assert.False(WarMissionRules.WaveDue(0, 1, 2499, 5000));
        Assert.True(WarMissionRules.WaveDue(0, 1, 2500, 5000));
    }
}
