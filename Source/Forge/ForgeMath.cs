using RimWorld;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

public static class ForgeMath
{
    private const float BaseTicks = 600f;
    private const float AnalysisMultiplier = 2f;

    private static readonly Dictionary<ThingDef, float> marketValues = new();

    // BaseMarketValue has no cache and can walk a def's whole cost tree, and work ticks need it constantly.
    public static float MarketValue(ThingDef def)
    {
        if (!marketValues.TryGetValue(def, out float value))
        {
            value = def.BaseMarketValue;
            marketValues[def] = value;
        }
        return value;
    }

    public static float TechMultiplier(ThingDef def)
    {
        int tech = (int)def.techLevel;
        return 1f + 0.5f * Mathf.Max(0, tech - 1);
    }

    public static float ValueMultiplier(ThingDef def)
    {
        return 1f + Mathf.Sqrt(Mathf.Max(1f, MarketValue(def))) / 3f;
    }

    // Work ticks at a work speed stat of 1.0.
    public static float BaseWorkTicks(ThingDef def)
    {
        return BaseTicks * TechMultiplier(def) * ValueMultiplier(def);
    }

    public static float ProductionSpeed(Pawn pawn)
    {
        return Mathf.Max(0.1f, pawn.GetStatValue(BOR_ForgeDefOf.BOR_QuantumForging));
    }

    public static float AnalysisSpeed(Pawn pawn)
    {
        return Mathf.Max(0.1f, pawn.GetStatValue(BOR_ForgeDefOf.BOR_ForgeAnalysis));
    }

    public static int ProductionTicks(ThingDef def, Pawn pawn, float forgeSpeed = 1f)
    {
        return Mathf.Max(30, Mathf.RoundToInt(BaseWorkTicks(def) / (ProductionSpeed(pawn) * forgeSpeed)));
    }

    public static int RobotProductionTicks(ThingDef def, float speed)
    {
        return Mathf.Max(30, Mathf.RoundToInt(BaseWorkTicks(def) / speed));
    }

    public static int AnalysisTicks(ThingDef def, Pawn pawn, Thing forge)
    {
        float speed = AnalysisSpeed(pawn) * forge.GetStatValue(BOR_ForgeDefOf.BOR_ForgeAnalysisSpeedFactor);
        return Mathf.Max(60, Mathf.RoundToInt(BaseWorkTicks(def) * AnalysisMultiplier / speed));
    }

    public static float AnalysisSuccessChance(Pawn pawn, float offsetPercent = 0f)
    {
        int level = pawn.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 0;
        return Mathf.Clamp01(level / 25f * (100f + offsetPercent) / 100f);
    }

    private static Dictionary<ThingDef, int>? originalStacks;

    // Runs once, at the end of def loading (hooked by BorMod): every stack limit as the defs and their XML patches set
    // it, before other mods' startup code can raise it. A stack mod that only patches XML is already in these numbers.
    public static void RecordOriginalStacks()
    {
        if (originalStacks != null)
        {
            return;
        }
        originalStacks = new Dictionary<ThingDef, int>();
        foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
        {
            originalStacks[def] = def.stackLimit;
        }
    }

    // The stack a run's yield is measured against: the original one, so a stack mod does not multiply the output,
    // unless the mod settings ask for the modded one.
    public static int YieldStack(ThingDef def)
    {
        if (BorSettings.ForgeModdedStacks || originalStacks == null || !originalStacks.TryGetValue(def, out int stack))
        {
            return def.stackLimit;
        }
        return stack;
    }

    // Raw, cheap, low-tech, high-stack items give many per run; stack size 1 items always give 1.
    public static int YieldFor(ThingDef def)
    {
        int stack = YieldStack(def);
        if (stack <= 1)
        {
            return 1;
        }
        int tech = (int)def.techLevel;
        float valueFactor = 1f / (1f + MarketValue(def) / 30f);
        float techFactor = 1f / (1f + 0.25f * Mathf.Max(0, tech - (int)TechLevel.Industrial));
        float yield = stack * 0.75f * valueFactor * techFactor;
        return Mathf.Clamp(Mathf.RoundToInt(yield), 1, stack);
    }
}
