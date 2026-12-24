using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace BeyondOurReach;

// The Light's finale: the place where the upload will happen, its defenders, and the strike on it. The colony chooses when,
// until the wrath is full: then the upload starts by itself, and there are only days left to stop it.
public class WarStrike : WarFinale
{
    private const int SupplyCheckTicks = 300;

    private Site? site;
    private bool siteWasPlaced;

    // Of a full garrison, and of the spire's full health: what earlier strikes have left standing.
    private float garrison = 1f;
    private float health = 1f;
    private bool championDead;
    private bool sabotaged;

    // The map, while there is one.
    private bool entered;
    // The middle of the camp, between its being built and the map being ready.
    private IntVec3 camp = IntVec3.Invalid;
    private List<Pawn> guards = new();
    private int guardsSent;
    private int guardsLeft;
    private Pawn? champion;

    // The strike under way.
    private int strikeTick = -1;
    private int reinforced;
    private int strikesLeft;
    // Reinforcements, so they too go when it is over.
    private List<Pawn> arrivals = new();
    // Since when each of the colony's people has been lying downed, by thing id.
    private Dictionary<int, int> downedSince = new();

    // The forced upload; -1 until it starts. It waits while there is no site, and for the first day of a strike.
    private int ticksLeft = -1;

    public Site? Site => site is { Destroyed: false } ? site : null;

    private Map? Map => Site is { HasMap: true } s ? s.Map : null;

    public override bool Fighting => strikeTick >= 0;

    public bool Forced => ticksLeft >= 0;

    public int TicksLeft => ticksLeft;

    public int StrikesLeft => Fighting ? strikesLeft : 0;

    public bool ChampionDead => championDead;

    public float Health => health;

    public override LookTargets Look => Fighting && spire is { Spawned: true } ? new LookTargets(spire) : Site is { } s ? new LookTargets(s) : LookTargets.Invalid;

    // ---- How strong they are ----

    private static float Factor(float extra) => 1f + extra * War.Wrath / WarRules.Max;

    // The storyteller's own points, as for the Dark's assaults. Not its points for sites: those are rolled anew each time
    // they are asked for, and stop growing early.
    private static float Threat => StorytellerUtility.DefaultThreatPointsNow(Find.World);

    private static float UmbralPower => BOR_UmbralDefOf.BOR_Umbral_Kind.combatPower;

    private float GarrisonPoints => Threat * Settings.garrisonStrength * Factor(Settings.garrisonExtra) * garrison;

    private static int ReinforcementCount => WarFinaleRules.Reinforcements(Threat * Settings.reinforceStrength, UmbralPower, War.Wrath, Settings.reinforceExtra);

    // Roughly who holds the spire: those standing, if the colony has seen them, or what the wrath would bring today.
    public (int umbrals, int creatures) Estimate()
    {
        if (Map != null)
        {
            List<Pawn> standing = guards.Where(p => WarForces.Standing(p) && p != champion).ToList();
            int people = standing.Count(p => p.RaceProps.Humanlike && !p.IsMutant);
            return (people, standing.Count - people);
        }
        float points = GarrisonPoints;
        float creatures = points * WarCreatures.Share;
        return (Math.Max(1, Mathf.FloorToInt((points - creatures) / UmbralPower)), WarCreatures.Estimate(creatures));
    }

    // ---- The site ----

    public override void Open() => EnsureSite();

    public override void UploadStarted()
    {
        // All of them are there for it.
        garrison = 1f;
        ticksLeft = (int)(Settings.strikeDays * GenDate.TicksPerDay);
        EnsureSite();
        WeatherEvent_WarBlast.Everywhere(null);
        WarLetters.Send("BOR_War_Finale_UploadLabel", "BOR_War_Finale_UploadText_Light", BOR_WarDefOf.BOR_War_Threat, Look, ticksLeft.ToStringTicksToPeriod());
    }

    // There has to be a place to strike, and a way to get there. It is found again when it went away with its map, or when
    // the colony has moved too far from it.
    private void EnsureSite()
    {
        if (Map != null || Site is { } old && WarForces.InReach(old.Tile))
        {
            return;
        }
        if (Enemy is not { } umbrals || !WarForces.TryFindTile(out PlanetTile tile))
        {
            return;
        }
        Site?.Destroy();
        site = SiteMaker.MakeSite(BOR_WarFinaleDefOf.BOR_War_UploadSite, tile, umbrals, true, GarrisonPoints);
        Find.WorldObjects.Add(site);
        if (siteWasPlaced)
        {
            Messages.Message("BOR_War_Finale_SiteMoved".Translate(), site, MessageTypeDefOf.NeutralEvent);
        }
        siteWasPlaced = true;
    }

