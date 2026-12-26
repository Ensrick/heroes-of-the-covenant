using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Tests;

/// <summary>
/// Large creatures as in docs/design/battles.md: one swing hits everybody in front of them, and whoever hems them in is run down.
/// The dice here are always the same, so a blow does exactly what it says, and most of the fighters hardly ever fall.
/// </summary>
public class LargeCreatureTests
{
    private static readonly SweepDef Sweep = new(Arc: 180, Targets: 5, Share: 6000);
    private static readonly CrashDef Crash = new(Impact: 100, Run: 3000, Speed: 5000, LeanMs: 600, PauseMs: 8000, Enemies: 4);

    private static readonly GameRules Rules = BattleTests.Rules with { RollMinimum = FixedMath.Whole, RollMaximum = FixedMath.Whole, CriticalChance = 0 };

    /// <summary>It only swings. Tests of the other thing give it that.</summary>
    private static readonly UnitDef Giant = BattleTests.Unit("giant", 1, 1_000_000, 0, 1000, 2000) with
    {
        Role = UnitRole.Creature,
        Mass = 700,
        Radius = 800,
        Melee = new MeleeDef(1000, 2000, 900, 6000, Sweep: Sweep),
    };

    private static readonly UnitDef Runner = Giant with { Melee = Giant.Melee with { Sweep = null }, Crash = Crash };

    /// <summary>Two claws that sweep and push, and a bite between them that does neither.</summary>
    private static readonly BlowDef[] ClawsAndBite = [new("right-claw", 8500), new("left-claw", 8500), new("bite", 13_000, Force: 500, Sweeps: false)];

    private static readonly UnitDef Clawed = Giant with { Mass = 1500, Melee = new MeleeDef(40, 2800, 900, Force: 1700, Sweep: new(Arc: 100, Targets: 4, Share: 5000), Blows: ClawsAndBite) };

    private static readonly UnitDef Footmen = BattleTests.Unit("footmen", 6, 100_000, 0, 5, 1200) with { Melee = new MeleeDef(5, 1200, 700) };
    private static readonly UnitDef Boulders = Footmen with { Id = "test:boulders", Mass = 1500 };

    [Fact]
    public void A_cosine_is_right_without_floating_point()
    {
        for (int degrees = 0; degrees <= 180; degrees++)
        {
            Assert.InRange(Angles.Cosine(degrees) - (FixedMath.Whole * Math.Cos(degrees * Math.PI / 180)), -17, 17);
        }

        Assert.Equal((FixedMath.Whole, 0, -FixedMath.Whole), (Angles.Cosine(0), Angles.Cosine(90), Angles.Cosine(180)));
    }

    /// <summary>
    /// The one that it aims at gets all of it and the others their share. They all stand in the arc and in reach, and nobody who is
    /// closer was left out.
    /// </summary>
    [Theory]
    [InlineData(60, 3)]
    [InlineData(180, 5)]
    [InlineData(360, 12)]
    public void A_swing_hits_the_closest_ones_within_its_arc_and_nobody_else(int arc, int targets)
    {
        UnitDef giant = Giant with { Melee = Giant.Melee with { Sweep = Sweep with { Arc = arc, Targets = targets } } };
        Battle battle = Surround(giant, Footmen, Footmen, Footmen);
        List<int> counts = [];
        foreach (Swing swing in Watch(battle, seconds: 30))
        {
            BattlePoint from = swing.Before[0];
            int reach = giant.Melee.Reach + giant.Radius + Footmen.Radius;
            int[] inReach = [.. battle.Figures.Skip(1).Select(figure => figure.Id).Where(id => Distance(swing.Before[id], from) <= reach && AngleBetween(swing.Before[swing.Aim], swing.Before[id], from) <= arc / 2.0)
                .OrderBy(id => id == swing.Aim ? 0 : 1).ThenBy(id => Distance(swing.Before[id], from))];
            counts.Add(swing.Hits.Count);
            Assert.InRange(swing.Hits.Count, 1, targets);
            Assert.Equal(inReach.Take(targets).Order(), swing.Hits.Select(hit => hit.Figure).Order());
            Assert.All(swing.Hits, hit => Assert.Equal(hit.Figure == swing.Aim ? 1000 : 600, hit.Damage));
        }

        Assert.True(counts.Count > 10, $"{counts.Count} swings");
        Assert.True(counts.Max() >= Math.Min(targets, 5), $"{counts.Max()} at most");
    }

