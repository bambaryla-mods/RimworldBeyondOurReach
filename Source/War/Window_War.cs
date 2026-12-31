using RimWorld;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// The war at a glance: the chapters so far, wrath (and intel for the Light), what the colony can do about it, what the
// enemy does next and what changed. Names no chapter that hasn't opened.
public class Window_War : BorWindow
{
    private const float Gap = WarLook.Gap;
    private const float Space = 16f;
    private const float SideWidth = 300f;
    private const float PanelPad = 14f;
    private const float LineHeight = 24f;
    private const float TitleHeight = 30f;
    private const float IconSize = 48f;

    // What the layout needs. A smaller window scrolls.
    private const float BodyWidth = 860f;
    private const float BodyHeight = 740f;
    private const float MissionHeight = 54f;
    private const float ChangesHeight = 90f;

    // Finding who can make a war pact scans pawns and quests, so it is checked twice a second, not on every GUI event.
    private const float RefreshSeconds = 0.5f;
    private float refreshAt = -1f;
    private string? pactBlocked;
    private QuestPartActivable? pact;
    private Thing? altar;
    private List<(QuestPart_WarMission part, bool canSend, string state, string tip)> missions = new();
    private List<(string name, bool stands)> allies = new();
    private (string word, BorTone tone, string text) outlook;
    private WarBarInfo? battle;
    private string? battleBlocked;
    // How much room the right column took when it was last drawn. It scrolls when there is less.
    private float enemyHeight;
    private Vector2 enemyScroll;
    private Vector2 bodyScroll;
    private Vector2 missionsScroll;
    private Vector2 changesScroll;

    public Window_War()
    {
        doCloseX = true;
        draggable = true;
        closeOnClickedOutside = false;
        absorbInputAroundWindow = false;
        preventCameraMotion = false;
    }

    private static GameComponent_War War => GameComponent_War.Instance;

    private static BorSkin Skin => BorSkin.Current;

    private static bool Light => War.Side == WarSide.Light;

    // The body, the game's margins and the title above it.
    public override Vector2 InitialSize => WarLook.Fit(BodyWidth + 40f, BodyHeight + 80f);

    protected override BorUISchemeDef? Scheme => WarLook.Scheme(War.Side);

    protected override string Title => "BOR_War_Title".Translate() + ": " + Path();

    private static string Path() => War.StartTick < 0
        ? ("BOR_War_Path_" + War.Side).Translate()
        : ("BOR_War_PathYear_" + War.Side).Translate((Find.TickManager.TicksGame - War.StartTick) / GenDate.TicksPerYear + 1);

    // Once the war has been accepted, and also after it is over. The Dark needs a war console for it.
    public static bool CanOpen => War.Side != WarSide.None && War.State is not (WarState.NotOffered or WarState.Offered) && !WarConsole.Missing;

    // One window at a time.
    public static void Open()
    {
        if (!CanOpen)
        {
            if (WarConsole.Missing)
            {
                Messages.Message("BOR_War_ConsoleMissing".Translate(), MessageTypeDefOf.RejectInput, false);
            }
            return;
        }
        Find.WindowStack.TryRemove(typeof(Window_War));
        Find.WindowStack.Add(new Window_War());
    }

    public override void WindowUpdate()
    {
        base.WindowUpdate();
        // The war was forgotten (a dev action) or the last war console lost while the window was open.
        if (!CanOpen)
        {
            Close(false);
        }
    }

    protected override void Contents(Rect rect)
    {
        if (War.Side == WarSide.None)
        {
            return;
        }
        if (Time.realtimeSinceStartup >= refreshAt)
        {
            refreshAt = Time.realtimeSinceStartup + RefreshSeconds;
            pact = WarPact.Active;
            pactBlocked = WarPact.BlockReason();
            altar = WarPact.Altars(War.Side).FirstOrDefault();
            // Those that won't wait come first.
            missions = WarMissions.Open.OrderBy(p => p.mission.IsAlly).ThenBy(p => p.TicksLeft)
                .Select(p => (p, p.site is { } site && WarMissions.Board?.CanSend(site) == true, MissionState(p), p.Description() + "\n\n" + MissionState(p))).ToList();
            allies = War.Missions.Won.Select(a => (a.faction.NameOrEmpty(), a.stands)).ToList();
            battle = War.Finale?.Bar();
            battleBlocked = War.Finale?.StartBlocked();
            outlook = War.Finale is WarStrike strike ? strike.Outlook() : default;
        }
        if (rect.width >= BodyWidth && rect.height >= BodyHeight)
        {
            Body(rect);
            return;
        }
        Rect view = new(0f, 0f, Mathf.Max(BodyWidth, rect.width - 16f), Mathf.Max(BodyHeight, rect.height - 16f));
        Widgets.BeginScrollView(rect, ref bodyScroll, view);
        Body(view);
        Widgets.EndScrollView();
    }

