using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.Sound;

namespace BeyondOurReach;

// Turrets ignore the verb's soundAiming, with and without Combat Extended, so this plays a charge-up while one warms up.
public class CompProperties_TurretChargeUp : CompProperties
{
    public SoundDef? sound;

    public CompProperties_TurretChargeUp() => compClass = typeof(CompTurretChargeUp);

    public override IEnumerable<string> ConfigErrors(ThingDef parentDef)
    {
        foreach (var error in base.ConfigErrors(parentDef))
            yield return error;
        if (sound is not { sustain: true })
            yield return "CompProperties_TurretChargeUp needs a sustained sound.";
    }
}

public class CompTurretChargeUp : ThingComp
{
    private FieldInfo? warmup;
    private Sustainer? sustainer;
    private int last;

    public override void PostSpawnSetup(bool respawningAfterLoad)
    {
        base.PostSpawnSetup(respawningAfterLoad);
        // Combat Extended's turret class is not a Building_TurretGun, but names the field the same.
        warmup = AccessTools.Field(parent.GetType(), "burstWarmupTicksLeft");
        if (warmup == null)
            Log.Warning($"[BOR] {parent.def.defName} has no warm-up to play a charge-up sound for.");
    }

    public override void CompTick()
    {
        base.CompTick();
        if (warmup == null || !parent.Spawned)
            return;
        int left = (int)warmup.GetValue(parent)!;
        // At 1 a Combat Extended turret may wait there until it has turned to its target.
        if (left > 1)
        {
            if (left > last)
            {
                sustainer?.End();
                sustainer = ((CompProperties_TurretChargeUp)props).sound?.TrySpawnSustainer(SoundInfo.InMap(parent, MaintenanceType.PerTick));
            }
            if (sustainer is { Ended: false })
                sustainer.Maintain();
        }
        else if (sustainer != null)
        {
            sustainer.End();
            sustainer = null;
        }
        last = left;
    }
}
