namespace Covenant.Core.Numerics;

/// <summary>Angles without floating point, so that every machine finds the same ones.</summary>
public static class Angles
{
    /// <summary>
    /// Cosine of an angle in degrees from 0 to 180, in basis points. It is a formula of whole numbers from the seventh century, and
    /// never wrong by more than 17 of them.
    /// </summary>
    public static int Cosine(int degrees)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(degrees);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(degrees, 180);
        if (degrees > 90)
        {
            return -Cosine(180 - degrees);
        }

        int squared = degrees * degrees;
        return FixedMath.MulDiv(FixedMath.Whole, (4 * 90 * 90) - (4 * squared), (4 * 90 * 90) + squared);
    }

    /// <summary>
    /// Whether a point lies within an angle to both sides of a direction, seen from the origin. All of them have to be closer than
    /// a million.
    /// </summary>
    /// <param name="cosine">That of the angle, see <see cref="Cosine"/>.</param>
    public static bool IsWithin((long X, long Y) direction, (long X, long Y) point, int cosine)
    {
        long along = (direction.X * point.X) + (direction.Y * point.Y);
        long lengths = FixedMath.Sqrt((direction.X * direction.X) + (direction.Y * direction.Y)) * FixedMath.Sqrt((point.X * point.X) + (point.Y * point.Y));
        return cosine <= -FixedMath.Whole || along * FixedMath.Whole >= cosine * lengths;
    }
}