    private void Body(Rect rect)
    {
        float y = rect.y;
        Chapters(rect, ref y);
        y += Space - 4f;
        Gauges(rect, ref y);
        y += Space - 4f;
        float height = rect.yMax - y;
        Actions(new Rect(rect.x, y, rect.width - SideWidth - Space, height));
        Enemy(new Rect(rect.xMax - SideWidth, y, SideWidth, height));
    }

    // One segment per chapter reached, the current one lit, then a single "?" while another chapter is still to come.
    private void Chapters(Rect rect, ref float y)
    {
        const float height = 36f;
        const float gap = 4f;
        List<string> names = Enumerable.Range(1, War.Chapter).Select(GameComponent_War.ChapterName).ToList();
        bool more = War.Chapter < GameComponent_War.Settings.Chapters(War.Side).Count;
        int count = names.Count + (more ? 1 : 0);
        float width = (rect.width - gap * (count - 1)) / count;
        for (int i = 0; i < count; i++)
        {
            Rect segment = new(rect.x + i * (width + gap), y, width, height);
            if (i == names.Count)
            {
                Skin.Section(segment);
                WarLook.Label(segment, "?", Skin.TextDim, anchor: TextAnchor.MiddleCenter);
                TooltipHandler.TipRegion(segment, "BOR_War_NextChapter".Translate());
                continue;
            }
            bool current = i == names.Count - 1;
            Skin.Section(segment);
            Skin.Row(segment, current, hoverable: false);
            WarLook.Label(segment, names[i], current ? Color.white : WarLook.TextBody, anchor: TextAnchor.MiddleCenter);
        }
        y += height;
    }

    // Marks go on the bar that opens chapters: wrath for the Dark, intel for the Light.
    private void Gauges(Rect rect, ref float y)
    {
        const float between = 28f;
        float[] marks = WarRules.PassedMarks(GameComponent_War.Settings.Chapters(War.Side), War.Chapter).Select(m => m / WarRules.Max).ToArray();
        float width = Light ? (rect.width - between) / 2f : rect.width;
        float noteY = y + WarLook.GaugeHeight + 4f;
        WarLook.Gauge(new Rect(rect.x, y, width, WarLook.GaugeHeight), "BOR_War_Wrath".Translate(), War.Wrath.ToString("0.#"),
            War.Wrath / WarRules.Max, BorTone.Bad, Light ? Array.Empty<float>() : marks);
        WarLook.Label(new Rect(rect.x, noteY, width, LineHeight), WrathNote(), WarLook.TextBody);
        if (Light && War.Finale is WarStrike found)
        {
            // The site stands where the road to it was.
            float x = rect.x + width + between;
            bool placed = found.Site != null;
            WarLook.Gauge(new Rect(x, y, width, WarLook.GaugeHeight), "BOR_War_Finale_SiteGauge".Translate(), (placed ? "BOR_War_Finale_SiteFound" : "BOR_War_Finale_SiteLost").Translate(),
                placed ? 1f : 0f, BorTone.Info, Array.Empty<float>());
            WarLook.Label(new Rect(x, noteY, width, LineHeight), found.Site is { } site && WarForces.TilesFromHome(site.Tile) is int tiles
                ? "BOR_War_Finale_SiteAway".Translate(tiles) : (placed ? "BOR_War_Finale_SiteSomewhere" : "BOR_War_Finale_NoSite").Translate(), WarLook.TextBody);
        }
        else if (Light)
        {
            float x = rect.x + width + between;
            WarLook.Gauge(new Rect(x, y, width, WarLook.GaugeHeight), "BOR_War_Intel".Translate(), War.Intel.ToString("0.#"),
                War.Intel / WarRules.Max, BorTone.Info, marks);
            WarLook.Label(new Rect(x, noteY, width, LineHeight), "BOR_War_IntelNote".Translate(), WarLook.TextBody);
        }
        y = noteY + LineHeight;
    }

