using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Tests;

/// <summary>
/// Shots of an element, and shots that burst where they come down, as in docs/design/battles.md. The example is somebody large who
/// throws a few pots of hot water and then fights with a club. All dice about damage and force are taken out.
/// </summary>
public class BurstTests
{
    private const string Water = "test:water";
    private const string Order = "test:order";
    private const string Life = "test:life";

    private static readonly GameRules Rules = BattleTests.Rules with
    {
        RollMinimum = FixedMath.Whole,
        RollMaximum = FixedMath.Whole,
        CriticalChance = 0,
        CriticalDamage = 30_000,
        Poise = BattleTests.Rules.Poise with { Roll = 0 },
        Pricing = BattleTests.Rules.Pricing with { Swept = 2000, Burst = 20_000 },
    };

    private static readonly BurstDef Pot = new(Radius: 1000, Share: 5000);

    /// <summary>One large figure with three pots that always hit whom they are meant for.</summary>
    private static readonly UnitDef Kettle = BattleTests.Unit("kettle-ogre", 1, 1_000_000, 0, 668, 2000) with
    {
        Role = UnitRole.Creature,
        Mass = 300,
        Radius = 700,
        Melee = new MeleeDef(668, 2000, 700, 5000, Sweep: new SweepDef(Arc: 130, Targets: 4, Share: 5000)),
        Ranged = new RangedDef(400, 3000, 6000, 3, 10_000, FixedMath.Whole, 2000, Element: Water, Burst: Pot),
    };

    /// <summary>A figure of a squad that does the same and is not large. It has pots until the end of every battle.</summary>
    private static readonly UnitDef Thrower = BattleTests.Unit("pot-thrower", 1, 1_000_000, 0, 1000, 1200) with
    {
        Ranged = Kettle.Ranged! with { IntervalMs = 1000, Shots = 1000 },
    };

    /// <summary>Its pot is in the air for so long that much can happen meanwhile, and there is only one. It reaches far.</summary>
    private static readonly UnitDef Lobber = Thrower with { Speed = 3000, Ranged = Thrower.Ranged! with { ProjectileSpeed = 1000, Shots = 1, Burst = Pot with { Radius = 2500 } } };

    /// <summary>They stand still, hardly ever strike, and last. The figures of a squad stand 900 milli-tiles apart.</summary>
    private static readonly UnitDef Crowd = BattleTests.Unit("crowd", 6, 1_000_000, 0, 10, 60_000) with { Speed = 0 };
    private static readonly UnitDef Wall = Crowd with { Id = "test:wall", Figures = 1 };

    /// <summary>Where a shot can come down that misses somebody, seen from them.</summary>
    private static readonly (int X, int Y)[] Misses =
    [
        (1500, 0), (1386, 574), (1061, 1061), (574, 1386), (0, 1500), (-574, 1386), (-1061, 1061), (-1386, 574),
        (-1500, 0), (-1386, -574), (-1061, -1061), (-574, -1386), (0, -1500), (574, -1386), (1061, -1061), (1386, -574),
    ];

    /// <summary>Armour and defence are of no use against hot water, and resistance against water is of none against steel. Enchanted ones add to both.</summary>
    [Theory]
    [InlineData(0, 0, 0, 0, 0, 0, 400, 400)]
    [InlineData(60, 0, 0, 0, 0, 0, 250, 400)]
    [InlineData(0, 40, 0, 0, 0, 0, 286, 400)]
    [InlineData(60, 0, 1500, 0, 0, 0, 250, 340)]
    [InlineData(60, 0, 8000, 0, 0, 0, 250, 80)]
    [InlineData(0, 0, -2000, 0, 0, 0, 400, 480)]
    [InlineData(60, 0, 1500, 400, 400, 0, 270, 372)]
    [InlineData(60, 0, 1500, 400, 0, 400, 269, 370)]
    public void Only_resistance_helps_against_a_shot_of_an_element(int armour, int defence, int resists, int order, int life, int water, int steel, int hotWater)
    {
        UnitDef wall = Wall with { Armour = armour, Defence = defence };
        Dictionary<string, int> magic = new() { [Order] = order, [Life] = life, [Water] = water };
        Assert.Equal(steel, FirstShot(Thrower with { Ranged = Thrower.Ranged! with { Element = null, Burst = null } }, wall).Damage);
        Assert.Equal(hotWater, FirstShot(Thrower with { Ranged = Thrower.Ranged! with { Burst = null } }, wall).Damage);
        Assert.Equal(hotWater, FirstShot(Thrower, wall).Damage);

        FigureHit FirstShot(UnitDef thrower, UnitDef target)
        {
            Battle battle = new(
                Rules, Close(), [new SquadSetup(0, thrower, 1, [thrower.Health], Magic: new StrikingMagic(new Dictionary<string, int>(), magic))],
                [new SquadSetup(1, target, 1, [target.Health], Resistance: new Dictionary<string, int> { [Water] = resists })], new Rng(1));
            return Until<FigureHit>(battle, hit => hit is { ByFigure: 0, Kind: HitKind.Shot });
        }
    }

