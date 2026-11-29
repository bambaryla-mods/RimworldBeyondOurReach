using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// The meditation pod's healing window: the Orientis pawns on the map, what each has to heal, and a button that sends
// them in. A pawn who cannot walk is carried by a colonist.
public class Window_OrientisPod : BorWindow
{
    private const float RowHeight = 34f;
    private const float ButtonWidth = 110f;
    private const float NameWidth = 150f;

    private readonly CompOrientisPodHealing pod;
    private readonly List<Pawn> pawns;
    private Vector2 scroll;

    public override Vector2 InitialSize => new(720f, 480f);

    public Window_OrientisPod(CompOrientisPodHealing pod)
    {
        this.pod = pod;
        forcePause = true;
        doCloseX = true;
        absorbInputAroundWindow = true;
        closeOnClickedOutside = false;
        MapPawns mapPawns = pod.parent.Map.mapPawns;
        pawns = mapPawns.FreeColonistsSpawned.Concat(mapPawns.SlavesOfColonySpawned).Concat(mapPawns.PrisonersOfColonySpawned)
            .Where(p => p.RaceProps.Humanlike && Orientis.IsOrientis(p)).Distinct().ToList();
    }

    protected override string Title => "BOR_OrientisPodWindowTitle".Translate();

    protected override BorUISchemeDef Scheme => BOR_UISchemeDefOf.BOR_UIScheme_Orientis;

    protected override void Contents(Rect inRect)
    {
        BorSkin skin = BorSkin.Current;
        if (pawns.Count == 0)
        {
            GUI.color = skin.TextDim;
            Widgets.Label(inRect, "BOR_OrientisPodNoPawns".Translate());
            GUI.color = Color.white;
            return;
        }
        Rect viewRect = new(0f, 0f, inRect.width - 16f, pawns.Count * RowHeight);
        Widgets.BeginScrollView(inRect, ref scroll, viewRect);
        float y = 0f;
        for (int i = 0; i < pawns.Count; i++)
        {
            Row(new Rect(0f, y, viewRect.width, RowHeight), pawns[i], skin, i % 2 == 1);
            y += RowHeight;
        }
        Widgets.EndScrollView();
    }

    private void Row(Rect rect, Pawn pawn, BorSkin skin, bool alternate)
    {
        skin.Row(rect, false, false, alternate);
        Rect inner = rect.ContractedBy(4f, 0f);
        Text.Anchor = TextAnchor.MiddleLeft;
        Widgets.Label(new Rect(inner.x, inner.y, NameWidth, inner.height), pawn.LabelShortCap);

        List<Hediff_Injury> injuries = new();
        pawn.health.hediffSet.GetHediffs(ref injuries, h => h.CanHealNaturally() || h.Bleeding);
        int missing = CompOrientisPodHealing.MissingParts(pawn).Count();
        float days = missing * pod.Props.regrowTicks / (float)GenDate.TicksPerDay;
        string state = "BOR_OrientisPodRowInjuries".Translate(injuries.Count);
        if (missing > 0)
        {
            state += "   " + "BOR_OrientisPodRowMissing".Translate(missing, days.ToString("0.#"));
        }
        Rect button = new(inner.xMax - ButtonWidth, inner.y + 3f, ButtonWidth, inner.height - 6f);
        Rect stateRect = new(inner.x + NameWidth, inner.y, button.x - inner.x - NameWidth - 8f, inner.height);
        GUI.color = skin.TextDim;
        Widgets.Label(stateRect, state);
        GUI.color = Color.white;
        Text.Anchor = TextAnchor.UpperLeft;

        AcceptanceReport report = pod.CanAccept(pawn);
        if (!report.Accepted)
        {
            TooltipHandler.TipRegion(rect, report.Reason.CapitalizeFirst());
        }
        if (skin.Button(button, "BOR_OrientisPodHealButton".Translate(), active: report.Accepted, tone: BorTone.Good) && report.Accepted)
        {
            string? refused = pod.Order(pawn);
            if (refused != null)
            {
                Messages.Message(refused, pod.parent, MessageTypeDefOf.RejectInput, false);
            }
            else
            {
                Close();
            }
        }
    }
}