    // What the wrath is for is told only once the last chapter has opened.
    private static string WrathNote() => War.State switch
    {
        WarState.Upload => "BOR_War_Finale_WrathSpent".Translate(),
        WarState.Won or WarState.Lost => "BOR_War_Finale_WrathOver".Translate(),
        _ => ((War.Finale == null ? "BOR_War_WrathNote_" : "BOR_War_Finale_WrathLast_") + War.Side).Translate()
    };

    // ---- Left: what the colony can do ----

    private void Actions(Rect rect)
    {
        float y = rect.y;
        if (!War.InProgress)
        {
            string how = War.State == WarState.Won ? "Won_" : "Lost_";
            Card(rect, ref y, WarLook.Emblem(War.Side), ("BOR_War_Finale_Over_" + how + War.Side).Translate(), "", ("BOR_War_Finale_OverText_" + how + War.Side).Translate(), "", "");
            return;
        }
        Heading(rect, ref y, "BOR_War_YourMove".Translate());
        if (War.Finale != null)
        {
            Finale(rect, ref y);
            y += Gap;
        }
        if (War.Running)
        {
            Pacts(rect, ref y);
        }
        y += Space - 4f - Gap;

        Heading(rect, ref y, "BOR_War_Missions".Translate());
        Missions(new Rect(rect.x, y, rect.width, Mathf.Max(44f, rect.yMax - y)));
    }

    // The last battle: what has to be done for it now, and how it stands once it has begun.
    private void Finale(Rect rect, ref float y)
    {
        string title = ("BOR_War_Finale_Card_" + War.Side).Translate();
        Texture emblem = WarLook.Emblem(War.Side);
        if (battle != null)
        {
            string right = battle.Right.Length > 0 ? ". " + battle.Right : "";
            if (War.Finale!.Fighting)
            {
                if (Card(rect, ref y, emblem, battle.Title, battle.Value, ("BOR_War_Finale_CardBattle_" + War.Side).Translate(), battle.Left + right, "BOR_War_Show".Translate()))
                {
                    Window_WarBar.BringBack();
                    Close();
                    CameraJumper.TryJumpAndSelect(War.Finale.Look.TryGetPrimaryTarget());
                }
                return;
            }
            title = battle.Title;
        }
        switch (War.Finale)
        {
            case WarStrike strike:
                if (Card(rect, ref y, emblem, title, battle?.Value ?? "", (strike.Forced ? "BOR_War_Finale_CardForced" : "BOR_War_Finale_CardSite").Translate(),
                        battle?.Left ?? "", "BOR_War_Finale_StrikeSite".Translate(), battleBlocked))
                {
                    Window_WarBar.BringBack();
                    Window_WarPlan.Open();
                }
                break;
            case WarUpload { Spire: not null }:
                if (Card(rect, ref y, emblem, title, "", "BOR_War_Finale_CardStands".Translate(), "", "BOR_War_Finale_LightSpire".Translate(), battleBlocked))
                {
                    Window_WarPlan.Open();
                }
                break;
            case WarUpload upload when upload.Plan is { } plan:
                if (Card(rect, ref y, emblem, title, "", "BOR_War_Finale_CardBuild".Translate(), "BOR_War_Finale_SpirePlanned".Translate(), "BOR_War_Show".Translate()))
                {
                    Close();
                    CameraJumper.TryJumpAndSelect(plan);
                }
                break;
            case WarUpload upload:
                string cost = string.Join(", ", BOR_WarFinaleDefOf.BOR_War_DarkSpire.CostList.Select(c => c.thingDef.label + " x" + c.count));
                if (Card(rect, ref y, emblem, title, "", "BOR_War_Finale_CardBuild".Translate(), "BOR_War_Finale_CardCost".Translate(cost), "BOR_War_Finale_BuildSpire".Translate()))
                {
                    Close();
                    upload.Place();
                }
                break;
        }
    }

