using RimWorld;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// One line of the war's recent past, for the war screen.
public class WarChange : IExposable
{
    public int tick;
    // A Keyed text.
    public string reasonKey = "";
    public float wrath;
    public float intel;
    // The mission it came from, if it was one.
    public WarMissionDef? mission;

    public string Reason => mission == null ? reasonKey.Translate() : reasonKey.Translate(mission.LabelCap);

    public void ExposeData()
    {
        Scribe_Values.Look(ref tick, "tick");
        Scribe_Values.Look(ref reasonKey!, "reasonKey", "");
        Scribe_Values.Look(ref wrath, "wrath");
        Scribe_Values.Look(ref intel, "intel");
        Scribe_Defs.Look(ref mission, "mission");
    }
}

// The war of light and dark, for the one colony in it. The only place that changes wrath, intel or the chapter: pacts and
// attacks report here, and the war never depends on any of them still existing. Does nothing at all until it is offered.
public class GameComponent_War : GameComponent
{
    private const int MaxChanges = 12;
    private const int AttackInterval = 250;

    private WarSide side;
    private WarState state;
    private float wrath;
    private float intel;
    private int chapter;
    private bool warned;
    private List<WarChange> changes = new();
    private int startTick = -1;
    private int nextOmenTick = -1;
    private int nextAttackTick = -1;
    private WarAttackKind nextAttackKind;
    // Times the next attack has been put off for another big threat, and since when it has been due.
    private int waits;
    private int dueSince = -1;
    private List<WarAttack> attacks = new();
    private WarMissions missions = new();
    // From chapter 5 to the end of the war.
    private WarFinale? finale;
    // Won, and the credits haven't been shown yet.
    private bool creditsDue;

    public GameComponent_War(Game game)
    {
    }

    public static GameComponent_War Instance => Current.Game.GetComponent<GameComponent_War>();

    public static WarSettingsDef Settings => BOR_WarDefOf.BOR_WarSettings;

    // The side the colony is on: set when the war is offered, and kept once it is accepted.
    public WarSide Side => side;

    public WarState State => state;

    public float Wrath => wrath;

    public float Intel => intel;

    public int Chapter => chapter;

    // Wrath moves, pacts count and the enemy comes: everything up to the upload.
    public bool Running => state == WarState.Running;

    // Neither won nor lost yet: missions already open go on, and the truce with the Dark's allies holds.
    public bool InProgress => state is WarState.Running or WarState.Upload;

    public WarFinale? Finale => finale;

    // When the war was accepted; -1 for one from before this was kept.
    public int StartTick => startTick;

    // Newest first.
    public IReadOnlyList<WarChange> Changes => changes;

    public IReadOnlyList<WarAttack> Attacks => attacks;

    public WarMissions Missions => missions;

    // What comes next and when; None (and -1) when nothing will: before chapter 2, or without big threats.
    public WarAttackKind NextAttackKind => WarAttacks.BigThreats ? nextAttackKind : WarAttackKind.None;

    public int NextAttackTick => NextAttackKind == WarAttackKind.None ? -1 : nextAttackTick;

    public int NextOmenTick => nextOmenTick;

    public FactionDef EnemyDef => side == WarSide.Light ? BOR_UmbralDefOf.BOR_Umbrals : BOR_WarDefOf.BOR_OrientisCrusade;

    // ---- Joining ----

    // Sends the offer, once. "Not yet" leaves it waiting at the mirror or the bench.
    public void Offer(WarSide to)
    {
        if (state != WarState.NotOffered)
        {
            return;
        }
        side = to;
        state = WarState.Offered;
        OfferLetter();
    }

    // The offer letter in the stack: the one already there, or a new one for a colony that said "not yet".
    private Letter OfferLetter()
    {
        Letter? letter = Find.LetterStack.LettersListForReading.FirstOrDefault(l => l is ChoiceLetter_WarOffer);
        if (letter == null)
        {
            letter = WarOffer.MakeLetter(side);
            Find.LetterStack.ReceiveLetter(letter);
        }
        return letter;
    }

