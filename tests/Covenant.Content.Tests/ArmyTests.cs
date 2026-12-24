using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Armies that join, squads that march off on their own, and the order in which they all stand.</summary>
public class ArmyTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    [Fact]
    public void Armies_join_however_large_they_are()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map());
        Army main = campaign.State.Armies[0];
        Army joining = CampaignTests.Reinforcement(campaign, new GridPoint(5, 4), squads: 300);
        Squad last = joining.Squads[^1];
        int[] all = [.. main.Squads.Concat(joining.Squads).Select(squad => squad.Id)];

        Assert.True(March(campaign, joining, joining.Squads.SkipLast(1), main.Position).IsDone);
        Assert.Equal([last], joining.Squads);
        Assert.True(March(campaign, joining, [last], main.Position).IsDone);
        Assert.Equal(all, main.Squads.Select(squad => squad.Id));
        Assert.Equal(main, Assert.Single(campaign.State.Armies, army => army.Owner == 0));
    }

    /// <summary>With an order before the place, a wish beyond the last place, and one for the place where somebody stands already.</summary>
    [Theory]
    [InlineData(3, 0, "3 0 1 2 4")]
    [InlineData(0, 2, "1 2 0 3 4")]
    [InlineData(1, 1000, "0 2 3 4 1")]
    [InlineData(4, -1, "4 0 1 2 3")]
    [InlineData(2, 2, "0 1 2 3 4")]
    public void The_player_arranges_the_order_of_an_army(int moved, int place, string order)
    {
        MapFile map = CampaignTests.Duel([.. Enumerable.Repeat(new SquadSpec("base:archer"), 5)], [new SquadSpec("base:goblin")], distance: 24);
        Campaign campaign = CampaignTests.Start(map);
        Army army = campaign.State.Armies[0];
        Squad[] before = [.. army.Squads];
        army.Squads.ForEach(squad => squad.Movement = 0);
        Assert.True(campaign.Execute(new ArrangeArmy(army.Id, before[moved].Id, place)).IsDone);
        Assert.Equal(order, string.Join(' ', army.Squads.Select(squad => Array.IndexOf(before, squad))));

        // The order is a part of the game, so it is saved with it.
        string file = Path.GetTempFileName();
        SaveFile.Write(file, map, campaign.State);
        Campaign loaded = SaveFile.Load(file, Content).Campaign;
        File.Delete(file);
        Assert.Equal(army.Squads.Select(squad => squad.Id), loaded.FindArmy(army.Id)!.Squads.Select(squad => squad.Id));
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        Assert.Equal(army.Squads.Select(squad => squad.Id), campaign.ViewOf(0).FindArmy(army.Id)!.Squads.Select(squad => squad.Id));
    }

    [Fact]
    public void Only_the_owner_arranges_an_army_and_only_in_their_turn()
    {
        Campaign campaign = WithArmy("base:captain", "base:archer");
        (Army own, Army other) = (campaign.State.Armies[0], campaign.State.Armies[1]);
        Assert.Equal("refusal.not-your-army", campaign.Execute(new ArrangeArmy(other.Id, other.Squads[0].Id, 0)).Refusal);
        Assert.Equal("refusal.not-your-army", campaign.Execute(new ArrangeArmy(own.Id, other.Squads[0].Id, 0)).Refusal);
        Assert.Equal("refusal.not-your-army", campaign.Execute(new ArrangeArmy(1000, own.Squads[0].Id, 0)).Refusal);
        campaign.Execute(new EndTurn());
        Assert.False(campaign.IsHumanTurn);
        Assert.Equal("refusal.not-your-army", campaign.Execute(new ArrangeArmy(own.Id, own.Squads[1].Id, 0)).Refusal);
    }

    /// <summary>That is the last moment in which it matters who stands first.</summary>
    [Fact]
    public void Whoever_attacks_can_still_arrange_their_army_before_the_battle()
    {
        (Campaign campaign, _) = BesideLair(new SquadSpec("base:bandit"));
        Army army = campaign.State.Armies[0];
        (Squad captain, Squad riders) = (army.Squads[0], army.Squads[1]);
        campaign.Execute(new MoveArmy(army.Id, campaign.State.Sites[0].Position));
        Assert.NotNull(campaign.State.Pending);
        Assert.True(campaign.Execute(new ArrangeArmy(army.Id, riders.Id, 0)).IsDone);
        Assert.Equal([riders.Id, captain.Id], campaign.CreatePendingBattle().Squads.Where(squad => squad.Side == Battle.Attacker).Select(squad => squad.SquadId));
        Assert.True(campaign.Execute(new FightAutomatically()).IsDone);
        Assert.Equal([riders, captain], campaign.ArmyAt(campaign.State.Sites[0].Position)!.Squads);
    }

    /// <summary>The player puts the lord last. Squads march off, come back and fight, and nobody passes anybody else on the way.</summary>
    [Fact]
    public void The_order_of_an_army_outlasts_marches_and_a_battle()
    {
        MapFile map = CampaignTests.Duel(
            [new SquadSpec("base:captain"), .. Enumerable.Repeat(new SquadSpec("base:light-cavalry", 5), 5)], [new SquadSpec("base:goblin")], distance: 24) with
        {
            Sites = [new MapSite("lair", "base:bandit-camp", "Lair", 5, 4, 0, [new SquadSpec("base:bandit")])],
        };
        Campaign campaign = CampaignTests.Start(map);
        Army army = campaign.State.Armies[0];
        Squad[] squads = [.. army.Squads];
        campaign.State.Players[0].Lord = squads[0].Id;
        campaign.Execute(new ArrangeArmy(army.Id, squads[0].Id, squads.Length - 1));
        campaign.Execute(new ArrangeArmy(army.Id, squads[4].Id, 0));
        Assert.Equal("4 1 2 3 5 0", Order(army));

        // Those who leave keep their order, and so do those who stay. Whoever comes back stands at the end.
        GridPoint home = army.Position;
        CommandResult result = March(campaign, army, [squads[0], squads[4], squads[2]], new GridPoint(4, 5));
        Army part = campaign.FindArmy(Assert.Single(result.Events.OfType<ArmySplit>()).Part)!;
        Assert.Equal(("4 2 0", "1 3 5"), (Order(part), Order(army)));
        March(campaign, part, part.Squads, home);
        army = Assert.Single(campaign.State.Armies, other => other.Owner == 0);
        Assert.Equal("1 3 5 4 2 0", Order(army));

        campaign.Execute(new ArrangeArmy(army.Id, squads[2].Id, 1));
        campaign.Execute(new MoveArmy(army.Id, campaign.State.Sites[0].Position));

        // Only four of them have room in the lair at once. The others wait, in the same order.
        Battle battle = campaign.CreatePendingBattle();
        int[] attackers = [.. battle.Squads.Where(squad => squad.Side == Battle.Attacker).Select(squad => squad.SquadId), .. battle.Waiting(Battle.Attacker).Select(squad => squad.SquadId)];
        Assert.Equal([.. army.Squads.Select(squad => squad.Id)], attackers);
        Assert.True(campaign.Execute(new FightAutomatically()).IsDone);
        Assert.Equal(0, campaign.State.Sites[0].Owner);
        Assert.Equal("1 2 3 5 4 0", Order(campaign.ArmyAt(campaign.State.Sites[0].Position)!));

        string Order(Army of) => string.Join(' ', of.Squads.Select(squad => Array.IndexOf(squads, squad)));
    }

    [Fact]
    public void Squads_that_march_off_leave_the_slower_ones_behind()
    {
        Campaign campaign = WithArmy("base:captain", "base:heavy-infantry", "base:light-cavalry");
        Army army = campaign.State.Armies[0];
        Squad rider = army.Squads[2];
        GridPoint far = new(4, 24);
        Assert.Equal(Content.Units["base:heavy-infantry"].March, campaign.FullMovement(army.Squads));
        int together = campaign.PlanTravel(army, far)!.ReachableSteps;

        CommandResult result = March(campaign, army, [rider], far);
        Army riders = campaign.FindArmy(Assert.Single(result.Events.OfType<ArmySplit>()).Part)!;
        Assert.Equal([rider], riders.Squads);
        Assert.True(riders.Position.Y - army.Position.Y > together);
        Assert.Equal((new GridPoint(4, 4), 2), (army.Position, army.Squads.Count));
        Assert.Equal(campaign.FullMovement(army.Squads), Campaign.MovementLeft(army.Squads));
    }

    [Fact]
    public void The_stages_of_a_way_say_where_an_army_is_at_the_end_of_each_turn()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map());
        Army army = campaign.State.Armies[0];
        GridPoint far = new(4, 24);
        TravelPlan plan = campaign.PlanTravel(army, far)!;
        IReadOnlyList<int> stages = campaign.StagesOf(plan, army.Squads);
        Assert.True(stages.Count > 1);
        Assert.Equal((plan.ReachableSteps, plan.Path.Steps.Count), (stages[0], stages[^1]));
        foreach (int steps in stages)
        {
            Assert.True(campaign.Execute(new MoveArmy(army.Id, far)).IsDone);
            Assert.Equal(plan.Path.Steps[steps - 1].Point, army.Position);
            foreach (Squad squad in army.Squads)
            {
                squad.Movement = Content.Units[squad.Unit].March;
            }
        }
    }

    /// <summary>Otherwise riders could pass from one army to the next and cross the world in a turn.</summary>
    [Fact]
    public void Changing_armies_gives_no_movement_back()
    {
        Campaign campaign = WithArmy("base:light-cavalry");
        Army army = campaign.State.Armies[0];
        Squad rider = army.Squads[0];
        Army host = CampaignTests.Reinforcement(campaign, new GridPoint(4, 10), squads: 1);
        campaign.Execute(new MoveArmy(army.Id, host.Position));
        int left = rider.Movement;
        Assert.Contains(rider, host.Squads);
        Assert.InRange(left, 1, Content.Units[rider.Unit].March - 1);

        TravelPlan plan = campaign.PlanTravel(host, new GridPoint(4, 24), [rider])!;
        Assert.True(plan.Path.Steps.Take(plan.ReachableSteps).Sum(step => step.Cost) <= left);
        March(campaign, host, [rider], new GridPoint(4, 24));
        Assert.True(rider.Movement < left);
    }

    [Fact]
    public void Squads_that_attack_in_vain_return_to_those_they_left()
    {
        (Campaign campaign, MapFile map) = BesideLair([.. Enumerable.Repeat(new SquadSpec("base:cave-troll", 5), 3)]);
        Army army = campaign.State.Armies[0];
        Squad[] everyone = [.. army.Squads];
        GridPoint lair = campaign.State.Sites[0].Position;
        March(campaign, army, [everyone[1]], lair);
        Assert.Equal(2, campaign.State.Armies.Count(other => other.Position == army.Position));

        // A game can also be saved right now, while the two groups still stand side by side.
        string file = Path.GetTempFileName();
        SaveFile.Write(file, map, campaign.State);
        Assert.Equal(campaign.State.Hash(), SaveFile.Load(file, Content).Campaign.State.Hash());
        File.Delete(file);

        CampaignTests.FightWithRetreat(campaign, Battle.Attacker);
        Assert.Equal(everyone, army.Squads);
        Assert.Equal(army, Assert.Single(campaign.State.Armies, other => other.Owner == 0));
        Assert.Equal(0, everyone[1].Movement);
        Assert.Equal(Content.Units[everyone[0].Unit].March, everyone[0].Movement);
    }

    [Fact]
    public void Squads_that_win_move_in_alone()
    {
        (Campaign campaign, _) = BesideLair(new SquadSpec("base:bandit"));
        Army army = campaign.State.Armies[0];
        Squad[] everyone = [.. army.Squads];
        Site lair = campaign.State.Sites[0];
        March(campaign, army, [everyone[1]], lair.Position);
        campaign.Execute(new FightAutomatically());
        Assert.Equal(0, lair.Owner);
        Assert.Equal([everyone[1]], campaign.ArmyAt(lair.Position)!.Squads);
        Assert.Equal([everyone[0]], army.Squads);
    }

    [Fact]
    public void Somebody_has_to_march()
    {
        Campaign campaign = WithArmy("base:captain", "base:archer");
        Army army = campaign.State.Armies[0];
        int[] strangers = [.. campaign.State.Armies[1].Squads.Select(squad => squad.Id)];
        Assert.Equal("refusal.nobody-marches", campaign.Execute(new MoveArmy(army.Id, new GridPoint(6, 4), [])).Refusal);
        Assert.Equal("refusal.nobody-marches", campaign.Execute(new MoveArmy(army.Id, new GridPoint(6, 4), strangers)).Refusal);
    }

    private static CommandResult March(Campaign campaign, Army army, IEnumerable<Squad> squads, GridPoint to) =>
        campaign.Execute(new MoveArmy(army.Id, to, [.. squads.Select(squad => squad.Id)]));

    /// <summary>The player's army stands at (4, 4), far away from everyone.</summary>
    private static Campaign WithArmy(params string[] units) =>
        CampaignTests.Start(CampaignTests.Duel([.. units.Select(unit => new SquadSpec(unit))], [new SquadSpec("base:goblin")], distance: 24));

    /// <summary>A captain and a squad of heavy cavalry, with a guarded lair right next to them.</summary>
    private static (Campaign Campaign, MapFile Map) BesideLair(params SquadSpec[] guards)
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain"), new SquadSpec("base:heavy-cavalry", 5)], [new SquadSpec("base:goblin")], distance: 24) with
        {
            Sites = [new MapSite("lair", "base:bandit-camp", "Lair", 5, 4, 0, guards)],
        };
        return (CampaignTests.Start(map), map);
    }
}
