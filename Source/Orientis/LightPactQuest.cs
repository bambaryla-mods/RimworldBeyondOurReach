using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;

namespace BeyondOurReach;

// The deed a pact of the light asks for. Saved by name: append only.
public enum LightPactObjective
{
    TendEnemies,
    ReleasePrisoners,
    GiftFaction,
    TameAnimals,
    HealOutsiders,
    BuryDead,
    AidAlly,
    FreeSlave
}

// Rolls the deed of a pact of the light. The counts are tuned in the BOR_LightPact quest script.
public class QuestNode_Root_LightPact : QuestNode
{
    public int enemies = 5;
    public int prisoners = 2;
    // Market value, in silver.
    public int giftValue = 1500;
    public int animals = 5;
    public int installs = 2;
    public int burials = 10;
    // Market value of food and medicine, in silver.
    public int aidValue = 1000;
    public float durationDays = 15f;
    // About three days of caravan travel, so the settlement can be reached in time.
    public float maxSettlementDistance = 25f;

    // Dev only: the next pact made asks for this deed, if it can.
    public static LightPactObjective? forcedObjective;

    public static QuestNode_Root_LightPact Settings => (QuestNode_Root_LightPact)BOR_LightPactDefOf.BOR_LightPact.root;

    public static int DurationTicks => (int)(Settings.durationDays * GenDate.TicksPerDay);

    public static string DurationLabel => DurationTicks.ToStringTicksToPeriod();

    protected override bool TestRunInt(Slate slate) => true;

    protected override void RunInt()
    {
        Slate slate = QuestGen.slate;
        Quest quest = QuestGen.quest;
        Pawn pawn = slate.Get<Pawn>("pawn");
        ResearchProjectDef? research = slate.Get<ResearchProjectDef>("research");
        QuestPart_LightPact part = new()
        {
            research = research,
            isTouch = research == null,
            touchPart = slate.Get<BodyPartRecord>("touchPart"),
            pactMaker = pawn,
            bench = slate.Get<Thing>("bench"),
            durationTicks = DurationTicks,
            inSignalEnable = slate.Get<string>("inSignal")
        };

        List<LightPactObjective> pool = new()
        {
            LightPactObjective.TendEnemies, LightPactObjective.TameAnimals, LightPactObjective.HealOutsiders, LightPactObjective.BuryDead
        };
        // Past its guard a deed can still come up when an expedition can do it (see LightPacts.ExpeditionSite).
        if (Find.Maps.Any(m => m.IsPlayerHome && m.mapPawns.PrisonersOfColonySpawnedCount > 0) || LightPacts.SiteFor(LightPactObjective.ReleasePrisoners) != null)
        {
            pool.Add(LightPactObjective.ReleasePrisoners);
        }
        if (Find.FactionManager.AllFactionsVisible.Any(f => !f.IsPlayer && !f.defeated && f.def.humanlikeFaction
            && !f.def.permanentEnemy && !f.HostileTo(Faction.OfPlayer)))
        {
            pool.Add(LightPactObjective.GiftFaction);
        }
        Settlement? settlement = PickSettlement();
        if (settlement != null)
        {
            pool.Add(LightPactObjective.AidAlly);
        }
        Pawn? slave = PickSlave();
        if (slave != null || LightPacts.SiteFor(LightPactObjective.FreeSlave) != null)
        {
            pool.Add(LightPactObjective.FreeSlave);
        }

        part.objective = forcedObjective is LightPactObjective forced && pool.Contains(forced) ? forced : pool.RandomElement();
        forcedObjective = null;
        switch (part.objective)
        {
            case LightPactObjective.TendEnemies:
                part.goal = enemies;
                part.objectiveText = "BOR_LightPact_Obj_TendEnemies".Translate(enemies);
                break;
            case LightPactObjective.ReleasePrisoners:
                part.goal = prisoners;
                part.objectiveText = "BOR_LightPact_Obj_ReleasePrisoners".Translate(prisoners);
                break;
            case LightPactObjective.GiftFaction:
                part.goal = giftValue;
                part.objectiveText = "BOR_LightPact_Obj_GiftFaction".Translate(giftValue);
                break;
            case LightPactObjective.TameAnimals:
                part.goal = animals;
                part.objectiveText = "BOR_LightPact_Obj_TameAnimals".Translate(animals);
                break;
            case LightPactObjective.HealOutsiders:
                part.goal = installs;
                part.objectiveText = "BOR_LightPact_Obj_HealOutsiders".Translate(installs);
                break;
            case LightPactObjective.BuryDead:
                part.goal = burials;
                part.objectiveText = "BOR_LightPact_Obj_BuryDead".Translate(burials);
                break;
            case LightPactObjective.AidAlly:
                part.goal = aidValue;
                part.settlement = settlement;
                part.objectiveText = "BOR_LightPact_Obj_AidAlly".Translate(aidValue, settlement!.LabelCap, settlement.Faction.Name);
                break;
            case LightPactObjective.FreeSlave:
                part.goal = 1;
                part.target = slave;
                part.objectiveText = slave != null
                    ? "BOR_LightPact_Obj_FreeSlave".Translate(slave.LabelShortCap)
                    : "BOR_LightPact_Obj_FreeSlaveAny".Translate();
                break;
        }
        quest.AddPart(part);

        string reward = part.RewardLabel;
        string description = "BOR_LightPact_QuestDescription".Translate(pawn.LabelShortCap, reward, part.objectiveText, DurationLabel).Resolve();
        if (LightPacts.SiteFor(part.objective) is string site)
        {
            description += "\n\n" + "BOR_LightPact_ExpeditionHint".Translate(site).Resolve();
        }
        slate.Set("resolvedQuestName", "BOR_LightPact_QuestName".Translate(reward).Resolve());
        slate.Set("resolvedQuestDescription", description);
    }