    [Fact]
    public void Nobody_is_better_at_throwing_an_element_at_some_than_at_others()
    {
        Assert.Equal(400, First(Thrower with { StrongAgainst = [UnitRole.Infantry] }).Damage);
        Assert.Equal(500, First(Thrower with { StrongAgainst = [UnitRole.Infantry], Ranged = Thrower.Ranged! with { Element = null } }).Damage);

        static FigureHit First(UnitDef thrower) => Until<FigureHit>(Start(thrower, Wall), hit => hit is { ByFigure: 0, Kind: HitKind.Shot });
    }

    /// <summary>The one that it was meant for gets all of it, now and then three times as much, and the others half of it. Each of them is hit once.</summary>
    [Theory]
    [InlineData(0, 340)]
    [InlineData(FixedMath.Whole, 1020)]
    public void Those_beside_the_victim_get_their_share(int criticalChance, int direct)
    {
        Battle battle = new(
            Rules, Close(), BattleTests.Setups([Thrower with { CriticalChance = criticalChance }]),
            [new SquadSetup(1, Crowd with { Armour = 60 }, 1, [.. Enumerable.Repeat(Crowd.Health, Crowd.Figures)], Resistance: new Dictionary<string, int> { [Water] = 1500 })], new Rng(1));
        List<Landing> landings = Watch(battle, seconds: 5);
        Assert.NotEmpty(landings);
        Assert.All(landings, landing =>
        {
            Assert.True(landing.Hits.Count >= 4, $"{landing.Hits.Count} hit");
            Assert.Equal(landing.Hits.Count, landing.Hits.DistinctBy(hit => hit.Figure).Count());
            Assert.All(landing.Hits, hit => Assert.Equal(
                hit.Figure == landing.Shot.AtFigure ? (HitKind.Shot, direct, criticalChance > 0) : (HitKind.Burst, 170, false), (hit.Kind, hit.Damage, hit.IsCritical)));
        });
    }

    [Fact]
    public void It_rolls_like_every_shot()
    {
        GameRules rules = Rules with { RollMinimum = 8000, RollMaximum = 12_000 };
        Battle battle = new(rules, Close(), BattleTests.Setups([Thrower]), BattleTests.Setups([Crowd]), new Rng(1));
        List<FigureHit> hits = [.. Watch(battle, seconds: 30).SelectMany(landing => landing.Hits)];
        Assert.All(hits, hit => Assert.InRange(hit.Damage, hit.Kind == HitKind.Shot ? 320 : 160, hit.Kind == HitKind.Shot ? 480 : 240));
        Assert.True(hits.Select(hit => hit.Damage).Distinct().Count() > 50);
    }

    [Theory]
    [InlineData(350, 1350)]
    [InlineData(800, 1800)]
    public void It_reaches_everybody_whose_body_it_touches(int radius, int reach)
    {
        Battle battle = Start(Kettle, Wall with { Radius = radius });
        LeadByHandTests.Give(battle, 0, SquadOrder.Hold);
        battle.Step();
        BattlePoint at = battle.Figures[1].Position;
        Assert.Equal([1], battle.ReachedBy(new BattlePoint(at.X, at.Y + reach), Battle.Defender, Pot));
        Assert.Empty(battle.ReachedBy(new BattlePoint(at.X, at.Y + reach + 1), Battle.Defender, Pot));
        Assert.Empty(battle.ReachedBy(at, Battle.Attacker, Pot));
    }

