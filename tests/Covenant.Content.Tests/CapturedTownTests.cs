using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Towns whose ruler is not of their own people. The rules are in docs/design/settlements.md.</summary>
public class CapturedTownTests
{
    private const string Knights = "base:heavy-cavalry";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    /// <summary>All examples of the design. It does not matter who of both rules the other.</summary>
    [Theory]
    [InlineData("life", "life-earth", Attitude.Loyal)]
    [InlineData("life", "life-order", Attitude.Loyal)]
    [InlineData("life", "life-death", Attitude.Wary)]
    [InlineData("life", "order-earth", Attitude.Distant)]
    [InlineData("life", "chaos-fire", Attitude.Distant)]
    [InlineData("life", "death-earth", Attitude.Hostile)]
    [InlineData("life", "death-chaos", Attitude.Hostile)]
    [InlineData("life", "death", Attitude.Hostile)]
    [InlineData("life-fire", "life-earth", Attitude.Loyal)]
    [InlineData("life-fire", "death-fire", Attitude.Wary)]
    [InlineData("life-fire", "life-water", Attitude.Wary)]
    [InlineData("life-fire", "death-water", Attitude.Hostile)]
    public void The_elements_of_both_faiths_decide_what_a_town_makes_of_its_ruler(string ruler, string people, Attitude attitude)
    {
        Assert.Equal(attitude, Content.AttitudeOf($"base:{people}", $"base:{ruler}"));
        Assert.Equal(attitude, Content.AttitudeOf($"base:{ruler}", $"base:{people}"));
    }

    /// <summary>Even Life and Death together, although they oppose each other.</summary>
    [Fact]
    public void Every_faith_is_at_home_with_itself() =>
        Assert.All(Content.Faiths.Keys, faith => Assert.Equal(Attitude.Loyal, Content.AttitudeOf(faith, faith)));

    [Theory]
    [InlineData("order-fire", 0)]
    [InlineData("order-chaos", 2500)]
    [InlineData("earth-fire", 5000)]
    public void Recruits_of_another_faith_can_ask_for_more_at_once_and_every_turn(string faith, int surcharge)
    {
        Campaign campaign = OrderRules(faith);
        (Site town, Player player) = (campaign.State.Sites[0], campaign.State.Players[0]);
        UnitDef knights = Content.Units[Knights];
        Goods usual = campaign.NeedsOf(0);
        int gold = player.Gold;
        int price = knights.Price + FixedMath.ApplyBasisPoints(knights.Price, surcharge);
        Assert.Equal(price, campaign.PriceAt(town, knights));

        int foreseen = campaign.NetIncomeOf(town, knights);
        Assert.True(campaign.Execute(new RecruitSquad(town.Id, Knights)).IsDone);
        Assert.Equal((gold - price, foreseen), (player.Gold, campaign.NetIncomeOf(0)));

        // Away from a place of their own they need the full amount.
        campaign.Execute(new MoveArmy(campaign.State.Armies.Single(army => army.Position == town.Position).Id, new GridPoint(24, 24)));
        Goods more = campaign.NeedsOf(0) - usual - knights.Needs;
        Assert.Equal(knights.Needs.Each(amount => FixedMath.ApplyBasisPoints(amount, surcharge)), more);
        Assert.Equal(surcharge > 0, more != default);

        // They keep asking for it, wherever they go.
        town.Owner = Player.Nobody;
        Assert.Equal(usual + knights.Needs + more, campaign.NeedsOf(0));
    }

    /// <summary>Everything else that the town has to offer is there for its ruler. Its guards come from the other towns of the ruler.</summary>
    [Fact]
    public void Nobody_joins_in_a_hostile_town_but_it_still_pays_and_builds()
    {
        Campaign campaign = OrderRules("chaos-fire");
        (Site town, Site home) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        Assert.Empty(campaign.RecruitsAt(town));
        Assert.Equal("refusal.hostile", campaign.Execute(new RecruitSquad(town.Id, "base:archer")).Refusal);

        // It is the same kind of place as the one that belongs to Order anyway.
        PlaceDef place = campaign.PlaceOf(town);
        Assert.Equal((2 * place.Income, place.Yields + place.Yields), (campaign.IncomeOf(0), campaign.YieldsOf(0)));
        Assert.True(campaign.Execute(new ConstructBuilding(town.Id, campaign.OffersAt(town)[0].Id)).IsDone);

        // Its own followers do not guard it, and those of the other town fill the room there first.
        CampaignTests.PlayRound(campaign);
        Assert.Empty(town.Guards);
        Assert.Equal((place.Followers, 0, campaign.RoomAt(home)), (town.Followers, home.Followers, home.Guards.Count));

        home.Followers = 10;
        CampaignTests.PlayRound(campaign);
        CampaignTests.PlayRound(campaign);
        Assert.Equal((campaign.RoomAt(town), 10 - campaign.RoomAt(town)), (town.Guards.Count, home.Followers));
        Assert.All(town.Guards, guard => Assert.Contains(Content.Units[guard.Unit], campaign.GuardsFrom(home)));
    }

