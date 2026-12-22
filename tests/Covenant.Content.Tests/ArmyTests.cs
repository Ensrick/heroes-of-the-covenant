using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Armies that join, and squads that march off on their own.</summary>
public class ArmyTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    [Fact]
    public void Armies_join_if_everyone_fits()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map());
        Army main = campaign.State.Armies[0];
        int room = Content.Rules.ArmyMaximumSquads - main.Squads.Count;
        Army joining = CampaignTests.Reinforcement(campaign, new GridPoint(5, 4), squads: room + 1);

        // One too many. That is said before anyone spends movement.
        Assert.Equal("refusal.army-full", campaign.Execute(new MoveArmy(joining.Id, main.Position)).Refusal);
        Assert.Equal(campaign.FullMovement(joining.Squads), Campaign.MovementLeft(joining.Squads));

        Assert.True(March(campaign, joining, joining.Squads.Take(room), main.Position).IsDone);
        Assert.Equal(Content.Rules.ArmyMaximumSquads, main.Squads.Count);
        Assert.Single(joining.Squads);
        Assert.Equal([main, joining], campaign.State.Armies.Where(army => army.Owner == 0));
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
