using Covenant.Core.Definitions;
using static Covenant.Content.Tests.GuildContent;

namespace Covenant.Content.Tests;

/// <summary>Which buildings belong together, and what has to stand before each of them.</summary>
public sealed class BuildingBranchTests
{
    private const string Smithy = "base:smithy";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    /// <summary>
    /// Every building of the open set by the branch to which it belongs, without the "base:" of their ids. The computer decides for one
    /// of them for a whole game, so whatever changes about guilds, nothing may move to another branch without anybody noticing.
    /// </summary>
    private static readonly Dictionary<string, string> Branches = new()
    {
        ["barracks"] = "barracks light-armoury heavy-armoury",
        ["stables"] = "stables coursers destriers",
        ["drill-ground"] = "drill-ground weapon-masters",
        ["range"] = "range archers-armoury rangers-lodge",
        ["practice-yard"] = "practice-yard master-archers",
        ["mages-tower"] = "mages-tower library larger-library great-library summoning-circle larger-circle great-circle tamers master-tamers",
        ["counting-house"] = "counting-house vaults mint",
        ["market"] = "market bakers granary",
        ["brewery"] = "brewery cellars great-brewery",
        ["smithy"] = "smithy weaponsmiths armourers",
        ["town-temple"] = "town-temple shrines magic-workshops",
        ["guardhouse"] = "guardhouse guards-quarters larger-quarters",
    };

    [Fact]
    public void Every_building_belongs_to_the_branch_that_it_always_had()
    {
        string[] expected = [.. Branches.SelectMany(branch => branch.Value.Split(' '), (branch, building) => $"base:{building} of base:{branch.Key}").Order(StringComparer.Ordinal)];
        Assert.Equal(expected, BranchesOf(Content));

        // A hall in every town is no decision for a branch, and whoever needs the tower instead of extending it begins there as before.
        Assert.Equal([.. expected, $"{Lodge} of {Lodge}", $"{Hall} of {Hall}"], BranchesOf(WithHalls));

        static string[] BranchesOf(GameContent content) =>
            [.. content.Buildings.Values.Select(building => $"{building.Id} of {content.BranchOf(building).Id}").Order(StringComparer.Ordinal)];
    }

    /// <summary>The pictures of buildings do not change because their guild begins with a main building.</summary>
    [Fact]
    public void Main_buildings_change_nothing_about_what_others_are_for() =>
        Assert.All(Content.Buildings.Values, building => Assert.Equal(Content.UseOf(building), WithHalls.UseOf(WithHalls.Buildings[building.Id])));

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
        Assert.Equal(expected, Way(WithHalls, building, standing));
    }

    /// <summary>With a main building, everything that begins a branch waits for it, also what a pack adds without a word about it.</summary>
    [Theory]
    [InlineData("base:stables", "", "test:warriors-hall base:stables")]
    [InlineData("base:destriers", "", "test:warriors-hall base:stables base:destriers")]
    [InlineData("base:destriers", "test:warriors-hall base:barracks base:stables", "base:destriers")]
    [InlineData("test:shed", "", "test:warriors-hall test:shed")]
    [InlineData("test:warriors-hall", "", "test:warriors-hall")]
    public void The_main_building_comes_first(string building, string standing, string expected) => Assert.Equal(expected, Way(WithAcademy, building, standing));

    /// <summary>Two steps of one of two branches, and a smithy.</summary>
    [Theory]
    [InlineData("", "test:warriors-hall; base:light-armoury base:heavy-armoury base:coursers base:destriers; base:smithy")]
    [InlineData("test:warriors-hall base:barracks base:light-armoury", "base:smithy")]
    [InlineData("test:warriors-hall base:barracks base:smithy", "base:light-armoury base:heavy-armoury base:coursers base:destriers")]
    [InlineData("test:warriors-hall base:barracks base:stables", "base:light-armoury base:heavy-armoury base:coursers base:destriers; base:smithy")]
    [InlineData("test:warriors-hall base:stables base:coursers base:smithy", "")]
    [InlineData("test:warriors-hall base:barracks base:light-armoury base:heavy-armoury base:smithy base:weaponsmiths", "")]
    public void A_building_can_ask_for_steps_of_any_branch(string standing, string expected) => Assert.Equal(
        expected,
        string.Join("; ", WithAcademy.LacksOf(WithAcademy.Buildings["test:academy"], Ids(standing)).Select(options => string.Join(' ', options.Select(building => building.Id)))));

    [Theory]
    [InlineData("test:academy", "test:warriors-hall base:stables", "base:smithy base:coursers test:academy")]
    [InlineData("test:academy", "test:warriors-hall base:barracks", "base:smithy base:light-armoury test:academy")]
    [InlineData("test:academy", "test:warriors-hall base:barracks base:light-armoury", "base:smithy test:academy")]
    [InlineData("test:workshop", "test:warriors-hall", "base:guardhouse test:workshop")]
    [InlineData("test:workshop", "test:warriors-hall base:smithy", "test:workshop")]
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
        Assert.Equal((3, 1, 0), (Content.StepsOf(Tower, standing), Content.StepsOf("base:barracks", standing), Content.StepsOf(Smithy, standing)));
        Assert.Equal((1, 2), (WithHalls.StepsOf(Tower, standing), WithHalls.StepsOf("base:library", standing)));

        BuildingDef school = new("test:school", "School", "base:garrison", 1, 50, 2, Asks: [new AskDef([Tower], Steps: 3)]);
        Assert.Equal(["base:larger-library", "base:summoning-circle"], Assert.Single(Content.And(school).LacksOf(school, ["base:mages-tower", "base:library"])).Select(building => building.Id).Order(StringComparer.Ordinal));
        school = school with { Asks = [new AskDef([Tower], Steps: 6)] };
        Assert.Equal(6 + 1, Content.And(school).NeededFor(school, []).Count);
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
        Assert.Equal("base:barracks base:drill-ground base:stables", Beginning(Content, ""));
        Assert.Equal(string.Empty, Beginning(Content, "base:drill-ground"));
        Assert.Equal(Hall, Beginning(WithHalls, ""));
        Assert.Equal(string.Empty, Beginning(WithHalls, Hall));
        Assert.Equal(["base:barracks", Tower], [Content.FirstOf(Warriors)!.Id, Content.FirstOf(Mages)!.Id]);
        Assert.Equal([Hall, Tower], [WithHalls.FirstOf(Warriors)!.Id, WithHalls.FirstOf(Mages)!.Id]);

        static string Beginning(GameContent content, string standing) => string.Join(' ', content.Buildings.Values
            .Where(building => building.District == Warriors && content.BeginsDistrict(building, Ids(standing))).Select(building => building.Id).Order(StringComparer.Ordinal));
    }

    private static string Way(GameContent content, string building, string standing) => string.Join(' ', content.NeededFor(content.Buildings[building], Ids(standing)).Select(step => step.Id));

    private static string[] Ids(string list) => list.Split(' ', StringSplitOptions.RemoveEmptyEntries);
}
