using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace BeyondOurReach;

// On a crusader kind: what it fights with, the parts touched by the holy, and the gold left behind when its gear burns away.
public class DefModExtension_Crusader : DefModExtension
{
    public string weaponTag = "";
    public List<BodyPartDef> touchedParts = new();
    public IntRange gold = new(3, 8);

    public override IEnumerable<string> ConfigErrors()
    {
        foreach (string error in base.ConfigErrors())
        {
            yield return error;
        }
        if (!DefDatabase<ThingDef>.AllDefs.Any(d => d.weaponTags?.Contains(weaponTag) == true))
        {
            yield return $"no weapon carries the tag {weaponTag}";
        }
    }
}

[DefOf]
public static class BOR_WarCrusaderDefOf
{
    public static HediffDef BOR_War_Hunter = null!;
    public static PawnKindDef BOR_Orientis_Crusader = null!;

    static BOR_WarCrusaderDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(BOR_WarCrusaderDefOf));
    }
}

public static class Crusaders
{
    private const int HunterSearchRadius = 25;
    private const int HunterMinDistance = 10;

    public static bool IsCrusader(Pawn pawn) => pawn.kindDef?.HasModExtension<DefModExtension_Crusader>() == true;

    // Orientis, touched by the holy, in their armour, with a weapon of their kind. The game's generator leaves them
    // bare: their gear is never picked at random.
    public static void Equip(Pawn pawn)
    {
        DefModExtension_Crusader ext = pawn.kindDef.GetModExtension<DefModExtension_Crusader>();
        Orientis.Convert(pawn);
        if (Blessings.Touch is { } touch)
        {
            foreach (BodyPartRecord part in Blessings.Blessable(pawn, ext.touchedParts).ToList())
            {
                pawn.health.AddHediff(touch, part);
            }
        }
        if (pawn.apparel != null)
        {
            foreach (ThingDef def in pawn.kindDef.apparelRequired ?? new List<ThingDef>())
            {
                if (!pawn.apparel.WornApparel.Any(a => a.def == def))
                {
                    Apparel apparel = (Apparel)ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
                    PawnGenerator.PostProcessGeneratedGear(apparel, pawn);
                    pawn.apparel.Wear(apparel, dropReplacedApparel: false);
                }
            }
        }
        if (pawn.equipment != null && pawn.equipment.Primary == null
            && DefDatabase<ThingDef>.AllDefs.Where(d => d.weaponTags?.Contains(ext.weaponTag) == true).TryRandomElement(out ThingDef weaponDef))
        {
            ThingWithComps weapon = (ThingWithComps)ThingMaker.MakeThing(weaponDef, GenStuff.DefaultStuffFor(weaponDef));
            PawnGenerator.PostProcessGeneratedGear(weapon, pawn);
            pawn.equipment.AddEquipment(weapon);
        }
    }

    // Their gear itself burns away as they fall (destroyGearOnDrop on the kind); a dead one leaves a little gold in the light.
    public static void Burn(Pawn pawn, Map map, IntVec3 cell)
    {
        DefModExtension_Crusader ext = pawn.kindDef.GetModExtension<DefModExtension_Crusader>();
        map.weatherManager.eventHandler.AddEvent(new WeatherEvent_GoldenBeam(map, cell));
        Thing gold = ThingMaker.MakeThing(ThingDefOf.Gold);
        gold.stackCount = ext.gold.RandomInRange;
        GenPlace.TryPlaceThing(gold, cell, map, ThingPlaceMode.Near);
    }

    // A lone crusader who comes down in a beam of light for one of the colony's people: an Umbral if it can reach one.
    public static Pawn? SendHunter(Map map, out IntVec3 landing)
    {
        landing = IntVec3.Invalid;
        Faction? faction = Find.FactionManager.FirstFactionOfDef(BOR_WarDefOf.BOR_OrientisCrusade);
        Pawn? target = PickTarget(map);
        if (faction == null || target == null || !CellFinder.TryFindRandomCellNear(target.Position, map, HunterSearchRadius,
                c => c.Standable(map) && !c.Fogged(map) && !c.Roofed(map) && !c.InHorDistOf(target.Position, HunterMinDistance)
                    && map.reachability.CanReach(c, target, PathEndMode.Touch, TraverseMode.PassDoors, Danger.Deadly), out IntVec3 cell))
        {
            return null;
        }
        // Always a new pawn: one taken from the world could still carry an old hunter's target.
        Pawn hunter = PawnGenerator.GeneratePawn(new PawnGenerationRequest(BOR_WarCrusaderDefOf.BOR_Orientis_Crusader, faction, forceGenerateNewPawn: true));
        map.weatherManager.eventHandler.AddEvent(new WeatherEvent_GoldenBeam(map, cell));
        GenSpawn.Spawn(hunter, cell, map);
        Mark(hunter, target);
        landing = cell;
        return hunter;
    }

