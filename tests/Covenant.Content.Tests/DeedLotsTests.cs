using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>How computer players let their champions steal and damage. See docs/design/world.md.</summary>
public sealed class DeedLotsTests
{
    private const string Village = "village";
    private static readonly GameContent Content = TestContent.WithoutSkills;

    /// <summary>Also where they could beat the guards alone, because they go back to the others instead.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void A_champion_alone_steals_what_is_in_reach(int level)
    {
        Campaign campaign = Start([new SquadSpec("base:rogue", level)], "base:village", guards: level == 1 ? 4 : 1);
        Assert.Equal("base:steal", Assert.IsType<DoDeed>(Decide(campaign)).Ability);
    }

    /// <summary>A place is not free to take while people defend their homes there, even if nobody guards it.</summary>
    [Fact]
    public void Where_only_the_people_defend_their_homes_there_is_something_to_steal()
    {
        Campaign campaign = Start([new SquadSpec("base:rogue")], "base:village", guards: 0, hasHome: true);
        Assert.NotEmpty(campaign.State.Sites[0].Home);
        Assert.Equal("base:steal", Assert.IsType<DoDeed>(Decide(campaign)).Ability);
    }

    /// <summary>Whoever is about to attack a place would rather have nobody join its guards.</summary>
    [Fact]
    public void Before_an_attack_the_place_is_damaged()
    {
        Campaign campaign = Start([new SquadSpec("base:rogue")], "base:village");
        campaign.State.Armies.Add(new Army { Id = campaign.State.TakeId(), Owner = 0, Position = new GridPoint(1, 12), Squads = [.. Enumerable.Range(0, 9).Select(_ => Fresh(campaign, "base:heavy-infantry"))] });
        campaign.Begin();
        Assert.Equal("base:sabotage", Assert.IsType<DoDeed>(Decide(campaign)).Ability);
    }

    /// <summary>Whoever can clear a lair soon gets all the gold there, so nobody goes for a third of it.</summary>
    [Theory]
    [InlineData("base:heavy-infantry", false)]
    [InlineData("base:light-infantry", true)]
    public void A_lair_is_only_robbed_while_nobody_can_clear_it(string army, bool isRobbed)
    {
        Campaign campaign = Start([new SquadSpec("base:rogue")], "base:bandit-camp");
        Site lair = campaign.State.Sites[0];
        (lair.Owner, lair.EmptyUntil, lair.Loot) = (Player.Nobody, null, 150);
        campaign.State.Armies.Add(new Army { Id = campaign.State.TakeId(), Owner = 0, Position = new GridPoint(1, 12), Squads = [.. Enumerable.Range(0, isRobbed ? 2 : 11).Select(_ => Fresh(campaign, army))] });
        campaign.Begin();
        Assert.Equal(isRobbed, Decide(campaign) is DoDeed);
    }

    /// <summary>Whoever can have all of it does not take a little.</summary>
    [Fact]
    public void A_place_that_nobody_guards_is_taken()
    {
        Campaign campaign = Start([new SquadSpec("base:rogue")], "base:village", guards: 0);
        Assert.IsType<MoveArmy>(Decide(campaign));
    }

    [Fact]
    public void A_lord_does_nothing_of_that()
    {
        Campaign campaign = Start([new SquadSpec("base:rogue")], "base:village");
        campaign.State.Players[0].Lord = campaign.State.Armies[0].Squads[0].Id;
        Assert.IsNotType<DoDeed>(Decide(campaign));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(3, true)]
    public void It_waits_for_good_odds(int level, bool goes)
    {
        Campaign campaign = Start([new SquadSpec("base:rogue")], "base:capital");
        Site town = campaign.State.Sites[0];
        town.Guards.Add(Fresh(campaign, "base:rogue"));
        campaign.State.Armies[0].Squads[0].Level = level;
        campaign.Begin();
        Assert.Equal(goes, Decide(campaign) is DoDeed);
    }

    /// <summary>It would be the end of the march for everybody, so an army goes on first.</summary>
    [Fact]
    public void An_army_does_not_wait_for_a_thief()
    {
        Campaign campaign = Start([new SquadSpec("base:rogue", 5), new SquadSpec("base:heavy-infantry", 5), new SquadSpec("base:heavy-infantry", 5)], "base:village", guards: 1);
        Assert.Null(Assert.IsType<MoveArmy>(Decide(campaign)).Squads);
    }

    /// <summary>An army that has nothing to fight today does not need everybody. Whoever is alone comes back to it afterwards.</summary>
    [Fact]
    public void A_thief_goes_ahead_when_a_place_is_close_enough()
    {
        Campaign campaign = Start([new SquadSpec("base:rogue"), new SquadSpec("base:light-infantry")], "base:village");
        Army army = campaign.State.Armies[0];
        army.Position = new GridPoint(6, 13);
        campaign.Begin();
        int thief = army.Squads[0].Id;
        MoveArmy way = Assert.IsType<MoveArmy>(Decide(campaign));
        Assert.Equal([thief], way.Squads!);
        Assert.Null(campaign.Execute(way).Refusal);
        DoDeed deed = Assert.IsType<DoDeed>(Decide(campaign));
        Assert.Equal((thief, Village), (deed.Squad, deed.Site));
        Assert.Null(campaign.Execute(deed).Refusal);
        Assert.Equal(2, campaign.State.Armies.Count(other => other.Owner == 0));
        int end = campaign.State.Turn + 2;
        while (campaign.State.Turn < end)
        {
            campaign.GiveGold(0, 0);
            CampaignAi.PlayTurn(campaign);
        }

        Assert.Single(campaign.State.Armies, other => other.Owner == 0);
    }