    // A settlement of a faction that is not hostile to the colony, in caravan reach of a home map: an ally if there is one.
    private Settlement? PickSettlement()
    {
        List<Map> homes = Find.Maps.Where(m => m.IsPlayerHome).ToList();
        List<Settlement> inRange = Find.WorldObjects.Settlements.Where(s =>
            s.Faction != null && !s.Faction.IsPlayer && !s.Faction.Hidden && !s.Faction.def.permanentEnemy && !s.Faction.HostileTo(Faction.OfPlayer)
            && homes.Any(m => m.Tile.Layer == s.Tile.Layer && Find.WorldGrid.ApproxDistanceInTiles(m.Tile, s.Tile) <= maxSettlementDistance)).ToList();
        List<Settlement> allies = inRange.Where(s => s.Faction.PlayerRelationKind == FactionRelationKind.Ally).ToList();
        return (allies.Count > 0 ? allies : inRange).RandomElementWithFallback();
    }

    // A slave of the colony on a home map. Slavery needs Ideology.
    private static Pawn? PickSlave()
    {
        if (!ModsConfig.IdeologyActive)
        {
            return null;
        }
        return Find.Maps.Where(m => m.IsPlayerHome).SelectMany(m => m.mapPawns.SlavesOfColonySpawned)
            .Where(p => p.RaceProps.Humanlike).RandomElementWithFallback();
    }
}

// Tracks a pact of the light: counts the deeds, watches the clock and the pawns it depends on, and settles it.
// A kept pact grants its research, or the touch of the holy to the pawn who made it. A broken one empties the caches.
public class QuestPart_LightPact : QuestPartActivable
{
    private const int LongTickInterval = GenTicks.TickLongInterval;

    // Null for a touch pact.
    public ResearchProjectDef? research;
    public bool isTouch;
    public BodyPartRecord? touchPart;
    public LightPactObjective objective;
    public string objectiveText = "";
    public int goal;
    public int progress;
    public int durationTicks;
    public Pawn? pactMaker;
    // The slave to free, when the pact names one.
    public Pawn? target;
    public Thing? bench;
    public Settlement? settlement;
    // Enemies already tended: each counts once.
    public List<int> tended = new();

    public int TicksLeft => State == QuestPartState.Enabled ? enableTick + durationTicks - Find.TickManager.TicksGame : 0;

