using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Tests;

/// <summary>
/// The breath of a creature, as in docs/design/battles.md. The example is a toad as large as a giant that spits hot steam. All dice
/// about damage and force are taken out, and everybody stands exactly where the test has put them.
/// </summary>
public class BreathTests
{
    private const string Water = "test:water";

    /// <summary>Where the toad stands in most tests. The one that it looks at stands to the right of it.</summary>
    private const int X = 12_000;
    private const int Y = 13_000;

    private static readonly GameRules Rules = BattleTests.Rules with
    {
        RollMinimum = FixedMath.Whole,
        RollMaximum = FixedMath.Whole,
        CriticalChance = 0,
        Poise = BattleTests.Rules.Poise with { Roll = 0 },
        Pricing = BattleTests.Rules.Pricing with { Burnt = 5000 },
    };

    private static readonly BreathDef Steam = new("Hot steam", Water, Damage: 800, Range: 4500, Width: 1500, WindUpMs: 600, LastsMs: 1200, PauseMs: 20_000, Enemies: 3);

    /// <summary>It has neither a wide swing nor a crash, so whatever hits several at once is its breath.</summary>
    private static readonly UnitDef Toad = BattleTests.Unit("steam-toad", 1, 1_000_000, 0, 1000, 2000) with
    {
        Role = UnitRole.Creature,
        Mass = 1500,
        Radius = 800,
        WorstStagger = Stagger.Heavy,
        Melee = new MeleeDef(1000, 2000, 900),
        Breath = Steam,
    };

    /// <summary>One figure that lasts and hardly ever strikes.</summary>
    private static readonly UnitDef Wall = BattleTests.Unit("wall", 1, 1_000_000, 0, 10, 60_000);
    private static readonly UnitDef Champion = Wall with { Id = "test:champion", Role = UnitRole.Champion };

    private static readonly AbilityDef Ward = new("test:ward", "Ward", [], AbilityKind.Battle, Radius: 5000, Spared: 3000);
    private static readonly AbilityDef Hide = new("test:hide", "Hide", [], AbilityKind.Order, DurationMs: 60_000, Hide: new HideDef(Clear: 0, UnhurtMs: 0, StrikesHardMs: 2000));

    /// <summary>
    /// Three stand right in front of it, and one more somewhere. To be touched is enough, which is half a body of 350 more on every side
    /// of the strip.
    /// </summary>
    [Theory]
    [InlineData(4500, 1100, true)]
    [InlineData(4500, 1101, false)]
    [InlineData(4500, -1100, true)]
    [InlineData(4500, -1101, false)]
    [InlineData(5650, 0, true)]
    [InlineData(5651, 0, false)]
    [InlineData(450, 1000, true)]
    [InlineData(449, 1000, false)]
    [InlineData(-3000, 0, false)]
    public void Everybody_in_the_strip_is_hurt_once_and_nobody_beside_it(int ahead, int aside, bool isHurt)
    {
        Battle battle = Place([Toad], [Wall, Wall, Wall, Wall], (0, 0), (3000, 0), (3800, 300), (3800, -300), (ahead, aside));
        LeadByHandTests.Give(battle, 0, SquadOrder.AttackSquad(1));
        List<BattleEvent> events = Run(battle, Whole(Steam));
        Assert.Equal([new BreathDrawn(0), new BreathBegun(0)], events.Where(one => one is BreathDrawn or BreathBegun));
        FigureHit[] hits = BreathOf(events);
        Assert.Equal(isHurt ? [1, 2, 3, 4] : [1, 2, 3], hits.Select(hit => hit.Figure));
        Assert.All(hits, hit => Assert.Equal((0, 800, false), (hit.ByFigure, hit.Damage, hit.IsCritical)));

        // Whoever draws it asks the same question.
        Assert.Equal((BattlePoint.Tile, 0), battle.Figures[0].Heading);
        Assert.All(battle.Figures.Skip(1), figure => Assert.Equal(hits.Any(hit => hit.Figure == figure.Id), battle.IsInBreath(battle.Figures[0], figure.Position, Wall.Radius)));
        Assert.False(battle.IsInBreath(battle.Figures[1], battle.Figures[2].Position, Wall.Radius));
    }

    /// <summary>Crowds of friends and enemies anywhere around it, worked out once more with a sine and a cosine.</summary>
    [Fact]
    public void Whoever_is_hurt_stands_in_the_strip_that_it_looks_along()
    {
        int breaths = 0;
        Rng dice = new(7);
        for (int number = 0; number < 300; number++)
        {
            (int, int)[] places = [(0, 0), .. Enumerable.Range(0, 14).Select(_ => (dice.Next(12_000) - 6000, dice.Next(12_000) - 6000))];
            Battle battle = Place([Toad, Wall, Wall], [.. Enumerable.Repeat(Wall, 12)], places);
            List<BattleEvent> events = Run(battle, Whole(Steam));
            if (!events.OfType<BreathBegun>().Any())
            {
                continue;
            }

            BattleFigure toad = battle.Figures[0];
            double way = Math.Atan2(toad.Heading.Y, toad.Heading.X);
            (int Id, double Inside)[] all = [.. battle.Figures.Skip(1).Select(figure =>
            {
                (double x, double y) = (figure.Position.X - toad.Position.X, figure.Position.Y - toad.Position.Y);
                double along = (x * Math.Cos(way)) + (y * Math.Sin(way));
                double across = Math.Abs((y * Math.Cos(way)) - (x * Math.Sin(way)));
                return (figure.Id, Math.Min(1100 - across, Math.Min(along - 450, 5650 - along)));
            })];
            if (all.Any(one => Math.Abs(one.Inside) < 20))
            {
                // Rounding decides about somebody at the very edge.
                continue;
            }

            breaths++;
            int[] expected = [.. all.Where(one => one.Inside > 0).Select(one => one.Id)];
            Assert.Equal(expected, BreathOf(events).Select(hit => hit.Figure));
            int friends = expected.Count(id => battle.SquadOf(id).Side == Battle.Attacker);
            Assert.True(expected.Length - friends - (2 * friends) >= Steam.Enemies, $"{expected.Length} hurt, {friends} of them friends");
        }

        Assert.True(breaths > 60, $"{breaths} breaths");
    }

