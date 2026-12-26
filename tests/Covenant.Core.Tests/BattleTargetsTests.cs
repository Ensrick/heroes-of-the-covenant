using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Tests;

/// <summary>Whom captains go for, on small fields where everybody can see who is the right one. All kinds of captains agree on that.</summary>
public class BattleTargetsTests
{
    /// <summary>They stand a lot, so that a fight lasts as long as a test needs it.</summary>
    private static readonly UnitDef Foot = BattleTests.Unit("foot", 4, 20_000, 25, 150, 1250);

    private static readonly UnitDef Wall = Foot with { Id = "test:wall", Armour = 150 };

    private static readonly UnitDef Riders = BattleTests.Riders with { Health = 20_000 };

    private static readonly UnitDef Bows = Foot with
    {
        Id = "test:bows",
        Role = UnitRole.Missile,
        Health = 8000,
        Armour = 0,
        Speed = 1800,
        Melee = new MeleeDef(50, 1250, 400),
        Ranged = new RangedDef(150, 2000, 6500, 100, 14000, FixedMath.Whole),
    };

    [Fact]
    public void Nobody_runs_after_riders_in_circles_while_archers_are_near()
    {
        foreach (BattlePlan plan in BattlePlan.All)
        {
            Battle battle = LeadByHandTests.Start([Foot, Foot], [Riders, Bows], At(10, 11), At(10, 16), At(18, 13), At(24, 14));
            BeginToTease(battle, riders: 2);
            Lead(battle, plan, seconds: 20, () =>
            {
                Tease(battle, riders: 2);
                Assert.All(battle.Squads.Take(2), squad => Assert.NotEqual(2, squad.Quarry));
                return !battle.Squads.Take(2).All(squad => squad.Quarry == 3 && squad.Figures.Any(figure => figure.Victim >= 0));
            });
        }
    }

    [Fact]
    public void Riders_who_only_tease_neither_stop_a_line_nor_break_it()
    {
        Battle battle = LeadByHandTests.Start([Foot, Foot], [Riders, Foot], At(8, 11), At(8, 16), At(16, 13), At(36, 14));
        BeginToTease(battle, riders: 2);
        int before = battle.Squads[0].Centre.X;
        Lead(battle, BattlePlan.All[0], seconds: 0, () =>
        {
            Tease(battle, riders: 2);
            Assert.All(battle.Squads.Take(2), squad => Assert.NotEqual(2, squad.Quarry));
            return battle.Squads[0].Centre.X < before + (8 * BattlePoint.Tile);
        });
    }

    /// <summary>Riders who are struck while they gallop past somebody are not in a fight that holds them.</summary>
    [Fact]
    public void Nobody_joins_a_neighbour_who_strikes_at_riders_passing_by()
    {
        Battle battle = LeadByHandTests.Start([Foot, Foot, Foot, Foot], [Riders, Foot], At(18, 9), At(14, 9), At(10, 9), At(14, 15), At(28, 8), At(37, 23));
        LeadByHandTests.Give(battle, 4, SquadOrder.MoveTo(At(3, 8)));
        BeginToTease(battle, 4);
        bool isStruck = false;
        Lead(battle, BattlePlan.All[0], seconds: 0, () =>
        {
            isStruck |= battle.Squads.Take(3).Any(squad => squad.Figures.Any(figure => figure.Victim >= 0));
            Assert.NotEqual(SquadOrder.AttackSquad(4), battle.Squads[3].Order);
            return battle.Squads[4].Order.Kind == OrderKind.Move;
        });
        Assert.True(isStruck);
    }

