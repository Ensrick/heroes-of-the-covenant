using System.Text.Json;
using System.Text.RegularExpressions;
using Covenant.Core.Definitions;

namespace Covenant.Content;

public sealed record PackInfo(string Id, string Name, string Version);

/// <summary>Thrown with every problem found, so that an author can fix them in one go.</summary>
public sealed class ContentException(IReadOnlyList<string> problems)
    : Exception(string.Join(Environment.NewLine, problems))
{
    public IReadOnlyList<string> Problems { get; } = problems;
}

/// <summary>
/// Loads content packs. The game's own content is a pack like any other: later packs add records,
/// or replace earlier ones that have the same id.
/// </summary>
public static partial class ContentLoader
{
    public static GameContent Load(params IReadOnlyList<string> packFolders)
    {
        List<string> problems = [];
        GameRules? rules = null;
        Dictionary<string, FaithDef> faiths = [];
        Dictionary<string, TerrainDef> terrains = [];
        Dictionary<string, UnitDef> units = [];
        Dictionary<string, LairDef> lairs = [];
        foreach (string folder in packFolders)
        {
            Read<PackInfo>(Path.Combine(folder, "pack.json"), problems);
            string rulesFile = Path.Combine(folder, "rules.json");
            rules = File.Exists(rulesFile) ? Read<GameRules>(rulesFile, problems) : rules;
            Collect(Path.Combine(folder, "faiths.json"), faiths, faith => faith.Id, problems);
            Collect(Path.Combine(folder, "terrains.json"), terrains, terrain => terrain.Id, problems);
            Collect(Path.Combine(folder, "lairs.json"), lairs, lair => lair.Id, problems);
            string unitFolder = Path.Combine(folder, "units");
            if (Directory.Exists(unitFolder))
            {
                foreach (string file in Directory.EnumerateFiles(unitFolder, "*.json").Order(StringComparer.Ordinal))
                {
                    Collect(file, units, unit => unit.Id, problems);
                }
            }
        }

        if (rules is null)
        {
            problems.Add("No pack provides a valid rules.json.");
            throw new ContentException(problems);
        }

        GameContent content = new(rules, faiths.Values, terrains.Values, units.Values, lairs.Values);
        problems.AddRange(ContentChecks.Run(content));
        return problems.Count == 0 ? content : throw new ContentException(problems);
    }

    internal static T? Read<T>(string file, List<string> problems)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(file), ContentJson.Options)
                ?? throw new JsonException("The file is empty.");
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            problems.Add($"{Path.GetFileName(file)}: {error.Message}");
            return null;
        }
    }

    internal static bool IsValidId(string id) => IdPattern().IsMatch(id);

    [GeneratedRegex("^[a-z0-9-]+:[a-z0-9-]+$")]
    private static partial Regex IdPattern();

    private static void Collect<T>(string file, Dictionary<string, T> into, Func<T, string> idOf, List<string> problems)
    {
        if (!File.Exists(file))
        {
            return;
        }

        HashSet<string> seen = [];
        foreach (T record in Read<List<T>>(file, problems) ?? [])
        {
            string id = idOf(record);
            if (!IsValidId(id))
            {
                problems.Add($"{Path.GetFileName(file)}: id '{id}' must look like 'pack:name', in lower case.");
            }

            if (!seen.Add(id))
            {
                problems.Add($"{Path.GetFileName(file)}: id '{id}' appears twice.");
            }

            into[id] = record;
        }
    }
}
