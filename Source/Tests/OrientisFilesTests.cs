using System.Runtime.CompilerServices;

namespace BeyondOurReach.Tests;

// Checks of the Orientis files. The game is not referenced here, so facts about its code are asserted against the mod's files.
public class OrientisFilesTests
{
    static readonly string Root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ThisFile())!, "..", ".."));

    static string ThisFile([CallerFilePath] string path = "") => path;

    static string LightPactQuest => File.ReadAllText(Path.Combine(Root, "Source", "Orientis", "LightPactQuest.cs"));

    // In RimWorld 1.7 a burying pawn never calls Building_Grave.TryAcceptThing: the haul job deposits the corpse with a plain
    // container transfer and then notifies the grave through INotifyHauledTo.Notify_HauledTo, where vanilla counts the burying
    // (the CorpsesBuried record). A pact hook anywhere else never fires.
    [Fact]
    public void Bury_pact_counts_on_Notify_HauledTo()
    {
        string quest = LightPactQuest;
        Assert.Contains("nameof(Building_Grave.Notify_HauledTo)", quest);
        Assert.DoesNotContain("nameof(Building_Grave.TryAcceptThing)", quest);
    }
}