    /// <summary>They wait for them, and that does not wear them out. Once the riders stop or fight, they can be caught.</summary>
    [Fact]
    public void Whoever_can_catch_nobody_waits_until_somebody_stands()
    {
        Battle battle = LeadByHandTests.Start([Foot], [Riders], At(10, 13), At(16, 13));
        BeginToTease(battle, riders: 1);
        BattlePoint place = battle.Squads[0].Centre;
        int end = battle.Tick + (10 * Battle.TicksPerSecond);
        Lead(battle, BattlePlan.All[0], seconds: 0, () =>
        {
            Tease(battle, riders: 1);
            return battle.Tick < end;
        });
        Assert.InRange(battle.Squads[0].Centre.SquaredDistanceTo(place), 0, 4L * BattlePoint.Tile * BattlePoint.Tile);
        LeadByHandTests.Give(battle, 1, SquadOrder.Hold);
        Lead(battle, BattlePlan.All[0], seconds: 5, () => battle.Squads[0].Quarry != 1);
    }

    [Fact]
    public void Slow_squads_help_against_riders_who_fight()
    {
        Battle battle = LeadByHandTests.Start([Foot, Foot], [Riders], At(16, 6), At(10, 20), At(18, 6));
        LeadByHandTests.Give(battle, 2, SquadOrder.AttackSquad(0));
        Lead(battle, BattlePlan.All[0], seconds: 5, () => battle.Squads[1].Order != SquadOrder.AttackSquad(2));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(1, 2)]
    public void Of_two_at_the_same_distance_the_one_who_is_hurt_comes_first(int part, int otherPart)
    {
        foreach (BattlePlan plan in BattlePlan.All)
        {
            SquadSetup[] enemies = [Hurt(0, part), Hurt(1, otherPart)];
            Battle battle = new(BattleTests.Rules, BattleTests.Open(), BattleTests.Setups([Foot]), enemies, new Rng(1));
            LeadByHandTests.Send(battle, (0, At(12, 13)), (1, At(18, 10)), (2, At(18, 16)));
            new BattleAi(Battle.Attacker, plan: plan).Act(battle);
            Assert.Equal(SquadOrder.AttackSquad(part > otherPart ? 1 : 2), battle.Squads[0].Order);
        }

        static SquadSetup Hurt(int id, int part) => new(id, Foot, 1, [.. Enumerable.Repeat(Foot.Health / part, Foot.Figures)]);
    }

    /// <summary>
    /// Nobody shoots on the way to somebody. In large battles there is always a better target somewhere, and archers walked from one
    /// to the next while others stood in range.
    /// </summary>
    [Theory]
    [InlineData(6, 10, 3)]
    [InlineData(8, 13, 2)]
    public void Archers_rather_shoot_than_walk_to_somebody_better(int way, int longerWay, int part)
    {
        foreach (BattlePlan plan in BattlePlan.All)
        {
            SquadSetup[] enemies = [new(0, Foot, 1, [.. Enumerable.Repeat(Foot.Health, Foot.Figures)]), new(1, Foot, 1, [.. Enumerable.Repeat(Foot.Health / part, Foot.Figures)])];
            Battle battle = new(BattleTests.Rules, BattleTests.Open(), BattleTests.Setups([Bows, Foot]), enemies, new Rng(1));
            LeadByHandTests.Send(battle, (0, At(12, 10)), (1, At(6, 10)), (2, At(12 + way, 10)), (3, At(12, 10 + longerWay)));
            new BattleAi(Battle.Attacker, plan: plan).Act(battle);
            Assert.Equal(SquadOrder.AttackSquad(2), battle.Squads[0].Order);
        }
    }

    [Fact]
    public void Of_two_at_the_same_distance_the_one_without_cover_comes_first()
    {
        foreach (BattlePlan plan in BattlePlan.All)
        {
            Battle battle = LeadByHandTests.Start([Foot], [Bows, Foot, Bows], At(12, 13), At(18, 9), At(19, 7), At(18, 17));
            new BattleAi(Battle.Attacker, plan: plan).Act(battle);
            Assert.Equal(SquadOrder.AttackSquad(3), battle.Squads[0].Order);
        }
    }

