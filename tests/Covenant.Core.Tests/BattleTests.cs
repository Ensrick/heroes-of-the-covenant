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
        Levels = new LevelRules(1000, 1000),
        ExperienceByRaces = [10000, 9000, 8000],
        HealingPerTurn = 1500,
        MostAvoidance = 6000,
        ArmyMaximumSquads = 12,
        HeroTraining = 1,
        StartingGold = 0,
        Trade = new TradeRules(10, 2000, 5, 4000, 5000),
        Food = new FoodRules(10, 2000, 1000, 2000),
        Surcharges = new SurchargeRules(Wary: 2500, Distant: 5000),
        Lord = new LordRules(Experience: 2500, Relief: 1500),
        StartingArmy = [],
        Charge = new ChargeRules(5000, 3000, 4000, 500, 40000),
        Poise = new PoiseRules(6000, 2500, 1500, 80, 1000, 4500, 2000, 7000, 2000, [5000, 8500, 12500, 17500, 25000], 500, 800, 1500, 4000, 600, 500, 1500, 3),
        Pricing = new PricingRules(4, 20, 2000, 2),
        Opponent = new OpponentRules(13000, 10000, 10, 10, 3000, 15, 13000, 0, 0),
        Wild = new WildRules(40, 0, 0, 1, 1, [], 10000, 0, 1, 3, 0),
        Sight = new SightRules(600, 1000, 200, 100),
        Resistance = new ResistanceRules(1000, 8000),
        Followers = new FollowerRules(3, 2, 700, 2500, 7500),
        Garrisons = new GarrisonRules(5000, 5000),
        Travellers = new TravellerRules(0, 0, 5, 3, 4, 10, 700, 3, 10, 50, new TradeRules(20, 2000, 10, 4000, 5000)),
        Difficulties = [],
    };

    private static readonly UnitDef Goblins = Unit("goblins", 6, 600, 0, 120, 1000);
    private static readonly UnitDef Troopers = Unit("troopers", 4, 1100, 25, 200, 1250);
    private static readonly UnitDef Ogre = Unit("ogre", 1, 6000, 50, 900, 2000) with { Radius = 700 };
    internal static readonly UnitDef Archers = Unit("archers", 4, 700, 0, 60, 1250) with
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
        Mass = 500,
        Melee = new MeleeDef(150, 1250, 400, 1000),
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
    public void Armour_and_defence_always_let_some_damage_through()
    {
        UnitDef wall = Ogre with { Armour = 300, Defence = 100 };
        Assert.Equal(25, Combat.ExpectedDamage(Rules, 200, 0, Troopers, wall, wall.Armour));
        Assert.Equal(1, Combat.ExpectedDamage(Rules, 1, 0, Troopers, wall, wall.Armour));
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
        Assert.Equal(17553439849977482294UL, Fight(Ground("posts"), [Goblins, Archers, Ogre, Riders], [Troopers, Archers, Riders, Spears], 42).Hash());

    /// <summary>The same from corner to corner, with rocks as they lie in the game.</summary>
    [Fact]
    public void Every_machine_computes_the_same_battle_between_corners() => Assert.Equal(
        10859038339339864801UL, Fight(ArenaFactory.Create(new Rng(42), 4, FieldLayout.Corners), [Goblins, Archers, Ogre, Riders], [Troopers, Archers, Riders, Spears], 42).Hash());

    [Theory]
    [InlineData("on foot")]
    [InlineData("mounted")]
    [InlineData("mixed")]
    public void Neither_side_has_an_advantage(string kind)
    {
        const int Battles = 400;
        UnitDef[] army = kind switch
        {
            "on foot" => [Troopers, Goblins],
            "mounted" => [Riders, Spears],
            _ => [Troopers, Riders, Archers, Spears],
        };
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
        Battle battle = new(Rules, Open(ring), Setups([Troopers]), Setups([Ogre]), new Rng(1));
        Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.MoveTo(BattlePoint.CentreOf(new GridPoint(20, 13))))));
        for (int tick = 0; tick < 12 * Battle.TicksPerSecond && battle.Squads[0].Order.Kind == OrderKind.Move; tick++)
        {
            battle.Step();
        }

        Assert.Equal(OrderKind.Guard, battle.Squads[0].Order.Kind);
        Assert.InRange(battle.Squads[0].Centre.X, 16_000, 24_000);
    }

    /// <summary>Whoever is pushed behind a rock on the last steps has to walk around it.</summary>
    [Fact]
    public void Nobody_is_left_behind_on_rocky_ground()
    {
        // It stands in the way, but nobody dies of it.
        UnitDef harmless = Ogre with { Melee = Ogre.Melee with { Attack = 0 } };
        for (int seed = 0; seed < 300; seed++)
        {
            Rng rng = new((ulong)seed);
            Arena arena = ArenaFactory.Create(rng, 10, seed % 2 == 0 ? FieldLayout.Sides : FieldLayout.Corners);
            Battle battle = new(Rules, arena, Setups([Troopers, Troopers, Troopers]), Setups([harmless]), rng);
            battle.Give(new BattleCommand(Battle.Defender, 3, SquadOrder.Hold));
            GridPoint cell = arena.NearestReachable(battle.Figures[0].Position.Cell, new GridPoint(rng.Between(8, 24), rng.Next(arena.Height)));
            BattlePoint goal = BattlePoint.CentreOf(cell);
            for (int squad = 0; squad < 3; squad++)
            {
                battle.Give(new BattleCommand(Battle.Attacker, squad, SquadOrder.MoveTo(goal)));
            }

            for (int tick = 0; tick < 40 * Battle.TicksPerSecond; tick++)
            {
                int[] walking = [.. battle.Squads.Where(squad => squad.Order.Kind == OrderKind.Move).Select(squad => squad.Index)];
                battle.Step();
                foreach (BattleSquad squad in walking.Select(index => battle.Squads[index]).Where(squad => squad.Order.Kind == OrderKind.Guard))
                {
                    Assert.All(squad.Figures, figure => Assert.True(figure.Position.SquaredDistanceTo(goal) < 2500L * 2500, $"seed {seed}: {figure.Position} to {goal}"));
                }
            }

            Assert.All(battle.Squads.Take(3), squad => Assert.NotEqual(OrderKind.Move, squad.Order.Kind));
        }
    }

    /// <summary>The line is clear, but the first whole step along it is rounded into the rock.</summary>
    [Fact]
    public void A_move_ends_even_when_rounding_leads_into_a_rock()
    {
        Battle battle = new(Rules, Open([new GridPoint(10, 5)]), Setups([Ogre with { Speed = 2000 }]), Setups([Troopers]), new Rng(1));
        foreach (BattlePoint goal in (BattlePoint[])[new(9100, 5000), new(11_900, 4990)])
        {
            battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.MoveTo(goal)));
            Run(battle, 10);
            Assert.Equal(OrderKind.Guard, battle.Squads[0].Order.Kind);
        }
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
        for (int seed = 0; seed < 200; seed++)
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
            Arena arena = ArenaFactory.Create(rng, crowd.Count, seed % 4 < 2 ? FieldLayout.Sides : FieldLayout.Corners);
            Battle battle = new(Rules, arena, Setups(crowd), Setups([wall]), rng);
            battle.Give(new BattleCommand(Battle.Defender, crowd.Count, SquadOrder.Hold));
            int bottom = arena.Height * BattlePoint.Tile;
            BattlePoint goal = new(rng.Next(arena.Width * BattlePoint.Tile * 3 / 4), rng.Next(3) switch { 0 => 0, 1 => bottom - 1, _ => rng.Next(bottom) });
            OrderAll(SquadOrder.MoveTo(goal));

            // In every second battle some stay and give way to nobody, right where the others have to pass.
            for (int squad = 0; seed % 2 == 1 && squad < crowd.Count; squad += 3)
            {
                battle.Give(new BattleCommand(Battle.Attacker, squad, SquadOrder.Hold));
            }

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
    public void Holding_squads_are_not_pushed_out_of_the_way()
    {
        Battle battle = new(Rules, Open(), Setups([Goblins, Goblins, Goblins, Ogre]), Setups([Ogre with { Health = 100_000 }]), new Rng(1));
        BattlePoint place = battle.Squads[4].Centre;
        battle.Give(new BattleCommand(Battle.Defender, 4, SquadOrder.Hold));
        for (int squad = 0; squad < 4; squad++)
        {
            battle.Give(new BattleCommand(Battle.Attacker, squad, SquadOrder.AttackSquad(4)));
        }

        Assert.NotEmpty(Run(battle, 30).OfType<FigureHit>());
        Assert.Equal(place, battle.Squads[4].Centre);
    }

    /// <summary>The player leads it away from the archers. Only a new shot may send it back.</summary>
    [Fact]
    public void A_squad_led_out_of_range_waits_there()
    {
        UnitDef bows = Archers with { Speed = 500, Ranged = new RangedDef(50, 1000, 8000, 60, 14000, FixedMath.Whole) };
        Battle battle = new(Rules, Open(), Setups([Troopers with { Speed = 4000 }]), Setups([bows]), new Rng(1));
        battle.Give(new BattleCommand(Battle.Defender, 1, SquadOrder.Hold));
        battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.MoveTo(new BattlePoint(27_000, 13_000))));
        Assert.Contains(Run(battle, 6), happened => happened is FigureHit { Kind: HitKind.Shot });

        BattlePoint refuge = new(20_000, 13_000);
        battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.MoveTo(refuge)));
        Run(battle, 4);
        Assert.Equal(OrderKind.Guard, battle.Squads[0].Order.Kind);
        Assert.All(battle.Squads[0].Figures, figure => Assert.InRange(figure.Position.X, 18_500, 21_500));
    }

    [Fact]
    public void A_waiting_squad_under_fire_from_two_sides_goes_for_one_of_them()
    {
        UnitDef bows = Archers with { Ranged = new RangedDef(20, 1000, 9000, 60, 14000, FixedMath.Whole) };
        Battle battle = new(Rules, Open(), Setups([Troopers]), Setups([bows, bows]), new Rng(1));
        foreach ((int squad, int y) in new[] { (0, 13_000), (1, 5_000), (2, 21_000) })
        {
            battle.Give(new BattleCommand(battle.Squads[squad].Side, squad, SquadOrder.MoveTo(new BattlePoint(20_000, y))));
        }

        // From 8 tiles away on both sides. The way to one of them takes 4 seconds.
        Run(battle, 11);
        Assert.Contains(Run(battle, 6), happened => happened is FigureHit { Kind: HitKind.Blow });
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
    public void Blows_miss_as_often_as_the_accuracy_of_the_attacker_says()
    {
        UnitDef wall = Ogre with { Health = 100_000, Melee = new MeleeDef(10, 10_000, 400) };
        Battle battle = new(Rules, Open(), Setups([Troopers with { Melee = Troopers.Melee with { Accuracy = 6000 } }]), Setups([wall]), new Rng(1));
        battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1)));
        battle.Give(new BattleCommand(Battle.Defender, 1, SquadOrder.Hold));
        List<BattleEvent> events = [];
        for (int tick = 0; tick < 60 * Battle.TicksPerSecond; tick++)
        {
            events.AddRange(battle.Step());
        }

        int[] attackers = [.. battle.Squads[0].Figures.Select(figure => figure.Id)];
        int missed = events.OfType<BlowMissed>().Count(blow => attackers.Contains(blow.ByFigure));
        int landed = events.OfType<FigureHit>().Count(hit => hit.Kind == HitKind.Blow && attackers.Contains(hit.ByFigure));
        Assert.True(missed + landed > 100, $"{missed + landed} blows");
        Assert.InRange(missed * 100 / (missed + landed), 40 - 8, 40 + 8);
        Assert.DoesNotContain(events, happened => happened is BlowMissed { ByFigure: var by } && !attackers.Contains(by));
    }

    /// <summary>Of the shots that would land, the target dodges as many as it can, but never more than the most.</summary>
    [Theory]
    [InlineData(4000, 40)]
    [InlineData(9000, 60)]
    public void Blows_and_shots_that_would_land_are_parried_or_dodged_as_often_as_the_target_can(int avoidance, int percent)
    {
        UnitDef wall = Ogre with { Health = 100_000, Melee = new MeleeDef(10, 10_000, 400), Avoidance = avoidance };
        Battle battle = new(Rules, Open(), Setups([Archers with { Ranged = new RangedDef(10, 200, 8000, 200, 14000, FixedMath.Whole) }]), Setups([wall]), new Rng(1));
        battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1)));
        battle.Give(new BattleCommand(Battle.Defender, 1, SquadOrder.Hold));
        List<BattleEvent> events = [];
        for (int tick = 0; tick < 60 * Battle.TicksPerSecond; tick++)
        {
            events.AddRange(battle.Step());
        }

        int dodged = events.OfType<FigureAvoided>().Count(avoided => avoided.Kind == HitKind.Shot);
        int landed = events.OfType<FigureHit>().Count(hit => hit.Kind == HitKind.Shot);
        Assert.Equal(events.OfType<ShotFired>().Count(), dodged + landed);
        Assert.InRange(dodged * 100 / (dodged + landed), percent - 5, percent + 5);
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

    private static List<BattleEvent> Run(Battle battle, int seconds)
    {
        List<BattleEvent> events = [];
        for (int tick = 0; tick < seconds * Battle.TicksPerSecond; tick++)
        {
            events.AddRange(battle.Step());
        }

        return events;
    }

    /// <summary>An army and the garrison beside it can be far more than twelve squads.</summary>
    [Fact]
    public void Everyone_finds_room_on_their_half_of_the_field()
    {
        IEnumerable<UnitDef> army = Enumerable.Repeat(Riders, 6).Concat(Enumerable.Repeat(Archers, 6));
        IEnumerable<UnitDef> garrison = Enumerable.Repeat(Spears, 7).Concat(Enumerable.Repeat(Archers, 5));
        Battle battle = new(Rules, Open(), Setups([.. army]), Setups([.. army, .. garrison]), new Rng(1));
        Assert.Equal(36, battle.Squads.Count);
        foreach (BattleSquad squad in battle.Squads)
        {
            foreach (BattlePoint place in squad.Figures.Select(figure => figure.Position))
            {
                Assert.Equal(squad.Side == Battle.Attacker, place.Cell.X < 20);
                Assert.All(battle.Squads.Where(other => other != squad), other => Assert.All(other.Figures, figure =>
                    Assert.True(Math.Max(Math.Abs(figure.Position.X - place.X), Math.Abs(figure.Position.Y - place.Y)) >= squad.Unit.Radius + other.Unit.Radius)));
            }
        }
    }

    internal static UnitDef Unit(string id, int figures, int health, int armour, int attack, int interval) => new(
        $"test:{id}", id, UnitRole.Infantry, 100, figures, health, armour, new MeleeDef(attack, interval, 400),
        null, 2000, 350, 600, [], "X", Mass: 80);

    /// <summary>Both sides start farther from each other than usual, so there is time for whatever they are told.</summary>
    internal static Arena Open(IEnumerable<GridPoint>? rocks = null) => new(40, 26, rocks, gap: 27 * BattlePoint.Tile);

    private static Arena Ground(string name)
    {
        IEnumerable<GridPoint> column = Enumerable.Range(0, 26).Select(y => new GridPoint(20, y));
        return Open(name switch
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
