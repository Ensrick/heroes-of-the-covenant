using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Tests;

/// <summary>Every unit has a chance of its own that a blow or a shot does several times its damage. All other dice about damage are taken out.</summary>
public class CriticalHitTests
{
    private static readonly GameRules Rules = BattleTests.Rules with
    {
        RollMinimum = FixedMath.Whole,
        RollMaximum = FixedMath.Whole,
        CriticalChance = 0,
        CriticalDamage = 30_000,
    };

    /// <summary>It holds its place and hardly fights back.</summary>
    private static readonly UnitDef Wall = BattleTests.Unit("wall", 1, 100_000, 0, 10, 10_000) with { Radius = 700 };

    private static readonly UnitDef Swordsman = BattleTests.Unit("swordsman", 1, 5000, 0, 300, 1000);

    private static readonly UnitDef Bowman = BattleTests.Unit("bowman", 1, 5000, 0, 10, 1000) with
    {
        Role = UnitRole.Missile,
        Ranged = new RangedDef(300, 1000, 8000, 50, 14000, FixedMath.Whole),
    };

    /// <summary>Blows and shots alike, and the event says which hits were critical, so that everybody can see them.</summary>
    [Fact]
    public void Critical_hits_do_three_times_the_damage()
    {
        foreach ((UnitDef unit, HitKind kind) in ((UnitDef, HitKind)[])[(Swordsman, HitKind.Blow), (Bowman, HitKind.Shot)])
        {
            Assert.All(HitsOf(unit with { CriticalChance = 0 }, Wall, kind), hit => Assert.Equal((300, false), (hit.Damage, hit.IsCritical)));
            Assert.All(HitsOf(unit with { CriticalChance = FixedMath.Whole }, Wall, kind), hit => Assert.Equal((900, true), (hit.Damage, hit.IsCritical)));
            List<FigureHit> some = HitsOf(unit with { CriticalChance = FixedMath.Whole / 2 }, Wall, kind);
            Assert.Contains(some, hit => hit.IsCritical);
            Assert.Contains(some, hit => !hit.IsCritical);
            Assert.All(some, hit => Assert.Equal(hit.IsCritical ? 900 : 300, hit.Damage));
        }
    }

    [Fact]
    public void Whose_file_says_nothing_has_the_usual_chance()
    {
        Assert.Equal(700, Combat.CriticalChanceOf(Rules with { CriticalChance = 700 }, Swordsman));
        Assert.Equal(1500, Combat.CriticalChanceOf(Rules with { CriticalChance = 700 }, Swordsman with { CriticalChance = 1500 }));
        Assert.Equal(0, Combat.CriticalChanceOf(Rules with { CriticalChance = 700 }, Swordsman with { CriticalChance = 0 }));
    }

    /// <summary>A charge kills with its force, and a spear against it with that of the rider. Neither needs luck on top.</summary>
    [Fact]
    public void Charges_and_spears_against_them_are_never_critical()
    {
        Battle battle = Start(BattleTests.Riders with { CriticalChance = FixedMath.Whole }, BattleTests.Spears with { CriticalChance = FixedMath.Whole }, SquadOrder.Guard);
        List<FigureHit> hits = Hits(battle, seconds: 20);
        Assert.Contains(hits, hit => hit.Kind is HitKind.Impact or HitKind.Spear);
        Assert.Contains(hits, hit => hit.Kind == HitKind.Blow);
        Assert.All(hits, hit => Assert.True(!hit.IsCritical || hit.Kind == HitKind.Blow));
    }

    /// <summary>What is left of a critical hit carries over to the next of the squad, like that of any other. It is still one hit.</summary>
    [Fact]
    public void What_carries_over_is_no_second_critical_hit()
    {
        UnitDef thin = BattleTests.Unit("thin", 6, 300, 0, 1, 10_000);
        Battle battle = Start(Swordsman with { CriticalChance = FixedMath.Whole }, thin, SquadOrder.Hold);
        while (true)
        {
            FigureHit[] hits = [.. battle.Step().OfType<FigureHit>().Where(hit => hit.ByFigure == 0)];
            if (hits.Length > 0)
            {
                Assert.Equal([true, false, false], hits.Select(hit => hit.IsCritical));
                Assert.All(hits, hit => Assert.Equal(300, hit.Damage));
                return;
            }
        }
    }

    [Theory]
    [InlineData(500)]
    [InlineData(2500)]
    public void They_happen_as_often_as_the_unit_says(int chance)
    {
        Rng rng = new(7);
        int critical = Enumerable.Range(0, 20_000).Count(_ => Combat.RollDamage(Rules, 100, chance, rng).IsCritical);
        Assert.InRange(critical, (2 * chance) - 250, (2 * chance) + 250);
    }

    /// <summary>One in four hits does three times the damage, so all of them together do half as much again.</summary>
    [Fact]
    public void Worth_counts_them()
    {
        Assert.Equal(15_000, Combat.AverageRoll(Rules, 2500));
        UnitDef lucky = Swordsman with { CriticalChance = 2500 };
        UnitDef strong = Swordsman with { Melee = Swordsman.Melee with { Attack = 450 } };
        Assert.InRange(PointValue.Of(Rules, lucky), PointValue.Of(Rules, strong) - 1, PointValue.Of(Rules, strong) + 1);
        Assert.True(PointValue.Of(Rules, lucky) > PointValue.Of(Rules, Swordsman));
    }

    private static List<FigureHit> HitsOf(UnitDef attacker, UnitDef wall, HitKind kind) =>
        [.. Hits(Start(attacker, wall, SquadOrder.Hold), seconds: 30).Where(hit => hit.ByFigure == 0 && hit.Kind == kind)];

    private static List<FigureHit> Hits(Battle battle, int seconds)
    {
        List<FigureHit> hits = [];
        for (int tick = 0; tick < seconds * Battle.TicksPerSecond && !battle.IsOver; tick++)
        {
            hits.AddRange(battle.Step().OfType<FigureHit>());
        }

        Assert.NotEmpty(hits);
        return hits;
    }

    private static Battle Start(UnitDef attackers, UnitDef defenders, SquadOrder order)
    {
        Battle battle = new(Rules, BattleTests.Open(), BattleTests.Setups([attackers]), BattleTests.Setups([defenders]), new Rng(1));
        Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1))));
        Assert.True(battle.Give(new BattleCommand(Battle.Defender, 1, order)));
        return battle;
    }
}