    // While the map is being made.
    public void BuildCamp(Map map) => camp = WarForces.Camp(map, map.ParentFaction ?? Enemy!, Settings.uploadCampSize);

    // Right after the map is made, before anyone walks onto it.
    public void Enter(Map map)
    {
        Faction umbrals = map.ParentFaction ?? Enemy!;
        entered = true;
        IntVec3 center = WarForces.Middle(map, camp, Settings.uploadCampSize);
        spire = (Building_WarSpire)WarForces.Put(BOR_WarFinaleDefOf.BOR_War_DarkSpire, map, center, umbrals, Settings.uploadCampSize, outside: true);
        spire.HitPoints = Mathf.Clamp(Mathf.RoundToInt(spire.MaxHitPoints * health), 1, spire.MaxHitPoints);
        guards = WarCreatures.Garrison(umbrals, GarrisonPoints, map, spire.Position);
        guardsSent = guardsLeft = guards.Count;
        champion = null;
        if (!championDead)
        {
            champion = PawnGenerator.GeneratePawn(new PawnGenerationRequest(BOR_WarFinaleDefOf.BOR_War_UmbralChampion, umbrals, forceGenerateNewPawn: true));
            champion.health.AddHediff(BOR_WarFinaleDefOf.BOR_War_Champion);
            WarForces.Place(new[] { champion }, map, spire.Position, 5);
            LordMaker.MakeNewLord(umbrals, new LordJob_DefendPoint(spire.Position, wanderRadius: 5f, defendRadius: 24f, addFleeToil: false), map, new[] { champion });
        }
        arrivals.Clear();
    }

    // The map couldn't be set up, so there is nothing to strike there. Once everyone has left it, another is found.
    public void Failed()
    {
        entered = false;
        guards.Clear();
        guardsSent = guardsLeft = 0;
        spire = null;
        champion = null;
    }

    // ---- The strike ----

    // Nobody gets inside the spire twice.
    public override bool CanDo(WarJob job) => job != WarJob.Sabotage || !sabotaged;

    public override bool AtTheGates => !Fighting && entered && Map is { } map && Own(map).Any(p => p.Spawned);

    public override string StartLabel => (AtTheGates ? "BOR_War_Finale_BeginStrike" : "BOR_War_Finale_ShowSite").Translate();

    public override string? StartBlocked() => Site == null ? "BOR_War_Finale_NoSite".Translate() : null;

    public override (string, BorTone, string) Outlook()
    {
        (int umbrals, int creatures) = Estimate();
        int difficulty = WarFinaleRules.Difficulty(War.Wrath);
        string text = string.Join(" ", new[]
        {
            (creatures > 0 ? "BOR_War_Finale_DefendersMixed" : "BOR_War_Finale_Defenders").Translate(umbrals, creatures).Resolve(),
            (championDead ? "BOR_War_Finale_DefendersNoChampion" : "BOR_War_Finale_DefendersChampion").Translate().Resolve()
        });
        return (("BOR_War_Finale_Difficulty" + difficulty).Translate(), difficulty == 0 ? BorTone.Good : difficulty == 1 ? BorTone.Warn : BorTone.Bad, text);
    }

    // From the plan window. On the spot the strike begins; from home it only shows the way there.
    public override void Start()
    {
        if (AtTheGates)
        {
            Begin(Map!);
        }
        else if (!Fighting && Site is { } there)
        {
            CameraJumper.TryJumpAndSelect(there);
        }
    }