    [Fact]
    public void Friends_in_the_strip_are_hurt_as_well()
    {
        Battle battle = Place([Toad, Wall], InFront(5), [(0, 0), (3200, 600), .. Line(5)]);
        FigureHit[] hits = BreathOf(Run(battle, Whole(Steam)));
        Assert.Equal([1, 2, 3, 4, 5, 6], hits.Select(hit => hit.Figure));
        Assert.All(hits, hit => Assert.Equal(800, hit.Damage));
    }

    /// <summary>It can be seen to draw breath, so somebody quick gets away.</summary>
    [Fact]
    public void Whoever_leaves_the_strip_in_time_is_not_hurt()
    {
        Battle battle = Place([Toad], [Wall, Wall, Wall, Wall with { Speed = 8000 }], (0, 0), (3000, 0), (3800, 300), (3800, -300), (4000, 900));
        Assert.Contains(new BreathDrawn(0), battle.Step());
        Assert.True(battle.IsInBreath(battle.Figures[0], battle.Figures[4].Position, Wall.Radius));
        LeadByHandTests.Give(battle, 4, SquadOrder.MoveTo(At(4000, 6000)));
        Assert.Equal([1, 2, 3], BreathOf(Run(battle, Whole(Steam))).Select(hit => hit.Figure));
    }

    /// <summary>Somebody runs through it and back again. The first step into it hurts, and none after that.</summary>
    [Fact]
    public void Whoever_steps_into_it_later_is()
    {
        UnitDef toad = Toad with { Breath = Steam with { LastsMs = 3000 } };
        Battle battle = Place([toad], [Wall, Wall, Wall, Wall with { Speed = 8000 }], (0, 0), (3000, 0), (3800, 300), (3800, -300), (4500, 3500));
        Until(battle, one => one is BreathBegun);
        LeadByHandTests.Give(battle, 4, SquadOrder.MoveTo(At(4500, -3500)));
        List<bool> isInside = [];
        List<int> hurtAt = [];
        while (Battle.IsBreathing(battle.Figures[0]))
        {
            isInside.Add(battle.IsInBreath(battle.Figures[0], battle.Figures[4].Position, Wall.Radius));
            hurtAt.AddRange(BreathOf([.. battle.Step()]).Select(hit => hit.Figure == 4 ? isInside.Count - 1 : -1));
            if (battle.Squads[4].Order.Kind != OrderKind.Move && battle.Figures[4].Position.Y < Y)
            {
                LeadByHandTests.Give(battle, 4, SquadOrder.MoveTo(At(4500, 3500)));
            }
        }

        Assert.Equal([isInside.IndexOf(true)], hurtAt);
        Assert.True(isInside.LastIndexOf(true) > isInside.IndexOf(false, isInside.IndexOf(true)), "It ran through it only once.");
    }

    /// <summary>Neither does it help the creature that somebody leads it, that its blows are better against such people, or that there is magic in its claws.</summary>
    [Theory]
    [InlineData(0, 0, 0, 800)]
    [InlineData(200, 50, 0, 800)]
    [InlineData(0, 0, 2500, 600)]
    [InlineData(60, 40, -2000, 960)]
    [InlineData(0, 0, FixedMath.Whole, 1)]
    public void Armour_does_not_help_and_resistance_does(int armour, int defence, int resists, int damage)
    {
        UnitDef toad = Toad with { StrongAgainst = [UnitRole.Infantry] };
        Dictionary<string, int> water = new() { [Water] = 3000 };
        SquadSetup attacker = new(0, toad, 1, [toad.Health], Changes: [new SquadChange(Attack: 5000)], Magic: new StrikingMagic(water, water));
        UnitDef wall = Wall with { Armour = armour, Defence = defence };
        SquadSetup target = new(0, wall, 1, [wall.Health], Resistance: new Dictionary<string, int> { [Water] = resists });
        Battle battle = Place(Rules, [attacker], [target], [(0, 0), (3000, 0)]);
        Assert.Equal([damage], BreathOf(Run(battle, Whole(Steam))).Select(hit => hit.Damage));
    }

    [Fact]
    public void It_grows_with_the_level()
    {
        Battle battle = Place(Rules, [new SquadSetup(0, Toad, 5, [Toad.Health])], [.. Setups([Wall])], [(0, 0), (3000, 0)]);
        int damage = Assert.Single(BreathOf(Run(battle, Whole(Steam)))).Damage;
        Assert.Equal(Combat.AtLevel(Rules, Toad, 800, 5), damage);
        Assert.True(damage > 1000);
        Assert.Equal(damage, Appraiser.AtLevel(Rules, Toad, 5).Breath!.Damage);
    }

    /// <summary>That of a friend helps against the fire of the own creature as well.</summary>
    [Theory]
    [InlineData(false, false, 800, 800)]
    [InlineData(true, false, 560, 800)]
    [InlineData(true, true, 560, 560)]
    public void A_ward_spares_its_share(bool isWarded, bool areFriendsWarded, int damage, int ofFriends)
    {
        SquadSetup[] ours = Setups([Toad, Wall, Champion]);
        SquadSetup[] foes = Setups([Champion, .. InFront(5)]);
        ours[2] = ours[2] with { Abilities = areFriendsWarded ? [Ward] : [] };
        foes[0] = foes[0] with { Abilities = isWarded ? [Ward] : [] };
        Battle battle = Place(Rules, ours, foes, [(0, 0), (3200, 600), (2000, 3000), (4000, -3000), .. Line(5)]);
        FigureHit[] hits = BreathOf(Run(battle, Whole(Steam)));
        Assert.Equal([1, 4, 5, 6, 7, 8], hits.Select(hit => hit.Figure));
        Assert.All(hits, hit => Assert.Equal(hit.Figure == 1 ? ofFriends : damage, hit.Damage));
    }

