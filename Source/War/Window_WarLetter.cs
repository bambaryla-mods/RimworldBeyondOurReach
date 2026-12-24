using RimWorld;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// A letter of the war, opened: its text, what has to be known before choosing, and the choices along the bottom.
public class Window_WarLetter : BorWindow
{
    private const float Width = 640f;
    private const float BottomGap = 20f;

    // The game's margins, and the title above the text.
    private const float Margins = 36f;
    private const float TitleHeight = 40f;
    private const float PanelPad = 14f;
    private const float Between = 14f;

    private readonly WarSide side;
    private readonly string title;
    private readonly string text;
    private readonly List<(string label, bool main, Action? action)> choices;

    // Only the offer has these: what has to be known before accepting, and what comes after it.
    private readonly (string lead, string terms)? warning;
    private readonly string after;
    private Vector2 scroll;

    public Window_WarLetter(WarSide side, string title, string text, List<(string, bool, Action?)> choices, (string, string)? warning = null, string after = "")
    {
        this.side = side;
        this.title = title;
        this.text = text;
        this.choices = choices;
        this.warning = warning;
        this.after = after;
        forcePause = true;
        absorbInputAroundWindow = true;
        closeOnClickedOutside = false;
        doCloseX = true;
        draggable = true;
    }

    private static BorSkin Skin => BorSkin.Current;

    protected override BorUISchemeDef? Scheme => WarLook.Scheme(side);

    protected override string Title => title;

    public override Vector2 InitialSize => WarLook.Fit(Width, Margins + TitleHeight + TextHeight(Width - Margins) + BottomGap + WarLook.ButtonHeight);

    private static float WarningHeight((string lead, string terms) w, float width) =>
        PanelPad * 2f + WarLook.Height(w.lead, width - PanelPad * 2f) + WarLook.Height(w.terms, width - PanelPad * 2f);

    private float TextHeight(float width) => WarLook.Height(text, width)
        + (warning is { } w ? Between + WarningHeight(w, width) : 0f)
        + (after.Length > 0 ? Between + WarLook.Height(after, width) : 0f);

    protected override void Contents(Rect rect)
    {
        Rect body = new(rect.x, rect.y, rect.width, rect.height - WarLook.ButtonHeight - BottomGap);
        // The window's height is rounded, so allow a pixel.
        if (TextHeight(body.width) <= body.height + 1f)
        {
            Letter(body);
        }
        else
        {
            Rect view = new(0f, 0f, body.width - 16f, TextHeight(body.width - 16f));
            Widgets.BeginScrollView(body, ref scroll, view);
            Letter(view);
            Widgets.EndScrollView();
        }

        // The last choice stands in the corner.
        float x = rect.xMax;
        for (int i = choices.Count - 1; i >= 0; i--)
        {
            (string label, bool main, Action? action) = choices[i];
            float width = WarLook.ButtonWidth(label);
            x -= width;
            if (WarLook.Button(new Rect(x, rect.yMax - WarLook.ButtonHeight, width, WarLook.ButtonHeight), label, main ? BorTone.Good : BorTone.Neutral))
            {
                Close();
                action?.Invoke();
                return;
            }
            x -= WarLook.Gap;
        }
    }

    private void Letter(Rect rect)
    {
        float y = rect.y;
        WarLook.Paragraph(rect.x, ref y, rect.width, text, Color.white);
        if (warning is { } w)
        {
            Rect panel = new(rect.x, y + Between, rect.width, WarningHeight(w, rect.width));
            Skin.Section(panel);
            y = panel.y + PanelPad;
            WarLook.Paragraph(panel.x + PanelPad, ref y, panel.width - PanelPad * 2f, w.lead, Skin.TextWarn);
            WarLook.Paragraph(panel.x + PanelPad, ref y, panel.width - PanelPad * 2f, w.terms, Color.white);
            y = panel.yMax;
        }
        if (after.Length > 0)
        {
            y += Between;
            WarLook.Paragraph(rect.x, ref y, rect.width, after, WarLook.TextBody);
        }
    }
}