    // The offer, opened, from the Pacts tab.
    public void OpenOffer()
    {
        if (state == WarState.Offered)
        {
            OfferLetter().OpenLetter();
        }
    }

    public void Accept()
    {
        if (state == WarState.Offered)
        {
            Begin(side);
        }
    }

    // There is no way back from here.
    public void Begin(WarSide on)
    {
        // First, because it runs other code that can fail (ideoligion and leader generation, other mods' patches): then the
        // war hasn't started and can still be accepted again.
        EnsureFaction(BOR_UmbralDefOf.BOR_Umbrals);
        EnsureFaction(BOR_WarDefOf.BOR_OrientisCrusade);
        side = on;
        state = WarState.Running;
        startTick = Find.TickManager.TicksGame;
        wrath = on == WarSide.Light ? Settings.lightStartWrath : Settings.darkStartWrath;
        intel = 0f;
        chapter = 0;
        warned = false;
        changes.Clear();
        attacks.Clear();
        finale = null;
        creditsDue = false;
        missions.Begin();
        ScheduleOmen();
        nextAttackKind = WarAttackKind.None;
        nextAttackTick = -1;
        UpdateChapter();
    }

    private static void EnsureFaction(FactionDef def)
    {
        if (Find.FactionManager.FirstFactionOfDef(def) == null)
        {
            FactionGenerator.CreateFactionAndAddToManager(def);
        }
    }

    // ---- Wrath and intel ----

    // Everything that moves the war goes through here. Intel only means something to the Light.
    public void Change(string reasonKey, float wrathChange, float intelChange = 0f, WarMissionDef? mission = null)
    {
        if (!Running)
        {
            return;
        }
        float oldWrath = wrath;
        float oldIntel = intel;
        wrath = WarRules.Clamp(wrath + wrathChange);
        if (side == WarSide.Light)
        {
            intel = WarRules.Clamp(intel + intelChange);
        }
        // What really changed: a bar that is already full or empty doesn't move.
        Log(reasonKey, wrath - oldWrath, intel - oldIntel, mission);
        AfterChange();
    }

    private void Log(string reasonKey, float wrathChange, float intelChange, WarMissionDef? mission)
    {
        if (Mathf.Approximately(wrathChange, 0f) && Mathf.Approximately(intelChange, 0f))
        {
            return;
        }
        int now = Find.TickManager.TicksGame;
        // The same thing again within a day adds to its line: an attack can wreck several buildings.
        if (changes.Count > 0 && changes[0].reasonKey == reasonKey && changes[0].mission == mission && now - changes[0].tick < GenDate.TicksPerDay)
        {
            changes[0].wrath += wrathChange;
            changes[0].intel += intelChange;
            changes[0].tick = now;
            return;
        }
        changes.Insert(0, new WarChange { tick = now, reasonKey = reasonKey, wrath = wrathChange, intel = intelChange, mission = mission });
        if (changes.Count > MaxChanges)
        {
            changes.RemoveRange(MaxChanges, changes.Count - MaxChanges);
        }
    }

    private void AfterChange()
    {
        UpdateChapter();
        if (side == WarSide.Light && !warned && wrath >= Settings.lightWarningWrath)
        {
            warned = true;
            WarLetters.Send("BOR_War_WarningLabel", "BOR_War_WarningText", BOR_WarDefOf.BOR_War_Threat);
        }
        // Full, whatever the Light knows by now: it begins without asking.
        if (side == WarSide.Light && Running && wrath >= WarRules.Max && Settings.lastBuiltChapter >= FinaleChapter)
        {
            StartUpload();
        }
    }

    private void UpdateChapter()
    {
        int reached = WarRules.Chapter(side == WarSide.Light ? intel : wrath, Settings.Chapters(side), chapter, Settings.lastBuiltChapter);
        while (chapter < reached)
        {
            chapter++;
            if (chapter == FinaleChapter)
            {
                OpenFinale();
            }
            WarLetters.Send("BOR_War_ChapterLabel", "BOR_War_Chapter" + chapter + "_" + side, BOR_WarDefOf.BOR_War_News,
                chapter == FinaleChapter ? finale!.Look : LookTargets.Invalid, ChapterName(chapter));
        }
    }