    /// <summary>With everything that could spoil or better a blow: they avoid most of them, it hardly ever hits, and always critically.</summary>
    [Fact]
    public void Nobody_misses_parries_or_lands_a_critical_hit_with_it()
    {
        GameRules rules = BattleTests.Rules with { CriticalChance = FixedMath.Whole };
        UnitDef toad = Toad with { Melee = Toad.Melee with { Accuracy = 1 }, Breath = Steam with { PauseMs = 1000 } };
        UnitDef nimble = Wall with { Avoidance = 6000 };
        Battle battle = Place(rules, Setups([toad]), Setups([nimble, nimble, nimble, nimble]), [(0, 0), .. Line(4)]);
        List<BattleEvent> events = Run(battle, 120_000);
        FigureHit[] hits = BreathOf(events);
        Assert.Equal(4 * events.Count(one => one is BreathBegun), hits.Length);
        Assert.True(hits.Length > 100, $"{hits.Length} hits");
        Assert.DoesNotContain(events, one => one is FigureAvoided { Kind: HitKind.Breath } or FigureHit { Kind: HitKind.Breath, IsCritical: true });
        Assert.All(hits, hit => Assert.InRange(hit.Damage, 640, 960));
        Assert.True(hits.Select(hit => hit.Damage).Distinct().Count() > 50, "The usual roll stays.");
    }

    /// <summary>One of a squad stands in it, and all of them are nearly dead.</summary>
    [Fact]
    public void Nothing_of_it_carries_over()
    {
        Battle battle = Place([Toad], [Wall with { Figures = 2, Health = 100 }, Wall, Wall], (0, 0), (3000, 0), (3000, 3000), (3500, 0), (4000, 0));
        List<BattleEvent> events = Run(battle, Whole(Steam));
        Assert.Equal([new FigureHit(1, 0, 100, HitKind.Breath), new FigureHit(3, 0, 800, HitKind.Breath), new FigureHit(4, 0, 800, HitKind.Breath)], BreathOf(events));
        Assert.Equal((false, 100), (battle.Figures[1].IsAlive, battle.Figures[2].Health));
    }

    /// <summary>Whoever stands behind a rock is neither hurt nor counted.</summary>
    [Theory]
    [InlineData(1, false, new[] { 1, 2 })]
    [InlineData(1, true, new[] { 1 })]
    [InlineData(2, false, new[] { 1, 2 })]
    [InlineData(2, true, new int[0])]
    public void Rocks_give_cover(int enemies, bool hasRock, int[] hurt)
    {
        UnitDef toad = Toad with { Breath = Steam with { Enemies = enemies } };
        Battle battle = Place(Rules, Setups([toad]), Setups([Wall, Wall]), [(0, 500), (1500, 500), (4500, 500)], hasRock ? [new GridPoint(14, 13)] : []);
        Assert.Equal(hurt, BreathOf(Run(battle, Whole(Steam))).Select(hit => hit.Figure));
    }

    /// <summary>
    /// It draws breath and breathes for as long as it says, from one place and in one direction. Its next blow comes no sooner than it
    /// would have come without it.
    /// </summary>
    [Fact]
    public void It_stands_still_and_strikes_nobody_meanwhile()
    {
        UnitDef toad = Toad with { Breath = Steam with { PauseMs = 5000 } };
        Battle battle = Place([toad], InFront(4), [(0, 0), (1500, 0), (3000, 0), (3500, 0), (4000, 0)]);
        LeadByHandTests.Give(battle, 0, SquadOrder.AttackSquad(1));
        BattleFigure figure = battle.Figures[0];
        (List<int> drawn, List<int> blows) = ([], []);
        for (int tick = 0; tick < 60 * Battle.TicksPerSecond; tick++)
        {
            (BattlePoint place, (int, int) way) = (figure.Position, figure.Heading);
            IReadOnlyList<BattleEvent> events = battle.Step();
            if (events.Contains(new BreathDrawn(0)))
            {
                drawn.Add(tick);
            }
            else if (drawn.Count > 0 && tick < drawn[^1] + (Whole(Steam) / Battle.TickMs))
            {
                Assert.Equal((place, way), (figure.Position, figure.Heading));
            }

            int since = drawn.Count == 0 ? int.MaxValue : (tick - drawn[^1]) * Battle.TickMs;
            Assert.Equal(since == Steam.WindUpMs, events.Contains(new BreathBegun(0)));
            Assert.Equal(since == Steam.WindUpMs, BreathOf([.. events]).Length > 0);
            Assert.Equal((since < Steam.WindUpMs - Battle.TickMs, since >= Steam.WindUpMs - Battle.TickMs && since < Whole(Steam) - Battle.TickMs), (figure.Breath!.IsDrawing, figure.Breath.IsBurning));
            Assert.Equal(since < Whole(Steam) - Battle.TickMs, Battle.IsBreathing(figure));
            if (events.Any(one => one is FigureHit { ByFigure: 0, Kind: HitKind.Blow }))
            {
                Assert.True(since >= Whole(Steam));
                blows.Add(tick);
            }
        }

        Assert.True(drawn.Count > 5 && blows.Count > 15, $"{drawn.Count} breaths and {blows.Count} blows");
        Assert.All(blows.Zip(blows.Skip(1)), pair => Assert.True((pair.Second - pair.First) * Battle.TickMs >= toad.Melee.IntervalMs));
    }

