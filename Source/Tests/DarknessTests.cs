using System.Globalization;
using System.Runtime.CompilerServices;
using System.Xml.Linq;

namespace BeyondOurReach.Tests;

public class DarknessTests
{
    static readonly float[] From = [15f, 30f, 45f, 60f];

    static string ThisFile([CallerFilePath] string path = "") => path;

    static XElement Def(string file) => XDocument.Load(Path.Combine(Path.GetDirectoryName(ThisFile())!, "..", "..", "Common", "Defs", file)).Root!.Elements().Single();

    static float[] Values(IEnumerable<XElement> elements) => [.. elements.Select(e => float.Parse(e.Value, CultureInfo.InvariantCulture))];

    [Theory]
    [InlineData(0f, 0)]
    [InlineData(14.9f, 0)]
    [InlineData(15f, 1)]
    [InlineData(30f, 2)]
    [InlineData(45f, 3)]
    [InlineData(60f, 4)]
    [InlineData(500f, 4)]
    public void Stage_starts_on_its_day(float days, int stage) => Assert.Equal(stage, DarknessRules.Stage(days, From));

    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(7.5f, 0.5f)]
    [InlineData(15f, 0f)]
    [InlineData(90f, 0f)]
    public void Bar_runs_out_when_the_first_stage_starts(float days, float level) => Assert.Equal(level, DarknessRules.Level(days, From[0]));

    [Theory]
    [InlineData(0.8f, 0)]
    [InlineData(0.51f, 0)]
    [InlineData(0.5f, 4)]
    [InlineData(0.3f, 3)]
    [InlineData(0.01f, 1)]
    public void Pain_downs_from_the_first_stage_that_reaches_the_threshold(float threshold, int stage) =>
        Assert.Equal(stage, DarknessRules.DowningStage(threshold, [0.05f, 0.15f, 0.35f, 0.5f]));

    // The need, the pain and the mood each have their own def; a stage missing from one would be read out of range.
    [Fact]
    public void Defs_agree_on_the_stages()
    {
        Assert.Equal(From, Values(Def("NeedDefs/DarknessNeed.xml").Descendants("stageDays").Single().Elements()));
        XElement hediff = Def("HediffDefs/Hediffs_Darkness.xml");
        Assert.Equal([1f, 2f, 3f, 4f], Values(hediff.Descendants("minSeverity").Where(e => e.Parent!.Name == "li")));
        Assert.Equal([0.05f, 0.15f, 0.35f, 0.5f], Values(hediff.Descendants("painOffset")));
        Assert.Equal([-5f, -15f, -30f, -50f], Values(Def("ThoughtDefs/DarknessNeed.xml").Descendants("baseMoodEffect")));
    }
}
