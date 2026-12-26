using Covenant.Core.Battles;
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
        (long charge, long shots, long blows, long breaths) = DamageInBattle(rules, unit, level);
        long damagePerSecond = (charge + shots + blows + breaths) / rules.Pricing.Seconds;
        long effectiveHealth = Combat.EffectiveHealth(Combat.AtLevel(rules, unit, unit.Health, level), unit.Armour) * (100 + unit.Defence) / 100
            * FixedMath.Whole / Combat.Landing(rules, unit);
        long squads = rules.Pricing.Squads;
        long headcount = unit.Figures * ((squads * unit.Figures) + 1);
        return (int)FixedMath.Sqrt(checked(damagePerSecond * effectiveHealth * headcount / (squads + 1)));
    }

    /// <summary>
    /// What one figure deals in the typical battle: a charge, shots at enemies who are still on their way, as many whole breaths as
    /// there is time for, and for the rest of it whatever hurts more, shooting or blows.
    /// </summary>
    /// <param name="shootsFirst">Whether nobody strikes before the last shot, whatever hurts more. That is what squads do in a battle.</param>
    internal static (long Charge, long Shots, long Blows, long Breaths) DamageInBattle(GameRules rules, UnitDef unit, int level, bool shootsFirst = false)
    {
        long time = rules.Pricing.Seconds * 1000L;
        (long breaths, long breathing) = BreathsIn(rules, unit, level, time);
        time -= breathing;
        long blow = Average(unit.Melee.Attack, unit.Melee.Accuracy);
        blow = blow * WhomASwingHits(rules, unit) / FixedMath.Whole;
        long charge = ((long)Combat.AtLevel(rules, unit, unit.Charge?.Impact ?? 0, level) * rules.Pricing.Collisions)
            + FixedMath.ApplyBasisPoints(Combat.AtLevel(rules, unit, unit.Crash?.Impact ?? 0, level), rules.Pricing.Crashes);
        long shots = 0;
        if (unit.Ranged is { } ranged)
        {
            long shot = (long)Average(ranged.Attack, ranged.Accuracy) * WhomABurstHits(rules, unit) / FixedMath.Whole;
            long supply = (long)ranged.Shots * ranged.IntervalMs;
            long early = TimeToShoot(rules, unit);
            bool prefersShots = shootsFirst || shot * unit.Melee.IntervalMs > blow * ranged.IntervalMs;
            long late = prefersShots ? Math.Min(supply - early, time) : 0;
            shots = shot * (early + late) / ranged.IntervalMs;
            time -= late;
        }

        return (charge, shots, blow * time / unit.Melee.IntervalMs, breaths);

        // Everybody lands a critical hit now and then, so only a better or worse chance than the usual one changes what somebody
        // is worth. What a race carries in it of its faith goes into every blow and every shot, and here nobody resists it.
        int Average(int attack, int accuracy) => FixedMath.MulDiv(
            FixedMath.ApplyBasisPoints(FixedMath.ApplyBasisPoints(Combat.AtLevel(rules, unit, attack, level), FixedMath.Whole + (2 * (unit.Gift?.Attack ?? 0))), accuracy),
            Combat.AverageRoll(rules, Combat.CriticalChanceOf(rules, unit)), Combat.AverageRoll(rules, rules.CriticalChance));
    }

    /// <summary>What the breaths of one figure do in the typical battle, the first of which comes at once, and how long it does nothing else.</summary>
    private static (long Damage, long Time) BreathsIn(GameRules rules, UnitDef unit, int level, long time)
    {
        if (unit.Breath is not { } breath)
        {
            return (0, 0);
        }

        long one = breath.WindUpMs + breath.LastsMs;
        long count = time < one ? 0 : 1 + ((time - one) / (one + breath.PauseMs));
        long met = (long)rules.Pricing.Burnt * breath.Range * breath.Width / (BattlePoint.Tile * BattlePoint.Tile);
        return (count * Combat.AtLevel(rules, unit, breath.Damage, level) * met / FixedMath.Whole, count * one);
    }

    /// <summary>For how long somebody shoots at enemies who are still on their way, in milliseconds. 0 for whoever does not shoot.</summary>
    internal static long TimeToShoot(GameRules rules, UnitDef unit) => unit.Ranged is not { } ranged ? 0
        : Math.Min((long)ranged.Shots * ranged.IntervalMs, Math.Max(0, ranged.Range - unit.Melee.Reach) * 1000L / rules.Pricing.ClosingSpeed);

    /// <summary>How many whole blows one swing does in the typical battle, in basis points. It is one for everybody who hits only their victim.</summary>
    public static int WhomASwingHits(GameRules rules, UnitDef unit) => unit.Melee.Sweep is not { } sweep ? FixedMath.Whole
        : FixedMath.Whole + ((sweep.Targets - 1) * FixedMath.ApplyBasisPoints(FixedMath.ApplyBasisPoints(sweep.Share, rules.Pricing.Swept), ShareOfSwings(unit.Melee)));

    /// <summary>How much of the damage of somebody's blows is that of blows which sweep, in basis points. It is all of it for whoever has only one.</summary>
    internal static int ShareOfSwings(MeleeDef melee) => melee.Blows is not { Count: > 0 } blows ? FixedMath.Whole
        : FixedMath.MulDiv(blows.Where(blow => blow.Sweeps).Sum(blow => (long)blow.Attack), FixedMath.Whole, Math.Max(1, blows.Sum(blow => (long)blow.Attack)));

    /// <summary>
    /// How many whole hits one shot does in the typical battle, in basis points. It is one for everybody whose shots do not burst. A
    /// circle that is twice as wide reaches twice as many and not four times, because troops stand in ranks.
    /// </summary>
    public static int WhomABurstHits(GameRules rules, UnitDef unit) => unit.Ranged?.Burst is not { } burst ? FixedMath.Whole
        : FixedMath.Whole + FixedMath.MulDiv(burst.Share, (long)rules.Pricing.Burst * burst.Radius, FixedMath.Whole * 1000L);
}
