using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Tests;

/// <summary>Who is dead and who is only injured when a champion or a whole squad goes down. The rules are in docs/design/battles.md, "The fallen".</summary>
public class InjuryTests
{
    private static readonly UnitDef Troops = BattleTests.Unit("troops", 4, 1100, 25, 200, 1250);
    private static readonly UnitDef Captain = BattleTests.Unit("captain", 1, 2500, 25, 300, 1250) with { Role = UnitRole.Champion };
    private static readonly SpellDef Balm = new("test:balm", "Balm", [], "test:element", 10, 1000, 60000, SpellTarget.Friend, Healing: 5000);

    private static readonly GameRules Nobody = With(0);
    private static readonly GameRules Everybody = With(FixedMath.Whole);

    [Theory]
    [InlineData(1, 2500, 3000)]
    [InlineData(5, 2900, 3800)]
    [InlineData(10, 3400, 4800)]
    [InlineData(23, 4700, 7400)]
    [InlineData(24, 4800, 7500)]
    [InlineData(51, 7500, 7500)]
    [InlineData(100, 7500, 7500)]
    public void The_level_decides_the_chance(int level, int champion, int squad) =>
        Assert.Equal((champion, squad), (new InjuryRules().ChanceOf(Captain, level), new InjuryRules().ChanceOf(Troops, level)));

    /// <summary>Otherwise nobody could compare a battle with what it would have been without the rule, and a report could not either.</summary>
    [Fact]
    public void It_changes_nothing_else_about_a_battle()
    {
        for (int seed = 0; seed < 20; seed++)
        {
            Battle[] battles = [.. new[] { Nobody, Everybody, BattleTests.Rules }.Select(rules => Start(rules, seed, [Captain, Troops, Troops], [Troops, Captain, Troops]))];
            BattleAi[][] captains = [.. battles.Select(_ => (BattleAi[])[new(Battle.Attacker), new(Battle.Defender)])];
            while (!battles[0].IsOver)
            {
                BattleEvent[][] events = [.. battles.Select((battle, number) =>
                {
                    Array.ForEach(captains[number], captain => captain.Act(battle));
                    return (BattleEvent[])[.. battle.Step().Where(happened => happened is not SquadFell)];
                })];
                Assert.Equal(events[0], events[1]);
                Assert.Equal(events[0], events[2]);
            }

            Assert.Single(battles.Select(battle => battle.Hash()).Distinct());
        }
    }

    [Fact]
    public void It_is_known_in_the_moment_when_the_last_figure_falls()
    {
        foreach (GameRules rules in (GameRules[])[Nobody, Everybody])
        {
            Battle battle = Start(rules, seed: 3, [Troops, Troops, Troops], [Troops, Captain]);
            List<int> fallen = [];
            BattleAi.PlayOut(battle, happened =>
            {
                if (happened is SquadFell fell)
                {
                    BattleSquad squad = battle.Squads[fell.Squad];
                    Assert.Equal((rules == Everybody, rules == Everybody, true, false), (fell.IsInjured, squad.IsInjured, squad.IsDown, squad.IsActive));
                    fallen.Add(fell.Squad);
                }
            });
            Assert.Equal(battle.Squads.Where(squad => squad.IsDown).Select(squad => squad.Index), fallen.Order());
            Assert.Contains(4, fallen);
        }
    }

