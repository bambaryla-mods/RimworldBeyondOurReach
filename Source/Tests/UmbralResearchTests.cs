using System.Runtime.CompilerServices;
using System.Xml.Linq;

namespace BeyondOurReach.Tests;

public class UmbralResearchTests
{
    const string Name = "BOR_Research_UmbralOnly";

    static readonly string Root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ThisFile())!, "..", ".."));

    static string ThisFile([CallerFilePath] string path = "") => path;

    static XElement Precept => XDocument.Load(Path.Combine(Root, "Mods", "Ideology", "Defs", "ResearchPrecepts.xml")).Root!
        .Elements("PreceptDef").Single(d => (string?)d.Element("defName") == Name);

    [Fact]
    public void Umbral_ideoligion_holds_it_instead_of_no_research()
    {
        List<string> held = XDocument.Load(Path.Combine(Root, "Mods", "Ideology", "Ideos", "Umbrals.rid")).Descendants("def").Select(d => d.Value).ToList();
        Assert.Single(held, Name);
        Assert.DoesNotContain("Research_None", held);
    }

    [Fact]
    public void It_is_a_research_precept_that_is_never_rolled()
    {
        Assert.Equal("Research", (string?)Precept.Element("issue"));
        Assert.Equal("0", (string?)Precept.Element("selectionWeight"));
    }

    [Fact]
    public void Its_texts_have_Polish()
    {
        XElement polish = XDocument.Load(Path.Combine(Root, "Languages", "Polish", "DefInjected", "PreceptDef", "BOR_Precepts.xml")).Root!;
        Assert.All(new[] { "label", "description", "comps.0.description" }, path => Assert.False(string.IsNullOrWhiteSpace((string?)polish.Element(Name + "." + path)), path));
    }
}
