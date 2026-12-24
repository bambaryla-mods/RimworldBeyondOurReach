using RimWorld;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// How an ally stands before the last battle.
public enum WarReady
{
    // Nobody has won them over.
    Absent,
    // Turned against the colony.
    Lost,
    // Fought lately, and not back yet.
    Resting,
    Ready
}

public readonly record struct WarRollCall(WarAlly Ally, Faction? Faction, WarReady Ready, int RestTicks);

// What the bar on screen shows: a bar with its name and value, and a line below it.
public record WarBarInfo(string Title, string Value, float Part, string Left, string Right);

// The last battle, from the day chapter 5 opens: the upload for the Dark, the strike on it for the Light. Not a quest,
// because the war ends with it and nothing may make it go missing. Keeps the plan for the allies and the fighters they lend.
public abstract class WarFinale : IExposable
{
    public const int CheckInterval = 60;

    private Dictionary<WarAlly, WarJob> plan = new();
    // Until when each ally is away after a battle.
    private Dictionary<WarAlly, int> resting = new();
    // Who takes part in the battle under way, with the job they had when it began.
    private Dictionary<WarAlly, WarJob> fighting = new();
    protected Building_WarSpire? spire;
    // The spire was destroyed, and the finale hasn't answered it yet: it does that on its own time, not in the middle of
    // whatever destroyed it.
    protected bool fell;
    protected TargetInfo fellAt = TargetInfo.Invalid;
    protected WarHelpers helpers = new();

    protected static GameComponent_War War => GameComponent_War.Instance;

    protected static WarSettingsDef Settings => GameComponent_War.Settings;

    protected static int Hours(float hours) => Mathf.RoundToInt(hours * GenDate.TicksPerHour);

    protected static Faction? Enemy => Find.FactionManager.FirstFactionOfDef(War.EnemyDef);

    public Building_WarSpire? Spire => spire;

    // ---- What each side does in its own way ----

    // Whether a battle is being fought, so that nothing about the plan can change.
    public abstract bool Fighting { get; }

    // Chapter 5 has just opened.
    public virtual void Open()
    {
    }

    // The tracker has gone over to the upload.
    public virtual void UploadStarted()
    {
    }

    // Once a second, from chapter 5 to the end of the war.
    public abstract void Tick(int now);

    // Told by the spire itself when it is destroyed or taken down. One that goes with its map says nothing.
    public void SpireFell(TargetInfo where)
    {
        spire = null;
        fell = true;
        fellAt = where;
    }

    // Enemies have stepped out of a ship.
    public virtual void Landed(List<Pawn> enemies)
    {
    }

    // Whether there is something to watch on the bar. Asked every frame.
    public abstract bool Watched { get; }

    // Null when there isn't.
    public abstract WarBarInfo? Bar();

    // Where "Show" leads.
    public abstract LookTargets Look { get; }

    // Why the battle can't be started from the plan, or null.
    public abstract string? StartBlocked();

    public abstract string StartLabel { get; }

    // The colony already stands before the spire, and the battle waits only for the plan.
    public virtual bool AtTheGates => false;

    // The plan has been settled.
    public abstract void Start();

    // How hard it will be, in a few words and a line.
    public abstract (string word, BorTone tone, string text) Outlook();

    // The war is over, or forgotten.
    public virtual void Close()
    {
        helpers.SendOff();
        fighting.Clear();
    }

    public abstract string DevReport();

    public abstract void DevNext();

    public abstract void DevSkip();

    // ---- The plan ----

    public WarJob JobOf(WarAlly ally)
    {
        (WarJob first, WarJob second) = WarFinaleRules.Jobs(ally);
        WarJob job = WarFinaleRules.JobOr(ally, plan.TryGetValue(ally, out WarJob chosen) ? chosen : WarJob.None);
        return CanDo(job) ? job : job == first ? second : first;
    }

    // Some jobs can be done only once in a war.
    public virtual bool CanDo(WarJob job) => true;

    public void SetJob(WarAlly ally, WarJob job) => plan[ally] = job;

