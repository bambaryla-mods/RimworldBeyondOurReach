using RimWorld;
using Verse;

namespace BeyondOurReach;

[DefOf]
public static class ReactorFuelDefOf
{
    public static StatDef BOR_FuelConsumptionFactor = null!;

    static ReactorFuelDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(ReactorFuelDefOf));
}

// Fuel use that linked buildings can lower, through the stat BOR_FuelConsumptionFactor. Vanilla burns its fixed rate,
// then the saved share is put back.
public class CompRefuelable_Linked : CompRefuelable
{
    private const int FactorInterval = 60;

    private float factor = -1f;

    private float Factor
    {
        get
        {
            if (factor < 0f || parent.IsHashIntervalTick(FactorInterval))
            {
                factor = parent.GetStatValue(ReactorFuelDefOf.BOR_FuelConsumptionFactor);
            }
            return factor;
        }
    }

    public override void CompTick()
    {
        float before = Fuel;
        base.CompTick();
        // An empty tank stays empty: vanilla has already announced that the fuel ran out.
        if (Fuel > 0f && Fuel < before)
        {
            fuel += (before - Fuel) * (1f - Factor);
        }
    }

    // Vanilla works the time left out from the fixed rate.
    public override string CompInspectStringExtra()
    {
        string text = base.CompInspectStringExtra();
        if (!HasFuel)
        {
            return text;
        }
        float ticks = Fuel / Props.fuelConsumptionRate * GenDate.TicksPerDay;
        float current = parent.GetStatValue(ReactorFuelDefOf.BOR_FuelConsumptionFactor);
        return text.Replace("(" + ((int)ticks).ToStringTicksToPeriod() + ")", "(" + ((int)(ticks / current)).ToStringTicksToPeriod() + ")");
    }
}