    // ---- The finale ----

    public const int FinaleChapter = 5;

    private void OpenFinale()
    {
        finale = side == WarSide.Light ? new WarStrike() : new WarUpload();
        finale.Open();
    }

    // The Dark's spire has been lit, or the Light's time is up. For the Light it opens the last chapter from any other, and
    // its own letter stands in for the chapters'.
    public void StartUpload()
    {
        if (!Running)
        {
            return;
        }
        if (finale == null)
        {
            chapter = FinaleChapter;
            OpenFinale();
        }
        state = WarState.Upload;
        finale!.UploadStarted();
    }

    // The Dark's spire has fallen: back to the war, with less wrath, and some time before the enemy comes again.
    public void SetBack(float newWrath)
    {
        if (state != WarState.Upload)
        {
            return;
        }
        state = WarState.Running;
        Change("BOR_War_Finale_Reason_SpireFell", Mathf.Min(0f, newWrath - wrath));
        ScheduleOmen();
        ScheduleAttack();
    }

    // The war is over, for good. Only the finale calls this.
    public void End(bool won)
    {
        if (!InProgress)
        {
            return;
        }
        state = won ? WarState.Won : WarState.Lost;
        nextAttackKind = WarAttackKind.None;
        nextAttackTick = nextOmenTick = -1;
        attacks.Clear();
        missions.Close();
        WarFinale? last = finale;
        finale = null;
        last?.Close();
        if (won)
        {
            creditsDue = true;
            WarEnding.Fade();
        }
        else
        {
            WarLetters.Send("BOR_War_Finale_LostLabel", "BOR_War_Finale_LostText", BOR_WarDefOf.BOR_War_Threat);
        }
    }

    public override void FinalizeInit()
    {
        base.FinalizeInit();
        WarEnding.GameLoaded();
        Window_WarBar.BringBack();
    }

    // Windows and the credits run on real time, also while the game is paused.
    public override void GameComponentUpdate()
    {
        if (creditsDue && WarEnding.FadeDone())
        {
            creditsDue = false;
            WarEnding.ShowCredits(side);
        }
        Window_WarBar.Update(finale?.Watched == true);
    }

    // Only ever ask for a chapter that is open.
    public static string ChapterName(int number) => ("BOR_War_Chapter" + number).Translate();

    // ---- Time ----

    public override void GameComponentTick()
    {
        int now = Find.TickManager.TicksGame;
        if (InProgress && attacks.Count > 0 && now % AttackInterval == 0)
        {
            UpdateAttacks();
        }
        if (finale != null && now % WarFinale.CheckInterval == 0)
        {
            finale.Tick(now);
        }
        if (now % GenDate.TicksPerHour != 0)
        {
            return;
        }
        if (state == WarState.NotOffered)
        {
            WarSide qualified = WarOffer.Qualified();
            if (qualified != WarSide.None)
            {
                Offer(qualified);
            }
            return;
        }
        if (!Running)
        {
            return;
        }
        if (side == WarSide.Light)
        {
            wrath = WarRules.Clamp(wrath + Settings.lightWrathPerDay / GenDate.HoursPerDay);
        }
        AfterChange();
        UpdateClocks(now);
        missions.Update(now);
    }

    // ---- The enemy ----

    private void ScheduleOmen() => nextOmenTick = Find.TickManager.TicksGame + (int)(Settings.omenDays.RandomInRange * GenDate.TicksPerDay);

    // What can come now, as far as the chapter, the difficulty and the scenario allow.
    private WarAttackKind KindNow(double roll)
    {
        WarAttackKind kind = WarSchedule.KindFor(chapter, WarAttacks.BigThreats, roll, Settings.hunterChance);
        return kind == WarAttackKind.Raid && !WarAttacks.RaidsAllowed ? WarAttackKind.Hunter : kind;
    }

