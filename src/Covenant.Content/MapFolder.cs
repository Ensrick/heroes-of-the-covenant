using System.Text.RegularExpressions;
using Covenant.Core.Definitions;

namespace Covenant.Content;

/// <summary>A folder with maps that a player made or was given.</summary>
public sealed partial class MapFolder(string path, GameContent content)
{
    private const string Ending = ".map.json";

    public string Path => path;

    /// <summary>Every map by name, the unfinished ones too, and what is wrong with files that cannot be read. They do not hide the others.</summary>
    public (IReadOnlyList<(string File, MapFile Map)> Maps, IReadOnlyList<string> Problems) Load()
    {
        List<(string File, MapFile Map)> maps = [];
        List<string> problems = [];
        foreach (string file in Directory.Exists(path) ? Directory.GetFiles(path, "*" + Ending) : [])
        {
            try
            {
                maps.Add((file, MapFile.LoadDraft(file, content)));
            }
            catch (ContentException broken)
            {
                problems.AddRange(broken.Problems);
            }
        }

        return ([.. maps.OrderBy(map => NameOrder.Plain(Sorted(map.Map.Name)), StringComparer.CurrentCultureIgnoreCase).ThenBy(map => map.File, StringComparer.Ordinal)], problems);

        // "Map 2" comes before "Map 10".
        static string Sorted(string name) => Numbers().Replace(name, number => number.Value.PadLeft(9, '0'));
    }

    /// <summary>This name, or the same with a number if there is such a map already.</summary>
    public string FreeName(string name) =>
        IsFree(name, except: null) ? name : Enumerable.Range(2, int.MaxValue - 2).Select(number => $"{name} {number}").First(other => IsFree(other, except: null));

    /// <summary>Whether a map could be called that. Names that differ only in signs or capitals count as the same.</summary>
    /// <param name="except">The file of the map that wants the name, if it has one already.</param>
    public bool IsFree(string name, string? except)
    {
        string file = FileFor(name);
        return file == except || !File.Exists(file);
    }

    /// <summary>Writes a map into the file that belongs to its name.</summary>
    /// <param name="before">The file that it had under its last name, or null for a new map.</param>
    /// <returns>The file that it has now.</returns>
    public string WriteAs(MapFile map, string? before)
    {
        string file = map.Write(FileFor(map.Name));
        if (before is not null && before != file)
        {
            File.Delete(before);
        }

        return file;
    }

    [GeneratedRegex("[0-9]+")]
    private static partial Regex Numbers();

    /// <summary>Files start with "own-", because some systems do not allow names like "con" or "aux".</summary>
    private string FileFor(string name) => System.IO.Path.Combine(path, $"own-{MapFile.Slug(name)}{Ending}");
}
