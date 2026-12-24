namespace BeyondOurReach.Tests;

public class WarScheduleTests
{
    const int Day = 60000;

    [Theory]
    [InlineData(1, 0.9, WarAttackKind.None)]
    [InlineData(2, 0.9, WarAttackKind.Hunter)]
    [InlineData(3, 0.1, WarAttackKind.Hunter)]
    [InlineData(3, 0.9, WarAttackKind.Raid)]
    [InlineData(4, 0.9, WarAttackKind.Raid)]
    public void Kind_follows_the_chapter(int chapter, double roll, WarAttackKind kind) =>
        Assert.Equal(kind, WarSchedule.KindFor(chapter, true, roll, 0.25));

    [Fact]
    public void Kind_is_none_without_big_threats() =>
        Assert.Equal(WarAttackKind.None, WarSchedule.KindFor(4, false, 0.9, 0.25));

    [Fact]
    public void Days_shorten_with_wrath()
    {
        Assert.Equal(25, WarSchedule.Days(25, 20, 0), 9);
        Assert.Equal(22.5, WarSchedule.Days(25, 20, 50), 9);
        Assert.Equal(20, WarSchedule.Days(25, 20, 100), 9);
        Assert.Equal(20, WarSchedule.Days(25, 20, 150), 9);
    }

    [Fact]
    public void Size_grows_only_from_chapter_four()
    {
        Assert.Equal(1, WarSchedule.SizeFactor(3, 100, 0.6), 9);
        Assert.Equal(1.6, WarSchedule.SizeFactor(4, 100, 0.6), 9);
        Assert.Equal(1.3, WarSchedule.SizeFactor(4, 50, 0.6), 9);
    }

    [Fact]
    public void Attack_waits_near_a_big_threat()
    {
        Assert.True(WarSchedule.MustWait(10 * Day, 9 * Day, 2 * Day, 0, 3));
        Assert.False(WarSchedule.MustWait(12 * Day, 9 * Day, 2 * Day, 0, 3));
        Assert.False(WarSchedule.MustWait(1 * Day, -1, 2 * Day, 0, 3));
    }

    [Fact]
    public void Attack_waits_only_so_often() =>
        Assert.False(WarSchedule.MustWait(10 * Day, 9 * Day, 2 * Day, 3, 3));

    [Theory]
    [InlineData(10, 5, true)]
    [InlineData(10, 4, false)]
    [InlineData(1, 1, true)]
    [InlineData(1, 0, false)]
    [InlineData(0, 0, false)]
    public void Outcome_half_stopped_is_beaten(int sent, int stopped, bool beaten) =>
        Assert.Equal(beaten, WarSchedule.Beaten(sent, stopped));

    [Theory]
    [InlineData(-3, 0)]
    [InlineData(1.9, 0)]
    [InlineData(2, 1)]
    [InlineData(6.9, 1)]
    [InlineData(7, 2)]
    [InlineData(14.9, 2)]
    [InlineData(15, 3)]
    [InlineData(40, 3)]
    public void When_is_only_ever_rough(double days, int rough) => Assert.Equal(rough, WarSchedule.RoughWhen(days));
}