    private void Pacts(Rect rect, ref float y)
    {
        // A war pact under way, or the way to make one.
        Texture2D icon = ContentFinder<Texture2D>.Get(Light ? "BOR/UI/Icons/Orientis_Blessing" : "BOR/UI/Abilities/DarkBolt");
        string pactText = ("BOR_War_PactText_" + War.Side).Translate();
        if (pact != null)
        {
            if (Card(rect, ref y, icon, "BOR_War_PactTitle".Translate(), "BOR_War_PactUnderWay".Translate(), pactText, Worth(WarPactKind.War), "BOR_War_PactShow".Translate()))
            {
                ShowQuest(pact.quest);
            }
        }
        else if (Card(rect, ref y, icon, "BOR_War_PactTitle".Translate(), "BOR_War_PactRepeat".Translate(), pactText, Worth(WarPactKind.War), "BOR_War_PactButton".Translate(), pactBlocked))
        {
            WarPact.ChoosePawn();
            refreshAt = -1f;
        }
        y += Gap;
        // In the last chapter its card gives way to the battle's.
        if (War.Finale != null)
        {
            return;
        }

        // Ordinary pacts are made at the altar itself.
        Texture2D altarIcon = ContentFinder<Texture2D>.Get(Light ? "BOR/Things/Building/orientis/blessing_bench" : "BOR/Things/Building/tier3/mirror/dark_mirror_icon");
        string? noAltar = altar is { Spawned: true } ? null : ("BOR_War_NoAltar_" + War.Side).Translate();
        if (Card(rect, ref y, altarIcon, "BOR_War_OrdinaryTitle".Translate(), "", ("BOR_War_OrdinaryText_" + War.Side).Translate(),
                Worth(WarPactKind.Ordinary), ("BOR_War_GoToAltar_" + War.Side).Translate(), noAltar))
        {
            Close();
            CameraJumper.TryJumpAndSelect(altar);
        }
        y += Gap;
    }

    private void ShowQuest(Quest quest)
    {
        Close();
        Find.MainTabsRoot.SetCurrentTab(MainButtonDefOf.Quests);
        ((MainTabWindow_Quests)MainButtonDefOf.Quests.TabWindow).Select(quest);
    }

    private void Missions(Rect rect)
    {
        Skin.Section(rect);
        if (missions.Count == 0)
        {
            WarLook.Label(rect, "BOR_War_NoMissions".Translate(), Skin.TextDim, anchor: TextAnchor.MiddleCenter);
            return;
        }
        Rect list = rect.ContractedBy(2f);
        bool scrolls = missions.Count * MissionHeight > list.height;
        Rect view = new(0f, 0f, list.width - (scrolls ? 16f : 0f), missions.Count * MissionHeight);
        Widgets.BeginScrollView(list, ref missionsScroll, view);
        for (int i = 0; i < missions.Count; i++)
        {
            (QuestPart_WarMission part, bool canSend, string state, string tip) = missions[i];
            Mission(new Rect(0f, i * MissionHeight, view.width, MissionHeight), part, canSend, state, tip, i > 0);
        }
        Widgets.EndScrollView();
    }

