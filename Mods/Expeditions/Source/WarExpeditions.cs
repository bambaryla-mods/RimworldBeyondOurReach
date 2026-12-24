using Expeditions;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace BeyondOurReach;

// How a squad plays a mission of the war: the site and its quest come from the mission, and the mission hears how it went.
public class SiteLinkWorker_War : SiteLinkWorker
{
    // Not once the colony has set foot there itself.
    public override bool CanOffer(Site s) => WarMissions.For(s) is { Entered: false };

    public override IEnumerable<TaggedString> InfoLines(Opportunity o)
    {
        foreach (TaggedString line in base.InfoLines(o))
        {
            yield return line;
        }
        if (WarMissions.For(o.linkedSite) is { } part && WarLook.Amounts(part.mission.wrath, part.mission.intel) is { Length: > 0 } worth)
        {
            yield return "BOR_War_MissionWorth".Translate(worth);
        }
    }

    // The mission ends its quest and takes the site away with it.
    public override void Conclude(Site s, Quest? q, Outcome outcome, ExpeditionReport report, List<Pawn> raiders) =>
        WarMissions.For(s)?.FinishBySquad(outcome switch
        {
            Outcome.Success => WarResult.Done,
            Outcome.Partial => WarResult.Half,
            _ => WarResult.Undone
        }, raiders);
}

// Wrath up or down for what a squad did, while a war runs. Halved on a partial win.
public class OutcomeEffect_WarWrath : OutcomeEffect
{
    public float amount;

    public OutcomeEffect_WarWrath() => outcomes = new() { Outcome.Success, Outcome.Partial };

    public override void Apply(Expedition e, Outcome outcome, ExpeditionReport report)
    {
        if (!GameComponent_War.Instance.Running)
        {
            return;
        }
        float change = outcome == Outcome.Partial ? amount / 2f : amount;
        GameComponent_War.Instance.Change("BOR_War_Reason_Hunt", change);
        report.effectLines.Add(WarLook.Amounts(change, 0f));
    }
}

// Lets the war screen open the board.
[StaticConstructorOnStartup]
public static class WarExpeditions
{
    static WarExpeditions() => WarMissions.Board = new WarBoard(CanSend, Open);

    private static Thing? console;

    // Looked for again only when the last one found is gone.
    private static Thing? Console => console is { Spawned: true } && console.Faction == Faction.OfPlayer && console.Map.IsPlayerHome ? console
        : console = Find.Maps.Where(m => m.IsPlayerHome).SelectMany(m => m.listerBuildings.allBuildingsColonist).FirstOrDefault(b => b.TryGetComp<CompExpeditionsConsole>() != null);

    // Only while the site is on the board: it may be out of the range set there, or a squad is on its way already.
    private static bool CanSend(Site site) => ExpeditionsGame.Instance.offers.Any(o => o.linkedSite == site) && Console != null;

    private static void Open(Site site)
    {
        if (Console is { } board)
        {
            Find.WindowStack.TryRemove(typeof(Window_Expeditions));
            Find.WindowStack.Add(new Window_Expeditions(board));
        }
    }
}