    private void ScheduleAttack()
    {
        waits = 0;
        dueSince = -1;
        nextAttackKind = KindNow(Rand.Value);
        if (nextAttackKind == WarAttackKind.None)
        {
            nextAttackTick = -1;
            return;
        }
        double days = nextAttackKind == WarAttackKind.Hunter ? WarSchedule.Days(Settings.hunterDaysCalm, Settings.hunterDaysFurious, wrath)
            : chapter >= 4 ? WarSchedule.Days(Settings.bigRaidDaysCalm, Settings.bigRaidDaysFurious, wrath)
            : WarSchedule.Days(Settings.raidDaysCalm, Settings.raidDaysFurious, wrath);
        days += Rand.Range(-Settings.attackJitterDays, Settings.attackJitterDays);
        nextAttackTick = Find.TickManager.TicksGame + (int)(Mathf.Max(1f, (float)days) * GenDate.TicksPerDay);
    }

    private void UpdateClocks(int now)
    {
        if (nextOmenTick >= 0 && now >= nextOmenTick)
        {
            WarAttacks.TryOmen();
            ScheduleOmen();
        }
        // Before chapter 2 nothing comes. With big threats off the clock keeps running, but nothing is sent or announced.
        if (KindNow(0.99) == WarAttackKind.None)
        {
            return;
        }
        if (nextAttackKind == WarAttackKind.None || nextAttackKind == WarAttackKind.Raid && !WarAttacks.RaidsAllowed)
        {
            ScheduleAttack();
            return;
        }
        if (now < nextAttackTick)
        {
            return;
        }
        if (dueSince < 0)
        {
            dueSince = now;
        }
        if (TryAttack(now))
        {
            ScheduleAttack();
        }
        else if (now - dueSince >= Settings.giveUpAfterDays * GenDate.TicksPerDay)
        {
            ScheduleAttack();
        }
        else
        {
            nextAttackTick = now + GenDate.TicksPerDay;
        }
    }

    // Sends the attack that is due, if it can come now.
    private bool TryAttack(int now)
    {
        Map? map = WarAttacks.PickMap();
        if (map == null)
        {
            return false;
        }
        if (WarSchedule.MustWait(now, map.StoryState.LastThreatBigTick, (int)(Settings.threatGapDays * GenDate.TicksPerDay), waits, Settings.maxWaits))
        {
            waits++;
            return false;
        }
        return Send(nextAttackKind, map);
    }

    public bool Send(WarAttackKind kind, Map map)
    {
        WarAttack? attack = kind switch
        {
            WarAttackKind.Hunter => WarAttacks.TryHunter(map),
            WarAttackKind.Raid => WarAttacks.TryRaid(map, (float)WarSchedule.SizeFactor(chapter, wrath, Settings.bigRaidExtra)),
            _ => null
        };
        if (attack == null)
        {
            return false;
        }
        attacks.Add(attack);
        return true;
    }

    private void UpdateAttacks()
    {
        foreach (WarAttack attack in attacks.Where(a => a.Update()).ToList())
        {
            attacks.Remove(attack);
            // Once the upload has begun, nothing holds the wrath down any more.
            if (side != WarSide.Light || !attack.Beaten || !Running)
            {
                continue;
            }
            bool hunter = attack.kind == WarAttackKind.Hunter;
            Change(hunter ? "BOR_War_Reason_Hunter" : "BOR_War_Reason_Raid", hunter ? Settings.lightHunterWrath : Settings.lightRaidWrath);
            Messages.Message((hunter ? "BOR_War_HunterBeaten" : "BOR_War_RaidBeaten").Translate(), MessageTypeDefOf.PositiveEvent);
        }
    }

    // ---- What the enemy loses and wrecks ----

    // Reported by the patch on Pawn.Kill for every death, so it has to be cheap when it isn't about the war.
    public void Notify_Killed(Pawn pawn, Map map)
    {
        if (Running && side == WarSide.Dark && pawn.Faction == Faction.OfPlayer && Umbral.IsUmbral(pawn))
        {
            Losses(map);
        }
    }

