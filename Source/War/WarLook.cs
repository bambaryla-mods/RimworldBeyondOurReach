using RimWorld;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// What the war's windows share. The look itself is BorSkin's, as in the rest of Beyond Our Reach: the game's own, or the
// side's colour scheme with UI Rethemed.
public static class WarLook
{
    public const float Gap = 8f;
    public const float ButtonHeight = 36f;

    private static BorSkin Skin => BorSkin.Current;

    public static BorUISchemeDef Scheme(WarSide side) => side == WarSide.Light ? BOR_UISchemeDefOf.BOR_UIScheme_Orientis : BOR_UISchemeDefOf.BOR_UIScheme_Tenebral;

    public static Texture2D Emblem(WarSide side) =>
        ContentFinder<Texture2D>.Get(side == WarSide.Light ? "BOR/Things/Factions/OrientisIcon" : "BOR/Things/Factions/UmbralIcon");

    // Longer texts below a heading. The game's plain grey is too dark for more than a line.
    public static Color TextBody => BorSkin.Themed ? Skin.TextDim : new Color(0.78f, 0.78f, 0.78f);

    // Text in favour of the colony's side. Not the skin's good tone: that is red in the Tenebral scheme, as losses are.
    public static readonly Color TextGood = new(0.55f, 0.83f, 0.55f);

    // Never larger than the screen.
    public static Vector2 Fit(float width, float height) => new(Mathf.Min(width, UI.screenWidth), Mathf.Min(height, UI.screenHeight - 40f));

    // ---- Text ----

    public static void Label(Rect rect, string text, Color color, GameFont font = GameFont.Small, TextAnchor anchor = TextAnchor.UpperLeft)
    {
        Text.Font = font;
        Text.Anchor = anchor;
        GUI.color = color;
        Widgets.Label(rect, text);
        GUI.color = Color.white;
        Text.Anchor = TextAnchor.UpperLeft;
        Text.Font = GameFont.Small;
    }

    // "Wrath -6, intel +3": what something changes.
    public static string Amounts(float wrath, float intel)
    {
        List<string> parts = new();
        if (wrath != 0f)
        {
            parts.Add("BOR_War_WrathChange".Translate(Signed(wrath)));
        }
        if (intel != 0f)
        {
            parts.Add("BOR_War_IntelChange".Translate(Signed(intel)));
        }
        return string.Join(", ", parts);
    }

    public static string Signed(float value) => value.ToString("+0.#;-0.#");

    // With a little to spare, or the last letter wraps.
    public static float Width(string text) => Mathf.Ceil(Text.CalcSize(text).x) + 4f;

    public static float Height(string text, float width) => Mathf.Ceil(Text.CalcHeight(text, width));

    // Wrapped text; moves y below it.
    public static void Paragraph(float x, ref float y, float width, string text, Color color)
    {
        float height = Height(text, width);
        Label(new Rect(x, y, width, height), text, color);
        y += height;
    }

    // ---- Controls ----

    public const float GaugeHeight = 58f;

    // A wide bar: its name and value above it, a thin mark at each chapter already opened.
    public static void Gauge(Rect rect, string label, string value, float part, BorTone tone, IEnumerable<float> marks)
    {
        Label(new Rect(rect.x, rect.y, rect.width, 32f), label, Color.white, GameFont.Medium, TextAnchor.LowerLeft);
        Label(new Rect(rect.x, rect.y, rect.width, 32f), value, Color.white, GameFont.Medium, TextAnchor.LowerRight);
        Rect bar = new(rect.x, rect.y + 34f, rect.width, GaugeHeight - 34f);
        Rect inner = bar;
        if (BorSkin.Themed)
        {
            Skin.Bar(bar, Mathf.Clamp01(part), "", tone);
        }
        else
        {
            // As Widgets.FillableBar, in the tone's colour: the game's own bar is always teal.
            inner = bar.ContractedBy(3f);
            Widgets.DrawBoxSolid(bar, Color.black);
            Widgets.DrawBoxSolid(new Rect(inner.x, inner.y, inner.width * Mathf.Clamp01(part), inner.height), Skin.ToneColor(tone));
        }
        foreach (float mark in marks)
        {
            Widgets.DrawBoxSolid(new Rect(inner.x + Mathf.Round(inner.width * mark) - 1f, inner.y, 2f, inner.height), new Color(1f, 1f, 1f, 0.6f));
        }
    }

    // Faded when it can't be used, as in the Pacts tabs.
    public static bool Button(Rect rect, string label, BorTone tone = BorTone.Neutral, bool active = true)
    {
        GUI.color = active ? Color.white : new Color(1f, 1f, 1f, 0.4f);
        bool clicked = Skin.Button(rect, label, active, tone);
        GUI.color = Color.white;
        return clicked && active;
    }

    public static float ButtonWidth(string label) => Mathf.Max(110f, Width(label) + 28f);
}