    /// <summary>A strong blow stops it, before the fire comes or in the middle of it. The pause is as long as after a whole breath.</summary>
    [Theory]
    [InlineData(null, 0)]
    [InlineData(100, 0)]
    [InlineData(1000, 1)]
    public void The_pause_comes_after_every_breath_and_after_a_stopped_one(int? blowAfter, int begun)
    {
        UnitDef toad = Toad with { Health = 20_000, Breath = Steam with { PauseMs = 5000 } };
        UnitDef hammer = Wall with { Mass = 5000, Melee = new MeleeDef(10, 60_000, 900, Force: 50_000) };
        Battle battle = Place([toad], [hammer, Wall, Wall], (0, 0), (1500, 0), (3500, 0), (4000, 0));
        BattleFigure figure = battle.Figures[0];
        battle.Figures[1].Cooldown = blowAfter ?? 1_000_000;
        Assert.Contains(new BreathDrawn(0), battle.Step());
        List<BattleEvent> events = [];
        while (Battle.IsBreathing(figure))
        {
            events.AddRange(battle.Step());
        }

        int ended = battle.Tick - 1;
        Assert.Equal(blowAfter is null ? 1 : begun, events.Count(one => one is BreathBegun));
        Assert.Equal(blowAfter is not null, events.Contains(new FigureStaggered(0, 1, Stagger.Heavy)));
        Assert.Equal((blowAfter ?? (Whole(Steam) - Battle.TickMs)) / Battle.TickMs, ended);
        Assert.Equal(toad.Breath!.PauseMs, figure.Breath!.PauseMs);
        Until(battle, one => one is BreathDrawn);
        Assert.Equal(toad.Breath.PauseMs / Battle.TickMs, battle.Tick - 1 - ended);
    }

    [Fact]
    public void Whoever_dies_breathes_no_more()
    {
        UnitDef hammer = Wall with { Melee = new MeleeDef(10_000, 60_000, 900) };
        Battle battle = Place([Toad with { Health = 100 }, Wall], [hammer, Wall, Wall, Wall with { Speed = 8000 }], (0, 0), (-9000, 0), (1500, 0), (3500, 0), (4000, 0), (4500, 2500));
        battle.Figures[2].Cooldown = 700;
        Until(battle, one => one is FigureDied { Figure: 0 });
        Assert.False(Battle.IsBreathing(battle.Figures[0]));
        LeadByHandTests.Give(battle, 5, SquadOrder.MoveTo(At(4500, -2500)));
        Assert.Empty(BreathOf(Run(battle, 5000)));
    }

    /// <summary>Hemmed in by crowds it does both, and never the one in the middle of the other.</summary>
    [Fact]
    public void It_never_breathes_and_breaks_out_at_once()
    {
        CrashDef crash = new(Impact: 100, Run: 3000, Speed: 5000, LeanMs: 600, PauseMs: 5000, Enemies: 4);
        UnitDef toad = Toad with { Crash = crash, Breath = Steam with { PauseMs = 5000 } };
        UnitDef footmen = Wall with { Figures = 6, Melee = new MeleeDef(5, 1200, 700) };
        Battle battle = new(Rules, BattleTests.Open(), Setups([toad]), Setups([footmen, footmen, footmen]), new Rng(3));
        for (int squad = 1; squad < battle.Squads.Count; squad++)
        {
            LeadByHandTests.Give(battle, squad, SquadOrder.AttackSquad(0));
        }

        (int runs, int breaths) = (0, 0);
        BattleFigure figure = battle.Figures[0];
        for (int tick = 0; tick < 180 * Battle.TicksPerSecond; tick++)
        {
            (bool hasRun, bool hasBreathed) = (figure.Crash!.Left > 0, Battle.IsBreathing(figure));
            IReadOnlyList<BattleEvent> events = battle.Step();
            (bool runsNow, bool breathesNow) = (events.Contains(new CrashBegun(0)), events.Contains(new BreathDrawn(0)));
            Assert.False((hasRun && breathesNow) || (hasBreathed && runsNow) || (runsNow && breathesNow));
            Assert.False(figure.Crash.Left > 0 && Battle.IsBreathing(figure));
            (runs, breaths) = (runs + (runsNow ? 1 : 0), breaths + (breathesNow ? 1 : 0));
        }

        Assert.True(runs > 5 && breaths > 5, $"{runs} runs and {breaths} breaths");
    }

    /// <summary>Of a whole army it takes three, but when only one or two of them are left, those are enough. Nobody counts on whoever hides.</summary>
    [Theory]
    [InlineData(3, 0, 0, true)]
    [InlineData(3, 5, 0, true)]
    [InlineData(2, 5, 0, false)]
    [InlineData(2, 1, 0, false)]
    [InlineData(2, 0, 0, true)]
    [InlineData(1, 1, 0, false)]
    [InlineData(1, 0, 0, true)]
    [InlineData(1, 0, 2, true)]
    [InlineData(2, 1, 1, false)]
    [InlineData(0, 1, 3, false)]
    public void It_waits_for_enough_enemies_or_for_all_who_are_left(int inFront, int elsewhere, int hidden, bool breathes)
    {
        SquadSetup[] foes = [.. Setups([.. InFront(inFront), .. Enumerable.Repeat(Wall, elsewhere)]), .. Setups([.. Enumerable.Repeat(Champion, hidden)]).Select(setup => setup with { Abilities = [Hide] })];
        Battle battle = Place(Rules, Setups([Toad]), foes, [(0, 0), .. Line(inFront), .. Enumerable.Range(0, elsewhere).Select(number => (-8000, 1000 * number)), .. Line(hidden)]);
        for (int squad = battle.Squads.Count - hidden; squad < battle.Squads.Count; squad++)
        {
            Assert.True(battle.Give(new AbilityCall(Battle.Defender, squad, 0)));
        }

        Assert.Equal(breathes, Run(battle, 2000).Contains(new BreathDrawn(0)));
    }

