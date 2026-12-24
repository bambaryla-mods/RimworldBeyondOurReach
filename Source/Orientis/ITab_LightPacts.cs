using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// The blessing bench's Pacts tab: the pact of the light under way, then the touch of the holy and every light pact
// research, ready ones first.
public class ITab_LightPacts : BorTab
{
    private const float Pad = 10f;
    private const float Gap = 6f;
    private const float RowHeight = 52f;
    private const float IconSize = 40f;
    private const float RightColumn = 170f;
    private const float ButtonHeight = 28f;

    private Vector2 scroll;

    // The rows and why each is blocked scan quests and pawns, so they are rebuilt twice a second rather than on every GUI
    // event. Real time, so a paused game still updates. Ordering re-checks before it starts a pact.
    private const float RefreshSeconds = 0.5f;
    private float refreshAt = -1f;
    private CompLightPact? rowsBench;
    // A null research is the touch of the holy.
    private List<(ResearchProjectDef? research, string? blocked)> rows = new();

    public ITab_LightPacts()
    {
        labelKey = "BOR_TabLightPacts";
        size = new Vector2(480f, 540f);
    }

    private CompLightPact? Bench => SelThing?.TryGetComp<CompLightPact>();

    public override bool IsVisible => Bench != null && SelThing!.Faction == Faction.OfPlayer;

    protected override BorUISchemeDef? Scheme => BOR_UISchemeDefOf.BOR_UIScheme_Orientis;

    public override void OnOpen()
    {
        base.OnOpen();
        refreshAt = -1f;
    }

    protected override void UpdateSize()
    {
        size = new Vector2(480f, 540f + TitleHeight);
        base.UpdateSize();
        WarTabs.Grow(ref size, WarSide.Light);
    }

    protected override void Contents(Rect rect)
    {
        WarTabs.Strip(ref rect, WarSide.Light);
        CompLightPact? bench = Bench;
        if (bench == null)
        {
            return;
        }
        Rect inner = rect.ContractedBy(Pad);
        float y = inner.y + DrawActive(new Rect(inner.x, inner.y, inner.width, 0f)) + Gap * 2f;
        DrawList(new Rect(inner.x, y, inner.width, inner.yMax - y), bench);
    }

    // The pact under way, or a line saying there is none. Returns the height used.
    private static float DrawActive(Rect top)
    {
        BorSkin skin = BorSkin.Current;
        QuestPart_LightPact? active = LightPacts.Active;
        Text.Font = GameFont.Small;
        if (active == null)
        {
            string idle = "BOR_LightPact_TabIdle".Translate();
            float h = Text.CalcHeight(idle, top.width);
            GUI.color = skin.TextDim;
            Widgets.Label(new Rect(top.x, top.y, top.width, h), idle);
            GUI.color = Color.white;
            return h;
        }

        float textWidth = top.width - Pad * 2f;
        float objectiveHeight = Text.CalcHeight(active.objectiveText, textWidth);
        bool dev = DebugSettings.ShowDevGizmos;
        float height = Pad + 24f + objectiveHeight + Gap + 24f + Gap + ButtonHeight + (dev ? Gap + ButtonHeight : 0f) + Pad;
        Rect box = new(top.x, top.y, top.width, height);
        skin.Section(box);
        float x = box.x + Pad;
        float y = box.y + Pad;

        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(x, y - 4f, textWidth, 30f), "BOR_LightPact_TabActive".Translate(active.RewardLabel).Resolve().Truncate(textWidth));
        Text.Font = GameFont.Small;
        y += 24f;
        Widgets.Label(new Rect(x, y, textWidth, objectiveHeight), active.objectiveText);
        y += objectiveHeight + Gap;
        skin.Bar(new Rect(x, y, textWidth, 24f), Mathf.Clamp01((float)active.progress / Mathf.Max(1, active.goal)),
            (active.CountedInSilver ? "BOR_LightPact_ProgressSilver" : "BOR_LightPact_Progress").Translate(active.progress, active.goal), BorTone.Good);
        y += 24f + Gap;