    /// <summary>In the middle of a battle: exactly those enemies are hit who stand in reach of the place, and never a friend, also when it misses.</summary>
    [Fact]
    public void Whoever_stands_in_reach_is_hit_and_nobody_else()
    {
        UnitDef throwers = Thrower with { Figures = 4, Ranged = Thrower.Ranged! with { Accuracy = 5000, Range = 9000 } };
        UnitDef footmen = BattleTests.Unit("footmen", 6, 1_000_000, 0, 5, 1200);
        Battle battle = new(Rules, BattleTests.Open(), BattleTests.Setups([throwers, footmen, footmen]), BattleTests.Setups([footmen, footmen, footmen]), new Rng(3));
        LeadByHandTests.Send(battle, (0, At(13, 13)), (1, At(18, 11)), (2, At(18, 15)), (3, At(20, 9)), (4, At(20, 13)), (5, At(20, 17)));
        LeadByHandTests.Give(battle, 0, SquadOrder.Hold);
        List<Landing> landings = Watch(battle, seconds: 60);
        Assert.True(landings.Count > 100, $"{landings.Count} pots");
        Assert.All(landings, landing =>
        {
            Assert.Equal(landing.Shot.Place ?? landing.Before[landing.Shot.AtFigure], landing.At);
            Assert.Equal(landing.Shot.WillHit, landing.Shot.Place is null);
            int[] reached = [.. battle.Squads.Where(squad => squad.Side == Battle.Defender).SelectMany(squad => squad.Figures).Select(figure => figure.Id)
                .Where(id => landing.Before[id].SquaredDistanceTo(landing.At) <= 1350 * 1350)];
            Assert.Equal(reached, landing.Hits.Select(hit => hit.Figure).Order());
            Assert.All(landing.Hits, hit => Assert.Equal(landing.Shot.WillHit && hit.Figure == landing.Shot.AtFigure ? (HitKind.Shot, 400) : (HitKind.Burst, 200), (hit.Kind, hit.Damage)));
        });
        Assert.Contains(landings, landing => landing.Shot.WillHit && landing.Hits.Count >= 4);
        Assert.Contains(landings, landing => !landing.Shot.WillHit && landing.Hits.Count >= 2);
        Assert.Contains(landings, landing => landing.Hits.Count == 0);
    }

    [Fact]
    public void A_miss_comes_down_beside_whom_it_was_meant_for()
    {
        UnitDef clumsy = Thrower with { Ranged = Thrower.Ranged! with { Accuracy = 0, IntervalMs = 200 } };
        Battle battle = Start(clumsy, Wall);
        BattlePoint at = battle.Figures[1].Position;
        List<Landing> landings = Watch(battle, seconds: 30);
        Assert.True(landings.Count > 100);
        Assert.All(landings, landing => Assert.Contains((landing.At.X - at.X, landing.At.Y - at.Y), Misses));
        Assert.Equal(Misses.Length, landings.Select(landing => landing.At).Distinct().Count());

        // Somebody alone is out of it, but a wide one still reaches them.
        Assert.All(landings, landing => Assert.Empty(landing.Hits));
        landings = Watch(Start(clumsy with { Ranged = clumsy.Ranged! with { Burst = Pot with { Radius = 1200 } } }, Wall), seconds: 5);
        Assert.NotEmpty(landings);
        Assert.All(landings, landing => Assert.Equal((HitKind.Burst, 200), (Assert.Single(landing.Hits).Kind, landing.Hits[0].Damage)));
    }

    [Fact]
    public void What_would_miss_the_field_comes_down_at_its_edge()
    {
        Battle battle = new(Rules, BattleTests.Open(), BattleTests.Setups([Thrower with { Ranged = Thrower.Ranged! with { Accuracy = 0, IntervalMs = 200 } }]), BattleTests.Setups([Wall with { Speed = 2000 }]), new Rng(1));
        LeadByHandTests.Send(battle, (0, At(15, 1)), (1, At(20, 1)));
        LeadByHandTests.Give(battle, 1, SquadOrder.Hold);
        BattlePoint at = battle.Figures[1].Position;
        BattlePoint[] places = [.. Misses.Select(way => new BattlePoint(at.X + way.X, Math.Max(0, at.Y + way.Y)))];
        ShotFired[] shots = [.. Run(battle, seconds: 30).OfType<ShotFired>()];
        Assert.Contains(shots, shot => shot.Place!.Value.Y == 0);
        Assert.All(shots, shot => Assert.Contains(shot.Place!.Value, places));
    }

    [Fact]
    public void Rocks_give_cover()
    {
        BurstDef wide = Pot with { Radius = 3000 };
        GridPoint rock = new(31, 13);
        (Battle open, Battle covered) = (StandStill([]), StandStill([rock]));
        BattlePoint at = open.Figures[1].Position;
        Assert.Equal(new BattlePoint(33_500, 13_000), at);
        Assert.Equal(at, covered.Figures[1].Position);
        foreach (BattlePoint place in (BattlePoint[])[new(at.X - 3000, at.Y + 500), BattlePoint.CentreOf(rock)])
        {
            Assert.Equal([1], open.ReachedBy(place, Battle.Defender, wide));
            Assert.Empty(covered.ReachedBy(place, Battle.Defender, wide));
        }

        static Battle StandStill(GridPoint[] rocks)
        {
            Battle battle = new(Rules, BattleTests.Open(rocks), BattleTests.Setups([Wall]), BattleTests.Setups([Wall]), new Rng(1));
            battle.Step();
            return battle;
        }
    }