    /// <summary>The way free, it goes for them half a second later.</summary>
    [Theory]
    [InlineData(4, 0, true)]
    [InlineData(4, 1, false)]
    [InlineData(5, 1, true)]
    [InlineData(6, 2, false)]
    public void Friends_in_the_way_keep_it_from_breathing(int enemies, int friends, bool breathes)
    {
        Battle battle = Place([Toad, .. Enumerable.Repeat(Wall, friends)], InFront(enemies), [(0, 0), .. Enumerable.Range(0, friends).Select(number => (3200 + (900 * number), 0)), .. Line(enemies)]);
        Assert.Equal(breathes, Run(battle, 2000).Contains(new BreathDrawn(0)));
        foreach (BattleSquad friend in battle.Squads.Skip(1).Take(friends))
        {
            MoveTo(friend, (-5000, 1000 * friend.Index));
        }

        Assert.Equal(!breathes, Run(battle, 500).Contains(new BreathDrawn(0)));
    }

    /// <summary>Not even if he hides there: his own side knows where he is.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void It_never_begins_with_a_champion_of_its_own_in_the_strip(bool hides)
    {
        SquadSetup[] ours = Setups([Toad, Champion]);
        ours[1] = ours[1] with { Abilities = [Hide] };
        Battle battle = Place(Rules, ours, Setups(InFront(6)), [(0, 0), (3200, 0), .. Line(6)]);
        if (hides)
        {
            Assert.True(battle.Give(new AbilityCall(Battle.Attacker, 1, 0)));
        }

        Assert.DoesNotContain(new BreathDrawn(0), Run(battle, 5000));

        // Anybody else would have been one friend against six enemies. Once it breathes, he can still run into it.
        MoveTo(battle.Squads[1], (3200, 2500));
        Until(battle, one => one is BreathBegun);
        MoveTo(battle.Squads[1], (3200, 0));
        Assert.Contains(new FigureHit(1, 0, 800, HitKind.Breath), Run(battle, 1000));
    }

    /// <summary>One stands straight ahead, and all others in some other direction. It turns by an eighth of a circle at most, and no farther.</summary>
    [Theory]
    [InlineData(0, 0.0)]
    [InlineData(22, 22.5)]
    [InlineData(-45, -45.0)]
    [InlineData(45, 45.0)]
    [InlineData(75, null)]
    [InlineData(-90, null)]
    [InlineData(180, null)]
    public void It_only_breathes_to_the_front(int degrees, double? expected)
    {
        (double x, double y) = (Math.Cos(degrees * Math.PI / 180), Math.Sin(degrees * Math.PI / 180));
        (int, int)[] crowd = [.. ((int[])[3500, 3900, 4300, 4700]).Select(away => ((int)(away * x), (int)(away * y)))];
        Battle battle = Place([Toad], [Wall, .. InFront(4)], [(0, 0), (3000, 0), .. crowd]);
        bool breathes = Run(battle, 2000).Contains(new BreathDrawn(0));
        Assert.Equal(expected is not null, breathes);
        if (expected is { } angle)
        {
            (int X, int Y) way = battle.Figures[0].Heading;
            Assert.InRange((Math.Atan2(way.Y, way.X) * 180 / Math.PI) - angle, -0.5, 0.5);
        }
    }

    /// <summary>The squad that it was told to attack is in front, also if somebody else is closer.</summary>
    [Fact]
    public void In_front_is_whom_it_goes_for()
    {
        Battle battle = Place([Toad], [.. InFront(3), .. InFront(3)], [(0, 0), .. Line(3), (-2500, 0), (-2800, 0), (-3100, 0)]);
        LeadByHandTests.Give(battle, 0, SquadOrder.AttackSquad(1));
        Assert.Equal([1, 2, 3], BreathOf(Run(battle, Whole(Steam))).Select(hit => hit.Figure));

        Battle other = Place([Toad], [.. InFront(3), .. InFront(3)], [(0, 0), .. Line(3), (-2500, 0), (-2800, 0), (-3100, 0)]);
        Assert.Equal([4, 5, 6], BreathOf(Run(other, Whole(Steam))).Select(hit => hit.Figure));
    }

    /// <summary>The player gets a creature away whatever it is at. Every other order waits until the breath is over.</summary>
    [Theory]
    [InlineData(OrderKind.Move, 0)]
    [InlineData(OrderKind.Move, 300)]
    [InlineData(OrderKind.Move, 900)]
    [InlineData(OrderKind.Retreat, 0)]
    [InlineData(OrderKind.Retreat, 300)]
    [InlineData(OrderKind.Retreat, 900)]
    [InlineData(OrderKind.Attack, 300)]
    [InlineData(OrderKind.Attack, 900)]
    [InlineData(OrderKind.Hold, 900)]
    [InlineData(OrderKind.Guard, 300)]
    [InlineData(OrderKind.Advance, 900)]
    public void An_order_to_walk_comes_first_and_ends_a_breath(OrderKind kind, int after)
    {
        Battle battle = Place([Toad], InFront(4), [(0, 0), .. Line(4)]);
        BattleFigure figure = battle.Figures[0];
        Run(battle, after);
        LeadByHandTests.Give(battle, 0, kind switch
        {
            OrderKind.Move => SquadOrder.MoveTo(At(-8000, 0)),
            OrderKind.Advance => SquadOrder.AdvanceTo(At(20_000, 0)),
            OrderKind.Attack => SquadOrder.AttackSquad(4),
            _ => new SquadOrder(kind),
        });
        BattlePoint place = figure.Position;
        List<BattleEvent> events = Run(battle, 500);
        bool isSent = kind is OrderKind.Move or OrderKind.Retreat;
        Assert.Equal(!isSent, Battle.IsBreathing(figure));
        Assert.Equal(isSent, figure.Position != place);
        Assert.Equal(!isSent && after == 300, events.Contains(new BreathBegun(0)));
        if (isSent)
        {
            Assert.InRange(figure.Breath!.PauseMs, after == 0 ? 0 : Steam.PauseMs - 500, after == 0 ? 0 : Steam.PauseMs);
            Assert.DoesNotContain(new BreathDrawn(0), Run(battle, 1500));
        }
    }