        Text.Anchor = TextAnchor.MiddleLeft;
        GUI.color = active.TicksLeft < GenDate.TicksPerDay ? skin.TextBad : skin.TextWarn;
        Widgets.Label(new Rect(x, y, textWidth - RightColumn, ButtonHeight), "BOR_LightPact_TimeLeft".Translate(active.TicksLeft.ToStringTicksToPeriod()).Resolve().StripTags());
        GUI.color = Color.white;
        Text.Anchor = TextAnchor.UpperLeft;
        Rect abandon = new(x + textWidth - RightColumn, y, RightColumn, ButtonHeight);
        if (skin.Button(abandon, "BOR_LightPact_Abandon".Translate(), tone: BorTone.Bad))
        {
            CompLightPact.ConfirmAbandon();
        }
        TooltipHandler.TipRegion(abandon, "BOR_LightPact_AbandonDesc".Translate());
        y += ButtonHeight;

        if (dev)
        {
            y += Gap;
            float half = (textWidth - Gap) / 2f;
            if (skin.Button(new Rect(x, y, half, ButtonHeight), "DEV: Complete pact"))
            {
                active.Succeed();
            }
            if (skin.Button(new Rect(x + half + Gap, y, half, ButtonHeight), "DEV: Expire pact"))
            {
                active.Fail("BOR_LightPact_Reason_Expired".Translate());
            }
        }
        return height;
    }

    private void DrawList(Rect area, CompLightPact bench)
    {
        BorSkin skin = BorSkin.Current;
        Refresh(bench);

        skin.Section(area);
        Rect outer = area.ContractedBy(4f);
        Rect view = new(0f, 0f, outer.width - 16f, rows.Count * RowHeight);
        Widgets.BeginScrollView(outer, ref scroll, view);
        // Scans the quests, so once per draw and not once per row.
        QuestPart_LightPact? active = LightPacts.Active;
        for (int i = 0; i < rows.Count; i++)
        {
            DrawRow(new Rect(0f, i * RowHeight, view.width, RowHeight), rows[i].research, rows[i].blocked, bench, active, i);
        }
        Widgets.EndScrollView();
    }

    // The touch first, then research: what can be asked for now, what still needs an earlier pact, what is granted.
    private void Refresh(CompLightPact bench)
    {
        if (rowsBench == bench && Time.realtimeSinceStartup < refreshAt)
        {
            return;
        }
        rowsBench = bench;
        refreshAt = Time.realtimeSinceStartup + RefreshSeconds;
        rows = new List<(ResearchProjectDef? research, string? blocked)> { (null, bench.BlockReason(null)) };
        rows.AddRange(LightPacts.All
            .OrderBy(r => r.IsFinished ? 2 : r.PrerequisitesCompleted ? 0 : 1)
            .Select(r => ((ResearchProjectDef?)r, r.IsFinished ? null : bench.BlockReason(r))));
    }

    private static ThingDef? IconDefFor(ResearchProjectDef research)
    {
        DefModExtension_LightPact? grant = research.GetModExtension<DefModExtension_LightPact>();
        return DefDatabase<ThingDef>.GetNamedSilentFail(grant != null && grant.cacheBonus > 0f ? "BOR_Orientis_MeditationCache" : "BOR_Orientis_OfferingsBench");
    }

    private static void DrawRow(Rect row, ResearchProjectDef? research, string? blocked, CompLightPact bench, QuestPart_LightPact? active, int index)
    {
        BorSkin skin = BorSkin.Current;
        bool granted = research?.IsFinished ?? false;
        bool underWay = active != null && (research != null ? active.research == research : active.isTouch);
        skin.Row(row, false, hoverable: true, alternate: index % 2 == 1);

        Rect icon = new(row.x + Gap, row.y + (row.height - IconSize) / 2f, IconSize, IconSize);
        if (granted || blocked != null)
        {
            GUI.color = new Color(1f, 1f, 1f, 0.45f);
        }
        if (research == null)
        {
            GUI.DrawTexture(icon, BorIcons.OrientisBlessing);
        }
        else if (IconDefFor(research) is ThingDef iconDef)
        {
            Widgets.DefIcon(icon, iconDef);
        }
        GUI.color = Color.white;

        float textX = icon.xMax + Gap * 2f;
        float right = row.xMax - RightColumn - Gap;
        Rect name = new(textX, row.y + 6f, right - textX, 22f);
        Text.Font = GameFont.Small;
        string label = research != null ? research.LabelCap.ToString() : "BOR_LightPact_TouchRow".Translate().Resolve();
        Widgets.Label(name, label.Truncate(name.width));
        if (research == null)
        {
            Text.Font = GameFont.Tiny;
            GUI.color = skin.TextDim;
            Rect sub = new(textX, name.yMax, right - textX, 18f);
            Widgets.Label(sub, "BOR_LightPact_TouchRowSub".Translate().Resolve().Truncate(sub.width));
            GUI.color = Color.white;
        }
        Text.Font = GameFont.Small;

        Rect status = new(row.xMax - RightColumn - Gap, row.y, RightColumn, row.height);
        if (granted)
        {
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = skin.TextDim;
            Widgets.Label(status, "BOR_LightPact_Granted".Translate());
        }
        else if (underWay)
        {
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = skin.TextWarn;
            Widgets.Label(status, "BOR_LightPact_UnderWay".Translate());
        }
        else if (research == null || research.PrerequisitesCompleted)
        {
            // Ready, or held back only by the moment (a pact under way, someone communing): the button stays, greyed
            // out, with the reason.
            Rect button = new(status.x, row.y + (row.height - ButtonHeight) / 2f, status.width, ButtonHeight);
            if (blocked != null)
            {
                GUI.color = new Color(1f, 1f, 1f, 0.4f);
            }
            if (skin.Button(button, "BOR_LightPact_MakePact".Translate(), active: blocked == null, tone: BorTone.Good) && blocked == null)
            {
                ChoosePawn(bench, research);
            }
            GUI.color = Color.white;
            if (blocked != null)
            {
                TooltipHandler.TipRegion(button, blocked);
            }
        }
        else
        {
            // Clipped to the row; the full reason is in the tooltip.
            Text.Font = GameFont.Tiny;
            GUI.color = skin.TextWarn;
            GUI.BeginGroup(status.ContractedBy(0f, 4f));
            Widgets.Label(new Rect(0f, 0f, status.width, row.height - 8f), blocked ?? "");
            GUI.EndGroup();
            TooltipHandler.TipRegion(status, blocked ?? "");
        }
        GUI.color = Color.white;
        Text.Anchor = TextAnchor.UpperLeft;
        Text.Font = GameFont.Small;

        TooltipHandler.TipRegion(new Rect(row.x, row.y, row.width - RightColumn - Gap, row.height), () => research != null
            ? "BOR_LightPact_RowTip".Translate(research.LabelCap, research.description, QuestNode_Root_LightPact.DurationLabel).Resolve()
            : "BOR_LightPact_TouchTip".Translate(QuestNode_Root_LightPact.DurationLabel).Resolve(), 7396000 + index);
    }

    // Who communes: the Orientis pawns of the colony on the bench's map. For the touch, the pawn then picks the part.
    private static void ChoosePawn(CompLightPact bench, ResearchProjectDef? research)
    {
        bool touch = research == null;
        List<FloatMenuOption> options = new();
        foreach (Pawn pawn in bench.parent.Map.mapPawns.FreeColonistsSpawned.Where(Orientis.IsOrientis))
        {
            Pawn p = pawn;
            string? reason = bench.PawnBlockReason(p, touch);
            if (reason != null)
            {
                options.Add(new FloatMenuOption(p.LabelShortCap + " (" + reason + ")", null));
            }
            else if (touch)
            {
                options.Add(new FloatMenuOption(p.LabelShortCap, () => ChoosePart(bench, p)));
            }
            else
            {
                options.Add(new FloatMenuOption(p.LabelShortCap, () => Confirm(bench, p, research, null)));
            }
        }
        if (options.Count == 0)
        {
            options.Add(new FloatMenuOption("BOR_LightPact_NoOrientis".Translate(), null));
        }
        Find.WindowStack.Add(new FloatMenu(options));
    }

    private static void ChoosePart(CompLightPact bench, Pawn pawn)
    {
        List<FloatMenuOption> options = CompLightPact.TouchParts(pawn)
            .Select(part => new FloatMenuOption(part.LabelCap, () => Confirm(bench, pawn, null, part))).ToList();
        if (options.Count == 0)
        {
            options.Add(new FloatMenuOption("BOR_LightPact_NoPart".Translate().CapitalizeFirst(), null));
        }
        Find.WindowStack.Add(new FloatMenu(options));
    }

    private static void Confirm(CompLightPact bench, Pawn pawn, ResearchProjectDef? research, BodyPartRecord? part)
    {
        string reward = research != null
            ? research.LabelCap.ToString()
            : "BOR_LightPact_TouchFor".Translate(pawn.LabelShortCap, part!.Label).Resolve();
        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
            "BOR_LightPact_Confirm".Translate(pawn.LabelShortCap, reward, QuestNode_Root_LightPact.DurationLabel), () => bench.Order(pawn, research, part), false));
    }
}
