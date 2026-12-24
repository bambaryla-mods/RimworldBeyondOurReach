using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace BeyondOurReach;

// How the game ends when the war is won: the screen goes white, then the credits, as with the ship. The save can be played
// on after them.
public static class WarEnding
{
    // As ShipCountdown.
    private const float FadeSeconds = 7.2f;

    // In real time, and not saved: after loading, the credits come at once.
    private static float until;

    public static void Fade()
    {
        until = Time.realtimeSinceStartup + FadeSeconds;
        SoundDefOf.PsychicPulseGlobal.PlayOneShotOnCamera();
        ScreenFader.StartFade(Color.white, FadeSeconds);
    }

    // A game loaded during the fade would stay white.
    public static void GameLoaded()
    {
        if (!FadeDone())
        {
            ScreenFader.SetColor(Color.clear);
        }
        until = 0f;
    }

    public static bool FadeDone() => Time.realtimeSinceStartup >= until;

    public static void ShowCredits(WarSide side)
    {
        List<Pawn> colony = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.ToList();
        string names = string.Join("\n", colony.Where(p => !p.IsQuestLodger()).Select(p => "   " + p.LabelCap));
        // All of them stay where they are, so the game's own list of those left behind has to stay empty.
        GameVictoryUtility.ShowCredits(GameVictoryUtility.MakeEndCredits(("BOR_War_Finale_CreditsIntro_" + side).Translate(), ("BOR_War_Finale_CreditsEnding_" + side).Translate(),
            names, "BOR_War_Finale_CreditsColony", colony), SongDefOf.EndCreditsSong);
    }
}
