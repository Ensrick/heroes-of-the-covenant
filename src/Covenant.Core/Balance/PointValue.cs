using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Balance;

/// <summary>
/// First estimate of what a squad is worth, from a finite-headcount Lanchester square law.
/// See docs/design/balance.md. Simulated battles correct it where position matters.
/// </summary>
public static class PointValue
{
    /// <summary>The estimate takes the enemies to have no defence and no offence. Most of them have none.</summary>
    public static int Of(GameRules rules, UnitDef unit, int level = 1)
    {
        long damagePerSecond = DamageInBattle(rules, unit, level) / rules.Pricing.Seconds;
        long effectiveHealth = Combat.EffectiveHealth(Combat.AtLevel(rules, unit, unit.Health, level), unit.Armour) * (100 + unit.Defence) / 100
            * FixedMath.Whole / Combat.Landing(rules, unit);
        long squads = rules.Pricing.Squads;
        long headcount = unit.Figures * ((squads * unit.Figures) + 1);
        return (int)FixedMath.Sqrt(checked(damagePerSecond * effectiveHealth * headcount / (squads + 1)));
    }

    /// <summary>
    /// What one figure deals in the typical battle: a charge, shots at enemies who are still on their way,
    /// and then whatever hurts more, shooting or blows.
    /// </summary>
    private static long DamageInBattle(GameRules rules, UnitDef unit, int level)
    {
        long time = rules.Pricing.Seconds * 1000L;
        long blow = FixedMath.ApplyBasisPoints(Combat.AtLevel(rules, unit, unit.Melee.Attack, level), unit.Melee.Accuracy);
        blow = blow * WhomASwingHits(rules, unit) / FixedMath.Whole;
        long damage = ((long)Combat.AtLevel(rules, unit, unit.Charge?.Impact ?? 0, level) * rules.Pricing.Collisions)
            + FixedMath.ApplyBasisPoints(Combat.AtLevel(rules, unit, unit.Crash?.Impact ?? 0, level), rules.Pricing.Crashes);
        if (unit.Ranged is { } ranged)
        {
            long shot = FixedMath.ApplyBasisPoints(Combat.AtLevel(rules, unit, ranged.Attack, level), ranged.Accuracy);
            long supply = (long)ranged.Shots * ranged.IntervalMs;
            long early = Math.Min(supply, Math.Max(0, ranged.Range - unit.Melee.Reach) * 1000L / rules.Pricing.ClosingSpeed);
            bool prefersShots = shot * unit.Melee.IntervalMs > blow * ranged.IntervalMs;
            long late = prefersShots ? Math.Min(supply - early, time) : 0;
            damage += shot * (early + late) / ranged.IntervalMs;
            time -= late;
        }

        return damage + (blow * time / unit.Melee.IntervalMs);
    }

    /// <summary>How many whole blows one swing does in the typical battle, in basis points. It is one for everybody who hits only their victim.</summary>
    public static int WhomASwingHits(GameRules rules, UnitDef unit) => unit.Melee.Sweep is not { } sweep ? FixedMath.Whole
        : FixedMath.Whole + ((sweep.Targets - 1) * FixedMath.ApplyBasisPoints(sweep.Share, rules.Pricing.Swept));
}