    // Its name and what it is worth, how it stands, and the ways to get there. The whole story is under the mouse.
    private void Mission(Rect row, QuestPart_WarMission part, bool canSend, string state, string tip, bool line)
    {
        if (line)
        {
            Widgets.DrawBoxSolid(new Rect(row.x + PanelPad, row.y, row.width - PanelPad * 2f, 1f), new Color(1f, 1f, 1f, 0.12f));
        }
        float right = row.xMax - PanelPad;
        bool MissionButton(string label)
        {
            float width = WarLook.Width(label) + 24f;
            right -= width;
            bool clicked = WarLook.Button(new Rect(right, row.y + (row.height - 30f) / 2f, width, 30f), label);
            right -= Gap;
            return clicked;
        }
        if (MissionButton("BOR_War_Show".Translate()))
        {
            if (part.site == null)
            {
                ShowQuest(part.quest);
            }
            else
            {
                Close();
                CameraJumper.TryJumpAndSelect(part.site);
            }
            return;
        }
        if (canSend && MissionButton("BOR_War_SendExpedition".Translate()))
        {
            if (part.site is { } site)
            {
                Close();
                WarMissions.Board!.Open(site);
            }
            return;
        }
        Rect text = new(row.x + PanelPad, row.y + 4f, right - row.x - PanelPad, LineHeight);
        string worth = WarLook.Amounts(part.mission.wrath, part.mission.intel);
        string name = part.mission.LabelCap.Resolve().Truncate(text.width - (worth.Length > 0 ? WarLook.Width(worth) + Gap : 0f));
        WarLook.Label(text, name, Color.white, anchor: TextAnchor.MiddleLeft);
        WarLook.Label(new Rect(text.x + WarLook.Width(name) + Gap, text.y, text.width - WarLook.Width(name) - Gap, LineHeight), worth, WarLook.TextGood, anchor: TextAnchor.MiddleLeft);
        WarLook.Label(new Rect(text.x, text.yMax - 2f, text.width, LineHeight), state.Truncate(text.width), WarLook.TextBody, anchor: TextAnchor.MiddleLeft);
        TooltipHandler.TipRegion(new Rect(row.x, row.y, right - row.x, row.height), tip);
    }

    private static string MissionState(QuestPart_WarMission part) => part.Progress() is string progress ? progress
        : part.Entered ? "BOR_War_MissionUnderWay".Translate()
        : part.TicksLeft >= 0 ? "BOR_War_MissionTimeLeft".Translate(part.TicksLeft.ToStringTicksToPeriod())
        : "BOR_War_MissionOpenEnded".Translate();

    // What keeping a pact changes.
    private static string Worth(WarPactKind kind)
    {
        (float wrath, float intel) = WarRules.PactValue(War.Side, kind, GameComponent_War.Settings.PactValues);
        return WarLook.Amounts(wrath, intel);
    }

    // Icon, title, a note on the right, text, what it is worth and a button. If it can't be used now, the reason stands
    // where the worth would be. Without a button, only the text. True when the button was clicked.
    private bool Card(Rect rect, ref float y, Texture icon, string title, string note, string text, string worth, string button, string? blocked = null)
    {
        float x = rect.x + PanelPad + IconSize + PanelPad;
        float width = rect.xMax - PanelPad - x;
        bool plain = button.Length == 0;
        float buttonWidth = WarLook.ButtonWidth(button);
        float lowWidth = width - buttonWidth - Gap * 2f;
        string low = blocked ?? worth;
        float lowHeight = Mathf.Max(WarLook.ButtonHeight, WarLook.Height(low, lowWidth));
        Rect card = new(rect.x, y, rect.width, 10f + TitleHeight + WarLook.Height(text, width) + (plain ? 0f : Gap + lowHeight) + 12f);
        Skin.Section(card);
        Rect slot = new(card.x + PanelPad, card.y + 14f, IconSize, IconSize);
        Widgets.DrawTextureFitted(slot, icon, 1f);
        float line = card.y + 10f;
        WarLook.Label(new Rect(x, line, width, TitleHeight), title, Color.white, GameFont.Medium, TextAnchor.MiddleLeft);
        WarLook.Label(new Rect(x, line, width, TitleHeight), note, Skin.TextWarn, anchor: TextAnchor.MiddleRight);
        line += TitleHeight;
        WarLook.Paragraph(x, ref line, width, text, WarLook.TextBody);
        if (plain)
        {
            y = card.yMax;
            return false;
        }
        line += Gap;
        WarLook.Label(new Rect(x, line, lowWidth, lowHeight), low, blocked != null ? Skin.TextWarn : WarLook.TextGood, anchor: TextAnchor.MiddleLeft);
        y = card.yMax;
        return WarLook.Button(new Rect(card.xMax - PanelPad - buttonWidth, line + lowHeight - WarLook.ButtonHeight, buttonWidth, WarLook.ButtonHeight), button, BorTone.Good, blocked == null);
    }

    private void Heading(Rect rect, ref float y, string text)
    {
        WarLook.Label(new Rect(rect.x, y, rect.width, LineHeight), text, Color.white);
        y += LineHeight + 2f;
    }

    // ---- Right: the enemy, what is known, what changed ----

