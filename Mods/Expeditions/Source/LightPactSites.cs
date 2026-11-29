using Expeditions;
using RimWorld.Planet;
using Verse;

namespace BeyondOurReach;

// Tells the core which expedition can do a light pact's deed. The core cannot reference Expeditions, so it asks through
// LightPacts.ExpeditionSite, which this fills in at startup. The pact root uses the answer to let a deed come up past
// its guard (free a slave with no slave at home) and to name the expedition in the pact letter.
[StaticConstructorOnStartup]
public static class LightPactSites
{
    // The site gated on each deed; the first def wins if two name the same one.
    private static readonly Dictionary<LightPactObjective, ExpeditionSiteDef> sites = new();

    static LightPactSites()
    {
        foreach (ExpeditionSiteDef site in DefDatabase<ExpeditionSiteDef>.AllDefsListForReading)
        {
            foreach (SiteGate_LightPactObjective gate in site.gates.OfType<SiteGate_LightPactObjective>())
            {
                foreach (LightPactObjective objective in gate.objectives)
                {
                    sites.TryAdd(objective, site);
                }
            }
        }
        LightPacts.ExpeditionSite = SiteFor;
    }

    // The label of the site that can be offered for this deed right now, or null. A settlement-linked site is tied to
    // the settlement the pact names: it can be offered when that settlement is within expedition range, which can be
    // shorter than the caravan reach the pact picked it by. Any other site is tried: an offer can be made when a tile
    // in range fits it and the faction it needs exists. The trial offer is thrown away; it only uses up an offer id,
    // which need only be unique.
    private static string? SiteFor(LightPactObjective objective, Settlement? settlement)
    {
        if (!sites.TryGetValue(objective, out ExpeditionSiteDef? site))
        {
            return null;
        }
        Map? home = Find.AnyPlayerHomeMap;
        if (home == null || Current.Game?.GetComponent<ExpeditionsGame>() == null)
        {
            return null;
        }
        // Before a pact opens, the site must be free to appear the moment it does: Expeditions holds an immediate site
        // back while a squad is still out on it (from an earlier pact), and a settlement while another offer or squad
        // has it. Once the pact runs, a squad out on the site is the pact being paid, so this is not asked again.
        bool pactOpen = LightPacts.Active != null;
        if (!pactOpen && ExpeditionsGame.Instance.active.Any(e => e.opp.site == site))
        {
            return null;
        }
        if (site.settlementLink != null)
        {
            return settlement is { Spawned: true, HasMap: false } && settlement.Tile.Layer == home.Tile.Layer
                && WorldArea.InRange(home.Tile, settlement.Tile, ExpeditionsMod.Settings.range)
                && (pactOpen || !SettlementLinks.Held(settlement)) ? site.label : null;
        }
        return OfferGenerator.TryMake(site, home.Tile, null) != null ? site.label : null;
    }
}
