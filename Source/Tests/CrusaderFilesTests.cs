using System.Runtime.CompilerServices;
using System.Xml.Linq;

namespace BeyondOurReach.Tests;

public class CrusaderFilesTests
{
    static readonly string Common = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ThisFile())!, "..", "..", "Common"));

    static string ThisFile([CallerFilePath] string path = "") => path;

    // The table in the design, as the user may change it: kind, armour, weapons.
    static readonly Dictionary<string, (string armor, string[] weapons)> Table = new()
    {
        ["Crusader"] = ("TemplarArmor", ["PowerLongsword", "PowerAxe"]),
        ["Marksman"] = ("SaladinArmor", ["LaserCrossbow", "Musket"]),
        ["Gunner"] = ("SaladinArmor", ["Arquebus", "Blunderbuss", "Pistol"]),
        ["Domitor"] = ("BlackTemplarArmor", ["PowerPoleHammer", "Cannon"]),
        ["Champion"] = ("BlackTemplarArmor", ["PowerPoleHammer"]),
    };

    static Dictionary<string, List<string>> WeaponTags()
    {
        Dictionary<string, List<string>> tags = new();
        foreach (XElement op in XDocument.Load(Path.Combine(Common, "Patches", "War", "War_Weapons.xml")).Root!.Descendants("Operation"))
        {
            string weapon = System.Text.RegularExpressions.Regex.Match((string)op.Element("xpath")!, "defName=\"BOR_Orientis_(\\w+)\"").Groups[1].Value;
            tags[weapon] = op.Descendants("li").Select(li => li.Value).ToList();
        }
        return tags;
    }

    static IEnumerable<XElement> Kinds => XDocument.Load(Path.Combine(Common, "Defs", "War", "War_PawnKinds.xml")).Root!.Elements("PawnKindDef")
        .Where(k => k.Element("defName") != null);

    [Fact]
    public void Every_crusader_kind_has_a_weapon()
    {
        Dictionary<string, List<string>> tags = WeaponTags();
        Assert.Equal(Table.Keys.Order(), Kinds.Select(k => ((string)k.Element("defName")!)["BOR_Orientis_".Length..]).Order());
        foreach ((string role, (string armor, string[] weapons)) in Table)
        {
            XElement kind = Kinds.Single(k => (string)k.Element("defName")! == "BOR_Orientis_" + role);
            string tag = kind.Descendants("weaponTag").Single().Value;
            Assert.Equal("BOR_Kind_Orientis_" + role, tag);
            Assert.Equal(weapons.Order(), tags.Where(t => t.Value.Contains(tag)).Select(t => t.Key).Order());
            Assert.Contains("BOR_Orientis_" + armor, kind.Element("apparelRequired")!.Elements().Select(e => e.Value));
        }
    }

    // A touch goes only on parts the blessing bench can bless, and the champion has them all.
    [Fact]
    public void Every_crusader_kind_is_touched_by_the_holy()
    {
        List<string> blessable = XDocument.Load(Path.Combine(Common, "Defs", "ThingDefs_Buildings", "orientis", "Buildings_Orientis.xml"))
            .Descendants("blessableParts").Single().Elements().Select(e => e.Value).ToList();
        foreach (XElement kind in Kinds)
        {
            List<string> touched = kind.Descendants("touchedParts").Single().Elements().Select(e => e.Value).ToList();
            Assert.NotEmpty(touched);
            Assert.Empty(touched.Except(blessable));
            if ((string)kind.Element("defName")! == "BOR_Orientis_Champion")
            {
                Assert.Equal(blessable.Order(), touched.Order());
            }
        }
    }

    [Fact]
    public void Player_only_weapons_stay_player_only()
    {
        Dictionary<string, List<string>> tags = WeaponTags();
        Assert.False(tags.ContainsKey("PlasmaCrossbow"));
        Assert.False(tags.ContainsKey("PowerDagger"));
    }

    [Fact]
    public void The_champion_never_joins_a_raid() =>
        Assert.DoesNotContain(XDocument.Load(Path.Combine(Common, "Defs", "War", "War_Faction.xml")).Descendants("options").Elements(),
            e => e.Name.LocalName == "BOR_Orientis_Champion");

    // The crusade's ideoligion is generated, not loaded from a file. The game crashes on a culture that can't name its
    // deities, and logs an error when it runs out of unused names (up to four deities, each with its own).
    [Fact]
    public void The_crusade_culture_can_name_everything_its_ideoligion_needs()
    {
        XElement defs = XDocument.Load(Path.Combine(Common, "Defs", "War", "War_Faction.xml")).Root!;
        XElement culture = defs.Elements("CultureDef").Single();
        foreach ((string maker, string root) in new[]
        {
            ("pawnNameMaker", "r_name"), ("ideoNameMaker", "r_ideoName"), ("ideoNameMaker", "r_ideoAdjective"), ("ideoNameMaker", "r_memberName"),
            ("deityNameMaker", "r_deityName"), ("deityTypeMaker", "r_deityType"), ("leaderTitleMaker", "r_leaderTitle"), ("festivalNameMaker", "festivalName")
        })
        {
            string? pack = (string?)culture.Element(maker);
            Assert.True(pack != null, $"{maker} is missing");
            XElement def = defs.Elements("RulePackDef").Single(d => (string?)d.Element("defName") == pack);
            int rules = def.Descendants("li").Select(li => li.Value.Split("->")[0].Split('(')[0]).Count(name => name == root);
            Assert.True(rules >= (maker == "deityNameMaker" ? 8 : 1), $"{pack} has {rules} rules for {root}");
        }
    }
}