    /// <summary>Whoever dodges gets nothing of it, and those around them their share all the same.</summary>
    [Fact]
    public void Only_the_shot_itself_can_be_avoided()
    {
        Battle battle = Start(Thrower with { Ranged = Thrower.Ranged! with { IntervalMs = 400 } }, Crowd with { Avoidance = 6000 });
        List<BattleEvent> events = Run(battle, seconds: 60);
        int shots = events.OfType<ShotBurst>().Count();
        FigureAvoided[] avoided = [.. events.OfType<FigureAvoided>()];
        Assert.InRange(avoided.Length * 100 / shots, 50, 70);
        Assert.All(avoided, one => Assert.Equal(HitKind.Shot, one.Kind));
        Assert.Equal(shots - avoided.Length, events.Count(one => one is FigureHit { Kind: HitKind.Shot }));
        Assert.True(events.Count(one => one is FigureHit { Kind: HitKind.Burst }) >= 3 * shots);
    }

    /// <summary>What is left of a blow or an arrow after a kill hits the next one. A burst has hit everybody around it already.</summary>
    [Fact]
    public void Nothing_carries_over_to_somebody_out_of_reach()
    {
        UnitDef two = Crowd with { Figures = 2, Health = 10 };
        UnitDef thrower = Thrower with { Ranged = Thrower.Ranged! with { Burst = Pot with { Radius = 500 } } };
        Assert.Equal(1, FallenAtOnce(Start(thrower, two)));
        Assert.Equal(2, FallenAtOnce(Start(thrower with { Ranged = thrower.Ranged! with { Burst = null } }, two)));

        // Its blows are those of everybody else.
        Battle battle = Start(thrower, Crowd with { Health = 100 });
        GoIn(battle);
        Assert.True(FallenAtOnce(battle) > 1);

        static int FallenAtOnce(Battle battle)
        {
            while (true)
            {
                if (battle.Step().OfType<FigureDied>().Count() is > 0 and int fallen)
                {
                    return fallen;
                }
            }
        }
    }

    /// <summary>The poise of the victims is 800,000. The whole force is twice as much, and the others get their share of it, away from the place.</summary>
    [Theory]
    [InlineData(8000, Stagger.ThrownBack, 384)]
    [InlineData(5000, Stagger.Heavy, 0)]
    public void The_others_are_thrown_away_from_the_place(int share, Stagger expected, int flight)
    {
        UnitDef thrower = Thrower with { Mass = 400, Ranged = Thrower.Ranged! with { Force = 4000, Attack = 100, Burst = new BurstDef(1000, share) } };
        Battle battle = Start(thrower, Crowd with { Health = 1000 });
        Assert.Equal(800_000, battle.Squads[1].Poise);
        BattlePoint[] before = [.. battle.Figures.Select(figure => figure.Position)];
        BattleEvent[] events = [];
        ShotBurst? burst = null;
        while (burst is null)
        {
            events = [.. battle.Step()];
            burst = events.OfType<ShotBurst>().FirstOrDefault();
        }

        FigureHit direct = Assert.Single(events.OfType<FigureHit>(), hit => hit.Kind == HitKind.Shot);
        int[] others = [.. events.OfType<FigureHit>().Where(hit => hit.Kind == HitKind.Burst).Select(hit => hit.Figure)];
        Assert.True(others.Length >= 3);
        Assert.Equal(before[direct.Figure], burst.At);
        Assert.Contains(events, one => one is FigureStaggered { Stagger: Stagger.KnockedDown } stagger && stagger.Figure == direct.Figure);
        Assert.Equal(others.Order(), events.OfType<FigureStaggered>().Where(one => one.Stagger == expected).Select(one => one.Figure).Order());
        foreach (int figure in others)
        {
            (int x, int y) = battle.Figures[figure].Thrown;
            Assert.InRange(FixedMath.Sqrt(((long)x * x) + ((long)y * y)), Math.Max(0, flight - 2), flight);

            // Straight away from the place: the way there and the flight have the same direction.
            (long awayX, long awayY) = (before[figure].X - burst.At.X, before[figure].Y - burst.At.Y);
            Assert.True((x * awayX) + (y * awayY) >= 0);
            Assert.InRange(Math.Abs((x * awayY) - (y * awayX)), 0, 1800);
        }
    }

