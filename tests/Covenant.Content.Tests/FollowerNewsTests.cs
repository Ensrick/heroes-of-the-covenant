using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>
/// What a side hears of its followers on the way, and the view of their ways. Nobody hears of the followers of others. The
/// rules are in docs/design/settlements.md, "Followers".
/// </summary>
public class FollowerNewsTests
{
    private const string Infantry = "base:light-infantry";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    /// <summary>At the start of the first player, with the guards that it begins with.</summary>
    private static readonly MapSite Capital = new("capital", "base:capital", "Capital", 4, 4, 0, []);

    /// <summary>The village lies twenty tiles of open ground from the capital, and has more followers than it keeps.</summary>
    [Fact]
    public void Followers_who_arrive_tell_their_side_where_from_and_how_many()
    {
        (Campaign campaign, Site capital, Site village, _) = WithVillage();
        CampaignTests.PlayRound(campaign);
        Journey journey = Assert.Single(campaign.State.Journeys);
        Assert.Equal([new FollowersArrived(0, capital.Id, village.Id, journey.Followers, null)], PlayUntil(campaign, journey.Arrives).OfType<FollowerEvent>());
    }

    /// <summary>The village lies sixteen tiles of open ground from the town, two turns away. Each guard is a squad of their own.</summary>
    [Fact]
    public void Followers_who_come_to_guard_tell_their_side_as_whom_they_stand_guard()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Town("town", 4, 16), Village("village", 4, 32)));
        (Site town, Site village) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        (town.Owner, village.Owner, town.Followers, village.Followers) = (0, 0, 5, 0);
        Assert.True(campaign.Execute(new DirectFollowers(ByHand: true)).IsDone);
        Assert.True(campaign.Execute(new SendFollowers(town.Id, village.Id, 2, Infantry)).IsDone);
        Assert.True(campaign.Execute(new SendFollowers(town.Id, village.Id, 1)).IsDone);
        Assert.Empty(CampaignTests.PlayRound(campaign).OfType<FollowerEvent>());

        // Somebody has come to guard the village meanwhile, so the second guard finds all room taken and lives there.
        village.Guards.Add(Squad.Fresh(Content, campaign.State.TakeId(), Infantry, level: 1));
        Assert.Equal(
            [
                new FollowersArrived(0, village.Id, town.Id, 1, Infantry),
                new FollowersArrived(0, village.Id, town.Id, 1, null),
                new FollowersArrived(0, village.Id, town.Id, 1, null),
            ],
            CampaignTests.PlayRound(campaign).OfType<FollowerEvent>());
        Assert.Equal(2, village.Guards.Count);
    }

    /// <summary>The capital is lost while the followers of the village are on their way there. The town is six tiles beyond it.</summary>
    [Fact]
    public void Followers_who_find_their_place_lost_tell_their_side_where_they_go_on_to()
    {
        (Campaign campaign, Site capital, Site village, Site town) = WithVillage();
        CampaignTests.PlayRound(campaign);
        Journey journey = Assert.Single(campaign.State.Journeys);
        (capital.Owner, village.Owner) = (1, Player.Nobody);
        List<CampaignEvent> events = PlayUntil(campaign, journey.Arrives);
        Journey onward = Assert.Single(campaign.State.Journeys);
        Assert.Equal(town.Id, onward.To);
        Assert.Equal([new FollowersWentOn(0, capital.Id, town.Id, journey.Followers, onward.Arrives)], events.OfType<FollowerEvent>());
    }

    [Fact]
    public void Followers_with_no_place_of_their_side_left_are_lost_and_their_side_hears_of_it()
    {
        (Campaign campaign, Site capital, Site village, Site town) = WithVillage();
        CampaignTests.PlayRound(campaign);
        Journey journey = Assert.Single(campaign.State.Journeys);
        (capital.Owner, town.Owner, village.Owner) = (1, 1, Player.Nobody);
        Assert.Equal([new FollowersLost(0, village.Id, capital.Id, journey.Followers)], PlayUntil(campaign, journey.Arrives).OfType<FollowerEvent>());
        Assert.Empty(campaign.State.Journeys);
    }

    /// <summary>The second player takes the town of the first. Only the first hears who flees, and where to.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Followers_who_flee_tell_their_side_how_many_and_where_to(bool hasVillage)
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Town("town", 16, 4), Village("village", 4, 16)));
        (Site town, Site village) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        (town.Owner, village.Owner) = (0, hasVillage ? 0 : Player.Nobody);

        // Its own followers set out to guard it at the end of the turn, so nobody defends it once its people have fallen.
        campaign.Execute(new EndTurn());
        town.Followers = 100;
        town.Home.Clear();
        Army conqueror = campaign.State.Armies[1];
        conqueror.Position = new GridPoint(18, 4);
        FollowerEvent[] heard = [.. campaign.Execute(new MoveArmy(conqueror.Id, town.Position)).Events.OfType<FollowerEvent>()];
        Journey? flight = campaign.State.Journeys.SingleOrDefault(journey => journey.Guard is null);
        Assert.Equal(hasVillage ? village.Id : null, flight?.To);
        Assert.Equal([new FollowersFled(0, town.Id, flight?.To, 100 - town.Followers, flight?.Arrives)], heard);
        Assert.InRange(100 - town.Followers, 1, 99);
    }

    /// <summary>
    /// Both sides have followers on their way to guard a town of their own. The first one has also sent somebody away to the
    /// town of the second, twenty tiles away, who arrives a turn later than all others. Its army has seen that town.
    /// </summary>
    [Fact]
    public void Each_side_hears_only_of_its_own_followers_and_nobody_of_those_sent_away()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Town("ours", 4, 16), Town("theirs", 24, 16)));
        (Site ours, Site theirs) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        (ours.Owner, theirs.Owner, ours.Followers, theirs.Followers) = (0, 1, 4, 2);
        campaign.State.Armies[0].Position = new GridPoint(22, 16);
        Assert.True(campaign.Execute(new DirectFollowers(ByHand: true)).IsDone);
        Assert.True(campaign.Execute(new SendFollowers(ours.Id, theirs.Id, 1)).IsDone);
        Assert.True(campaign.Execute(new SendFollowers(ours.Id, ours.Id, 2, Infantry)).IsDone);

        // The second side sends its own followers to guard its town at the end of its turn, and they arrive in its next turn.
        FollowerEvent[] heard = [.. CampaignTests.PlayRound(campaign).Concat(CampaignTests.PlayRound(campaign)).OfType<FollowerEvent>()];
        Assert.Equal([(0, ours.Id), (0, ours.Id), (1, theirs.Id), (1, theirs.Id)], heard.Cast<FollowersArrived>().Select(arrived => (arrived.Player, arrived.Site)));
        Assert.Equal(2, theirs.Guards.Count);
        Assert.Equal(1, theirs.Followers);
    }

    /// <summary>
    /// The second town lies 16 tiles from the first, two turns away, and the town of the other side 20 tiles. The army of the
    /// first player has seen that town.
    /// </summary>
    [Fact]
    public void The_ways_of_followers_tell_their_side_who_goes_where_as_whom_and_when()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Town("first", 4, 16), Town("second", 4, 32), Town("theirs", 24, 16)));
        (Site first, Site second, Site theirs) = (campaign.State.Sites[0], campaign.State.Sites[1], campaign.State.Sites[2]);
        (first.Owner, second.Owner, theirs.Owner, first.Followers) = (0, 0, 1, 10);
        campaign.State.Armies[0].Position = new GridPoint(22, 16);
        Assert.True(campaign.Execute(new DirectFollowers(ByHand: true)).IsDone);
        Assert.True(campaign.Execute(new SendFollowers(first.Id, second.Id, 2, Infantry)).IsDone);
        Assert.True(campaign.Execute(new SendFollowers(first.Id, second.Id, 3)).IsDone);
        Assert.True(campaign.Execute(new SendFollowers(first.Id, theirs.Id, 1)).IsDone);
        CampaignTests.PlayRound(campaign);
        Assert.True(campaign.Execute(new SendFollowers(first.Id, second.Id, 1)).IsDone);

        FollowerWay[] ways = [.. campaign.ViewOf(0).WaysOf(0)];
        Assert.Equal(
            [(first.Id, second.Id, 1 + TurnsFor(16), 3), (first.Id, second.Id, 2 + TurnsFor(16), 1)],
            ways.Select(way => (way.From, way.To, way.Arrives, way.Followers)));
        Assert.Equal([Infantry, Infantry], ways[0].Guards);
        Assert.Empty(ways[1].Guards);

        // Whoever was sent away belongs to nobody on the way, so neither side knows of them.
        Assert.DoesNotContain(campaign.WaysOf(0), way => way.To == theirs.Id);
        Assert.Single(campaign.State.Journeys, journey => journey.Owner == Player.Nobody);

        // The other side knows only its own followers, who set out to guard its town at the end of its turn.
        FollowerWay own = Assert.Single(campaign.ViewOf(1).WaysOf(1));
        Assert.Equal((theirs.Id, theirs.Id, 0, Content.Places[theirs.Place].Followers), (own.From, own.To, own.Followers, own.Guards.Count));
        Assert.Empty(campaign.ViewOf(1).WaysOf(0));
        Assert.Empty(campaign.ViewOf(0).WaysOf(1));
    }

    /// <summary>
    /// The first player owns a village, the capital 20 tiles away and a town six tiles beyond the capital. The village has
    /// followers to spare, and the army is elsewhere, so that the capital can change hands. All three are guarded already, so
    /// that nobody is needed as a guard.
    /// </summary>
    private static (Campaign Campaign, Site Capital, Site Village, Site Town) WithVillage()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Capital, Village("village", 4, 24), Town("town", 4, 46)));
        (Site capital, Site village, Site town) = (campaign.State.Sites[0], campaign.State.Sites[1], campaign.State.Sites[2]);
        (village.Owner, town.Owner) = (0, 0);
        village.Followers = Content.Rules.Followers.VillageKeeps + 5;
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

    /// <summary>Plays rounds until this turn begins.</summary>
    /// <returns>Everything that happened in the last round, which ends with the beginning of the turn of the first player.</returns>
    private static List<CampaignEvent> PlayUntil(Campaign campaign, int turn)
    {
        List<CampaignEvent> events = [];
        while (campaign.State.Turn < turn)
        {
            events = CampaignTests.PlayRound(campaign);
        }

        return events;
    }

    /// <summary>How long followers take for so many tiles of open ground.</summary>
    private static int TurnsFor(int tiles) => Math.Max(1, ((tiles * Torus.StraightStep) + Content.Rules.Followers.March - 1) / Content.Rules.Followers.March);

    private static MapSite Village(string id, int x, int y) => new(id, "base:village", id, x, y, 0, []);

    private static MapSite Town(string id, int x, int y) => new(id, "base:town", id, x, y, 0, []);
}
