using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Campaign rules, played on small maps with the real content.</summary>
public class CampaignTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    [Fact]
    public void An_army_walks_as_far_as_its_movement_allows()
    {
        Campaign campaign = Start(Map());
        Army army = campaign.State.Armies[0];
        TravelPlan plan = campaign.PlanTravel(army, new GridPoint(2, 12))!;
        Assert.Equal(6, plan.ReachableSteps);
        Assert.True(campaign.Execute(new MoveArmy(army.Id, new GridPoint(2, 12))).IsDone);
        Assert.Equal(plan.Path.Steps[5].Point, army.Position);
        Assert.Equal(0, army.Movement);
        Assert.Equal("refusal.no-movement", campaign.Execute(new MoveArmy(army.Id, new GridPoint(2, 12))).Refusal);
    }

    [Fact]
    public void A_rested_army_can_always_take_one_step()
    {
        MapFile map = Map() with { Legend = new Dictionary<string, string> { ["."] = "base:mountain" } };
        GameContent slow = new(
            Content.Rules, Content.Faiths.Values, Content.Terrains.Values.Select(terrain => terrain with { MoveCost = 1000 }), Content.Units.Values, Content.Lairs.Values);
        Campaign campaign = map.StartCampaign(slow, 1, "base:order");
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, new GridPoint(3, 2))).IsDone);
        Assert.Equal(new GridPoint(3, 2), campaign.State.Armies[0].Position);
    }

    [Fact]
    public void Winning_at_a_site_gives_experience_loot_and_the_site()
    {
        Campaign campaign = Start(Map(new MapSite("camp", "Camp", 4, 2, 150, [new SquadSpec("base:bandit")])));
        Army army = campaign.State.Armies[0];
        Assert.True(campaign.Execute(new MoveArmy(army.Id, new GridPoint(4, 2))).IsDone);
        Assert.NotNull(campaign.State.Pending);
        Assert.Equal("refusal.battle-pending", campaign.Execute(new EndTurn()).Refusal);

        BattleResolved result = Assert.Single(campaign.Execute(new FightAutomatically()).Events.OfType<BattleResolved>());
        Assert.Equal(BattleOutcome.AttackerWins, result.Outcome);
        Assert.Equal(150, campaign.State.Players[0].Gold);
        Assert.Equal(new GridPoint(4, 2), army.Position);
        Assert.Equal(0, campaign.State.Sites[0].Owner);
        Assert.All(army.Squads, squad => Assert.Equal(result.ExperienceEach, squad.Experience));
        Assert.True(result.ExperienceEach > 0);
    }

    [Fact]
    public void A_fought_battle_and_an_automatic_one_give_the_same_result()
    {
        MapFile map = Map(new MapSite("camp", "Camp", 4, 2, 150, [new SquadSpec("base:cave-troll"), new SquadSpec("base:wolf")]));
        Campaign automatic = Start(map);
        Campaign watched = Start(map);
        foreach (Campaign campaign in (Campaign[])[automatic, watched])
        {
            campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, new GridPoint(4, 2)));
        }

        automatic.Execute(new FightAutomatically());
        Battle battle = watched.CreatePendingBattle();
        BattleAi.PlayOut(battle);
        watched.FinishPendingBattle(battle);
        Assert.Equal(automatic.State.Hash(), watched.State.Hash());
    }

    [Fact]
    public void Retreating_keeps_the_army_but_not_the_site()
    {
        Campaign campaign = Start(Map(new MapSite("camp", "Camp", 4, 2, 150, [new SquadSpec("base:cave-troll")])));
        Army army = campaign.State.Armies[0];
        campaign.Execute(new MoveArmy(army.Id, new GridPoint(4, 2)));
        GridPoint beside = army.Position;
        Battle battle = campaign.CreatePendingBattle();
        foreach (BattleSquad squad in battle.Squads.Where(squad => squad.Side == Battle.Attacker))
        {
            battle.Give(new BattleCommand(Battle.Attacker, squad.Index, SquadOrder.Retreat));
        }

        while (!battle.IsOver)
        {
            battle.Step();
        }

        campaign.FinishPendingBattle(battle);
        Assert.Equal(beside, army.Position);
        Assert.Equal(0, army.Movement);
        Assert.Equal(Player.Nobody, campaign.State.Sites[0].Owner);
    }

    [Fact]
    public void A_wounded_squad_heals_and_its_fallen_return()
    {
        Campaign campaign = Start(Map());
        Squad squad = campaign.State.Armies[0].Squads[0];
        int full = squad.FigureHealth[0];
        squad.FigureHealth.RemoveRange(1, 3);
        squad.FigureHealth[0] = 10;
        for (int turn = 0; turn < 8; turn++)
        {
            campaign.Execute(new EndTurn());
            campaign.Execute(new EndTurn());
        }

        Assert.Equal([full, full, full, full], squad.FigureHealth);
    }

    [Fact]
    public void Armies_merge_but_never_beyond_the_limit()
    {
        Campaign campaign = Start(Map());
        Army main = campaign.State.Armies[0];
        Army second = Reinforcement(campaign, new GridPoint(3, 2), 2);
        campaign.Execute(new MoveArmy(second.Id, main.Position));
        Assert.Equal(3, main.Squads.Count);
        Assert.DoesNotContain(second, campaign.State.Armies);

        Army third = Reinforcement(campaign, new GridPoint(3, 2), Content.Rules.ArmyMaximumSquads);
        campaign.Execute(new MoveArmy(third.Id, main.Position));
        Assert.Equal(Content.Rules.ArmyMaximumSquads, main.Squads.Count);
        Assert.Equal(3, third.Squads.Count);
        Assert.Equal(new GridPoint(3, 2), third.Position);
    }

    [Fact]
    public void Losing_the_last_army_loses_the_game()
    {
        MapFile map = Map();
        map = map with { Starts = [map.Starts[0] with { Squads = [.. Enumerable.Repeat(new SquadSpec("base:order-knight", 5), 6)] }, map.Starts[1] with { X = 5, Y = 2 }] };
        Campaign campaign = Start(map);
        campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, new GridPoint(5, 2)));
        CommandResult result = campaign.Execute(new FightAutomatically());
        Assert.Contains(new CampaignWon(0), result.Events);
        Assert.Equal("refusal.game-over", campaign.Execute(new EndTurn()).Refusal);
    }

    [Fact]
    public void Computer_players_finish_many_campaigns_without_an_illegal_state()
    {
        MapFile map = MapFile.Load(Path.Combine(Folders.BaseContent, "maps", "first-steps.map.json"), Content);
        for (ulong seed = 0; seed < 10; seed++)
        {
            Campaign campaign = map.StartCampaign(Content, seed, humanFaith: null);
            while (campaign.State.Winner is null && campaign.State.Turn < 60)
            {
                CampaignAi.PlayTurn(campaign);
                Assert.Null(campaign.State.Pending);
                Assert.Equal(campaign.State.Armies.Count, campaign.State.Armies.Select(army => army.Position).Distinct().Count());
                Assert.All(campaign.State.Armies.SelectMany(army => army.Squads), squad => Assert.NotEmpty(squad.FigureHealth));
            }
        }
    }

    internal static MapFile Map(params MapSite[] sites) => new(
        MapFile.CurrentVersion,
        "test:field",
        "Field",
        new Dictionary<string, string> { ["."] = "base:grass" },
        [.. Enumerable.Repeat(new string('.', 24), 24)],
        [
            new MapStart("base:order", 2, 2, [new SquadSpec("base:order-spearman")]),
            new MapStart("base:chaos", 14, 14, [new SquadSpec("base:chaos-goblin")]),
        ],
        sites);

    internal static Campaign Start(MapFile map)
    {
        Assert.Empty(map.Check(Content));
        return map.StartCampaign(Content, 1, "base:order");
    }

    private static Army Reinforcement(Campaign campaign, GridPoint position, int squads)
    {
        Army army = new()
        {
            Id = campaign.State.TakeId(),
            Owner = 0,
            Position = position,
            Movement = 600,
            Squads = [.. Enumerable.Range(0, squads).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:order-spearman", 1))],
        };
        campaign.State.Armies.Add(army);
        return army;
    }
}
