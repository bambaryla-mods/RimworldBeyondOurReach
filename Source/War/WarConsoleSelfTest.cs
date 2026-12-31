#if DEBUG
using RimWorld;
using Verse;

namespace BeyondOurReach;

// Scripted in-game checks of the umbral war console. Run the self-test of GameComponent_SkipGateSelfTest as described
// there and add -borselftestonly=warconsole. Debug builds only.
public static class WarConsoleSelfTest
{
    private static Building_WarConsole console = null!;

    private static GameComponent_War War => GameComponent_War.Instance;

    private static bool InMenu => new Designator_Build(BOR_WarDefOf.BOR_War_Console).Visible;

    private static string? True(bool condition, string failure) => condition ? null : failure;

    private static Building_WarConsole Place(int x, int z, Rot4 rot)
    {
        Thing thing = ThingMaker.MakeThing(BOR_WarDefOf.BOR_War_Console);
        thing.SetFaction(Faction.OfPlayer);
        return (Building_WarConsole)GenSpawn.Spawn(thing, Find.CurrentMap.Center + new IntVec3(x, 0, z), Find.CurrentMap, rot);
    }

    private static Command_Action? Button => console.GetGizmos().OfType<Command_Action>().FirstOrDefault(c => c.defaultLabel == "BOR_War_TabScreen".Translate());

    public static void Add(GameComponent_SkipGateSelfTest t)
    {
        t.ClearGround(12);
        t.Step("", () =>
        {
            Find.ResearchManager.FinishProject(GameComponent_War.Settings.darkResearch!);
            DebugSettings.godMode = false;
            return null;
        });
        t.Step("without a war the console isn't in the build menu", () => True(!InMenu, "it is"));
        t.Step("a Light war opens its screen without a console", () =>
        {
            War.Begin(WarSide.Light);
            return True(Window_War.CanOpen && !InMenu, $"opens {Window_War.CanOpen}, in the menu {InMenu}");
        });
        t.Step("a Dark war has no screen without a console, and offers one to build", () =>
        {
            War.DevForget();
            War.Begin(WarSide.Dark);
            Window_War.Open();
            return True(!Window_War.CanOpen && !Find.WindowStack.IsOpen<Window_War>() && InMenu, $"opens {Window_War.CanOpen}, in the menu {InMenu}");
        });
        t.Step("the console's button opens the screen", () =>
        {
            console = Place(0, 0, Rot4.North);
            if (Button is not { } button)
            {
                return "no button";
            }
            button.action();
            return True(Find.WindowStack.IsOpen<Window_War>(), "closed");
        });
        t.Frames(20);
        t.Shot("warconsole-screen");
        t.Step("", () =>
        {
            console.Destroy();
            return null;
        });
        t.Frames(5);
        t.Step("the screen closes when the last console is lost", () => True(!Find.WindowStack.IsOpen<Window_War>(), "still open"));
        t.Step("", () =>
        {
            console = Place(0, 2, Rot4.North);
            Place(0, -1, Rot4.South);
            Place(-4, 0, Rot4.East);
            Place(4, 0, Rot4.West);
            for (int i = -1; i <= 1; i++)
            {
                GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.Steel), Find.CurrentMap.Center + new IntVec3(i, 0, 3), Find.CurrentMap);
            }
            Find.LetterStack.LettersListForReading.ToList().ForEach(Find.LetterStack.RemoveLetter);
            Find.CameraDriver.SetRootPosAndSize(Find.CurrentMap.Center.ToVector3Shifted(), 11f);
            return null;
        });
        t.Frames(30);
        t.Shot("warconsole");
        t.Step("a console has no button once the war is forgotten", () =>
        {
            War.DevForget();
            return True(Button == null, "it has");
        });
    }
}
#endif
