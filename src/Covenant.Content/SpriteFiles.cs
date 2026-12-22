using System.Buffers.Binary;
using System.Text.Json;
using Covenant.Core.Definitions;

namespace Covenant.Content;

/// <summary>Reads which units have pictures, and checks them, so that the game never meets a sheet that it cannot show.</summary>
internal static class SpriteFiles
{
    /// <summary>One for every eighth of a turn.</summary>
    private const int Views = 8;

    /// <summary>Not every graphics card can hold larger ones.</summary>
    private const int LargestSheet = 8192;

    /// <summary>With these four, the game can stand in for everything else.</summary>
    private static readonly SpriteAction[] Needed = [SpriteAction.Idle, SpriteAction.Walk, SpriteAction.Attack, SpriteAction.Die];

    /// <summary>The signature of a .png file, and that its first part has the measures.</summary>
    private static ReadOnlySpan<byte> PngStart => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R'];

    /// <summary>A pack replaces the pictures that packs before it have for the same unit.</summary>
    public static void Collect(string pack, Dictionary<string, SpriteDef> into, List<string> problems)
    {
        string list = Path.Combine(pack, "sprites.json");
        HashSet<string> seen = [];
        foreach (SpriteDef sprites in File.Exists(list) ? ContentLoader.Read<List<SpriteDef>>(list, problems) ?? [] : [])
        {
            string name = $"sprites.json: {sprites.Unit}";
            if (!seen.Add(sprites.Unit))
            {
                problems.Add($"{name} appears twice in this pack.");
            }

            problems.AddRange(
            [
                .. ContentChecks.InRange(name, "framesPerSecond", sprites.FramesPerSecond, 1, 120),
                .. ContentChecks.InRange(name, "scale", sprites.Scale, 1, 8),
                .. Needed.Where(needed => !sprites.Motions.Any(motion => motion.Action == needed)).Select(needed => $"{name} needs '{NameOf(needed)}'."),
                .. sprites.Motions.GroupBy(motion => motion.Action).Where(same => same.Key != SpriteAction.Attack && same.Count() > 1)
                    .Select(same => $"{name} has '{NameOf(same.Key)}' twice. Only 'attack' can have several."),
            ]);
            into[sprites.Unit] = sprites with { Motions = [.. sprites.Motions.Select(motion => Check(name, motion, pack, problems))] };
        }
    }

    /// <summary>The motion with whole paths.</summary>
    private static SpriteMotion Check(string unit, SpriteMotion motion, string pack, List<string> problems)
    {
        string name = $"{unit}: {NameOf(motion.Action)}";
        bool isOnTheWay = motion.Action is SpriteAction.Walk or SpriteAction.Run;
        problems.AddRange(
        [
            .. ContentChecks.InRange(name, "frames", motion.Frames, 1, 1000),
            .. ContentChecks.InRange(name, "contact", motion.Contact, 0, Math.Max(1, motion.Frames) - 1),
            .. ContentChecks.InRange(name, "stride", motion.Stride, isOnTheWay ? 1 : 0, isOnTheWay ? 100_000 : 0),
            .. motion.Views.Count == Views ? (string[])[] : [$"{name} needs {Views} views, not {motion.Views.Count}."],
        ]);
        return motion with { Views = [.. motion.Views.Select(sheet => Check(name, sheet, motion.Frames, pack, problems))] };
    }

    private static SpriteSheet Check(string motion, SpriteSheet sheet, int frames, string pack, List<string> problems)
    {
        string name = $"{motion}: '{sheet.File}'";
        string[] wrong =
        [
            .. ContentChecks.InRange(name, "width", sheet.Width, 1, LargestSheet),
            .. ContentChecks.InRange(name, "height", sheet.Height, 1, LargestSheet),
            .. ContentChecks.InRange(name, "columns", sheet.Columns, 1, LargestSheet),
            .. ContentChecks.InRange(name, "x", sheet.X, -LargestSheet, LargestSheet),
            .. ContentChecks.InRange(name, "y", sheet.Y, -LargestSheet, LargestSheet),
        ];
        problems.AddRange(wrong);
        if (ContentLoader.FileIn(pack, sheet.File, ".png") is not { } file)
        {
            problems.Add($"{name} is not a .png file in this pack.");
            return sheet;
        }

        if (wrong.Length == 0 && frames is > 0 and <= 1000)
        {
            (long width, long height) = ((long)sheet.Width * sheet.Columns, (long)sheet.Height * ((frames + sheet.Columns - 1) / sheet.Columns));
            if (SizeOf(file) is not { } size)
            {
                problems.Add($"{name} is not a .png file.");
            }
            else if (size != (width, height) || Math.Max(width, height) > LargestSheet)
            {
                problems.Add($"{name} is {size.Width} x {size.Height} pixels. Its frames need {width} x {height}, and no more than {LargestSheet} each way.");
            }
        }

        return sheet with { File = file };
    }

    private static (long Width, long Height)? SizeOf(string file)
    {
        Span<byte> start = stackalloc byte[24];
        try
        {
            using FileStream stream = File.OpenRead(file);
            return stream.ReadAtLeast(start, start.Length, throwOnEndOfStream: false) == start.Length && start.StartsWith(PngStart)
                ? (BinaryPrimitives.ReadUInt32BigEndian(start[16..]), BinaryPrimitives.ReadUInt32BigEndian(start[20..]))
                : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string NameOf(SpriteAction action) => JsonNamingPolicy.CamelCase.ConvertName(action.ToString());
}
