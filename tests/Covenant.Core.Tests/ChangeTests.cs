using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Tests;

/// <summary>What is different about a squad for a whole battle, because of an artifact, its culture or its race.</summary>
public class ChangeTests
{
    private static readonly GameRules Rules = BattleTests.Rules;
    private static readonly UnitDef Archers = BattleTests.Archers with { Ranged = new RangedDef(10, 2000, 8000, 200, 14000, 8000) };

    private static readonly UnitDef Fighters = BattleTests.Unit("fighters", 4, 1000, 0, 10, 1200);

    /// <summary>A target that stands still, hardly ever strikes, and lasts.</summary>
    private static readonly UnitDef Wall = BattleTests.Unit("wall", 1, 100_000, 0, 10, 60_000) with { Speed = 0 };

    [Fact]
    public void Several_changes_add_up()
    {
        SquadChange[] changes =
        [
            new(Speed: 500, Attack: 300, Interval: -400, Blows: 100, Aim: 700), new(Attack: -100, Armour: 5, Range: 1000, Shots: 250),
            new(Interval: 100, Armour: -2, Blows: -700, Shots: 50, Aim: -100, Supply: 2500), new(Supply: -500),
        ];
        Assert.Equal(new SquadChange(Speed: 500, Attack: 200, Armour: 3, Interval: -300, Range: 1000, Blows: -600, Shots: 300, Aim: 600, Supply: 2000), SquadChange.Sum(changes));
        Assert.Equal(new SquadChange(), SquadChange.Sum([]));
    }

    /// <summary>A shield is in the way of a weapon, but not of a throw.</summary>
    [Fact]
    public void What_only_concerns_blows_leaves_shots_as_they_are_and_adds_up_with_the_rest()
    {
        UnitDef strong = Archers with { Melee = Archers.Melee with { Attack = 1000 }, Ranged = Archers.Ranged! with { Attack = 1000 } };
        BattleSquad squad = Start(strong, [new SquadChange(Blows: -2000)]).Squads[0];
        Assert.Equal((800, 1000), (squad.MeleeAttack, squad.RangedAttack));
        BattleSquad both = Start(strong, [new SquadChange(Blows: -2000), new SquadChange(Attack: 1000)]).Squads[0];
        Assert.Equal((900, 1100), (both.MeleeAttack, both.RangedAttack));

        // 1000 more of 800 is more than of 1000. What is on top of the attack says so.
        Assert.Equal(new SquadChange(Attack: 1000, Blows: 250), squad.EffectOf(new SquadChange(Attack: 1000)));
        Assert.Equal(new SquadChange(Blows: 1250), squad.EffectOf(new SquadChange(Blows: 1000)));
    }

    [Fact]
    public void Whoever_strikes_faster_also_shoots_faster()
    {
        BattleSquad normal = Start().Squads[0];
        BattleSquad quick = Start(new SquadChange(Interval: -1000)).Squads[0];
        Assert.Equal((1250, 2000), (normal.MeleeInterval, normal.RangedInterval));
        Assert.Equal((1125, 1800), (quick.MeleeInterval, quick.RangedInterval));

        SquadChange twice = new(Interval: -5000);
        Assert.InRange(Attacks(Archers, twice), Attacks(Archers) * 19 / 10, Attacks(Archers) * 21 / 10);
        Assert.InRange(Attacks(Fighters, twice), Attacks(Fighters) * 19 / 10, Attacks(Fighters) * 21 / 10);

        static int Attacks(UnitDef unit, params SquadChange[] changes)
        {
            Battle battle = Start(unit, changes);
            int attacks = 0;
            for (int tick = 0; tick < 60_000 / Battle.TickMs; tick++)
            {
                attacks += battle.Step().Count(one => one is ShotFired or FigureHit { Kind: HitKind.Blow });
            }

            return attacks;
        }
    }

    /// <summary>The captains choose by it whom a spell helps most.</summary>
    [Fact]
    public void Whoever_shoots_twice_as_fast_does_twice_the_damage_per_second()
    {
        Assert.True(DamagePerSecond() > 0);
        Assert.Equal(2 * DamagePerSecond(), DamagePerSecond(new SquadChange(Interval: -5000)));

        static long DamagePerSecond(params SquadChange[] changes)
        {
            Battle battle = Start(changes);
            while (!battle.Step().OfType<ShotFired>().Any())
            {
            }

            return battle.DamagePerSecond(battle.Squads[0].Figures[0]);
        }
    }

    [Fact]
    public void Whoever_shoots_farther_stops_farther_away()
    {
        Assert.Equal((8000, 10_000), (Start().Squads[0].Range, Start(new SquadChange(Range: 2500)).Squads[0].Range));
        Assert.InRange(FirstShot(new SquadChange(Range: 2500)) - FirstShot(), 1500, 2500);

        // How far apart both are when the first shot is on its way.
        static long FirstShot(params SquadChange[] changes)
        {
            Battle battle = Start(changes);
            while (!battle.Step().OfType<ShotFired>().Any())
            {
            }

            return FixedMath.Sqrt(battle.Squads[0].Centre.SquaredDistanceTo(battle.Squads[1].Centre));
        }
    }

