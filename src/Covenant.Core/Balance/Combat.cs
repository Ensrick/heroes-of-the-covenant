using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Balance;

/// <summary>The combat formulas. Battles, prices and tooltips all use these.</summary>
public static class Combat
{
    /// <summary>Nobody gets this far by fighting. It only keeps damaged files from breaking the numbers.</summary>
    public const int MaximumLevel = 1000;

    public static int AtLevel(GameRules rules, UnitDef unit, int value, int level)
    {
        int growth = unit.Role == UnitRole.Champion ? rules.ChampionGrowth : rules.TroopGrowth;
        return FixedMath.ApplyBasisPoints(value, FixedMath.Whole + (growth * (level - 1)));
    }

    /// <summary>Price of a healthy squad of this level.</summary>
    public static int WorthOf(GameRules rules, UnitDef unit, int level) => AtLevel(rules, unit, unit.Price, level);

    /// <summary>Mana of a rested squad.</summary>
    /// <param name="lent">What the buildings of its realm give to everyone who has any.</param>
    public static int ManaOf(GameRules rules, UnitDef unit, int level, int lent) => unit.Mana == 0 ? 0 : AtLevel(rules, unit, unit.Mana + lent, level);

    /// <summary>Armour never takes away more than half of the damage. With <see cref="ExpectedDamage"/> that is this many points.</summary>
    public const int MostArmour = 100;

    /// <summary>Share of blows and shots that would land on the unit and do, in basis points.</summary>
    public static int Landing(GameRules rules, UnitDef unit) => FixedMath.Whole - Math.Min(unit.Avoidance, rules.MostAvoidance);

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

    /// <summary>All the experience that a squad needs to get from level 1 to another one.</summary>
    public static int ExperienceFor(GameRules rules, int level)
    {
        int steps = level - 1;
        return (steps * rules.Levels.First) + (steps * (steps - 1) / 2 * rules.Levels.Step);
    }

    public static int LevelFor(GameRules rules, int experience)
    {
        int level = 1;
        while (level < MaximumLevel && experience >= ExperienceFor(rules, level + 1))
        {
            level++;
        }

        return level;
    }
}
