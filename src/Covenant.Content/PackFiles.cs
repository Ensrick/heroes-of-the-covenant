namespace Covenant.Content;

/// <param name="Path">The whole path.</param>
/// <param name="Length">
/// How long its folder says that it is, in bytes. That is not always true, because a file can have a name in several folders and grow by
/// one of them. So whoever does not find what they expect has to open the file. Null for a link to somewhere else.
/// </param>
internal readonly record struct PackFile(string Path, long? Length);

/// <summary>
/// The files of a pack. It lists every folder only once, because a pack with pictures has thousands of files in a few folders. Such a
/// list says how long they are, too, and takes far less time than opening each of them.
/// </summary>
internal sealed class PackFiles(string pack)
{
    private readonly string _root = Path.GetFullPath(pack);

    /// <summary>What is in each folder that somebody has asked for, by name. Empty for one that is not there.</summary>
    private readonly Dictionary<string, Dictionary<string, FileSystemInfo>> _folders = new(StringComparer.Ordinal);

    /// <summary>
    /// A file that the pack names, or null if it has no such file. A pack comes from anybody, so it cannot make the game read files
    /// outside of its own folder. The name has to be written exactly like the file, with '/' between folders, or a pack would work
    /// on one system and not on another.
    /// </summary>
    public PackFile? Find(string file, string extension)
    {
        string path = _root;
        FileSystemInfo? last = null;
        foreach (string part in file.Split('/'))
        {
            if (!EntriesIn(path).TryGetValue(part, out last))
            {
                return null;
            }

            path = Path.Combine(path, part);
        }

        return !path.EndsWith(extension, StringComparison.Ordinal) ? null
            : last!.Attributes.HasFlag(FileAttributes.ReparsePoint) ? File.Exists(path) ? new PackFile(path, Length: null) : null
            : last is FileInfo found ? new PackFile(path, found.Length) : null;
    }

    private Dictionary<string, FileSystemInfo> EntriesIn(string folder)
    {
        if (!_folders.TryGetValue(folder, out Dictionary<string, FileSystemInfo>? entries))
        {
            DirectoryInfo listed = new(folder);
            entries = listed.Exists ? listed.EnumerateFileSystemInfos().ToDictionary(entry => entry.Name, StringComparer.Ordinal) : [];
            _folders[folder] = entries;
        }

        return entries;
    }
}