    /// <summary>Better arrows do nothing for the weapon at an archer's side, nor for a horse that rides somebody down.</summary>
    [Fact]
    public void What_only_concerns_shots_leaves_blows_and_charges_as_they_are()
    {
        UnitDef strong = Archers with
        {
            Melee = Archers.Melee with { Attack = 1000 },
            Ranged = Archers.Ranged! with { Attack = 1000 },
            Charge = new ChargeDef(4000, 1000),
        };
        BattleSquad usual = Start(strong, []).Squads[0];
        BattleSquad better = Start(strong, [new SquadChange(Shots: 1500)]).Squads[0];
        Assert.Equal((usual.MeleeAttack, 1150, usual.Impact), (better.MeleeAttack, better.RangedAttack, better.Impact));
        BattleSquad both = Start(strong, [new SquadChange(Shots: -2000), new SquadChange(Attack: 1000)]).Squads[0];
        Assert.Equal((1100, 900), (both.MeleeAttack, both.RangedAttack));
        Assert.Equal(new SquadChange(Attack: 1000, Shots: 250), Start(strong, [new SquadChange(Shots: -2000)]).Squads[0].EffectOf(new SquadChange(Attack: 1000)));
    }

    /// <summary>Nobody hits more often than always, and what somebody else expects of a squad is what it does.</summary>
    [Fact]
    public void Whoever_aims_better_hits_more_often_but_never_more_than_always()
    {
        Assert.Equal((8000, 8800, 10_000, 100), (AccuracyWith(0), AccuracyWith(800), AccuracyWith(5000), AccuracyWith(-9000)));
        Assert.Equal(0, Start(Fighters, [new SquadChange(Aim: 800)]).Squads[0].Accuracy);
        Assert.Equal(new SquadChange(Aim: 2000), Start().Squads[0].EffectOf(new SquadChange(Aim: 5000)));
        Assert.Equal(new SquadChange(), Start(Fighters, []).Squads[0].EffectOf(new SquadChange(Aim: 5000)));

        foreach (SquadChange change in (SquadChange[])[new(), new(Aim: -4000), new(Aim: 2000)])
        {
            Battle battle = Start(change);
            BattleSquad squad = battle.Squads[0];
            Assert.Equal(4L * squad.RangedAttack * 1000 * squad.Accuracy / FixedMath.Whole / squad.RangedInterval, Battle.HarmOf(squad, shoots: true));
            ShotFired[] shots = [.. Enumerable.Range(0, 200_000 / Battle.TickMs).SelectMany(_ => battle.Step()).OfType<ShotFired>()];
            Assert.InRange(shots.Count(shot => shot.WillHit) * 100 / shots.Length, (squad.Accuracy / 100) - 8, (squad.Accuracy / 100) + 8);
        }

        static int AccuracyWith(int aim) => Start(new SquadChange(Aim: aim)).Squads[0].Accuracy;
    }

    /// <summary>A quiver holds more, a few javelins become a few more, and nobody ends up with no shots at all.</summary>
    [Theory]
    [InlineData(60, 2500, 75)]
    [InlineData(60, 7500, 105)]
    [InlineData(30, 2500, 38)]
    [InlineData(4, 2500, 5)]
    [InlineData(4, 7500, 7)]
    [InlineData(10, -10_000, 2)]
    public void Whoever_brings_more_shots_can_shoot_more_often(int usual, int supply, int expected)
    {
        UnitDef archers = Archers with { Ranged = Archers.Ranged! with { Shots = usual, IntervalMs = 1000 } };
        Battle battle = Start(archers, [new SquadChange(Supply: supply)]);
        Assert.All(battle.Squads[0].Figures, figure => Assert.Equal(expected, figure.ShotsLeft));
        int shots = Enumerable.Range(0, 200_000 / Battle.TickMs).SelectMany(_ => battle.Step()).OfType<ShotFired>().Count();
        Assert.Equal(archers.Figures * expected, shots);
    }

    /// <summary>Those who wait for room on the field bring as many shots as those who stand on it from the start.</summary>
    [Fact]
    public void Whoever_comes_in_later_brings_more_shots_as_well()
    {
        List<SquadSetup> many = [.. BattleTests.Setups([Archers, Archers, Archers]).Select(setup => setup with { Changes = [new SquadChange(Supply: 5000)] })];
        UnitDef strong = Fighters with { Health = 100_000, Melee = Fighters.Melee with { Attack = 10_000 } };
        Battle battle = new(Rules, BattleTests.Open(), many, BattleTests.Setups([strong]), new Rng(1), slots: 1);
        Assert.Equal(2, battle.Waiting(Battle.Attacker).Count);
        BattleAi[] captains = [new(Battle.Attacker), new(Battle.Defender)];
        SquadArrived? arrived = null;
        while (arrived is null)
        {
            Assert.False(battle.IsOver);
            Array.ForEach(captains, captain => captain.Act(battle));
            arrived = battle.Step().OfType<SquadArrived>().FirstOrDefault();
        }

        Assert.NotEqual(0, arrived.Squad);
        Assert.All(battle.Squads[arrived.Squad].Figures, figure => Assert.Equal(300, figure.ShotsLeft));
    }

    private static Battle Start(params SquadChange[] changes) => Start(Archers, changes);

    private static Battle Start(UnitDef unit, SquadChange[] changes)
    {
        List<SquadSetup> attackers = [.. BattleTests.Setups([unit]).Select(setup => setup with { Changes = changes })];
        Battle battle = new(Rules, BattleTests.Open(), attackers, BattleTests.Setups([Wall]), new Rng(1));
        Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1))));
        return battle;
    }
}