    /// <summary>All who are close die in the first moment. It goes on until the end, and only then walks on.</summary>
    [Fact]
    public void An_advance_does_not_end_it_when_nobody_is_left_close_by()
    {
        UnitDef weak = Wall with { Health = 100 };
        Battle battle = Place([Toad], [weak, weak, weak, Wall], [(0, 0), .. Line(3), (22_000, 0)]);
        LeadByHandTests.Give(battle, 0, SquadOrder.AdvanceTo(At(20_000, 0)));
        Until(battle, one => one is BreathBegun);
        Assert.All(battle.Figures.Skip(1).Take(3), figure => Assert.False(figure.IsAlive));
        BattlePoint place = battle.Figures[0].Position;
        Run(battle, Steam.LastsMs - (2 * Battle.TickMs));
        Assert.True(Battle.IsBreathing(battle.Figures[0]));
        Assert.Equal(place, battle.Figures[0].Position);
        Run(battle, 1000);
        Assert.NotEqual(place, battle.Figures[0].Position);
    }

    [Theory]
    [InlineData(OrderKind.Hold)]
    [InlineData(OrderKind.Guard)]
    [InlineData(OrderKind.Attack)]
    [InlineData(OrderKind.Advance)]
    public void Whoever_holds_a_place_still_breathes(OrderKind kind)
    {
        Battle battle = Place([Toad], InFront(3), [(0, 0), .. Line(3)]);
        LeadByHandTests.Give(battle, 0, kind == OrderKind.Attack ? SquadOrder.AttackSquad(1) : kind == OrderKind.Advance ? SquadOrder.AdvanceTo(At(20_000, 0)) : new SquadOrder(kind));
        Assert.Contains(new BreathDrawn(0), battle.Step());
    }

    /// <summary>Everybody stands so far away that nobody would go for anybody without a reason. The enemies have one now.</summary>
    [Fact]
    public void Friends_who_were_burnt_do_not_go_for_it()
    {
        UnitDef toad = Toad with { Breath = Steam with { Range = 8000, Enemies = 1 } };
        Battle battle = Place([toad, Wall], [Wall, Wall, Wall], (0, 0), (1200, 0), (8300, 0), (8300, 700), (8300, -700));
        Array.ForEach([1, 2, 3, 4], squad => LeadByHandTests.Give(battle, squad, SquadOrder.Guard));
        Until(battle, one => one is BreathBegun);
        BattlePoint place = battle.Figures[1].Position;
        Run(battle, 500);
        Assert.Equal([1, 1, 1, 1], battle.Figures.Skip(1).Select(figure => Wall.Health - figure.Health == 800 ? 1 : 0));
        Assert.All(battle.Squads.Skip(2), squad => Assert.Equal((0, 0), (squad.LastShooter, squad.Quarry)));
        Assert.Equal((-1, place), (battle.Squads[1].LastShooter, battle.Figures[1].Position));
    }

    [Fact]
    public void Whoever_hides_is_burnt_and_found()
    {
        SquadSetup[] foes = Setups([.. InFront(3), Champion]);
        foes[3] = foes[3] with { Abilities = [Hide] };
        Battle battle = Place(Rules, Setups([Toad]), foes, [(0, 0), .. Line(3), (4500, 0)]);
        Assert.True(battle.Give(new AbilityCall(Battle.Defender, 4, 0)));
        List<BattleEvent> events = Until(battle, one => one is BreathBegun);
        Assert.Contains(new FigureHit(4, 0, 800, HitKind.Breath), events);
        Assert.Contains(new SquadUncovered(4), events);
        Assert.False(battle.Squads[4].IsHidden);
    }

    /// <summary>The first wound of a hero is the last one here. It is known in that moment what has become of them, as after every other wound.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(FixedMath.Whole)]
    public void A_hero_who_goes_down_from_a_breath_is_dead_or_injured_at_once(int chance)
    {
        GameRules rules = Rules with { Injuries = new InjuryRules { Champions = new(chance, 0, chance) } };
        Battle battle = Place(rules, Setups([Toad]), Setups([Champion with { Health = 100 }, .. InFront(3)]), [(0, 0), (4800, 0), .. Line(3)]);
        List<BattleEvent> events = Until(battle, one => one is BreathBegun);
        Assert.Equal(
            [new FigureHit(1, 0, 100, HitKind.Breath), new FigureDied(1, 1), new SquadFell(1, chance > 0)],
            events.Where(one => one is FigureDied or SquadFell or FigureHit { Figure: 1 }));
        Assert.Equal((true, chance > 0), (battle.Squads[1].IsDown, battle.Squads[1].IsInjured));
        Assert.DoesNotContain(BreathOf(Run(battle, 2000)), hit => hit.Figure == 1);
    }

    /// <summary>Every mount lives here that can. The breath burns it together with the rider, however little the creature weighs.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void No_mount_outlives_a_rider_whom_a_breath_kills(bool breathes)
    {
        GameRules rules = Rules with { MountsLive = FixedMath.Whole };
        UnitDef toad = Toad with { Mass = 1, Breath = breathes ? Steam : null };
        UnitDef rider = Wall with { Role = UnitRole.Cavalry, Health = 100 };
        Battle battle = Place(rules, Setups([toad]), Setups([rider, Wall, Wall]), [(0, 0), (1500, 0), (3500, 0), (4000, 0)]);
        FigureDied died = Until(battle, one => one is FigureDied).OfType<FigureDied>().Single();
        Assert.Equal((1, !breathes), (died.Figure, died.MountLives));
    }

