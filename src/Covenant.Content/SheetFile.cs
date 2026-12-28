using System.Buffers.Binary;
using System.Numerics;
using Covenant.Core.Definitions;

namespace Covenant.Content;

/// <summary>
/// What a sheet has to be like so that the game can show it. The beginning of a file and its length say that. The checks of a pack ask
/// for it, and so does the game when it shows a sheet, because at its start it only looks how long the pressed ones are.
/// </summary>
public static class SheetFile
{
    /// <summary>Not every graphics card can hold larger ones.</summary>
    internal const int Largest = 8192;

    /// <summary>Where the blocks of a .dds file begin. Nobody has to read more of any sheet.</summary>
    internal const int Header = 148;

    /// <summary>Four by four pixels of a .dds file are one block of 16 bytes.</summary>
    private const int Block = 4;

    /// <summary>The number of the only format that a .dds file may have, which is known as BC7.</summary>
    private const int Bc7 = 98;

    /// <summary>The signature of a .png file, and that its first part has the measures.</summary>
    private static ReadOnlySpan<byte> PngStart => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R'];

    /// <summary>Whether a sheet goes to the graphics card as it is.</summary>
    public static bool IsPressed(string file) => file.EndsWith(".dds", StringComparison.Ordinal);

    /// <summary>What is wrong with a sheet, to be said after its name. Null if it is as its record says.</summary>
    /// <param name="start">How the file begins. As much as there is, if it is shorter than the <see cref="Header"/>.</param>
    /// <param name="length">Of the whole file, in bytes.</param>
    public static string? ProblemOf(SpriteSheet sheet, ReadOnlySpan<byte> start, long length)
    {
        bool isPressed = IsPressed(sheet.File);
        (long width, long height) = SizeOf(sheet);
        return (isPressed ? SizeOfDds(start, length) : SizeOfPng(start)) is not { } size ? $"is not a {(isPressed ? ".dds file as the game makes them" : ".png file")}."
            : size == (width, height) && Math.Max(width, height) <= Largest ? null
            : $"is {size.Width} x {size.Height} pixels. Its frames need {width} x {height}, and no more than {Largest} each way.";
    }

    /// <summary>
    /// Whether a pressed sheet is as long as it has to be. That only takes a look into its folder, and it finds every one that is not
    /// complete, and nearly all with other measures. Only opening the file shows another format, or as many blocks in another shape.
    /// </summary>
    internal static bool HasRightLength(SpriteSheet sheet, long length)
    {
        (long width, long height) = SizeOf(sheet);
        return IsPressed(sheet.File) && Math.Max(width, height) <= Largest && length == LengthOf(width, height, CopiesOf(width, height));
    }

    /// <summary>What the frames of a sheet need, in pixels. A pressed one has only whole blocks.</summary>
    private static (long Width, long Height) SizeOf(SpriteSheet sheet)
    {
        (long width, long height) = ((long)sheet.Width * sheet.Columns, (long)sheet.Height * sheet.Rows);
        return IsPressed(sheet.File) ? ((width + Block - 1) / Block * Block, (height + Block - 1) / Block * Block) : (width, height);
    }

    internal static (long Width, long Height)? SizeOfPng(ReadOnlySpan<byte> start) => start.Length >= 24 && start.StartsWith(PngStart)
        ? (BinaryPrimitives.ReadUInt32BigEndian(start[16..]), BinaryPrimitives.ReadUInt32BigEndian(start[20..]))
        : null;

    /// <summary>These files go to the graphics card as they are, so they have to be complete, with all smaller copies.</summary>
    private static (long Width, long Height)? SizeOfDds(ReadOnlySpan<byte> start, long length)
    {
        if (start.Length < Header || !start.StartsWith("DDS "u8) || !start[84..].StartsWith("DX10"u8) || Number(start, 128) != Bc7)
        {
            return null;
        }

        (long height, long width, long copies) = (Number(start, 12), Number(start, 16), Number(start, 28));
        return Math.Max(width, height) is >= 1 and <= Largest && Math.Min(width, height) >= 1 && copies == CopiesOf(width, height) && length == LengthOf(width, height, copies)
            ? (width, height) : null;

        static uint Number(ReadOnlySpan<byte> start, int at) => BinaryPrimitives.ReadUInt32LittleEndian(start[at..]);
    }

    /// <summary>How many copies there are with the first one, each half as wide and high as the one before, down to a single pixel.</summary>
    private static int CopiesOf(long width, long height) => 1 + BitOperations.Log2((uint)Math.Max(width, height));

    private static long LengthOf(long width, long height, long copies)
    {
        long length = Header;
        for (int copy = 0; copy < copies; copy++)
        {
            length += Blocks(width >> copy) * Blocks(height >> copy) * Block * Block;
        }

        return length;

        static long Blocks(long pixels) => Math.Max(1, (pixels + Block - 1) / Block);
    }
}