    [Fact]
    public void Without_a_sweep_a_blow_hits_one()
    {
        Battle battle = Surround(Giant with { Melee = Giant.Melee with { Sweep = null } }, Footmen, Footmen);
        Assert.All(Watch(battle, seconds: 20), swing => Assert.Single(swing.Hits));
    }

    /// <summary>One that misses counts, too.</summary>
    [Theory]
    [InlineData(FixedMath.Whole)]
    [InlineData(5000)]
    public void Blows_come_in_turn(int accuracy)
    {
        List<Strike> strikes = WatchBlows(Surround(Clawed with { Melee = Clawed.Melee with { Accuracy = accuracy } }, Footmen, Footmen, Footmen), seconds: 60);
        Assert.True(strikes.Count > 15, $"{strikes.Count} blows");
        Assert.All(strikes.Zip(strikes.Skip(1)), pair => Assert.Equal((pair.First.Number + 1) % 3, pair.Second.Number));
        Assert.Equal(accuracy < FixedMath.Whole, strikes.Exists(strike => strike.Hits.Length == 0));
        foreach (Strike strike in strikes.Where(strike => strike.Hits.Length > 0))
        {
            // The one that it aims at gets the share of this blow, and everybody else half of that.
            int damage = strike.Number == 2 ? 52 : 34;
            Assert.All(strike.Hits, hit => Assert.Equal(hit.Figure == strike.Aim ? damage : damage / 2, hit.Damage));
        }
    }

    [Fact]
    public void A_blow_that_does_not_sweep_hits_one()
    {
        ILookup<bool, int> hits = WatchBlows(Surround(Clawed, Footmen, Footmen, Footmen), seconds: 60).ToLookup(strike => strike.Number == 2, strike => strike.Hits.Length);
        Assert.All(hits[true], one => Assert.Equal(1, one));
        Assert.True(hits[false].Max() > 2, $"{hits[false].Max()} at most");

        // Captains and prices know that as well. Two of three sweep, with 17 of the 30 parts of all damage.
        Assert.Equal(5667, PointValue.ShareOfSwings(Clawed.Melee));
        GameRules rules = Rules with { Pricing = Rules.Pricing with { Swept = 5000 } };
        Assert.Equal(FixedMath.Whole + (3 * 1417), PointValue.WhomASwingHits(rules, Clawed));
        Assert.Equal(FixedMath.Whole + (3 * 2500), PointValue.WhomASwingHits(rules, Clawed with { Melee = Clawed.Melee with { Blows = null } }));
    }

    /// <summary>Every claw throws somebody ordinary back or farther, and they stay on their feet when it bites.</summary>
    [Fact]
    public void A_bite_hurts_more_and_pushes_less_than_a_claw()
    {
        UnitDef person = BattleTests.Unit("person", 1, 1000, 0, 5, 1200);
        Assert.Equal(800_000, Combat.Poise(Rules, person, person.Health));
        List<Strike> strikes = [.. Enumerable.Range(1, 10).SelectMany(seed => WatchBlows(Duel(person, seed), seconds: 60))];
        ILookup<bool, Strike> isBite = strikes.ToLookup(strike => strike.Number == 2);
        Assert.True(isBite[true].Count() > 20);
        Assert.All(isBite[true], strike => Assert.Equal((52, true), (strike.Hits.Single().Damage, strike.Worst is Stagger.Light or Stagger.Heavy)));
        Assert.All(isBite[false], strike => Assert.Equal((34, true), (strike.Hits.Single().Damage, strike.Worst >= Stagger.ThrownBack)));
        Assert.Contains(isBite[false], strike => strike.Worst == Stagger.Flung);
    }

