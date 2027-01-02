using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using UnityEngine;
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
        if (LightPacts.SiteFor(part.objective, part.settlement) is string site)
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
    // The dead already buried: each counts once, however often they are dug up and laid down again.
    public List<int> buried = new();

    public int TicksLeft => State == QuestPartState.Enabled ? enableTick + durationTicks - Find.TickManager.TicksGame : 0;

    // The tick this pact runs out on. An expedition offered for the pact carries it as its deadline, which is how a
    // returning squad is matched to the pact it left for.
    public int EndTick => enableTick + durationTicks;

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
        // Rolled past its guard for an expedition's camp, and the camp is no longer on offer. Without Ideology the
        // colony can never hold a slave, so nothing is left that could pay: no reward, and no beam.
        else if (objective == LightPactObjective.FreeSlave && target == null && !ModsConfig.IdeologyActive
            && LightPacts.SiteFor(LightPactObjective.FreeSlave) == null)
        {
            EndQuietly("BOR_LightPact_Reason_NoSlaveToFree".Translate());
        }
    }

    // Why the touch can no longer be given, or null while it can.
    private string? TouchLostReason()
    {
        if (Gone(pactMaker))
        {
            return "BOR_LightPact_Reason_MakerLost".Translate(pactMaker?.LabelShortCap ?? "?");
        }
        if (touchPart != null && Blessings.Touched(pactMaker!, touchPart))
        {
            return "BOR_LightPact_Reason_AlreadyTouched".Translate(pactMaker!.LabelShortCap, touchPart.Label);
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
        WarPact.Kept(this);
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
        Scribe_Collections.Look(ref buried, "buried", LookMode.Value);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            tended ??= new List<int>();
            buried ??= new List<int>();
            objectiveText ??= "";
        }
    }
}

// The good deeds a pact of the light counts. Each hook only acts while a pact with its deed is under way.
// Patched via the assembly-wide PatchAll in SettingsWindowPatch.
public static class LightPactDeeds
{
    private static QuestPart_LightPact? PactFor(LightPactObjective objective) =>
        LightPacts.Active is { } pact && pact.objective == objective ? pact : null;

    private static bool OfColony(Pawn? p) => p != null && p.Faction == Faction.OfPlayer;

    private static int Silver(float marketValue) => Mathf.Max(0, Mathf.RoundToInt(marketValue));

    private static bool IsAid(ThingDef def) => def.IsNutritionGivingIngestible || def.IsMedicine;

    // Tending an enemy: someone of a faction hostile to the colony. A prisoner keeps their faction, so they count.
    // Each enemy counts once.
    [HarmonyPatch(typeof(TendUtility), nameof(TendUtility.DoTend))]
    public static class TendUtility_DoTend_Patch
    {
        public static void Prefix(Pawn patient, out bool __state) => __state = patient?.health != null && patient.health.HasHediffsNeedingTend();

        public static void Postfix(Pawn doctor, Pawn patient, bool __state)
        {
            if (!__state || !OfColony(doctor) || PactFor(LightPactObjective.TendEnemies) is not { } pact)
            {
                return;
            }
            if (patient.RaceProps.Humanlike && patient.Faction != null && patient.Faction.HostileTo(Faction.OfPlayer)
                && !pact.tended.Contains(patient.thingIDNumber))
            {
                pact.tended.Add(patient.thingIDNumber);
                pact.Count();
            }
        }
    }

    // A prisoner of the colony let go, back to their own people. One of the colony's own, arrested and let out again,
    // is not a prisoner set free.
    [HarmonyPatch(typeof(GenGuest), nameof(GenGuest.PrisonerRelease))]
    public static class GenGuest_PrisonerRelease_Patch
    {
        public static void Prefix(Pawn p, out bool __state) =>
            __state = p != null && p.RaceProps.Humanlike && p.IsPrisonerOfColony && p.Faction != Faction.OfPlayer;

        public static void Postfix(bool __state)
        {
            if (__state)
            {
                PactFor(LightPactObjective.ReleasePrisoners)?.Count();
            }
        }
    }

