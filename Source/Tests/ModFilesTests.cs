using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace BeyondOurReach.Tests;

// Checks of the war's files against each other and against the rest of the mod. The war's files are told by their names:
// Source/War, a War folder, War_*.xml, or BOR_War.xml for texts.
public class ModFilesTests
{
    static readonly string Root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ThisFile())!, "..", ".."));

    // Words that would give a later chapter away, and the key of the first chapter whose texts may use them.
    static readonly (string word, string from)[] Spoilers =
        [("spire", "Chapter4"), ("iglic", "Chapter4"), ("iglę", "Chapter4"), ("upload", "Chapter5"), ("przesył", "Chapter5")];

    static string ThisFile([CallerFilePath] string path = "") => path;

    static IEnumerable<string> Files(string root, string pattern) => Directory.EnumerateFiles(root, pattern, SearchOption.AllDirectories)
        .Where(f => !Regex.IsMatch(Path.GetRelativePath(root, f), @"(^|[\\/])(obj|bin|\.git)([\\/]|$)"));

    static readonly string Expeditions = Path.Combine(Root, "Mods", "Expeditions");

    static List<string> WarXml => [.. Files(Path.Combine(Root, "Common", "Defs", "War"), "*.xml"), .. Files(Path.Combine(Root, "Common", "Patches", "War"), "*.xml"),
        .. Files(Path.Combine(Expeditions, "Defs"), "War_*.xml")];

    static List<string> WarCode => [.. Files(Path.Combine(Root, "Source", "War"), "*.cs"), .. Files(Path.Combine(Expeditions, "Source"), "War*.cs")];

    // Every file of Polish def texts, one in a folder for each def type: the war's own and those for Expeditions.
    static IEnumerable<string> PolishDefs => new[] { Root, Expeditions }.Select(r => Path.Combine(r, "Languages", "Polish", "DefInjected")).SelectMany(d => Files(d, "BOR_War.xml"));

    static Dictionary<string, string> Keyed(string language) => Files(Path.Combine(Root, "Languages", language, "Keyed"), "BOR_War.xml")
        .SelectMany(f => XDocument.Load(f).Root!.Elements()).ToDictionary(e => e.Name.LocalName, e => e.Value);

    static HashSet<string> DefNames(IEnumerable<string> files) => files.Select(f => XDocument.Load(f).Root!)
        .Where(r => r.Name.LocalName == "Defs").SelectMany(r => r.Elements()).Select(e => (string?)e.Element("defName"))
        .OfType<string>().Select(n => n.Trim()).ToHashSet();

    static HashSet<string> WarDefs => DefNames(WarXml);

    // The rest of the mod, without the war.
    static IEnumerable<string> BorXml => Files(Path.Combine(Root, "Common"), "*.xml").Concat(Files(Path.Combine(Root, "Mods"), "*.xml")).Except(WarXml);

    static HashSet<string> BorDefs => DefNames(BorXml);

    [Fact]
    public void Every_xml_file_parses()
    {
        foreach (string file in WarXml.Concat(PolishDefs))
        {
            XDocument.Load(file);
        }
    }

    // The def fields the game shows to players, which Polish has to translate.
    static readonly HashSet<string> ShownFields = ["label", "labelPlural", "description", "endMessage", "fixedName", "pawnSingular", "pawnsPlural", "reportString",
        "siteLabel", "nextSiteLabel", "arrived", "found", "action", "done", "undone"];

    // Every shown text in the defs as its DefInjected path ("Def.stages.0.label"), by def type.
    static IEnumerable<(string type, string path)> ShownTexts()
    {
        foreach (XElement def in WarXml.Select(f => XDocument.Load(f).Root!).Where(r => r.Name.LocalName == "Defs").SelectMany(r => r.Elements()))
        {
            string? name = (string?)def.Element("defName");
            if (name == null || (string?)def.Attribute("Abstract") == "True")
            {
                continue;
            }
            foreach (XElement field in def.Descendants().Where(e => ShownFields.Contains(e.Name.LocalName) && !e.HasElements))
            {
                IEnumerable<string> steps = field.AncestorsAndSelf().TakeWhile(e => e != def).Reverse()
                    .Select(e => e.Name.LocalName == "li" ? e.ElementsBeforeSelf("li").Count().ToString() : e.Name.LocalName);
                yield return (def.Name.LocalName, name + "." + string.Join(".", steps));
            }
        }
    }

    [Fact]
    public void Every_shown_def_text_is_in_polish()
    {
        HashSet<(string, string)> polish = PolishDefs
            .SelectMany(f => XDocument.Load(f).Root!.Elements()
                .Select(e => (Path.GetFileName(Path.GetDirectoryName(f)!), e.Name.LocalName))).ToHashSet();
        HashSet<(string, string)> shown = ShownTexts().ToHashSet();
        Assert.NotEmpty(shown);
        Assert.Empty(shown.Except(polish));
        Assert.Empty(polish.Except(shown));
    }

    [Fact]
    public void Texts_are_complete_in_both_languages()
    {
        Dictionary<string, string> english = Keyed("English");
        Dictionary<string, string> polish = Keyed("Polish");
        Assert.NotEmpty(english);
        Assert.Equal(english.Keys.Order(), polish.Keys.Order());
        foreach ((string key, string text) in english)
        {
            Assert.False(string.IsNullOrWhiteSpace(text), key);
            Assert.False(string.IsNullOrWhiteSpace(polish[key]), key);
            Assert.True(Slots(text).SetEquals(Slots(polish[key])), key + " has different {n} in English and Polish");
        }
    }

    static HashSet<string> Slots(string text) => Regex.Matches(text, @"\{\d+\}").Select(m => m.Value).ToHashSet();

    // Keys built at run time are written as "BOR_War_Chapter" + n, so a literal may also be the start of a key.
    [Fact]
    public void Every_name_in_the_code_exists()
    {
        HashSet<string> keys = [.. Keyed("English").Keys];
        HashSet<string> defs = WarDefs;
        foreach (string file in WarCode)
        {
            foreach (Match m in Regex.Matches(File.ReadAllText(file), "\"(BOR_War_\\w+)\""))
            {
                string name = m.Groups[1].Value;
                Assert.True(defs.Contains(name) || keys.Any(k => k.StartsWith(name)), $"{Path.GetFileName(file)} uses {name}, which is neither a text nor a def");
            }
        }
    }

    // A key built at run time counts as used through the literal it starts with: "BOR_War_Chapter" + n, "BOR_War_Offer_" + side.
    [Fact]
    public void Every_text_is_used()
    {
        List<string> literals = WarCode.SelectMany(f => Regex.Matches(File.ReadAllText(f), "\"(BOR_War_\\w*)\"").Select(m => m.Groups[1].Value)).ToList();
        foreach (string key in Keyed("English").Keys)
        {
            Assert.True(literals.Any(l => key == l || key.StartsWith(l) && (l.EndsWith('_') || char.IsDigit(key[l.Length]))), key + " is never used");
        }
    }

    [Fact]
    public void Def_names_are_the_wars_own()
    {
        HashSet<string> bor = BorDefs;
        foreach (string name in WarDefs)
        {
            Assert.Matches("^(BOR_War|BOR_OrientisCrusade$|BOR_Orientis_(Crusader|Marksman|Gunner|Domitor|Champion)$)", name);
            Assert.DoesNotContain(name, bor);
        }
    }

    // Every def class the code names in a [DefOf] field has to find its def.
    [Fact]
    public void Every_def_field_has_its_def()
    {
        HashSet<string> known = [.. WarDefs, .. BorDefs];
        foreach (string file in WarCode)
        {
            foreach (Match m in Regex.Matches(File.ReadAllText(file), @"public static \w+Def (BOR_\w+)"))
            {
                Assert.Contains(m.Groups[1].Value, known);
            }
        }
    }

    [Fact]
    public void Names_taken_from_beyond_our_reach_exist()
    {
        HashSet<string> known = [.. WarDefs, .. BorDefs];
        foreach (string file in WarXml)
        {
            foreach (XElement e in XDocument.Load(file).Descendants().Where(e => !e.HasElements))
            {
                // Tags are made up by us; a texture path is no name.
                string text = e.Value.Trim();
                if (Regex.IsMatch(text, @"^BOR_\w+$") && !text.StartsWith("BOR_Kind_"))
                {
                    Assert.True(known.Contains(text), $"{Path.GetFileName(file)} names {text}, which doesn't exist");
                }
                foreach (Match m in Regex.Matches(text, "defName=\"(\\w+)\""))
                {
                    Assert.Contains(m.Groups[1].Value, known);
                }
            }
        }
    }

    [Fact]
    public void Textures_exist()
    {
        foreach (string file in WarXml)
        {
            // The game's own textures are packed away and can't be checked.
            foreach (XElement e in XDocument.Load(file).Descendants().Where(e => e.Name.LocalName is "factionIconPath" or "iconPath" || e.Name.LocalName == "texPath" && e.Value.StartsWith("BOR/")))
            {
                // One picture for each way it can face.
                string path = e.Value + ((string?)e.Parent!.Element("graphicClass") == "Graphic_Multi" ? "_south" : "") + ".png";
                Assert.True(File.Exists(Path.Combine(Root, "Textures", path)), e.Value);
            }
        }
    }

    [Fact]
    public void Classes_named_in_the_xml_exist()
    {
        string code = string.Join("\n", Files(Path.Combine(Root, "Source"), "*.cs").Concat(WarCode).Select(File.ReadAllText));
        foreach (string file in WarXml)
        {
            foreach (Match m in Regex.Matches(File.ReadAllText(file), @"BeyondOurReach\.(\w+)"))
            {
                Assert.Matches($@"\bclass {m.Groups[1].Value}\b", code);
            }
        }
    }

    [Fact]
    public void No_text_gives_a_later_chapter_away()
    {
        IEnumerable<(string key, string text)> texts = Keyed("English").Concat(Keyed("Polish")).Select(t => (t.Key, t.Value))
            .Concat(WarXml.SelectMany(f => XDocument.Load(f).Root!.Elements()).SelectMany(def => def.Descendants().Where(e => ShownFields.Contains(e.Name.LocalName) || e.Name.LocalName == "letterText")
                .Select(e => (First(def), e.Value))))
            .Concat(PolishDefs.SelectMany(f => XDocument.Load(f).Root!.Elements())
                .Select(e => (FirstOf(e.Name.LocalName.Split('.')[0]), e.Value)));
        foreach ((string key, string text) in texts)
        {
            foreach ((string word, string from) in Spoilers)
            {
                bool allowed = key.Contains(from) || from == "Chapter4" && key.Contains("Chapter5") || key.StartsWith("BOR_War_Finale_");
                Assert.False(!allowed && text.Contains(word, StringComparison.OrdinalIgnoreCase), key + ": " + text);
            }
        }
    }

    // A def's name with the chapter its mission, or the mission it stands in, first comes in: "BOR_War_LesserSpire Chapter4".
    static string First(XElement def) => FirstOf((string?)def.Element("defName") ?? "");

    static string FirstOf(string name)
    {
        // Nothing of the finale is seen before the last chapter.
        if (FinaleDefs.Contains(name))
        {
            return name + " Chapter5";
        }
        name = name.Replace("BOR_War_Exp_", "BOR_War_");
        List<int> chapters = Missions.Where(m => Text(m, "defName") == name || Text(m, "thing") == name || Text(m, "nextThing") == name).Select(m => int.Parse(Text(m, "chapter")!)).ToList();
        return chapters.Count == 0 ? name : name + " Chapter" + chapters.Min();
    }

    static readonly string FinaleFile = Path.Combine(Root, "Common", "Defs", "War", "War_Finale.xml");

    static readonly HashSet<string> FinaleDefs = DefNames([FinaleFile]);

    static XElement Settings => XDocument.Load(Path.Combine(Root, "Common", "Defs", "War", "War_Settings.xml")).Root!.Elements().Single();

    static readonly string Data = Path.GetFullPath(Path.Combine(Root, "..", "..", "Data"));

    // Where in the code the texts of the last chapter may be asked for: the finale itself, and places that ask whether it is open.
    [Fact]
    public void Only_the_finale_and_the_war_screen_use_the_texts_of_the_finale()
    {
        HashSet<string> may = ["GameComponent_War.cs", "WarFinale.cs", "WarUpload.cs", "WarStrike.cs", "WarSpire.cs", "WarEnding.cs", "WarHelpers.cs", "WarCarrier.cs",
            "Window_War.cs", "Window_WarPlan.cs", "Window_WarBar.cs"];
        Assert.Empty(WarCode.Where(f => File.ReadAllText(f).Contains("BOR_War_Finale_")).Select(f => Path.GetFileName(f)!).Except(may));
    }

    [Fact]
    public void The_war_goes_all_the_way_to_its_end()
    {
        Assert.Equal("5", Text(Settings, "lastBuiltChapter"));
        Assert.Equal(5, Settings.Element("darkChapters")!.Elements().Count());
        Assert.Equal(5, Settings.Element("lightChapters")!.Elements().Count());
        Assert.DoesNotContain("BOR_War_OfferTest", Keyed("English").Keys);
    }

    // Every number in the settings class is written down in the file people are told to look in.
    [Fact]
    public void Every_setting_is_in_the_settings_file()
    {
        string code = File.ReadAllText(Path.Combine(Root, "Source", "War", "WarSettings.cs"));
        code = code[code.IndexOf("class WarSettingsDef", StringComparison.Ordinal)..code.IndexOf("[DefOf]", StringComparison.Ordinal)];
        List<string> fields = Regex.Matches(code, @"^    public [\w<>?]+ (\w+)(?: = .*)?;", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToList();
        Assert.Contains("uploadHours", fields);
        Assert.Contains("troops", fields);
        Assert.Equal(fields.Order(), Settings.Elements().Select(e => e.Name.LocalName).Where(n => n != "defName").Order());
    }

    [Theory]
    [InlineData("lightingWrath", "100")]
    [InlineData("uploadHours", "72")]
    [InlineData("bloodRiteHours", "12")]
    [InlineData("assaultHours", "10")]
    [InlineData("fallenWrath", "60")]
    [InlineData("strikeDays", "10")]
    [InlineData("strikePauseHours", "24")]
    [InlineData("garrisonStrength", "0.5")]
    [InlineData("reinforceHours", "2")]
    [InlineData("allyRestDays", "5")]
    [InlineData("sabotage", "0.25")]
    [InlineData("orbitalStrikes", "3")]
    public void The_finale_has_the_numbers_of_the_design(string field, string value) => Assert.Equal(value, Text(Settings, field));

    // What the battle plan promises is what the jobs do.
    [Theory]
    [InlineData("GroundTroops", "Eight", 8)]
    [InlineData("CataphractGuard", "Four", 4)]
    [InlineData("RaidingParty", "Ten", 10)]
    public void Lent_fighters_are_as_many_as_promised(string job, string word, int count)
    {
        XElement troops = Settings.Element("troops")!.Elements("li").Single(t => Text(t, "job") == job);
        Assert.Equal(count, troops.Element("kinds")!.Elements("li").Sum(k => int.Parse(Text(k, "count")!)));
        Assert.StartsWith(word + " ", Keyed("English")["BOR_War_Finale_JobText_" + job]);
    }

    [Fact]
    public void Every_job_and_ally_has_its_texts()
    {
        Dictionary<string, string> keys = Keyed("English");
        foreach (WarAlly ally in Enum.GetValues<WarAlly>().Where(a => a != WarAlly.None))
        {
            Assert.Contains("BOR_War_Finale_Ally_" + ally, keys.Keys);
            Assert.Contains("BOR_War_Finale_Why_" + ally, keys.Keys);
        }
        foreach (WarJob job in Enum.GetValues<WarJob>().Where(j => j != WarJob.None))
        {
            Assert.Contains("BOR_War_Finale_Job_" + job, keys.Keys);
            Assert.Contains("BOR_War_Finale_JobText_" + job, keys.Keys);
        }
    }

    static Dictionary<string, XElement> Kinds(IEnumerable<string> files) => files.Select(f => XDocument.Load(f).Root!).Where(r => r.Name.LocalName == "Defs")
        .SelectMany(r => r.Elements("PawnKindDef")).Where(k => k.Element("defName") != null).GroupBy(k => Text(k, "defName")!).ToDictionary(g => g.Key, g => g.First());

    // They are named, not linked, because some belong to DLCs: a wrong name would only ever be skipped without a word.
    [Fact]
    public void Creatures_and_lent_fighters_exist()
    {
        Dictionary<string, XElement> game = Kinds(Files(Data, "*.xml").Where(f => f.Contains(Path.DirectorySeparatorChar + "Defs" + Path.DirectorySeparatorChar)));
        Dictionary<string, XElement> bor = Kinds(Files(Path.Combine(Root, "Common"), "*.xml"));
        foreach (string name in Settings.Element("troops")!.Descendants("kind").Select(k => k.Value))
        {
            Assert.True(game.ContainsKey(name) || bor.ContainsKey(name), name);
        }
        List<string> creatures = Settings.Element("creatures")!.Elements("li").Select(c => Text(c, "kind")!).ToList();
        Assert.Equal(creatures.Distinct(), creatures);
        foreach (string name in creatures)
        {
            Assert.True(game.ContainsKey(name), name);
            // These fight everyone, the Umbrals as well, or have a story of their own.
            Assert.DoesNotContain("<hostileToAll>true", game[name].ToString());
            Assert.DoesNotContain(name, new[] { "Metalhorror", "Dreadmeld", "Sightstealer", "Revenant", "Nociosphere" });
        }
        Assert.All(Settings.Element("creatures")!.Elements("li"), c => Assert.True(int.Parse(Text(c, "weight")!) > 0));
    }

    // Anomaly's creatures stand only at the enemy's spires.
    [Fact]
    public void Creatures_guard_only_the_spires() =>
        Assert.Equal(["BOR_War_LightLesserSpire"], Missions.Where(m => Text(m, "creatures") == "true").Select(m => Text(m, "defName")));

    // The game makes a blueprint and a frame only for what has a designation category, and a button in the Architect menu for
    // everything in one, unless told otherwise.
    [Fact]
    public void The_dark_spire_can_be_built_but_is_in_no_menu()
    {
        XElement spire = XDocument.Load(FinaleFile).Root!.Elements("ThingDef").Single(d => Text(d, "defName") == "BOR_War_DarkSpire");
        Assert.Equal("BOR", Text(spire, "designationCategory"));
        Assert.Equal("false", Text(spire, "canGenerateDefaultDesignator"));
        Assert.Null(spire.Element("minifiedDef"));
        Assert.Null(spire.Element("designatorDropdown"));
        // The game's own worker keeps it off gravships, and their decks from being laid under it.
        Assert.Equal(["BeyondOurReach.PlaceWorker_WarSpire", "PlaceWorker_InvalidOverSubstructure"], spire.Element("placeWorkers")!.Elements("li").Select(l => l.Value));
        Assert.Equal("21333", spire.Element("statBases")!.Element("MaxHitPoints")!.Value);
        Assert.Equal("75938", spire.Element("statBases")!.Element("WorkToBuild")!.Value);
        Assert.Equal("400", spire.Element("costList")!.Element("BOR_Tenebrite")!.Value);
        Assert.Equal("20", spire.Element("costList")!.Element("BOR_ComponentIII")!.Value);
    }

    // It carries lent fighters. If it ended when the colony moves, they would turn into colonists.
    [Fact]
    public void The_helpers_quest_stays_out_of_sight()
    {
        XElement quest = XDocument.Load(FinaleFile).Root!.Elements("QuestScriptDef").Single();
        Assert.Equal("true", Text(quest, "defaultHidden"));
        Assert.Equal("false", Text(quest, "sendAvailableLetter"));
        Assert.Equal("false", Text(quest, "endOnColonyMove"));
        Assert.Equal("0", Text(quest, "rootSelectionWeight"));
    }

    static List<XElement> Missions => XDocument.Load(Path.Combine(Root, "Common", "Defs", "War", "War_Missions.xml")).Root!.Elements("BeyondOurReach.WarMissionDef").ToList();

    static string? Text(XElement def, string field) => (string?)def.Element(field);

    // The missions of the design, with the chapter each first comes in and what it is worth.
    [Theory]
    [InlineData("DarkSeeding", "Dark", 1, 3, 0)]
    [InlineData("DarkCalling", "Dark", 2, 3, 0)]
    [InlineData("DarkHarvest", "Dark", 3, 4, 0)]
    [InlineData("DarkLesserSpire", "Dark", 4, 5, 0)]
    [InlineData("LightSeeding", "Light", 1, -6, 3)]
    [InlineData("LightCalling", "Light", 2, -6, 3)]
    [InlineData("LightHarvest", "Light", 3, -9, 3)]
    [InlineData("LightLesserSpire", "Light", 4, -12, 3)]
    [InlineData("TakeAlive", "Light", 2, 0, 8)]
    [InlineData("BrokenMirror", "Light", 3, 0, 10)]
    [InlineData("FollowHarbinger", "Light", 4, 0, 12)]
    public void Missions_are_worth_what_was_agreed(string name, string side, int chapter, int wrath, int intel)
    {
        XElement m = Missions.Single(m => Text(m, "defName") == "BOR_War_" + name);
        Assert.Equal(side, Text(m, "side"));
        Assert.Equal(chapter.ToString(), Text(m, "chapter"));
        Assert.Equal(wrath, int.Parse(Text(m, "wrath") ?? "0"));
        Assert.Equal(intel, int.Parse(Text(m, "intel") ?? "0"));
        Assert.Null(Text(m, "ally"));
    }

    [Fact]
    public void Every_ally_has_one_mission_and_it_is_worth_nothing_else()
    {
        List<XElement> allies = Missions.Where(m => Text(m, "ally") != null).ToList();
        Assert.Equal(Enum.GetValues<WarAlly>().Where(a => a != WarAlly.None).Order(), allies.Select(m => Enum.Parse<WarAlly>(Text(m, "ally")!)).Order());
        Assert.Equal(17, Missions.Count);
        foreach (XElement m in allies)
        {
            Assert.Equal(WarMissionRules.SideOf(Enum.Parse<WarAlly>(Text(m, "ally")!)).ToString(), Text(m, "side"));
            Assert.Null(Text(m, "wrath"));
            Assert.Null(Text(m, "intel"));
            Assert.Equal("3", Text(m, "chapter"));
        }
    }

    // What each kind of goal needs from its def, and that its quest leads back to it.
    [Fact]
    public void Missions_have_what_their_goal_needs()
    {
        Dictionary<string, XElement> quests = WarXml.SelectMany(f => XDocument.Load(f).Root!.Elements("QuestScriptDef")).ToDictionary(q => Text(q, "defName")!);
        foreach (XElement m in Missions)
        {
            string name = Text(m, "defName")!;
            Assert.Equal(name, quests[Text(m, "quest")!].Element("root")!.Element("mission")!.Value);
            string[] needed = Text(m, "partClass")!.Split('_')[^1] switch
            {
                "Destroy" => ["thing"],
                "Hold" => ["thing", "nextThing", "action", "waves", "waveHours"],
                "Search" => ["thing", "action"],
                "Item" => ["thing"],
                "Question" => ["action"],
                "Beast" => ["kinds"],
                "Person" => ["kinds", "action", "waves", "waveHours"],
                "Captives" => ["kinds", "people", "goal", "action"],
                "Defend" => ["ally", "waves", "waveHours", "waveStrength"],
                "Raid" => ["ally", "camp", "waveStrength"],
                string other => throw new ArgumentException(other)
            };
            foreach (string field in needed.Concat(["label", "description", "siteLabel", "arrived", "done", "undone", "foe"]))
            {
                Assert.False(string.IsNullOrWhiteSpace(m.Element(field)?.Value), name + " has no " + field);
            }
            Assert.Equal(Text(m, "partClass")!.EndsWith("_Search") && m.Element("nextThing") != null, m.Element("found") != null && m.Element("nextSiteLabel") != null);
        }
    }

    // Every mission can be done by a squad: one site on Expeditions' board for each, by a worker that tells the mission.
    [Fact]
    public void Every_mission_is_on_the_expeditions_board()
    {
        List<XElement> sites = XDocument.Load(Path.Combine(Root, "Mods", "Expeditions", "Defs", "War_ExpeditionSites.xml")).Root!.Elements().Where(e => e.Element("defName") != null).ToList();
        Assert.Equal(Missions.Select(m => Text(m, "quest")).Order(), sites.Select(s => s.Element("link")!.Element("questRoots")!.Elements("li").Single().Value).Order());
        foreach (XElement s in sites)
        {
            Assert.Equal("BeyondOurReach.SiteLinkWorker_War", s.Element("link")!.Element("workerClass")!.Value);
            Assert.Equal(Text(s, "defName"), s.Element("link")!.Element("questRoots")!.Value.Trim().Replace("BOR_War_", "BOR_War_Exp_"));
        }
        Assert.Contains("<li IfModActive=\"bambaryla.expeditions\">Mods/Expeditions</li>", File.ReadAllText(Path.Combine(Root, "LoadFolders.xml")));
    }

    // The numbers a mission's texts tell the player are those it plays by.
    [Theory]
    [InlineData("DarkSeeding", "description", "three waves", "waves", "3")]
    [InlineData("DarkSeeding", "description", "two days", "waveHours", "48")]
    [InlineData("DarkSeeding", "arrived", "two days", "waveHours", "48")]
    [InlineData("DarkLesserSpire", "description", "three waves", "waves", "3")]
    [InlineData("DarkLesserSpire", "description", "two days", "waveHours", "48")]
    [InlineData("DarkLesserSpire", "arrived", "a few hours", "actHours", "6")]
    [InlineData("DarkHarvest", "description", "five pilgrims", "people", "5")]
    [InlineData("DarkHarvest", "description", "at least three", "goal", "3")]
    [InlineData("LightHarvest", "description", "four captives", "people", "4")]
    [InlineData("LightHarvest", "description", "at least three", "goal", "3")]
    [InlineData("AllyOutlanders", "description", "three waves", "waves", "3")]
    [InlineData("AllyOutlanders", "arrived", "half a day", "waveHours", "12")]
    [InlineData("AllyEmpire", "description", "three waves", "waves", "3")]
    [InlineData("AllyEmpire", "arrived", "half a day", "waveHours", "12")]
    public void Mission_texts_tell_the_numbers_they_play_by(string name, string text, string words, string field, string value)
    {
        XElement m = Missions.Single(m => Text(m, "defName") == "BOR_War_" + name);
        Assert.Contains(words, Text(m, text));
        Assert.Equal(value, Text(m, field));
    }

    [Fact]
    public void Missions_can_be_done_and_allies_are_named()
    {
        foreach (XElement m in Missions)
        {
            string name = Text(m, "defName")!;
            Assert.True(int.Parse(Text(m, "goal") ?? "0") <= int.Parse(Text(m, "people") ?? "0"), name);
            if (Text(m, "ally") != null)
            {
                foreach (string field in new[] { "description", "done", "undone" })
                {
                    Assert.True(Text(m, field)!.Contains("{0}"), $"{name}.{field} doesn't name the ally");
                }
            }
        }
    }

    // A squad that has to hold something out of sight is away at least as long as the colony would be.
    [Fact]
    public void A_squad_stays_as_long_as_the_mission_takes()
    {
        Dictionary<string, XElement> sites = XDocument.Load(Path.Combine(Root, "Mods", "Expeditions", "Defs", "War_ExpeditionSites.xml")).Root!.Elements()
            .Where(e => e.Element("defName") != null).ToDictionary(e => Text(e, "defName")!);
        foreach (XElement m in Missions.Where(m => Text(m, "partClass")!.EndsWith("_Hold")))
        {
            double days = double.Parse(sites[Text(m, "quest")!.Replace("BOR_War_", "BOR_War_Exp_")].Descendants("daysOnSite").Single().Value, System.Globalization.CultureInfo.InvariantCulture);
            Assert.True(days * 24 >= int.Parse(Text(m, "waveHours")!), Text(m, "defName"));
        }
    }

    // {0} is the ally, {1} the foe; in an action, {0} is a person.
    [Fact]
    public void Mission_texts_use_the_same_names_in_polish()
    {
        Dictionary<string, string> polish = XDocument.Load(Path.Combine(Root, "Languages", "Polish", "DefInjected", "BeyondOurReach.WarMissionDef", "BOR_War.xml")).Root!.Elements().ToDictionary(e => e.Name.LocalName, e => e.Value);
        foreach (XElement m in Missions)
        {
            bool people = Text(m, "partClass")!.Split('_')[^1] is "Question" or "Person" or "Captives";
            foreach (XElement e in m.Elements().Where(e => ShownFields.Contains(e.Name.LocalName)))
            {
                string key = Text(m, "defName") + "." + e.Name.LocalName;
                Assert.True(Slots(e.Value).SetEquals(Slots(polish[key])), key);
                if (e.Name.LocalName == "action")
                {
                    Assert.Equal(people, e.Value.Contains("{0}"));
                }
                else
                {
                    Assert.False(e.Value.Contains("{0}") && Text(m, "ally") == null, key + " names an ally it doesn't have");
                }
            }
        }
    }

    // Chapter names come only from ChapterName, and only for chapters up to the one reached.
    [Fact]
    public void War_screen_names_no_future_chapter()
    {
        string code = File.ReadAllText(Path.Combine(Root, "Source", "War", "Window_War.cs"));
        Assert.DoesNotContain("\"BOR_War_Chapter", code);
        Assert.Single(Regex.Matches(code, @"\bChapterName\b"));
        Assert.Contains("Enumerable.Range(1, War.Chapter).Select(GameComponent_War.ChapterName)", code);
        // What the colony knows grows with the chapters in the same way.
        Assert.Single(Regex.Matches(code, "BOR_War_Known_Chapter"));
        Assert.Contains("Enumerable.Range(1, War.Chapter).TakeLast(2).Select(n => (\"BOR_War_Known_Chapter\" + n)", code);
    }

    static IEnumerable<XElement> Research(IEnumerable<string> files) => files.Select(f => XDocument.Load(f).Root!)
        .Where(r => r.Name.LocalName == "Defs").SelectMany(r => r.Elements("ResearchProjectDef"));

    // Cost 0: finished from the start, so the reward never shows up as research the colony could do.
    [Fact]
    public void War_research_is_finished_from_the_start()
    {
        List<XElement> war = Research(WarXml).ToList();
        Assert.NotEmpty(war);
        foreach (XElement r in war)
        {
            Assert.Equal("0", (string?)r.Element("baseCost"));
            Assert.Null(r.Element("knowledgeCost"));
            Assert.False(string.IsNullOrEmpty((string?)r.Element("techLevel")), (string?)r.Element("defName"));
        }
    }

    // The game moves research nodes that sit too close to each other, hidden or not; the war's are kept clear of every
    // other node in the game, Beyond Our Reach and the war, so nothing a player sees ever moves for them.
    [Fact]
    public void War_research_sits_apart_from_every_node()
    {
        string data = Path.GetFullPath(Path.Combine(Root, "..", "..", "Data"));
        Assert.True(Directory.Exists(data), data);
        static (string name, float x, float y)? Spot(XElement r) =>
            r.Element("researchViewX") is XElement x && r.Element("researchViewY") is XElement y
                ? ((string?)r.Element("defName") ?? "", float.Parse(x.Value, System.Globalization.CultureInfo.InvariantCulture),
                    float.Parse(y.Value, System.Globalization.CultureInfo.InvariantCulture))
                : null;
        List<(string name, float x, float y)> war = Research(WarXml).Select(Spot).OfType<(string, float, float)>().ToList();
        List<(string name, float x, float y)> others = Research(Files(data, "*.xml").Where(f => f.Contains(Path.DirectorySeparatorChar + "Defs" + Path.DirectorySeparatorChar))
                .Concat(BorXml))
            .Select(Spot).OfType<(string, float, float)>().ToList();
        Assert.Equal(2, war.Count);
        Assert.NotEmpty(others);
        foreach ((string name, float x, float y) in war)
        {
            foreach ((string other, float ox, float oy) in others.Concat(war.Where(w => w.name != name)))
            {
                Assert.True(Math.Abs(x - ox) >= 2f || Math.Abs(y - oy) >= 2f, $"{name} is too close to {other}");
            }
        }
    }
}
