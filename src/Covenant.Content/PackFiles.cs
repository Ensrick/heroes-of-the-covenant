namespace Covenant.Content;

/// <summary>
/// The files of a pack. It lists every folder only once, because a pack with pictures has thousands of files in a few folders.
/// </summary>
internal sealed class PackFiles(string pack)
{
    private readonly string _root = Path.GetFullPath(pack);

    /// <summary>What is in each folder that somebody has asked for. Empty for one that is not there.</summary>
    private readonly Dictionary<string, HashSet<string>> _folders = new(StringComparer.Ordinal);

    /// <summary>
    /// The whole path of a file that the pack names, or null if it has no such file. A pack comes from anybody, so it cannot
    /// make the game read files outside of its own folder. The name has to be written exactly like the file, with '/' between
    /// folders, or a pack would work on one system and not on another.
    /// </summary>
    public string? Find(string file, string extension)
    {
        string path = _root;
        foreach (string part in file.Split('/'))
        {
            if (!NamesIn(path).Contains(part))
            {
                return null;
            }

            path = Path.Combine(path, part);
        }

        return path.EndsWith(extension, StringComparison.Ordinal) && File.Exists(path) ? path : null;
    }

    private HashSet<string> NamesIn(string folder)
    {
        if (!_folders.TryGetValue(folder, out HashSet<string>? names))
        {
            names = Directory.Exists(folder) ? [.. Directory.EnumerateFileSystemEntries(folder).Select(entry => Path.GetFileName(entry))] : [];
            _folders[folder] = names;
        }

        return names;
    }
}