    [Fact]
    public void Those_whom_it_kills_fly_as_well()
    {
        // Somebody else stays, or the battle would end before they have come down.
        UnitDef thrower = Thrower with { Ranged = Thrower.Ranged! with { Force = 30_000 } };
        Battle battle = new(Rules, Close(), BattleTests.Setups([thrower]), BattleTests.Setups([Crowd with { Health = 10 }, Wall]), new Rng(1));
        BattlePoint[] before = [.. battle.Figures.Select(figure => figure.Position)];
        BattleEvent[] events = [];
        while (!Array.Exists(events, one => one is FigureDied))
        {
            events = [.. battle.Step()];
        }

        int[] dead = [.. events.OfType<FigureDied>().Select(one => one.Figure)];
        Assert.True(dead.Length >= 4);
        LeadByHandTests.Give(battle, 0, SquadOrder.Hold);
        Run(battle, seconds: 1);
        Assert.All(dead, figure => Assert.True(battle.Figures[figure].Position.SquaredDistanceTo(before[figure]) > 300 * 300, $"{figure} lies where it stood."));
    }

    [Fact]
    public void Everybody_whom_it_hits_knows_who_threw_it()
    {
        Battle battle = new(Rules, BattleTests.Open(), BattleTests.Setups([Thrower]), BattleTests.Setups([Wall with { Speed = 2000 }, Wall with { Speed = 2000 }]), new Rng(1));
        LeadByHandTests.Send(battle, (0, At(8, 13)), (1, At(20, 13)), (2, At(20, 14)));
        Assert.Equal([-1, -1, -1], battle.Squads.Select(squad => squad.LastShooter));
        Array.ForEach([1, 2], squad => LeadByHandTests.Give(battle, squad, SquadOrder.Hold));
        LeadByHandTests.Give(battle, 0, SquadOrder.AttackSquad(1));
        Assert.Equal(1, Until<ShotFired>(battle, _ => true).AtFigure);
        Until<ShotBurst>(battle, _ => true);
        Assert.Equal([-1, 0, 0], battle.Squads.Select(squad => squad.LastShooter));
    }

    /// <summary>Somebody else kills the one whom it was meant for while it flies. It comes down where they lie, and only those around them are hit.</summary>
    [Fact]
    public void It_bursts_where_the_victim_has_fallen()
    {
        UnitDef archer = BattleTests.Unit("archer", 1, 1_000_000, 0, 10, 60_000) with { Ranged = new RangedDef(1000, 10_000, 15_000, 1, 20_000, FixedMath.Whole) };
        Battle battle = new(
            Rules, BattleTests.Open(), BattleTests.Setups([Lobber, archer]), BattleTests.Setups([Wall with { Speed = 2000, Health = 100 }, Wall with { Speed = 2000 }]), new Rng(1));
        Send(battle, (0, At(15, 13)), (1, At(10, 13)), (2, At(20, 13)), (3, At(20, 14)));
        Assert.Equal(2, ThrowAt(battle, 2).AtFigure);
        Assert.True(battle.Give(new WeaponChoice(Battle.Attacker, 1, HandToHand: false)));
        LeadByHandTests.Give(battle, 1, SquadOrder.AttackSquad(2));
        Until<FigureDied>(battle, died => died.Figure == 2);
        AssertBurst(battle, victim: 2, hit: [3]);
    }

    /// <summary>The one whom it was meant for leaves the field while it flies, or the one who has thrown it does.</summary>
    [Theory]
    [InlineData(2, 38)]
    [InlineData(0, 6)]
    public void It_bursts_when_somebody_has_left_meanwhile(int leaves, int victimAt)
    {
        UnitDef walker = Wall with { Speed = 2000 };
        Battle battle = new(Rules, BattleTests.Open(), BattleTests.Setups([Lobber, walker]), BattleTests.Setups([walker, walker]), new Rng(1));
        Send(battle, (0, At(victimAt - 5, 13)), (1, At(10, 24)), (2, At(victimAt, 13)), (3, At(victimAt, 14)));
        ThrowAt(battle, 2);
        LeadByHandTests.Give(battle, leaves, SquadOrder.Retreat);
        Until<SquadEscaped>(battle, left => left.Squad == leaves);
        AssertBurst(battle, victim: 2, hit: leaves == 2 ? [3] : [2, 3]);
    }

