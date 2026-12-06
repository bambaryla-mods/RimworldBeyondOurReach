using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace BeyondOurReach;

// Stat values a def takes in place of its own while the alternative Umbral balance (mod setting) is on. Combat Extended
// keeps the exoskeleton's armor on its apparel, so that is where it is used.
public class DefModExtension_UmbralAlternative : DefModExtension
{
    public List<StatModifier> statBases = new();
}

public class StatPart_UmbralAlternative : StatPart
{
    public override void TransformValue(StatRequest req, ref float val)
    {
        if (TryGetOffset(req, out float offset))
        {
            val += offset;
        }
    }

    public override string? ExplanationPart(StatRequest req) =>
        TryGetOffset(req, out float offset)
            ? "BOR_UmbralAlternativeStat".Translate() + ": " + parentStat.ValueToString(offset, ToStringNumberSense.Offset)
            : null;

    private bool TryGetOffset(StatRequest req, out float offset)
    {
        offset = 0f;
        BuildableDef? def = req.Def as BuildableDef;
        StatModifier? mod = def?.GetModExtension<DefModExtension_UmbralAlternative>()?.statBases.Find(m => m.stat == parentStat);
        if (mod == null || !BorSettings.UmbralAlternativeBalance)
        {
            return false;
        }
        offset = mod.value - def!.statBases.GetStatValueFromList(parentStat, parentStat.defaultBaseValue);
        return true;
    }
}

// Puts the stat part on every stat an extension names, so it costs nothing where none is used.
[StaticConstructorOnStartup]
public static class UmbralAlternativeStats
{
    static UmbralAlternativeStats()
    {
        IEnumerable<StatDef> stats = DefDatabase<ThingDef>.AllDefs
            .Select(d => d.GetModExtension<DefModExtension_UmbralAlternative>())
            .Where(e => e != null)
            .SelectMany(e => e.statBases.Select(m => m.stat))
            .Distinct();
        foreach (StatDef stat in stats)
        {
            stat.parts ??= new List<StatPart>();
            stat.parts.Add(new StatPart_UmbralAlternative { parentStat = stat });
        }
    }
}
