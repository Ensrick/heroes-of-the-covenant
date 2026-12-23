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
        SquadChange[] changes = [new(Speed: 500, Attack: 300, Interval: -400, Blows: 100), new(Attack: -100, Armour: 5, Range: 1000), new(Interval: 100, Armour: -2, Blows: -700)];
        Assert.Equal(new SquadChange(Speed: 500, Attack: 200, Armour: 3, Interval: -300, Range: 1000, Blows: -600), SquadChange.Sum(changes));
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

    private static Battle Start(params SquadChange[] changes) => Start(Archers, changes);

    private static Battle Start(UnitDef unit, SquadChange[] changes)
    {
        List<SquadSetup> attackers = [.. BattleTests.Setups([unit]).Select(setup => setup with { Changes = changes })];
        Battle battle = new(Rules, BattleTests.Open(), attackers, BattleTests.Setups([Wall]), new Rng(1));
        Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1))));
        return battle;
    }
}
