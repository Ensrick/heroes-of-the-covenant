using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Tests;

/// <summary>
/// Bodies and weight, as in docs/design/battles.md: whoever comes makes room for whoever stands. The fighters here do little
/// damage, so that every fight lasts as long as the test watches it.
/// </summary>
public class BodyTests
{
    private const int Watched = 10 * Battle.TicksPerSecond;

    /// <summary>How far the weapons of the crowd reach. Each of them makes a different crowd; the seed only decides about wounds.</summary>
    private static readonly int[] Reaches = [400, 475, 550, 625, 700];

    private static readonly UnitDef Fighter = BattleTests.Unit("fighter", 1, 100_000, 0, 20, 1500) with { Role = UnitRole.Champion, Mass = 90 };
    private static readonly UnitDef Footmen = BattleTests.Unit("footmen", 6, 20_000, 0, 5, 1200) with { Melee = new MeleeDef(5, 1200, 700) };
    private static readonly UnitDef Goblins = BattleTests.Unit("goblins", 5, 20_000, 0, 5, 1200) with { Mass = 40, Radius = 300 };
    private static readonly UnitDef Giant = BattleTests.Unit("giant", 1, 100_000, 0, 20, 1500) with { Mass = 300, Radius = 600 };

    /// <summary>
    /// The crowd presses on from behind, but it does not carry a lone fighter away. He gives ground by steps of 0.3 tiles, and
    /// nobody ends up inside of him. Before, three squads moved him 0.9 tiles in a second, and eight in all.
    /// </summary>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void A_crowd_does_not_carry_a_lone_fighter_away(int squads)
    {
        foreach (int reach in Reaches)
        {
            Battle battle = Meet([Fighter], [.. Enumerable.Repeat(With(Footmen, reach), squads)]);
            BattleFigure fighter = battle.Figures[0];
            BattlePoint start = fighter.Position;
            Queue<BattlePoint> lastSecond = [];
            for (int tick = 0; tick < Watched; tick++)
            {
                lastSecond.Enqueue(fighter.Position);
                battle.Step();
                if (lastSecond.Count == Battle.TicksPerSecond)
                {
                    Assert.InRange(Distance(fighter.Position, lastSecond.Dequeue()), 0, 500);
                }

                int touch = Fighter.Radius + Footmen.Radius;
                Assert.All(battle.Squads.Skip(1).SelectMany(squad => squad.Figures), enemy =>
                    Assert.True(Distance(enemy.Position, fighter.Position) > touch * 6 / 10, $"Reach {reach}: somebody stands inside of the fighter."));
            }

            Assert.InRange(Distance(fighter.Position, start), 0, 2000);
        }
    }

    /// <summary>He does it with an enemy in reach all the time, so he strikes as often as he would without them.</summary>
    [Fact]
    public void Whoever_is_swarmed_gives_ground_and_strikes_on()
    {
        List<long> ground = [];
        foreach ((int reach, int squads) in Reaches.SelectMany(reach => Enumerable.Range(2, 3).Select(squads => (reach, squads))))
        {
            Battle battle = Meet([Fighter], [.. Enumerable.Repeat(With(Footmen, reach), squads)]);
            BattlePoint start = battle.Figures[0].Position;
            int blows = 0;
            for (int tick = 0; tick < Watched; tick++)
            {
                blows += battle.Step().Count(happened => happened is FigureHit { ByFigure: 0 } or BlowMissed { ByFigure: 0 });
            }

            ground.Add(Distance(battle.Figures[0].Position, start));
            Assert.InRange(blows, (Watched * Battle.TickMs / Fighter.Melee.IntervalMs) - 1, Watched);
        }

        Assert.InRange(ground.Average(), 300, 1500);
    }

    /// <summary>One against one, and one against many who are much lighter.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Whoever_is_not_swarmed_does_not_move_at_all(bool isAmongGoblins)
    {
        foreach (int reach in Reaches)
        {
            UnitDef goblins = With(Goblins, reach);
            Battle battle = Meet([With(Fighter, reach)], isAmongGoblins ? [goblins, goblins, goblins] : [With(Fighter, reach)]);
            BattlePoint start = battle.Figures[0].Position;
            Run(battle, Watched);
            Assert.Equal(start, battle.Figures[0].Position);
        }
    }