    /// <summary>Somebody alone is closer, but the pots go where most of them stand, unless the player wants something else.</summary>
    [Fact]
    public void It_is_thrown_at_the_crowd_and_not_at_somebody_alone()
    {
        UnitDef lone = Wall with { Speed = 2000 };
        Battle battle = new(Rules, BattleTests.Open(), BattleTests.Setups([Thrower]), BattleTests.Setups([lone, Crowd with { Figures = 5, Speed = 2000 }]), new Rng(1));
        LeadByHandTests.Send(battle, (0, At(14, 13)), (1, At(17, 11)), (2, At(19, 14)));
        Array.ForEach([1, 2], squad => LeadByHandTests.Give(battle, squad, SquadOrder.Hold));
        Assert.True(battle.Figures[1].Position.SquaredDistanceTo(battle.Figures[0].Position) < battle.Squads[2].Figures.Min(figure => figure.Position.SquaredDistanceTo(battle.Figures[0].Position)));
        Assert.All(Shots(seconds: 10), shot => Assert.Equal(2, battle.SquadOf(shot.AtFigure).Index));
        LeadByHandTests.Give(battle, 0, SquadOrder.AttackSquad(1));
        Assert.All(Shots(seconds: 10), shot => Assert.Equal(1, battle.SquadOf(shot.AtFigure).Index));

        List<ShotFired> Shots(int seconds)
        {
            List<ShotFired> shots = [.. Run(battle, seconds).OfType<ShotFired>()];
            Assert.True(shots.Count > 5);
            return shots;
        }
    }

    /// <summary>Nobody turns to and fro between two who are as good. They stay with the one that they aimed at first, also when the other one is closer now.</summary>
    [Fact]
    public void Of_two_who_are_as_good_it_stays_with_the_first()
    {
        // No pot pushes them, so they get where they are sent.
        UnitDef lone = Wall with { Speed = 2000, Mass = 5000 };
        Battle battle = new(Rules, BattleTests.Open(), BattleTests.Setups([Thrower]), BattleTests.Setups([lone, lone]), new Rng(1));
        LeadByHandTests.Send(battle, (0, At(13, 13)), (1, At(18, 11)), (2, At(18, 16)));
        LeadByHandTests.Give(battle, 0, SquadOrder.Hold);
        LeadByHandTests.Give(battle, 2, SquadOrder.Hold);
        LeadByHandTests.Give(battle, 1, SquadOrder.Hold);
        Assert.Equal(1, Until<ShotFired>(battle, _ => true).AtFigure);

        // Without another order it would go for the thrower once it is there.
        LeadByHandTests.Give(battle, 1, SquadOrder.MoveTo(new BattlePoint(18_500, 10_200)));
        List<BattleEvent> events = [];
        while (battle.Squads[1].Order.Kind == OrderKind.Move)
        {
            Assert.True(battle.Tick < 60 * Battle.TicksPerSecond);
            events.AddRange(battle.Step());
        }

        LeadByHandTests.Give(battle, 1, SquadOrder.Hold);
        ShotFired[] shots = [.. events.Concat(Run(battle, seconds: 10)).OfType<ShotFired>()];
        Assert.True(battle.Figures[1].Position.SquaredDistanceTo(battle.Figures[0].Position) > battle.Figures[2].Position.SquaredDistanceTo(battle.Figures[0].Position));
        Assert.True(shots.Length > 5);
        Assert.All(shots, shot => Assert.Equal(1, shot.AtFigure));
    }

    /// <summary>It walks until somebody is in range, stands while it throws all that it has, and only then goes in.</summary>
    [Fact]
    public void Somebody_large_throws_everything_and_then_fights_hand_to_hand()
    {
        Battle battle = new(Rules, BattleTests.Open(), BattleTests.Setups([Kettle]), BattleTests.Setups([Wall with { Mass = 5000 }]), new Rng(1));
        LeadByHandTests.Give(battle, 0, SquadOrder.AttackSquad(1));
        List<BattlePoint> thrownFrom = [];
        int outOfShots = 0;
        IReadOnlyList<BattleEvent> events = [];
        while (!events.Any(one => one is FigureHit { ByFigure: 0, Kind: HitKind.Blow }))
        {
            Assert.True(battle.Tick < 60 * Battle.TicksPerSecond);
            events = battle.Step();
            thrownFrom.AddRange(events.OfType<ShotFired>().Select(_ => battle.Figures[0].Position));
            outOfShots += events.Count(one => one is SquadOutOfShots);
        }

        Assert.Equal(3, thrownFrom.Count);
        Assert.Single(thrownFrom.Distinct());
        Assert.Equal(1, outOfShots);
        Assert.InRange(FixedMath.Sqrt(thrownFrom[0].SquaredDistanceTo(battle.Figures[1].Position)), 6500, 7050);
    }