    private void Enemy(Rect rect)
    {
        if (enemyHeight <= rect.height)
        {
            EnemyColumn(rect);
            return;
        }
        Rect view = new(0f, 0f, rect.width - 16f, enemyHeight);
        Widgets.BeginScrollView(rect, ref enemyScroll, view);
        EnemyColumn(view);
        Widgets.EndScrollView();
    }

    private void EnemyColumn(Rect rect)
    {
        float y = rect.y;
        if (War.Attacks.Count > 0)
        {
            UnderAttack(rect, ref y);
            y += Gap;
        }
        if (War.Running)
        {
            Panel(rect, ref y, ("BOR_War_Enemy_" + War.Side).Translate(), EnemyMood(), EnemyLines());
            y += Gap;
        }
        if (War.Finale is WarStrike)
        {
            Panel(rect, ref y, "BOR_War_Finale_IfToday".Translate(), (outlook.word ?? "", outlook.tone == BorTone.Good ? WarLook.TextGood : outlook.tone == BorTone.Bad ? Skin.TextBad : Skin.TextWarn),
                new[] { outlook.text ?? "", War.Running ? "BOR_War_Finale_IfLess".Translate().Resolve() : "" }.Where(l => l.Length > 0));
            y += Gap;
        }
        else if (Light && War.InProgress)
        {
            // The last two things learned; only chapters that have opened.
            Panel(rect, ref y, "BOR_War_Known".Translate(), null,
                Enumerable.Range(1, War.Chapter).TakeLast(2).Select(n => ("BOR_War_Known_Chapter" + n).Translate().Resolve()));
            y += Gap;
        }
        if (allies.Count > 0)
        {
            Panel(rect, ref y, "BOR_War_Allies".Translate(), null, AllyLines());
            y += Gap;
        }
        enemyHeight = y - rect.y + ChangesHeight;
        Changes(new Rect(rect.x, y, rect.width, Mathf.Max(ChangesHeight, rect.yMax - y)));
    }

    // Who has been won over. What for is told by the battle plan, once there is one.
    private IEnumerable<string> AllyLines()
    {
        string stand = string.Join(", ", allies.Where(a => a.stands).Select(a => a.name));
        string lost = string.Join(", ", allies.Where(a => !a.stands).Select(a => a.name));
        if (stand.Length > 0)
        {
            yield return stand;
        }
        if (lost.Length > 0)
        {
            yield return "BOR_War_AlliesLost".Translate(lost);
        }
    }

