using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace BeyondOurReach;

// The condenser's Neutro tab: a radar the player sweeps with the cursor while a colonist scans at the console.
// The radar runs only while that colonist is at work, the condenser has power and the game is not paused; its clock
// advances on repaint events alone, so a paused game freezes a ping where it is.
public class ITab_NeutroScan : BorTab
{
    private const float Pad = 12f;
    private const float RadarSize = 360f;
    private const float LineHeight = 24f;
    private const float ButtonHeight = 32f;
    private const float HelpSize = 20f;
    private const float SweepSeconds = 3f;
    private const float LostFlashSeconds = 0.4f;
    private const float LostFlashRadius = 0.08f;

    private static readonly Color DiscFill = new(0.04f, 0.09f, 0.07f, 1f);
    private static readonly Color GridLine = new(0.2f, 0.55f, 0.4f, 0.45f);
    private static readonly Color Sweep = new(0.35f, 1f, 0.6f, 0.7f);
    private static readonly Color RingGrow = new(0.35f, 0.9f, 1f, 1f);
    private static readonly Color RingShrink = new(1f, 0.75f, 0.25f, 1f);
    private static readonly Color LostFlash = new(1f, 0.2f, 0.2f, 1f);

    public ITab_NeutroScan()
    {
        labelKey = "BOR_TabNeutro";
    }

    // Sized on every open: the skin's title height and the hint's wrapped height are not known at construction.
    protected override void UpdateSize()
    {
        size = new Vector2(RadarSize + Pad * 2f, Pad + LineHeight + HintHeight() + Pad + RadarSize + Pad + ButtonHeight + Pad + TitleHeight);
        base.UpdateSize();
    }

    private static float HintHeight()
    {
        Text.Font = GameFont.Small;
        return Mathf.Max(LineHeight, Text.CalcHeight("BOR_Neutro_Hint".Translate().Resolve(), RadarSize));
    }

    private CompNeutroCondenser? Comp => SelThing?.TryGetComp<CompNeutroCondenser>();

    public override bool IsVisible => Comp != null;