    [Fact]
    public void Whoever_holds_a_place_throws_from_there_and_stays()
    {
        Battle battle = Start(Kettle, Wall);
        LeadByHandTests.Give(battle, 0, SquadOrder.Hold);
        BattlePoint place = battle.Figures[0].Position;
        List<BattleEvent> events = Run(battle, seconds: 30);
        Assert.Equal(3, events.OfType<ShotFired>().Count());
        Assert.Equal(place, battle.Figures[0].Position);
    }

    /// <summary>Whoever stands in front of it gets the club, and the pots are for later.</summary>
    [Fact]
    public void It_keeps_its_shots_while_somebody_is_in_reach_or_when_it_is_told_to()
    {
        UnitDef heavy = Wall with { Mass = 5000 };
        Battle battle = new(Rules, new Arena(40, 26, gap: 3 * BattlePoint.Tile / 2), BattleTests.Setups([Kettle]), BattleTests.Setups([heavy]), new Rng(1));
        AssertStrikes(battle, seconds: 10);

        battle = Start(Kettle, heavy);
        GoIn(battle);
        AssertStrikes(battle, seconds: 10);

        static void AssertStrikes(Battle battle, int seconds)
        {
            List<BattleEvent> events = Run(battle, seconds);
            Assert.Empty(events.OfType<ShotFired>());
            Assert.Contains(events, one => one is FigureHit { ByFigure: 0, Kind: HitKind.Blow });
            Assert.Equal(3, battle.Figures[0].ShotsLeft);
        }
    }

    /// <summary>A swing hits several and so does a burst, but neither counts for the other.</summary>
    [Fact]
    public void The_damage_per_second_counts_those_beside_the_victim()
    {
        Battle battle = Start(Kettle with { Ranged = Kettle.Ranged! with { Accuracy = 8000 } }, Wall with { Mass = 5000 });
        battle.Step();
        BattleFigure figure = battle.Figures[0];
        Assert.Equal(1, figure.Victim);
        Assert.Equal(400 * 8 / 10 * 1000 / 3000 * 2, battle.DamagePerSecond(figure));
        GoIn(battle);
        Until<FigureHit>(battle, hit => hit is { ByFigure: 0, Kind: HitKind.Blow });
        Assert.Equal(668 / 2 * 13 / 10, battle.DamagePerSecond(figure));
    }

    /// <summary>With all dice, and with captains on both sides. The number was worked out once, and every machine has to come to the same.</summary>
    [Fact]
    public void Every_machine_computes_the_same_battle_with_throwers()
    {
        (Battle one, Battle other) = (Begin(), Begin());
        (BattleAi[] first, BattleAi[] second) = (Captains(), Captains());
        while (!one.IsOver)
        {
            Array.ForEach(first, captain => captain.Act(one));
            Array.ForEach(second, captain => captain.Act(other));
            one.Step();
            other.Step();
            Assert.Equal(one.Hash(), other.Hash());
        }

        Assert.Equal(2603820661769361821UL, one.Hash());

        static BattleAi[] Captains() => [new(Battle.Attacker), new(Battle.Defender)];
        static Battle Begin()
        {
            UnitDef kettle = Kettle with { Health = 14_400, Ranged = Kettle.Ranged! with { Accuracy = 5000 }, Crash = new CrashDef(Impact: 310, Run: 3000, Speed: 4500, LeanMs: 600, PauseMs: 15_000, Enemies: 4) };
            UnitDef throwers = BattleTests.Unit("throwers", 5, 1800, 15, 111, 1200) with { Ranged = new RangedDef(120, 2200, 4500, 4, 10_000, 5000, Element: Water, Burst: new BurstDef(800, 5000)) };
            return new Battle(
                BattleTests.Rules, new Arena(40, 26), BattleTests.Setups([kettle, throwers, BattleTests.Spears]), BattleTests.Setups([BattleTests.Riders, BattleTests.Spears, BattleTests.Archers, throwers]), new Rng(7));
        }
    }

    private static BattlePoint At(int x, int y) => new(x * BattlePoint.Tile, y * BattlePoint.Tile);

