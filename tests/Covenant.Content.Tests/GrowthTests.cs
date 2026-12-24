using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content.Tests;

/// <summary>Villages where followers work, and villages that become towns. The rules are in docs/design/settlements.md, "Villages, towns and cities".</summary>
public sealed class GrowthTests : IDisposable
{
    private const string House = "base:counting-house";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly PlaceDef Village = Content.Places["base:village"];

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-growth-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Every_village_has_room_for_small_industries_and_can_become_a_town()
    {
        foreach (PlaceDef place in Content.Places.Values.Where(place => place.Kind == PlaceKind.Village))
        {
            Assert.Equal((1, 10, false), (place.Ceiling, place.Workplaces, place.HasGuilds));
            GrowthDef growth = Assert.IsType<GrowthDef>(place.Grows);
            Assert.Equal((100, 1000, 12), (growth.Followers, growth.Price, growth.Turns));
            Assert.True(Content.Places[growth.Into] is { Kind: PlaceKind.Town, HasGuilds: true, Workplaces: 25 });
        }
    }

    /// <summary>The first building of every industry, and nothing else: no guilds, no quarters for guards, nothing of a higher tier.</summary>
    [Fact]
    public void A_village_can_only_build_what_gives_work()
    {
        (Campaign campaign, Site village, _) = WithVillage(followers: 5);
        string[] offers = [.. campaign.OffersAt(village).Select(building => building.Id)];
        Assert.Equal(Content.Buildings.Values.Where(building => building.Pays && building.Tier == 1).Select(building => building.Id).Order(StringComparer.Ordinal), offers.Order(StringComparer.Ordinal));
        Assert.Contains(House, offers);
        foreach (string building in (string[])["base:barracks", "base:mages-tower", "base:guardhouse", "base:vaults"])
        {
            Assert.Equal("refusal.no-room-to-build", campaign.Execute(new ConstructBuilding(village.Id, building)).Refusal);
        }

        // It still recruits whom the guilds of the realm train, and raises no guards of its own.
        string[] before = [.. campaign.RecruitableTroops(village).Select(unit => unit.Id)];
        int perTurn = campaign.NetIncomeOf(0);
        CampaignTests.Raise(campaign, village, House);
        Assert.Equal(before, campaign.RecruitableTroops(village).Select(unit => unit.Id));
        Assert.Empty(campaign.GuardsFrom(village));
        Assert.Equal(perTurn + 10, campaign.NetIncomeOf(0));
    }

    /// <summary>Ten find work in an industry of a village. Two more stay as in every village, and the others leave for the town.</summary>
    [Theory]
    [InlineData(false, 5, 2)]
    [InlineData(true, 5, 5)]
    [InlineData(true, 11, 11)]
    [InlineData(true, 20, 12)]
    public void Whoever_works_in_a_village_stays_there(bool hasWork, int followers, int stay)
    {
        (Campaign campaign, Site village, Site capital) = WithVillage(followers);
        if (hasWork)
        {
            village.Buildings.Add(House);
        }

        campaign.State.Players[0].FameLeftOver = -campaign.FameOf(0);
        CampaignTests.PlayRound(campaign);

        int workers = Math.Min(hasWork ? 10 : 0, followers);
        Assert.Equal(stay, village.Followers);
        Assert.Equal(workers, campaign.WorkAt(village).Sum(industry => industry.Workers));
        Assert.Equal(followers - village.Followers, campaign.ArrivingAt(capital));
    }

    [Fact]
    public void Nobody_leaves_a_village_that_is_to_grow()
    {
        (Campaign campaign, Site village, Site capital) = WithVillage(followers: 30);
        Assert.True(campaign.Execute(new KeepFollowers(village.Id, true)).IsDone);
        CampaignTests.PlayRound(campaign);
        Assert.InRange(village.Followers, 30, 40);
        Assert.Equal(0, campaign.ArrivingAt(capital));

        Assert.True(campaign.Execute(new KeepFollowers(village.Id, false)).IsDone);
        CampaignTests.PlayRound(campaign);
        Assert.Equal(Content.Rules.Followers.VillageKeeps, village.Followers);

        // Towns send nobody away by themselves, and nobody decides anything for others.
        Assert.Equal("refusal.nobody-leaves", campaign.Execute(new KeepFollowers(capital.Id, true)).Refusal);
        village.Owner = 1;
        Assert.Equal("refusal.not-your-place", campaign.Execute(new KeepFollowers(village.Id, true)).Refusal);
    }

    /// <summary>A village that is only called after what it is would have the wrong name afterwards. Any other name stays.</summary>
    [Theory]
    [InlineData("Brewing village", "Town")]
    [InlineData("Riverside", "Riverside")]
    public void A_town_is_no_longer_called_a_village(string name, string then)
    {
        MapFile map = Map();
        (Campaign campaign, Site village, _) = WithVillage(followers: 100, map with { Sites = [map.Sites[0] with { Name = name }, map.Sites[1]] });
        Assert.True(campaign.Execute(new GrowSettlement(village.Id)).IsDone);
        Assert.Equal(name, village.Name);
        FinishTheTown(campaign, village);
        Assert.Equal(then, village.Name);
    }

