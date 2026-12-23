using System.Globalization;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Copies of saves that would be lost otherwise: of another game whose place a new one takes, of one that this version of the game
/// cannot read, and of both saves before a new build writes for the first time. The last few stay, beside the saves in a folder of
/// their own. Whoever wants to go on with one puts it back by hand.
/// </summary>
internal static class OlderSaves
{
    /// <summary>So many copies of each save.</summary>
    private const int Kept = 5;

    public static string Folder => Path.Combine(Path.GetDirectoryName(GameSession.AutoSave)!, "older");

    /// <summary>Which build of the game this is. The version does not say so, because it hardly ever changes.</summary>
    private static string Build => typeof(OlderSaves).Assembly.ManifestModule.ModuleVersionId.ToString();

    /// <summary>Copies a save, if there is one. Whoever cannot make the copy must not write over the save.</summary>
    /// <exception cref="IOException">There is no room for it.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder does not let anybody write.</exception>
    public static void Keep(string save)
    {
        if (!File.Exists(save))
        {
            return;
        }

        string name = Path.GetFileName(save);
        string kind = name[..name.IndexOf('.', StringComparison.Ordinal)];
        Directory.CreateDirectory(Folder);
        File.Copy(save, Path.Combine(Folder, $"{kind} {DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss-fff", CultureInfo.InvariantCulture)}.save.json"), overwrite: true);
        foreach (string old in Directory.GetFiles(Folder, $"{kind} *.save.json").OrderDescending(StringComparer.Ordinal).Skip(Kept))
        {
            File.Delete(old);
        }
    }

    /// <summary>The first start of a build that has never run here keeps what the build before has saved. After that it does nothing.</summary>
    public static void KeepThoseOfTheBuildBefore()
    {
        if (Settings.LastBuild == Build)
        {
            return;
        }

        try
        {
            Keep(GameSession.AutoSave);
            Keep(GameSession.QuickSave);
            Settings.LastBuild = Build;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning(error.ToString());
        }
    }
}
