using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace BeyondOurReach;

// The battle plan: how hard the last battle will be, and one job for each ally who is ready to fight. Opened from the war
// screen or the spire; and by itself, with the game paused, when the colony first stands before the enemy's.
public class Window_WarPlan : BorWindow
{
    private const float Width = 900f;
    private const float Gap = WarLook.Gap;
    private const float Pad = 14f;
    private const float LineHeight = 24f;
    private const float NameWidth = 170f;
    private const float JobHeight = 74f;
    private const float AbsentHeight = 30f;

    // The game's margins and the title above the rest.
    private const float Margins = 36f;
    private const float TitleHeight = 40f;

    // Who can fight changes only with the game, which stands still while this is open.
    private readonly List<WarRollCall> allies;
    private readonly WarFinale finale;
    private readonly (string word, BorTone tone, string text) outlook;
    private readonly bool atTheGates;
    // The game is paused under the window, so this can't change.
    private readonly string? blocked;

    private Window_WarPlan(WarFinale finale)
    {
        this.finale = finale;
        allies = finale.RollCall().OrderBy(a => a.Ready != WarReady.Ready).ToList();
        outlook = finale.Outlook();
        blocked = finale.StartBlocked();
        atTheGates = finale.AtTheGates;
        forcePause = true;
        absorbInputAroundWindow = true;
        closeOnClickedOutside = false;
        doCloseX = true;
        draggable = true;
    }

    private static GameComponent_War War => GameComponent_War.Instance;

    private static BorSkin Skin => BorSkin.Current;

    protected override BorUISchemeDef? Scheme => WarLook.Scheme(War.Side);

    protected override string Title => "BOR_War_Finale_PlanTitle".Translate();

    public override Vector2 InitialSize => WarLook.Fit(Width, Margins + TitleHeight + ContentHeight(Width - Margins) + 4f);

    public static void Open()
    {
        if (War.Finale is { Fighting: false } finale)
        {
            Find.WindowStack.TryRemove(typeof(Window_WarPlan));
            Find.WindowStack.Add(new Window_WarPlan(finale));
        }
    }

    private float OutlookHeight(float width) => Pad + 30f + WarLook.Height(outlook.text, width - Pad * 2f) + Pad - 2f;

    private float ContentHeight(float width) => LineHeight + 4f + OutlookHeight(width) + Gap
        + allies.Sum(a => (a.Ready == WarReady.Ready ? JobHeight + Pad : AbsentHeight) + Gap) + Gap + WarLook.ButtonHeight;

    protected override void Contents(Rect rect)
    {
        // The war ended or was forgotten under it.
        if (War.Finale != finale)
        {
            Close(false);
            return;
        }
        float y = rect.y;
        WarLook.Label(new Rect(rect.x, y, rect.width, LineHeight), (allies.Any(a => a.Ready == WarReady.Ready) ? "BOR_War_Finale_PlanLead" : "BOR_War_Finale_PlanAlone").Translate(), WarLook.TextBody);
        y += LineHeight + 4f;

        Rect panel = new(rect.x, y, rect.width, OutlookHeight(rect.width));
        Skin.Section(panel);
        WarLook.Label(new Rect(panel.x + Pad, panel.y + Pad - 4f, panel.width - Pad * 2f, 30f), outlook.word, ToneText(outlook.tone), GameFont.Medium, TextAnchor.MiddleLeft);
        float line = panel.y + Pad + 28f;
        WarLook.Paragraph(panel.x + Pad, ref line, panel.width - Pad * 2f, outlook.text, WarLook.TextBody);
        y = panel.yMax + Gap;

        foreach (WarRollCall ally in allies)
        {
            if (ally.Ready == WarReady.Ready)
            {
                Row(new Rect(rect.x, y, rect.width, JobHeight + Pad), ally);
                y += JobHeight + Pad + Gap;
            }
            else
            {
                Absent(new Rect(rect.x, y, rect.width, AbsentHeight), ally);
                y += AbsentHeight + Gap;
            }
        }
        Bottom(new Rect(rect.x, rect.yMax - WarLook.ButtonHeight, rect.width, WarLook.ButtonHeight));
    }

    // "Good" is red in the Dark's colours, so it has a colour of its own, as everywhere in the war.
    private static Color ToneText(BorTone tone) => tone == BorTone.Good ? WarLook.TextGood : tone == BorTone.Bad ? Skin.TextBad : Skin.TextWarn;

    public static string Name(WarRollCall ally) => ally.Faction == null ? ("BOR_War_Finale_Ally_" + ally.Ally).Translate() : ally.Faction.NameOrEmpty();