    /// <summary>Those of the ruler only come in towns of their own, however many of them there are.</summary>
    [Fact]
    public void A_captured_town_still_has_the_troops_of_its_own_people()
    {
        FactionDef elves = Content.Factions["base:order"] with { Id = "test:elves", Faith = "base:order-chaos", Races = ["base:elf", "base:elf", "base:elf"] };
        Campaign campaign = OrderRules(elves);
        Site town = campaign.State.Sites[0];
        Assert.Contains(campaign.RecruitableTroops(town), unit => unit.Id == "base:elf-archer");
        Assert.DoesNotContain(campaign.RecruitableTroops(town), unit => unit.Race == "base:human");
        Assert.Equal("refusal.not-for-hire", campaign.Execute(new RecruitSquad(town.Id, "base:archer")).Refusal);
        Assert.True(campaign.Execute(new RecruitSquad(town.Id, "base:elf-archer")).IsDone);
        Assert.Equal("base:order-chaos", campaign.State.Armies.SelectMany(army => army.Squads).Single(squad => squad.Unit == "base:elf-archer").Faith);
    }

    /// <summary>Whoever trains a guard decides about their faith, and the player can read it before the follower goes.</summary>
    [Fact]
    public void Guards_have_the_faith_of_the_town_that_trains_them()
    {
        Campaign campaign = OrderRules("order-fire");
        (Site town, Site home) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        Site village = new() { Id = "village", Place = "base:village", Name = "Village", Position = new GridPoint(16, 28), Owner = 0, Guards = [], Followers = 0 };
        campaign.State.Sites.Add(village);
        foreach ((Site from, Site to, string faith) in (ValueTuple<Site, Site, string>[])[
            (town, village, "base:order-fire"), (home, village, "base:order"), (home, town, "base:order-fire"), (town, home, "base:order")])
        {
            Assert.All(campaign.GuardsOffered(from, to), unit => Assert.Equal(faith, campaign.FaithOfGuard(from, to, unit)));
            Assert.NotEmpty(campaign.GuardsOffered(from, to));
        }

        (town.Followers, home.Followers) = (5, 0);
        UnitDef guard = campaign.GuardsOffered(town, village)[0];
        Assert.True(campaign.Execute(new SendFollowers(town.Id, village.Id, 1, guard.Id)).IsDone);
        for (int turn = 0; turn < 20 && village.Guards.Count == 0; turn++)
        {
            CampaignTests.PlayRound(campaign);
        }

        Assert.Equal((guard.Id, "base:order-fire"), (village.Guards[0].Unit, village.Guards[0].Faith));
    }

    /// <summary>Creatures come for the faith and the culture of the town, and in all other towns for those of the ruler.</summary>
    [Fact]
    public void A_captured_town_calls_the_creatures_of_its_own_people()
    {
        Campaign campaign = OrderRules("order-air");
        (Site town, Site home) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        town.Buildings.AddRange(["base:mages-tower", "base:summoning-circle", "base:larger-circle"]);
        home.Buildings.AddRange(town.Buildings.Except(home.Buildings));
        Assert.Equal(["base:wolf", "base:valkyrie"], CreaturesAt(town));
        Assert.Equal(["base:lion", "base:marble-guardian"], CreaturesAt(home));

        IEnumerable<string> CreaturesAt(Site site) => campaign.RecruitableTroops(site).Where(unit => !unit.TakesFollower).Select(unit => unit.Id);
    }

    /// <summary>What a building unlocks, for the player to read before they pay for it: troops of the town, or none that ever joins there.</summary>
    [Fact]
    public void A_building_unlocks_the_troops_of_whoever_joins_in_its_town()
    {
        FactionDef elves = Content.Factions["base:order"] with { Id = "test:elves", Faith = "base:order-chaos", Races = ["base:elf", "base:elf", "base:elf"] };
        Campaign campaign = OrderRules(elves);
        Site town = campaign.State.Sites[0];
        Assert.False(campaign.IsForVillages(town));
        Assert.Equal(["base:elf-light-infantry"], Unlocked(campaign, town, "base:barracks"));

        // The first building of a guild brings its hero as well, and one that needs another is never the first.
        Assert.Equal(["base:mage"], Unlocked(campaign, town, "base:mages-tower"));
        Assert.Equal(["base:warrior"], Unlocked(campaign, town, GuildContent.Hall));
        Assert.Equal(["base:elf-archer"], Unlocked(campaign, town, "base:range"));
        Assert.Equal(["base:elf-armoured-archer"], Unlocked(campaign, town, "base:archers-armoury"));
    }

