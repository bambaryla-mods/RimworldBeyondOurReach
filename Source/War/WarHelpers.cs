using RimWorld;
using Verse;

namespace BeyondOurReach;

// The fighters allies lend for the last battle. The game has its own rules for quest helpers: they follow the player's
// orders and belong to their own people all along. Those rules need a quest, so a hidden one is made for each battle and
// ended with it.
public class WarHelpers : IExposable
{
    private Quest? quest;
    private List<Pawn> pawns = new();

    public bool Has(Pawn pawn) => pawns.Contains(pawn);

    public bool Any => pawns.Any(WarForces.Standing);

    // They must be on a map already.
    public void Join(Faction home, List<Pawn> joining)
    {
        if (quest is not { State: QuestState.Ongoing })
        {
            quest = Quest.MakeRaw();
            quest.root = BOR_WarFinaleDefOf.BOR_War_Helpers;
            quest.name = quest.root.defName;
            quest.hidden = true;
            quest.hiddenInUI = true;
            quest.SetInitiallyAccepted();
            Find.QuestManager.Add(quest);
        }
        WarForces.Lend(quest, "warHelpers" + quest.PartsListForReading.Count, home, joining);
        pawns.AddRange(joining);
    }

    // They fight in one place. One who has been led away from it goes home.
    public void KeepTo(Map map) => TakeBack(p => p.MapHeld != map);

    private void TakeBack(Func<Pawn, bool> which)
    {
        foreach (Pawn pawn in pawns.Where(p => p is { Dead: false, Destroyed: false, Spawned: false } && which(p)).ToList())
        {
            WarForces.TakeBack(new[] { pawn }, pawn.HomeFaction == Faction.OfPlayer ? null : pawn.HomeFaction);
            pawns.Remove(pawn);
        }
    }

    // They leave on foot. Before the quest ends: after it, they would be colonists like any other.
    public void SendOff()
    {
        TakeBack(_ => true);
        WarForces.SendOff(pawns);
        pawns.Clear();
        if (quest is { State: QuestState.Ongoing })
        {
            quest.End(QuestEndOutcome.Unknown, sendLetter: false, playSound: false);
        }
        quest = null;
    }

    public void ExposeData()
    {
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            pawns.RemoveAll(p => p == null || p.Dead || p.Destroyed);
        }
        Scribe_References.Look(ref quest, "quest");
        Scribe_Collections.Look(ref pawns, "pawns", LookMode.Reference);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            pawns ??= new List<Pawn>();
            pawns.RemoveAll(p => p == null);
        }
    }
}

// The hidden quest is put together by WarHelpers; the game only asks that its def has a root.
public class QuestNode_Root_WarHelpers : RimWorld.QuestGen.QuestNode
{
    protected override bool TestRunInt(RimWorld.QuestGen.Slate slate) => false;

    protected override void RunInt()
    {
    }
}
