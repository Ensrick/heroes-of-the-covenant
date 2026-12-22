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

        try
        {
            // The pack may already be one of those that the game loads.
            string folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(pack));
            ContentLoader.Load([.. ContentLoader.PacksIn(GameSession.ContentFolder).Where(other => Path.GetFullPath(other) != folder), pack]);
        }
        catch (ContentException error)
        {
            GD.PrintErr(error.Message);
            return 1;
        }

        string list = Path.Combine(pack, "sprites.json");
        List<SpriteDef> units = JsonSerializer.Deserialize<List<SpriteDef>>(File.ReadAllText(list), ContentJson.Options) ?? [];
        Dictionary<string, string> names = units.SelectMany(unit => unit.Motions).SelectMany(motion => motion.Views).Select(view => view.File).Distinct()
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
        }), ContentJson.Options));
        GD.Print($"Pressed {count} of {names.Count} sheets.");
        return 0;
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