    [Fact]
    public void A_tough_dwarf_goes_down_from_a_claw_and_keeps_standing_after_a_bite()
    {
        UnitDef dwarf = BattleTests.Unit("dwarf", 1, 3000, 50, 5, 1200) with { Mass = 100 };
        Assert.InRange(Combat.Poise(Rules, dwarf, dwarf.Health), 1_000_000, 1_050_000);
        List<Stagger> claws = [];
        List<Stagger> bites = [];
        for (int seed = 1; seed <= 40; seed++)
        {
            // Whoever has just been thrown resists for a moment, so only the first claw is the test.
            List<Strike> strikes = WatchBlows(Duel(dwarf, seed), seconds: 20);
            claws.Add(strikes[0].Worst);
            bites.AddRange(strikes.Where(strike => strike.Number == 2).Select(strike => strike.Worst));
        }

        Assert.All(claws, stagger => Assert.True(stagger >= Stagger.KnockedDown, $"{stagger}"));
        Assert.Contains(Stagger.Flung, claws);
        Assert.All(bites, stagger => Assert.True(stagger <= Stagger.Heavy, $"{stagger}"));
        Assert.True(bites.Count >= claws.Count);
    }

    [Fact]
    public void Without_a_list_every_blow_is_the_same()
    {
        Assert.Equal(Play(null), Play([new("chop"), new("sweep")]));

        static List<BattleEvent> Play(BlowDef[]? blows)
        {
            Battle battle = Surround(Giant with { Melee = Giant.Melee with { Blows = blows } }, Footmen, Boulders);
            List<BattleEvent> events = Run(battle, 30);
            Assert.Equal(blows is not null, battle.Figures[0].BlowsStruck > 10);
            return events;
        }
    }

    [Fact]
    public void Friends_who_stand_beside_it_are_not_hit()
    {
        Battle battle = LeadByHandTests.Start([Giant, Footmen], [Footmen, Footmen], At(15, 13), At(16, 13), At(19, 12), At(19, 14));
        Array.ForEach([2, 3], squad => LeadByHandTests.Give(battle, squad, SquadOrder.AttackSquad(1)));
        List<Swing> swings = Watch(battle, seconds: 20);
        Assert.Contains(swings, swing => swing.Hits.Count > 1);
        Assert.All(swings.SelectMany(swing => swing.Hits), hit => Assert.Equal(Battle.Defender, battle.SquadOf(hit.Figure).Side));
    }

    /// <summary>A lone strong figure once killed somebody at the other end of a squad with what was left of a blow. A swing only hits whom it touches.</summary>
    [Fact]
    public void Nothing_of_a_swing_carries_over_to_somebody_out_of_reach()
    {
        Battle battle = Surround(Giant with { Melee = Giant.Melee with { Attack = 10_000 } }, Footmen with { Health = 100 }, Footmen with { Health = 100 });
        int reach = Giant.Melee.Reach + Giant.Radius + Footmen.Radius;
        List<Swing> swings = Watch(battle, seconds: 20);
        Assert.True(swings.Count >= 3);
        Assert.All(swings, swing => Assert.All(swing.Hits, hit => Assert.InRange(Distance(swing.Before[hit.Figure], swing.Before[0]), 0, reach)));
        Assert.All(swings, swing => Assert.InRange(swing.Hits.Count, 1, Sweep.Targets));
    }

    /// <summary>The same swing throws the small ones and hardly shakes those who are heavier than the giant.</summary>
    [Fact]
    public void Small_ones_fly_from_a_swing_and_heavy_ones_do_not()
    {
        Battle battle = Surround(Giant, Footmen, Boulders);
        FigureStaggered[] staggers = [.. Run(battle, 30).OfType<FigureStaggered>().Where(one => one.ByFigure == 0)];
        Stagger[] light = [.. staggers.Where(one => battle.SquadOf(one.Figure).Unit == Footmen).Select(one => one.Stagger)];
        Assert.Contains(Stagger.Flung, light);

        // Whoever has just been thrown resists for a moment, but most of them fly or fall.
        Assert.True(light.Count(stagger => stagger >= Stagger.ThrownBack) >= light.Length * 3 / 4);
        Assert.All(staggers.Where(one => battle.SquadOf(one.Figure).Unit == Boulders), one => Assert.True(one.Stagger <= Stagger.Light, $"{one.Stagger}"));
    }

