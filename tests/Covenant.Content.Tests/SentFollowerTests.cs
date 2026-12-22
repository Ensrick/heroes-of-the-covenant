using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>
/// Followers whom the player sends by hand, guards who join an army, and the switch that leaves all of it to the player.
/// The rules are in docs/design/settlements.md, "Followers" and "Garrisons".
/// </summary>
public class SentFollowerTests
{
    private const string Infantry = "base:light-infantry";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    /// <summary>At the start of the first player, with the guards that it begins with.</summary>
    private static readonly MapSite Capital = new("capital", "base:capital", "Capital", 4, 4, 0, []);

    /// <summary>The village lies sixteen tiles of open ground from the town, two turns away.</summary>
    [Fact]
    public void Followers_sent_to_guard_stand_guard_when_they_arrive_one_squad_each()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Town("town", 4, 16), Village("village", 4, 32)));
        (Site town, Site village) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        (town.Owner, village.Owner, town.Followers, village.Followers) = (0, 0, 5, 0);
        Assert.True(campaign.Execute(new DirectFollowers(ByHand: true)).IsDone);
        Assert.Empty(campaign.GuardsFrom(village));
        Assert.Contains(campaign.GuardsOffered(town, village), unit => unit.Id == Infantry);

        int gold = campaign.State.Players[0].Gold;
        CommandResult sent = campaign.Execute(new SendFollowers(town.Id, village.Id, 2, Infantry));
        int arrives = campaign.State.Turn + TurnsFor(16);
        Assert.Equal([new FollowersSent(0, town.Id, village.Id, 2, Infantry, arrives)], sent.Events.OfType<FollowersSent>());
        Assert.Equal((3, 2, gold), (town.Followers, campaign.GuardsComingTo(village).Count, campaign.State.Players[0].Gold));
        Assert.All(campaign.State.Journeys, journey => Assert.Equal((0, 1, arrives, true), (journey.Owner, journey.Followers, journey.Arrives, journey.Settles)));

        // A town can also send its own followers to guard itself. They need a turn too.
        Assert.True(campaign.Execute(new SendFollowers(town.Id, town.Id, 1, Infantry)).IsDone);
        Assert.Equal(2, town.Followers);

        CampaignTests.PlayRound(campaign);
        Assert.Empty(village.Guards);
        Assert.Equal([Infantry], town.Guards.Select(squad => squad.Unit));
        CampaignTests.PlayRound(campaign);
        Assert.Equal(arrives, campaign.State.Turn);
        Assert.Equal([Infantry, Infantry], village.Guards.Select(squad => squad.Unit));
        Assert.All(village.Guards, squad => Assert.Equal(campaign.LevelOfRecruits(village, Content.Units[Infantry]), squad.Level));
        Assert.DoesNotContain(campaign.State.Journeys, journey => journey.Guard is not null);
    }

    /// <summary>The village keeps those whom the player has sent there on top of the few that it keeps anyway.</summary>
    [Fact]
    public void A_village_keeps_the_followers_whom_the_player_has_sent_there()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Town("town", 4, 16), Village("village", 4, 24)));
        (Site town, Site village) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        (town.Owner, village.Owner, town.Followers, village.Followers) = (0, 0, 5, 0);
        Assert.True(campaign.Execute(new SendFollowers(town.Id, village.Id, 4)).IsDone);
        Assert.Equal((1, 4), (town.Followers, campaign.ArrivingAt(village)));
        Assert.True(campaign.State.Journeys.Single(journey => journey.To == village.Id).Settles);

        // Fame brings one new follower each turn, and the village keeps two of its own.
        CampaignTests.PlayRound(campaign);
        Assert.Equal((5, 4), (village.Followers, village.Settled));
        CampaignTests.PlayRound(campaign);
        Assert.Equal((6, 4), (village.Followers, village.Settled));
        Assert.DoesNotContain(campaign.State.Journeys, journey => journey.From == village.Id);
        CampaignTests.PlayRound(campaign);
        Assert.Equal((6, 4), (village.Followers, village.Settled));
        Assert.Equal(1, Assert.Single(campaign.State.Journeys, journey => journey.From == village.Id).Followers);

        // Whoever is recruited there takes those whom the player has sent last.
        campaign.State.Players[0].Gold = 10_000;
        Assert.True(campaign.Execute(new RecruitSquad(village.Id, Infantry)).IsDone);
        Assert.Equal((5, 4), (village.Followers, village.Settled));
    }

    /// <summary>
    /// The followers who came to live in the town stay there although it has room for guards. Those who come by themselves
    /// still go where guards are wanted.
    /// </summary>
    [Fact]
    public void The_end_of_the_turn_leaves_those_whom_the_player_has_sent_where_they_are()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Town("town", 4, 16), Town("other", 4, 24)));
        (Site town, Site other) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        (town.Owner, other.Owner, town.Followers, other.Followers) = (0, 0, 0, 3);
        Assert.True(campaign.Execute(new SendFollowers(other.Id, town.Id, 3)).IsDone);
        CampaignTests.PlayRound(campaign);
        Assert.Equal((3, 3), (town.Followers, town.Settled));

        CampaignTests.PlayRound(campaign);
        CampaignTests.PlayRound(campaign);
        Assert.Equal((3, 3), (town.Followers, town.Settled));
        Assert.Empty(town.Guards);
        Assert.Empty(campaign.State.Journeys);

        town.Followers++;
        campaign.Execute(new EndTurn());
        Assert.Equal([Infantry], campaign.GuardsComingTo(town));
        Assert.Equal((3, 3), (town.Followers, town.Settled));
    }

    [Fact]
    public void A_player_can_turn_off_where_followers_go_at_the_end_of_the_turn_and_on_again()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Town("town", 4, 24)));
        Site town = campaign.State.Sites[0];
        (town.Owner, town.Followers) = (0, 5);
        Assert.True(campaign.Execute(new DirectFollowers(ByHand: true)).IsDone);
        Assert.True(campaign.State.Players[0].DirectsFollowers);
        Assert.False(campaign.ViewOf(1).State.Players[0].DirectsFollowers);
        for (int round = 0; round < 2; round++)
        {
            CampaignTests.PlayRound(campaign);
            Assert.Empty(campaign.State.Journeys);
            Assert.Equal(5, town.Followers);
        }

        Assert.True(campaign.Execute(new DirectFollowers(ByHand: false)).IsDone);
        campaign.Execute(new EndTurn());
        Assert.Equal(campaign.RoomAt(town), campaign.GuardsComingTo(town).Count);
        Assert.False(campaign.State.Players[0].DirectsFollowers);
    }

    /// <summary>
    /// Both towns of the other side are two turns away: twelve tiles to the east and eight to the north, and fourteen to the
    /// east and two to the south. The player takes the second one before the followers arrive.
    /// </summary>
    [Fact]
    public void Followers_sent_away_leave_their_side_and_live_there_for_whoever_holds_it_when_they_arrive()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Town("town", 4, 16), Town("theirs", 16, 8), Town("taken", 18, 18)));
        (Site town, Site theirs, Site taken) = (campaign.State.Sites[0], campaign.State.Sites[1], campaign.State.Sites[2]);
        (town.Owner, theirs.Owner, taken.Owner) = (0, 1, 1);
        (town.Followers, theirs.Followers, taken.Followers) = (5, 0, 0);
        Assert.True(campaign.Execute(new DirectFollowers(ByHand: true)).IsDone);
        CommandResult sent = campaign.Execute(new SendFollowers(town.Id, theirs.Id, 2));
        Assert.True(sent.IsDone);
        Assert.True(campaign.Execute(new SendFollowers(town.Id, taken.Id, 1)).IsDone);
        Assert.Equal(campaign.State.Turn + 2, sent.Events.OfType<FollowersSent>().Single().Arrives);
        Assert.Equal(2, town.Followers);
        Assert.All(campaign.State.Journeys, journey => Assert.Equal((Player.Nobody, false, (string?)null), (journey.Owner, journey.Settles, journey.Guard)));

        // Nobody knows of them on the way, not even those who sent them.
        Assert.Empty(campaign.ViewOf(0).State.Journeys);
        Assert.Empty(campaign.ViewOf(1).State.Journeys);

        taken.Owner = 0;
        CampaignTests.PlayRound(campaign);
        Assert.Equal((0, 0), (theirs.Followers, taken.Followers));
        CampaignTests.PlayRound(campaign);
        Assert.Equal((2, 0), (theirs.Followers, theirs.Settled));
        Assert.Equal((1, 0), (taken.Followers, taken.Settled));
        Assert.Empty(campaign.State.Journeys);
    }

    /// <summary>The army of the first player stands in the capital, among its guards.</summary>
    [Fact]
    public void A_guard_joins_the_army_for_the_usual_price_and_keeps_its_level_without_another_follower()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(Capital));
        (Site capital, Army army, Player player) = (campaign.State.Sites[0], campaign.State.Armies[0], campaign.State.Players[0]);
        Squad guard = capital.Guards[0];
        (guard.Level, player.Gold) = (3, 10_000);
        guard.Movement = 0;
        UnitDef unit = Content.Units[guard.Unit];
        Assert.Equal(unit.Price, campaign.PriceOf(0, guard));
        (int gold, int followers, int room) = (player.Gold, capital.Followers, campaign.FreeRoomAt(capital));
        int foreseen = campaign.NetIncomeOf(capital, guard);

        CommandResult enlisted = campaign.Execute(new EnlistGuard(capital.Id, guard.Id));
        Assert.Equal([new GuardEnlisted(0, capital.Id, army.Id, army.Position, guard.Id)], enlisted.Events.OfType<GuardEnlisted>());
        Assert.Contains(guard, army.Squads);
        Assert.DoesNotContain(guard, capital.Guards);
        Assert.Equal((gold - unit.Price, followers, room + 1), (player.Gold, capital.Followers, campaign.FreeRoomAt(capital)));
        Assert.Equal((3, unit.March), (guard.Level, guard.Movement));
        Assert.Equal(foreseen, campaign.NetIncomeOf(0));

        // It is the squad that the capital recruits this turn.
        Assert.Equal("refusal.no-recruits", campaign.Execute(new RecruitSquad(capital.Id, Infantry)).Refusal);
        Assert.Equal("refusal.no-recruits", campaign.Execute(new EnlistGuard(capital.Id, capital.Guards[0].Id)).Refusal);

        // Guards of another faith ask for what recruits of their people ask for.
        Squad stranger = Squad.Fresh(Content, campaign.State.TakeId(), Infantry, level: 1, faith: "base:order-chaos");
        int price = Content.Units[Infantry].Price;
        Assert.Equal(price + FixedMath.ApplyBasisPoints(price, Content.Rules.Surcharges.Wary), campaign.PriceOf(0, stranger));
    }

    [Fact]
    public void Orders_that_cannot_be_followed_change_nothing()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(
            Town("town", 4, 16),
            Village("village", 4, 24),
            Town("hostile", 28, 20),
            Town("theirs", 16, 8),
            Village("unknown", 24, 24),
            new MapSite("den", "base:wolf-den", "Den", 8, 10, 0, [])));
        Site[] sites = [.. campaign.State.Sites];
        (sites[0].Owner, sites[1].Owner, sites[2].Owner, sites[3].Owner) = (0, 0, 0, 1);
        (sites[0].Followers, sites[2].Followers) = (5, 3);
        sites[0].Guards.Add(Squad.Fresh(Content, campaign.State.TakeId(), Infantry, level: 1));
        Assert.Equal(Attitude.Hostile, campaign.AttitudeAt(sites[2], 0));

        (string Refusal, CampaignCommand Order)[] refused =
        [
            ("refusal.not-your-place", new SendFollowers("theirs", "town", 1)),
            ("refusal.hostile", new SendFollowers("hostile", "town", 1)),
            ("refusal.unknown-place", new SendFollowers("town", "unknown", 1)),
            ("refusal.unknown-place", new SendFollowers("town", "nowhere", 1)),
            ("refusal.nobody-lives-there", new SendFollowers("town", "den", 1)),
            ("refusal.not-your-place", new SendFollowers("town", "theirs", 1, Infantry)),
            ("refusal.already-there", new SendFollowers("town", "town", 1)),
            ("refusal.not-enough-followers", new SendFollowers("town", "village", 0)),
            ("refusal.not-enough-followers", new SendFollowers("town", "village", 6)),
            ("refusal.cannot-guard", new SendFollowers("town", "village", 1, "base:heavy-cavalry")),
            ("refusal.no-room", new SendFollowers("town", "village", campaign.RoomAt(sites[1]) + 1, Infantry)),
            ("refusal.not-your-place", new EnlistGuard("theirs", sites[0].Guards[0].Id)),
            ("refusal.not-a-guard", new EnlistGuard("town", campaign.State.Armies[0].Squads[0].Id)),
        ];
        foreach ((string refusal, CampaignCommand order) in refused)
        {
            ulong before = campaign.State.Hash();
            Assert.Equal(refusal, campaign.Execute(order).Refusal);
            Assert.Equal(before, campaign.State.Hash());
        }

        campaign.State.Players[0].Gold = 0;
        Assert.Equal("refusal.no-gold", campaign.Execute(new EnlistGuard("town", sites[0].Guards[0].Id)).Refusal);
        sites[0].Recruited = 1;
        Assert.Equal("refusal.no-recruits", campaign.Execute(new EnlistGuard("town", sites[0].Guards[0].Id)).Refusal);

        // Nobody decides anything for the wild.
        campaign.Execute(new EndTurn());
        campaign.Execute(new EndTurn());
        Assert.Equal(Player.Nobody, campaign.State.ActivePlayer);
        Assert.Equal("refusal.not-your-place", campaign.Execute(new DirectFollowers(ByHand: true)).Refusal);
    }

    [Fact]
    public void Followers_sent_by_hand_and_the_switch_are_saved()
    {
        MapFile map = CampaignTests.Map(Town("town", 4, 16), Village("village", 4, 32), Town("theirs", 16, 8));
        Campaign campaign = CampaignTests.Start(map);
        (Site town, Site village, Site theirs) = (campaign.State.Sites[0], campaign.State.Sites[1], campaign.State.Sites[2]);
        (town.Owner, village.Owner, theirs.Owner, town.Followers) = (0, 0, 1, 8);
        Assert.True(campaign.Execute(new DirectFollowers(ByHand: true)).IsDone);
        Assert.True(campaign.Execute(new SendFollowers(town.Id, village.Id, 2, Infantry)).IsDone);
        Assert.True(campaign.Execute(new SendFollowers(town.Id, village.Id, 3)).IsDone);
        Assert.True(campaign.Execute(new SendFollowers(town.Id, theirs.Id, 1)).IsDone);

        string file = Path.Combine(Path.GetTempPath(), $"covenant-{Guid.NewGuid():N}.json");
        try
        {
            SaveFile.Write(file, map, campaign.State);
            Campaign loaded = SaveFile.Load(file, Content).Campaign;
            Assert.True(loaded.State.Players[0].DirectsFollowers);
            for (int round = 0; round < 3; round++)
            {
                Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
                CampaignTests.PlayRound(campaign);
                CampaignTests.PlayRound(loaded);
            }

            Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
            Assert.Equal((3, 2), (loaded.State.Sites[1].Settled, loaded.State.Sites[1].Guards.Count));

            campaign.State.Journeys.Add(new Journey { Owner = Player.Nobody, Followers = 1, From = "town", To = "village", Arrives = 9, Guard = Infantry });
            SaveFile.Write(file, map, campaign.State);
            Assert.Contains("belong to nobody", Assert.Throws<ContentException>(() => SaveFile.Load(file, Content)).Message, StringComparison.Ordinal);

            campaign.State.Journeys.RemoveAt(campaign.State.Journeys.Count - 1);
            village.Settled = village.Followers + 1;
            SaveFile.Write(file, map, campaign.State);
            Assert.Contains("too many or too few", Assert.Throws<ContentException>(() => SaveFile.Load(file, Content)).Message, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(file);
        }
    }

    /// <summary>How long followers take for so many tiles of open ground.</summary>
    private static int TurnsFor(int tiles) => Math.Max(1, ((tiles * Torus.StraightStep) + Content.Rules.Followers.March - 1) / Content.Rules.Followers.March);

    private static MapSite Village(string id, int x, int y) => new(id, "base:village", id, x, y, 0, []);

    private static MapSite Town(string id, int x, int y) => new(id, "base:town", id, x, y, 0, []);
}