    private void UnderAttack(Rect rect, ref float y)
    {
        Rect alarm = new(rect.x, y, rect.width, 44f);
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.realtimeSinceStartup * 3f);
        Skin.Section(alarm);
        Skin.Overlay(alarm.ContractedBy(1f), new Color(0.9f, 0.2f, 0.2f, 0.15f + 0.2f * pulse), BorTone.Bad);
        WarLook.Label(new Rect(alarm.x + PanelPad, alarm.y, alarm.width - PanelPad, alarm.height), "BOR_War_AttackUnderWay".Translate(), Color.white, anchor: TextAnchor.MiddleLeft);
        Pawn? attacker = War.Attacks.SelectMany(a => a.standing).FirstOrDefault(p => p.Spawned);
        string show = "BOR_War_Show".Translate();
        float width = WarLook.Width(show) + 24f;
        if (attacker != null && WarLook.Button(new Rect(alarm.xMax - width - 7f, alarm.y + 7f, width, 30f), show))
        {
            Close();
            CameraJumper.TryJumpAndSelect(attacker);
        }
        y = alarm.yMax;
    }

    // The enemy's current way of attacking, in a word or two.
    private (string, Color) EnemyMood() => War.Chapter < 2 ? ("BOR_War_Mood_Watching".Translate(), Color.white)
        : !WarAttacks.BigThreats ? ("BOR_War_Mood_Holding".Translate(), Color.white)
        : War.Chapter == 2 || !WarAttacks.RaidsAllowed ? ("BOR_War_Mood_Hunters".Translate(), Skin.TextWarn)
        : War.Chapter == 3 ? ("BOR_War_Mood_Raids".Translate(), Skin.TextWarn)
        : ("BOR_War_Mood_BigRaids".Translate(), Skin.TextBad);

    // What comes next, roughly when, and what is at stake. Nothing is announced that won't come.
    private static IEnumerable<string> EnemyLines()
    {
        yield return War.NextAttackKind switch
        {
            WarAttackKind.Hunter => "BOR_War_NextHunter".Translate(When()),
            WarAttackKind.Raid when War.Chapter >= 4 => "BOR_War_NextBigRaid".Translate(When()),
            WarAttackKind.Raid => "BOR_War_NextRaid".Translate(When()),
            _ => War.Chapter >= 2 && !WarAttacks.BigThreats ? "BOR_War_EnemyHolds".Translate() : "BOR_War_EnemyWatching".Translate()
        };
        if (War.NextAttackKind != WarAttackKind.None)
        {
            yield return ("BOR_War_Stakes_" + War.Side).Translate();
        }
    }

    private static string When()
    {
        double days = (War.NextAttackTick - Find.TickManager.TicksGame) / (double)GenDate.TicksPerDay;
        return ("BOR_War_When" + WarSchedule.RoughWhen(days)).Translate();
    }

    private void Panel(Rect rect, ref float y, string heading, (string text, Color color)? lead, IEnumerable<string> lines)
    {
        const float between = 4f;
        List<string> list = lines.ToList();
        float width = rect.width - PanelPad * 2f;
        Rect panel = new(rect.x, y, rect.width, 10f + LineHeight + (lead == null ? 0f : TitleHeight) + list.Sum(l => WarLook.Height(l, width) + between) + 8f);
        Skin.Section(panel);
        float x = panel.x + PanelPad;
        float line = panel.y + 10f;
        WarLook.Label(new Rect(x, line, width, LineHeight), heading, Color.white);
        line += LineHeight;
        if (lead is (string text, Color color))
        {
            WarLook.Label(new Rect(x, line, width, TitleHeight), text, color, GameFont.Medium, TextAnchor.MiddleLeft);
            line += TitleHeight;
        }
        foreach (string entry in list)
        {
            WarLook.Paragraph(x, ref line, width, entry, WarLook.TextBody);
            line += between;
        }
        y = panel.yMax;
    }

    // The latest change first: how much and why, with the rest under the mouse.
    private void Changes(Rect rect)
    {
        const float amountWidth = 30f;
        Skin.Section(rect);
        WarLook.Label(new Rect(rect.x + PanelPad, rect.y + 10f, rect.width - PanelPad * 2f, LineHeight), "BOR_War_Changes".Translate(), Color.white);
        Rect list = new(rect.x + PanelPad, rect.y + 10f + LineHeight + 2f, rect.width - PanelPad - 2f, rect.height - LineHeight - 20f);
        IReadOnlyList<WarChange> changes = War.Changes;
        if (changes.Count == 0)
        {
            WarLook.Label(list, "BOR_War_NoChanges".Translate(), WarLook.TextBody);
            return;
        }
        Rect view = new(0f, 0f, list.width - 16f, changes.Count * LineHeight);
        float reasonWidth = view.width - amountWidth - 10f;
        Widgets.BeginScrollView(list, ref changesScroll, view);
        for (int i = 0; i < changes.Count; i++)
        {
            WarChange change = changes[i];
            Rect row = new(0f, i * LineHeight, view.width, LineHeight);
            bool wrath = change.wrath != 0f;
            // Good for the colony's side: more wrath for the Dark, less of it for the Light.
            Color color = !wrath || change.wrath > 0f != Light ? WarLook.TextGood : Skin.TextBad;
            WarLook.Label(new Rect(row.x, row.y, amountWidth, row.height), WarLook.Signed(wrath ? change.wrath : change.intel), color, anchor: TextAnchor.MiddleRight);
            string reason = change.Reason;
            WarLook.Label(new Rect(row.x + amountWidth + 10f, row.y, reasonWidth, row.height), reason.Truncate(reasonWidth), WarLook.TextBody, anchor: TextAnchor.MiddleLeft);
            TooltipHandler.TipRegion(row, reason + "\n" + WarLook.Amounts(change.wrath, change.intel) + "\n"
                + "BOR_War_Ago".Translate((Find.TickManager.TicksGame - change.tick).ToStringTicksToPeriodVague()).Resolve());
        }
        Widgets.EndScrollView();
    }
}