    /// <summary>Everybody flies away from the creature, so they go in different directions and do not end up in one place.</summary>
    [Fact]
    public void Those_whom_a_swing_throws_fly_away_from_it_and_not_onto_one_heap()
    {
        Battle battle = Surround(Giant, Footmen, Footmen, Footmen);
        int several = 0;
        List<double> flights = [];
        for (int number = 0; number < 10; number++)
        {
            BattlePoint[] before = [];
            FigureStaggered[] staggers = [];
            while (staggers.Length == 0)
            {
                before = [.. battle.Figures.Select(figure => figure.Position)];
                staggers = [.. battle.Step().OfType<FigureStaggered>().Where(one => one.ByFigure == 0 && one.Stagger >= Stagger.ThrownBack)];
            }

            int[] thrown = [.. staggers.Select(one => one.Figure)];

            Run(battle, ticks: 8);
            several += thrown.Length > 1 ? 1 : 0;
            foreach ((int figure, _, Stagger stagger) in staggers)
            {
                // Friends who stand behind somebody stop a part of a flight.
                BattlePoint at = battle.Figures[figure].Position;
                double away = Distance(at, before[0]) - Distance(before[figure], before[0]);
                Assert.InRange(away, stagger == Stagger.Flung ? 200 : 0, 1500);
                if (stagger == Stagger.Flung)
                {
                    flights.Add(away);
                }

                Assert.InRange(AngleBetween(at, before[figure], before[0]), 0, 35);
                Assert.All(thrown.Where(other => other != figure), other => Assert.True(Distance(at, battle.Figures[other].Position) > Footmen.Radius, "Two of them lie in one place."));
            }
        }

        Assert.True(several >= 5);
        Assert.True(flights.Average() >= 600, $"Those flung fly {flights.Average():F0} on average.");
    }

    [Fact]
    public void The_dead_fly_as_well_and_are_in_nobodys_way()
    {
        Battle battle = Surround(Giant with { Melee = Giant.Melee with { Attack = 10_000 } }, Footmen with { Health = 100 }, Footmen with { Health = 100 });
        BattlePoint[] before = [];
        int[] dead = [];
        while (dead.Length == 0)
        {
            before = [.. battle.Figures.Select(figure => figure.Position)];
            dead = [.. battle.Step().OfType<FigureDied>().Select(one => one.Figure)];
        }

        Run(battle, ticks: 20);
        Assert.All(dead, figure => Assert.InRange(Distance(battle.Figures[figure].Position, before[figure]), 500, 1300));
        BattlePoint[] after = [.. battle.Figures.Select(figure => figure.Position)];
        Run(battle, ticks: 20);
        Assert.All(dead, figure => Assert.Equal(after[figure], battle.Figures[figure].Position));
    }

    /// <summary>However many swings reach them, everybody is on their feet for a good part of the time, and strikes back.</summary>
    [Fact]
    public void Nobody_lies_on_the_ground_for_good()
    {
        Battle battle = Surround(Giant with { Crash = Crash }, Footmen, Footmen, Footmen);
        PoiseRules poise = Rules.Poise;
        Dictionary<int, int> fallen = [];
        int[] down = new int[battle.Figures.Count];
        int[] blows = new int[battle.Figures.Count];
        const int Ticks = 60 * Battle.TicksPerSecond;
        for (int tick = 0; tick < Ticks; tick++)
        {
            foreach (BattleEvent happened in battle.Step())
            {
                if (happened is FigureStaggered { Figure: int figure, Stagger: >= Stagger.KnockedDown })
                {
                    Assert.True((tick - fallen.GetValueOrDefault(figure, -100_000)) * Battle.TickMs >= poise.DownMs + poise.SteadyMs);
                    fallen[figure] = tick;
                }
                else if (happened is FigureHit { Kind: HitKind.Blow } hit)
                {
                    blows[hit.ByFigure]++;
                }
            }

            foreach (BattleFigure figure in battle.Figures)
            {
                down[figure.Id] += figure.DownMs > 0 ? 1 : 0;
            }
        }

        Assert.True(fallen.Count > 10);
        Assert.All(down.Skip(1), ticks => Assert.InRange(ticks * 100 / Ticks, 0, 35));
        Assert.True(blows.Skip(1).Count(count => count > 5) > 12);
    }

