using System.Buffers.Binary;
using System.Numerics;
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

    /// <summary>A mount without a rider does nothing else.</summary>
    private static readonly SpriteAction[] NeededOfMounts = [SpriteAction.Walk];

    /// <summary>Four by four pixels of a .dds file are one block of 16 bytes.</summary>
    private const int Block = 4;

    /// <summary>Where the blocks of a .dds file begin.</summary>
    private const int DdsHeader = 148;

    /// <summary>The number of the only format that a .dds file may have, which is known as BC7.</summary>
    private const int Bc7 = 98;

    /// <summary>The signature of a .png file, and that its first part has the measures.</summary>
    private static ReadOnlySpan<byte> PngStart => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R'];

    /// <summary>A pack replaces the pictures that packs before it have for the same people: the same unit, culture, way to fight, weapon and step of armour.</summary>
    public static void Collect(string pack, PackFiles files, Dictionary<SpriteKey, SpriteDef> into, List<string> problems)
    {
        string list = Path.Combine(pack, "sprites.json");
        HashSet<SpriteKey> seen = [];
        foreach (SpriteDef sprites in File.Exists(list) ? ContentLoader.Read<List<SpriteDef>>(list, problems) ?? [] : [])
        {
            SpriteKey key = SpriteKey.Of(sprites);
            string name = NameOf(key);
            if (!seen.Add(key))
            {
                problems.Add($"{name} appears twice in this pack.");
            }

            problems.AddRange(
            [
                .. ContentChecks.InRange(name, "framesPerSecond", sprites.FramesPerSecond, 1, 120),
                .. ContentChecks.InRange(name, "scale", sprites.Scale, 1, 8),
                .. (sprites.FigureOnly ? NeededOfMounts : Needed).Where(needed => !sprites.Motions.Any(motion => motion.Action == needed)).Select(needed => $"{name} needs '{NameOf(needed)}'."),
                .. sprites.Motions.GroupBy(motion => motion.Action).Where(same => same.Key != SpriteAction.Attack && same.Count() > 1)
                    .Select(same => $"{name} has '{NameOf(same.Key)}' twice. Only 'attack' can have several."),
            ]);
            into[key] = sprites with { Motions = [.. sprites.Motions.Select(motion => Check(name, motion, files, problems))] };
        }
    }

    /// <summary>Whom a record is for, as messages say it.</summary>
    public static string NameOf(SpriteKey key)
    {
        string culture = key.Culture is null ? string.Empty : $" of {key.Culture}";
        string[] kit =
        [
            .. new[] { key.Grip?.ToString(), key.Weapon?.ToString() }.OfType<string>().Select(JsonNamingPolicy.CamelCase.ConvertName),
            .. key.Armour is { } armour ? [$"armour {armour}"] : Array.Empty<string>(),
        ];
        return $"sprites.json: {key.Unit}{culture}{(kit.Length == 0 ? string.Empty : $" with {string.Join(" and ", kit)}")}";
    }

    /// <summary>The motion with whole paths.</summary>
    private static SpriteMotion Check(string unit, SpriteMotion motion, PackFiles files, List<string> problems)
    {
        string name = $"{unit}: {NameOf(motion.Action)}";
        bool isOnTheWay = motion.Action is SpriteAction.Walk or SpriteAction.Run;
        problems.AddRange(
        [
            .. ContentChecks.InRange(name, "frames", motion.Frames, 1, 1000),
            .. ContentChecks.InRange(name, "contact", motion.Contact, 0, Math.Max(1, motion.Frames) - 1),
            .. ContentChecks.InRange(name, "stride", motion.Stride, isOnTheWay ? 1 : 0, isOnTheWay ? 100_000 : 0),
            .. motion.Views.Count == Views ? (string[])[] : [$"{name} needs {Views} views, not {motion.Views.Count}."],
            .. motion.Action == SpriteAction.Shot && motion.Contact != 0 ? (string[])[$"{name}: what flies has no 'contact'. The motion of whoever throws is '{NameOf(SpriteAction.Shoot)}'."] : [],
            .. motion.Action is SpriteAction.Shoot or SpriteAction.Breathe ? motion.Views.SelectMany(sheet => CheckFrom(name, motion, sheet))
                : motion.Views.Any(sheet => sheet.From is not null) ? [$"{name}: 'from' belongs to '{NameOf(SpriteAction.Shoot)}' and '{NameOf(SpriteAction.Breathe)}'."] : [],
            .. motion.Until is not { } until ? (IEnumerable<string>)[]
                : motion.Action != SpriteAction.Breathe ? [$"{name}: 'until' belongs to '{NameOf(SpriteAction.Breathe)}'."]
                : ContentChecks.InRange(name, "until", until, Math.Max(0, motion.Contact), Math.Max(1, motion.Frames) - 1),
            .. motion.Blow is not null && motion.Action != SpriteAction.Attack ? (string[])[$"{name}: 'blow' belongs to '{NameOf(SpriteAction.Attack)}'."] : [],
        ]);
        return motion with { Views = [.. motion.Views.Select(sheet => Check(name, sheet, motion.Frames, files, problems))] };
    }

    /// <summary>Whether a view says properly where a shot leaves or where the mouth is, if it does.</summary>
    private static IEnumerable<string> CheckFrom(string name, SpriteMotion motion, SpriteSheet sheet)
    {
        name = $"{name}: '{sheet.File}'";
        int breathes = motion.LastOfBreath() - motion.Contact + 1;
        return sheet.From is not { } from ? []
            : motion.Action == SpriteAction.Shoot && from.Count != 1 ? [$"{name} has 'from' with {from.Count} points. A shot leaves from one."]
            : motion.Action == SpriteAction.Breathe && from.Count != 1 && from.Count != breathes
                ? [$"{name} has 'from' with {from.Count} points. It needs one, or {breathes}: one for every frame from 'contact' to 'until'."]
            : from.FirstOrDefault(point => point.Count != 2) is { } odd ? [$"{name}: a point of 'from' has two numbers, not {odd.Count}."]
            : from.SelectMany(point => ContentChecks.InRange(name, "from.x", point[0], -LargestSheet, LargestSheet).Concat(ContentChecks.InRange(name, "from.y", point[1], -LargestSheet, LargestSheet)));
    }

    /// <summary>
    /// Whether the units do what their pictures show: whether they have a breath, and whether every blow of those with several of them
    /// has a motion, and every motion for only one blow a unit that strikes it. Otherwise somebody would be seen to bite while the
    /// rules let them kick.
    /// </summary>
    public static IEnumerable<string> CheckUse(GameContent content) => content.Sprites
        .Where(pair => content.Units.ContainsKey(pair.Key.Unit)).OrderBy(pair => NameOf(pair.Key), StringComparer.Ordinal)
        .SelectMany(pair => CheckUse(NameOf(pair.Key), pair.Value, content.Units[pair.Key.Unit]));

    private static IEnumerable<string> CheckUse(string name, SpriteDef sprites, UnitDef unit)
    {
        SpriteMotion[] attacks = [.. sprites.Motions.Where(motion => motion.Action == SpriteAction.Attack)];
        string[] shown = [.. attacks.Select(motion => motion.Blow).OfType<string>().Distinct()];
        string[] struck = [.. (unit.Melee.Blows ?? []).Select(blow => blow.Name)];
        return
        [
            .. unit.Breath is null && sprites.Motions.Any(motion => motion.Action == SpriteAction.Breathe)
                ? (string[])[$"{name}: they have no breath, so there cannot be a '{NameOf(SpriteAction.Breathe)}'."] : [],
            .. shown.Except(struck).Select(blow => $"{name}: {NameOf(SpriteAction.Attack)}: '{unit.Id}' has no blow '{blow}'."),
            .. shown.Length == 0 || Array.Exists(attacks, motion => motion.Blow is null) ? []
                : struck.Except(shown).Select(blow => $"{name}: {NameOf(SpriteAction.Attack)}: nothing shows the blow '{blow}'. A motion without 'blow' shows all that have none of their own."),
        ];
    }

    private static SpriteSheet Check(string motion, SpriteSheet sheet, int frames, PackFiles files, List<string> problems)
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
        if ((files.Find(sheet.File, ".png") ?? files.Find(sheet.File, ".dds")) is not { } file)
        {
            problems.Add($"{name} is not a .png or .dds file in this pack.");
            return sheet;
        }

        bool isPressed = file.EndsWith(".dds", StringComparison.Ordinal);

        if (wrong.Length == 0 && frames is > 0 and <= 1000)
        {
            (long width, long height) = ((long)sheet.Width * sheet.Columns, (long)sheet.Height * ((frames + sheet.Columns - 1) / sheet.Columns));
            if (isPressed)
            {
                (width, height) = ((width + Block - 1) / Block * Block, (height + Block - 1) / Block * Block);
            }

            if ((isPressed ? SizeOfDds(file) : SizeOfPng(file)) is not { } size)
            {
                problems.Add(isPressed ? $"{name} is not a .dds file as the game makes them." : $"{name} is not a .png file.");
            }
            else if (size != (width, height) || Math.Max(width, height) > LargestSheet)
            {
                problems.Add($"{name} is {size.Width} x {size.Height} pixels. Its frames need {width} x {height}, and no more than {LargestSheet} each way.");
            }
        }

        return sheet with { File = file };
    }

    private static (long Width, long Height)? SizeOfPng(string file)
    {
        Span<byte> start = stackalloc byte[24];
        return Begin(file, start) is not null && start.StartsWith(PngStart)
            ? (BinaryPrimitives.ReadUInt32BigEndian(start[16..]), BinaryPrimitives.ReadUInt32BigEndian(start[20..]))
            : null;
    }

    /// <summary>These files go to the graphics card as they are, so they have to be complete, with all smaller copies.</summary>
    private static (long Width, long Height)? SizeOfDds(string file)
    {
        Span<byte> start = stackalloc byte[DdsHeader];
        if (Begin(file, start) is not { } length || !start.StartsWith("DDS "u8) || !start[84..].StartsWith("DX10"u8) || Number(start, 128) != Bc7)
        {
            return null;
        }

        (long height, long width, long copies) = (Number(start, 12), Number(start, 16), Number(start, 28));
        if (Math.Max(width, height) is < 1 or > LargestSheet || Math.Min(width, height) < 1 || copies != 1 + BitOperations.Log2((uint)Math.Max(width, height)))
        {
            return null;
        }

        long size = DdsHeader;
        for (int copy = 0; copy < copies; copy++)
        {
            size += Blocks(width >> copy) * Blocks(height >> copy) * Block * Block;
        }

        return size == length ? (width, height) : null;

        static uint Number(ReadOnlySpan<byte> start, int at) => BinaryPrimitives.ReadUInt32LittleEndian(start[at..]);

        static long Blocks(long pixels) => Math.Max(1, (pixels + Block - 1) / Block);
    }

    /// <summary>Reads how a file begins.</summary>
    /// <returns>The length of the whole file, or null if it is too short or nobody can read it.</returns>
    private static long? Begin(string file, Span<byte> start)
    {
        try
        {
            using FileStream stream = File.OpenRead(file);
            return stream.ReadAtLeast(start, start.Length, throwOnEndOfStream: false) == start.Length ? stream.Length : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string NameOf(SpriteAction action) => JsonNamingPolicy.CamelCase.ConvertName(action.ToString());
}
