using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>What a player can do with a place that they have just conquered, see "Castles" in docs/design/world.md.</summary>
public class SpoilsTests
{
    private const string Castle = "castle";
    private const string Mine = "mine";
    private const string Village = "village";
    private const string Temple = "temple";

    private static readonly GameContent Content = TestContent.WithoutSkills;
    private static readonly RaidRules Rules = Content.Rules.Raids!;

    private static readonly MapFile Land = CampaignTests.Map(
        Site("capital", "base:capital", 4, 4), Site("other", "base:capital", 28, 28), Site(Castle, "base:castle", 20, 4), Site(Mine, "base:mine", 10, 4), Site(Village, "base:village", 4, 12), Site(Temple, "base:temple", 12, 12));

    [Fact]
    public void Whoever_pillages_a_mine_gets_what_it_makes_in_some_turns_and_nothing_afterwards()
    {
        Campaign campaign = Start();
        Site mine = Take(campaign, Mine);
        RawGoods raw = campaign.RawGoodsOf(mine, 0);
        int gold = campaign.State.Players[0].Gold;
        int spoils = campaign.SpoilsAt(mine);
        Assert.Equal(Rules.TakenTurns * (raw.Income + raw.Sold + raw.Yields.Food + raw.Yields.Drink + raw.Yields.Armaments + raw.Yields.Crystal), spoils);
        Assert.True(spoils > 0);
        PlaceSacked sacked = campaign.Execute(new SackPlace(Mine, IsRazed: false)).Events.OfType<PlaceSacked>().Single();
        Assert.Equal(new PlaceSacked(Mine, 0, spoils, false, Rules.PillagedTurns), sacked);
        Assert.Equal((0, gold + spoils), (mine.Owner, campaign.State.Players[0].Gold));
        Assert.Equal((0, 0), (campaign.IncomeOf(mine), campaign.SpoilsAt(mine)));
        Assert.Equal("refusal.sack", campaign.Execute(new SackPlace(Mine, IsRazed: true)).Refusal);
    }

    /// <summary>So nobody gets more out of a place than its last owner would have lost anyway by keeping it.</summary>
    [Fact]
    public void Pillaging_costs_more_than_it_brings_whoever_can_hold_the_place() => Assert.True(Rules.PillagedTurns > Rules.TakenTurns);

    [Fact]
    public void Nobody_can_do_it_later_or_with_what_they_already_had()
    {
        Campaign campaign = Start();
        Take(campaign, Mine);
        Assert.Equal("refusal.sack", campaign.Execute(new SackPlace("capital", IsRazed: false)).Refusal);
        CampaignTests.PlayRound(campaign);
        Assert.Equal("refusal.sack", campaign.Execute(new SackPlace(Mine, IsRazed: false)).Refusal);
    }

    [Fact]
    public void Nobody_touches_a_temple()
    {
        Campaign campaign = Start();
        Take(campaign, Temple);
        Assert.Equal("refusal.sack", campaign.Execute(new SackPlace(Temple, IsRazed: true)).Refusal);
    }

    [Fact]
    public void Everybody_flees_from_a_village_that_is_razed_and_nobody_defends_it_for_long()
    {
        Campaign campaign = Start();
        Site village = Find(campaign, Village);
        (village.Owner, village.Followers) = (1, 40);
        Take(campaign, Village);
        int stayed = village.Followers;
        PlaceSacked sacked = campaign.Execute(new SackPlace(Village, IsRazed: true)).Events.OfType<PlaceSacked>().Single();
        Assert.Equal((true, Rules.RazedTurns), (sacked.IsRazed, sacked.Turns));
        Assert.True(village.Followers < stayed);
        Assert.True(village.HomeBack >= campaign.State.Turn + Rules.RazedTurns);
        Assert.Equal(0, campaign.RecruitsLeftAt(village));
    }

    [Fact]
    public void A_castle_brings_its_plunder_and_nobody_rides_for_it_before_it_is_repaired()
    {
        Campaign campaign = Start();
        Site castle = Take(campaign, Castle);
        Assert.Equal(campaign.PlaceOf(castle).Plunder, campaign.SpoilsAt(castle));
        Assert.True(campaign.Execute(new SackPlace(Castle, IsRazed: false)).IsDone);
        for (int turn = 1; turn < Rules.PillagedTurns; turn++)
        {
            CampaignTests.PlayRound(campaign);
            Assert.Empty(castle.Defenders());
        }

        CampaignTests.PlayRound(campaign);
        CampaignTests.PlayRound(campaign);
        Assert.NotEmpty(castle.Riders);
        Assert.NotEmpty(castle.Home);
    }

    private static Campaign Start()
    {
        Campaign campaign = Land.StartCampaign(Content, 1, humanStart: null);
        campaign.State.Sites.Where(site => site.Owner == Player.Nobody).ToList().ForEach(site => site.Guards.Clear());
        return campaign;
    }

    /// <summary>The first army enters a place that somebody else holds and nobody defends.</summary>
    private static Site Take(Campaign campaign, string id)
    {
        Site site = Find(campaign, id);
        site.Home.Clear();
        site.HomeFor = 1;
        if (site.Owner == Player.Nobody)
        {
            site.Owner = 1;
        }

        Army army = campaign.State.Armies.First(army => army.Owner == 0);
        army.Position = campaign.Map.Grid.Offset(site.Position, new GridPoint(1, 0));

        // Everybody looks around after every command, so the player knows who holds the place now.
        Assert.True(campaign.Execute(new ArrangeArmy(army.Id, army.Squads[0].Id, Place: 0)).IsDone);
        Assert.True(campaign.Execute(new MoveArmy(army.Id, site.Position)).IsDone);
        Assert.Equal(0, site.Owner);
        return site;
    }

    private static MapSite Site(string id, string place, int x, int y) => new(id, place, id, x, y, 0, []);

    private static Site Find(Campaign campaign, string id) => campaign.State.Sites.Single(site => site.Id == id);
}