    /// <summary>
    /// Only one of each side fights at a time. The toad waits behind somebody who falls at once, and so do most of its enemies. Newcomers
    /// have higher numbers than all who were there before.
    /// </summary>
    [Fact]
    public void Whoever_has_just_come_in_breathes_and_is_burnt()
    {
        UnitDef weak = Wall with { Id = "test:weak", Health = 1 };
        UnitDef crowd = Wall with { Id = "test:crowd", Figures = 6, Health = 3000, Melee = new MeleeDef(100, 1000, 400) };
        Battle battle = new(Rules, BattleTests.Open(), Setups([weak, Toad]), Setups([crowd, crowd]), new Rng(1), slots: 1);
        (int, int) burnt = (0, 0);
        BattleAi.PlayOut(battle, happened =>
        {
            if (happened is FigureHit { Kind: HitKind.Breath } hit)
            {
                Assert.Equal((2, Toad), (battle.SquadOf(hit.ByFigure).Index, battle.SquadOf(hit.ByFigure).Unit));
                burnt = battle.SquadOf(hit.Figure).Index == 1 ? (burnt.Item1 + 1, burnt.Item2) : (burnt.Item1, burnt.Item2 + 1);
            }
        });
        Assert.Equal((BattleOutcome.AttackerWins, 4), (battle.Outcome, battle.Squads.Count));
        Assert.True(burnt is { Item1: >= 3, Item2: >= 3 }, $"{burnt} burnt");
    }

    /// <summary>A pot of hot water comes down in the same moment. Each of the two does what it does alone, and nobody dies twice.</summary>
    [Theory]
    [InlineData(1_000_000)]
    [InlineData(700)]
    public void A_burst_and_a_breath_hit_at_the_same_time(int health)
    {
        UnitDef thrower = Wall with { Id = "test:thrower", Ranged = new RangedDef(400, 1000, 9000, 1000, 10_000, FixedMath.Whole, 2000, Element: Water, Burst: new BurstDef(Radius: 1000, Share: 5000)) };
        UnitDef target = Wall with { Health = health };
        int together = 0;
        for (int wait = 0; wait < 20; wait++)
        {
            Battle battle = Place([Toad, thrower], [target, target, target, Wall], [(0, 0), (0, 3000), .. Line(3), (20_000, 0)]);
            battle.Figures[1].Cooldown = wait * Battle.TickMs;
            List<BattleEvent> events = Until(battle, one => one is BreathBegun);
            if (!events.OfType<ShotBurst>().Any())
            {
                continue;
            }

            together++;
            FigureHit[] hits = [.. events.OfType<FigureHit>()];
            if (health < 800)
            {
                Assert.Equal([2, 3, 4], hits.Select(hit => hit.Figure).Order());
                Assert.Equal([2, 3, 4], events.OfType<FigureDied>().Select(died => died.Figure).Order());
                Assert.All(hits, hit => Assert.Equal(health, hit.Damage));
                continue;
            }

            Assert.All([2, 3, 4], figure => Assert.Equal(
                figure == hits.Single(hit => hit.Kind == HitKind.Shot).Figure ? (HitKind.Shot, 400) : (HitKind.Burst, 200),
                hits.Where(hit => hit.Figure == figure && hit.Kind != HitKind.Breath).Select(hit => (hit.Kind, hit.Damage)).Single()));
            Assert.Equal([2, 3, 4], hits.Where(hit => hit is { Kind: HitKind.Breath, Damage: 800 }).Select(hit => hit.Figure));
        }

        Assert.True(together > 0, "They never came at the same time.");
    }

    /// <summary>Riders in full gallop and somebody much heavier run into it. Whoever can be thrown lies on the ground now and then.</summary>
    [Theory]
    [InlineData(Stagger.Heavy)]
    [InlineData(Stagger.Flung)]
    public void No_charge_or_crash_throws_down_who_staggers_at_worst(Stagger worst)
    {
        UnitDef mountain = BattleTests.Unit("mountain", 1, 1_000_000, 0, 100, 2000) with
        {
            Role = UnitRole.Creature,
            Mass = 20_000,
            Radius = 800,
            Crash = new CrashDef(Impact: 100, Run: 3000, Speed: 5000, LeanMs: 600, PauseMs: 5000, Enemies: 1),
        };
        UnitDef riders = BattleTests.Riders with { Health = 1_000_000, Mass = 5000 };
        Battle battle = new(Rules, BattleTests.Open(), Setups([Toad with { WorstStagger = worst }]), Setups([riders, mountain, riders]), new Rng(1));
        List<Stagger> staggers = [];
        bool wasDown = false;
        for (int tick = 0; tick < 120 * Battle.TicksPerSecond; tick++)
        {
            for (int squad = 1; squad < battle.Squads.Count; squad++)
            {
                battle.Give(new BattleCommand(Battle.Defender, squad, SquadOrder.AttackSquad(0)));
            }

            staggers.AddRange(battle.Step().OfType<FigureStaggered>().Where(one => one.Figure == 0).Select(one => one.Stagger));
            wasDown |= battle.Figures[0].DownMs > 0;
        }

        Assert.Equal((worst, worst > Stagger.Heavy), (staggers.Max(), wasDown));
    }

