using System.Collections.Frozen;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Campaign rules, played on small maps with the real content.</summary>
public class CampaignTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly FactionDef Order = Content.Factions["base:order"];
    private static readonly FactionDef Chaos = Content.Factions["base:chaos"];

    [Fact]
    public void An_army_walks_as_far_as_its_movement_allows()
    {
        Campaign campaign = Start(Map());
        Army army = campaign.State.Armies[0];
        TravelPlan plan = campaign.PlanTravel(army, new GridPoint(2, 12))!;
        int stepCost = Content.Terrains["base:grass"].MoveCost;
        int steps = Content.Units[army.Squads[0].Unit].March / stepCost;
        Assert.Equal(steps, plan.ReachableSteps);
        Assert.True(campaign.Execute(new MoveArmy(army.Id, new GridPoint(2, 12))).IsDone);
        Assert.Equal(plan.Path.Steps[steps - 1].Point, army.Position);
        Assert.InRange(Campaign.MovementLeft(army.Squads), 0, stepCost - 1);
        Assert.Equal("refusal.no-movement", campaign.Execute(new MoveArmy(army.Id, new GridPoint(2, 12))).Refusal);
    }

    [Fact]
    public void A_rested_army_can_always_take_one_step()
    {
        MapFile map = Map() with { Legend = new Dictionary<string, string> { ["."] = "base:mountain" } };
        GameContent slow = Content with { Terrains = Content.Terrains.Values.Select(terrain => terrain with { MoveCost = 1000 }).ToFrozenDictionary(terrain => terrain.Id) };
        Campaign campaign = map.StartCampaign(slow, 1, humanStart: 0);
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, new GridPoint(3, 2))).IsDone);
        Assert.Equal(new GridPoint(3, 2), campaign.State.Armies[0].Position);
    }

    [Fact]
    public void Winning_at_a_site_gives_experience_loot_and_the_site()
    {
        Campaign campaign = Start(Map(new MapSite("camp", "base:bandit-camp", "Camp", 4, 2, 150, [new SquadSpec("base:bandit")])));
        Army army = campaign.State.Armies[0];
        Assert.True(campaign.Execute(new MoveArmy(army.Id, new GridPoint(4, 2))).IsDone);
        Assert.NotNull(campaign.State.Pending);
        Assert.Equal("refusal.battle-pending", campaign.Execute(new EndTurn()).Refusal);

        BattleResolved result = Assert.Single(campaign.Execute(new FightAutomatically()).Events.OfType<BattleResolved>());
        Assert.Equal(BattleOutcome.AttackerWins, result.Outcome);
        Assert.Equal(Content.Rules.StartingGold + 150, campaign.State.Players[0].Gold);
        Assert.Equal(new GridPoint(4, 2), army.Position);
        Assert.Equal(0, campaign.State.Sites[0].Owner);
        Assert.All(army.Squads, squad => Assert.Equal(result.AttackerExperience, squad.Experience));
        Assert.True(result.AttackerExperience > 0);
    }

    [Fact]
    public void A_fought_battle_and_an_automatic_one_give_the_same_result()
    {
        MapFile map = Map(new MapSite("camp", "base:bandit-camp", "Camp", 4, 2, 150, [new SquadSpec("base:cave-troll"), new SquadSpec("base:wolf")]));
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
        Campaign campaign = Start(Map(new MapSite("camp", "base:bandit-camp", "Camp", 4, 2, 150, [new SquadSpec("base:cave-troll")])));
        Army army = campaign.State.Armies[0];
        campaign.Execute(new MoveArmy(army.Id, new GridPoint(4, 2)));
        GridPoint beside = army.Position;
        FightWithRetreat(campaign, Battle.Attacker);
        Assert.Equal(beside, army.Position);
        Assert.Equal(0, Campaign.MovementLeft(army.Squads));
        Assert.Equal(Player.Nobody, campaign.State.Sites[0].Owner);
    }

    [Fact]
    public void Defenders_learn_from_the_losses_of_the_attacker()
    {
        Campaign campaign = Start(Duel([new SquadSpec("base:light-infantry")], [.. Enumerable.Repeat(new SquadSpec("base:ogre"), 3)], distance: 3));
        campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, campaign.State.Armies[1].Position));
        BattleResolved result = Assert.Single(campaign.Execute(new FightAutomatically()).Events.OfType<BattleResolved>());
        Assert.Equal((0, 1, BattleOutcome.DefenderWins), (result.Attacker, result.Defender, result.Outcome));
        Assert.True(result.DefenderExperience > 0);
        Assert.All(Assert.Single(campaign.State.Armies).Squads, squad => Assert.Equal(result.DefenderExperience, squad.Experience));
    }

    /// <summary>It used to be possible to flee onto an island that nobody can leave again.</summary>
    [Fact]
    public void A_beaten_army_does_not_flee_across_a_closed_corner()
    {
        MapFile map = Duel([new SquadSpec("base:light-cavalry")], [new SquadSpec("base:wolf-rider")], distance: 3);
        char[][] rows = [.. map.Rows.Select(row => row.ToCharArray())];
        rows[1][5] = rows[2][6] = '~';
        Campaign campaign = Start(map with { Rows = [.. rows.Select(row => new string(row))], Legend = new Dictionary<string, string>(map.Legend) { ["~"] = "base:sea" } });
        Army fleeing = campaign.State.Armies[1];
        campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, fleeing.Position));
        FightWithRetreat(campaign, Battle.Defender);
        Assert.Contains(fleeing, campaign.State.Armies);
        Assert.Equal(new GridPoint(5, 3), fleeing.Position);
    }

    [Fact]
    public void A_wounded_squad_heals_and_its_fallen_return()
    {
        Campaign campaign = Start(Map());
        Squad squad = campaign.State.Armies[0].Squads[0];
        int[] full = [.. squad.FigureHealth];
        squad.FigureHealth.RemoveRange(1, full.Length - 1);
        squad.FigureHealth[0] = 10;
        for (int turn = 0; turn < 8; turn++)
        {
            PlayRound(campaign);
        }

        Assert.Equal(full, squad.FigureHealth);
    }

    /// <summary>Otherwise any site could be worn down bit by bit, with a rest after every raid.</summary>
    [Fact]
    public void The_guards_of_a_site_heal_too()
    {
        Campaign campaign = Start(Map(new MapSite("camp", "base:bandit-camp", "Camp", 4, 2, 150, [new SquadSpec("base:cave-troll"), new SquadSpec("base:wolf")])));
        List<Squad> guards = campaign.State.Sites[0].Guards;
        int[][] full = [.. guards.Select(squad => squad.FigureHealth.ToArray())];
        guards.ForEach(squad => squad.FigureHealth[0] = 1);
        guards[1].FigureHealth.RemoveRange(1, guards[1].FigureHealth.Count - 1);
        for (int turn = 0; turn < 8; turn++)
        {
            PlayRound(campaign);
        }

        Assert.Equal(full, guards.Select(squad => squad.FigureHealth.ToArray()));
    }

    /// <summary>Two armies can never stand on one tile. So nobody attacks from where a friend stands.</summary>
    [Fact]
    public void An_army_goes_around_a_friendly_one_to_attack()
    {
        Campaign campaign = Start(Duel([new SquadSpec("base:light-cavalry")], [new SquadSpec("base:goblin")], distance: 5));
        (Army army, Army enemy) = (campaign.State.Armies[0], campaign.State.Armies[1]);
        Army friend = Reinforcement(campaign, new GridPoint(6, 2), squads: 1);
        Assert.True(campaign.Execute(new MoveArmy(army.Id, enemy.Position)).IsDone);
        Assert.Equal(new PendingBattle(army.Id, enemy.Position), campaign.State.Pending);
        Assert.True(campaign.Map.Grid.AreAdjacent(army.Position, enemy.Position));
        Assert.NotEqual(friend.Position, army.Position);
    }

    [Fact]
    public void An_army_waits_behind_a_friendly_one_that_stands_in_a_pass()
    {
        string sea = new('~', 24);
        MapFile pass = Duel([new SquadSpec("base:light-cavalry")], [new SquadSpec("base:goblin")], distance: 5) with
        {
            Legend = new Dictionary<string, string> { ["."] = "base:grass", ["~"] = "base:sea" },
            Rows = [sea, sea, new string('.', 24), .. Enumerable.Repeat(sea, 21)],
        };
        Campaign campaign = Start(pass);
        Army army = campaign.State.Armies[0];
        Army friend = Reinforcement(campaign, new GridPoint(6, 2), squads: 1);
        campaign.Execute(new MoveArmy(army.Id, new GridPoint(7, 2)));
        Assert.Null(campaign.State.Pending);
        Assert.Equal((new GridPoint(5, 2), new GridPoint(6, 2)), (army.Position, friend.Position));
        Assert.Equal("refusal.no-movement", campaign.Execute(new MoveArmy(army.Id, new GridPoint(7, 2))).Refusal);
    }

    /// <summary>Leaving a battle at once costs nothing, so otherwise a lord could run for ever.</summary>
    [Fact]
    public void An_army_gets_away_only_once_between_two_turns_of_its_own()
    {
        MapFile map = Duel([.. Enumerable.Repeat(new SquadSpec("base:light-cavalry", 5), 6)], [new SquadSpec("base:warlord"), new SquadSpec("base:goblin")], distance: 2);
        Campaign campaign = Start(map);
        (Army hunter, Army lord) = (campaign.State.Armies[0], campaign.State.Armies[1]);
        Hunt(canFlee: true);
        Assert.True(lord.HasFled);
        PlayRound(campaign);
        Hunt(canFlee: true);
        Assert.Null(campaign.State.Winner);
        Hunt(canFlee: false);
        Assert.Equal(0, campaign.State.Winner);

        void Hunt(bool canFlee)
        {
            Assert.True(campaign.Execute(new MoveArmy(hunter.Id, lord.Position)).IsDone);
            Assert.Equal((true, canFlee), (campaign.CanFlee(Battle.Attacker), campaign.CanFlee(Battle.Defender)));
            FightWithRetreat(campaign, Battle.Defender);
        }
    }

    [Fact]
    public void Losing_the_only_army_loses_the_game()
    {
        Campaign campaign = Start(Duel([.. Enumerable.Repeat(new SquadSpec("base:light-cavalry", 5), 6)], [new SquadSpec("base:goblin")], distance: 3));
        campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, new GridPoint(5, 2)));
        CommandResult result = campaign.Execute(new FightAutomatically());
        Assert.Contains(new CampaignEnded(0), result.Events);
        Assert.Equal("refusal.game-over", campaign.Execute(new EndTurn()).Refusal);
    }

    /// <summary>All blows of a moment land together, so this happens whenever both champions are nearly dead and neither parries.</summary>
    [Fact]
    public void When_the_last_two_armies_destroy_each_other_the_game_is_a_draw()
    {
        GameContent nobodyParries = Content with { Rules = Content.Rules with { MostAvoidance = 0 } };
        Campaign campaign = Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord")], distance: 3).StartCampaign(nobodyParries, 1, humanStart: 0);
        campaign.State.Armies.ForEach(army => army.Squads[0].FigureHealth[0] = 1);
        campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, campaign.State.Armies[1].Position));
        CommandResult result = campaign.Execute(new FightAutomatically());
        Assert.Contains(new CampaignEnded(Player.Nobody), result.Events);
        Assert.Empty(campaign.State.Armies);
        Assert.Equal("refusal.game-over", campaign.Execute(new EndTurn()).Refusal);
    }

    [Fact]
    public void Computer_players_open_the_game_when_the_human_comes_later()
    {
        Campaign campaign = Map().StartCampaign(Content, 1, humanStart: 1);
        Assert.NotEmpty(PlayOthers(campaign));
        Assert.Equal(1, campaign.State.ActivePlayer);
        Assert.Empty(PlayOthers(campaign));
    }

    /// <summary>Both lords cost the same. The computer wants to have at least 90% of the strength of its rival.</summary>
    [Fact]
    public void Wounds_count_when_the_computer_decides_about_an_attack()
    {
        Campaign campaign = Start(Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord")], distance: 3));
        campaign.State.Players[1].Gold = 10_000;
        Squad lord = campaign.State.Armies[1].Squads[0];
        int full = lord.FigureHealth[0];
        lord.FigureHealth[0] = full * 2 / 5;
        for (int night = 0; campaign.State.Pending is null && night < 10; night++)
        {
            campaign.Execute(new EndTurn());
            PlayOthers(campaign);
        }

        Assert.NotNull(campaign.State.Pending);
        Assert.InRange(lord.FigureHealth[0], full * 9 / 10, full);
    }

    /// <summary>It could still take a step towards the other camp, but that would lead away from the closer one.</summary>
    [Theory]
    [InlineData(141, true)]
    [InlineData(140, false)]
    public void A_tired_computer_army_waits_for_the_next_day(int movement, bool marches)
    {
        SquadSpec[] guards = [new("base:bandit")];
        MapFile map = Map(new MapSite("near", "base:bandit-camp", "Camp", 5, 5, 50, guards), new MapSite("far", "base:bandit-camp", "Camp", 2, 8, 50, guards));
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Squads = [.. Enumerable.Repeat(new SquadSpec("base:heavy-infantry"), 4)] }, map.Starts[1]] })
            .StartCampaign(Content, 1, humanStart: 1);
        Army army = campaign.State.Armies[0];
        army.Squads.ForEach(squad => squad.Movement = movement);
        CampaignCommand expected = marches ? new MoveArmy(army.Id, new GridPoint(3, 3)) : new EndTurn();
        Assert.Equal(expected, CampaignAi.Decide(campaign.ViewOf(0)));
    }

    [Fact]
    public void The_computer_dares_an_even_fight_with_a_rival_but_not_with_guards()
    {
        SquadSpec[] ogres = [.. Enumerable.Repeat(new SquadSpec("base:ogre"), 3)];
        Campaign rivals = Start(Duel(ogres, ogres, distance: 3));
        rivals.Execute(new EndTurn());
        PlayOthers(rivals);
        Assert.NotNull(rivals.State.Pending);

        MapFile camp = Duel([.. ogres, .. ogres], ogres, distance: 10) with { Sites = [new MapSite("camp", "base:bandit-camp", "Camp", 14, 2, 150, ogres)] };
        Campaign guarded = Start(camp);
        guarded.Execute(new EndTurn());
        PlayOthers(guarded);
        Assert.Null(guarded.State.Pending);
        Assert.Equal((2, 0), (guarded.State.Turn, guarded.State.BattleCount));
    }

    [Fact]
    public void A_human_answers_an_attack_before_the_computer_goes_on()
    {
        Campaign campaign = Start(Duel([.. Enumerable.Repeat(new SquadSpec("base:light-infantry"), 4)], [.. Enumerable.Repeat(new SquadSpec("base:ogre"), 6)], distance: 6));
        Army attacked = campaign.State.Armies[0];
        campaign.Execute(new EndTurn());
        PlayOthers(campaign);
        Assert.Equal(attacked.Position, campaign.State.Pending?.Target);
        Assert.Empty(PlayOthers(campaign));

        GridPoint before = attacked.Position;
        FightWithRetreat(campaign, Battle.Defender);
        Assert.NotEqual(before, attacked.Position);
        Assert.Equal(1, campaign.State.ActivePlayer);
        PlayOthers(campaign);
        Assert.Equal(0, campaign.State.ActivePlayer);
    }

    /// <summary>Two computer players can hold each other off for ever. Nobody should have to watch that.</summary>
    [Fact]
    public void Computer_players_stop_when_the_last_human_is_defeated()
    {
        MapFile map = Duel([new SquadSpec("base:light-infantry")], [.. Enumerable.Repeat(new SquadSpec("base:ogre"), 6)], distance: 6);
        Campaign campaign = Start(map with { Starts = [.. map.Starts, new MapStart(Order with { Culture = "base:celtic" }, 20, 20, [new SquadSpec("base:wolf")])] });
        campaign.Execute(new EndTurn());
        PlayOthers(campaign);
        Assert.Contains(new PlayerDefeated(0), campaign.Execute(new FightAutomatically()).Events);
        Assert.Null(campaign.State.Winner);
        Assert.Empty(PlayOthers(campaign));
    }

    [Fact]
    public void Computer_players_finish_many_campaigns_without_an_illegal_state()
    {
        MapFile map = MapFile.Load(Path.Combine(Folders.BaseContent, "maps", "first-steps.map.json"), Content);
        for (ulong seed = 0; seed < 10; seed++)
        {
            Campaign campaign = map.StartCampaign(Content, seed, humanStart: null);
            while (campaign.State.Winner is null && campaign.State.Turn < 60)
            {
                int player = campaign.State.ActivePlayer;
                CampaignCommand command = CampaignAi.Decide(player == Player.Nobody ? campaign : campaign.ViewOf(player));
                string? refusal = campaign.Execute(command).Refusal;
                Assert.True(refusal is null, $"Seed {seed}, turn {campaign.State.Turn}, player {player}: {command} was refused: {refusal}");
                if (campaign.State.Pending is not null)
                {
                    continue;
                }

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
            new MapStart(Order, 2, 2, [new SquadSpec("base:heavy-infantry")]),
            new MapStart(Chaos, 14, 14, [new SquadSpec("base:goblin")]),
        ],
        sites);

    /// <summary>Two armies on one row, Order in the west.</summary>
    internal static MapFile Duel(IReadOnlyList<SquadSpec> order, IReadOnlyList<SquadSpec> chaos, int distance) =>
        Map() with { Starts = [new MapStart(Order, 2, 2, order), new MapStart(Chaos, 2 + distance, 2, chaos)] };

    internal static Campaign Start(MapFile map)
    {
        Assert.Empty(map.Check(Content));
        return map.StartCampaign(Content, 1, humanStart: 0);
    }

    /// <summary>Lets the computer go on until a human has something to do.</summary>
    internal static IReadOnlyList<CampaignEvent> PlayOthers(Campaign campaign)
    {
        List<CampaignEvent> events = [];
        while (CampaignAi.IsToMove(campaign))
        {
            events.AddRange(CampaignAi.Step(campaign));
        }

        return events;
    }

    /// <summary>Ends turns until the next round begins, without doing anything else.</summary>
    internal static List<CampaignEvent> PlayRound(Campaign campaign)
    {
        List<CampaignEvent> events = [];
        int turn = campaign.State.Turn;
        while (campaign.State.Turn == turn)
        {
            events.AddRange(campaign.Execute(new EndTurn()).Events);
        }

        return events;
    }

    internal static Army Reinforcement(Campaign campaign, GridPoint position, int squads)
    {
        Army army = new()
        {
            Id = campaign.State.TakeId(),
            Owner = 0,
            Position = position,
            Squads = [.. Enumerable.Range(0, squads).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:light-infantry", 1))],
        };
        campaign.State.Armies.Add(army);
        return army;
    }

    internal static void FightWithRetreat(Campaign campaign, int retreating)
    {
        Battle battle = campaign.CreatePendingBattle();
        foreach (BattleSquad squad in battle.Squads.Where(squad => squad.Side == retreating))
        {
            battle.Give(new BattleCommand(retreating, squad.Index, SquadOrder.Retreat));
        }

        while (!battle.IsOver)
        {
            battle.Step();
        }

        campaign.FinishPendingBattle(battle);
    }
}
