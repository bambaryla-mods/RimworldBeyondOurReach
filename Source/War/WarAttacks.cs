using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

[DefOf]
public static class BOR_WarAttackDefOf
{
    public static GameConditionDef BOR_War_GoldenAurora = null!;
    public static GameConditionDef BOR_War_BlackRain = null!;

    static BOR_WarAttackDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(BOR_WarAttackDefOf));
    }
}

// An attack under way, until everyone sent has fallen or gone. Holds only those still standing, so nothing it references
// is ever dead or destroyed when the game is saved.
public class WarAttack : IExposable
{
    public WarAttackKind kind;
    public Map? map;
    public Faction? faction;
    public int sent;
    public int stopped;
    public int wrecked;
    // Set once one of them is on the map. A hunter in its Harbinger or a raid in drop pods isn't yet.
    public bool arrived;
    public int startTick;
    public List<Pawn> standing = new();

    public WarAttack()
    {
    }

    public WarAttack(WarAttackKind kind, Map map, Faction faction, IEnumerable<Pawn> pawns)
    {
        this.kind = kind;
        this.map = map;
        this.faction = faction;
        standing = pawns.ToList();
        sent = standing.Count;
        startTick = Find.TickManager.TicksGame;
    }

    public bool Beaten => WarSchedule.Beaten(sent, stopped);

    // Killed, downed, caught or turned: one fewer to fight.
    private bool Stopped(Pawn p) => p.Dead || p.Downed || p.IsPrisoner || p.Faction != faction;

    // Left the map, alive and standing.
    private bool Gone(Pawn p) => p.Destroyed || p.MapHeld != map;

    // True once it is over.
    public bool Update()
    {
        // The map is gone (abandoned, or the caravan left it): over, and nobody beaten it.
        if (map == null || map.Disposed)
        {
            stopped = 0;
            return true;
        }
        if (!arrived)
        {
            arrived = standing.Any(p => p.Spawned);
            if (!arrived)
            {
                // Taking too long to land, or lost on the way (a hunter destroyed with its Harbinger before it opens):
                // over, and nobody beaten it.
                return Find.TickManager.TicksGame - startTick > GenDate.TicksPerDay || standing.All(p => p.Dead || p.Destroyed);
            }
        }
        standing.RemoveAll(p =>
        {
            if (Stopped(p))
            {
                stopped++;
                return true;
            }
            return Gone(p);
        });
        return standing.Count == 0;
    }

    public void ExposeData()
    {
        Scribe_Values.Look(ref kind, "kind");
        Scribe_References.Look(ref map, "map");
        Scribe_References.Look(ref faction, "faction");
        Scribe_Values.Look(ref sent, "sent");
        Scribe_Values.Look(ref stopped, "stopped");
        Scribe_Values.Look(ref wrecked, "wrecked");
        Scribe_Values.Look(ref arrived, "arrived");
        Scribe_Values.Look(ref startTick, "startTick");
        Scribe_Collections.Look(ref standing, "standing", LookMode.Reference);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            standing ??= new List<Pawn>();
            standing.RemoveAll(p => p == null);
        }
    }
}

// What the enemy sends: omens, hunters, raids. Each returns false when it can't happen now, and is tried again later.
public static class WarAttacks
{
    private const int HarbingerSearchRadius = 15;
    private const int StrikeSearchRadius = 15;

    // Set while a war raid is being made, so its pawns can be taken from the raid however they arrive.
    private static bool capturing;
    private static List<Pawn>? captured;

    // Big threats, as the difficulty sets them. Without them the war runs on omens alone.
    public static bool BigThreats => Find.Storyteller.difficulty.allowBigThreats;

    // A scenario can switch raids off; hunters still come.
    public static bool RaidsAllowed => !Find.Scenario.AllParts.OfType<ScenPart_DisableIncident>().Any(p => p.Incident == IncidentDefOf.RaidEnemy);

    // A home map with colonists on it, the richer the likelier.
    public static Map? PickMap() => Find.Maps.Where(m => m.IsPlayerHome && m.mapPawns.FreeColonistsSpawnedCount > 0)
        .TryRandomElementByWeight(m => Mathf.Max(1f, m.wealthWatcher.WealthTotal), out Map map) ? map : null;

    private static Faction? Enemy => Find.FactionManager.FirstFactionOfDef(GameComponent_War.Instance.EnemyDef);

    public static bool TryOmen()
    {
        GameComponent_War war = GameComponent_War.Instance;
        GameConditionDef def = war.Side == WarSide.Light ? BOR_WarAttackDefOf.BOR_War_BlackRain : BOR_WarAttackDefOf.BOR_War_GoldenAurora;
        List<Map> maps = Find.Maps.Where(m => m.IsPlayerHome && !m.Tile.LayerDef.isSpace && !m.gameConditionManager.ConditionIsActive(def)).ToList();
        if (maps.Count == 0)
        {
            return false;
        }
        int duration = (int)(GameComponent_War.Settings.omenLastsDays.RandomInRange * GenDate.TicksPerDay);
        foreach (Map map in maps)
        {
            map.gameConditionManager.RegisterCondition(GameConditionMaker.MakeCondition(def, duration));
        }
        WarLetters.Send("BOR_War_OmenLabel_" + war.Side, "BOR_War_OmenText_" + war.Side, BOR_WarDefOf.BOR_War_News);
        return true;
    }

