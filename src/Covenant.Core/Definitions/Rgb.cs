using System.Globalization;

namespace Covenant.Core.Definitions;

/// <summary>
/// A colour in whole numbers, for what has to be mixed or compared, each part from 0 to 255. Also what has to be added to one colour to
/// get another one, and then a part can be negative.
/// </summary>
public readonly record struct Rgb(int Red, int Green, int Blue)
{
    /// <summary>How bright it looks, from 0 to 255. Eyes see green best and blue least.</summary>
    public int Brightness => ((299 * Red) + (587 * Green) + (114 * Blue)) / 1000;

    public static Rgb operator +(Rgb one, Rgb other) => new(one.Red + other.Red, one.Green + other.Green, one.Blue + other.Blue);

    public static Rgb operator -(Rgb one, Rgb other) => new(one.Red - other.Red, one.Green - other.Green, one.Blue - other.Blue);

    /// <param name="color">As RRGGBB, like in all files.</param>
    public static Rgb Parse(string color)
    {
        int whole = int.Parse(color, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return new Rgb(whole >> 16 & 255, whole >> 8 & 255, whole & 255);
    }

    public int SquaredDistanceTo(Rgb other)
    {
        Rgb between = this - other;
        return (between.Red * between.Red) + (between.Green * between.Green) + (between.Blue * between.Blue);
    }
}
