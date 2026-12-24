using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace BeyondOurReach;

// The Dark's finale: build the spire, light it, and keep it standing until the upload is done. If it falls the war goes on
// with less wrath, and it can be built again.
public class WarUpload : WarFinale
{
    private int litTick = -1;
    private int length;
    private int sent;
    private List<Pawn> attackers = new();
    private List<Pawn> warband = new();

    public bool Lit => litTick >= 0;

    public override bool Fighting => Lit;

    public float Part => Lit ? Mathf.Clamp01((Find.TickManager.TicksGame - litTick) / (float)length) : 0f;

    private static ThingDef Def => BOR_WarFinaleDefOf.BOR_War_DarkSpire;

    private int Count => WarFinaleRules.Assaults(length, Hours(Settings.assaultHours), Hours(Settings.assaultFreeHours));

    public override LookTargets Look => spire is { Spawned: true } ? new LookTargets(spire) : LookTargets.Invalid;

    // ---- Building it ----

    public static bool CanStandOn(Map map) => map.IsPlayerHome && !map.Tile.LayerDef.isSpace;

    // Why another can't be placed, or null. The two things are the one being built, seen by the game as it goes along.
    public string? BuildBlocked(Thing? ignored = null, Thing? self = null)
    {
        if (spire is { Destroyed: false })
        {
            return "BOR_War_Finale_SpireStands".Translate();
        }
        return Plans.Any(t => t != ignored && t != self) ? "BOR_War_Finale_SpirePlanned".Translate() : null;
    }

    // Blueprints and frames of it, wherever they are.
    private static IEnumerable<Thing> Plans => Find.Maps.SelectMany(m => m.listerThings.ThingsOfDef(Def.blueprintDef).Concat(m.listerThings.ThingsOfDef(Def.frameDef)));

    public Thing? Plan => Plans.FirstOrDefault();

    // Puts the spire under the player's cursor, on a map where it can stand.
    public void Place()
    {
        Map? map = Find.CurrentMap is { } here && CanStandOn(here) ? here : Find.Maps.FirstOrDefault(CanStandOn);
        if (map == null)
        {
            Messages.Message("BOR_War_Finale_SpireNotHere".Translate(), MessageTypeDefOf.RejectInput, false);
            return;
        }
        CameraJumper.TryHideWorld();
        if (Find.CurrentMap != map)
        {
            Current.Game.CurrentMap = map;
        }
        Find.DesignatorManager.Select(new Designator_Build(Def));
    }

    public void Built(Building_WarSpire built)
    {
        if (spire is not { Destroyed: false })
        {
            spire = built;
        }
    }

    // ---- Lighting it ----

    private List<Pawn> Umbrals => spire is { Spawned: true } ? spire.Map.mapPawns.FreeColonistsSpawned
        .Where(p => Umbral.IsUmbral(p) && !p.Downed && !p.InMentalState && p.CanReach(spire, PathEndMode.Touch, Danger.Deadly)).ToList() : new();

    public override string? StartBlocked() => SpireBlocked() ?? (Umbrals.Count == 0 ? "BOR_War_Finale_NoUmbral".Translate() : null);

    // What the spire itself waits for. Cheap enough to ask every tick, while someone is on their way to light it.
    public string? SpireBlocked()
    {
        if (Lit || !War.Running)
        {
            return "BOR_War_Finale_SpireBurns".Translate();
        }
        if (spire is not { Spawned: true })
        {
            return "BOR_War_Finale_NoSpire".Translate();
        }
        // Moved off the ground with whatever stood under it.
        if (!CanStandOn(spire.Map))
        {
            return "BOR_War_Finale_SpireNotHere".Translate();
        }
        return War.Wrath < Settings.lightingWrath ? "BOR_War_Finale_WrathShort".Translate(Settings.lightingWrath.ToString("0")) : null;
    }

    public override string StartLabel => "BOR_War_Finale_LightSpire".Translate();

    public override (string, BorTone, string) Outlook()
    {
        int hours = Mathf.RoundToInt(Settings.uploadHours - (RollCall().Any(a => a.Ready == WarReady.Ready && JobOf(a.Ally) == WarJob.BloodRite) ? Settings.bloodRiteHours : 0f));
        return ("BOR_War_Finale_UploadTakes".Translate(Hours(hours).ToStringTicksToPeriod()), BorTone.Warn, "BOR_War_Finale_UploadOutlook".Translate(Settings.assaultHours.ToString("0")));
    }

