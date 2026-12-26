using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Balance;

/// <summary>Turns goods into gold. What is left over is sold, and what is missing is bought.</summary>
public static class Trade
{
    /// <summary>Gold for every good on its own. They never make up for each other.</summary>
    public static int GoldFor(TradeRules rules, Goods balance) =>
        GoldFor(rules, balance.Drink) + GoldFor(rules, balance.Armaments) + GoldFor(rules, balance.Crystal) + GoldForFood(rules, balance.Food);

    /// <summary>Food trades like another good of which there is less. At half the price, two units of it are worth one unit of that.</summary>
    public static int GoldForFood(TradeRules rules, int balance) => GoldFor(rules, balance, rules.FoodPrice);

    /// <summary>Gold that a balance brings, or costs when it is less than nothing. Fractions are rounded down.</summary>
    public static int GoldFor(TradeRules rules, int balance) => GoldFor(rules, balance, FixedMath.Whole);

    /// <summary>
    /// What every good is worth on its own, exactly: in basis points of a gold piece, and less than nothing where goods are
    /// missing. It tells what a few more of them bring, where whole gold pieces would hide it.
    /// </summary>
    public static long WorthOf(TradeRules rules, Goods balance) =>
        WorthOf(rules, balance.Drink, FixedMath.Whole) + WorthOf(rules, balance.Armaments, FixedMath.Whole) + WorthOf(rules, balance.Crystal, FixedMath.Whole)
            + WorthOf(rules, balance.Food, rules.FoodPrice);

    /// <summary>
    /// What raw goods bring, exactly: a share of what would be paid for the goods made of them, on top of what is left over of those.
    /// They never end a shortage, because nobody can use them as they are.
    /// </summary>
    /// <param name="raw">The goods that could be made of them.</param>
    public static long RawWorthOf(TradeRules rules, Goods balance, Goods raw) =>
        RawWorthOf(rules, balance.Drink, raw.Drink, FixedMath.Whole) + RawWorthOf(rules, balance.Armaments, raw.Armaments, FixedMath.Whole)
            + RawWorthOf(rules, balance.Crystal, raw.Crystal, FixedMath.Whole) + RawWorthOf(rules, balance.Food, raw.Food, rules.FoodPrice);

    /// <summary>
    /// How much more goods are worth, exactly, when a share of others comes on top. That may be a part of a unit: seven of ten
    /// who make one more each bring seven units, so each of them brings most of one.
    /// </summary>
    /// <param name="raw">Raw goods that are sold after them, and bring less the more is left over.</param>
    /// <param name="share">Which part of the others comes on top, in basis points.</param>
    public static long GainOf(TradeRules rules, Goods balance, Goods raw, Goods more, int share) =>
        GainOf(rules, balance.Drink, raw.Drink, more.Drink, share, FixedMath.Whole) + GainOf(rules, balance.Armaments, raw.Armaments, more.Armaments, share, FixedMath.Whole)
            + GainOf(rules, balance.Crystal, raw.Crystal, more.Crystal, share, FixedMath.Whole) + GainOf(rules, balance.Food, raw.Food, more.Food, share, rules.FoodPrice);

    private static long RawWorthOf(TradeRules rules, int balance, int raw, int price) => raw == 0 ? 0 : RawWorthOf(rules, balance, WorthOf(rules, balance, price), raw, price);

    /// <param name="worth">What the balance is worth. Whoever asks for the raw goods has it already, and a computer player asks very often.</param>
    private static long RawWorthOf(TradeRules rules, int balance, long worth, int raw, int price) =>
        raw == 0 ? 0 : (WorthOf(rules, Math.Max(0, balance) + raw, price) - Math.Max(0, worth)) * rules.RawPrice / FixedMath.Whole;

    private static long GainOf(TradeRules rules, int balance, int raw, int more, int share, int price)
    {
        if (more == 0)
        {
            return 0;
        }

        (long units, long rest) = Math.DivRem((long)more * share, FixedMath.Whole);
        int reached = balance + (int)units;
        long worth = WorthWithRaw(reached);
        long part = rest == 0 ? 0 : (WorthWithRaw(reached + 1) - worth) * rest / FixedMath.Whole;
        return worth + part - WorthWithRaw(balance);

        long WorthWithRaw(int balance)
        {
            long worth = WorthOf(rules, balance, price);
            return worth + RawWorthOf(rules, balance, worth, raw, price);
        }
    }

    /// <param name="share">Part of the usual price, in basis points. The price changes after as many more units.</param>
    private static int GoldFor(TradeRules rules, int balance, int share)
    {
        long worth = Math.Abs(WorthOf(rules, balance, share));
        return (int)(balance > 0 ? worth / FixedMath.Whole : -((worth + FixedMath.Whole - 1) / FixedMath.Whole));
    }

    private static long WorthOf(TradeRules rules, int balance, int share)
    {
        (int usual, int change) = balance > 0 ? (rules.SurplusStep, -rules.Discount) : (rules.ShortageStep, rules.Surcharge);
        int step = FixedMath.MulDiv(usual, FixedMath.Whole, share);
        long worth = 0;
        int price = FixedMath.Whole;
        for (int left = Math.Abs(balance); left > 0 && price > 0; left -= step)
        {
            worth += (long)Math.Min(left, step) * price;
            price += change;
        }

        worth = worth * share / FixedMath.Whole;
        return balance > 0 ? worth : -worth;
    }
}
