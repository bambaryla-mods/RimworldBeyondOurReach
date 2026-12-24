using RimWorld;
using Verse;
using Verse.AI.Group;

namespace BeyondOurReach;

// One kind of creature that may stand with the Umbrals. A name, not a def: they all belong to Anomaly.
public class WarCreature
{
    public string kind = "";
    public float weight = 1f;
}

// Anomaly's creatures among the defenders of a spire. They are made in the Umbrals' own faction: in the game's own, they
// would fight everyone, the Umbrals first.
public static class WarCreatures
{
    private static List<(PawnKindDef kind, float weight)>? kinds;

    public static List<(PawnKindDef kind, float weight)> Kinds => kinds ??= !ModsConfig.AnomalyActive ? new() : GameComponent_War.Settings.creatures
        .Select(c => (kind: DefDatabase<PawnKindDef>.GetNamedSilentFail(c.kind), c.weight)).Where(c => c.kind != null).ToList();

    public static float Share => Kinds.Count == 0 ? 0f : (float)WarFinaleRules.CreatureShare(GameComponent_War.Instance.Wrath,
        GameComponent_War.Settings.creatureShare.min, GameComponent_War.Settings.creatureShare.max);

    // What one of them is worth on average, as they are picked.
    private static float AveragePower => Kinds.Sum(k => k.weight * k.kind.combatPower) / Kinds.Sum(k => k.weight);

    public static int Estimate(float points) => Kinds.Count == 0 || points <= 0f ? 0 : Math.Max(1, (int)Math.Round(points / AveragePower));

    public static List<Pawn> Make(Faction faction, float points)
    {
        List<Pawn> made = new();
        while (Kinds.Where(k => k.kind.combatPower <= points).TryRandomElementByWeight(k => k.weight, out (PawnKindDef kind, float weight) pick))
        {
            points -= pick.kind.combatPower;
            made.Add(PawnGenerator.GeneratePawn(new PawnGenerationRequest(pick.kind, faction, forceGenerateNewPawn: true)));
        }
        return made;
    }

    // Umbrals and creatures together, worth these points, around the middle of their ground. Creatures have a lord of their
    // own: they don't think as people do.
    public static List<Pawn> Garrison(Faction faction, float points, Map map, IntVec3 center)
    {
        float share = Share * points;
        List<Pawn> creatures = Make(faction, share);
        // Too few points for even one of them: Umbrals fill the gap.
        List<Pawn> all = WarForces.Guards(faction, creatures.Count == 0 ? points : points - share, map, center);
        if (creatures.Count > 0)
        {
            WarForces.Place(creatures, map, center, 12);
            LordMaker.MakeNewLord(faction, new LordJob_DefendBase(faction, center, GenDate.TicksPerDay / 2), map, creatures);
            all.AddRange(creatures);
        }
        return all;
    }
}