    /// <summary>Two squads neither push each other around nor tremble once they have found their places, with spears or with swords.</summary>
    [Fact]
    public void Two_squads_who_fight_stand_still()
    {
        foreach (int reach in Reaches)
        {
            Battle battle = Meet([With(Footmen, reach)], [With(Footmen, reach)]);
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

    /// <summary>
    /// Only so many can reach an enemy. Whoever finds no room waits behind those who fight, and does not stand inside of them. And
    /// yet nobody waits for ever: on open ground and in a gap of two tiles, one of the crowds wins.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Friends_wait_for_a_place_in_a_fight(bool isInGap)
    {
        GridPoint[] rocks = [.. Enumerable.Range(0, 26).Where(y => y is not (12 or 13)).Select(y => new GridPoint(20, y))];
        UnitDef men = BattleTests.Unit("men", 4, 2500, 0, 150, 1200) with { Speed = 1500, Melee = new MeleeDef(150, 1200, 450) };
        UnitDef[] crowd = [.. Enumerable.Repeat(men, 8)];
        int touching = 0;
        int inside = 0;
        for (int seed = 1; seed <= 5; seed++)
        {
            Battle battle = new(BattleTests.Rules, isInGap ? new Arena(40, 26, rocks) : BattleTests.Open(), BattleTests.Setups(crowd), BattleTests.Setups(crowd), new Rng((ulong)seed));
            BattleAi attacker = new(Battle.Attacker);
            BattleAi defender = new(Battle.Defender);
            while (!battle.IsOver)
            {
                attacker.Act(battle);
                defender.Act(battle);
                battle.Step();
                foreach (IEnumerable<BattleSquad> side in battle.Squads.GroupBy(squad => squad.Side))
                {
                    BattlePoint[] alive = [.. side.SelectMany(squad => squad.Figures).Where(figure => figure.IsAlive).Select(figure => figure.Position)];
                    long[] pairs = [.. alive.SelectMany((one, index) => alive.Skip(index + 1).Select(other => Distance(one, other)))];
                    touching += pairs.Count(distance => distance < 2 * men.Radius);
                    inside += pairs.Count(distance => distance < men.Radius * 6 / 10);
                }
            }

            Assert.NotEqual(BattleOutcome.Stalemate, battle.Outcome);
        }

        Assert.True(inside * 100 < touching, $"{inside} of {touching} pairs stand inside of each other.");
    }

    /// <summary>
    /// Every battle begins with squads in exact rows. Whoever stands exactly behind a friend walks around them, or half of the men
    /// would not fight before somebody in front of them falls.
    /// </summary>
    [Fact]
    public void Everybody_in_the_second_row_gets_into_the_fight()
    {
        UnitDef men = BattleTests.Unit("men", 4, 100_000, 0, 5, 1200) with { Speed = 1500 };
        SquadSetup[] line = [.. BattleTests.Setups([.. Enumerable.Repeat(men, 4)])];
        Battle battle = new(BattleTests.Rules, BattleTests.Open(), line, line, new Rng(1));
        for (int squad = 0; squad < line.Length; squad++)
        {
            // Everybody goes for the squad across from them. Captains choose somebody else, but this is about the men.
            Assert.True(battle.Give(new BattleCommand(Battle.Attacker, squad, SquadOrder.AttackSquad(line.Length + squad))));
            Assert.True(battle.Give(new BattleCommand(Battle.Defender, line.Length + squad, SquadOrder.AttackSquad(squad))));
        }

        HashSet<int> fighters = [];
        for (int tick = 0; tick < 30 * Battle.TicksPerSecond && fighters.Count < battle.Figures.Count; tick++)
        {
            fighters.UnionWith(battle.Step().OfType<FigureHit>().Select(hit => hit.ByFigure));
        }

        Assert.Equal(battle.Figures.Count, fighters.Count);
    }

    /// <summary>
    /// Whoever is held up by friends in a fight does not gather a run on the spot. Riders who did began one charge after another
    /// into the backs of their own side. Riders who come from further away and pass friends on their way may charge.
    /// </summary>
    [Fact]
    public void Riders_do_not_begin_a_charge_behind_friends_who_fight()
    {
        const int Battles = 10;
        UnitDef men = BattleTests.Unit("men", 6, 5000, 0, 80, 1200) with { Melee = new MeleeDef(80, 1200, 450) };
        int begun = 0;
        int begunOnTheSpot = 0;
        for (int seed = 1; seed <= Battles; seed++)
        {
            Battle battle = new(BattleTests.Rules, BattleTests.Open(), BattleTests.Setups([.. Enumerable.Repeat(BattleTests.Riders, 6)]), BattleTests.Setups([men, men]), new Rng((ulong)seed));
            BattleAi attacker = new(Battle.Attacker);
            BattleAi defender = new(Battle.Defender);
            long[] run = new long[battle.Figures.Count];
            while (!battle.IsOver)
            {
                attacker.Act(battle);
                defender.Act(battle);
                (BattlePoint Position, bool IsCharging)[] before = [.. battle.Figures.Select(figure => (figure.Position, battle.IsCharging(figure)))];
                battle.Step();
                foreach (BattleFigure rider in battle.Figures.Where(figure => figure.IsAlive && battle.SquadOf(figure.Id).Side == Battle.Attacker))
                {
                    run[rider.Id] = rider.Momentum == 0 ? 0 : run[rider.Id] + Distance(before[rider.Id].Position, rider.Position);
                    if (!before[rider.Id].IsCharging && battle.IsCharging(rider) && IsBehindFriend(battle, rider, before))
                    {
                        begun++;
                        begunOnTheSpot += run[rider.Id] * 2 < rider.Momentum ? 1 : 0;
                    }
                }
            }
        }

        Assert.True(begunOnTheSpot <= Battles, $"{begunOnTheSpot} of {begun} riders beside a friend who fights began a charge without half of the run for it.");

        static bool IsBehindFriend(Battle battle, BattleFigure rider, (BattlePoint Position, bool IsCharging)[] before) =>
            battle.Figures.Any(friend => friend.Id != rider.Id && friend.IsAlive && friend.Victim >= 0 && friend.Position == before[friend.Id].Position
                && battle.SquadOf(friend.Id).Side == Battle.Attacker && Distance(friend.Position, before[rider.Id].Position) < BattleTests.Riders.Radius * 9 / 5);
    }

    /// <summary>Friends pass each other. A giant shoulders a man aside on his way, and a man walks around a giant.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_giant_shoulders_a_man_aside_but_a_man_does_not_move_a_giant(bool isManStanding)
    {
        UnitDef[] pair = isManStanding ? [Fighter, Giant] : [Giant, Fighter];
        Battle battle = new(BattleTests.Rules, BattleTests.Open(), BattleTests.Setups(pair), BattleTests.Setups([Giant]), new Rng(1));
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

        Assert.Equal(isManStanding, standing.Position != start);
    }

    /// <summary>Standing firm must not turn a crowd into a cage.</summary>
    [Fact]
    public void Whoever_is_surrounded_can_still_retreat()
    {
        foreach ((int reach, int squads) in Reaches.SelectMany(reach => Enumerable.Range(2, 3).Select(squads => (reach, squads))))
        {
            Battle battle = Meet([Footmen], [.. Enumerable.Repeat(With(Footmen, reach), squads), Goblins]);
            Run(battle, Watched);
            Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.Retreat)));
            Run(battle, 20 * Battle.TicksPerSecond);
            Assert.True(battle.Squads[0].HasEscaped, $"{squads} squads with a reach of {reach}: still {battle.Squads[0].Centre}.");
        }
    }

    private static UnitDef With(UnitDef unit, int reach) => unit with { Melee = unit.Melee with { Reach = reach } };

    /// <summary>Both sides go for each other. Ends with the first blow.</summary>
    private static Battle Meet(UnitDef[] attackers, UnitDef[] defenders, Arena? arena = null)
    {
        Battle battle = new(BattleTests.Rules, arena ?? BattleTests.Open(), BattleTests.Setups(attackers), BattleTests.Setups(defenders), new Rng(1));
        foreach (BattleSquad squad in battle.Squads)
        {
            battle.Give(new BattleCommand(squad.Side, squad.Index, SquadOrder.AttackSquad(squad.Side == Battle.Attacker ? attackers.Length : 0)));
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
