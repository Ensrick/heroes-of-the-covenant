using Covenant.Core.Definitions;

namespace Covenant.Content;

/// <summary>Reads the titles and texts of squads, and checks them. See "Titles and texts" in docs/procedures/make-a-pack.md.</summary>
internal static class LoreFiles
{
    /// <summary>Longer ones do not fit on a card beside the level.</summary>
    internal const int LongestTitle = 24;

    /// <summary>About as much as the panel of a recruit shows beside the numbers.</summary>
    internal const int LongestText = 900;
    private const string Break = "\n\n";

    /// <summary>One file of a pack, and as many more as it likes in a folder. A later pack replaces the records about the same people.</summary>
    public static void Collect(string pack, Dictionary<LoreKey, LoreDef> into, List<string> problems)
    {
        (string file, string folder) = (Path.Combine(pack, "lore.json"), Path.Combine(pack, "lore"));
        Dictionary<LoreKey, string> seen = [];

        // A pack can have hundreds of files, so they are read side by side. Their order counts all the same.
        string[] more = Directory.Exists(folder) ? [.. Directory.EnumerateFiles(folder, "*.json").Order(StringComparer.Ordinal)] : [];
        string[] all = File.Exists(file) ? [file, .. more] : more;
        foreach (FileOfLore read in all.AsParallel().AsOrdered().Select(Read))
        {
            problems.AddRange(read.Problems);
            foreach ((LoreDef record, string[] wrong) in read.Records)
            {
                LoreKey key = LoreKey.Of(record);
                if (!seen.TryAdd(key, read.Name))
                {
                    problems.Add($"{read.Name}: {NameOf(key)} appears twice in this pack{(seen[key] == read.Name ? string.Empty : $", also in {seen[key]}")}.");
                }

                problems.AddRange(wrong.Select(problem => $"{read.Name}: {NameOf(key)} {problem}"));
                into[key] = record;
            }
        }
    }

    /// <summary>Whether everybody whom the records are about exists.</summary>
    public static IEnumerable<string> CheckUse(GameContent content) => content.Lore.Keys
        .SelectMany(key => CheckUse(content, key).Select(problem => $"lore: {NameOf(key)}: {problem}")).Order(StringComparer.Ordinal);

    private static IEnumerable<string> CheckUse(GameContent content, LoreKey key) =>
    [
        .. key.Unit is not { } id ? (string[])[]
            : !content.Units.TryGetValue(id, out UnitDef? unit) ? [$"there is no unit '{id}'."]
            : unit.Type is { } type && type != id ? [$"'{id}' is what a race makes of a type. Write \"unit\": \"{type}\" and \"race\": \"{unit.Race}\"."] : [],
        .. key.Race is { } race && !content.Races.ContainsKey(race) ? (string[])[$"there is no race '{race}'."] : [],
        .. key.Culture is { } culture && !content.Cultures.ContainsKey(culture) ? (string[])[$"there is no culture '{culture}'."] : [],
        .. key.Faith is { } faith && !content.Faiths.ContainsKey(faith) ? (string[])[$"there is no faith '{faith}'."] : [],
    ];

    private static FileOfLore Read(string file)
    {
        List<string> problems = [];
        List<LoreDef> records = ContentLoader.Read<List<LoreDef>>(file, problems) ?? [];
        return new(Path.GetFileName(file), [.. records.Select(record => (record, Check(record).ToArray()))], problems);
    }

    /// <summary>What is wrong with a record by itself, to be said after its name.</summary>
    private static IEnumerable<string> Check(LoreDef record) =>
    [
        .. record.Unit is null && record.Race is null ? (string[])["needs a 'unit' or a 'race'."] : [],
        .. record.Title is null && record.Text is null ? (string[])["has neither a 'title' nor a 'text'."] : [],
        .. record.Title is not null && record.Unit is null ? (string[])["has a 'title' without a 'unit'. Only squads of a unit can have one."] : [],
        .. record.Title is { } title ? ProblemsOfTitle(title) : [],
        .. record.Text is { } text ? ProblemsOfText(text) : [],
    ];

    private static string[] ProblemsOfTitle(string title) =>
        title.Contains('\n') ? ["has a title on more than one line."]
        : title.Trim().Length == 0 ? ["has an empty title."]
        : title.Trim() != title ? ["has a title that begins or ends with a space."]
        : title.Length > LongestTitle ? [$"has a title with {title.Length} letters. There is room for {LongestTitle}."] : [];

    private static IEnumerable<string> ProblemsOfText(string text)
    {
        if (text.Trim().Length == 0)
        {
            return ["has an empty text."];
        }

        string[] paragraphs = text.Split(Break);
        return
        [
            .. text.Length > LongestText ? (string[])[$"has a text with {text.Length} letters. There is room for {LongestText}."] : [],
            .. paragraphs.Any(paragraph => paragraph.Trim().Length == 0 || paragraph.Contains('\n')) || text.Contains('\r')
                ? (string[])["has a text with a wrong line break. Only two of them can stand together, for one empty line between two paragraphs."] : [],
        ];
    }

    /// <summary>Whom a record is about, as messages say it.</summary>
    internal static string NameOf(LoreKey key)
    {
        string[] parts =
        [
            .. key.Unit is { } unit ? [unit] : Array.Empty<string>(),
            .. key.Race is { } race ? [$"race {race}"] : Array.Empty<string>(),
            .. key.Culture is { } culture ? [$"culture {culture}"] : Array.Empty<string>(),
            .. key.Faith is { } faith ? [$"faith {faith}"] : Array.Empty<string>(),
        ];
        return parts.Length == 0 ? "a record about nobody" : string.Join(", ", parts);
    }

    /// <param name="Records">In the order of the file, and what is wrong with each of them by itself.</param>
    /// <param name="Problems">Why the file could not be read.</param>
    private sealed record FileOfLore(string Name, (LoreDef Record, string[] Problems)[] Records, List<string> Problems);
}
