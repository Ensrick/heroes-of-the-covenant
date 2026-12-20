using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Tests;

public class BattleTests
{
    internal static readonly GameRules Rules = new()
    {
        RollMinimum = 8000,
        RollMaximum = 12000,
        CriticalChance = 500,
        CriticalDamage = 17500,
        AdvantageDamage = 12500,
        TroopGrowth = 1000,
        ChampionGrowth = 1200,
        LevelThresholds = [1000, 3000, 6000, 10000],
        ExperienceByRaces = [10000, 9000, 8000],
        TroopMaximumLevel = 5,
        ChampionMaximumLevel = 5,
        HealingPerTurn = 1500,
        ArmyMaximumSquads = 12,
        Charge = new ChargeRules(5000, 3000, 4000, 1200, 5000, 400, 1500, 4000, 500, 40000),
        Pricing = new PricingRules(4, 20, 2000, 2),
    };

    private static readonly UnitDef Goblins = Unit("goblins", 6, 600, 0, 120, 1000);
    private static readonly UnitDef Troopers = Unit("troopers", 4, 1100, 25, 200, 1250);
    private static readonly UnitDef Ogre = Unit("ogre", 1, 6000, 50, 900, 2000) with { Radius = 700 };
    private static readonly UnitDef Archers = Unit("archers", 4, 700, 0, 60, 1250) with
    {
        Role = UnitRole.Missile,
        Ranged = new RangedDef(150, 2000, 8000, 5, 14000, 8000),
    };

    internal static readonly UnitDef Spears = Unit("spears", 6, 1000, 0, 50, 1000) with
    {
        Melee = new MeleeDef(50, 1000, 700),
        Braces = true,
        StrongAgainst = [UnitRole.Cavalry],
    };

    internal static readonly UnitDef Riders = Unit("riders", 3, 2000, 25, 150, 1250) with
    {
        Role = UnitRole.Cavalry,
        Speed = 3000,
        Radius = 500,
        Charge = new ChargeDef(4000, 400),
        StrongAgainst = [UnitRole.Missile],
    };

    /// <summary>The worked examples in docs/design/balance.md.</summary>
    [Fact]
    public void Point_values_match_the_worked_examples()
    {
        Assert.Equal(1469, PointValue.Of(Rules, Goblins));
        Assert.Equal(1729, PointValue.Of(Rules, Troopers));
        Assert.Equal(2012, PointValue.Of(Rules, Ogre));
        Assert.Equal(774, PointValue.Of(Rules, Archers));
        Assert.Equal(1766, PointValue.Of(Rules, Riders));
    }

    [Fact]
    public void Armour_always_lets_some_damage_through()
    {
        UnitDef wall = Ogre with { Armour = 300 };
        Assert.Equal(50, Combat.ExpectedDamage(Rules, 200, Troopers, wall));
        Assert.Equal(1, Combat.ExpectedDamage(Rules, 1, Troopers, wall));
    }

    [Fact]
    public void The_same_seed_gives_the_same_battle()
    {
        Battle first = Fight(Open(), [Goblins, Archers], [Troopers, Ogre], 5);
        Battle second = Fight(Open(), [Goblins, Archers], [Troopers, Ogre], 5);
        Assert.Equal(first.Hash(), second.Hash());
        Assert.NotEqual(first.Hash(), Fight(Open(), [Goblins, Archers], [Troopers, Ogre], 6).Hash());
    }

    /// <summary>
    /// CI runs this on Windows and Linux, which proves that both compute the same battle. The number
    /// changes whenever the battle rules change. Replace it then, after checking that you meant to.
    /// </summary>
    [Fact]
    public void Every_machine_computes_the_same_battle() =>
        Assert.Equal(6500290893713809617UL, Fight(Ground("posts"), [Goblins, Archers, Ogre, Riders], [Troopers, Archers, Riders, Spears], 42).Hash());

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Neither_side_has_an_advantage(bool isMounted)
    {
        const int Battles = 400;
        UnitDef[] army = isMounted ? [Riders, Spears] : [Troopers, Goblins];
        int attackerWins = Enumerable.Range(0, Battles)
            .Count(seed => Fight(Open(), army, army, seed).Outcome == BattleOutcome.AttackerWins);

        // Four standard deviations of a fair coin. The seeds are fixed, so this cannot fail by chance later.
        Assert.InRange(attackerWins, (Battles / 2) - 40, (Battles / 2) + 40);
    }

    /// <summary>Lords of old strategy games got stuck on bridges and posts. Here every battle must reach a decision.</summary>
    [Theory]
    [InlineData("bridge")]
    [InlineData("posts")]
    [InlineData("pocket")]
    public void Nobody_gets_stuck_on_difficult_ground(string ground)
    {
        for (int seed = 0; seed < 60; seed++)
        {
            Battle battle = Fight(Ground(ground), [Goblins, Riders, Ogre, Archers], [Troopers, Ogre, Spears, Archers], seed);
            Assert.NotEqual(BattleOutcome.Stalemate, battle.Outcome);
            Assert.True(battle.Tick < 180 * Battle.TicksPerSecond, $"{ground}, seed {seed}: {battle.Tick} ticks");
        }
    }