    /// <summary>From a rival they also steal on the next day, but they do not go so far for the gold in a lair.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_thief_goes_for_two_days_to_a_rival(bool isLair)
    {
        Campaign campaign = Start([new SquadSpec("base:rogue"), new SquadSpec("base:light-infantry")], isLair ? "base:bandit-camp" : "base:village");
        Site place = campaign.State.Sites[0];
        if (isLair)
        {
            (place.Owner, place.EmptyUntil, place.Loot) = (Player.Nobody, null, 150);
        }

        Army army = campaign.State.Armies[0];
        army.Position = new GridPoint(6, 24);
        campaign.Begin();
        int thief = army.Squads[0].Id;
        CampaignCommand first = Decide(campaign);
        Assert.Equal(!isLair, first is MoveArmy { Squads: [int only] } && only == thief);
        int end = campaign.State.Turn + 2;
        List<CampaignEvent> events = [];
        while (campaign.State.Turn < end)
        {
            campaign.GiveGold(0, 0);
            events.AddRange(CampaignAi.PlayTurn(campaign));
        }

        Assert.True(isLair || events.OfType<DeedDone>().Any(done => done.Squad == thief));
    }

    [Fact]
    public void Nobody_goes_ahead_who_would_come_too_late()
    {
        Campaign campaign = Start([new SquadSpec("base:rogue"), new SquadSpec("base:light-infantry")], "base:village");
        campaign.State.Armies[0].Position = new GridPoint(30, 30);
        campaign.Begin();
        Assert.True(Decide(campaign) is not MoveArmy { Squads: not null });
    }

    [Fact]
    public void Nobody_alone_stays_where_an_enemy_can_get_them()
    {
        Campaign campaign = Start([new SquadSpec("base:rogue")], "base:village");
        campaign.State.Armies[1].Position = new GridPoint(8, 8);
        campaign.Begin();
        Assert.IsNotType<DoDeed>(Decide(campaign));
    }

    /// <summary>A refused order would end the turn of a computer player.</summary>
    [Fact]
    public void Many_thieves_give_no_order_that_is_refused()
    {
        MapFile map = MapFile.Load(Path.Combine(Folders.BaseContent, "maps", "first-steps.map.json"), Content);
        map = map with { Starts = [.. map.Starts.Select(start => start with { Squads = [.. start.Squads, new SquadSpec("base:rogue", 3), new SquadSpec("base:rogue", 5)] })] };
        int deeds = 0;
        for (ulong seed = 0; seed < 4; seed++)
        {
            Campaign campaign = map.StartCampaign(Content, seed, humanStart: null);
            while (campaign.State.Winner is null && campaign.State.Turn <= 50)
            {
                int player = campaign.State.ActivePlayer;
                CampaignCommand command = CampaignAi.Decide(player == Player.Nobody ? campaign : campaign.ViewOf(player));
                string? refusal = campaign.Execute(command).Refusal;
                Assert.True(refusal is null, $"Seed {seed}, turn {campaign.State.Turn}, player {player}: {command} was refused: {refusal}");
                deeds += command is DoDeed ? 1 : 0;
            }
        }

        Assert.NotEqual(0, deeds);
    }

    private static CampaignCommand Decide(Campaign campaign) => CampaignAi.Decide(campaign.ViewOf(0));

    private static Squad Fresh(Campaign campaign, string unit) => Squad.Fresh(Content, campaign.State.TakeId(), unit, 1);

    /// <summary>The first player stands two tiles away from a place of the second one, whose army is far away.</summary>
    /// <param name="hasHome">Whether the people of the place defend it, too. Most of these tests are about the guards alone.</param>
    private static Campaign Start(IReadOnlyList<SquadSpec> army, string place, int guards = 4, bool hasHome = false)
    {
        MapFile map = CampaignTests.Duel(army, [.. Enumerable.Repeat(new SquadSpec("base:ogre"), 3)], distance: 24) with { Sites = [new MapSite(Village, place, "Easton", 6, 6, 0, [])] };
        Campaign campaign = map.StartCampaign(Content, seed: 1, humanStart: null);
        campaign.State.Sites[0].Owner = 1;
        if (hasHome)
        {
            campaign.State.Sites[0].HomeBack = null;
            campaign.CallUpHomes();
        }

        campaign.State.Sites[0].Guards.AddRange(Enumerable.Range(0, guards).Select(_ => Fresh(campaign, "base:heavy-infantry")));
        for (int player = 0; player < campaign.State.Players.Count; player++)
        {
            campaign.State.Players[player].Lord = null;
            campaign.GiveGold(player, 0);
        }

        // Nobody else becomes a lord.
        campaign.State.Players[0].Lord = -1;
        campaign.Begin();
        return campaign;
    }
}