    [Fact]
    public void Riders_go_around_a_line_to_whoever_stands_alone_behind_it()
    {
        foreach (BattlePlan plan in BattlePlan.All)
        {
            Battle battle = LeadByHandTests.Start([Riders], [Wall, Bows], At(14, 13), At(20, 13), At(27, 13));
            LeadByHandTests.Give(battle, 1, SquadOrder.Hold);
            Lead(battle, plan, seconds: 15, () =>
            {
                Assert.DoesNotContain(battle.Squads[0].Figures, figure => figure.Victim >= 0 && battle.SquadOf(figure.Victim).Index == 1);
                return !battle.Squads[0].Figures.Any(figure => figure.Victim >= 0 && battle.SquadOf(figure.Victim).Index == 2);
            });
        }
    }

    [Fact]
    public void Riders_do_not_ride_through_a_line_that_leaves_no_way_around()
    {
        foreach (BattlePlan plan in BattlePlan.All)
        {
            Battle battle = LeadByHandTests.Start([Riders], [Foot, Foot, Foot, Foot, Foot, Foot, Bows], At(14, 12), At(20, 2), At(20, 6), At(20, 10), At(20, 14), At(20, 18), At(20, 23), At(27, 12));
            new BattleAi(Battle.Attacker, plan: plan).Act(battle);
            Assert.Equal(OrderKind.Attack, battle.Squads[0].Order.Kind);
            Assert.InRange(battle.Squads[0].Order.TargetSquad, 1, 6);
        }
    }

    /// <summary>
    /// Whoever has set out around one side stays on it, and does not ask twice a second whether the straight way is free. Riders once
    /// turned around at every thought, and stayed in one place for many seconds.
    /// </summary>
    [Fact]
    public void Nobody_turns_back_and_forth_on_the_way_around_somebody()
    {
        UnitDef men = BattleTests.Unit("men", 6, 5000, 0, 80, 1200) with { Melee = new MeleeDef(80, 1200, 450) };
        const int Battles = 20;
        int ways = 0;
        List<string> turns = [];
        for (int seed = 1; seed <= Battles; seed++)
        {
            Battle battle = new(BattleTests.Rules, BattleTests.Open(), BattleTests.Setups([.. Enumerable.Repeat(BattleTests.Riders, 6)]), BattleTests.Setups([men, men, BattleTests.Archers]), new Rng((ulong)seed));
            BattleAi[] captains = [new(Battle.Attacker), new(Battle.Defender)];
            Dictionary<int, (int Tick, SquadOrder Order, SquadOrder Before)> last = [];
            while (!battle.IsOver)
            {
                Array.ForEach(captains, captain => captain.Act(battle));
                foreach (BattleSquad squad in battle.Squads.Where(squad => squad.IsActive && squad.Unit.Role == UnitRole.Cavalry))
                {
                    (int tick, SquadOrder order, SquadOrder before) = last.GetValueOrDefault(squad.Index);
                    if (squad.Order == order)
                    {
                        continue;
                    }

                    ways += squad.Order.Kind == OrderKind.Move && order.Kind != OrderKind.Move ? 1 : 0;
                    bool isBack = squad.Order.Kind == OrderKind.Move && order.Kind == OrderKind.Move
                        ? IsBehind(squad.Centre, order.Destination, squad.Order.Destination)
                        : (squad.Order.Kind, squad.Order.TargetSquad) == (before.Kind, before.TargetSquad) && (squad.Order.Kind, order.Kind) is (OrderKind.Move, _) or (_, OrderKind.Move);
                    if (isBack && battle.Tick - tick <= Battle.TicksPerSecond)
                    {
                        turns.Add($"battle {seed}, tick {battle.Tick}, squad {squad.Index}: {before}, {order}, {squad.Order}");
                    }

                    last[squad.Index] = (battle.Tick, squad.Order, order);
                }

                battle.Step();
            }
        }

        Assert.True(ways > Battles / 4, $"Only {ways} ways around somebody.");
        Assert.True(turns.Count <= ways / 10, $"{turns.Count} turns on {ways} ways around somebody:\n" + string.Join('\n', turns));

        static bool IsBehind(BattlePoint from, BattlePoint before, BattlePoint now) =>
            ((before.X - from.X) * (long)(now.X - from.X)) + ((before.Y - from.Y) * (long)(now.Y - from.Y)) < 0;
    }

