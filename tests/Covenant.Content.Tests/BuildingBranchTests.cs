using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using static Covenant.Content.Tests.GuildContent;

namespace Covenant.Content.Tests;

/// <summary>Which buildings belong together, and what has to stand before each of them.</summary>
public sealed class BuildingBranchTests
{
    private const string Smithy = "base:smithy";

    private static readonly GameContent Content = OpenSet;

    /// <summary>
    /// Every building of the open set by the branch to which it belongs, without the "base:" of their ids. The computer decides for one
    /// of them for a whole game, so whatever changes about guilds, nothing may move to another branch without anybody noticing. The
    /// main building of a guild is no decision for any of them, but whoever needs the tower instead of extending it begins there, and
    /// whoever wants a workshop with the larger hall that it needs.
    /// </summary>
    private static readonly Dictionary<string, string> Branches = new()
    {
        ["warriors-hall"] = "warriors-hall warriors-hall-2 warriors-hall-3",
        ["thieves-hall"] = "thieves-hall thieves-hall-2 thieves-hall-3",
        ["warriors-hall-2"] = "weaponsmith weaponsmith-2 weaponsmith-3 armourer armourer-2 armourer-3 military-academy military-academy-2 military-academy-3",
        ["thieves-hall-2"] = "bowyer bowyer-2 bowyer-3 fletcher fletcher-2 fletcher-3 intelligence intelligence-2 intelligence-3 rogues-school rogues-school-2 rogues-school-3",
        ["barracks"] = "barracks light-armoury heavy-armoury",
        ["stables"] = "stables coursers destriers",
        ["drill-ground"] = "drill-ground weapon-masters",
        ["range"] = "range archers-armoury rangers-lodge",
        ["practice-yard"] = "practice-yard master-archers",
        ["tavern"] = "tavern tavern-2 tavern-3",
        ["mages-tower"] = "mages-tower mages-tower-2 mages-tower-3 enchanter enchanter-2 enchanter-3 library larger-library great-library summoning-circle larger-circle great-circle tamers master-tamers healers mages-school mages-school-2 mages-school-3",
        ["counting-house"] = "counting-house vaults mint",
        ["market"] = "market bakers granary",
        ["brewery"] = "brewery cellars great-brewery",
        ["smithy"] = "smithy weaponsmiths armourers",
        ["town-temple"] = "town-temple shrines magic-workshops",
        ["guardhouse"] = "guardhouse guards-quarters larger-quarters",
        ["monument"] = "monument elite-barracks elite-barracks-2 elite-barracks-3 magic-stables magic-stables-2 magic-stables-3",
        ["shared-hall"] = "shared-hall elite-range elite-range-2 elite-range-3 scrying-chamber scrying-chamber-2 scrying-chamber-3",
    };

    [Fact]
    public void Every_building_belongs_to_the_branch_that_it_always_had()
    {
        string[] younger = [Hall, Lodge, $"{Hall}-2", $"{Lodge}-2"];
        Assert.Equal(Listed(Branches), BranchesOf(Content));
        Assert.Equal(Listed(Branches.Where(branch => !younger.Contains($"base:{branch.Key}"))).Where(line => WithoutHalls.Buildings.ContainsKey(line.Split(' ')[0])), BranchesOf(WithoutHalls));

        static string[] Listed(IEnumerable<KeyValuePair<string, string>> branches) =>
            [.. branches.SelectMany(branch => branch.Value.Split(' '), (branch, building) => $"base:{building} of base:{branch.Key}").Order(StringComparer.Ordinal)];

        static string[] BranchesOf(GameContent content) =>
            [.. content.Buildings.Values.Select(building => $"{building.Id} of {content.BranchOf(building).Id}").Order(StringComparer.Ordinal)];
    }

    /// <summary>The pictures of buildings do not change because their guild begins with a main building.</summary>
    [Fact]
    public void Main_buildings_change_nothing_about_what_others_are_for() =>
        Assert.All(WithoutHalls.Buildings.Values, building => Assert.Equal(WithoutHalls.UseOf(building), Content.UseOf(Content.Buildings[building.Id])));

    [Theory]
    [InlineData("base:great-circle", "", "base:mages-tower base:summoning-circle base:larger-circle base:great-circle")]
    [InlineData("base:great-circle", "base:mages-tower base:summoning-circle base:library", "base:larger-circle base:great-circle")]
    [InlineData("base:tamers", "", "base:mages-tower base:summoning-circle base:tamers")]
    [InlineData("base:master-tamers", "base:mages-tower", "base:summoning-circle base:tamers base:master-tamers")]
    [InlineData("base:smithy", "base:barracks", "base:smithy")]
    [InlineData("base:smithy", "base:smithy", "")]
    public void What_a_building_needs_comes_in_the_order_in_which_it_can_be_built(string building, string standing, string expected)
    {
        Assert.Equal(expected, Way(Content, building, standing));
        Assert.Equal(expected, Way(WithoutHalls, building, standing));
    }

