using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Who supplies an army, which everything that depends on it asks in one place.</summary>
public class SupplyTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    /// <summary>Only places where people live count, and only their owner's armies. Nobody is cut off from their realm yet, not even far away.</summary>
    [Theory]
    [InlineData("base:town", 0, Supply.AtPlace)]
    [InlineData("base:village", 0, Supply.AtPlace)]
    [InlineData("base:temple", 0, Supply.AtPlace)]
    [InlineData("base:town", 1, Supply.InLands)]
    [InlineData("base:town", Player.Nobody, Supply.InLands)]
    [InlineData("base:bandit-camp", 0, Supply.InLands)]
    public void An_army_is_supplied_by_the_place_where_it_stands_or_by_the_realm(string place, int owner, Supply supply)
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(new MapSite("there", place, "There", 40, 40, 0, [])));
        Army army = campaign.State.Armies[0];
        Site site = campaign.State.Sites[0];
        site.Owner = owner;
        Assert.Equal(Supply.InLands, campaign.SupplyOf(army));
        Goods outside = campaign.NeedsOf(0);
        army.Position = site.Position;
        Assert.Equal(supply, campaign.SupplyOf(army));
        Assert.Equal(supply == Supply.AtPlace, campaign.NeedsOf(0) != outside);
    }

    /// <summary>Bands of the wilds serve nobody: no ruler has a faith that they could mind, and nobody is their lord.</summary>
    [Fact]
    public void Whoever_serves_nobody_needs_what_their_kind_needs()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map());
        Squad squad = Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-cavalry", level: 2, faith: Content.Factions["base:chaos"].Faith);
        Army band = new() { Id = campaign.State.TakeId(), Owner = Player.Nobody, Position = new GridPoint(40, 40), Squads = [squad] };
        campaign.State.Armies.Add(band);
        Assert.Equal(Content.Units[squad.Unit].Needs, campaign.NeedsOf(Player.Nobody, squad));
        Assert.Null(campaign.ArmyOfLord(Player.Nobody));
        Assert.Equal(Supply.InLands, campaign.SupplyOf(band));
    }
}