    /// <summary>
    /// It strikes at them for a moment, leans into it where it stands, and runs. Whoever is in the way is hit once and thrown to the
    /// side. Then it needs its pause.
    /// </summary>
    [Fact]
    public void Whoever_is_hemmed_in_crashes_out_and_not_all_the_time()
    {
        Battle battle = Surround(Runner, Footmen, Footmen, Footmen);
        BattleFigure giant = battle.Figures[0];
        List<int> begun = [];
        List<int> victims = [];
        BattlePoint start = default;
        for (int tick = 0; tick < 60 * Battle.TicksPerSecond; tick++)
        {
            bool isLeaning = giant.Crash!.IsLeaning;
            (bool wasRunning, BattlePoint from) = (giant.Crash.IsRunning, giant.Position);
            IReadOnlyList<BattleEvent> events = battle.Step();
            if (events.OfType<CrashBegun>().Any())
            {
                begun.Add(tick);
                (start, victims) = (giant.Position, []);
            }

            if (isLeaning)
            {
                Assert.Equal(from, giant.Position);
                Assert.DoesNotContain(events, one => one is FigureHit { ByFigure: 0 });
            }

            int[] hit = [.. events.OfType<FigureHit>().Where(one => one is { ByFigure: 0, Kind: HitKind.Impact }).Select(one => one.Figure)];
            Assert.True(hit.Length == 0 || wasRunning);
            Assert.Empty(victims.Intersect(hit));
            victims.AddRange(hit);
            if (wasRunning && !giant.Crash.IsRunning)
            {
                Assert.True(victims.Count >= 2, $"{victims.Count} run down");
                Assert.InRange(Distance(giant.Position, start), Crash.Run / 2, Crash.Run + 100);
            }
        }

        Assert.True(begun.Count >= 3);
        Assert.All(begun.Zip(begun.Skip(1)), pair => Assert.True((pair.Second - pair.First) * Battle.TickMs >= Crash.PauseMs + Crash.LeanMs));
    }

    /// <summary>
    /// Those in the way use up the whole run of a creature that is not much tougher than they are. It once needed no pause after
    /// that, and leaned into the next one a moment later.
    /// </summary>
    [Fact]
    public void The_pause_comes_after_a_run_that_others_have_stopped()
    {
        UnitDef runner = Runner with { Health = 150_000 };
        Battle battle = Surround(runner, Footmen, Footmen, Footmen);
        List<int> begun = [];
        int stopped = 0;
        BattlePoint start = default;
        for (int tick = 0; tick < 60 * Battle.TicksPerSecond; tick++)
        {
            bool wasRunning = Battle.IsCrashing(battle.Figures[0]);
            if (battle.Step().OfType<CrashBegun>().Any())
            {
                begun.Add(tick);
                start = battle.Figures[0].Position;
            }

            stopped += wasRunning && !Battle.IsCrashing(battle.Figures[0]) && Distance(battle.Figures[0].Position, start) < Crash.Run * 2 / 3 ? 1 : 0;
        }

        Assert.True(stopped >= 3, $"{stopped} stopped");
        Assert.All(begun.Zip(begun.Skip(1)), pair => Assert.True((pair.Second - pair.First) * Battle.TickMs >= Crash.PauseMs + Crash.LeanMs, $"{pair.Second - pair.First} ticks"));
    }

    /// <summary>It takes another way, or stays, but it does not run over those who hold the line beside it.</summary>
    [Fact]
    public void Nobody_crashes_through_friends()
    {
        UnitDef friends = Footmen with { Id = "test:friends", Figures = 2 };
        int touch = Runner.Radius + friends.Radius;
        int runs = 0;
        foreach (BattlePoint beside in (BattlePoint[])[At(17, 13), At(15, 15), At(15, 11), At(13, 13)])
        {
            Battle battle = LeadByHandTests.Start([Runner, friends], [Footmen, Footmen, Footmen], At(15, 13), beside, At(20, 13), At(15, 7), At(15, 19));
            Array.ForEach([2, 3, 4], squad => LeadByHandTests.Give(battle, squad, SquadOrder.AttackSquad(0)));
            LeadByHandTests.Give(battle, 0, SquadOrder.AttackSquad(2));
            for (int tick = 0; tick < 60 * Battle.TicksPerSecond; tick++)
            {
                if (!battle.Step().OfType<CrashBegun>().Any())
                {
                    continue;
                }

                runs++;
                BattlePoint from = battle.Figures[0].Position;
                (int x, int y) = battle.Figures[0].Heading;
                BattlePoint end = new(from.X + (x * Crash.Run / BattlePoint.Tile), from.Y + (y * Crash.Run / BattlePoint.Tile));
                Assert.All(battle.Squads[1].Figures.Select(figure => figure.Position), friend => Assert.True(
                    Distance(friend, from) > Crash.Run + touch || AngleBetween(friend, end, from) >= 90 || DistanceToLine(friend, from, end) > touch * 0.7,
                    $"{friend} is in the way from {from} to {end}"));
            }
        }

        Assert.True(runs >= 8, $"{runs} runs");
    }

