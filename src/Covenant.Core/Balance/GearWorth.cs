using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Balance;

/// <summary>
/// What better and enchanted weapons, armour, bows and arrows are worth to somebody. Each of them only helps with a part of what a squad does, so
/// this asks how much of its damage comes from charges, shots and blows. See docs/design/equipment.md.
/// </summary>
public static class GearWorth
{
    /// <summary>
    /// Whoever has shots for a whole battle does nearly all of their damage with them, in basis points. The rest are blows at
    /// enemies who have come close. A charge does not count, because they hardly ever ride one.
    /// </summary>
    private const int MostShots = 9500;

    /// <summary>
    /// Whoever charges or throws first gets only half as much out of a better weapon as their blows would say, in basis points. They
    /// strike for less of the time than somebody who does nothing else.
    /// </summary>
    private const int BlowsOfOthers = 5000;

    /// <summary>
    /// More range is worth half as much as more damage of the same share, in basis points: whoever shoots farther begins sooner, and
    /// reaches more enemies from where they stand.
    /// </summary>
    private const int WorthOfRange = 5000;

    /// <summary>
    /// So much of what hurts a squad are spells and other elements, in basis points. Resistance helps against nothing else, so it is worth
    /// little. The balance report finds it out with a champion on both sides who casts.
    /// </summary>
    private const int HarmOfElements = 500;

    /// <summary>Every faith has two elements, or one of them twice, and a step of enchantment adds as much of each.</summary>
    private const int ElementsOfAFaith = 2;

    /// <summary>
    /// The share of its worth that a squad gains when it fights with a change, in basis points. The worth is the root of damage and
    /// toughness together, as in <see cref="PointValue"/>. Nobody hits more often than always, and more armour than
    /// <see cref="Combat.MostArmour"/> helps nobody.
    /// </summary>
    /// <param name="magic">What the elements in its things add, or null for nothing.</param>
    public static int GainFrom(GameRules rules, UnitDef unit, SquadChange change, MagicChange? magic = null)
    {
        bool lasts = unit.Ranged is { } quiver && (long)quiver.Shots * quiver.IntervalMs >= rules.Pricing.Seconds * 1000L;
        (long shots, long blows) = SharesOf(rules, unit, lasts);
        long shooting = change.Shots + (ElementsOfAFaith * (magic?.Shots ?? 0));
        long striking = change.Blows + (ElementsOfAFaith * (magic?.Blows ?? 0));
        if (unit.Ranged is { } ranged)
        {
            // More shots only count for those who would run out of them.
            int accuracy = Math.Max(1, ranged.Accuracy);
            shooting += ((long)Math.Min(change.Aim, FixedMath.Whole - accuracy) * FixedMath.Whole / accuracy)
                + FixedMath.ApplyBasisPoints(change.Range, WorthOfRange) + (lasts ? 0 : change.Supply);
        }

        long damage = change.Attack + (((shots * shooting) + (blows * striking)) / FixedMath.Whole) - change.Interval;
        long armour = (long)Math.Min(change.Armour, Math.Max(0, Combat.MostArmour - unit.Armour)) * FixedMath.Whole / (100 + unit.Armour);
        long spared = FixedMath.ApplyBasisPoints(magic?.Resistance ?? 0, HarmOfElements);
        return (int)(FixedMath.Sqrt(Math.Max(0, FixedMath.Whole + damage) * Math.Max(0, FixedMath.Whole + armour + spared)) - FixedMath.Whole);
    }

    /// <summary>How much of a squad's damage better shots and better blows make more of, in basis points of all of it.</summary>
    /// <param name="lasts">Whether it has shots for a whole battle.</param>
    private static (long Shots, long Blows) SharesOf(GameRules rules, UnitDef unit, bool lasts)
    {
        (long charge, long shots, long blows, long breaths) = PointValue.DamageInBattle(rules, unit, level: 1, shootsFirst: true);
        long all = Math.Max(1, charge + shots + blows + breaths);
        long shooting = lasts ? MostShots : Math.Min(MostShots, shots * FixedMath.Whole / all);
        long striking = lasts ? FixedMath.Whole - MostShots : blows * FixedMath.Whole / all;
        return (shooting, unit.Ranged is null && unit.Charge is null ? striking : striking * BlowsOfOthers / FixedMath.Whole);
    }
}
