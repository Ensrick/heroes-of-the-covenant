using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Temples and villages, gold, recruiting, and what a lord means to a player.</summary>
public class RealmTests
{
    private const string Cheapest = "base:archer";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly PlaceDef Temple = Content.Places["base:temple"];
    private static readonly GridPoint TemplePosition = new(4, 2);

    /// <summary>The upkeep is a share of the price, whatever the level. Champions cost nothing.</summary>
    [Fact]
    public void Places_pay_and_squads_cost_gold_every_turn()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain"), new SquadSpec(Cheapest), new SquadSpec("base:heavy-cavalry", 5)], [new SquadSpec("base:warlord")], distance: 14);
        Campaign campaign = CampaignTests.Start(map with { Sites = [TempleWith()] });
        campaign.State.Sites[0].Owner = 0;
        int upkeep = Share(Content.Units[Cheapest].Price) + Share(Content.Units["base:heavy-cavalry"].Price);
        Assert.True(upkeep > 0);
        for (int turn = 1; turn <= 3; turn++)
        {
            CampaignTests.PlayRound(campaign);
            Assert.Equal(Content.Rules.StartingGold + (turn * (Temple.Income - upkeep)), campaign.State.Players[0].Gold);
        }

        static int Share(int price) => FixedMath.ApplyBasisPoints(price, Content.Rules.Upkeep);
    }

    /// <summary>The level changes what the same places pay to computer players, and nothing for a human.</summary>
    [Fact]
    public void Only_computer_players_earn_more_or_less_on_another_level()
    {
        Assert.Contains(Content.Rules.Difficulties, level => level.Income < FixedMath.Whole);
        Assert.Contains(Content.Rules.Difficulties, level => level.Income > FixedMath.Whole);
        foreach (DifficultyDef level in Content.Rules.Difficulties)
        {
            Campaign campaign = CampaignTests.Map(TempleWith(), TempleWith() with { Id = "other", X = 8 }).StartCampaign(Content, seed: 1, humanStart: 0, level);
            campaign.State.Sites[0].Owner = 0;
            campaign.State.Sites[1].Owner = 1;
            Assert.Equal((Temple.Income, FixedMath.ApplyBasisPoints(Temple.Income, level.Income)), (campaign.IncomeOf(0), campaign.IncomeOf(1)));

            int before = campaign.State.Players[1].Gold;
            while (campaign.State.Turn < 3)
            {
                campaign.Execute(new EndTurn());
            }

            Assert.Equal(before + campaign.IncomeOf(1) - campaign.UpkeepOf(1), campaign.State.Players[1].Gold);
        }
    }

    /// <summary>Whoever moves second has a first turn that begins, the first player does not.</summary>
    [Fact]
    public void Nobody_pays_in_the_first_turn()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map());
        campaign.Execute(new EndTurn());
        Assert.Equal((1, 1), (campaign.State.Turn, campaign.State.ActivePlayer));
        Assert.All(campaign.State.Players, player => Assert.Equal(Content.Rules.StartingGold, player.Gold));
    }

    [Fact]
    public void Nobody_heals_while_the_gold_does_not_cover_the_upkeep()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map());
        List<int> health = campaign.State.Armies[0].Squads[0].FigureHealth;
        health[0] = 1;
        campaign.State.Players[0].Gold = 1;
        Assert.Contains(new TurnBegan(2, 0, IsPaid: false), CampaignTests.PlayRound(campaign));
        Assert.Equal((0, 1), (campaign.State.Players[0].Gold, health[0]));

        campaign.State.Players[0].Gold = 1000;
        Assert.Contains(new TurnBegan(3, 0, IsPaid: true), CampaignTests.PlayRound(campaign));
        Assert.True(health[0] > 1);
    }

    [Fact]
    public void Squads_heal_faster_at_a_place_of_their_own()
    {
        Campaign campaign = WithTemple("base:ogre");
        Squad inside = campaign.State.Armies[0].Squads[0];
        Squad outside = CampaignTests.Reinforcement(campaign, new GridPoint(8, 8), squads: 1).Squads[0];
        Assert.Equal(Content.Rules.HealingPerTurn, HealingOf(outside));
        Assert.Equal(Content.Rules.HealingPerTurn + Temple.Healing, HealingOf(inside));

        // What one night brings back, as a share of full health.
        int HealingOf(Squad squad)
        {
            int full = squad.FigureHealth.Sum();
            squad.FigureHealth.RemoveRange(1, squad.FigureHealth.Count - 1);
            int before = squad.FigureHealth[0] = 1;
            CampaignTests.PlayRound(campaign);
            return FixedMath.MulDiv(squad.FigureHealth.Sum() - before, FixedMath.Whole, full);
        }
    }

    [Fact]
    public void A_recruit_joins_the_army_at_the_place_or_forms_a_new_one()
    {
        Campaign campaign = WithTemple("base:captain");
        Army army = campaign.State.Armies[0];
        SquadRecruited first = Recruit(campaign);
        Assert.Equal((army.Id, 2), (first.Army, army.Squads.Count));
        Assert.Equal(Content.Rules.StartingGold - Content.Units[Cheapest].Price, campaign.State.Players[0].Gold);

        CampaignTests.PlayRound(campaign);
        campaign.Execute(new MoveArmy(army.Id, new GridPoint(6, 2)));
        Army second = campaign.FindArmy(Recruit(campaign).Army)!;
        Assert.NotSame(army, second);
        Assert.Equal((0, TemplePosition), (second.Owner, second.Position));

        // It can march at once, here to the others.
        Assert.True(campaign.Execute(new MoveArmy(second.Id, army.Position)).IsDone);
        Assert.Equal(3, army.Squads.Count);
    }

    [Fact]
    public void Recruiting_is_refused_with_a_reason()
    {
        Campaign campaign = WithTemple("base:captain");
        Player player = campaign.State.Players[0];
        Refuse("refusal.not-for-hire", "base:ogre");
        Refuse("refusal.not-for-hire", "base:nobody");
        Assert.Equal("refusal.not-your-place", campaign.Execute(new RecruitSquad("nowhere", Cheapest)).Refusal);

        player.Gold = Content.Units[Cheapest].Price - 1;
        Refuse("refusal.no-gold");
        player.Gold = 10_000;
        Recruit(campaign);
        Refuse("refusal.no-recruits");
        campaign.Execute(new EndTurn());
        Refuse("refusal.not-your-place");

        void Refuse(string reason, string unit = Cheapest)
        {
            ulong before = campaign.State.Hash();
            Assert.Equal(reason, campaign.Execute(new RecruitSquad("temple", unit)).Refusal);
            Assert.Equal(before, campaign.State.Hash());
        }
    }

    /// <summary>Nobody is locked out of a temple because an army has no movement left.</summary>
    [Fact]
    public void Recruits_gather_next_to_a_full_army()
    {
        Campaign campaign = WithTemple("base:captain");
        campaign.State.Players[0].Gold = 10_000;
        Army army = campaign.State.Armies[0];
        while (army.Squads.Count < Content.Rules.ArmyMaximumSquads)
        {
            army.Squads.Add(Squad.Fresh(Content, campaign.State.TakeId(), Cheapest, level: 1));
        }

        army.Squads.ForEach(squad => squad.Movement = 0);

        Army recruits = campaign.FindArmy(Recruit(campaign).Army)!;
        Assert.True(campaign.Map.Grid.AreAdjacent(TemplePosition, recruits.Position));
        Assert.True(campaign.Execute(new MoveArmy(recruits.Id, new GridPoint(8, 8))).IsDone);

        CampaignTests.PlayRound(campaign);
        foreach (GridPoint direction in Torus.Directions)
        {
            CampaignTests.Reinforcement(campaign, campaign.Map.Grid.Offset(TemplePosition, direction), squads: 1);
        }

        Assert.Equal("refusal.army-full", campaign.Execute(new RecruitSquad("temple", Cheapest)).Refusal);
    }

    /// <summary>So an army never stands at a place of somebody else, not even while a battle waits.</summary>
    [Fact]
    public void An_army_takes_every_undefended_place_on_its_way()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord")], distance: 3);
        Campaign campaign = CampaignTests.Start(map with { Sites = [TempleWith()] });
        Site temple = campaign.State.Sites[0];
        temple.Owner = 1;
        campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, campaign.State.Armies[1].Position));
        Assert.NotNull(campaign.State.Pending);
        Assert.Equal((temple.Position, 0), (campaign.State.Armies[0].Position, temple.Owner));
    }

    [Fact]
    public void A_garrison_gathers_for_the_owner_of_a_place_and_costs_nothing()
    {
        Campaign campaign = WithTemple("base:captain");
        List<Squad> guards = campaign.State.Sites[0].Guards;
        for (int turn = 1; turn <= Temple.Garrison.Count + 1; turn++)
        {
            Assert.Equal(Math.Min(turn - 1, Temple.Garrison.Count), guards.Count);
            CampaignTests.PlayRound(campaign);
        }

        Assert.Equal(Temple.Garrison.Select(squad => squad.Unit), guards.Select(squad => squad.Unit));
        Assert.Equal(0, campaign.UpkeepOf(0));

        guards.RemoveAt(0);
        CampaignTests.PlayRound(campaign);
        Assert.Equal(Temple.Garrison.Select(squad => squad.Unit).Order(), guards.Select(squad => squad.Unit).Order());
    }

    /// <summary>Afterwards everyone is back where they belong, in the army or among the guards.</summary>
    [Theory]
    [InlineData(1, BattleOutcome.DefenderWins)]
    [InlineData(6, BattleOutcome.AttackerWins)]
    public void An_army_at_its_own_place_fights_side_by_side_with_the_garrison(int attackers, BattleOutcome outcome)
    {
        MapFile map = CampaignTests.Duel([.. Enumerable.Repeat(new SquadSpec("base:heavy-cavalry", attackers == 1 ? 1 : 5), attackers)], [new SquadSpec("base:warlord")], distance: 12);
        Campaign campaign = CampaignTests.Start(map with { Sites = [TempleWith(new SquadSpec("base:light-infantry"), new SquadSpec("base:archer"))] });
        Site temple = campaign.State.Sites[0];
        temple.Owner = 1;
        Army lord = campaign.State.Armies[1];
        lord.Position = temple.Position;
        int[] guards = [.. temple.Guards.Select(squad => squad.Id)];
        int[] squads = [.. lord.Squads.Select(squad => squad.Id)];

        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, temple.Position)).IsDone);
        Assert.Equal(squads.Concat(guards), campaign.CreatePendingBattle().Squads.Where(squad => squad.Side == Battle.Defender).Select(squad => squad.SquadId));
        Assert.Equal(outcome, Assert.Single(campaign.Execute(new FightAutomatically()).Events.OfType<BattleResolved>()).Outcome);
        Assert.All(temple.Guards, squad => Assert.Contains(squad.Id, guards));
        Assert.All(lord.Squads, squad => Assert.Contains(squad.Id, squads));
        Assert.Equal(outcome == BattleOutcome.DefenderWins ? 1 : 0, temple.Owner);
        Assert.Equal(outcome == BattleOutcome.DefenderWins, campaign.State.Armies.Contains(lord) && temple.Guards.Count > 0);
    }

    [Fact]
    public void A_player_falls_with_their_lord()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:warlord")], [.. Enumerable.Repeat(new SquadSpec("base:ogre", 5), 6)], distance: 3);
        Campaign campaign = CampaignTests.Start(map with { Sites = [TempleWith(new SquadSpec("base:archer"))] });
        Site temple = campaign.State.Sites[0];
        temple.Owner = 0;
        Army others = CampaignTests.Reinforcement(campaign, new GridPoint(16, 16), squads: 3);
        campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, campaign.State.Armies[1].Position));
        IReadOnlyList<CampaignEvent> events = campaign.Execute(new FightAutomatically()).Events;
        Assert.Contains(new PlayerDefeated(0), events);
        Assert.Contains(new ArmyDestroyed(others.Id), events);
        Assert.Contains(new CampaignEnded(1), events);
        Assert.All(campaign.State.Armies, army => Assert.Equal(1, army.Owner));

        // Those who guard a home stay there.
        Assert.Equal((Player.Nobody, 1), (temple.Owner, temple.Guards.Count));
    }

    /// <summary>Whoever does not lose the battle has the time for it.</summary>
    [Theory]
    [InlineData(BattleOutcome.AttackerWins)]
    [InlineData(BattleOutcome.Stalemate)]
    public void A_champion_who_falls_is_carried_off_the_field_unless_their_side_loses(BattleOutcome outcome)
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Duel(
            [new SquadSpec("base:captain"), .. Enumerable.Repeat(new SquadSpec("base:heavy-cavalry", 5), 4)], [.. Enumerable.Repeat(new SquadSpec("base:ogre"), 2)], distance: 3));
        Army army = campaign.State.Armies[0];
        Squad lord = army.Squads[0];
        lord.FigureHealth[0] = 1;
        campaign.Execute(new MoveArmy(army.Id, campaign.State.Armies[1].Position));

        // He goes ahead alone, until it is too late.
        Battle battle = campaign.CreatePendingBattle();
        BattleSquad leading = battle.Squads[0];
        foreach (BattleSquad squad in battle.Squads.Where(squad => squad.Side == Battle.Attacker))
        {
            battle.Give(new BattleCommand(Battle.Attacker, squad.Index, squad == leading ? SquadOrder.AttackSquad(battle.Squads[^1].Index) : SquadOrder.Hold));
        }

        while (leading.IsActive && !battle.IsOver)
        {
            battle.Step();
        }

        if (outcome == BattleOutcome.Stalemate)
        {
            // Nobody goes near the others any more.
            foreach (BattleSquad squad in battle.Squads)
            {
                battle.Give(new BattleCommand(squad.Side, squad.Index, SquadOrder.Hold));
            }

            while (!battle.IsOver)
            {
                battle.Step();
            }
        }

        BattleAi.PlayOut(battle);
        Assert.Equal(outcome, battle.Outcome);
        Assert.DoesNotContain(leading.Figures, figure => figure.IsAlive);
        CommandResult result = campaign.FinishPendingBattle(battle);
        Assert.Same(lord, army.Squads[0]);
        Assert.Single(lord.FigureHealth);
        Assert.DoesNotContain(new PlayerDefeated(0), result.Events);
    }

    [Fact]
    public void The_computer_frees_a_temple_before_it_robs_a_lair()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain")], [.. Enumerable.Repeat(new SquadSpec("base:ogre"), 4)], distance: 14) with
        {
            Sites =
            [
                new MapSite("den", "base:wolf-den", "Den", 18, 2, 500, [new SquadSpec("base:wolf")]),
                new MapSite("temple", "base:temple", "Temple", 12, 2, 0, [new SquadSpec("base:wolf")]),
            ],
        };
        Campaign campaign = CampaignTests.Start(map);
        campaign.Execute(new EndTurn());
        BattleResolved first = CampaignTests.PlayOthers(campaign).OfType<BattleResolved>().First();
        Assert.Equal(new GridPoint(12, 2), first.Target);
    }

    /// <summary>Without gold nobody heals. Computer players used to wait for that for the rest of the game.</summary>
    [Fact]
    public void A_worn_out_computer_army_without_gold_looks_for_a_village_instead_of_resting()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord"), .. Enumerable.Repeat(new SquadSpec("base:ogre"), 4)], distance: 14) with
        {
            Sites = [new MapSite("village", "base:village", "Village", 18, 2, 0, [new SquadSpec("base:wolf")])],
        };
        Campaign campaign = CampaignTests.Start(map);
        campaign.State.Players[1].Gold = 0;
        campaign.State.Armies[1].Squads[1].FigureHealth[0] = 1;
        campaign.Execute(new EndTurn());
        CampaignTests.PlayOthers(campaign);
        Assert.Equal(1, campaign.State.Sites[0].Owner);
    }

    [Fact]
    public void The_computer_recruits_only_what_it_can_pay_for_a_while()
    {
        // Nobody would dare to attack the human, so all the turns are played.
        SquadSpec[] strong = [new SquadSpec("base:captain"), .. Enumerable.Repeat(new SquadSpec("base:heavy-cavalry", 5), 11)];
        MapFile map = CampaignTests.Duel(strong, [new SquadSpec("base:warlord")], distance: 14) with
        {
            Sites = [new MapSite("temple", "base:temple", "Temple", 18, 2, 0, [])],
        };
        Campaign campaign = CampaignTests.Start(map);
        campaign.State.Sites[0].Owner = 1;
        campaign.State.Players[1].Gold = 3000;
        int recruited = 0;
        for (int turn = 0; turn < 20; turn++)
        {
            campaign.Execute(new EndTurn());
            if (CampaignAi.PlayTurn(campaign).OfType<SquadRecruited>().Any())
            {
                recruited++;
                int perTurn = campaign.IncomeOf(1) - campaign.UpkeepOf(1);
                Assert.True(campaign.State.Players[1].Gold + (Content.Rules.Opponent.PlannedTurns * perTurn) >= 0);
            }

            CampaignTests.PlayOthers(campaign);
        }

        Assert.InRange(recruited, 5, 19);
    }

    [Fact]
    public void The_computer_recruits_and_brings_its_troops_to_the_lord()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord"), new SquadSpec("base:wolf-rider")], distance: 14) with
        {
            Sites = [new MapSite("temple", "base:temple", "Temple", 18, 2, 0, []), new MapSite("village", "base:village", "Village", 18, 8, 0, [])],
        };
        Campaign campaign = CampaignTests.Start(map);
        campaign.State.Armies[0].Squads.AddRange(Enumerable.Range(0, 11).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-cavalry", 5)));
        for (int turn = 0; turn < 20; turn++)
        {
            campaign.Execute(new EndTurn());
            CampaignTests.PlayOthers(campaign);
        }

        Assert.All(campaign.State.Sites, site => Assert.Equal(1, site.Owner));
        Assert.InRange(campaign.ArmyOfLord(1)!.Squads.Count, 5, Content.Rules.ArmyMaximumSquads);
        Assert.InRange(campaign.State.Armies.Count(army => army.Owner == 1), 1, 2);
    }

    private static MapSite TempleWith(params SquadSpec[] guards) => new("temple", "base:temple", "Temple", TemplePosition.X, TemplePosition.Y, 0, guards);

    /// <summary>A game in which the first player already stands at a temple of their own.</summary>
    private static Campaign WithTemple(params string[] squads)
    {
        MapFile map = CampaignTests.Duel([.. squads.Select(unit => new SquadSpec(unit))], [new SquadSpec("base:warlord")], distance: 14);
        Campaign campaign = CampaignTests.Start(map with { Sites = [TempleWith()] });
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, TemplePosition)).IsDone);
        Assert.Equal(0, campaign.State.Sites[0].Owner);
        return campaign;
    }

    private static SquadRecruited Recruit(Campaign campaign) =>
        Assert.IsType<SquadRecruited>(Assert.Single(campaign.Execute(new RecruitSquad("temple", Cheapest)).Events));
}