    [Fact]
    public void A_move_order_to_unreachable_ground_goes_as_near_as_possible()
    {
        List<GridPoint> ring = [.. Torus.Directions.Select(direction => new GridPoint(20 + direction.X, 13 + direction.Y))];
        Battle battle = new(Rules, new Arena(40, 26, ring), Setups([Troopers]), Setups([Ogre]), new Rng(1));
        Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.MoveTo(BattlePoint.CentreOf(new GridPoint(20, 13))))));
        for (int tick = 0; tick < 12 * Battle.TicksPerSecond && battle.Squads[0].Order.Kind == OrderKind.Move; tick++)
        {
            battle.Step();
        }

        Assert.Equal(OrderKind.Guard, battle.Squads[0].Order.Kind);
        Assert.InRange(battle.Squads[0].Centre.X, 16_000, 24_000);
    }

    /// <summary>
    /// Figures push each other, and crowds arrive at the edges and in the corners of the field. While a squad
    /// walks it does not fight back, so an order that never ends would be deadly.
    /// </summary>
    [Fact]
    public void Every_move_and_every_retreat_comes_to_an_end()
    {
        UnitDef giants = Ogre with { Figures = 6, Radius = 1200 };
        UnitDef wall = Ogre with { Health = 100_000, Melee = new MeleeDef(10, 10_000, 100) };
        for (int seed = 0; seed < 150; seed++)
        {
            Rng rng = new((ulong)seed);
            List<UnitDef> crowd = [.. Enumerable.Range(0, rng.Between(1, 12)).Select(_ => rng.Next(6) switch
            {
                0 => giants,
                1 => Ogre,
                2 => Troopers with { Speed = 1700 },
                3 => Archers,
                4 => Riders,
                _ => Goblins,
            })];
            Battle battle = new(Rules, ArenaFactory.Create(rng), Setups(crowd), Setups([wall]), rng);
            battle.Give(new BattleCommand(Battle.Defender, crowd.Count, SquadOrder.Hold));
            BattlePoint goal = new(rng.Next(30_000), rng.Next(3) switch { 0 => 0, 1 => 25_999, _ => rng.Next(26_000) });
            OrderAll(SquadOrder.MoveTo(goal));
            RunWhile(() => battle.Squads.Any(squad => squad.Order.Kind == OrderKind.Move), 40);
            OrderAll(SquadOrder.Retreat);
            RunWhile(() => !battle.IsOver, 40);
            Assert.Equal(BattleOutcome.DefenderWins, battle.Outcome);

            void OrderAll(SquadOrder order)
            {
                for (int squad = 0; squad < crowd.Count; squad++)
                {
                    Assert.True(battle.Give(new BattleCommand(Battle.Attacker, squad, order)));
                }
            }

            void RunWhile(Func<bool> isBusy, int seconds)
            {
                int end = battle.Tick + (seconds * Battle.TicksPerSecond);
                while (isBusy())
                {
                    Assert.True(battle.Tick < end, $"seed {seed}, {crowd.Count} squads to {goal}: not done after {seconds} s");
                    battle.Step();
                }
            }
        }
    }

    [Fact]
    public void A_waiting_squad_goes_for_archers_that_shoot_at_it_from_afar()
    {
        Battle battle = ShootFromAfar(SquadOrder.Guard);
        Assert.Equal(BattleOutcome.AttackerWins, battle.Outcome);
    }

    [Fact]
    public void A_squad_told_to_hold_does_not_leave_its_place()
    {
        Battle battle = ShootFromAfar(SquadOrder.Hold);
        Assert.Equal(BattleOutcome.DefenderWins, battle.Outcome);
        Assert.All(battle.Squads[0].Figures, figure => Assert.InRange(figure.Position.X, 4_000, 8_000));
    }

    [Fact]
    public void A_squad_can_retreat_and_keeps_its_survivors()
    {
        Battle battle = new(Rules, Open(), Setups([Goblins]), Setups([Ogre]), new Rng(1));
        Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.Retreat)));
        while (!battle.IsOver)
        {
            battle.Step();
        }

        Assert.Equal(BattleOutcome.DefenderWins, battle.Outcome);
        Assert.True(battle.Squads[0].HasEscaped);
        Assert.All(battle.Squads[0].Figures, figure => Assert.True(figure.IsAlive));
    }

    [Fact]
    public void Archers_run_out_of_shots_and_then_fight_hand_to_hand()
    {
        Battle battle = Fight(Open(), [Archers], [Ogre with { Health = 50_000, Melee = new MeleeDef(10, 5000, 400) }], 1);
        Assert.Equal(BattleOutcome.AttackerWins, battle.Outcome);
        Assert.All(battle.Squads[0].Figures.Where(figure => figure.IsAlive), figure => Assert.Equal(0, figure.ShotsLeft));
    }

    [Fact]
    public void Shots_miss_as_often_as_the_accuracy_of_the_shooter_says()
    {
        UnitDef wall = Ogre with { Health = 100_000, Melee = new MeleeDef(10, 10_000, 400) };
        Battle battle = new(Rules, Open(), Setups([Archers with { Ranged = new RangedDef(10, 200, 8000, 200, 14000, 2500) }]), Setups([wall]), new Rng(1));
        battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1)));
        battle.Give(new BattleCommand(Battle.Defender, 1, SquadOrder.Hold));
        List<BattleEvent> events = [];
        for (int tick = 0; tick < 60 * Battle.TicksPerSecond; tick++)
        {
            events.AddRange(battle.Step());
        }

        Assert.All(battle.Squads[0].Figures, figure => Assert.Equal(0, figure.ShotsLeft));

        int hits = events.OfType<ShotFired>().Count(shot => shot.WillHit);
        Assert.InRange(hits, 800 * 20 / 100, 800 * 30 / 100);
        Assert.Equal(hits, events.OfType<FigureHit>().Count(hit => hit.Kind == HitKind.Shot));
    }

    [Fact]
    public void Two_sides_that_will_not_fight_end_in_a_stalemate()
    {
        Battle battle = new(Rules, Open(), Setups([Troopers]), Setups([Troopers]), new Rng(1));
        while (!battle.IsOver)
        {
            battle.Step();
        }

        Assert.Equal(BattleOutcome.Stalemate, battle.Outcome);
        Assert.Equal(Battle.StalemateTicks, battle.Tick);
    }

    [Fact]
    public void Attack_intervals_keep_their_exact_average()
    {
        // 1,030 ms is not a whole number of ticks. Rounding it up would cost 2% of all damage.
        UnitDef slow = Troopers with { Figures = 1, Melee = new MeleeDef(10, 1030, 400) };
        UnitDef wall = slow with { Health = 100_000 };
        Battle battle = new(Rules, Open(), Setups([wall]), Setups([wall]), new Rng(1));
        battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1)));
        List<int> hits = [];
        while (hits.Count < 101)
        {
            hits.AddRange(battle.Step().OfType<FigureHit>().Where(hit => hit.ByFigure == 0).Select(_ => battle.Tick));
        }

        Assert.InRange((hits[^1] - hits[0]) * Battle.TickMs, 102_900, 103_100);
    }

    [Fact]
    public void Orders_for_the_other_side_are_refused()
    {
        Battle battle = new(Rules, Open(), Setups([Troopers]), Setups([Ogre]), new Rng(1));
        Assert.False(battle.Give(new BattleCommand(Battle.Attacker, 1, SquadOrder.Retreat)));
        Assert.False(battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(0))));
        Assert.False(battle.Give(new BattleCommand(Battle.Attacker, 7, SquadOrder.Guard)));
    }

    /// <summary>Archers with the order to attack one squad of troopers, who do nothing but follow theirs.</summary>
    private static Battle ShootFromAfar(SquadOrder order)
    {
        Battle battle = new(Rules, Open(), Setups([Troopers]), Setups([Archers with { Ranged = new RangedDef(150, 2000, 8000, 60, 14000, 8000) }]), new Rng(1));
        battle.Give(new BattleCommand(Battle.Attacker, 0, order));
        battle.Give(new BattleCommand(Battle.Defender, 1, SquadOrder.AttackSquad(0)));
        while (!battle.IsOver)
        {
            battle.Step();
        }

        return battle;
    }

    internal static UnitDef Unit(string id, int figures, int health, int armour, int attack, int interval) => new(
        $"test:{id}", id, UnitRole.Infantry, 100, figures, health, armour, new MeleeDef(attack, interval, 400),
        null, 2000, 350, 600, [], "X");

    internal static Arena Open() => new(40, 26);

    private static Arena Ground(string name)
    {
        IEnumerable<GridPoint> column = Enumerable.Range(0, 26).Select(y => new GridPoint(20, y));
        return new Arena(40, 26, name switch
        {
            // One open tile in a wall across the whole field.
            "bridge" => column.Where(cell => cell.Y != 13),

            // Every second tile closed.
            "posts" => column.Where(cell => cell.Y % 2 == 0),

            // A pocket that opens away from the defenders, right in the way of the attackers.
            "pocket" => column.Where(cell => cell.Y is > 4 and < 22)
                .Concat(Enumerable.Range(13, 8).SelectMany(x => new[] { new GridPoint(x, 4), new GridPoint(x, 22) })),
            _ => throw new ArgumentException(name),
        });
    }

    internal static List<SquadSetup> Setups(IReadOnlyList<UnitDef> units) =>
        [.. units.Select((unit, index) => new SquadSetup(index, unit, 1, [.. Enumerable.Repeat(unit.Health, unit.Figures)]))];

    private static Battle Fight(Arena arena, IReadOnlyList<UnitDef> attackers, IReadOnlyList<UnitDef> defenders, int seed)
    {
        Battle battle = new(Rules, arena, Setups(attackers), Setups(defenders), new Rng((ulong)seed));
        BattleAi.PlayOut(battle);
        return battle;
    }
}
