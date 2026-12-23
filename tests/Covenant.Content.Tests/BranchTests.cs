using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>Which buildings belong together, and what has to stand before each of them.</summary>
public class BranchTests
{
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
    public void Every_building_belongs_to_the_branch_that_it_always_had() =>
        Assert.Equal(
            Branches.SelectMany(branch => branch.Value.Split(' '), (branch, building) => $"base:{building} of base:{branch.Key}").Order(StringComparer.Ordinal),
            Content.Buildings.Values.Select(building => $"{building.Id} of {Content.WayTo(building)[0].Id}").Order(StringComparer.Ordinal));
}