    // From the plan window: the Umbral closest to the spire goes to light it.
    public override void Start()
    {
        if (StartBlocked() is string blocked)
        {
            Messages.Message(blocked, MessageTypeDefOf.RejectInput, false);
            return;
        }
        Pawn umbral = Umbrals.MinBy(p => p.Position.DistanceToSquared(spire!.Position))!;
        Job job = JobMaker.MakeJob(BOR_WarFinaleDefOf.BOR_War_LightSpire, spire);
        job.playerForced = true;
        umbral.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        Messages.Message("BOR_War_Finale_LightingSpire".Translate(umbral.LabelShortCap), umbral, MessageTypeDefOf.NeutralEvent, false);
    }

    // The upload begins. There is no putting it out again.
    public void Light()
    {
        if (SpireBlocked() != null)
        {
            return;
        }
        Commit();
        litTick = Find.TickManager.TicksGame;
        length = Hours(Settings.uploadHours - (IsDoing(WarJob.BloodRite) ? Settings.bloodRiteHours : 0f));
        sent = 0;
        attackers.Clear();
        warband.Clear();
        War.StartUpload();
        WeatherEvent_WarBlast.Everywhere(spire);
        WarLetters.Send("BOR_War_Finale_UploadLabel", "BOR_War_Finale_UploadText_Dark", BOR_WarDefOf.BOR_War_Threat, Look, length.ToStringTicksToPeriod());
        if (FactionFor(WarJob.RaidingParty) is { } pirates)
        {
            Map map = spire!.Map;
            List<Pawn> party = Troops(WarJob.RaidingParty, pirates);
            IntVec3 entry = RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 found, map, 0.5f) ? found : CellFinder.RandomEdgeCell(map);
            WarForces.Place(party, map, entry, 8);
            Join(pirates, party);
        }
    }

    // ---- Holding it ----

    public override void Tick(int now)
    {
        // Destroyed, or its map is gone.
        if (spire is not { Spawned: true })
        {
            Fall();
            return;
        }
        if (!Lit)
        {
            return;
        }
        helpers.KeepTo(spire.Map);
        attackers.RemoveAll(p => !WarForces.Standing(p));
        if (warband.Count > 0 && attackers.Count == 0)
        {
            WarForces.SendOff(warband);
            warband.Clear();
        }
        if (now - litTick >= length)
        {
            War.End(won: true);
            return;
        }
        if (WarFinaleRules.AssaultDue(sent, Count, now - litTick, Hours(Settings.assaultHours)))
        {
            Assault();
        }
    }

    private void Assault()
    {
        sent++;
        if (Enemy is not { } crusade)
        {
            return;
        }
        Map map = spire!.Map;
        float points = StorytellerUtility.DefaultThreatPointsNow(map)
            * (float)WarFinaleRules.AssaultStrength(sent, Count, Settings.assaultFirst, Settings.assaultLast, IsDoing(WarJob.AmbushRoad));
        List<Pawn> wave = WarForces.Wave(crusade, points, map, spire);
        if (wave.Count == 0)
        {
            return;
        }
        bool last = sent >= Count;
        if (last)
        {
            Pawn champion = PawnGenerator.GeneratePawn(new PawnGenerationRequest(BOR_WarFinaleDefOf.BOR_Orientis_Champion, crusade, forceGenerateNewPawn: true));
            champion.health.AddHediff(BOR_WarFinaleDefOf.BOR_War_Champion);
            WarForces.Place(new[] { champion }, map, wave[0].Position, 4);
            wave[0].GetLord().AddPawn(champion);
            wave.Insert(0, champion);
        }
        attackers.AddRange(wave);
        WarLetters.Send("BOR_War_Finale_AssaultLabel", last ? "BOR_War_Finale_AssaultText_Last" : "BOR_War_Finale_AssaultText", BOR_WarDefOf.BOR_War_Threat, new LookTargets(wave));
        Find.TickManager.slower.SignalForceNormalSpeedShort();
        if (FactionFor(WarJob.Warband) is { } tribe)
        {
            MeetThem(tribe, points * Settings.warbandStrength, map, wave[0].Position);
        }
    }

    // The tribe's warriors stand between the crusaders and the spire, under their own command. They fight as nobody's people:
    // a tribe at war with the colony would turn on it as well.
    private void MeetThem(Faction tribe, float points, Map map, IntVec3 entry)
    {
        List<Pawn> fresh = WarForces.Make(tribe, points, map.Tile);
        Vector3 toSpire = (spire!.Position - entry).ToVector3().normalized;
        IntVec3 stand = (entry.ToVector3Shifted() + toSpire * 18f).ToIntVec3();
        stand = WarForces.NearBy(map, stand.InBounds(map) && stand.Standable(map) ? stand : entry, 8);
        WarForces.Place(fresh, map, stand, 7);
        foreach (Pawn pawn in fresh)
        {
            pawn.SetFaction(Faction.OfAncients);
        }
        LordMaker.MakeNewLord(Faction.OfAncients, new LordJob_DefendPoint(stand, wanderRadius: 8f, defendRadius: 34f, addFleeToil: false), map, fresh);
        warband.AddRange(fresh);
    }

    // ---- The end ----

    // Nothing is lost with one that was never lit, but the work.
    private void Fall()
    {
        TargetInfo where = fellAt;
        spire = null;
        fell = false;
        fellAt = TargetInfo.Invalid;
        if (!Lit)
        {
            return;
        }
        Stop();
        StandDown(0f);
        War.SetBack(Settings.fallenWrath);
        WarLetters.Send("BOR_War_Finale_SpireFellLabel", "BOR_War_Finale_SpireFellText", BOR_WarDefOf.BOR_War_Threat, where.IsValid && where.Map != null ? new LookTargets(where) : LookTargets.Invalid,
            Settings.fallenWrath.ToString("0"));
    }

    private void Stop()
    {
        litTick = -1;
        WarForces.SendOff(warband);
        warband.Clear();
        attackers.Clear();
    }

    // Whoever is still attacking has nothing left to fight for, and goes home.
    public override void Close()
    {
        WarForces.SendOff(attackers);
        Stop();
        base.Close();
    }

    public override bool Watched => Lit && spire is { Spawned: true };

    public override WarBarInfo? Bar()
    {
        if (!Watched || spire == null)
        {
            return null;
        }
        int elapsed = Find.TickManager.TicksGame - litTick;
        int next = (sent + 1) * Hours(Settings.assaultHours) - elapsed;
        string right = sent >= Count ? "BOR_War_Finale_NoMoreAssaults".Translate()
            : (sent == Count - 1 ? "BOR_War_Finale_LastAssaultIn" : "BOR_War_Finale_NextAssaultIn").Translate(Math.Max(0, next).ToStringTicksToPeriod(allowSeconds: false));
        return new WarBarInfo("BOR_War_Finale_BarUpload".Translate(), Part.ToStringPercent(), Part,
            "BOR_War_Finale_BarSpire".Translate((spire.HitPoints / (float)spire.MaxHitPoints).ToStringPercent()), right);
    }

    // ---- Dev ----

    public override void DevNext()
    {
        if (Lit && sent < Count)
        {
            Assault();
        }
    }

    // Everything but the last hour.
    public override void DevSkip()
    {
        if (Lit)
        {
            litTick = Find.TickManager.TicksGame - length + GenDate.TicksPerHour;
            sent = Math.Max(sent, Count - 1);
        }
    }

    public override string DevReport() => $"Upload: spire {spire}, lit at {litTick}, length {length}, assaults {sent}/{(Lit ? Count : 0)}, attackers {attackers.Count}, warband {warband.Count}.";

    public override void ExposeData()
    {
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            attackers.RemoveAll(p => !WarForces.Standing(p));
            warband.RemoveAll(p => p == null || p.Dead || p.Destroyed || !p.Spawned);
        }
        base.ExposeData();
        Scribe_Values.Look(ref litTick, "litTick", -1);
        Scribe_Values.Look(ref length, "length");
        Scribe_Values.Look(ref sent, "sent");
        Scribe_Collections.Look(ref attackers, "attackers", LookMode.Reference);
        Scribe_Collections.Look(ref warband, "warband", LookMode.Reference);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            attackers ??= new List<Pawn>();
            attackers.RemoveAll(p => p == null);
            warband ??= new List<Pawn>();
            warband.RemoveAll(p => p == null);
        }
    }
}