    private void Row(Rect row, WarRollCall ally)
    {
        Skin.Section(row);
        string name = Name(ally);
        Rect who = new(row.x + Pad, row.y + Pad / 2f, NameWidth - Gap, JobHeight);
        WarLook.Label(new Rect(who.x, who.y + 8f, who.width, LineHeight), name.Truncate(who.width), Color.white);
        // Why they came: for the Kwazaari, what was on their core.
        TooltipHandler.TipRegion(who, name + "\n\n" + ("BOR_War_Finale_Why_" + ally.Ally).Translate());
        WarLook.Label(new Rect(who.x, who.y + 8f + LineHeight, who.width, LineHeight), "BOR_War_Finale_AllyReady".Translate(), WarLook.TextGood);
        (WarJob first, WarJob second) = WarFinaleRules.Jobs(ally.Ally);
        float width = (row.width - Pad / 2f - Pad - NameWidth - Gap) / 2f;
        Rect one = new(row.x + Pad + NameWidth, row.y + Pad / 2f, width, JobHeight);
        Job(one, ally.Ally, first);
        Job(new Rect(one.xMax + Gap, one.y, width, JobHeight), ally.Ally, second);
    }

    // One of an ally's two jobs; the chosen one is lit.
    private void Job(Rect rect, WarAlly ally, WarJob job)
    {
        bool chosen = finale.JobOf(ally) == job;
        bool can = finale.CanDo(job);
        Skin.Section(rect);
        Skin.Row(rect.ContractedBy(1f), chosen, hoverable: can);
        if (chosen)
        {
            Widgets.DrawBoxSolid(new Rect(rect.x + 1f, rect.y + 1f, 4f, rect.height - 2f), WarLook.TextGood);
        }
        string text = (can ? "BOR_War_Finale_JobText_" + job : "BOR_War_Finale_JobDone").Translate();
        Rect inner = new(rect.x + Pad, rect.y + 2f, rect.width - Pad - 6f, rect.height - 4f);
        float height = WarLook.Height(text, inner.width);
        float top = inner.y + Mathf.Max(0f, (inner.height - LineHeight + 4f - height) / 2f);
        WarLook.Label(new Rect(inner.x, top, inner.width, LineHeight), ("BOR_War_Finale_Job_" + job).Translate(), chosen ? Color.white : can ? WarLook.TextBody : Skin.TextDim);
        WarLook.Label(new Rect(inner.x, top + LineHeight - 4f, inner.width, height), text, can ? WarLook.TextBody : Skin.TextDim);
        if (can && Widgets.ButtonInvisible(rect) && !chosen)
        {
            finale.SetJob(ally, job);
            SoundDefOf.Click.PlayOneShotOnCamera();
        }
    }

    private static void Absent(Rect row, WarRollCall ally)
    {
        string state = ally.Ready switch
        {
            WarReady.Lost => "BOR_War_Finale_AllyLost".Translate(),
            WarReady.Resting => "BOR_War_Finale_AllyResting".Translate(ally.RestTicks.ToStringTicksToPeriod(allowSeconds: false)),
            _ => "BOR_War_Finale_AllyAbsent".Translate()
        };
        WarLook.Label(new Rect(row.x + Pad, row.y, NameWidth - Gap, row.height), Name(ally).Truncate(NameWidth - Gap), Skin.TextDim, anchor: TextAnchor.MiddleLeft);
        WarLook.Label(new Rect(row.x + Pad + NameWidth, row.y, row.width - Pad - NameWidth, row.height), state, Skin.TextDim, anchor: TextAnchor.MiddleLeft);
    }

    // What the plan leaves open, and the way on.
    private void Bottom(Rect rect)
    {
        string start = finale.StartLabel;
        float right = rect.xMax - WarLook.ButtonWidth(start);
        if (WarLook.Button(new Rect(right, rect.y, rect.xMax - right, rect.height), start, BorTone.Good, blocked == null))
        {
            Close();
            // At the gates the closing itself begins the strike.
            if (!atTheGates)
            {
                Find.WindowStack.TryRemove(typeof(Window_War));
                finale.Start();
            }
            return;
        }
        if (!atTheGates)
        {
            string wait = "BOR_War_Finale_Wait".Translate();
            right -= Gap + WarLook.ButtonWidth(wait);
            if (WarLook.Button(new Rect(right, rect.y, WarLook.ButtonWidth(wait), rect.height), wait))
            {
                Close();
                return;
            }
        }
        WarLook.Label(new Rect(rect.x, rect.y, right - rect.x - Gap * 2f, rect.height), blocked ?? Note(), blocked != null ? Skin.TextWarn : WarLook.TextBody, anchor: TextAnchor.MiddleLeft);
    }

    private string Note()
    {
        if (War.Side == WarSide.Dark)
        {
            return "BOR_War_Finale_NoWayBack".Translate();
        }
        List<WarJob> jobs = allies.Where(a => a.Ready == WarReady.Ready).Select(a => finale.JobOf(a.Ally)).ToList();
        bool road = WarFinaleRules.Closed(WarRoute.Road, jobs);
        bool air = WarFinaleRules.Closed(WarRoute.Air, jobs);
        return (road && air ? "BOR_War_Finale_RoutesClosed" : road ? "BOR_War_Finale_RouteAir" : air ? "BOR_War_Finale_RouteRoad" : "BOR_War_Finale_RoutesOpen").Translate();
    }

    // However it is closed, once the colony stands before the spire the battle begins with the plan as it is.
    public override void PostClose()
    {
        base.PostClose();
        if (atTheGates && War.Finale == finale)
        {
            finale.Start();
        }
    }
}