    /// <summary>
    /// One breath fits into the 20 seconds that the estimate has in mind, and two into 30. Of the 6.75 square tiles of the strip half have
    /// somebody on them, so each of them counts for 3.375 people. Meanwhile it strikes nobody.
    /// </summary>
    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(20, 9100, 2700)]
    [InlineData(30, 13_200, 5400)]
    public void The_estimate_knows_what_a_breath_is_worth(int seconds, int blows, int breaths)
    {
        GameRules rules = Rules with { Pricing = Rules.Pricing with { Seconds = seconds } };
        (_, _, long struck, long burnt) = PointValue.DamageInBattle(rules, Toad, level: 1);
        Assert.Equal(seconds == 1 ? (500, 0) : (blows, breaths), (struck, burnt));
        Assert.Equal(seconds * 500, PointValue.DamageInBattle(rules, Toad with { Breath = null }, level: 1).Blows);
        Assert.Equal(seconds > 1, PointValue.Of(rules, Toad) > PointValue.Of(rules, Toad with { Breath = null }));
    }

    /// <summary>CI runs this on Windows and Linux. It changes with the rules for them and with those for everybody. Replace the number then, after checking that you meant to.</summary>
    [Fact]
    public void Every_machine_computes_the_same_battle_with_a_breath()
    {
        UnitDef toad = Toad with { Health = 15_000, Breath = Steam with { PauseMs = 5000 }, Crash = new CrashDef(100, 3000, 5000, 600, 8000, 4) };
        Battle first = Fight();
        Assert.Equal(first.Hash(), Fight().Hash());
        Assert.Equal(15239543022914215388UL, first.Hash());

        Battle Fight()
        {
            UnitDef weak = Wall with { Figures = 6, Health = 1200, Melee = new MeleeDef(120, 1200, 700, Accuracy: 9000) };
            Battle battle = new(BattleTests.Rules, BattleTests.Open(), Setups([toad, BattleTests.Riders, weak]), Setups([weak, weak, BattleTests.Archers, toad]), new Rng(42));
            int burnt = 0;
            BattleAi.PlayOut(battle, happened => burnt += happened is FigureHit { Kind: HitKind.Breath } ? 1 : 0);
            Assert.True(burnt > 10, $"{burnt} burnt");
            return battle;
        }
    }

    /// <summary>How far it is with its breath decides what comes next, so two battles that only differ in that are not the same.</summary>
    [Fact]
    public void How_far_a_breath_is_belongs_to_the_battle()
    {
        List<ulong> hashes = [];
        foreach (Action<BattleBreath> change in (Action<BattleBreath>[])[_ => { }, breath => breath.PauseMs = 50, breath => breath.WindUpMs = 50, breath => breath.LastsMs = 50, breath => breath.Burnt.Add(1)])
        {
            Battle battle = Place([Toad], InFront(3), [(0, 0), .. Line(3)]);
            change(battle.Figures[0].Breath!);
            hashes.Add(battle.Hash());
        }

        Assert.Equal(hashes.Count, hashes.Distinct().Count());
    }

    /// <summary>From the first moment until nobody is hurt any more.</summary>
    private static int Whole(BreathDef breath) => breath.WindUpMs + breath.LastsMs;

    /// <summary>So many enemies, for the places of <see cref="Line"/>.</summary>
    private static UnitDef[] InFront(int enemies) => [.. Enumerable.Repeat(Wall, enemies)];

    /// <summary>Places in one line straight ahead, so close to each other that no other direction is as good. There is room for six.</summary>
    private static (int, int)[] Line(int places) => [.. Enumerable.Range(0, places).Select(number => (3000 + (500 * number), 0))];

    private static BattlePoint At(int ahead, int aside) => new(X + ahead, Y + aside);

    private static SquadSetup[] Setups(IReadOnlyList<UnitDef> units) => [.. BattleTests.Setups(units)];

    private static Battle Place(UnitDef[] ours, UnitDef[] foes, params (int Ahead, int Aside)[] places) => Place(Rules, Setups(ours), Setups(foes), places);

    /// <summary>Everybody holds the place that they are given.</summary>
    /// <param name="places">One for every figure, seen from the place of the toad, which looks along the first number.</param>
    private static Battle Place(GameRules rules, SquadSetup[] ours, SquadSetup[] foes, (int Ahead, int Aside)[] places, GridPoint[]? rocks = null)
    {
        Battle battle = new(rules, BattleTests.Open(rocks), ours, foes, new Rng(1));
        Assert.Equal(battle.Figures.Count, places.Length);
        foreach ((BattleFigure figure, (int ahead, int aside)) in battle.Figures.Zip(places))
        {
            figure.Position = At(ahead, aside);
        }

        foreach (BattleSquad squad in battle.Squads)
        {
            squad.ForgetCentre();
            LeadByHandTests.Give(battle, squad.Index, SquadOrder.Hold);
        }

        return battle;
    }

    private static void MoveTo(BattleSquad squad, (int Ahead, int Aside) place)
    {
        Assert.Single(squad.Figures).Position = At(place.Ahead, place.Aside);
        squad.ForgetCentre();
    }

    private static FigureHit[] BreathOf(List<BattleEvent> events) => [.. events.OfType<FigureHit>().Where(hit => hit.Kind == HitKind.Breath)];

    private static List<BattleEvent> Run(Battle battle, int milliseconds)
    {
        List<BattleEvent> events = [];
        for (int time = 0; time < milliseconds; time += Battle.TickMs)
        {
            events.AddRange(battle.Step());
        }

        return events;
    }

    /// <summary>All that happens in the first tick with something like that.</summary>
    private static List<BattleEvent> Until(Battle battle, Predicate<BattleEvent> isWanted)
    {
        while (true)
        {
            Assert.True(battle.Tick < 120 * Battle.TicksPerSecond && !battle.IsOver);
            List<BattleEvent> events = [.. battle.Step()];
            if (events.Exists(isWanted))
            {
                return events;
            }
        }
    }
}