    private void Begin(Map map)
    {
        Commit();
        strikeTick = Find.TickManager.TicksGame;
        reinforced = 0;
        strikesLeft = IsDoing(WarJob.OrbitalFire) ? Settings.orbitalStrikes : 0;
        downedSince.Clear();
        if (spire is not { Spawned: true })
        {
            return;
        }
        if (IsDoing(WarJob.Sabotage))
        {
            sabotaged = true;
            float part = (float)WarFinaleRules.Sabotaged(spire.HitPoints / (float)spire.MaxHitPoints, Settings.sabotage, Settings.sabotageLeast);
            spire.HitPoints = Mathf.Max(1, Mathf.RoundToInt(spire.MaxHitPoints * part));
            WeatherEvent_RedLightning flash = new(map, spire.Position);
            map.weatherManager.eventHandler.AddEvent(flash);
            Messages.Message("BOR_War_Finale_Sabotaged".Translate(), spire, MessageTypeDefOf.PositiveEvent);
        }
        if (IsDoing(WarJob.ShuttleAssault))
        {
            Land(map);
        }
        IntVec3 people = Own(map).FirstOrDefault(p => p.Spawned)?.Position ?? spire.Position;
        Lend(WarJob.GroundTroops, BOR_WarFinaleDefOf.BOR_War_KwazaariShuttle, map, people);
        Lend(WarJob.CataphractGuard, BOR_WarFinaleDefOf.BOR_War_ImperialShuttle, map, people);
        if (IsDoing(WarJob.SupplyRun))
        {
            DropPodUtility.DropThingGroupsNear(people, map, Settings.supplies.Select(s => Stacks(s.thingDef, s.count)).ToList(), forbid: false);
            Messages.Message("BOR_War_Finale_Supplies".Translate(), new TargetInfo(people, map), MessageTypeDefOf.PositiveEvent);
        }
    }

    private static List<Thing> Stacks(ThingDef def, int count)
    {
        List<Thing> stacks = new();
        while (count > 0)
        {
            Thing stack = ThingMaker.MakeThing(def);
            stack.stackCount = Math.Min(count, def.stackLimit);
            count -= stack.stackCount;
            stacks.Add(stack);
        }
        return stacks;
    }

    private void Lend(WarJob job, ThingDef ship, Map map, IntVec3 near)
    {
        if (FactionFor(job) is not { } home)
        {
            return;
        }
        List<Pawn> troops = Troops(job, home);
        if (troops.Count == 0)
        {
            return;
        }
        if (Building_WarCarrier.TryFindSpot(ship, map, near, 20, out IntVec3 spot))
        {
            Building_WarCarrier.Send(ship, troops, home, spot, map);
            return;
        }
        // Nowhere to set down: they were dropped further off, and walk up.
        WarForces.Place(troops, map, near, 8);
        Join(home, troops);
    }