    // Every ally the side can have, and how each of them stands now.
    public IEnumerable<WarRollCall> RollCall()
    {
        int now = Find.TickManager.TicksGame;
        List<(WarAlly ally, Faction faction, bool stands)> won = War.Missions.Won.ToList();
        foreach (WarAlly ally in Enum.GetValues<WarAlly>().Where(a => a != WarAlly.None && WarMissionRules.SideOf(a) == War.Side))
        {
            (_, Faction? faction, bool stands) = won.FirstOrDefault(w => w.ally == ally);
            int rest = resting.TryGetValue(ally, out int until) ? Math.Max(0, until - now) : 0;
            yield return new WarRollCall(ally, faction, faction == null ? WarReady.Absent : !stands ? WarReady.Lost : rest > 0 ? WarReady.Resting : WarReady.Ready, rest);
        }
    }

    // The battle begins: those who are ready do what the plan says.
    protected void Commit()
    {
        fighting.Clear();
        foreach (WarRollCall ally in RollCall().Where(a => a.Ready == WarReady.Ready))
        {
            fighting[ally.Ally] = JobOf(ally.Ally);
        }
    }

    // The battle is over without a win. Those who fought need time before they can come again.
    protected void StandDown(float restDays)
    {
        helpers.SendOff();
        foreach (WarAlly ally in fighting.Keys)
        {
            resting[ally] = Find.TickManager.TicksGame + (int)(restDays * GenDate.TicksPerDay);
        }
        fighting.Clear();
    }

    protected IReadOnlyCollection<WarJob> Doing => fighting.Values;

    protected bool IsDoing(WarJob job) => fighting.ContainsValue(job);

    // The people behind a job that is being done; null when nobody does it, or they are no more.
    protected Faction? FactionFor(WarJob job)
    {
        foreach ((WarAlly ally, WarJob doing) in fighting)
        {
            if (doing == job)
            {
                return War.Missions.Won.FirstOrDefault(w => w.ally == ally).faction;
            }
        }
        return null;
    }

    // ---- Fighters lent to the colony ----

    public bool IsHelper(Pawn pawn) => helpers.Has(pawn);

    // Called by the ship that brought them, or when they walk in: from here on they follow the player's orders.
    public void Join(Faction home, List<Pawn> pawns)
    {
        helpers.Join(home, pawns);
        Messages.Message("BOR_War_MissionHelpers".Translate(home.NameOrEmpty()), pawns, MessageTypeDefOf.PositiveEvent);
    }

    // The fighters a job lends, as the settings name them. Those of a DLC that isn't there are left out.
    protected static List<Pawn> Troops(WarJob job, Faction home) => Settings.troops.Where(t => t.job == job).SelectMany(t => t.kinds)
        .SelectMany(k => DefDatabase<PawnKindDef>.GetNamedSilentFail(k.kind) is { } kind ? Enumerable.Repeat(kind, k.count) : Enumerable.Empty<PawnKindDef>())
        .Select(kind => PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, home, forceGenerateNewPawn: true))).ToList();

    // The colony's own still on the map, without the lent fighters, those inside things included.
    protected List<Pawn> Own(Map map) => map.mapPawns.PawnsInFaction(Faction.OfPlayer).Where(p => WarForces.Ours(p) && !helpers.Has(p)).ToList();

    public virtual void ExposeData()
    {
        if (Scribe.mode == LoadSaveMode.Saving && spire is { Destroyed: true })
        {
            spire = null;
        }
        Scribe_Collections.Look(ref plan, "plan", LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref resting, "resting", LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref fighting, "fighting", LookMode.Value, LookMode.Value);
        Scribe_References.Look(ref spire, "spire");
        Scribe_Values.Look(ref fell, "fell");
        Scribe_Deep.Look(ref helpers!, "helpers");
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            plan ??= new Dictionary<WarAlly, WarJob>();
            resting ??= new Dictionary<WarAlly, int>();
            fighting ??= new Dictionary<WarAlly, WarJob>();
            helpers ??= new WarHelpers();
        }
    }
}
