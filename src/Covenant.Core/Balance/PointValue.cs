using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Balance;

/// <summary>
/// First estimate of what a squad is worth, from a finite-headcount Lanchester square law.
/// See docs/design/balance.md. Simulated battles correct it where position matters.
/// </summary>
public static class PointValue
{
    public static int Of(GameRules rules, UnitDef unit, int level = 1)
    {
        int attack = Combat.AtLevel(rules, unit, unit.Melee.Attack, level);
        int interval = unit.Melee.IntervalMs;
        if (unit.Ranged is { } ranged && ranged.Attack * (long)interval > unit.Melee.Attack * (long)ranged.IntervalMs)
        {
            attack = Combat.AtLevel(rules, unit, ranged.Attack, level);
            interval = ranged.IntervalMs;
        }

        long damagePerSecond = attack * 1000L / interval;
        long effectiveHealth = Combat.AtLevel(rules, unit, unit.Health, level) * (100L + unit.Armour) / 100;
        long squads = rules.PricingSquads;
        long headcount = unit.Figures * ((squads * unit.Figures) + 1);
        return (int)FixedMath.Sqrt(checked(damagePerSecond * effectiveHealth * headcount / (squads + 1)));
    }
}
