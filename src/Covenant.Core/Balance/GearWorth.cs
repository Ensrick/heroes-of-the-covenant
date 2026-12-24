using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Balance;

/// <summary>
/// What better weapons, armour, bows and arrows are worth to somebody. Each of them only helps with a part of what a squad does, so
/// this asks how much of its damage comes from charges, shots and blows. See docs/design/equipment.md.
/// </summary>
public static class GearWorth
{
    /// <summary>
    /// Whoever has shots for a whole battle does at least this share of their damage with them, and nobody does more than
    /// <see cref="MostShots"/>, in basis points. The price of a unit takes the better of both for the whole time, but in a battle
    /// some enemy always comes close, and some friend always keeps others away.
    /// </summary>
    private const int LeastShots = 5000;
    private const int MostShots = 7500;

    /// <summary>
    /// The share of its worth that a squad gains when it fights with a change, in basis points. The worth is the root of damage and
    /// toughness together, as in <see cref="PointValue"/>. Nobody hits more often than always, and more armour than
    /// <see cref="Combat.MostArmour"/> helps nobody.
    /// </summary>
    public static int GainFrom(GameRules rules, UnitDef unit, SquadChange change)
    {
        long time = rules.Pricing.Seconds * 1000L;
        bool lasts = unit.Ranged is { } quiver && (long)quiver.Shots * quiver.IntervalMs >= time;
        (long charges, long shots, long blows) = SharesOf(rules, unit, lasts);
        long shooting = change.Attack + change.Shots;
        if (unit.Ranged is { } ranged)
        {
            long early = PointValue.TimeToShoot(rules, unit);
            int accuracy = Math.Max(1, ranged.Accuracy);
            shooting += (long)Math.Min(change.Aim, FixedMath.Whole - accuracy) * FixedMath.Whole / accuracy;

            // Whoever shoots farther begins sooner. That counts less for somebody who goes on shooting until the end. More shots
            // only count for those who would run out of them.
            shooting += early == 0 ? 0 : change.Range * early / (early + (lasts ? time : 0));
            shooting += lasts ? 0 : change.Supply;
        }

        long damage = (((charges * change.Attack) + (shots * shooting) + (blows * (change.Attack + change.Blows))) / FixedMath.Whole) - change.Interval;
        long armour = (long)Math.Min(change.Armour, Math.Max(0, Combat.MostArmour - unit.Armour)) * FixedMath.Whole / (100 + unit.Armour);
        return (int)(FixedMath.Sqrt(Math.Max(0, FixedMath.Whole + damage) * Math.Max(0, FixedMath.Whole + armour)) - FixedMath.Whole);
    }

    /// <summary>How much of its damage a squad does with charges, shots and blows, in basis points of all of it.</summary>
    /// <param name="lasts">Whether it has shots for a whole battle.</param>
    private static (long Charges, long Shots, long Blows) SharesOf(GameRules rules, UnitDef unit, bool lasts)
    {
        (long charge, long shots, long blows) = PointValue.DamageInBattle(rules, unit, level: 1);
        long all = Math.Max(1, charge + shots + blows);
        long charges = charge * FixedMath.Whole / all;
        long shooting = unit.Ranged is null ? 0 : Math.Min(FixedMath.Whole - charges, Math.Clamp(shots * FixedMath.Whole / all, lasts ? LeastShots : 0, MostShots));
        return (charges, shooting, FixedMath.Whole - shooting - charges);
    }
}
