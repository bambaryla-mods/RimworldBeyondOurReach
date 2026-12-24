using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace BeyondOurReach;

[DefOf]
public static class BOR_WarFinaleDefOf
{
    public static ThingDef BOR_War_DarkSpire = null!;
    public static SitePartDef BOR_War_UploadSite = null!;
    public static PawnKindDef BOR_War_UmbralChampion = null!;
    public static PawnKindDef BOR_Orientis_Champion = null!;
    public static HediffDef BOR_War_Champion = null!;
    public static ThingDef BOR_War_Harbinger = null!;
    public static ThingDef BOR_War_KwazaariShuttle = null!;
    public static ThingDef BOR_War_ImperialShuttle = null!;
    public static JobDef BOR_War_LightSpire = null!;
    public static QuestScriptDef BOR_War_Helpers = null!;

    static BOR_WarFinaleDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(BOR_WarFinaleDefOf));
    }
}

// The dark spire. The Dark's colony builds it and lights it; the Light finds one already burning. Tells the war when it
// falls, whatever brought it down.
public class Building_WarSpire : Building
{
    private const int PulseTicks = 150;

    private static readonly Color PulseColor = new(1f, 0.12f, 0.12f, 0.9f);

    private static GameComponent_War War => GameComponent_War.Instance;

    // Burning: the colony's once it is lit, the enemy's always.
    private bool Lit => War.Finale is WarUpload upload ? upload.Spire == this && upload.Lit : Faction != Faction.OfPlayer;

    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
        base.SpawnSetup(map, respawningAfterLoad);
        if (!respawningAfterLoad && Faction == Faction.OfPlayer && War.Finale is WarUpload upload)
        {
            upload.Built(this);
        }
    }

    public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
    {
        WarFinale? finale = War.Finale?.Spire == this ? War.Finale : null;
        TargetInfo where = Spawned ? new TargetInfo(Position, Map) : TargetInfo.Invalid;
        base.Destroy(mode);
        finale?.SpireFell(where);
    }

    // Once it burns, there is no taking it apart.
    public override AcceptanceReport DeconstructibleBy(Faction faction) => Lit ? false : base.DeconstructibleBy(faction);

    protected override void Tick()
    {
        base.Tick();
        if (Spawned && this.IsHashIntervalTick(PulseTicks) && Lit)
        {
            FleckCreationData pulse = FleckMaker.GetDataStatic(this.TrueCenter() + new Vector3(0f, 0f, 3f), Map, FleckDefOf.LightningGlow, 14f);
            pulse.instanceColor = PulseColor;
            Map.flecks.CreateFleck(pulse);
        }
    }

    public override IEnumerable<Gizmo> GetGizmos()
    {
        foreach (Gizmo g in base.GetGizmos())
        {
            yield return g;
        }
        if (Faction != Faction.OfPlayer || War.Finale is not WarUpload upload || upload.Spire != this || upload.Lit)
        {
            yield break;
        }
        string? blocked = upload.StartBlocked();
        yield return new Command_Action
        {
            defaultLabel = "BOR_War_Finale_LightSpire".Translate(),
            defaultDesc = "BOR_War_Finale_LightSpireDesc".Translate(),
            icon = ContentFinder<Texture2D>.Get("BOR/UI/Abilities/DarkBolt"),
            Disabled = blocked != null,
            disabledReason = blocked,
            action = Window_WarPlan.Open
        };
    }

    public override string GetInspectString()
    {
        string text = base.GetInspectString();
        string? more = War.Finale is WarUpload upload && upload.Spire == this && upload.Lit
            ? "BOR_War_Finale_UploadPart".Translate(upload.Part.ToStringPercent()).Resolve() : null;
        return more == null ? text : text.NullOrEmpty() ? more : text + "\n" + more;
    }
}