    // The Empire sets the whole squad down by the spire, past the outer defenses.
    private void Land(Map map)
    {
        IntVec3 spot = WarForces.NearBy(map, spire!.Position, 12);
        List<Pawn> squad = map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer).Where(p => !IsHelper(p)).ToList();
        foreach (Pawn pawn in squad)
        {
            pawn.pather?.StopDead();
            pawn.Position = WarForces.NearBy(map, spot, 5);
            pawn.Notify_Teleported();
        }
        SkyfallerMaker.SpawnSkyfaller(BOR_WarFinaleDefOf.BOR_War_ImperialShuttle.GetModExtension<DefModExtension_WarCarrier>().leaving, spot, map);
        CameraJumper.TryJump(spot, map);
        Messages.Message("BOR_War_Finale_Landed".Translate(), squad, MessageTypeDefOf.PositiveEvent);
    }

    // Aimed by the player, on the spire's map.
    public void Aim()
    {
        if (StrikesLeft <= 0 || Map is not { } map)
        {
            return;
        }
        CameraJumper.TryHideWorld();
        if (Find.CurrentMap != map)
        {
            Current.Game.CurrentMap = map;
        }
        Find.Targeter.BeginTargeting(TargetingParameters.ForCell(), target =>
        {
            // It can't start without someone to have called it.
            if (StrikesLeft <= 0 || Find.CurrentMap != map || Own(map).FirstOrDefault(p => p.Spawned) is not { } caller)
            {
                return;
            }
            strikesLeft--;
            Bombardment strike = (Bombardment)GenSpawn.Spawn(ThingDefOf.Bombardment, target.Cell, map);
            strike.instigator = caller;
            strike.StartStrike();
        }, highlightAction: target => GenDraw.DrawRadiusRing(target.Cell, Bombardment.EffectiveAreaRadius),
            targetValidator: target => target.Cell.InBounds(map) && !target.Cell.Fogged(map));
    }

    // ---- The clock ----

    public override void Tick(int now)
    {
        if (site is { Destroyed: true })
        {
            site = null;
        }
        if (fell)
        {
            fell = false;
            War.End(won: true);
            return;
        }
        Map? map = Map;
        if (map != null && entered)
        {
            Watch(map);
            helpers.KeepTo(map);
            List<Pawn> own = Own(map);
            if (Fighting)
            {
                if (own.Count == 0)
                {
                    Retreat();
                }
                else
                {
                    Reinforce(map, now);
                    CarryHome(map, own, now);
                }
            }
            else if (own.Any(p => p.Spawned))
            {
                // Someone has set foot there. The plan is asked for once more, if there is anything to choose.
                if (!RollCall().Any(a => a.Ready == WarReady.Ready))
                {
                    Begin(map);
                }
                else if (!Find.WindowStack.IsOpen<Window_WarPlan>())
                {
                    Window_WarPlan.Open();
                }
            }
        }
        else if (entered)
        {
            MapGone();
        }
        if (now % GenDate.TicksPerHour < CheckInterval)
        {
            EnsureSite();
        }
        // The upload waits for those who came to stop it, but not for ever.
        int lasted = Fighting ? now - strikeTick : -1;
        bool waits = lasted >= 0 && lasted < Hours(Settings.strikePauseHours);
        if (Forced && Fighting && !waits && lasted - CheckInterval < Hours(Settings.strikePauseHours))
        {
            Messages.Message("BOR_War_Finale_ClockRuns".Translate(ticksLeft.ToStringTicksToPeriod()), Look, MessageTypeDefOf.ThreatBig);
        }
        if (Forced && !waits && Site != null)
        {
            ticksLeft = Math.Max(0, ticksLeft - CheckInterval);
            if (ticksLeft == 0)
            {
                War.End(won: false);
            }
        }
    }

    // Keeps what has to outlast the map.
    private void Watch(Map map)
    {
        if (spire is { Spawned: true })
        {
            health = spire.HitPoints / (float)spire.MaxHitPoints;
        }
        guardsLeft = guards.Count(WarForces.Standing);
        arrivals.RemoveAll(p => !WarForces.Standing(p));
        if (champion != null && (champion.Dead || champion.Destroyed || champion.IsPrisoner || champion.Faction != map.ParentFaction))
        {
            champion = null;
            championDead = true;
            Messages.Message("BOR_War_Finale_ChampionDead".Translate(), MessageTypeDefOf.PositiveEvent);
        }
    }

    // Everyone has left, and the place with them. Some of the fallen will be replaced before the next time.
    private void MapGone()
    {
        entered = false;
        garrison = (float)WarFinaleRules.Garrison(guardsSent, guardsLeft, garrison, Settings.garrisonReturns);
        guards.Clear();
        arrivals.Clear();
        guardsSent = guardsLeft = 0;
        spire = null;
        champion = null;
        // First, so that the letter can show the way back.
        EnsureSite();
        if (Fighting)
        {
            Retreat();
        }
    }

    private void Retreat()
    {
        strikeTick = -1;
        strikesLeft = 0;
        downedSince.Clear();
        string text = Forced ? "BOR_War_Finale_RetreatText_Forced" : Doing.Count > 0 ? "BOR_War_Finale_RetreatText" : "BOR_War_Finale_RetreatText_Alone";
        StandDown(Settings.allyRestDays);
        WarLetters.Send("BOR_War_Finale_RetreatLabel", text, BOR_WarDefOf.BOR_War_News, Look,
            health.ToStringPercent(), Math.Max(0, ticksLeft).ToStringTicksToPeriod());
    }

    private void Reinforce(Map map, int now)
    {
        if (now - strikeTick < (reinforced + 1) * Hours(Settings.reinforceHours))
        {
            return;
        }
        WarRoute route = WarFinaleRules.Route(reinforced++);
        if (Enemy is not { } umbrals || WarFinaleRules.Closed(route, Doing) || spire is not { Spawned: true })
        {
            return;
        }
        LookTargets look;
        // One more than they are worth, so that rounding never costs one of them.
        float points = ReinforcementCount * UmbralPower + 1f;
        if (route == WarRoute.Road)
        {
            List<Pawn> wave = WarForces.Wave(umbrals, points, map, null);
            arrivals.AddRange(wave);
            look = new LookTargets(wave);
        }
        else
        {
            List<Pawn> coming = WarForces.Make(umbrals, points, map.Tile);
            if (Building_WarCarrier.TryFindSpot(BOR_WarFinaleDefOf.BOR_War_Harbinger, map, spire.Position, 30, out IntVec3 spot))
            {
                Building_WarCarrier.Send(BOR_WarFinaleDefOf.BOR_War_Harbinger, coming, null, spot, map);
                look = new LookTargets(new TargetInfo(spot, map));
            }
            else
            {
                // No room to land: they come down in a red bolt, as heralds do.
                IntVec3 cell = WarForces.NearBy(map, spire.Position, 15);
                map.weatherManager.eventHandler.AddEvent(new WeatherEvent_RedLightning(map, cell));
                WarForces.Place(coming, map, cell, 5);
                LordMaker.MakeNewLord(umbrals, new LordJob_AssaultColony(umbrals, canKidnap: false, canTimeoutOrFlee: false, canSteal: false), map, coming);
                arrivals.AddRange(coming);
                look = new LookTargets(coming);
            }
        }
        Messages.Message((route == WarRoute.Road ? "BOR_War_Finale_ReinforcedRoad" : "BOR_War_Finale_ReinforcedAir").Translate(), look, MessageTypeDefOf.ThreatBig);
        Find.TickManager.slower.SignalForceNormalSpeedShort();
    }

    public override void Landed(List<Pawn> enemies) => arrivals.AddRange(enemies);

    // The supply run takes home whoever has been lying there for an hour.
    private void CarryHome(Map map, List<Pawn> own, int now)
    {
        if (now % SupplyCheckTicks != 0 || !IsDoing(WarJob.SupplyRun) || WarForces.Home is not { } home || home == map)
        {
            return;
        }
        List<Pawn> downed = own.Where(p => p.Spawned && p.Downed && p.RaceProps.Humanlike).ToList();
        foreach (int id in downedSince.Keys.Where(id => !downed.Any(p => p.thingIDNumber == id)).ToList())
        {
            downedSince.Remove(id);
        }
        foreach (Pawn pawn in downed)
        {
            if (!downedSince.TryGetValue(pawn.thingIDNumber, out int since))
            {
                downedSince[pawn.thingIDNumber] = now;
                continue;
            }
            if (now - since < Hours(Settings.carryHomeHours))
            {
                continue;
            }
            downedSince.Remove(pawn.thingIDNumber);
            IntVec3 from = pawn.Position;
            pawn.DeSpawn();
            ThingDef leaving = BOR_WarFinaleDefOf.BOR_War_ImperialShuttle.GetModExtension<DefModExtension_WarCarrier>().leaving!;
            // Close to the edge there is no room for the ship. They are flown out all the same.
            if (!from.Roofed(map) && GenAdj.OccupiedRect(from, Rot4.North, leaving.size).InBounds(map))
            {
                SkyfallerMaker.SpawnSkyfaller(leaving, from, map);
            }
            IntVec3 to = DropCellFinder.TradeDropSpot(home);
            DropPodUtility.DropThingsNear(to, home, new Thing[] { pawn }, canRoofPunch: false, forbid: false);
            Messages.Message("BOR_War_Finale_CarriedHome".Translate(pawn.LabelShortCap), new TargetInfo(to, home), MessageTypeDefOf.PositiveEvent);
        }
    }

    // ---- The end ----

    // With the spire gone there is nothing left to hold its defenders there, or its creatures together. All of them on the
    // map, not only those that were sent: some creatures leave others behind when they die. The colony keeps its prisoners.
    public override void Close()
    {
        strikeTick = -1;
        List<Pawn> left = Map is { } map && (map.ParentFaction ?? Enemy) is { } umbrals
            ? map.mapPawns.AllPawnsSpawned.Where(p => p.Faction == umbrals && !p.IsPrisonerOfColony).ToList() : new();
        foreach (Pawn creature in left.Where(p => !p.RaceProps.Humanlike || p.IsMutant))
        {
            FleckMaker.ThrowSmoke(creature.DrawPos, creature.Map, 2f);
            creature.Destroy();
        }
        WarForces.SendOff(left.Where(p => !p.Destroyed));
        guards.Clear();
        arrivals.Clear();
        champion = null;
        base.Close();
        // With people still on it, it goes when they have left.
        QuestPart_DestroyWorldObject.TryRemove(Site);
        site = null;
    }

    public override bool Watched => Fighting || Forced;

    public override WarBarInfo? Bar()
    {
        if (!Watched)
        {
            return null;
        }
        string spireLine = "BOR_War_Finale_BarSpire".Translate(health.ToStringPercent());
        string championLine = (championDead ? "BOR_War_Finale_BarChampionDead" : "BOR_War_Finale_BarChampion").Translate();
        return Forced
            ? new WarBarInfo("BOR_War_Finale_BarStop".Translate(), "BOR_War_Finale_TimeLeft".Translate(ticksLeft.ToStringTicksToPeriod(allowSeconds: false)),
                ticksLeft / (Settings.strikeDays * GenDate.TicksPerDay), spireLine, championLine)
            : new WarBarInfo("BOR_War_Finale_BarStrike".Translate(), health.ToStringPercent(), health, championLine, "");
    }

    // ---- Dev ----

    public override void DevNext()
    {
        if (Fighting)
        {
            strikeTick = Find.TickManager.TicksGame - (reinforced + 1) * Hours(Settings.reinforceHours);
        }
    }

    // Everything but the last hour.
    public override void DevSkip()
    {
        if (Forced)
        {
            ticksLeft = GenDate.TicksPerHour;
        }
    }

    public override string DevReport() => $"Strike: site {Site?.Tile}, entered {entered}, garrison {garrison:0.##} ({guardsLeft}/{guardsSent}), spire {health:0.##}, champion {(championDead ? "dead" : "alive")}, "
        + $"fighting {Fighting}, reinforced {reinforced}, left {ticksLeft}, points {GarrisonPoints:0}, reinforcements {ReinforcementCount}, sabotaged {sabotaged}.";

    public override void ExposeData()
    {
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            if (site is { Destroyed: true })
            {
                site = null;
            }
            guards.RemoveAll(p => p == null || p.Dead || p.Destroyed || !p.Spawned);
            arrivals.RemoveAll(p => p == null || p.Dead || p.Destroyed || !p.Spawned);
        }
        base.ExposeData();
        Scribe_References.Look(ref site, "site");
        Scribe_Values.Look(ref siteWasPlaced, "siteWasPlaced");
        Scribe_Values.Look(ref garrison, "garrison", 1f);
        Scribe_Values.Look(ref health, "health", 1f);
        Scribe_Values.Look(ref championDead, "championDead");
        Scribe_Values.Look(ref sabotaged, "sabotaged");
        Scribe_Values.Look(ref entered, "entered");
        Scribe_Collections.Look(ref guards, "guards", LookMode.Reference);
        Scribe_Values.Look(ref guardsSent, "guardsSent");
        Scribe_Values.Look(ref guardsLeft, "guardsLeft");
        Scribe_References.Look(ref champion, "champion");
        Scribe_Values.Look(ref strikeTick, "strikeTick", -1);
        Scribe_Values.Look(ref reinforced, "reinforced");
        Scribe_Values.Look(ref strikesLeft, "strikesLeft");
        Scribe_Collections.Look(ref arrivals, "arrivals", LookMode.Reference);
        Scribe_Collections.Look(ref downedSince, "downedSince", LookMode.Value, LookMode.Value);
        Scribe_Values.Look(ref ticksLeft, "ticksLeft", -1);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            guards ??= new List<Pawn>();
            guards.RemoveAll(p => p == null);
            arrivals ??= new List<Pawn>();
            arrivals.RemoveAll(p => p == null);
            downedSince ??= new Dictionary<int, int>();
        }
    }
}