    /// <summary>
    /// Where nobody joins, whatever race lives there, a building still unlocks troops for the villages of the ruler, who are
    /// of their own people. Another town that has it already did so before.
    /// </summary>
    [Fact]
    public void In_a_hostile_town_a_building_unlocks_troops_for_the_villages_of_its_ruler()
    {
        Campaign campaign = OrderRules(Of("chaos-fire") with { Races = ["base:dwarf", "base:dwarf", "base:dwarf"] });
        (Site town, Site home) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        Site village = new() { Id = "village", Place = "base:village", Name = "Village", Position = new GridPoint(16, 28), Owner = 0, Guards = [], Followers = 5 };
        campaign.State.Sites.Add(village);
        Assert.True(campaign.IsForVillages(town));
        Assert.False(campaign.IsForVillages(home) || campaign.IsForVillages(village));

        // Troops of their own race, although nobody of it lives here.
        Assert.Equal(["base:archer"], Unlocked(campaign, town, "base:range"));
        Assert.True(campaign.StandsElsewhere(town, Content.Buildings["base:range"]));

        BuildingDef tower = Content.Buildings["base:mages-tower"];
        string[] before = [.. campaign.RecruitableTroops(village).Select(unit => unit.Id)];
        Assert.Equal(["base:mage"], Unlocked(campaign, town, tower.Id));
        Assert.False(campaign.StandsElsewhere(town, tower) || campaign.StandsElsewhere(home, tower));
        CampaignTests.Raise(campaign, town, tower.Id);
        Assert.Equal(["base:mage"], campaign.RecruitableTroops(village).Select(unit => unit.Id).Except(before));
        Assert.Empty(campaign.RecruitableTroops(town));

        // One in the other town would bring nothing more to the villages, but the hero to its own people.
        Assert.True(campaign.StandsElsewhere(home, tower) && !campaign.StandsElsewhere(town, tower));
        Assert.Equal(["base:mage"], Unlocked(campaign, home, tower.Id));
    }

    /// <summary>The hero of a guild is there for the villages as soon as any town has the guild, so another one does not bring them again.</summary>
    [Fact]
    public void A_hostile_town_brings_no_hero_that_is_there_already()
    {
        Campaign campaign = OrderRules("chaos-fire");
        (Site town, Site home) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        home.Buildings.Add("base:mages-tower");
        Assert.Empty(Unlocked(campaign, town, "base:mages-tower"));
    }

    private static IEnumerable<string> Unlocked(Campaign campaign, Site town, string building) => campaign.UnlockedBy(town, Content.Buildings[building]).Select(unit => unit.Id);

    [Fact]
    public void A_town_belongs_to_the_people_of_the_closest_start()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord")], distance: 24) with
        {
            // East of Chaos it is closer to Order, because the world is round.
            Sites = [Town("west", 8), Town("east", 22), Town("beyond", 42)],
        };
        Campaign campaign = CampaignTests.Start(map);
        Assert.Equal(["Order", "Chaos", "Order"], campaign.State.Sites.Select(site => site.People!.Name));
        static MapSite Town(string id, int x) => new(id, "base:town", "Town", x, 10, 0, []);
    }

    /// <summary>If the closest town asks for more, the computer recruits in another one.</summary>
    [Theory]
    [InlineData("order-chaos", "home")]
    [InlineData("chaos-fire", "home")]
    [InlineData("order-fire", "town")]
    public void The_computer_recruits_where_it_costs_the_least(string faith, string expected)
    {
        GameContent eager = Content with { Rules = Content.Rules with { Opponent = Content.Rules.Opponent with { BuildingOdds = 0, Payback = 0 } } };
        Campaign campaign = OrderRules(Of(faith), eager);
        Assert.Equal(expected, CampaignAi.PlayTurn(campaign).OfType<SquadRecruited>().First().Site);
    }

    private static FactionDef Of(string faith) => Content.Factions["base:chaos"] with { Id = "test:others", Name = "Others", Faith = $"base:{faith}" };

    private static Campaign OrderRules(string faith) => OrderRules(Of(faith));

    /// <summary>Order has plenty of gold, a town of other people right beside its army, and one of its own farther away. Both have stables for knights.</summary>
    private static Campaign OrderRules(FactionDef others, GameContent? content = null)
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord")], distance: 24);
        Campaign campaign = (map with
        {
            Starts = [map.Starts[0], map.Starts[1] with { Faction = others }],
            Sites = [new MapSite("town", "base:town", "Town", 28, 16, 0, []), new MapSite("home", "base:town", "Home", 4, 16, 0, [])],
        }).StartCampaign(content ?? Content, seed: 1, humanStart: null);
        foreach (Site site in campaign.State.Sites)
        {
            site.Owner = 0;
            site.Buildings.AddRange(["base:stables", "base:destriers"]);
        }

        campaign.State.Armies[0].Position = new GridPoint(28, 20);
        campaign.State.Players[0].Gold = 10_000;
        return campaign;
    }
}