    /// <summary>Of the new followers that cannot be spread evenly, the first go where the player wants them, not where the fewest live.</summary>
    [Fact]
    public void A_village_that_is_to_grow_gets_those_who_are_left_over()
    {
        MapFile map = Map();
        (Campaign campaign, Site village, _) = WithVillage(followers: 30, map with { Sites = [.. map.Sites, new MapSite("other", "base:village", "Other", 20, 20, 0, [])] });
        Site other = campaign.State.Sites[2];
        (other.Owner, other.Followers, village.KeepsEveryone) = (0, 0, true);
        campaign.State.Players[0].FameLeftOver = (3 * Content.Rules.Followers.Fame) - campaign.FameOf(0);
        CampaignTests.PlayRound(campaign);
        Assert.Equal((32, 1), (village.Followers, other.Followers));
    }

    [Fact]
    public void A_village_with_enough_followers_becomes_a_town()
    {
        (Campaign campaign, Site village, _) = WithVillage(followers: 100);
        village.Buildings.Add(House);
        village.KeepsEveryone = true;
        FactionDef ruler = campaign.State.Players[0].Faction;
        int gold = campaign.State.Players[0].Gold;
        int guards = village.Guards.Count;

        Assert.True(campaign.Execute(new GrowSettlement(village.Id)).IsDone);
        Assert.Equal(("base:village", gold - 1000), (village.Place, campaign.State.Players[0].Gold));
        Assert.Contains(new SettlementGrew(0, village.Id, "base:village", "base:town"), FinishTheTown(campaign, village));
        Assert.Equal(("base:town", guards), (village.Place, village.Guards.Count));
        Assert.True(village.Followers >= 100);
        Assert.Equal([House], village.Buildings);
        Assert.Equal((ruler, false), (village.People, village.KeepsEveryone));
        Assert.Equal(25, campaign.WorkAt(village)[0].Workers);

        // It needs guilds of its own from now on, and it keeps its people whoever takes it. With the hall comes only the hero.
        Assert.Empty(campaign.RecruitableTroops(village));
        CampaignTests.Raise(campaign, village, GuildContent.Hall);
        Assert.All(campaign.RecruitableTroops(village), unit => Assert.NotNull(unit.District));
        CampaignTests.Raise(campaign, village, "base:barracks");
        Assert.Contains(campaign.RecruitableTroops(village), unit => unit.TakesFollower);
        village.Owner = 1;
        Assert.Equal(ruler, campaign.PeopleOf(village));
    }

    [Theory]
    [InlineData("village", 99, 1000, false, "refusal.not-enough-followers")]
    [InlineData("village", 100, 999, false, "refusal.no-gold")]
    [InlineData("village", 100, 1000, true, "refusal.cannot-grow")]
    [InlineData("capital", 100, 1000, false, "refusal.cannot-grow")]
    [InlineData("nowhere", 100, 1000, false, "refusal.not-your-place")]
    public void A_step_that_nobody_can_take_is_refused(string place, int followers, int gold, bool isGrowing, string reason)
    {
        (Campaign campaign, Site village, Site capital) = WithVillage(followers);
        (capital.Followers, campaign.State.Players[0].Gold) = (followers, gold);
        if (isGrowing)
        {
            village.UnderWay.Add(new Construction(null, 1, 13, 1000));
        }

        ulong before = campaign.State.Hash();
        Assert.Equal(reason, campaign.Execute(new GrowSettlement(place)).Refusal);
        Assert.Equal(before, campaign.State.Hash());
    }

    [Fact]
    public void A_place_that_has_grown_is_saved()
    {
        MapFile map = Map();
        (Campaign campaign, Site village, _) = WithVillage(followers: 100, map);
        Assert.True(campaign.Execute(new KeepFollowers(village.Id, true)).IsDone);
        Assert.True(Saved().KeepsEveryone);
        Assert.True(campaign.Execute(new GrowSettlement(village.Id)).IsDone);
        FinishTheTown(campaign, village);
        Site saved = Saved();
        Assert.Equal(("base:town", campaign.State.Players[0].Faction.Id), (saved.Place, saved.People?.Id));

        Site Saved()
        {
            string file = Path.Combine(_folder, "save.json");
            SaveFile.Write(file, map, campaign.State);
            Campaign loaded = SaveFile.Load(file, Content).Campaign;
            Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
            return loaded.State.Sites.Single(site => site.Id == village.Id);
        }
    }

    /// <summary>Lets the town stand at the beginning of the next turn.</summary>
    private static List<CampaignEvent> FinishTheTown(Campaign campaign, Site village)
    {
        Construction growing = Assert.Single(village.UnderWay);
        village.UnderWay[0] = growing with { Stands = campaign.State.Turn + 1 };
        return CampaignTests.PlayRound(campaign);
    }

    private static MapFile Map() => CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord")], distance: 28) with
    {
        Sites = [new MapSite("village", "base:village", "Village", 20, 16, 0, []), new MapSite("capital", "base:capital", "Capital", 8, 16, 0, [])],
    };

    /// <summary>The first player has a village and a capital, with gold for everything.</summary>
    private static (Campaign Campaign, Site Village, Site Capital) WithVillage(int followers, MapFile? map = null)
    {
        Campaign campaign = (map ?? Map()).StartCampaign(Content, seed: 1, humanStart: 0);
        (Site village, Site capital) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        (village.Owner, village.Followers, capital.Owner, campaign.State.Players[0].Gold) = (0, followers, 0, 100_000);
        capital.Followers = 0;
        return (campaign, village, capital);
    }
}