// The one place of the upload. What stands on it is the strike's business.
public class SitePartWorker_WarUpload : SitePartWorker
{
    private static WarStrike? Strike(Map? map) => GameComponent_War.Instance.Finale is WarStrike strike && map != null && strike.Site == map.Parent ? strike : null;

    public override void PostMapGenerate(Map map)
    {
        base.PostMapGenerate(map);
        try
        {
            Strike(map)?.Enter(map);
        }
        catch (Exception e)
        {
            Log.Error($"[BOR] Could not set up the upload site: {e}");
            Strike(map)?.Failed();
        }
    }

    public static void BuildCamp(Map map) => Strike(map)?.BuildCamp(map);

    public override string GetArrivedLetterPart(Map map, out LetterDef preferredLetterDef, out LookTargets lookTargets)
    {
        preferredLetterDef = BOR_WarDefOf.BOR_War_Threat;
        lookTargets = new LookTargets(map.Parent);
        // With nobody to give a job to, the strike begins at once.
        return (Strike(map) is { } strike && strike.RollCall().Any(a => a.Ready == WarReady.Ready) ? "BOR_War_Finale_UploadSiteArrived" : "BOR_War_Finale_UploadSiteArrived_Alone").Translate();
    }
}

public class GenStep_WarUpload : GenStep
{
    public override int SeedPart => 720415534;

    public override void Generate(Map map, GenStepParams parms) => SitePartWorker_WarUpload.BuildCamp(map);
}
