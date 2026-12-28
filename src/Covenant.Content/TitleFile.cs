namespace Covenant.Content;

/// <summary>The name of the game as a picture, which a pack can bring in place of the plain letters on the first screen.</summary>
public static class TitleFile
{
    public const string Name = "title.png";

    /// <summary>In pixels. That is enough for the largest screens, and a small mistake never fills the memory of a graphics card.</summary>
    internal const int Largest = 4096;

    /// <summary>The picture of the last pack that has one, or null.</summary>
    public static string? In(IReadOnlyList<string> packFolders) => packFolders.Select(pack => Path.Combine(pack, Name)).LastOrDefault(File.Exists);

    /// <summary>What is wrong with such a picture, to be said after its name. Null if the game can show it.</summary>
    public static string? ProblemOf(ReadOnlySpan<byte> file) => SheetFile.SizeOfPng(file) is not { } size ? "is not a .png file."
        : size.Width is 0 or > Largest || size.Height is 0 or > Largest ? $"is {size.Width} x {size.Height} pixels. It can be up to {Largest} each way."
        : null;
}
