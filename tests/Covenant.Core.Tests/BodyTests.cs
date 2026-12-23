using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Tests;

/// <summary>
/// Bodies and weight, as in docs/design/battles.md: whoever comes makes room for whoever stands. The fighters here do little
/// damage, so that every fight lasts as long as the test watches it.
/// </summary>
public class BodyTests
{
    private const int Watched = 10 * Battle.TicksPerSecond;

    private static readonly UnitDef Fighter = BattleTests.Unit("fighter", 1, 100_000, 0, 20, 1500) with { Role = UnitRole.Champion, Mass = 90 };
    private static readonly UnitDef Footmen = BattleTests.Unit("footmen", 6, 20_000, 0, 5, 1200) with { Melee = new MeleeDef(5, 1200, 700) };
    private static readonly UnitDef Goblins = BattleTests.Unit("goblins", 5, 20_000, 0, 5, 1200) with { Mass = 40, Radius = 300 };
    private static readonly UnitDef Giant = BattleTests.Unit("giant", 1, 100_000, 0, 20, 1500) with { Mass = 300, Radius = 600 };

    /// <summary>
    /// The crowd presses on from behind, but it does not carry a lone fighter away. He gives ground by steps of 0.4 tiles, and
    /// nobody ends up inside of him.
    /// </summary>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void A_crowd_does_not_carry_a_lone_fighter_away(int squads)
    {
        for (int seed = 1; seed <= 10; seed++)
        {
            Battle battle = Meet([Fighter], [.. Enumerable.Repeat(Footmen, squads)], seed);
            BattleFigure fighter = battle.Figures[0];
            BattlePoint start = fighter.Position;
            Queue<BattlePoint> lastSecond = [];
            for (int tick = 0; tick < Watched; tick++)
            {
                lastSecond.Enqueue(fighter.Position);
                battle.Step();
                if (lastSecond.Count == Battle.TicksPerSecond)
                {
                    Assert.InRange(Distance(fighter.Position, lastSecond.Dequeue()), 0, 700);
                }

                int touch = Fighter.Radius + Footmen.Radius;
                Assert.All(battle.Squads.Skip(1).SelectMany(squad => squad.Figures), enemy =>
                    Assert.True(Distance(enemy.Position, fighter.Position) > touch * 6 / 10, $"Seed {seed}: somebody stands inside of the fighter."));
            }

            Assert.InRange(Distance(fighter.Position, start), 0, 2000);
        }
    }

    /// <summary>He does it with an enemy in reach all the time, so he strikes as often as he would without them.</summary>
    [Fact]
    public void Whoever_is_swarmed_gives_ground_and_strikes_on()
    {
        long ground = 0;
        for (int seed = 1; seed <= 10; seed++)
        {
            Battle battle = Meet([Fighter], [Footmen, Footmen, Footmen], seed);
            BattlePoint start = battle.Figures[0].Position;
            int blows = 0;
            for (int tick = 0; tick < Watched; tick++)
            {
                blows += battle.Step().Count(happened => happened is FigureHit { ByFigure: 0 } or BlowMissed { ByFigure: 0 });
            }

            ground += Distance(battle.Figures[0].Position, start);
            Assert.InRange(blows, (Watched * Battle.TickMs / Fighter.Melee.IntervalMs) - 1, Watched);
        }

        Assert.InRange(ground / 10, 300, 1500);
    }

    /// <summary>One against one, and one against many who are much lighter.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Whoever_is_not_swarmed_does_not_move_at_all(bool isAmongGoblins)
    {
        for (int seed = 1; seed <= 10; seed++)
        {
            Battle battle = Meet([Fighter], isAmongGoblins ? [Goblins, Goblins, Goblins] : [Fighter], seed);
            BattlePoint start = battle.Figures[0].Position;
            Run(battle, Watched);
            Assert.Equal(start, battle.Figures[0].Position);
        }
    }