    /// <summary>With a main building, everything that begins a branch waits for it, also what a pack adds without a word about it.</summary>
    [Theory]
    [InlineData("base:stables", "", "base:warriors-hall base:stables")]
    [InlineData("base:destriers", "", "base:warriors-hall base:stables base:destriers")]
    [InlineData("base:destriers", "base:warriors-hall base:barracks base:stables", "base:destriers")]
    [InlineData("test:shed", "", "base:warriors-hall test:shed")]
    [InlineData("base:warriors-hall", "", "base:warriors-hall")]
    [InlineData("base:weaponsmith", "", "base:warriors-hall base:warriors-hall-2 base:weaponsmith")]
    [InlineData("base:armourer-3", "", "base:warriors-hall base:warriors-hall-2 base:armourer base:armourer-2 base:warriors-hall-3 base:armourer-3")]
    [InlineData("base:enchanter", "", "base:mages-tower base:mages-tower-2 base:thieves-hall base:thieves-hall-2 base:bowyer base:enchanter")]
    [InlineData("base:enchanter", "base:warriors-hall base:warriors-hall-2 base:armourer", "base:mages-tower base:mages-tower-2 base:enchanter")]
    [InlineData("base:enchanter-3", "base:mages-tower base:mages-tower-2 base:enchanter", "base:enchanter-2 base:mages-tower-3 base:enchanter-3")]
    [InlineData("base:fletcher-2", "base:thieves-hall base:range", "base:thieves-hall-2 base:fletcher base:fletcher-2")]
    [InlineData("base:intelligence-3", "base:thieves-hall", "base:thieves-hall-2 base:intelligence base:intelligence-2 base:thieves-hall-3 base:intelligence-3")]
    [InlineData("base:tavern-2", "base:thieves-hall", "base:tavern base:thieves-hall-2 base:tavern-2")]
    public void The_main_building_comes_first(string building, string standing, string expected) => Assert.Equal(expected, Way(WithAcademy, building, standing));

    /// <summary>Two steps of one of two branches, and a smithy.</summary>
    [Theory]
    [InlineData("", "base:warriors-hall; base:light-armoury base:heavy-armoury base:coursers base:destriers; base:smithy")]
    [InlineData("base:warriors-hall base:barracks base:light-armoury", "base:smithy")]
    [InlineData("base:warriors-hall base:barracks base:smithy", "base:light-armoury base:heavy-armoury base:coursers base:destriers")]
    [InlineData("base:warriors-hall base:barracks base:stables", "base:light-armoury base:heavy-armoury base:coursers base:destriers; base:smithy")]
    [InlineData("base:warriors-hall base:stables base:coursers base:smithy", "")]
    [InlineData("base:warriors-hall base:barracks base:light-armoury base:heavy-armoury base:smithy base:weaponsmiths", "")]
    public void A_building_can_ask_for_steps_of_any_branch(string standing, string expected) => Assert.Equal(
        expected,
        string.Join("; ", WithAcademy.LacksOf(WithAcademy.Buildings["test:academy"], Ids(standing)).Select(options => string.Join(' ', options.Select(building => building.Id)))));

    [Theory]
    [InlineData("test:academy", "base:warriors-hall base:stables", "base:smithy base:coursers test:academy")]
    [InlineData("test:academy", "base:warriors-hall base:barracks", "base:smithy base:light-armoury test:academy")]
    [InlineData("test:academy", "base:warriors-hall base:barracks base:light-armoury", "base:smithy test:academy")]
    [InlineData("test:workshop", "base:warriors-hall", "base:guardhouse test:workshop")]
    [InlineData("test:workshop", "base:warriors-hall base:smithy", "test:workshop")]
    public void Where_one_of_several_is_enough_it_is_the_one_that_takes_the_least(string building, string standing, string expected) => Assert.Equal(expected, Way(WithAcademy, building, standing));

    /// <summary>Whatever stands, nothing on the way waits for something that comes later.</summary>
    [Fact]
    public void Every_building_can_be_built_in_the_order_of_its_way()
    {
        Assert.All(WithAcademy.Buildings.Values, building =>
        {
            List<string> standing = [];
            foreach (BuildingDef step in WithAcademy.NeededFor(building, []))
            {
                Assert.Empty(WithAcademy.LacksOf(step, standing));
                standing.Add(step.Id);
            }

            Assert.Equal(building.Id, standing[^1]);
            Assert.Empty(WithAcademy.NeededFor(building, standing));
        });
    }