    protected override void Contents(Rect rect)
    {
        CompNeutroCondenser? comp = Comp;
        if (comp == null)
        {
            return;
        }
        comp.TabHeartbeat();
        BorSkin skin = BorSkin.Current;
        float x = rect.x + Pad;
        float y = rect.y + Pad;
        float width = rect.width - Pad * 2f;

        Pawn? scanner = comp.ActiveScanner;
        Text.Font = GameFont.Small;
        string status = comp.HasDeposit
            ? "BOR_Neutro_DepositLeft".Translate(comp.DepositLeft.ToString("N0"), comp.DepositSize.ToString("N0")).Resolve()
            : scanner != null
                ? "BOR_Neutro_Scanning".Translate(scanner.LabelShort).Resolve()
                : "BOR_Neutro_NoDeposit".Translate().Resolve();
        Rect help = HelpRect(rect);
        Widgets.Label(new Rect(x, y, help.x - x - 4f, LineHeight), status);
        DrawHelp(help, skin);
        GUI.color = skin.TextDim;
        float hintHeight = HintHeight();
        Widgets.Label(new Rect(x, y + LineHeight, width, hintHeight), "BOR_Neutro_Hint".Translate().Resolve());
        GUI.color = Color.white;
        y += LineHeight + hintHeight + Pad;

        Rect radarRect = new(x + (width - RadarSize) / 2f, y, RadarSize, RadarSize);
        DrawRadar(comp, radarRect);
        y += RadarSize + Pad;

        Rect button = new(x, y, width, ButtonHeight);
        if (comp.HasDeposit)
        {
            if (skin.Button(button, "BOR_Neutro_Abandon".Translate(), tone: BorTone.Bad))
            {
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    "BOR_Neutro_AbandonConfirm".Translate(comp.DepositLeft.ToString("N0")), comp.AbandonDeposit, destructive: true));
            }
        }
        else
        {
            string? blocked = scanner != null ? null
                : !comp.Powered ? "BOR_Neutro_Unpowered".Translate().Resolve()
                : !comp.HasStorage ? "BOR_Neutro_NeedTank".Translate().Resolve()
                : null;
            if (skin.Button(button, "BOR_Neutro_Detect".Translate(), active: scanner == null && blocked == null))
            {
                OpenScannerMenu(comp);
            }
            if (blocked != null)
            {
                TooltipHandler.TipRegion(button, blocked);
            }
        }
    }

    // Top right of the status line. Without a themed title bar the vanilla close button sits in that corner of the
    // content, so the help mark moves left of it.
    private static Rect HelpRect(Rect content)
    {
        float right = content.xMax - Pad - (TitleHeight <= 0f ? HelpSize + 4f : 0f);
        return new Rect(right - HelpSize, content.y + Pad + (LineHeight - HelpSize) / 2f, HelpSize, HelpSize);
    }

    private static void DrawHelp(Rect help, BorSkin skin)
    {
        bool over = Mouse.IsOver(help);
        Color color = over ? Color.white : skin.TextDim;
        DrawCircle(help.center, HelpSize / 2f, color, 1f);
        GUI.color = color;
        Text.Anchor = TextAnchor.MiddleCenter;
        Widgets.Label(help, "?");
        Text.Anchor = TextAnchor.UpperLeft;
        GUI.color = Color.white;
        TooltipHandler.TipRegion(help, "BOR_Neutro_HelpTip".Translate());
    }

    private void DrawRadar(CompNeutroCondenser comp, Rect rect)
    {
        Vector2 center = rect.center;
        float radius = rect.width / 2f;
        DrawDisc(center, radius, DiscFill);
        for (int i = 1; i <= 3; i++)
        {
            DrawCircle(center, radius * i / 3f, GridLine, 1f);
        }
        Widgets.DrawLine(new Vector2(center.x - radius, center.y), new Vector2(center.x + radius, center.y), GridLine, 1f);
        Widgets.DrawLine(new Vector2(center.x, center.y - radius), new Vector2(center.x, center.y + radius), GridLine, 1f);

        NeutroRadar? radar = comp.Radar;
        string? reason = null;
        if (comp.HasDeposit)
        {
            reason = "BOR_Neutro_Locked".Translate().Resolve();
        }
        else if (!comp.Powered)
        {
            reason = "BOR_Neutro_Unpowered".Translate().Resolve();
        }
        else if (!comp.ScannerAtConsole || radar == null)
        {
            reason = comp.ActiveScanner != null ? "BOR_Neutro_WaitingForPawn".Translate().Resolve() : null;
        }
        else if (Find.TickManager.Paused)
        {
            reason = "BOR_Neutro_Paused".Translate().Resolve();
        }
        bool active = reason == null && radar != null && comp.ScannerAtConsole;

        // Whenever the radar stops (paused, no power, the scanner gone), any ping is cancelled and the hidden deposits
        // move, so a pause never shows where a ring was.
        if (!active)
        {
            radar?.Stop();
        }
        if (active && radar != null && Event.current.type == EventType.Repaint)
        {
            Vector2 offset = (Event.current.mousePosition - center) / radius;
            Vector2? cursor = offset.magnitude <= 1f ? offset : null;
            Handle(comp, radar, radar.Update(Mathf.Min(Time.unscaledDeltaTime, 0.1f), cursor));
        }

        if (active && radar!.Recalibrating)
        {
            reason = "BOR_Neutro_Recalibrating".Translate().Resolve();
        }
        else if (active)
        {
            float angle = Time.realtimeSinceStartup % SweepSeconds / SweepSeconds * 2f * Mathf.PI;
            Widgets.DrawLine(center, center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, Sweep, 2f);
        }
        if (active)
        {
            if (radar!.CurrentRingRadius > 0f)
            {
                DrawCircle(center + radar.PingCenter * radius, radar.CurrentRingRadius * radius, radar.Shrinking ? RingShrink : RingGrow, 2f);
            }
            if (radar.LastLostPos != null && radar.SinceLost < LostFlashSeconds)
            {
                Color flash = LostFlash;
                flash.a = 1f - radar.SinceLost / LostFlashSeconds;
                DrawDisc(center + radar.LastLostPos.Value * radius, LostFlashRadius * radius, flash);
            }
        }
        if (reason != null)
        {
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(rect, reason);
            Text.Anchor = TextAnchor.UpperLeft;
        }
    }

    private static void Handle(CompNeutroCondenser comp, NeutroRadar radar, RadarEvent result)
    {
        switch (result)
        {
            case RadarEvent.PingStarted:
                BOR_NeutroDefOf.BOR_NeutroPing.PlayOneShotOnCamera();
                break;
            case RadarEvent.Lost:
                BOR_NeutroDefOf.BOR_NeutroLost.PlayOneShotOnCamera();
                break;
            case RadarEvent.Found:
                BOR_NeutroDefOf.BOR_NeutroFound.PlayOneShotOnCamera();
                comp.SetDeposit(radar.LastFoundSize);
                Messages.Message("BOR_Neutro_Found".Translate(comp.parent.LabelCap, radar.LastFoundSize.ToString("N0")), comp.parent,
                    MessageTypeDefOf.PositiveEvent);
                break;
        }
    }

    private static void OpenScannerMenu(CompNeutroCondenser comp)
    {
        Thing condenser = comp.parent;
        List<Pawn> pawns = condenser.Map.mapPawns.FreeColonistsSpawned
            .OrderByDescending(p => comp.CanScan(p).Accepted)
            .ThenByDescending(CompNeutroCondenser.ScanSkill)
            .ToList();
        List<FloatMenuOption> options = new();
        foreach (Pawn pawn in pawns)
        {
            int intellectual = pawn.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 0;
            int mining = pawn.skills?.GetSkill(SkillDefOf.Mining)?.Level ?? 0;
            string label = "BOR_Neutro_ScannerOption".Translate(pawn.LabelShort, intellectual, mining);
            AcceptanceReport report = comp.CanScan(pawn);
            if (!report.Accepted)
            {
                options.Add(new FloatMenuOption(label + ": " + report.Reason, null));
                continue;
            }
            options.Add(new FloatMenuOption(label, () =>
            {
                Job job = JobMaker.MakeJob(BOR_NeutroDefOf.BOR_NeutroScan, condenser);
                pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            }));
        }
        if (options.Count == 0)
        {
            options.Add(new FloatMenuOption("BOR_Neutro_NoScanners".Translate(), null));
        }
        Find.WindowStack.Add(new FloatMenu(options));
    }

    private static void DrawCircle(Vector2 center, float radius, Color color, float width)
    {
        int segments = Mathf.Clamp(Mathf.CeilToInt(radius / 3f), 16, 96);
        Vector2 previous = center + new Vector2(radius, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float angle = i * 2f * Mathf.PI / segments;
            Vector2 next = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            Widgets.DrawLine(previous, next, color, width);
            previous = next;
        }
    }

    // Filled by horizontal strips, two pixels apart.
    private static void DrawDisc(Vector2 center, float radius, Color color)
    {
        for (float dy = -radius; dy < radius; dy += 2f)
        {
            float half = Mathf.Sqrt(Mathf.Max(0f, radius * radius - (dy + 1f) * (dy + 1f)));
            Widgets.DrawBoxSolid(new Rect(center.x - half, center.y + dy, half * 2f, 2f), color);
        }
    }
}