    /// <summary>Two squads neither push each other around nor tremble once they have found their places.</summary>
    [Fact]
    public void Two_squads_who_fight_stand_still()
    {
        for (int seed = 1; seed <= 10; seed++)
        {
            Battle battle = Meet([Footmen], [Footmen], seed);
            Run(battle, 5 * Battle.TicksPerSecond);
            BattlePoint[] places = [.. battle.Figures.Select(figure => figure.Position)];
            long way = 0;
            for (int tick = 0; tick < Watched; tick++)
            {
                BattlePoint[] before = [.. battle.Figures.Select(figure => figure.Position)];
                battle.Step();
                way += battle.Figures.Sum(figure => Distance(figure.Position, before[figure.Id]));
            }

            Assert.All(battle.Figures, figure => Assert.InRange(Distance(figure.Position, places[figure.Id]), 0, 500));
            Assert.InRange(way / battle.Figures.Count, 0, 500);
        }
    }

    /// <summary>Everybody gets past, but only somebody much heavier moves the one who stands there.</summary>
    [Theory]
    [InlineData("a man", "a man", false)]
    [InlineData("a man", "an ogre", false)]
    [InlineData("an ogre", "a man", true)]
    [InlineData("an ogre", "an ogre", false)]
    public void Only_the_heavy_shoulder_somebody_aside(string walker, string stander, bool isMoved)
    {
        Battle battle = new(BattleTests.Rules, BattleTests.Open(), BattleTests.Setups([Named(stander), Named(walker)]), BattleTests.Setups([Giant]), new Rng(1));
        Assert.True(battle.Give(new BattleCommand(Battle.Defender, 2, SquadOrder.Hold)));
        BattleFigure standing = battle.Figures[0];
        BattleFigure walking = battle.Figures[1];
        BattlePoint start = standing.Position;
        foreach (int way in new[] { -3000, 3000 })
        {
            BattlePoint goal = new(start.X + way, start.Y);
            Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 1, SquadOrder.MoveTo(goal))));
            for (int tick = 0; tick < Watched && battle.Squads[1].Order.Kind == OrderKind.Move; tick++)
            {
                battle.Step();
            }

            Assert.InRange(Distance(walking.Position, goal), 0, 200);
        }

        Assert.Equal(isMoved, standing.Position != start);

        static UnitDef Named(string name) => name == "a man" ? Fighter : Giant;
    }

    /// <summary>Standing firm must not turn a crowd into a cage.</summary>
    [Fact]
    public void Whoever_is_surrounded_can_still_retreat()
    {
        for (int seed = 1; seed <= 20; seed++)
        {
            Battle battle = Meet([Footmen], [Footmen, Footmen, Footmen, Goblins], seed);
            Run(battle, Watched);
            Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.Retreat)));
            Run(battle, 20 * Battle.TicksPerSecond);
            Assert.True(battle.Squads[0].HasEscaped, $"Seed {seed}: still {battle.Squads[0].Centre}.");
        }
    }

    /// <summary>Both sides go for each other. Ends with the first blow.</summary>
    private static Battle Meet(IReadOnlyList<UnitDef> attackers, IReadOnlyList<UnitDef> defenders, int seed)
    {
        Battle battle = new(BattleTests.Rules, BattleTests.Open(), BattleTests.Setups(attackers), BattleTests.Setups(defenders), new Rng((ulong)seed));
        foreach (BattleSquad squad in battle.Squads)
        {
            battle.Give(new BattleCommand(squad.Side, squad.Index, SquadOrder.AttackSquad(squad.Side == Battle.Attacker ? attackers.Count : 0)));
        }

        for (int tick = 0; tick < 30 * Battle.TicksPerSecond; tick++)
        {
            if (battle.Step().Any(happened => happened is FigureHit))
            {
                return battle;
            }
        }

        Assert.Fail("Nobody has struck.");
        return battle;
    }

    private static void Run(Battle battle, int ticks)
    {
        for (int tick = 0; tick < ticks; tick++)
        {
            battle.Step();
        }
    }

    private static long Distance(BattlePoint one, BattlePoint other) => FixedMath.Sqrt(one.SquaredDistanceTo(other));
}