// The spire is only ever placed from the war screen, one at a time, at home and on solid ground. That no ship carries it off
// is seen to by the game's own worker beside this one, which also keeps a deck from being laid under it later.
public class PlaceWorker_WarSpire : PlaceWorker
{
    public override bool IsBuildDesignatorVisible(BuildableDef def) => GameComponent_War.Instance.Finale is WarUpload;

    public override AcceptanceReport AllowsPlacing(BuildableDef checkingDef, IntVec3 loc, Rot4 rot, Map map, Thing? thingToIgnore = null, Thing? thing = null)
    {
        if (GameComponent_War.Instance.Finale is not WarUpload upload)
        {
            return false;
        }
        if (upload.BuildBlocked(thingToIgnore, thing) is string blocked)
        {
            return blocked;
        }
        return WarUpload.CanStandOn(map) ? true : "BOR_War_Finale_SpireNotHere".Translate();
    }
}

// The scenario editor lists everything that can be built. It must not give the last chapter away.
[HarmonyPatch(typeof(ScenPart_DisallowBuilding), "PossibleBuildingDefs")]
public static class ScenPart_DisallowBuilding_WarSpire_Patch
{
    public static IEnumerable<ThingDef> Postfix(IEnumerable<ThingDef> __result) => __result.Where(d => d != BOR_WarFinaleDefOf.BOR_War_DarkSpire);
}

// An Umbral goes up to the spire and wakes it.
public class JobDriver_WarLightSpire : JobDriver
{
    private const int LightTicks = 600;

    private static WarUpload? Upload => GameComponent_War.Instance.Finale as WarUpload;

    public override bool TryMakePreToilReservations(bool errorOnFailed) => pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedOrNull(TargetIndex.A);
        this.FailOn(() => Upload?.SpireBlocked() != null || Upload?.Spire != job.targetA.Thing || !Umbral.IsUmbral(pawn));
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
        Toil light = Toils_General.WaitWith(TargetIndex.A, LightTicks, useProgressBar: true, maintainPosture: true);
        light.handlingFacing = true;
        light.tickAction = () => pawn.rotationTracker.FaceTarget(job.targetA);
        yield return light;
        yield return Toils_General.Do(() => Upload?.Light());
    }
}

// The blast when the upload begins: the sky over the whole map flares red and slowly clears.
public class WeatherEvent_WarBlast : WeatherEvent
{
    private const int FadeIn = 12;
    private const int Duration = 600;

    private static readonly SkyColorSet Red = new(new Color(1f, 0.25f, 0.22f), new Color(0.85f, 0.5f, 0.5f), new Color(1f, 0.3f, 0.25f), 1.4f);

    private int age;

    public WeatherEvent_WarBlast(Map map) : base(map)
    {
    }

    public override bool Expired => age > Duration;

    public override SkyTarget SkyTarget => new(1f, Red, 1f, 1f);

    public override float SkyTargetLerpFactor => age < FadeIn ? age / (float)FadeIn : 1f - (age - FadeIn) / (float)(Duration - FadeIn);

    public override void FireEvent()
    {
    }

    public override void WeatherEventTick() => age++;

    // On every map the colony has. The wave itself spreads from the spire, where there is one to see.
    public static void Everywhere(Thing? spire)
    {
        foreach (Map map in Find.Maps)
        {
            map.weatherManager.eventHandler.AddEvent(new WeatherEvent_WarBlast(map));
        }
        if (spire is { Spawned: true })
        {
            Vector3 center = spire.TrueCenter();
            FleckCreationData wave = FleckMaker.GetDataStatic(center, spire.Map, FleckDefOf.PsycastAreaEffect, 60f);
            wave.instanceColor = new Color(1f, 0.15f, 0.12f, 0.9f);
            spire.Map.flecks.CreateFleck(wave);
            FleckMaker.Static(center, spire.Map, DefDatabase<FleckDef>.GetNamed("BOR_HarbingerWarpBurst"), 8f);
        }
        SoundDefOf.Thunder_OffMap.PlayOneShotOnCamera();
        Find.CameraDriver.shaker.DoShake(4f);
    }
}