    [Fact]
    public void Whoever_was_told_to_hold_a_place_stays_there()
    {
        Battle battle = Surround(Runner, Footmen, Footmen, Footmen);
        LeadByHandTests.Give(battle, 0, SquadOrder.Hold);
        BattlePoint place = battle.Figures[0].Position;
        Assert.DoesNotContain(Run(battle, 30), one => one is CrashBegun);
        Assert.Equal(place, battle.Figures[0].Position);
    }

    [Fact]
    public void Nobody_crashes_into_bodies_as_heavy_as_their_own()
    {
        Assert.DoesNotContain(Run(Surround(Runner, Boulders, Boulders), 30), one => one is CrashBegun);
        Assert.DoesNotContain(Run(Surround(Runner, Footmen with { Figures = 3 }), 30), one => one is CrashBegun);
    }

    /// <summary>The player sends it to the other side of those who stand around it, and it takes the straight way.</summary>
    [Theory]
    [InlineData(30, 13)]
    [InlineData(18, 24)]
    [InlineData(28, 3)]
    public void An_order_to_go_somewhere_breaks_out_in_that_direction(int x, int y)
    {
        Battle battle = Surround(Runner, Footmen, Footmen, Footmen);
        BattlePoint start = battle.Figures[0].Position;
        LeadByHandTests.Give(battle, 0, SquadOrder.MoveTo(At(x, y)));
        List<BattleEvent> events = Run(battle, 2);
        Assert.Single(events.OfType<CrashBegun>());
        Assert.Contains(events, one => one is FigureHit { ByFigure: 0, Kind: HitKind.Impact });
        Assert.True(Distance(battle.Figures[0].Position, start) > Crash.Run * 2 / 3);
        Assert.InRange(AngleBetween(battle.Figures[0].Position, At(x, y), start), 0, 45);
    }

    /// <summary>A run is as long as the way to that place at most, so nobody runs past it and walks back. For a step or two it does not run at all.</summary>
    [Theory]
    [InlineData(2000, true)]
    [InlineData(1000, false)]
    public void Nobody_runs_past_the_place_where_they_were_sent(int way, bool runs)
    {
        Battle battle = Surround(Runner, Footmen, Footmen, Footmen);
        BattlePoint start = battle.Figures[0].Position;
        BattlePoint place = start with { X = start.X + way };
        LeadByHandTests.Give(battle, 0, SquadOrder.MoveTo(place));
        bool hasRun = false;
        for (int tick = 0; tick < 4 * Battle.TicksPerSecond && battle.Squads[0].Order.Kind == OrderKind.Move; tick++)
        {
            hasRun |= battle.Step().OfType<CrashBegun>().Any();
            Assert.InRange(Distance(battle.Figures[0].Position, start), 0, way + 250);
        }

        Assert.Equal(runs, hasRun);
        Assert.NotEqual(OrderKind.Move, battle.Squads[0].Order.Kind);
        Assert.InRange(Distance(battle.Figures[0].Position, place), 0, 250);
    }

    /// <summary>Those in front are run down, and those behind them stand ready with their spears. Without spears they are run down, too.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Spears_that_stand_ready_end_a_crash(bool braces)
    {
        UnitDef spears = Footmen with { Id = "test:spears", Braces = braces };
        Battle battle = LeadByHandTests.Start([Runner], [Footmen with { Figures = 4 }, spears], At(15, 13), At(17, 13), At(19, 13));
        Array.ForEach([1, 2], squad => LeadByHandTests.Give(battle, squad, SquadOrder.Hold));
        LeadByHandTests.Give(battle, 0, SquadOrder.MoveTo(At(30, 13)));
        List<BattleEvent> events = Run(battle, 4);
        Assert.Contains(events, one => one is FigureHit { ByFigure: 0, Kind: HitKind.Impact });
        Assert.Equal(braces, events.Any(one => one is FigureHit { Figure: 0, Kind: HitKind.Spear }));
        Assert.Equal(!braces, events.Any(one => one is FigureHit { ByFigure: 0, Kind: HitKind.Impact } hit && battle.SquadOf(hit.Figure).Unit == spears));
    }