    /// <summary>Where a branch divides, each side adds its own steps to what both have in common.</summary>
    [Fact]
    public void Steps_are_the_buildings_of_a_branch_that_stand()
    {
        string[] standing = ["base:mages-tower", "base:library", "base:larger-library", "base:barracks"];
        Assert.Equal((3, 1, 0), (WithoutHalls.StepsOf(Tower, standing), WithoutHalls.StepsOf("base:barracks", standing), WithoutHalls.StepsOf(Smithy, standing)));
        Assert.Equal((1, 2), (Content.StepsOf(Tower, standing), Content.StepsOf("base:library", standing)));

        BuildingDef school = new("test:school", "School", "base:garrison", 1, 50, 2, Asks: [new AskDef([Tower], Steps: 3)]);
        Assert.Equal(["base:healers", "base:larger-library", "base:summoning-circle"], Assert.Single(WithoutHalls.And(school).LacksOf(school, ["base:mages-tower", "base:library"])).Select(building => building.Id).Order(StringComparer.Ordinal));
        school = school with { Asks = [new AskDef([Tower], Steps: 6)] };
        Assert.Equal(6 + 1, WithoutHalls.And(school).NeededFor(school, []).Count);
    }

    [Fact]
    public void Both_guilds_can_learn_from_each_other_at_the_same_building()
    {
        BuildingDef academy = WithAcademy.Buildings["test:academy"];
        Assert.Equal([(academy, new PathDef(Warriors, Mages))], WithAcademy.PathsFor(Warriors));
        Assert.Equal([(academy, new PathDef(Mages, Warriors))], WithAcademy.PathsFor(Mages));
        Assert.Empty(WithAcademy.PathsFor("base:thieves-guild"));
        Assert.Empty(Content.PathsFor(Warriors));
    }

    /// <summary>The first building of a guild brings its hero, and with a main building nothing else can be the first.</summary>
    [Fact]
    public void Only_what_needs_nothing_of_its_district_can_begin_it()
    {
        Assert.Equal(Hall, Beginning(Content, ""));
        Assert.Equal(string.Empty, Beginning(Content, Hall));
        Assert.Equal("base:barracks base:drill-ground base:stables", Beginning(WithoutHalls, ""));
        Assert.Equal(string.Empty, Beginning(WithoutHalls, "base:drill-ground"));
        Assert.Equal([Hall, Tower], [Content.FirstOf(Warriors)!.Id, Content.FirstOf(Mages)!.Id]);
        Assert.Equal(["base:barracks", Tower], [WithoutHalls.FirstOf(Warriors)!.Id, WithoutHalls.FirstOf(Mages)!.Id]);

        static string Beginning(GameContent content, string standing) => string.Join(' ', content.Buildings.Values
            .Where(building => building.District == Warriors && content.BeginsDistrict(building, Ids(standing))).Select(building => building.Id).Order(StringComparer.Ordinal));
    }

    /// <summary>What a building needs is remembered for every town that somebody has asked about, so no answer may depend on the questions before.</summary>
    [Fact]
    public void What_a_building_needs_is_the_same_whoever_has_asked_before()
    {
        string[] all = [.. Content.Buildings.Keys.Order(StringComparer.Ordinal)];
        for (ulong seed = 0; seed < 30; seed++)
        {
            Rng rng = new(seed);
            string[] standing = [.. all.Where(_ => rng.Next(4) == 0)];
            string[] otherOrder = [.. standing.Reverse()];
            GameContent unasked = Content with { };
            foreach (BuildingDef building in Enumerable.Range(0, 12).Select(_ => Content.Buildings[all[rng.Next(all.Length)]]))
            {
                IReadOnlyList<BuildingDef> needed = Content.NeededFor(building, standing);
                Assert.Equal((unasked with { }).NeededFor(building, standing), needed);
                Assert.Same(needed, Content.NeededFor(building, otherOrder));
            }
        }

        // A building that is not part of the set is never mistaken for the one with the same name.
        BuildingDef changed = Content.Buildings["base:warriors-hall-2"] with { After = null, Asks = null };
        Assert.Same(Content.Buildings[changed.Id], Content.NeededFor(Content.Buildings[changed.Id], [])[^1]);
        Assert.Same(changed, Content.NeededFor(changed, [])[^1]);
    }

    private static string Way(GameContent content, string building, string standing) => string.Join(' ', content.NeededFor(content.Buildings[building], Ids(standing)).Select(step => step.Id));

    private static string[] Ids(string list) => list.Split(' ', StringSplitOptions.RemoveEmptyEntries);
}
