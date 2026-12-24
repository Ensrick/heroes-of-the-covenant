using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Who leads a faction, and when it is out of the game. The rules are in docs/design/world.md.</summary>
public class LordTests
{
    private const string Captain = "base:captain";
    private const string Riders = "base:heavy-cavalry";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    [Fact]
    public void A_faction_goes_on_without_its_lord()
    {
        Campaign campaign = AgainstOgres(new MapSite("temple", "base:temple", "Temple", 4, 16, 0, []));
        campaign.State.Sites[0].Owner = 0;
        Army others = CampaignTests.Reinforcement(campaign, new GridPoint(32, 32), squads: 3);
        IReadOnlyList<CampaignEvent> events = LoseTheLord(campaign);
        Assert.Contains(new LordFell(0), events);
        Assert.DoesNotContain(new PlayerDefeated(0), events);

        Player player = campaign.State.Players[0];
        Assert.Equal((null, true, false), (player.Lord, player.HasLostLord, player.IsDefeated));
        Assert.Contains(others, campaign.State.Armies);
        Assert.Equal(0, campaign.State.Sites[0].Owner);
        Assert.Null(campaign.State.Winner);
    }

    /// <summary>It can cost more than they have. What counts is that somebody would come at all.</summary>
    [Theory]
    [InlineData("base:capital", "order", true)]
    [InlineData("base:town", "order-chaos", true)]
    [InlineData("base:town", "earth-fire", true)]
    [InlineData("base:town", "chaos-fire", false)]
    [InlineData("base:temple", "order", false)]
    [InlineData("base:village", "order", false)]
    public void Without_an_army_only_a_town_whose_people_would_join_keeps_a_player_in_the_game(string place, string people, bool goesOn)
    {
        Campaign campaign = AgainstOgres([new MapSite("last", place, "Last", 28, 36, 0, [])], people);
        Site last = campaign.State.Sites[0];
        last.Owner = 0;
        last.Guards.Add(Squad.Fresh(Content, campaign.State.TakeId(), "base:archer", level: 1));
        campaign.State.Players[0].Gold = 0;
        IReadOnlyList<CampaignEvent> events = LoseTheLord(campaign);
        Assert.Equal(!goesOn, events.Contains(new PlayerDefeated(0)));
        Assert.Equal(!goesOn, campaign.State.Players[0].IsDefeated);

        // Those who guard a home stay there, whoever it belongs to.
        Assert.Equal((goesOn ? 0 : Player.Nobody, 1), (last.Owner, last.Guards.Count));
        Assert.Null(campaign.State.Winner);
    }

    [Fact]
    public void Whoever_walks_into_the_last_town_of_the_last_rival_wins_at_once()
    {
        Campaign campaign = WithLastTown();
        Army army = campaign.State.Armies[0];
        IReadOnlyList<CampaignEvent> events = campaign.Execute(new MoveArmy(army.Id, new GridPoint(28, 6))).Events;
        Assert.Contains(new PlayerDefeated(1), events);
        Assert.Contains(new CampaignEnded(0), events);
        Assert.Equal(campaign.State.Sites[0].Position, army.Position);
    }

    [Fact]
    public void Creatures_can_take_the_last_town_too()
    {
        Campaign campaign = WithLastTown();
        campaign.State.Armies.Add(new Army
        {
            Id = campaign.State.TakeId(),
            Owner = Player.Nobody,
            Position = new GridPoint(28, 8),
            Squads = [Squad.Fresh(Content, campaign.State.TakeId(), "base:wolf", level: 1)],
        });
        campaign.Execute(new EndTurn());
        campaign.Execute(new EndTurn());
        Assert.Equal(Player.Nobody, campaign.State.ActivePlayer);
        Assert.Contains(new PlayerDefeated(1), CampaignAi.PlayTurn(campaign));
    }

