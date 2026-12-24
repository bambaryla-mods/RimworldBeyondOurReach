namespace BeyondOurReach.Tests;

public class WarRulesTests
{
    static readonly float[] Dark = [0f, 15f, 35f, 60f, 100f];

    [Theory]
    [InlineData(0f, 1)]
    [InlineData(14.9f, 1)]
    [InlineData(15f, 2)]
    [InlineData(35f, 3)]
    [InlineData(60f, 4)]
    public void Chapter_opens_at_its_threshold(float wrath, int chapter) =>
        Assert.Equal(chapter, WarRules.Chapter(wrath, Dark, 1, 4));

    [Fact]
    public void Chapter_never_closes() => Assert.Equal(3, WarRules.Chapter(3f, Dark, 3, 4));

    [Fact]
    public void Chapter_stops_at_the_last_built()
    {
        Assert.Equal(4, WarRules.Chapter(100f, Dark, 4, 4));
        Assert.Equal(5, WarRules.Chapter(100f, Dark, 4, 5));
    }

    [Fact]
    public void Marks_show_only_passed_thresholds()
    {
        Assert.Empty(WarRules.PassedMarks(Dark, 1));
        Assert.Equal([15f, 35f], WarRules.PassedMarks(Dark, 3));
    }

    [Fact]
    public void Values_stay_on_the_bar()
    {
        Assert.Equal(0f, WarRules.Clamp(-4f));
        Assert.Equal(100f, WarRules.Clamp(104f));
        Assert.Equal(42f, WarRules.Clamp(42f));
    }

    [Fact]
    public void Offer_dark_needs_umbral_and_ultimate_pact()
    {
        Assert.True(WarRules.Qualifies(WarSide.Dark, 1, true, 0, 3));
        Assert.False(WarRules.Qualifies(WarSide.Dark, 0, true, 9, 3));
        Assert.False(WarRules.Qualifies(WarSide.Dark, 1, false, 9, 3));
    }

    [Fact]
    public void Offer_light_needs_three_pacts()
    {
        Assert.True(WarRules.Qualifies(WarSide.Light, 0, false, 3, 3));
        Assert.False(WarRules.Qualifies(WarSide.Light, 5, true, 2, 3));
    }

    [Fact]
    public void Offer_needs_a_path() => Assert.False(WarRules.Qualifies(WarSide.None, 5, true, 9, 3));
}

public class WarPactValueTests
{
    static readonly WarPactValues Values = new(1f, 2f, -2f, -4f, 1f);

    [Fact]
    public void Pact_value_dark()
    {
        Assert.Equal((1f, 0f), WarRules.PactValue(WarSide.Dark, WarPactKind.Ordinary, Values));
        Assert.Equal((2f, 0f), WarRules.PactValue(WarSide.Dark, WarPactKind.War, Values));
    }

    [Fact]
    public void Pact_value_light()
    {
        Assert.Equal((-2f, 0f), WarRules.PactValue(WarSide.Light, WarPactKind.Ordinary, Values));
        Assert.Equal((-4f, 1f), WarRules.PactValue(WarSide.Light, WarPactKind.War, Values));
    }

    [Fact]
    public void Pact_value_without_a_war_is_zero() =>
        Assert.Equal((0f, 0f), WarRules.PactValue(WarSide.None, WarPactKind.War, Values));
}
