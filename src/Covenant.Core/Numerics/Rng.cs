namespace Covenant.Core.Numerics;

/// <summary>
/// PCG32 (XSH RR 64/32). We own the algorithm because .NET does not promise that
/// <c>System.Random</c> keeps the same sequence between versions.
/// </summary>
public sealed class Rng
{
    private const ulong Multiplier = 6364136223846793005UL;

    public Rng(ulong seed, ulong stream = 0)
    {
        Increment = (stream << 1) | 1UL;
        State = 0;
        NextUInt();
        State += seed;
        NextUInt();
    }

    private Rng(RngState saved)
    {
        State = saved.State;
        Increment = saved.Increment;
    }

    private ulong State { get; set; }

    private ulong Increment { get; }

    public static Rng Restore(RngState saved) => new(saved);

    public RngState Save() => new(State, Increment);

    public uint NextUInt()
    {
        ulong old = State;
        State = unchecked((old * Multiplier) + Increment);
        uint shifted = (uint)(((old >> 18) ^ old) >> 27);
        int rotation = (int)(old >> 59);
        return uint.RotateRight(shifted, rotation);
    }

    /// <summary>Uniform integer from 0 up to, not including, <paramref name="bound"/>.</summary>
    public int Next(int bound)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bound);
        uint range = (uint)bound;
        uint threshold = unchecked(0u - range) % range;
        while (true)
        {
            uint value = NextUInt();
            if (value >= threshold)
            {
                return (int)(value % range);
            }
        }
    }

    /// <summary>Uniform integer from <paramref name="minimum"/> to <paramref name="maximum"/>, both included.</summary>
    public int Between(int minimum, int maximum) => minimum + Next(checked(maximum - minimum + 1));

    /// <summary>True with the given chance in basis points.</summary>
    public bool Chance(int basisPoints) => Next(FixedMath.Whole) < basisPoints;

    /// <summary>
    /// An independent generator for one purpose, such as "battle" number 7. Adding a draw to one
    /// purpose then cannot change the results of another.
    /// </summary>
    public static Rng ForPurpose(ulong seed, string purpose, int number = 0)
    {
        StateHash hash = new();
        hash.Add(purpose);
        hash.Add(number);
        return new Rng(seed, hash.Value);
    }
}

public readonly record struct RngState(ulong State, ulong Increment);