    public void Notify_Wrecked(Map map)
    {
        if (Running && side == WarSide.Dark)
        {
            Losses(map);
        }
    }

    // A loss at home while the crusade attacks it costs wrath, up to a cap for each attack.
    private void Losses(Map map)
    {
        WarAttack? attack = attacks.FirstOrDefault(a => a.map == map && a.wrecked < Settings.darkWreckedPerAttack);
        if (attack == null || !map.IsPlayerHome)
        {
            return;
        }
        attack.wrecked++;
        Change("BOR_War_Reason_Wrecked", Settings.darkWreckedWrath);
    }

    // ---- Dev ----

    public void DevSet(float newWrath, float newIntel)
    {
        wrath = WarRules.Clamp(newWrath);
        intel = WarRules.Clamp(newIntel);
        AfterChange();
    }

    // The next attack, now.
    public void DevAttackNow()
    {
        if (nextAttackKind == WarAttackKind.None)
        {
            ScheduleAttack();
        }
        nextAttackTick = Find.TickManager.TicksGame;
        waits = Settings.maxWaits;
    }

    public void DevOmenNow() => nextOmenTick = Find.TickManager.TicksGame;

    public void DevForget()
    {
        side = WarSide.None;
        state = WarState.NotOffered;
        wrath = intel = 0f;
        chapter = 0;
        warned = false;
        changes.Clear();
        attacks.Clear();
        startTick = nextOmenTick = nextAttackTick = dueSince = -1;
        nextAttackKind = WarAttackKind.None;
        waits = 0;
        creditsDue = false;
        WarFinale? last = finale;
        finale = null;
        last?.Close();
        missions.Forget();
        foreach (Letter letter in Find.LetterStack.LettersListForReading.Where(l => l is ChoiceLetter_WarOffer).ToList())
        {
            Find.LetterStack.RemoveLetter(letter);
        }
    }

    public string DevReport() => $"[BOR] War: side {side}, state {state}, wrath {wrath:0.##}, intel {intel:0.##}, chapter {chapter}.\n"
        + $"Next omen at {nextOmenTick}, next attack {nextAttackKind} at {nextAttackTick} (now {Find.TickManager.TicksGame}, waits {waits}), attacks under way {attacks.Count}.\n"
        + $"Offer: path {GameComponent_OrientisPath.Instance.Path}, Umbrals {WarOffer.Umbrals()}, {Settings.darkResearch} finished {Settings.darkResearch!.IsFinished}, "
        + $"light pacts kept {WarOffer.KeptLightPacts()}, qualifies for {WarOffer.Qualified()}.\n"
        + missions.DevReport() + (finale == null ? "" : "\n" + finale.DevReport());

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref side, "side");
        Scribe_Values.Look(ref state, "state");
        Scribe_Values.Look(ref wrath, "wrath");
        Scribe_Values.Look(ref intel, "intel");
        Scribe_Values.Look(ref chapter, "chapter");
        Scribe_Values.Look(ref warned, "warned");
        Scribe_Collections.Look(ref changes, "changes", LookMode.Deep);
        Scribe_Values.Look(ref startTick, "startTick", -1);
        Scribe_Values.Look(ref nextOmenTick, "nextOmenTick", -1);
        Scribe_Values.Look(ref nextAttackTick, "nextAttackTick", -1);
        Scribe_Values.Look(ref nextAttackKind, "nextAttackKind");
        Scribe_Values.Look(ref waits, "waits");
        Scribe_Values.Look(ref dueSince, "dueSince", -1);
        Scribe_Collections.Look(ref attacks, "attacks", LookMode.Deep);
        Scribe_Deep.Look(ref missions!, "missions");
        Scribe_Deep.Look(ref finale, "finale");
        Scribe_Values.Look(ref creditsDue, "creditsDue");
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            changes ??= new List<WarChange>();
            changes.RemoveAll(c => c == null);
            attacks ??= new List<WarAttack>();
            attacks.RemoveAll(a => a?.map == null);
            // A war from before there were missions.
            missions ??= new WarMissions();
        }
    }
}