    // Gifts and aid are counted in silver.
    public bool CountedInSilver => objective == LightPactObjective.GiftFaction || objective == LightPactObjective.AidAlly;

    // What is still owed.
    public int Remaining => State == QuestPartState.Enabled ? System.Math.Max(0, goal - progress) : 0;

    public string RewardLabel => research != null
        ? research.LabelCap.ToString()
        : pactMaker != null && touchPart != null
            ? "BOR_LightPact_TouchFor".Translate(pactMaker.LabelShortCap, touchPart.Label).Resolve()
            : "BOR_LightPact_Touch".Translate().Resolve();

    private string ProgressLine => (CountedInSilver ? "BOR_LightPact_ProgressSilver" : "BOR_LightPact_Progress").Translate(progress, goal).Resolve();

    // Shown on the blessing bench.
    public string StatusLine => objectiveText + " " + ProgressLine;

    public override string ExpiryInfoPart => quest.Historical ? null! : "BOR_LightPact_TimeLeft".Translate(TicksLeft.ToStringTicksToPeriod());

    public override string DescriptionPart => State == QuestPartState.Enabled ? ProgressLine : null!;

    public override IEnumerable<GlobalTargetInfo> QuestLookTargets
    {
        get
        {
            if (bench is { Spawned: true })
            {
                yield return bench;
            }
            if (settlement is { Destroyed: false })
            {
                yield return settlement;
            }
            if (target != null)
            {
                yield return target;
            }
        }
    }

    public override bool QuestPartReserves(Pawn p) => State == QuestPartState.Enabled && p == target;

    // Dead, destroyed or no longer the colony's. Read off the pawn itself, never off a map: a pawn away with a caravan
    // or an expedition is not gone.
    private static bool Gone(Pawn? p) => p == null || p.Dead || p.Destroyed || p.Faction != Faction.OfPlayer;

    public override void QuestPartTick()
    {
        if (TicksLeft <= 0)
        {
            Fail("BOR_LightPact_Reason_Expired".Translate());
            return;
        }
        if (Find.TickManager.TicksGame % LongTickInterval != 0)
        {
            return;
        }
        if (isTouch && TouchLostReason() is string lost)
        {
            EndQuietly(lost);
            return;
        }
        if (objective == LightPactObjective.FreeSlave && target != null && (target.Dead || target.Destroyed || !target.IsSlaveOfColony))
        {
            ReleaseNamedSlave();
        }
    }

    // Why the touch can no longer be given, or null while it can.
    private string? TouchLostReason()
    {
        if (Gone(pactMaker))
        {
            return "BOR_LightPact_Reason_MakerLost".Translate(pactMaker?.LabelShortCap ?? "?");
        }
        if (Blessings.HasTouch(pactMaker!))
        {
            return "BOR_LightPact_Reason_AlreadyTouched".Translate(pactMaker!.LabelShortCap);
        }
        if (touchPart == null || !Blessings.Blessable(pactMaker!, Blessings.BenchParts).Contains(touchPart))
        {
            return "BOR_LightPact_Reason_PartLost".Translate(pactMaker!.LabelShortCap);
        }
        return null;
    }

    // The named slave can no longer be freed. If an expedition can still pay, the pact carries on for any slave;
    // otherwise nothing is left to do and it ends without the beam.
    private void ReleaseNamedSlave()
    {
        string name = target?.LabelShortCap ?? "?";
        if (LightPacts.SiteFor(LightPactObjective.FreeSlave) == null)
        {
            EndQuietly("BOR_LightPact_Reason_SlaveLost".Translate(name));
            return;
        }
        string old = objectiveText;
        target = null;
        objectiveText = "BOR_LightPact_Obj_FreeSlaveAny".Translate();
        if (quest?.description.RawText is string text && !old.NullOrEmpty())
        {
            quest.description = text.Replace(old, objectiveText);
        }
    }

    public void Count(int n = 1)
    {
        if (State != QuestPartState.Enabled || n <= 0)
        {
            return;
        }
        progress += n;
        if (progress >= goal)
        {
            Succeed();
        }
    }