    // A slave of the colony set free: the named one, or any when the pact names none.
    [HarmonyPatch(typeof(GenGuest), nameof(GenGuest.EmancipateSlave))]
    public static class GenGuest_EmancipateSlave_Patch
    {
        public static void Prefix(Pawn slave, out bool __state) => __state = slave != null && slave.IsSlaveOfColony;

        public static void Postfix(Pawn slave, bool __state)
        {
            if (__state && PactFor(LightPactObjective.FreeSlave) is { } pact && (pact.target == null || pact.target == slave))
            {
                pact.Count();
            }
        }
    }

    // Gifts handed over in a trade window: from a caravan at a settlement, or to a visiting trader. The value is read
    // before the trade resolves, as the things are gone afterwards. Food and medicine given at the pact's settlement
    // pay an aid pact; anything given to anyone pays a gift pact.
    [HarmonyPatch(typeof(FactionGiftUtility), nameof(FactionGiftUtility.GiveGift), typeof(List<Tradeable>), typeof(Faction), typeof(GlobalTargetInfo))]
    public static class FactionGiftUtility_GiveGift_Tradeables_Patch
    {
        public static void Prefix(List<Tradeable> tradeables, GlobalTargetInfo lookTarget, out int __state)
        {
            __state = 0;
            QuestPart_LightPact? pact = LightPacts.Active;
            if (pact == null || tradeables == null || !pact.CountedInSilver)
            {
                return;
            }
            bool aid = pact.objective == LightPactObjective.AidAlly;
            if (aid && (pact.settlement == null || (TradeSession.trader as Settlement ?? lookTarget.WorldObject as Settlement) != pact.settlement))
            {
                return;
            }
            float value = 0f;
            foreach (Tradeable t in tradeables)
            {
                if (t.ActionToDo == TradeAction.PlayerSells && t.AnyThing != null && (!aid || IsAid(t.ThingDef)))
                {
                    value += t.AnyThing.MarketValue * Mathf.Abs(t.CountToTransfer);
                }
            }
            __state = Silver(value);
        }

        public static void Postfix(int __state)
        {
            if (__state > 0)
            {
                LightPacts.Active?.Count(__state);
            }
        }
    }

    // Gifts sent by transport pod to a settlement.
    [HarmonyPatch(typeof(FactionGiftUtility), nameof(FactionGiftUtility.GiveGift), typeof(List<ActiveTransporterInfo>), typeof(Settlement))]
    public static class FactionGiftUtility_GiveGift_Pods_Patch
    {
        public static void Prefix(List<ActiveTransporterInfo> pods, Settlement giveTo, out int __state)
        {
            __state = 0;
            QuestPart_LightPact? pact = LightPacts.Active;
            if (pact == null || pods == null || !pact.CountedInSilver)
            {
                return;
            }
            bool aid = pact.objective == LightPactObjective.AidAlly;
            if (aid && (pact.settlement == null || giveTo != pact.settlement))
            {
                return;
            }
            float value = 0f;
            foreach (ActiveTransporterInfo pod in pods)
            {
                foreach (Thing thing in pod.innerContainer)
                {
                    if (!aid || IsAid(thing.def))
                    {
                        value += thing.MarketValue * thing.stackCount;
                    }
                }
            }
            __state = Silver(value);
        }

        public static void Postfix(int __state)
        {
            if (__state > 0)
            {
                LightPacts.Active?.Count(__state);
            }
        }
    }

    // A wild animal tamed by the colony. Recruiting people goes through the same method and does not count.
    [HarmonyPatch(typeof(InteractionWorker_RecruitAttempt), nameof(InteractionWorker_RecruitAttempt.DoRecruit),
        new[] { typeof(Pawn), typeof(Pawn), typeof(string), typeof(string), typeof(bool), typeof(bool) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Out, ArgumentType.Normal, ArgumentType.Normal })]
    public static class InteractionWorker_RecruitAttempt_DoRecruit_Patch
    {
        public static void Prefix(Pawn recruitee, out bool __state) => __state = recruitee != null && recruitee.RaceProps.Animal && recruitee.Faction == null;

