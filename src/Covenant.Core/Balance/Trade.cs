using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Balance;

/// <summary>Turns goods into gold. What is left over is sold, and what is missing is bought.</summary>
public static class Trade
{
    /// <summary>Gold for every good on its own. They never make up for each other.</summary>
    public static int GoldFor(TradeRules rules, Goods balance) =>
        GoldFor(rules, balance.Drink) + GoldFor(rules, balance.Armaments) + GoldFor(rules, balance.Crystal);

    /// <summary>Gold that a balance brings, or costs when it is less than nothing. Fractions are rounded down.</summary>
    public static int GoldFor(TradeRules rules, int balance)
    {
        (int step, int change) = balance > 0 ? (rules.SurplusStep, -rules.Discount) : (rules.ShortageStep, rules.Surcharge);
        long worth = 0;
        int price = FixedMath.Whole;
        for (int left = Math.Abs(balance); left > 0 && price > 0; left -= step)
        {
            worth += (long)Math.Min(left, step) * price;
            price += change;
        }

        return (int)(balance > 0 ? worth / FixedMath.Whole : -((worth + FixedMath.Whole - 1) / FixedMath.Whole));
    }
}