    // Progress made away from the colony's maps (an expedition).
    public void AddProgress(int n) => Count(n);

    public void Succeed()
    {
        if (State != QuestPartState.Enabled)
        {
            return;
        }
        if (isTouch && TouchLostReason() is string lost)
        {
            EndQuietly(lost);
            return;
        }
        string reward = RewardLabel;
        Complete();
        if (isTouch)
        {
            // A part already blessed at the bench gives that blessing up for the lasting one.
            Hediff? old = pactMaker!.health.hediffSet.hediffs.FirstOrDefault(h => h.def == BOR_OrientisDefOf.BOR_Blessing && h.Part == touchPart);
            if (old != null)
            {
                pactMaker.health.RemoveHediff(old);
            }
            pactMaker.health.AddHediff(Blessings.Touch, touchPart);
        }
        else if (research != null && !research.IsFinished)
        {
            Find.ResearchManager.FinishProject(research, true, pactMaker is { Dead: false } ? pactMaker : null);
        }
        Find.LetterStack.ReceiveLetter("BOR_LightPact_SuccessLabel".Translate(), "BOR_LightPact_SuccessText".Translate(reward),
            LetterDefOf.PositiveEvent, isTouch ? pactMaker : bench is { Spawned: true } ? bench : LookTargets.Invalid, null, quest);
        quest.End(QuestEndOutcome.Success, sendLetter: false);
    }

    // Every broken pact is answered, abandoned ones too: a golden beam strikes the meditation caches and empties them.
    public void Fail(string reason)
    {
        if (State != QuestPartState.Enabled)
        {
            return;
        }
        string reward = RewardLabel;
        Complete();
        Thing? struck = LightPacts.Punish(bench);
        string text = (struck != null ? "BOR_LightPact_FailedText" : "BOR_LightPact_FailedTextNoCache").Translate(reward, reason);
        Find.LetterStack.ReceiveLetter("BOR_LightPact_FailedLabel".Translate(), text, LetterDefOf.NegativeEvent,
            struck != null ? struck : LookTargets.Invalid, null, quest);
        quest.End(QuestEndOutcome.Fail, sendLetter: false);
    }

    // The deed can no longer be done through no fault of the colony: no reward, and no beam.
    public void EndQuietly(string reason)
    {
        if (State != QuestPartState.Enabled)
        {
            return;
        }
        string reward = RewardLabel;
        Complete();
        Find.LetterStack.ReceiveLetter("BOR_LightPact_EndedLabel".Translate(), "BOR_LightPact_EndedText".Translate(reward, reason),
            LetterDefOf.NeutralEvent, bench is { Spawned: true } ? bench : LookTargets.Invalid, null, quest);
        quest.End(QuestEndOutcome.Unknown, sendLetter: false);
    }

    // Dev only.
    public void DevSetTicksLeft(int ticks) => durationTicks = Find.TickManager.TicksGame - enableTick + ticks;

    // The quest stays in the history; nothing there needs these, and dead or destroyed ones would not load cleanly.
    public override void Cleanup()
    {
        base.Cleanup();
        pactMaker = null;
        target = null;
        bench = null;
        settlement = null;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Defs.Look(ref research, "research");
        Scribe_Values.Look(ref isTouch, "isTouch");
        Scribe_BodyParts.Look(ref touchPart, "touchPart");
        Scribe_Values.Look(ref objective, "objective");
        Scribe_Values.Look(ref objectiveText, "objectiveText", "");
        Scribe_Values.Look(ref goal, "goal");
        Scribe_Values.Look(ref progress, "progress");
        Scribe_Values.Look(ref durationTicks, "durationTicks");
        Scribe_References.Look(ref pactMaker, "pactMaker");
        Scribe_References.Look(ref target, "target");
        Scribe_References.Look(ref bench, "bench");
        Scribe_References.Look(ref settlement, "settlement");
        Scribe_Collections.Look(ref tended, "tended", LookMode.Value);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            tended ??= new List<int>();
            objectiveText ??= "";
        }
    }
}