    /// <summary>
    /// Light troops only feed it, so they go for its friends while there are any, though it does more harm for its health than those.
    /// Heavy troops go for it, and once it is alone, everybody does.
    /// </summary>
    [Fact]
    public void Captains_do_not_feed_light_troops_to_a_giant()
    {
        UnitDef giant = Giant with { Health = 12_000 };
        UnitDef light = Footmen with { Id = "test:light", Health = 1000, Melee = Footmen.Melee with { Attack = 100 } };
        UnitDef heavy = light with { Id = "test:heavy", Health = 5000 };
        foreach (BattlePlan plan in BattlePlan.All)
        {
            Assert.Equal(2, Goal(light, plan, giant, heavy));
            Assert.Equal(1, Goal(light, plan with { MindsSwings = false }, giant, heavy));
            Assert.Equal(1, Goal(heavy, plan, giant, heavy));
            Assert.Equal(1, Goal(light, plan, giant));
        }
    }

    /// <summary>Of two who do as much harm for as much health it goes for the squad and not for the single fighter.</summary>
    [Fact]
    public void Captains_send_a_giant_where_many_light_enemies_stand()
    {
        UnitDef many = Footmen with { Health = 2000, Melee = Footmen.Melee with { Attack = 100 } };
        UnitDef one = many with { Id = "test:one", Figures = 1, Health = 12_000, Melee = Footmen.Melee with { Attack = 600 } };
        Assert.All(BattlePlan.All, plan => Assert.Equal((2, 1), (Goal(Giant, plan, one, many), Goal(Giant, plan, many, one))));
    }

    /// <summary>For whom a captain sends a squad who is just as far away from each of the enemies.</summary>
    private static int Goal(UnitDef unit, BattlePlan plan, params UnitDef[] enemies)
    {
        Battle battle = LeadByHandTests.Start([unit], enemies, [At(12, 13), .. enemies.Select((_, index) => At(18, 10 + (6 * index)))]);
        new BattleAi(Battle.Attacker, plan: plan).Act(battle);
        return battle.Squads[0].Order.Kind == OrderKind.Attack ? battle.Squads[0].Order.TargetSquad : -1;
    }

    /// <summary>CI runs this on Windows and Linux. It changes with the rules for them and with those for everybody. Replace the number then, after checking that you meant to.</summary>
    [Fact]
    public void Every_machine_computes_the_same_battle_with_a_giant()
    {
        UnitDef giant = Giant with { Health = 12_000, Crash = Crash };
        Battle first = Fight();
        Assert.Equal(first.Hash(), Fight().Hash());
        Assert.Equal(17845238494045009800UL, first.Hash());

        Battle Fight()
        {
            UnitDef weak = Footmen with { Health = 900, Melee = Footmen.Melee with { Attack = 120, Accuracy = 9000 } };
            Battle battle = new(BattleTests.Rules, BattleTests.Open(), BattleTests.Setups([giant, BattleTests.Riders]), BattleTests.Setups([weak, weak, BattleTests.Archers, giant]), new Rng(42));
            BattleAi.PlayOut(battle);
            return battle;
        }
    }

    /// <summary>One swing of the giant.</summary>
    /// <param name="Before">Where everybody was.</param>
    /// <param name="Aim">The one that it was after.</param>
    private sealed record Swing(BattlePoint[] Before, int Aim, List<FigureHit> Hits);

    private static List<Swing> Watch(Battle battle, int seconds)
    {
        List<Swing> swings = [];
        for (int tick = 0; tick < seconds * Battle.TicksPerSecond && !battle.IsOver; tick++)
        {
            BattlePoint[] before = [.. battle.Figures.Select(figure => figure.Position)];
            List<FigureHit> hits = [.. battle.Step().OfType<FigureHit>().Where(hit => hit is { ByFigure: 0, Kind: HitKind.Blow })];
            if (hits.Count > 0)
            {
                swings.Add(new Swing(before, battle.Figures[0].Victim, hits));
            }
        }

        return swings;
    }