    /// <summary>Where they come from and what they believe in does not matter, as long as they belong to the faction.</summary>
    [Fact]
    public void Any_champion_of_the_faction_can_follow_a_fallen_lord()
    {
        Campaign campaign = AgainstOgres();
        Army others = CampaignTests.Reinforcement(campaign, new GridPoint(32, 32), squads: 1);
        Squad heir = Squad.Fresh(Content, campaign.State.TakeId(), "base:warlord", level: 1, faith: "base:chaos");
        Squad enemy = Squad.Fresh(Content, campaign.State.TakeId(), Captain, level: 1);
        others.Squads.Add(heir);
        campaign.State.Armies[1].Squads.Add(enemy);
        FactionDef founded = campaign.State.Players[0].Faction;
        Assert.Equal("refusal.has-lord", Promote(heir).Refusal);

        LoseTheLord(campaign);
        Assert.Equal("refusal.not-your-champion", Promote(others.Squads[0]).Refusal);
        Assert.Equal("refusal.not-your-champion", Promote(enemy).Refusal);
        Assert.Equal([new LordPromoted(0, heir.Id)], Promote(heir).Events);
        Assert.Same(others, campaign.ArmyOfLord(0));
        Assert.Same(founded, campaign.State.Players[0].Faction);

        CommandResult Promote(Squad squad) => campaign.Execute(new PromoteLord(squad.Id));
    }

    /// <summary>All of it comes with the position, so it goes to the next lord too.</summary>
    [Fact]
    public void A_lord_needs_nothing_and_the_others_in_their_army_need_less()
    {
        Campaign campaign = AgainstOgres();
        Army others = CampaignTests.Reinforcement(campaign, new GridPoint(32, 32), squads: 0);
        Squad heir = Squad.Fresh(Content, campaign.State.TakeId(), Captain, level: 1);
        others.Squads.AddRange([heir, .. Enumerable.Range(0, 5).Select(_ => NewRiders())]);
        campaign.State.Armies[0].Squads.AddRange([NewRiders(), NewRiders()]);

        Goods champion = Content.Units[Captain].Needs;
        Goods Needed(int riders) => Content.Units[Riders].Needs.Each(amount => amount * riders);
        static Goods Less(Goods goods) => goods.Each(amount => amount - FixedMath.ApplyBasisPoints(amount, Content.Rules.Lord.Relief));
        Assert.Equal(Less(Needed(2)) + Needed(5) + champion, campaign.NeedsOf(0));

        campaign.State.Players[0].Lord = null;
        Assert.Equal(Needed(7) + champion + champion, campaign.NeedsOf(0));
        campaign.Execute(new PromoteLord(heir.Id));
        Assert.Equal(Needed(2) + Less(Needed(5)) + champion, campaign.NeedsOf(0));

        Squad NewRiders() => Squad.Fresh(Content, campaign.State.TakeId(), Riders, level: 1);
    }

