using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Balance;

/// <summary>The combat formulas. Battles, prices and tooltips all use these.</summary>
public static class Combat
{
    public static int AtLevel(GameRules rules, UnitDef unit, int value, int level)
    {
        int growth = unit.Role == UnitRole.Champion ? rules.ChampionGrowth : rules.TroopGrowth;
        return FixedMath.ApplyBasisPoints(value, FixedMath.Whole + (growth * (level - 1)));
    }

    /// <summary>Price of a healthy squad of this level.</summary>
    public static int WorthOf(GameRules rules, UnitDef unit, int level) => AtLevel(rules, unit, unit.Price, level);

    /// <summary>Mana of a rested squad in a realm with this much magic.</summary>
    public static int ManaOf(GameRules rules, UnitDef unit, int level, int magic) =>
        unit.Mana == 0 ? 0 : AtLevel(rules, unit, unit.Mana + (magic * rules.ManaPerMagic), level);

    /// <summary>Damage that a figure can take before it falls, counting its armour.</summary>
    public static long EffectiveHealth(int health, int armour) => health * (100L + armour) / 100;

    /// <summary>Damage after armour, before the random roll. Armour never blocks a hit completely.</summary>
    /// <param name="armour">That of the defender, with all that spells do to it.</param>
    public static int ExpectedDamage(GameRules rules, int attack, UnitDef attacker, UnitDef defender, int armour)
    {
        int advantage = attacker.StrongAgainst.Contains(defender.Role) ? rules.AdvantageDamage : FixedMath.Whole;
        return Math.Max(1, FixedMath.MulDiv(attack, 100L * advantage, (100L + armour) * FixedMath.Whole));
    }

    public static int RollDamage(GameRules rules, int expected, Rng rng)
    {
        int roll = rng.Chance(rules.CriticalChance)
            ? rules.CriticalDamage
            : rng.Between(rules.RollMinimum, rules.RollMaximum);
        return Math.Max(1, FixedMath.ApplyBasisPoints(expected, roll));
    }

    public static int MaximumLevel(GameRules rules, UnitDef unit) =>
        unit.Role == UnitRole.Champion ? rules.ChampionMaximumLevel : rules.TroopMaximumLevel;

    public static int LevelFor(GameRules rules, UnitDef unit, int experience)
    {
        int maximum = MaximumLevel(rules, unit);
        int level = 1;
        while (level < maximum && level <= rules.LevelThresholds.Count && experience >= rules.LevelThresholds[level - 1])
        {
            level++;
        }

        return level;
    }
}