    /// <summary>One blow of the first figure, whether it hits or not.</summary>
    /// <param name="Number">Which one of its list, from 0.</param>
    /// <param name="Worst">The worst that it did to anybody's balance.</param>
    private sealed record Strike(int Number, int Aim, FigureHit[] Hits, Stagger Worst);

    private static List<Strike> WatchBlows(Battle battle, int seconds)
    {
        BattleFigure figure = battle.Figures[0];
        List<Strike> strikes = [];
        for (int tick = 0; tick < seconds * Battle.TicksPerSecond && !battle.IsOver; tick++)
        {
            int before = figure.BlowsStruck;
            IReadOnlyList<BattleEvent> events = battle.Step();
            FigureHit[] hits = [.. events.OfType<FigureHit>().Where(hit => hit is { ByFigure: 0, Kind: HitKind.Blow })];
            Assert.True(hits.Length == 0 || figure.BlowsStruck == before + 1);
            if (figure.BlowsStruck > before)
            {
                strikes.Add(new Strike(before % battle.Squads[0].Unit.Melee.Blows!.Count, figure.Victim, hits,
                    events.OfType<FigureStaggered>().Where(one => one.ByFigure == 0).Select(one => one.Stagger).DefaultIfEmpty().Max()));
            }
        }

        return strikes;
    }

    /// <summary>The creature with the claws against one enemy, with other dice for every seed.</summary>
    private static Battle Duel(UnitDef enemy, int seed)
    {
        Battle battle = new(Rules, BattleTests.Open(), BattleTests.Setups([Clawed]), BattleTests.Setups([enemy]), new Rng((ulong)seed));
        LeadByHandTests.Give(battle, 0, SquadOrder.AttackSquad(1));
        LeadByHandTests.Give(battle, 1, SquadOrder.AttackSquad(0));
        return battle;
    }

    /// <summary>The creature stands in the middle of the field, and up to three squads come for it until they are all around it.</summary>
    private static Battle Surround(UnitDef giant, params UnitDef[] enemies)
    {
        BattlePoint[] places = [At(24, 13), At(22, 7), At(22, 19)];
        Battle battle = new(Rules, BattleTests.Open(), BattleTests.Setups([giant]), BattleTests.Setups(enemies), new Rng(3));
        LeadByHandTests.Send(battle, [(0, At(18, 13)), .. enemies.Select((_, index) => (index + 1, places[index]))]);
        for (int squad = 1; squad <= enemies.Length; squad++)
        {
            LeadByHandTests.Give(battle, squad, SquadOrder.AttackSquad(0));
        }

        LeadByHandTests.Give(battle, 0, SquadOrder.AttackSquad(1));
        while (battle.Figures.Skip(1).Count(figure => Distance(figure.Position, battle.Figures[0].Position) < giant.Radius + (2 * Footmen.Radius) + Footmen.Melee.Reach) < Math.Min(4, battle.Figures.Count - 1))
        {
            battle.Step();
        }

        return battle;
    }

    private static List<BattleEvent> Run(Battle battle, int seconds = 0, int ticks = 0)
    {
        List<BattleEvent> events = [];
        for (int tick = 0; tick < (seconds * Battle.TicksPerSecond) + ticks; tick++)
        {
            events.AddRange(battle.Step());
        }

        return events;
    }

    private static BattlePoint At(int x, int y) => new(x * BattlePoint.Tile, y * BattlePoint.Tile);

    private static double Distance(BattlePoint one, BattlePoint other) => Math.Sqrt(one.SquaredDistanceTo(other));

    private static double DistanceToLine(BattlePoint point, BattlePoint from, BattlePoint to) => Distance(point, from) * Math.Sin(AngleBetween(point, to, from) * Math.PI / 180);

    /// <summary>In degrees, seen from a third point.</summary>
    private static double AngleBetween(BattlePoint one, BattlePoint other, BattlePoint from)
    {
        double turn = Math.Abs(Math.Atan2(one.Y - from.Y, one.X - from.X) - Math.Atan2(other.Y - from.Y, other.X - from.X)) * 180 / Math.PI;
        return Math.Min(turn, 360 - turn);
    }
}