    /// <summary>Walking away from somebody who strikes only costs blood, however good a target behind others is.</summary>
    [Fact]
    public void Nobody_leaves_a_fight_to_walk_around_somebody()
    {
        UnitDef slow = Wall with { Speed = 1000 };
        UnitDef prize = Bows with { Health = 1000, Ranged = Bows.Ranged! with { Attack = 1000 } };
        foreach (BattlePlan plan in BattlePlan.All)
        {
            Battle battle = LeadByHandTests.Start([Foot], [slow, slow, prize], At(12, 13), At(12, 15), At(18, 13), At(24, 13));
            LeadByHandTests.Give(battle, 0, SquadOrder.AttackSquad(1));
            LeadByHandTests.Give(battle, 1, SquadOrder.AttackSquad(0));
            LeadByHandTests.Give(battle, 2, SquadOrder.Hold);
            BattleSquad squad = battle.Squads[0];
            while (squad.Figures.All(figure => figure.Victim < 0))
            {
                battle.Step();
            }

            int ticks = 0;
            Lead(battle, plan, seconds: 0, () =>
            {
                Assert.NotEqual(OrderKind.Move, squad.Order.Kind);
                return ++ticks < 5 * Battle.TicksPerSecond;
            });
        }
    }

    /// <summary>One of them is enough, and the others go to fight.</summary>
    [Fact]
    public void Somebody_stays_with_the_archers_while_riders_are_free_to_come_for_them()
    {
        foreach (BattlePlan plan in BattlePlan.All)
        {
            Battle battle = LeadByHandTests.Start([Foot, Foot, Bows], [Foot, Riders], At(10, 10), At(10, 15), At(7, 13), At(17, 11), At(12, 20));
            Lead(battle, plan, seconds: 0, () =>
            {
                // The riders only wait for a chance.
                int second = battle.Tick / Battle.TicksPerSecond;
                LeadByHandTests.Give(battle, 4, SquadOrder.MoveTo(At(second % 2 == 0 ? 8 : 12, 20)));
                return !battle.Squads.Take(2).Any(squad => squad.Quarry == 3 && squad.Figures.Any(figure => figure.Victim >= 0));
            });
            BattleSquad guard = battle.Squads.Take(2).Single(squad => squad.Quarry != 3);
            Assert.InRange(guard.Centre.SquaredDistanceTo(battle.Squads[2].Centre), 0, 16L * BattlePoint.Tile * BattlePoint.Tile);

            LeadByHandTests.Give(battle, 4, SquadOrder.AttackSquad(2));
            Lead(battle, plan, seconds: 8, () => guard.Quarry != 4);
        }
    }

    /// <summary>They would run back and forth between two who are as good as each other.</summary>
    [Fact]
    public void Nobody_changes_their_mind_on_the_way()
    {
        for (ulong seed = 1; seed <= 10; seed++)
        {
            Battle battle = new(BattleTests.Rules, BattleTests.Open(), BattleTests.Setups([Foot]), BattleTests.Setups([Foot, Foot]), new Rng(seed));
            LeadByHandTests.Send(battle, (0, At(12, 13)), (1, At(18, 9)), (2, At(18, 17)));
            HashSet<SquadOrder> orders = [];
            Lead(battle, null, seconds: 10, () =>
            {
                orders.Add(battle.Squads[0].Order);
                return !battle.Squads[0].Figures.Any(figure => figure.Victim >= 0);
            });
            Assert.Equal(OrderKind.Attack, Assert.Single(orders).Kind);
        }
    }

