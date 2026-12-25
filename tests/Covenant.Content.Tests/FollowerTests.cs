using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Followers, the fame that brings them, and their journeys. The rules are in docs/design/settlements.md.</summary>
public sealed class FollowerTests : IDisposable
{
    private const string Infantry = "base:light-infantry";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly FollowerRules Rules = Content.Rules.Followers;

    /// <summary>At the start of the first player.</summary>
    private static readonly MapSite Capital = new("capital", "base:capital", "Capital", 4, 4, 0, []);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-followers-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Every_squad_and_hero_takes_a_follower_and_nobody_joins_without_one()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Capital));
        Site capital = campaign.State.Sites[0];
        Assert.Equal(Content.Places[capital.Place].Followers, capital.Followers);
        (capital.Followers, campaign.State.Players[0].Gold) = (2, 10_000);
        Assert.True(campaign.Execute(new RecruitSquad(capital.Id, Infantry)).IsDone);
        Assert.Equal(1, capital.Followers);
        CampaignTests.PlayRound(campaign);
        Assert.True(campaign.Execute(new RecruitSquad(capital.Id, "base:warrior")).IsDone);
        Assert.Equal(0, capital.Followers);

        CampaignTests.PlayRound(campaign);
        Assert.NotEmpty(campaign.RecruitableTroops(capital));
        Assert.Empty(campaign.TroopsReadyAt(capital));
        ulong before = campaign.State.Hash();
        Assert.Equal("refusal.no-followers", campaign.Execute(new RecruitSquad(capital.Id, Infantry)).Refusal);
        Assert.Equal(before, campaign.State.Hash());
    }

    /// <summary>The creatures of the mages' guild come by magic. Everyone else is one of the people.</summary>
    [Fact]
    public void Creatures_of_the_circles_take_no_follower()
    {
        Assert.All(Content.Units.Values, unit => Assert.Equal(!IsFromTheCircles(unit), unit.TakesFollower));

        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Capital));
        Site capital = campaign.State.Sites[0];
        capital.Buildings.Add("base:summoning-circle");
        (capital.Followers, campaign.State.Players[0].Gold) = (0, 10_000);
        Assert.Equal(["base:lion"], campaign.TroopsReadyAt(capital).Select(unit => unit.Id));
        Assert.True(campaign.Execute(new RecruitSquad(capital.Id, "base:lion")).IsDone);
        Assert.Equal(0, capital.Followers);

        static bool IsFromTheCircles(UnitDef unit) => unit.Building is { } building && Content.Buildings[building].District == "base:mages-guild";
    }

    /// <summary>Fame turns into followers at the villages, spread evenly. What is left of it is kept for the next turn.</summary>
    [Fact]
    public void Fame_brings_new_followers_to_the_villages()
    {
        // Without a town they all stay where they are.
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(
            new MapSite("temple", "base:temple", "Temple", 8, 8, 0, []), Village("first", 8, 16), Village("second", 16, 8), Village("third", 16, 16)));
        campaign.State.Sites.ForEach(site => site.Owner = 0);
        Site[] villages = [.. campaign.State.Sites.Skip(1)];
        villages[1].Followers += 2;
        int fame = campaign.FameOf(0);
        Assert.Equal(Content.Places["base:temple"].Fame + villages.Sum(village => Content.Places[village.Place].Fame), fame);
        int[] first = [.. villages.Select(village => village.Followers)];
        for (int round = 1; round <= 6; round++)
        {
            int[] before = [.. villages.Select(village => village.Followers)];
            CampaignTests.PlayRound(campaign);
            int[] gained = [.. villages.Select((village, index) => village.Followers - before[index])];
            Assert.True(gained.Max() - gained.Min() <= 1);
            Assert.Equal(round * fame / Rules.Fame, villages.Sum(village => village.Followers) - first.Sum());
            Assert.Equal(round * fame % Rules.Fame, campaign.State.Players[0].FameLeftOver);
        }

        // Those who are left over go where there are fewest.
        Assert.True(villages[1].Followers - first[1] < villages[0].Followers - first[0]);
    }

    /// <summary>Followers who stand guard are still followers.</summary>
    [Fact]
    public void Without_a_village_nobody_new_comes()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Capital, Town("town", 4, 24)));
        campaign.State.Sites[1].Owner = 0;
        Assert.True(campaign.FameOf(0) > Rules.Fame);
        int[] before = [.. campaign.State.Sites.Select(site => site.Followers + site.Guards.Count)];
        for (int round = 0; round < 5; round++)
        {
            CampaignTests.PlayRound(campaign);
        }

        Assert.Equal(before, campaign.State.Sites.Select(site => site.Followers + site.Guards.Count));
        Assert.Empty(campaign.State.Journeys);
        Assert.Equal(0, campaign.State.Players[0].FameLeftOver);
    }

    /// <summary>The village lies 20 tiles of open ground from the capital, and 22 from the other town.</summary>
    [Fact]
    public void Followers_whom_a_village_does_not_keep_walk_to_the_closest_town()
    {
        (Campaign campaign, Site capital, Site village, _) = WithVillage();
        CampaignTests.PlayRound(campaign);
        Journey journey = Assert.Single(campaign.State.Journeys);
        Assert.Equal((0, village.Id, capital.Id, campaign.State.Turn + TurnsFor(20)), (journey.Owner, journey.From, journey.To, journey.Arrives));
        Assert.True(journey.Followers >= 5);
        Assert.Equal(Rules.VillageKeeps, village.Followers);

        int waiting = capital.Followers;
        while (campaign.State.Turn < journey.Arrives)
        {
            CampaignTests.PlayRound(campaign);
            Assert.Equal(campaign.State.Turn < journey.Arrives ? waiting : waiting + journey.Followers, capital.Followers);
        }

        Assert.DoesNotContain(journey, campaign.State.Journeys);
    }

    /// <summary>They go on from the town that their side has lost to the closest one that it still has.</summary>
    [Fact]
    public void Followers_who_find_their_town_lost_go_on_to_the_next_one()
    {
        (Campaign campaign, Site capital, Site village, Site town) = WithVillage();
        CampaignTests.PlayRound(campaign);
        Journey journey = Assert.Single(campaign.State.Journeys);
        (capital.Owner, village.Owner) = (1, Player.Nobody);
        while (campaign.State.Turn < journey.Arrives)
        {
            CampaignTests.PlayRound(campaign);
        }

        Journey onward = Assert.Single(campaign.State.Journeys);
        Assert.Equal((journey.Followers, village.Id, town.Id, journey.Arrives + TurnsFor(6)), (onward.Followers, onward.From, onward.To, onward.Arrives));
        int waiting = town.Followers;
        CampaignTests.PlayRound(campaign);
        Assert.Equal(waiting + journey.Followers, town.Followers);
        Assert.Empty(campaign.State.Journeys);
    }

    /// <summary>With no town of their side left they go back to their village. Without it, too, they are lost.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Followers_without_a_town_go_back_to_their_village_if_they_can(bool hasVillage)
    {
        (Campaign campaign, Site capital, Site village, Site town) = WithVillage();
        CampaignTests.PlayRound(campaign);
        Journey journey = Assert.Single(campaign.State.Journeys);
        (capital.Owner, town.Owner, village.Owner) = (1, 1, hasVillage ? 0 : Player.Nobody);
        while (campaign.State.Turn < journey.Arrives)
        {
            CampaignTests.PlayRound(campaign);
        }

        if (!hasVillage)
        {
            Assert.Empty(campaign.State.Journeys);
            return;
        }

        Journey back = Assert.Single(campaign.State.Journeys);
        Assert.Equal((journey.Followers, village.Id, journey.Arrives + TurnsFor(20)), (back.Followers, back.To, back.Arrives));
        int waiting = village.Followers;
        while (campaign.State.Turn < back.Arrives)
        {
            CampaignTests.PlayRound(campaign);
        }

        Assert.Empty(campaign.State.Journeys);
        Assert.True(village.Followers >= waiting + journey.Followers);
    }

    /// <summary>The others stay with the new owner. The same game always loses the same number.</summary>
    [Fact]
    public void Some_followers_of_a_conquered_place_flee_to_their_side_and_chance_decides_how_many()
    {
        int[] fled = [.. Enumerable.Range(1, 6).Select(seed => Conquer((ulong)seed))];
        Assert.All(fled, count => Assert.InRange(count, FixedMath.ApplyBasisPoints(100, Rules.FleeLeast), FixedMath.ApplyBasisPoints(100, Rules.FleeMost)));
        Assert.True(fled.Distinct().Count() > 1);
        Assert.Equal(fled[0], Conquer(1));

        static int Conquer(ulong seed)
        {
            MapFile map = CampaignTests.Map(Town("town", 16, 4), Village("village", 4, 16));
            Campaign campaign = map.StartCampaign(Content, seed, humanStart: 0);
            (Site town, Site village) = (campaign.State.Sites[0], campaign.State.Sites[1]);
            (town.Owner, village.Owner) = (0, 0);

            // Its own followers set out to guard it at the end of the turn, and those who would follow are not there yet.
            campaign.Execute(new EndTurn());
            town.Followers = 100;
            town.Home.Clear();
            Army conqueror = campaign.State.Armies[1];
            conqueror.Position = new GridPoint(18, 4);
            Assert.Contains(new SiteTaken(town.Id, 0, 1), campaign.Execute(new MoveArmy(conqueror.Id, town.Position)).Events);
            Journey flight = Assert.Single(campaign.State.Journeys, journey => journey.Guard is null);
            Assert.Equal((0, town.Id, village.Id), (flight.Owner, flight.From, flight.To));
            Assert.Equal(100, town.Followers + flight.Followers);
            return flight.Followers;
        }
    }

    /// <summary>Bandits and creatures are nobody's side, so nobody flees from them. Whoever frees a place finds everyone there.</summary>
    [Fact]
    public void Whoever_frees_a_place_finds_all_its_followers()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Village("village", 6, 4)));
        Site village = campaign.State.Sites[0];
        Assert.Contains(new SiteTaken(village.Id, Player.Nobody, 0), campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, village.Position)).Events);
        Assert.Equal(Content.Places[village.Place].Followers, village.Followers);
        Assert.Empty(campaign.State.Journeys);
    }

    [Fact]
    public void Followers_and_their_journeys_are_saved()
    {
        MapFile map = CampaignTests.Map(Capital, Village("village", 4, 24));
        Campaign campaign = CampaignTests.Start(map);
        campaign.State.Sites[1].Owner = 0;
        CampaignTests.PlayRound(campaign);
        Assert.NotEmpty(campaign.State.Journeys);
        Assert.NotEqual(0, campaign.State.Players[0].FameLeftOver);

        string file = Path.Combine(_folder, "followers.save.json");
        SaveFile.Write(file, map, campaign.State);
        Campaign loaded = SaveFile.Load(file, Content).Campaign;
        Assert.Equal(Describe(campaign), Describe(loaded));
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        for (int round = 0; round < 4; round++)
        {
            CampaignTests.PlayRound(campaign);
            CampaignTests.PlayRound(loaded);
        }

        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());

        static string Describe(Campaign campaign) => string.Join(' ', campaign.State.Journeys
            .Select(journey => $"{journey.Owner}:{journey.Followers}:{journey.From}:{journey.To}:{journey.Arrives}")
            .Concat(campaign.State.Sites.Select(site => $"{site.Id}:{site.Followers}"))
            .Append($"fame left: {campaign.State.Players[0].FameLeftOver}"));
    }

    /// <summary>
    /// The first player owns a village, the capital 20 tiles away and a town 22 tiles away. The village has followers to
    /// spare, and the army is elsewhere, so that the capital can change hands. All three are guarded already, so that nobody
    /// is needed as a guard.
    /// </summary>
    private static (Campaign Campaign, Site Capital, Site Village, Site Town) WithVillage()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Capital, Village("village", 4, 24), Town("town", 4, 46)));
        (Site capital, Site village, Site town) = (campaign.State.Sites[0], campaign.State.Sites[1], campaign.State.Sites[2]);
        (village.Owner, town.Owner) = (0, 0);
        village.Followers = Rules.VillageKeeps + 5;
        campaign.State.Armies[0].Position = new GridPoint(16, 12);
        foreach (Site site in campaign.State.Sites)
        {
            while (site.Guards.Count < campaign.RoomAt(site))
            {
                site.Guards.Add(Squad.Fresh(Content, campaign.State.TakeId(), Infantry, level: 1));
            }
        }

        return (campaign, capital, village, town);
    }

    /// <summary>How long followers take for so many tiles of open ground.</summary>
    private static int TurnsFor(int tiles) => Math.Max(1, ((tiles * Torus.StraightStep) + Rules.March - 1) / Rules.March);

    private static MapSite Village(string id, int x, int y) => new(id, "base:village", id, x, y, 0, []);

    private static MapSite Town(string id, int x, int y) => new(id, "base:town", id, x, y, 0, []);
}
