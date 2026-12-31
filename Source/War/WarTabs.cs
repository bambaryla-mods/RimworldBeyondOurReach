using RimWorld;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// A strip at the bottom of the dark mirror's and the blessing bench's Pacts tab: the offer while it waits, then the war
// screen at the bench. The mirror shows the way to a war console instead, until there is one. Nothing otherwise. The tab grows by the strip, so its own contents keep their room.
public static class WarTabs
{
    private const float StripHeight = 40f;
    private const float Gap = 8f;

    // As ITab_DarkPacts: room left for the inspect pane, the bottom bar and a margin at the top of the screen.
    private const float ScreenReserve = 280f;

    private static bool Shows(WarSide side)
    {
        GameComponent_War war = GameComponent_War.Instance;
        return war.Side == side && war.State is not WarState.NotOffered
            && (side == WarSide.Light || war.State == WarState.Offered || (war.InProgress && WarConsole.Missing));
    }

    public static void Grow(ref Vector2 size, WarSide side)
    {
        if (Shows(side))
        {
            // Grows only as far as the screen allows; the tab's own list gives up the rest and scrolls.
            size.y = Mathf.Min(size.y + StripHeight + Gap, Mathf.Max(size.y, UI.screenHeight - ScreenReserve));
        }
    }

    public static void Strip(ref Rect rect, WarSide side)
    {
        if (!Shows(side))
        {
            return;
        }
        GameComponent_War war = GameComponent_War.Instance;
        Rect strip = new(rect.x + Gap, rect.yMax - StripHeight - Gap / 2f, rect.width - Gap * 2f, StripHeight);
        rect.height -= StripHeight + Gap;
        bool offered = war.State == WarState.Offered;
        bool build = !offered && WarConsole.Missing;
        bool clicked = WarLook.Button(strip, "", offered || build ? BorTone.Warn : BorTone.Neutral);
        GUI.DrawTexture(new Rect(strip.x + 8f, strip.y + 5f, strip.height - 10f, strip.height - 10f), WarLook.Emblem(side));
        Rect text = new(strip.x + strip.height + 8f, strip.y, strip.width - strip.height - 20f, strip.height);
        WarLook.Label(text, (offered ? "BOR_War_TabOffer" : build ? "BOR_War_TabConsole" : "BOR_War_TabScreen").Translate(), Color.white, anchor: TextAnchor.MiddleLeft);
        if (!offered && !build)
        {
            WarLook.Label(text, GameComponent_War.ChapterName(war.Chapter), Color.white, anchor: TextAnchor.MiddleRight);
        }
        if (clicked)
        {
            if (offered)
            {
                war.OpenOffer();
            }
            else if (build)
            {
                WarConsole.Place();
            }
            else
            {
                Window_War.Open();
            }
        }
    }
}
