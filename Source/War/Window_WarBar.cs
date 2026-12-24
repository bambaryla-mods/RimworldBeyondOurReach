using UnityEngine;
using Verse;

namespace BeyondOurReach;

// The last battle on one bar, at the top of the screen for as long as there is something to watch. Never in the way of
// the keyboard, can be dragged, and put away until the war screen brings it back.
public class Window_WarBar : BorWindow
{
    private const float Width = 470f;
    private const float Gap = WarLook.Gap;
    private const float TitleHeight = 40f;
    private const float BarHeight = 26f;
    private const float LineHeight = 24f;
    private const float ButtonHeight = 28f;
    private const float Inset = 10f;

    // Below the colonist bar.
    private const float Top = 92f;

    // For this session only: a loaded game shows it again.
    private static bool putAway;

    // Its texts are made anew a few times a second, not every frame.
    private const float RefreshSeconds = 0.2f;
    private float refreshAt = -1f;
    private WarBarInfo? info;

    public Window_WarBar()
    {
        layer = WindowLayer.GameUI;
        doCloseX = true;
        draggable = true;
        closeOnCancel = false;
        closeOnAccept = false;
        closeOnClickedOutside = false;
        absorbInputAroundWindow = false;
        preventCameraMotion = false;
        focusWhenOpened = false;
        soundAppear = null;
        soundClose = null;
        // So the title is there from the first frame.
        info = War.Finale?.Bar();
    }

    private static GameComponent_War War => GameComponent_War.Instance;

    protected override float Margin => Mathf.Min(base.Margin, Inset);

    protected override BorUISchemeDef? Scheme => WarLook.Scheme(War.Side);

    protected override string Title => info?.Title ?? "";

    public override Vector2 InitialSize => WarLook.Fit(Width, Inset * 2f + TitleHeight + BarHeight + LineHeight + ButtonHeight + Gap * 2f + 6f);

    protected override void SetInitialSizeAndPosition()
    {
        base.SetInitialSizeAndPosition();
        windowRect.y = Top;
    }

    // Once a frame: opens it when the battle begins and takes it away when it is over.
    public static void Update(bool wanted)
    {
        Window_WarBar? open = Find.WindowStack.WindowOfType<Window_WarBar>();
        if (!wanted)
        {
            putAway = false;
            open?.Close(false);
        }
        else if (open == null && !putAway)
        {
            Find.WindowStack.Add(new Window_WarBar());
        }
    }

    public static void BringBack() => putAway = false;

    public override void PostClose()
    {
        base.PostClose();
        putAway = War.Finale?.Watched == true;
    }

    public override void WindowUpdate()
    {
        base.WindowUpdate();
        if (Time.realtimeSinceStartup >= refreshAt)
        {
            refreshAt = Time.realtimeSinceStartup + RefreshSeconds;
            info = War.Finale?.Bar() ?? info;
        }
    }

    protected override void Contents(Rect rect)
    {
        if (War.Finale is not { } finale || (info ??= finale.Bar()) is not { } bar)
        {
            return;
        }
        float y = rect.y;
        BorSkin.Current.Bar(new Rect(rect.x, y, rect.width, BarHeight), bar.Part, bar.Value, War.Side == WarSide.Dark ? BorTone.Bad : BorTone.Warn);
        y += BarHeight + 4f;
        float left = WarLook.Width(bar.Left);
        WarLook.Label(new Rect(rect.x, y, left, LineHeight), bar.Left, Color.white, anchor: TextAnchor.MiddleLeft);
        WarLook.Label(new Rect(rect.x + left + Gap, y, rect.width - left - Gap, LineHeight), bar.Right.Truncate(rect.width - left - Gap), WarLook.TextBody, anchor: TextAnchor.MiddleRight);
        y += LineHeight + Gap;
        string show = "BOR_War_Show".Translate();
        float x = rect.x;
        if (WarLook.Button(new Rect(x, y, WarLook.ButtonWidth(show), ButtonHeight), show))
        {
            CameraJumper.TryJumpAndSelect(finale.Look.TryGetPrimaryTarget());
        }
        x += WarLook.ButtonWidth(show) + Gap;
        if (finale is WarStrike { StrikesLeft: > 0 } strike)
        {
            string fire = "BOR_War_Finale_OrbitalFire".Translate(strike.StrikesLeft);
            if (WarLook.Button(new Rect(x, y, WarLook.ButtonWidth(fire), ButtonHeight), fire, BorTone.Good))
            {
                strike.Aim();
            }
        }
        string screen = "BOR_War_TabScreen".Translate();
        float width = WarLook.ButtonWidth(screen);
        if (WarLook.Button(new Rect(rect.xMax - width, y, width, ButtonHeight), screen))
        {
            Window_War.Open();
        }
    }
}
