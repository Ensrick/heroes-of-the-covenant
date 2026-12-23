using Covenant.Core.Numerics;
using FsCheck.Xunit;

namespace Covenant.Core.Tests;

public class NumericsTests
{
    [Theory]
    [InlineData(5, 1, 2, 3)]
    [InlineData(-5, 1, 2, -3)]
    [InlineData(7, 3, 10, 2)]
    public void Division_rounds_half_away_from_zero(int value, int multiplier, int divisor, int expected) =>
        Assert.Equal(expected, FixedMath.MulDiv(value, multiplier, divisor));

    [Property]
    public bool Square_root_is_the_floor(uint value)
    {
        long root = FixedMath.Sqrt(value);
        return root * root <= value && (root + 1) * (root + 1) > value;
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(7, 1)]
    [InlineData(8, 2)]
    [InlineData(999, 9)]
    [InlineData(1000, 10)]
    [InlineData(int.MaxValue, 1290)]
    public void Cube_root_is_the_floor(int value, int root) => Assert.Equal(root, FixedMath.CubeRoot(value));

    /// <summary>First outputs of the reference implementation's demo, seed 42 and stream 54 (pcg-random.org).</summary>
    [Fact]
    public void Rng_matches_the_published_pcg32_vectors()
    {
        Rng rng = new(42, 54);
        uint[] expected = [0xa15c02b7, 0x7b47f409, 0xba1d3330, 0x83d2f293, 0xbfa4784b, 0xcbed606e];
        Assert.Equal(expected, Enumerable.Range(0, 6).Select(_ => rng.NextUInt()));
    }

    [Property]
    public bool A_restored_rng_continues_the_same_sequence(ulong seed, byte skipped)
    {
        Rng original = new(seed);
        for (int draw = 0; draw < skipped; draw++)
        {
            original.NextUInt();
        }

        Rng restored = Rng.Restore(original.Save());
        return Enumerable.Range(0, 20).All(_ => original.NextUInt() == restored.NextUInt());
    }

    [Fact]
    public void Purposes_have_independent_sequences()
    {
        uint battle = Rng.ForPurpose(1, "battle").NextUInt();
        Assert.NotEqual(battle, Rng.ForPurpose(1, "arena").NextUInt());
        Assert.NotEqual(battle, Rng.ForPurpose(1, "battle", 1).NextUInt());
        Assert.Equal(battle, Rng.ForPurpose(1, "battle").NextUInt());
    }
}