    /// <summary>Whoever has seen a battle does not know the next one, but the same battle always goes the same way.</summary>
    [Fact]
    public void The_seed_of_a_battle_decides_what_its_captains_like()
    {
        string[] battles = [.. Enumerable.Range(1, 12).Select(FirstTargets)];
        Assert.InRange(battles.Distinct().Count(), 3, 12);
        Assert.Equal(battles, Enumerable.Range(1, 12).Select(FirstTargets));

        static string FirstTargets(int seed)
        {
            UnitDef[] army = [Foot, Foot, Riders, Bows, Foot];
            Battle battle = new(BattleTests.Rules, BattleTests.Open(), BattleTests.Setups(army), BattleTests.Setups(army), new Rng((ulong)seed));
            int[] first = [.. battle.Squads.Select(_ => -1)];
            BattleAi[] captains = [new(Battle.Attacker), new(Battle.Defender)];
            while (first.Contains(-1) && !battle.IsOver)
            {
                Array.ForEach(captains, captain => captain.Act(battle));
                foreach (BattleSquad squad in battle.Squads.Where(squad => first[squad.Index] < 0 && squad.Order.Kind == OrderKind.Attack))
                {
                    first[squad.Index] = squad.Order.TargetSquad;
                }

                battle.Step();
            }

            return string.Join(' ', first);
        }
    }

    private static BattlePoint At(int x, int y) => new(x * BattlePoint.Tile, y * BattlePoint.Tile);

    /// <summary>A captain leads the first side for as long as something goes on.</summary>
    /// <param name="seconds">It may not take longer than this. 0 for a minute.</param>
    private static void Lead(Battle battle, BattlePlan? plan, int seconds, Func<bool> isGoingOn)
    {
        BattleAi captain = new(Battle.Attacker, plan: plan);
        for (int tick = 0; tick < (seconds == 0 ? 60 : seconds) * Battle.TicksPerSecond; tick++)
        {
            captain.Act(battle);
            battle.Step();
            if (!isGoingOn())
            {
                return;
            }
        }

        Assert.Fail("It takes too long.");
    }

    /// <summary>The captain is there once the riders have set out, because whoever stands can be caught.</summary>
    private static void BeginToTease(Battle battle, int riders)
    {
        foreach (BattleSquad squad in battle.Squads.Where(squad => squad.Side == Battle.Attacker))
        {
            LeadByHandTests.Give(battle, squad.Index, SquadOrder.Hold);
        }

        for (int tick = 0; tick < 2 * Battle.TicksPerSecond; tick++)
        {
            Tease(battle, riders);
            battle.Step();
        }
    }

    /// <summary>Riders go around the first side in a circle, always out of reach.</summary>
    private static void Tease(Battle battle, int riders)
    {
        const int Distance = 8 * BattlePoint.Tile;
        (BattlePoint at, SquadOrder order) = (battle.Squads[riders].Centre, battle.Squads[riders].Order);
        if (order.Kind == OrderKind.Move && at.SquaredDistanceTo(order.Destination) > 4L * BattlePoint.Tile * BattlePoint.Tile)
        {
            return;
        }

        // Above them, at their right, below them and at their left. From the closest of these they go on to the next.
        BattlePoint[] squads = [.. battle.Squads.Where(squad => squad.Side == Battle.Attacker).Select(squad => squad.Centre)];
        (int x, int y) = ((int)squads.Average(centre => centre.X), (int)squads.Average(centre => centre.Y));
        BattlePoint[] stations = [.. Torus.Directions.Take(Torus.StraightDirections).Select(way => battle.Arena.Clamp(new BattlePoint(x + (way.X * Distance), y + (way.Y * Distance))))];
        int closest = stations.Index().MinBy(station => station.Item.SquaredDistanceTo(at)).Index;
        LeadByHandTests.Give(battle, riders, SquadOrder.MoveTo(stations[(closest + 1) % stations.Length]));
    }
}