    /// <summary>The injured lie there like the dead: nobody goes for them, and no spell of the battle brings them up.</summary>
    [Fact]
    public void Whoever_is_injured_is_out_of_the_fight()
    {
        SquadSetup[] ours = [.. BattleTests.Setups([Captain, Troops, Troops]).Select((squad, number) => number == 0 ? squad with { Mana = 100, Spells = [Balm] } : squad)];
        ours[1] = ours[1] with { FigureHealth = [1] };
        Battle battle = new(Everybody, BattleTests.Open(), ours, BattleTests.Setups([Troops, Troops, Troops]), Rng.ForPurpose(1, "battle"));
        while (battle.Squads[1].IsActive)
        {
            Assert.False(battle.IsOver);
            battle.Step();
            battle.Give(new BattleCommand(Battle.Attacker, 1, SquadOrder.AttackSquad(3)));
            battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.Hold));
            battle.Give(new BattleCommand(Battle.Attacker, 2, SquadOrder.Hold));
        }

        Assert.True(battle.Squads[1].IsInjured);
        Assert.False(battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.Cast(0, 1))));
        Assert.False(battle.Give(new BattleCommand(Battle.Attacker, 1, SquadOrder.Guard)));
        Assert.False(battle.Give(new BattleCommand(Battle.Defender, 3, SquadOrder.AttackSquad(1))));
        BattleAi.PlayOut(battle);
        Assert.All(battle.Squads[1].Figures, figure => Assert.False(figure.IsAlive));
    }

    /// <summary>In the first of these battles somebody wins and has lost squads as well, and in the second one both sides give up.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void They_only_live_if_their_side_wins(bool isDraw)
    {
        Encounter encounter = new(Everybody, Setups([Captain, Troops, Troops, Troops], firstId: 0), Setups([Captain, Troops, Troops], firstId: 100));
        for (int number = 0; number < 50; number++)
        {
            Battle battle = encounter.Begin(seed: 1, number);
            (BattleAi one, BattleAi other) = (new(Battle.Attacker), new(Battle.Defender));
            while (!battle.IsOver && !(isDraw && Enumerable.Range(0, 2).All(side => battle.Squads.Any(squad => squad.Side == side && squad.IsDown))))
            {
                one.Act(battle);
                other.Act(battle);
                battle.Step();
            }

            while (!battle.IsOver)
            {
                // Nobody goes near the others any more.
                battle.Squads.ToList().ForEach(squad => battle.Give(new BattleCommand(squad.Side, squad.Index, SquadOrder.MoveTo(Corner(battle, squad.Side)))));
                battle.Step();
            }

            BattleSquad[] down = [.. battle.Squads.Where(squad => squad.IsDown)];
            if (isDraw ? battle.Outcome != BattleOutcome.Stalemate : battle.Outcome != BattleOutcome.AttackerWins || down.All(squad => squad.Side == Battle.Defender))
            {
                continue;
            }

            Assert.All(down, squad => Assert.True(squad.IsInjured));
            Assert.Equal(down.Where(squad => !isDraw && squad.Side == Battle.Attacker), down.Where(battle.Recovers));
            Ending ending = encounter.EndingOf(battle, Battle.Attacker, lord: 0);
            Assert.Equal((4, isDraw ? 4 - down.Count(squad => squad.Side == Battle.Attacker) : 4), (ending.Squads, ending.Left));
            Assert.Equal(isDraw && battle.Squads[0].IsDown, ending.HasLordFallen);
            return;
        }

        Assert.Fail("None of these battles went that way.");
    }

    /// <summary>The dice come from the seed of the battle and the id of the squad. In many battles they give what the level promises.</summary>
    [Fact]
    public void Everybody_gets_the_chance_that_their_level_promises()
    {
        const int Battles = 400;
        int[] injured = new int[2];
        int[] down = new int[2];
        for (int seed = 0; seed < Battles; seed++)
        {
            Battle battle = Start(BattleTests.Rules, seed, [Captain, Troops], [Troops, Troops, Troops]);
            BattleAi.PlayOut(battle);
            foreach (BattleSquad squad in battle.Squads.Where(squad => squad is { Side: Battle.Attacker, IsDown: true }))
            {
                down[squad.Index]++;
                injured[squad.Index] += squad.IsInjured ? 1 : 0;
            }
        }

        // Four standard deviations. The seeds are fixed, so this cannot fail by chance later.
        Assert.InRange(injured[0] * 100 / down[0], 16, 34);
        Assert.InRange(injured[1] * 100 / down[1], 20, 40);
    }

    private static GameRules With(int chance) => BattleTests.Rules with { Injuries = new InjuryRules { Champions = new(chance, 0, chance), Squads = new(chance, 0, chance) } };

    private static Battle Start(GameRules rules, int seed, UnitDef[] attackers, UnitDef[] defenders) =>
        new(rules, BattleTests.Open(), Setups(attackers, 0), Setups(defenders, 100), Rng.ForPurpose((ulong)seed, "battle"));

    private static SquadSetup[] Setups(UnitDef[] units, int firstId) => [.. BattleTests.Setups(units).Select(squad => squad with { SquadId = firstId + squad.SquadId })];

    private static BattlePoint Corner(Battle battle, int side) => side == Battle.Attacker ? new BattlePoint(0, 0) : new BattlePoint(battle.Arena.Width * BattlePoint.Tile, battle.Arena.Height * BattlePoint.Tile);
}
