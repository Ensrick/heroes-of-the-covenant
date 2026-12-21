using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Tests;

/// <summary>
/// Defence, which large creatures above all have, and the offence of weapons, which goes through it. All dice that change damage are
/// taken out, so that every hit does what it is expected to.
/// </summary>
public class DefenceAndOffenceTests
{
    private static readonly GameRules Rules = BattleTests.Rules with
    {
        RollMinimum = FixedMath.Whole,
        RollMaximum = FixedMath.Whole,
        CriticalChance = 0,
    };

    /// <summary>It holds its place and hardly fights back.</summary>
    private static readonly UnitDef Wall = BattleTests.Unit("wall", 1, 100_000, 0, 10, 10_000) with { Radius = 700 };

    private static readonly UnitDef Swordsman = BattleTests.Unit("swordsman", 1, 5000, 0, 300, 1000);

    private static readonly UnitDef Bowman = BattleTests.Unit("bowman", 1, 5000, 0, 10, 1000) with
    {
        Role = UnitRole.Missile,
        Ranged = new RangedDef(300, 1000, 8000, 50, 14000, FixedMath.Whole),
    };

    /// <summary>
    /// Damage that gets through armour is multiplied by 100 / (100 + the defence above the offence of the weapon). Offence as high as
    /// the defence, or higher, does full damage, and of the defence only the part above the offence counts. Blows and shots alike.
    /// </summary>
    [Theory]
    [InlineData(0, 0, 0, 300)]
    [InlineData(0, 50, 0, 200)]
    [InlineData(0, 50, 20, 231)]
    [InlineData(0, 50, 50, 300)]
    [InlineData(0, 50, 80, 300)]
    [InlineData(0, 100, 0, 150)]
    [InlineData(50, 50, 0, 133)]
    [InlineData(50, 50, 50, 200)]
    public void Defence_takes_away_what_the_offence_of_a_weapon_does_not_go_through(int armour, int defence, int offence, int damage)
    {
        UnitDef wall = Wall with { Armour = armour, Defence = defence };
        Assert.Equal([damage], DamageOfHits(Swordsman with { Melee = Swordsman.Melee with { Offence = offence } }, wall, HitKind.Blow));
        Assert.Equal([damage], DamageOfHits(Bowman with { Ranged = Bowman.Ranged! with { Offence = offence } }, wall, HitKind.Shot));
    }

    /// <summary>Riders charge with the weapon of their blows, and spearmen meet a charge with theirs. So both go through defence as far as its offence.</summary>
    [Fact]
    public void A_charge_and_a_spear_against_it_strike_with_the_offence_of_the_blows()
    {
        UnitDef riders = BattleTests.Riders;
        UnitDef giant = Wall with { Health = 40_000, Armour = 50 };
        int full = FirstHit(riders, giant with { Defence = 0 }, HitKind.Impact, SquadOrder.Hold);
        Assert.InRange(FirstHit(riders, giant with { Defence = 50 }, HitKind.Impact, SquadOrder.Hold), (full * 2 / 3) - 1, (full * 2 / 3) + 1);
        Assert.Equal(full, FirstHit(riders with { Melee = riders.Melee with { Offence = 50 } }, giant with { Defence = 50 }, HitKind.Impact, SquadOrder.Hold));

        UnitDef spears = BattleTests.Spears;
        int braced = FirstHit(riders, spears, HitKind.Spear, SquadOrder.Guard);
        Assert.InRange(FirstHit(riders with { Defence = 50 }, spears, HitKind.Spear, SquadOrder.Guard), (braced * 2 / 3) - 1, (braced * 2 / 3) + 1);
        Assert.Equal(braced, FirstHit(riders with { Defence = 50 }, spears with { Melee = spears.Melee with { Offence = 50 } }, HitKind.Spear, SquadOrder.Guard));
    }

    /// <summary>Every damage that the hits of one kind by the attacker did to the wall, which holds, in 30 seconds.</summary>
    private static List<int> DamageOfHits(UnitDef attacker, UnitDef wall, HitKind kind)
    {
        Battle battle = Start(attacker, wall, SquadOrder.Hold);
        List<int> damage = [];
        for (int tick = 0; tick < 30 * Battle.TicksPerSecond; tick++)
        {
            damage.AddRange(battle.Step().OfType<FigureHit>().Where(hit => hit.ByFigure == 0 && hit.Kind == kind).Select(hit => hit.Damage));
        }

        return [.. damage.Distinct()];
    }

    /// <summary>The damage of the first hit of a kind, from either side, when the attackers go for the defenders.</summary>
    private static int FirstHit(UnitDef attackers, UnitDef defenders, HitKind kind, SquadOrder order)
    {
        Battle battle = Start(attackers, defenders, order);
        for (int tick = 0; tick < 20 * Battle.TicksPerSecond; tick++)
        {
            if (battle.Step().OfType<FigureHit>().FirstOrDefault(hit => hit.Kind == kind) is { } first)
            {
                return first.Damage;
            }
        }

        throw new InvalidOperationException($"Nobody was hit by a {kind}.");
    }

    private static Battle Start(UnitDef attackers, UnitDef defenders, SquadOrder order)
    {
        Battle battle = new(Rules, BattleTests.Open(), BattleTests.Setups([attackers]), BattleTests.Setups([defenders]), new Rng(1));
        Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1))));
        Assert.True(battle.Give(new BattleCommand(Battle.Defender, 1, order)));
        return battle;
    }
}
