namespace Covenant.Core.Numerics;

/// <summary>
/// Integer arithmetic for the simulation. Every division here rounds half away from zero,
/// so there is exactly one rounding rule in the game.
/// </summary>
public static class FixedMath
{
    /// <summary>Basis points in a whole: 10,000 is 100%.</summary>
    public const int Whole = 10_000;

    public static int MulDiv(long value, long multiplier, long divisor)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(divisor);
        long product = checked(value * multiplier);
        long half = divisor / 2;
        return checked((int)((product >= 0 ? product + half : product - half) / divisor));
    }

    public static int ApplyBasisPoints(int value, int basisPoints) => MulDiv(value, basisPoints, Whole);

    /// <summary>Largest integer whose square is not above <paramref name="value"/>.</summary>
    public static long Sqrt(long value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        if (value < 2)
        {
            return value;
        }

        // Newton's method from above, which decreases until it reaches the floor.
        int bits = 64 - (int)long.LeadingZeroCount(value);
        long guess = 1L << ((bits / 2) + 1);
        while (true)
        {
            long next = (guess + value / guess) / 2;
            if (next >= guess)
            {
                return guess;
            }

            guess = next;
        }
    }

    /// <summary>Largest integer whose cube is not above <paramref name="value"/>. It counts up, so it is for small numbers.</summary>
    public static int CubeRoot(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        int root = 0;
        while ((root + 1L) * (root + 1) * (root + 1) <= value)
        {
            root++;
        }

        return root;
    }
}