        public static void Postfix(Pawn recruiter, Pawn recruitee, bool __state)
        {
            if (__state && OfColony(recruiter) && recruitee.Faction == Faction.OfPlayer)
            {
                PactFor(LightPactObjective.TameAnimals)?.Count();
            }
        }
    }

    // An organ, prosthetic or implant given to someone who is not of the colony, by the colony's own doctor. The part is
    // looked at before and after, so a botched surgery does not count.
    [HarmonyPatch]
    public static class Recipe_Install_Patch
    {
        public static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Recipe_InstallArtificialBodyPart), nameof(RecipeWorker.ApplyOnPawn));
            yield return AccessTools.Method(typeof(Recipe_InstallNaturalBodyPart), nameof(RecipeWorker.ApplyOnPawn));
            yield return AccessTools.Method(typeof(Recipe_InstallImplant), nameof(RecipeWorker.ApplyOnPawn));
        }

        private static int Count(Pawn pawn, BodyPartRecord part, HediffDef def) =>
            pawn.health.hediffSet.hediffs.Count(h => h.def == def && h.Part == part);

        // A natural part in place: not missing and not covered by an added part.
        private static bool Natural(Pawn pawn, BodyPartRecord part) =>
            !pawn.health.hediffSet.PartIsMissing(part) && !pawn.health.hediffSet.PartOrAnyAncestorHasDirectlyAddedParts(part);

        // A natural part with nothing wrong with it.
        private static bool Healthy(Pawn pawn, BodyPartRecord part) =>
            Natural(pawn, part) && pawn.health.hediffSet.GetPartHealth(part) >= Orientis.MaxHealth(part, pawn) - 0.01f;

        // -1 when this surgery cannot count; otherwise what the part looked like before it.
        public static void Prefix(RecipeWorker __instance, Pawn pawn, BodyPartRecord part, Pawn billDoer, out int __state)
        {
            __state = -1;
            if (pawn == null || part == null || !OfColony(billDoer) || !pawn.RaceProps.Humanlike || pawn.Faction == Faction.OfPlayer
                || PactFor(LightPactObjective.HealOutsiders) == null)
            {
                return;
            }
            HediffDef? adds = __instance.recipe?.addsHediff;
            // A healthy limb cut off for a part no better than it is harm, not healing. Implants, and parts better
            // than nature, are gifts wherever they go.
            if (__instance is Recipe_InstallArtificialBodyPart && Healthy(pawn, part) && !(adds?.addedPartProps?.betterThanNatural ?? false))
            {
                return;
            }
            __state = adds != null ? Count(pawn, part, adds) : Natural(pawn, part) ? 1 : 0;
        }

        public static void Postfix(RecipeWorker __instance, Pawn pawn, BodyPartRecord part, int __state)
        {
            if (__state < 0 || pawn.Dead)
            {
                return;
            }
            HediffDef? adds = __instance.recipe?.addsHediff;
            bool installed = adds != null ? Count(pawn, part, adds) > __state : __state == 0 && Natural(pawn, part);
            if (installed)
            {
                PactFor(LightPactObjective.HealOutsiders)?.Count();
            }
        }
    }

    // A dead person laid in one of the colony's graves or sarcophagi. The burying job never calls TryAcceptThing: it deposits
    // the corpse with a plain container transfer and then notifies the grave, which is where vanilla itself counts the burying,
    // so the deed is counted there too. Only a pawn that hauled the body there can fire this.
    [HarmonyPatch(typeof(Building_Grave), nameof(Building_Grave.Notify_HauledTo))]
    public static class Building_Grave_NotifyHauledTo_Patch
    {
        public static void Postfix(Building_Grave __instance, Thing thing)
        {
            if (__instance.Faction == Faction.OfPlayer && thing is Corpse { InnerPawn: not null } corpse && corpse.InnerPawn.RaceProps.Humanlike
                && PactFor(LightPactObjective.BuryDead) is { } pact && !pact.buried.Contains(corpse.InnerPawn.thingIDNumber))
            {
                pact.buried.Add(corpse.InnerPawn.thingIDNumber);
                pact.Count();
            }
        }
    }
}