    public static WarAttack? TryHunter(Map map)
    {
        Faction? enemy = Enemy;
        if (enemy == null)
        {
            return null;
        }
        Pawn? hunter = GameComponent_War.Instance.Side == WarSide.Light ? SendUmbral(map, enemy, out IntVec3 landing) : Crusaders.SendHunter(map, out landing);
        if (hunter == null)
        {
            return null;
        }
        WarLetters.Send("BOR_War_HunterLabel", "BOR_War_HunterText_" + GameComponent_War.Instance.Side, BOR_WarDefOf.BOR_War_Threat,
            hunter.Spawned ? new LookTargets(hunter) : new LookTargets(new TargetInfo(landing, map)));
        return new WarAttack(WarAttackKind.Hunter, map, enemy, new[] { hunter });
    }

    // An Umbral comes for one of the colony's people, as the herald does: by Harbinger, or by a red bolt where it can't land.
    // The landing follows UmbralHerald's own, which is private to BOR.
    private static Pawn? SendUmbral(Map map, Faction enemy, out IntVec3 landing)
    {
        landing = IntVec3.Invalid;
        Pawn? victim = map.mapPawns.FreeColonistsSpawned.Where(p => !Umbral.IsUmbral(p)).RandomElementWithFallback();
        if (victim == null || !CellFinder.TryFindRandomCellNear(victim.Position, map, StrikeSearchRadius,
                c => c.Standable(map) && !c.Fogged(map) && map.reachability.CanReach(c, victim, Verse.AI.PathEndMode.Touch, TraverseMode.PassDoors, Danger.Deadly),
                out IntVec3 strike))
        {
            return null;
        }
        // Always a new pawn: one taken from the world could still carry an old herald's target.
        Pawn herald = PawnGenerator.GeneratePawn(new PawnGenerationRequest(BOR_UmbralDefOf.BOR_Umbral_Kind, enemy, forceGenerateNewPawn: true));
        IntVec2 size = BOR_UmbralDefOf.BOR_HeraldHarbinger.size;
        if (CellFinder.TryFindRandomCellNear(strike, map, HarbingerSearchRadius, c => SignalUtility.ShuttleFits(c, map, size)
                && map.reachability.CanReach(GenAdj.OccupiedRect(c, Rot4.North, size).ExpandedBy(1).EdgeCells.First(), strike,
                    Verse.AI.PathEndMode.OnCell, TraverseMode.PassDoors, Danger.Deadly), out IntVec3 spot))
        {
            Building_HeraldHarbinger.Send(herald, victim, spot, map);
            landing = spot;
            return herald;
        }
        map.weatherManager.eventHandler.AddEvent(new WeatherEvent_RedLightning(map, strike));
        GenSpawn.Spawn(herald, strike, map);
        UmbralHerald.Mark(herald, victim);
        landing = strike;
        return herald;
    }

    public static WarAttack? TryRaid(Map map, float sizeFactor)
    {
        Faction? enemy = Enemy;
        if (enemy == null)
        {
            return null;
        }
        IncidentParms parms = new()
        {
            target = map,
            faction = enemy,
            points = StorytellerUtility.DefaultThreatPointsNow(map) * sizeFactor,
            raidStrategy = RaidStrategyDefOf.ImmediateAttack,
            customLetterDef = BOR_WarDefOf.BOR_War_Threat
        };
        capturing = true;
        captured = null;
        try
        {
            // Through the storyteller, so its own raids keep their distance from this one.
            if (!Find.Storyteller.TryFire(new FiringIncident(IncidentDefOf.RaidEnemy, null, parms)))
            {
                return null;
            }
            // Sent, even if another mod made the raid some way this couldn't see: then it just ends at once, never beaten,
            // rather than being sent again tomorrow.
            return new WarAttack(WarAttackKind.Raid, map, enemy, captured ?? new List<Pawn>());
        }
        finally
        {
            capturing = false;
            captured = null;
        }
    }

    // Called by the patch below for every raid; keeps the pawns of the one being made.
    public static void Notify_RaidGenerated(List<Pawn> pawns)
    {
        if (capturing)
        {
            captured = pawns.ToList();
        }
    }
}

[HarmonyPatch(typeof(IncidentWorker_Raid), nameof(IncidentWorker_Raid.TryGenerateRaidInfo))]
public static class IncidentWorker_Raid_TryGenerateRaidInfo_War_Patch
{
    private static void Postfix(bool __result, List<Pawn> pawns, bool debugTest)
    {
        if (__result && !debugTest && pawns != null)
        {
            WarAttacks.Notify_RaidGenerated(pawns);
        }
    }
}

// A dark building the crusade wrecked, for the war.
[HarmonyPatch(typeof(Building), nameof(Building.Destroy))]
public static class Building_Destroy_War_Patch
{
    private static void Prefix(Building __instance, DestroyMode mode)
    {
        if (mode == DestroyMode.KillFinalize && __instance.Spawned && __instance.Faction == Faction.OfPlayer && DarkBuildings.IsDark(__instance.def))
        {
            GameComponent_War.Instance.Notify_Wrecked(__instance.Map);
        }
    }
}

// The sky over a colony the Light has found: gold, by day as well as by night.
public class GameCondition_War_GoldenAurora : GameCondition
{
    private static readonly Color Gold = new(1f, 0.82f, 0.35f);

    public override int TransitionTicks => 600;

    public override float SkyTargetLerpFactor(Map map) => GameConditionUtility.LerpInOutValue(this, TransitionTicks);

    public override SkyTarget? SkyTarget(Map map)
    {
        float glow = Mathf.Max(GenCelestial.CurCelestialSunGlow(map), 0.35f);
        float brightness = Mathf.Max(0.75f, GenCelestial.CurCelestialSunGlow(map));
        SkyColorSet colors = new(Color.Lerp(Color.white, Gold, 0.35f) * brightness, new Color(0.92f, 0.92f, 0.92f), Color.Lerp(Color.white, Gold, 0.15f) * brightness, 1.1f);
        return new SkyTarget(glow, colors, 1f, 1f);
    }
}