    [Fact]
    public void A_lord_learns_faster_than_other_champions()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec(Captain), new SquadSpec(Captain), new SquadSpec(Riders, 5)], [new SquadSpec("base:goblin")], distance: 6);
        Campaign campaign = CampaignTests.Start(map);
        Army army = campaign.State.Armies[0];
        campaign.Execute(new MoveArmy(army.Id, campaign.State.Armies[1].Position));
        int each = campaign.Execute(new FightAutomatically()).Events.OfType<BattleResolved>().Single().AttackerExperience;
        Assert.Equal(army.Squads[0].Id, campaign.State.Players[0].Lord);
        Assert.Equal((each + FixedMath.ApplyBasisPoints(each, Content.Rules.Lord.Experience), each), (army.Squads[0].Experience, army.Squads[1].Experience));
    }

    /// <summary>Those who wait for this news get it in their own turn, and by then there can be a new lord.</summary>
    [Fact]
    public void The_plan_of_a_map_remembers_that_a_lord_has_fallen()
    {
        MapEvent news = new("news", "News", 1, 1, new EventCause(Player: 1, Fallen: 0), new EventEffect("Their lord is dead."));
        Campaign campaign = AgainstOgres([], "order", news);
        Army others = CampaignTests.Reinforcement(campaign, new GridPoint(32, 32), squads: 0);
        others.Squads.Add(Squad.Fresh(Content, campaign.State.TakeId(), Captain, level: 1));
        LoseTheLord(campaign);
        Assert.True(campaign.Execute(new PromoteLord(others.Squads[0].Id)).IsDone);
        Assert.Contains(new EventHappened(1, "news"), campaign.Execute(new EndTurn()).Events);
    }

    [Fact]
    public void The_computer_promotes_its_strongest_champion_at_once()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec(Captain), new SquadSpec(Captain, 4), new SquadSpec(Captain, 2)], [new SquadSpec("base:warlord")], distance: 24);
        Campaign campaign = map.StartCampaign(Content, seed: 1, humanStart: null);
        campaign.State.Players[0].Lord = null;
        Assert.Equal(new LordPromoted(0, campaign.State.Armies[0].Squads[1].Id), CampaignAi.Step(campaign)[0]);
    }

    /// <summary>It would rather build with that much gold. Without a lord it takes a hero, who becomes lord at once.</summary>
    [Fact]
    public void The_computer_without_an_army_recruits_one_before_anything_else()
    {
        Campaign campaign = WithLastTown(Content with { Rules = Content.Rules with { Opponent = Content.Rules.Opponent with { BuildingOdds = FixedMath.Whole } } });
        campaign.State.Players[1].Gold = 10_000;
        campaign.Execute(new EndTurn());
        Assert.Equal(1, campaign.State.ActivePlayer);
        SquadRecruited recruited = Assert.IsType<SquadRecruited>(CampaignAi.Step(campaign)[0]);
        Assert.Equal(UnitRole.Champion, Content.Units[recruited.Unit].Role);
        Assert.Equal(new LordPromoted(1, recruited.Squad), CampaignAi.Step(campaign)[0]);
        Assert.IsType<BuildingBegan>(CampaignAi.Step(campaign)[0]);
    }

    private static Campaign AgainstOgres(params MapSite[] sites) => AgainstOgres(sites, "order");

    /// <summary>
    /// The first player, who has only their lord, can attack ogres whom nobody could beat alone. In the south lives a third
    /// faction that has nothing to do with them.
    /// </summary>
    /// <param name="south">The faith of the third one. All towns close to them belong to their people.</param>
    private static Campaign AgainstOgres(IReadOnlyList<MapSite> sites, string south, params MapEvent[] events)
    {
        MapFile map = CampaignTests.Duel([new SquadSpec(Captain)], [.. Enumerable.Repeat(new SquadSpec("base:ogre", 5), 6)], distance: 6);
        FactionDef third = map.Starts[0].Faction with { Id = "test:third", Name = "Third", Faith = $"base:{south}", Culture = "base:celtic" };
        return CampaignTests.Start(map with { Starts = [.. map.Starts, new MapStart(third, 28, 28, [new SquadSpec("base:wolf")])], Sites = sites, Events = events });
    }

    private static IReadOnlyList<CampaignEvent> LoseTheLord(Campaign campaign)
    {
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, campaign.State.Armies[1].Position)).IsDone);
        return CampaignTests.FightToTheEnd(campaign, Battle.Attacker).Events;
    }

    /// <summary>The second player has nothing left but an open town of their own people. The army of the first one stands four tiles south of it.</summary>
    private static Campaign WithLastTown(GameContent? content = null)
    {
        MapFile map = CampaignTests.Duel([new SquadSpec(Captain)], [new SquadSpec("base:warlord")], distance: 24) with
        {
            Sites = [new MapSite("last", "base:capital", "Last town", 28, 10, 0, [])],
        };
        Campaign campaign = map.StartCampaign((content ?? Content) with { Places = TestContent.WithoutHomes.Places }, seed: 1, humanStart: null);
        campaign.State.Sites[0].Owner = 1;
        campaign.State.Armies[0].Position = new GridPoint(28, 14);
        campaign.State.Armies.RemoveAt(1);
        campaign.State.Players[1].Lord = null;
        return campaign;
    }
}