    // Umbrals first: the crusade has come for the dark. Anyone else will do.
    public static Pawn? PickTarget(Map map)
    {
        List<Pawn> reachable = map.mapPawns.FreeColonistsSpawned.Where(p => !p.Dead && map.reachability.CanReachMapEdge(p.Position, TraverseParms.For(TraverseMode.PassDoors))).ToList();
        if (reachable.Count == 0)
        {
            reachable = map.mapPawns.FreeColonistsSpawned.ToList();
        }
        return reachable.Where(Umbral.IsUmbral).RandomElementWithFallback() ?? reachable.RandomElementWithFallback();
    }

    public static void Mark(Pawn hunter, Pawn target)
    {
        // A fresh mark, never merged into an old one with an old target.
        if (hunter.health.hediffSet.GetFirstHediffOfDef(BOR_WarCrusaderDefOf.BOR_War_Hunter) is Hediff old)
        {
            hunter.health.RemoveHediff(old);
        }
        Hediff_War_Hunter hediff = (Hediff_War_Hunter)HediffMaker.MakeHediff(BOR_WarCrusaderDefOf.BOR_War_Hunter, hunter);
        hediff.target = target;
        hunter.health.AddHediff(hediff);
    }
}

// Hidden. Keeps a crusader hunter after its one target, and takes it away in the light once the target is dead.
public class Hediff_War_Hunter : Hediff
{
    private const int CheckInterval = 30;

    public Pawn? target;

    public override bool Visible => false;

    public override void TickInterval(int delta)
    {
        base.TickInterval(delta);
        if (!pawn.IsHashIntervalTick(CheckInterval, delta) || !pawn.Spawned || pawn.Downed)
        {
            return;
        }
        // Caught or turned: no longer the crusade's hunter.
        if (pawn.Faction?.def != BOR_WarDefOf.BOR_OrientisCrusade || pawn.IsPrisoner)
        {
            pawn.health.RemoveHediff(this);
            return;
        }
        if (target is { Dead: true })
        {
            Leave();
            return;
        }
        // Carried off, or gone from the map: someone else will do.
        if (target == null || !target.Spawned || target.Map != pawn.Map)
        {
            target = Crusaders.PickTarget(pawn.Map);
            if (target == null)
            {
                Leave();
                return;
            }
        }
        if (pawn.CurJobDef == JobDefOf.AttackMelee && pawn.CurJob.targetA.Thing == target)
        {
            return;
        }
        Job job = JobMaker.MakeJob(JobDefOf.AttackMelee, target);
        job.killIncappedTarget = true;
        job.canBashDoors = true;
        job.canBashFences = true;
        job.locomotionUrgency = LocomotionUrgency.Sprint;
        pawn.jobs.StartJob(job, JobCondition.InterruptForced);
    }

    private void Leave()
    {
        Map map = pawn.Map;
        map.weatherManager.eventHandler.AddEvent(new WeatherEvent_GoldenBeam(map, pawn.Position));
        // Gone to the world without the mark, so the crusade can send it again someday after someone else.
        Pawn hunter = pawn;
        hunter.health.RemoveHediff(this);
        hunter.ExitMap(false, Rot4.North);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref target, "target");
    }
}

[HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), typeof(PawnGenerationRequest))]
public static class PawnGenerator_GeneratePawn_Crusader_Patch
{
    private static void Postfix(Pawn __result)
    {
        if (__result != null && Crusaders.IsCrusader(__result))
        {
            Crusaders.Equip(__result);
        }
    }
}

// Where a crusader fell, before the corpse takes its place.
[HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
public static class Pawn_Kill_War_Patch
{
    private static void Prefix(Pawn __instance, out (Map? map, IntVec3 cell, bool alive) __state) =>
        __state = (__instance.MapHeld, __instance.PositionHeld, !__instance.Dead);

    private static void Postfix(Pawn __instance, (Map? map, IntVec3 cell, bool alive) __state)
    {
        if (!__state.alive || !__instance.Dead || __state.map == null)
        {
            return;
        }
        if (Crusaders.IsCrusader(__instance))
        {
            Crusaders.Burn(__instance, __state.map, __state.cell);
        }
        GameComponent_War.Instance.Notify_Killed(__instance, __state.map);
    }
}