    /// <summary>Whoever could throw or shoot keeps that for later, and nobody leaves their place afterwards.</summary>
    private static void Send(Battle battle, params (int Squad, BattlePoint Place)[] places)
    {
        foreach (BattleSquad squad in battle.Squads.Where(squad => squad.HasShotsLeft))
        {
            Assert.True(battle.Give(new WeaponChoice(squad.Side, squad.Index, HandToHand: true)));
        }

        LeadByHandTests.Send(battle, places);
        foreach (BattleSquad squad in battle.Squads)
        {
            LeadByHandTests.Give(battle, squad.Index, SquadOrder.Hold);
        }
    }

    /// <summary>The first squad throws once at somebody, and stays where it is.</summary>
    private static ShotFired ThrowAt(Battle battle, int squad)
    {
        Assert.True(battle.Give(new WeaponChoice(Battle.Attacker, 0, HandToHand: false)));
        LeadByHandTests.Give(battle, 0, SquadOrder.AttackSquad(squad));
        ShotFired shot = Until<ShotFired>(battle, _ => true);
        LeadByHandTests.Give(battle, 0, SquadOrder.Hold);
        return shot;
    }

    /// <summary>The next one bursts where its victim is or was last, and exactly these are hit.</summary>
    private static void AssertBurst(Battle battle, int victim, int[] hit)
    {
        BattlePoint at = default;
        BattleEvent[] events = [];
        while (!Array.Exists(events, one => one is ShotBurst))
        {
            Assert.False(battle.IsOver);
            at = battle.Figures[victim].Position;
            events = [.. battle.Step()];
        }

        Assert.Equal(new ShotBurst(0, at), Assert.Single(events.OfType<ShotBurst>()));
        Assert.Equal(hit.Select(figure => (figure, figure == victim ? HitKind.Shot : HitKind.Burst)), events.OfType<FigureHit>().Select(one => (one.Figure, one.Kind)));
    }

    /// <summary>Both sides begin five tiles from each other, in range and out of reach.</summary>
    private static Arena Close() => new(40, 26, gap: 5 * BattlePoint.Tile);

    private static Battle Start(UnitDef thrower, UnitDef enemies) => new(Rules, Close(), BattleTests.Setups([thrower]), BattleTests.Setups([enemies]), new Rng(1));

    /// <summary>The first squad keeps its shots, and goes to strike at the second one.</summary>
    private static void GoIn(Battle battle)
    {
        Assert.True(battle.Give(new WeaponChoice(Battle.Attacker, 0, HandToHand: true)));
        LeadByHandTests.Give(battle, 0, SquadOrder.AttackSquad(1));
    }

    private static List<BattleEvent> Run(Battle battle, int seconds)
    {
        List<BattleEvent> events = [];
        for (int tick = 0; tick < seconds * Battle.TicksPerSecond && !battle.IsOver; tick++)
        {
            events.AddRange(battle.Step());
        }

        return events;
    }

    private static T Until<T>(Battle battle, Func<T, bool> isWanted)
        where T : BattleEvent
    {
        while (!battle.IsOver)
        {
            if (battle.Step().OfType<T>().FirstOrDefault(isWanted) is { } found)
            {
                return found;
            }
        }

        throw new InvalidOperationException($"No {typeof(T).Name} happened.");
    }

    /// <summary>A shot that has come down.</summary>
    /// <param name="Before">Where everybody stood at that moment.</param>
    /// <param name="Hits">Everybody whom it hit, also directly.</param>
    private sealed record Landing(BattlePoint[] Before, ShotFired Shot, BattlePoint At, List<FigureHit> Hits);

    private static List<Landing> Watch(Battle battle, int seconds)
    {
        List<Landing> landings = [];
        Dictionary<int, Queue<ShotFired>> inTheAir = [];
        for (int tick = 0; tick < seconds * Battle.TicksPerSecond && !battle.IsOver; tick++)
        {
            BattlePoint[] before = [.. battle.Figures.Select(figure => figure.Position)];
            BattleEvent[] events = [.. battle.Step()];
            foreach (ShotBurst burst in events.OfType<ShotBurst>().Where(burst => inTheAir.ContainsKey(burst.ByFigure)))
            {
                FigureHit[] hits = [.. events.OfType<FigureHit>().Where(hit => hit.ByFigure == burst.ByFigure && hit.Kind is HitKind.Shot or HitKind.Burst)];
                landings.Add(new Landing(before, inTheAir[burst.ByFigure].Dequeue(), burst.At, [.. hits]));
            }

            foreach (ShotFired shot in events.OfType<ShotFired>())
            {
                inTheAir.TryAdd(shot.ByFigure, []);
                inTheAir[shot.ByFigure].Enqueue(shot);
            }
        }

        return landings;
    }
}
