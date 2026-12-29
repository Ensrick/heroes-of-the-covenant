using System.Text.Json;
using Covenant.Content;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Presses the sheets of a content pack into a quarter of the memory: <c>godot --headless --path game -- --press-sheets=folder</c>, with the whole path of the folder.
/// Every .png gets a .dds file beside it, and <c>sprites.json</c> names that one from then on. Only the editor of Godot can press,
/// not the exported game.
/// </summary>
internal static class SheetPress
{
    private const string Option = "--press-sheets=";

    /// <summary>Four by four pixels are pressed into one block.</summary>
    private const int Block = 4;

    /// <summary>The folder of the pack that the command line names.</summary>
    public static string? Pack { get; } =
        Array.Find(OS.GetCmdlineUserArgs(), argument => argument.StartsWith(Option, StringComparison.Ordinal))?[Option.Length..];

    public static bool CanPress => OS.HasFeature("editor");

    /// <returns>The exit code. The log says what is wrong.</returns>
    public static int Run(string pack)
    {
        if (!CanPress)
        {
            GD.PrintErr("Only the editor of Godot can press sheets, not the exported game.");
            return 1;
        }

        if (!IsFine(pack))
        {
            return 1;
        }

        string list = Path.Combine(pack, "sprites.json");
        List<SpriteDef> units = JsonSerializer.Deserialize<List<SpriteDef>>(File.ReadAllText(list), ContentJson.Options) ?? [];
        Dictionary<string, string> names = units.SelectMany(unit => unit.Motions).SelectMany(motion => motion.Views).Select(view => view.File)
            .Concat(units.Select(unit => unit.Portrait?.File).OfType<string>()).Distinct()
            .ToDictionary(file => file, file => Path.ChangeExtension(file, ".dds"));
        int count = 0;
        foreach (string pressed in names.Values.Distinct().Select(file => Path.Combine(pack, file)))
        {
            // What is already there and as new as its original stays, because pressing takes about a second for a large sheet.
            string original = Path.ChangeExtension(pressed, ".png");
            if (!File.Exists(original) || (File.Exists(pressed) && File.GetLastWriteTimeUtc(pressed) >= File.GetLastWriteTimeUtc(original)))
            {
                continue;
            }

            if (Press(original, pressed) is not Error.Ok and var error)
            {
                GD.PrintErr($"{original} cannot be pressed: {error}.");
                return 1;
            }

            count++;
        }

        File.WriteAllText(list, JsonSerializer.Serialize(units.Select(unit => unit with
        {
            Motions = [.. unit.Motions.Select(motion => motion with { Views = [.. motion.Views.Select(view => view with { File = names[view.File] })] })],
            Portrait = unit.Portrait is { } portrait ? portrait with { File = names[portrait.File] } : null,
        }), ContentJson.Options));
        GD.Print($"Pressed {count} of {names.Count} sheets.");

        // Those that were there before may be of pictures that had other measures. The game does not open them all when it starts.
        return IsFine(pack) ? 0 : 1;
    }

    /// <summary>Opens every sheet of the pack. The log says what is wrong.</summary>
    private static bool IsFine(string pack)
    {
        try
        {
            // The pack may already be one of those that the game loads.
            string folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(pack));
            ContentLoader.Load([.. ContentLoader.PacksIn(GameSession.ContentFolder).Where(other => Path.GetFullPath(other) != folder), pack]);
            return true;
        }
        catch (ContentException error)
        {
            GD.PrintErr(error.Message);
            return false;
        }
    }

    /// <summary>
    /// Makes a picture as the game shows it. The smaller copies keep everything from flickering when it is far away. The colours
    /// are those times their opacity, so that empty pixels leave no dark line around everybody. Whoever draws them has to undo that.
    /// </summary>
    public static void Prepare(Image image)
    {
        image.Convert(Image.Format.Rgba8);
        image.PremultiplyAlpha();
        image.GenerateMipmaps();
    }

    /// <summary>Adds empty pixels at the right and the bottom, until there are only whole blocks.</summary>
    public static void FillBlocks(Image image) =>
        image.Crop((image.GetWidth() + Block - 1) / Block * Block, (image.GetHeight() + Block - 1) / Block * Block);

    /// <summary>Where a frame is in its sheet, in pixels.</summary>
    public static Rect2I PlaceOf(SpriteSheet sheet, int frame) =>
        new(frame % sheet.Columns * sheet.Width, frame / sheet.Columns * sheet.Height, sheet.Width, sheet.Height);

    /// <summary>
    /// One frame of a sheet, with colours times their opacity and smaller copies, but not pressed. Of a pressed sheet only the
    /// blocks around the frame are unpacked, because the whole of it takes many times as long as to read it.
    /// </summary>
    /// <returns>Null for a sheet that cannot be unpacked. The engine says so in the log.</returns>
    public static Image? Cut(Image sheet, Rect2I frame)
    {
        using Image? around = Unpack(sheet, ref frame);
        Image? cut = around?.GetRegion(frame);
        cut?.GenerateMipmaps();
        return cut;
    }

    /// <summary>A part of the sheet that has all of the frame in it. The frame is somewhere else there.</summary>
    private static Image? Unpack(Image sheet, ref Rect2I frame)
    {
        const int Bytes = 16;
        byte[] pressed = sheet.GetData();
        Image around;
        if (sheet.GetFormat() == Image.Format.BptcRgba)
        {
            Vector2I first = frame.Position / Block;
            Vector2I size = ((frame.End + new Vector2I(Block - 1, Block - 1)) / Block) - first;
            int row = (sheet.GetWidth() + Block - 1) / Block * Bytes;
            byte[] blocks = new byte[size.X * size.Y * Bytes];
            for (int y = 0; y < size.Y; y++)
            {
                Array.Copy(pressed, ((first.Y + y) * row) + (first.X * Bytes), blocks, y * size.X * Bytes, size.X * Bytes);
            }

            around = Image.CreateFromData(size.X * Block, size.Y * Block, useMipmaps: false, sheet.GetFormat(), blocks);
            frame.Position -= first * Block;
        }
        else
        {
            around = Image.CreateFromData(sheet.GetWidth(), sheet.GetHeight(), sheet.HasMipmaps(), sheet.GetFormat(), pressed);
        }

        if (around.IsCompressed() && around.Decompress() != Error.Ok)
        {
            around.Dispose();
            return null;
        }

        around.Convert(Image.Format.Rgba8);
        return around;
    }

    private static Error Press(string original, string pressed)
    {
        using Image image = new();
        Error error = image.Load(original);
        if (error == Error.Ok)
        {
            image.Convert(Image.Format.Rgba8);
            FillBlocks(image);
            Prepare(image);
            error = image.Compress(Image.CompressMode.Bptc);
        }

        return error == Error.Ok ? image.SaveDds(pressed) : error;
    }
}
