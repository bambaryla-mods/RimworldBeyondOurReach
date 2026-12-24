using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using Verse;

namespace BeyondOurReach;

// Placed on BOR_Darkness.
public class DefModExtension_Darkness : DefModExtension
{
    // Days without a new tenebral part at which each stage starts. One entry for each stage of BOR_DarknessRejection
    // and BOR_DarknessUnfulfilled.
    public List<float> stageDays = new();
}

// The hunger for another tenebral part. This is the only clock: the pain (BOR_DarknessRejection) and the mood
// (ThoughtWorker_Darkness) both follow its stage. MurderPatches decides who has it and reports new parts.
public class Need_Darkness : Need
{
    private const int Interval = 150;

    private int ticksSincePart;

    public Need_Darkness(Pawn pawn) : base(pawn)
    {
    }

    private List<float> StageDays => def.GetModExtension<DefModExtension_Darkness>().stageDays;

    public float Days => (float)ticksSincePart / GenDate.TicksPerDay;

    // 0 while satisfied, then 1 and up.
    public int Stage => DarknessRules.Stage(Days, StageDays);

    public override int GUIChangeArrow => CurLevel > 0f ? -1 : 0;

    public override void SetInitialLevel() => CurLevel = 1f;

    public override void NeedInterval()
    {
        if (!IsFrozen)
        {
            Advance(Interval);
        }
    }

    public void Advance(int ticks)
    {
        ticksSincePart += ticks;
        Apply();
    }

    public void Notify_PartInstalled()
    {
        ticksSincePart = 0;
        Apply();
    }

    private void Apply()
    {
        CurLevel = DarknessRules.Level(Days, StageDays[0]);
        int stage = Stage;
        Hediff? rejection = Rejection;
        if (stage == 0)
        {
            RemoveRejection();
        }
        else if (rejection != null)
        {
            rejection.Severity = stage;
        }
        else
        {
            rejection = HediffMaker.MakeHediff(BOR_DarknessDefOf.BOR_DarknessRejection, pawn);
            rejection.Severity = stage;
            pawn.health.AddHediff(rejection);
        }
    }

    private Hediff? Rejection => pawn.health.hediffSet.GetFirstHediffOfDef(BOR_DarknessDefOf.BOR_DarknessRejection);

    private void RemoveRejection()
    {
        if (Rejection is { } rejection)
        {
            pawn.health.RemoveHediff(rejection);
        }
    }

    // Whatever takes the need away takes the pain along.
    public override void OnNeedRemoved()
    {
        base.OnNeedRemoved();
        RemoveRejection();
    }

    public override string GetTipString() => base.GetTipString() + "\n\n" + "BOR_DarknessDays".Translate(Days.ToString("0.0"));

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref ticksSincePart, "ticksSincePart");
    }
}

public class ThoughtWorker_Darkness : ThoughtWorker
{
    protected override ThoughtState CurrentStateInternal(Pawn p)
    {
        int stage = p.needs?.TryGetNeed<Need_Darkness>()?.Stage ?? 0;
        return stage == 0 ? ThoughtState.Inactive : ThoughtState.ActiveAtStage(stage - 1);
    }
}

// The game does not hand out new needs on load, so pawns from saves before this need get it here.
public class GameComponent_DarknessNeed : GameComponent
{
    public GameComponent_DarknessNeed(Game game)
    {
    }

    public override void LoadedGame()
    {
        // A copy: PawnsFinder refills one shared list on every read.
        foreach (Pawn pawn in PawnsFinder.AllMapsWorldAndTemporary_Alive.ToList())
        {
            if (pawn.needs != null && TenebralMurder.ImplantCount(pawn) > 0)
            {
                pawn.needs.AddOrRemoveNeedsAsAppropriate();
            }
        }
    }
}

public static class DarknessDebug
{
    [DebugAction("Pawns", "Advance darkness 15 days", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
    public static void AdvanceDarkness(Pawn pawn) => pawn.needs?.TryGetNeed<Need_Darkness>()?.Advance(15 * GenDate.TicksPerDay);
}

[DefOf]
public static class BOR_DarknessDefOf
{
    public static NeedDef BOR_Darkness = null!;
    public static HediffDef BOR_DarknessRejection = null!;

    static BOR_DarknessDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(BOR_DarknessDefOf));
    }
}
