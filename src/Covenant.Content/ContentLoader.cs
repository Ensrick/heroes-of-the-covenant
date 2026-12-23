using System.Collections.Frozen;
using System.Text.Json;
using System.Text.RegularExpressions;
using Covenant.Core.Definitions;

namespace Covenant.Content;

public sealed record PackInfo(string Id, string Name, string Version);

/// <summary>Thrown with every problem found, so that an author can fix them in one go.</summary>
/// <param name="cause">What went wrong underneath, for the log.</param>
public sealed class ContentException(IReadOnlyList<string> problems, Exception? cause = null)
    : Exception(string.Join(Environment.NewLine, problems), cause)
{
    public IReadOnlyList<string> Problems { get; } = problems;
}

/// <summary>
/// Loads content packs. The game's own content is a pack like any other: later packs add records,
/// or replace earlier ones that have the same id.
/// </summary>
public static partial class ContentLoader
{
    /// <summary>The packs of this repository. All others may build on them.</summary>
    private static readonly string[] OpenPacks = ["base", "sounds"];

    /// <summary>Every pack in a folder, in the order in which they are loaded: the open ones first, and then by name.</summary>
    public static IReadOnlyList<string> PacksIn(string folder) => Directory.Exists(folder)
        ? [.. Directory.GetDirectories(folder).Where(pack => File.Exists(Path.Combine(pack, "pack.json")))
            .OrderBy(pack => (uint)Array.IndexOf(OpenPacks, Path.GetFileName(pack))).ThenBy(Path.GetFileName, StringComparer.Ordinal)]
        : [];

    public static GameContent Load(params IReadOnlyList<string> packFolders)
    {
        List<string> problems = [];
        GameRules? rules = null;
        Dictionary<string, ElementDef> elements = [];
        Dictionary<string, FaithDef> faiths = [];
        Dictionary<string, CultureDef> cultures = [];
        Dictionary<string, RaceDef> races = [];
        Dictionary<string, FactionDef> factions = [];
        Dictionary<string, TerrainDef> terrains = [];
        Dictionary<string, LandscapeDef> landscapes = [];
        Dictionary<string, UnitDef> units = [];
        Dictionary<string, PlaceDef> places = [];
        Dictionary<string, DistrictDef> districts = [];
        Dictionary<string, BuildingDef> buildings = [];
        Dictionary<string, SpellDef> spells = [];
        Dictionary<string, ArtifactDef> artifacts = [];
        Dictionary<string, SkillDef> skills = [];
        Dictionary<SoundCue, SoundDef> sounds = [];
        Dictionary<(string Unit, string? Culture), SpriteDef> sprites = [];
        foreach (string folder in packFolders)
        {
            Read<PackInfo>(Path.Combine(folder, "pack.json"), problems);
            string rulesFile = Path.Combine(folder, "rules.json");
            rules = File.Exists(rulesFile) ? Read<GameRules>(rulesFile, problems) : rules;
            Collect(Path.Combine(folder, "elements.json"), elements, element => element.Id, [], problems);
            Collect(Path.Combine(folder, "faiths.json"), faiths, faith => faith.Id, [], problems);
            Collect(Path.Combine(folder, "cultures.json"), cultures, culture => culture.Id, [], problems);
            Collect(Path.Combine(folder, "races.json"), races, race => race.Id, [], problems);
            Collect(Path.Combine(folder, "factions.json"), factions, faction => faction.Id, [], problems);
            Collect(Path.Combine(folder, "terrains.json"), terrains, terrain => terrain.Id, [], problems);
            Collect(Path.Combine(folder, "landscapes.json"), landscapes, landscape => landscape.Id, [], problems);
            Collect(Path.Combine(folder, "places.json"), places, place => place.Id, [], problems);
            Collect(Path.Combine(folder, "districts.json"), districts, district => district.Id, [], problems);
            Collect(Path.Combine(folder, "buildings.json"), buildings, building => building.Id, [], problems);
            Collect(Path.Combine(folder, "spells.json"), spells, spell => spell.Id, [], problems);
            Collect(Path.Combine(folder, "artifacts.json"), artifacts, artifact => artifact.Id, [], problems);
            Collect(Path.Combine(folder, "skills.json"), skills, skill => skill.Id, [], problems);
            CollectSounds(folder, sounds, problems);
            SpriteFiles.Collect(folder, sprites, problems);
            string unitFolder = Path.Combine(folder, "units");
            if (Directory.Exists(unitFolder))
            {
                HashSet<string> seen = [];
                foreach (string file in Directory.EnumerateFiles(unitFolder, "*.json").Order(StringComparer.Ordinal))
                {
                    Collect(file, units, unit => unit.Id, seen, problems);
                }
            }
        }

        if (rules is null)
        {
            problems.Add("No pack provides a valid rules.json.");
            throw new ContentException(problems);
        }

        foreach (UnitDef type in units.Values.Where(unit => unit.Conventional).ToArray())
        {
            foreach (RaceDef race in races.Values)
            {
                UnitDef version;
                try
                {
                    version = race.VersionOf(type);
                }
                catch (OverflowException)
                {
                    // Numbers that large are far outside of what is allowed, and the checks below name them.
                    continue;
                }

                if (version.Id != type.Id && units.ContainsKey(version.Id))
                {
                    problems.Add($"{version.Id}: no unit can have this id, because it is the version of {type.Id} that {version.Race} has.");
                }

                units[version.Id] = version;
            }
        }

        GameContent content = new()
        {
            Rules = rules,
            Elements = elements.ToFrozenDictionary(),
            Faiths = faiths.ToFrozenDictionary(),
            Cultures = cultures.ToFrozenDictionary(),
            Races = races.ToFrozenDictionary(),
            Factions = factions.ToFrozenDictionary(),
            Terrains = terrains.ToFrozenDictionary(),
            Landscapes = landscapes.ToFrozenDictionary(),
            Units = units.ToFrozenDictionary(),
            Places = places.ToFrozenDictionary(),
            Districts = districts.ToFrozenDictionary(),
            Buildings = buildings.ToFrozenDictionary(),
            Spells = spells.ToFrozenDictionary(),
            Artifacts = artifacts.ToFrozenDictionary(),
            Skills = skills.ToFrozenDictionary(),
            Sounds = sounds.ToFrozenDictionary(),
            Sprites = sprites.ToFrozenDictionary(),
        };
        problems.AddRange(ContentChecks.Run(content));
        return problems.Count == 0 ? content : throw new ContentException(problems);
    }

    /// <param name="version">Format version that the file must have, if it has one. Looked at first, because an old file rarely fits a new record.</param>
    internal static T? Read<T>(string file, List<string> problems, int? version = null)
        where T : class
    {
        try
        {
            return Parse<T>(file, version);
        }
        catch (Exception error) when (error is JsonException or InvalidDataException or IOException or UnauthorizedAccessException)
        {
            problems.Add($"{Path.GetFileName(file)}: {error.Message}");
            return null;
        }
    }

    /// <summary>The same for whoever has to know what is wrong with a file.</summary>
    /// <exception cref="JsonException">It is damaged, or does not fit the record.</exception>
    /// <exception cref="InvalidDataException">It has another format version.</exception>
    internal static T Parse<T>(string file, int? version)
        where T : class
    {
        string json = File.ReadAllText(file);
        using JsonDocument document = JsonDocument.Parse(json, ContentJson.DocumentOptions);
        if (version is not null && FormatVersion(document.RootElement) is { } found && found != version)
        {
            throw new InvalidDataException($"This comes from another version of the game. It has format {found}, this one reads {version}.");
        }

        T record = JsonSerializer.Deserialize<T>(json, ContentJson.Options) ?? throw new JsonException("The file is empty.");
        string[] empty = [.. NullEntries(document.RootElement, "$")];
        return empty.Length == 0 ? record : throw new JsonException($"{string.Join(", ", empty)} must not be null.");
    }

    internal static int? FormatVersion(JsonElement root) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty("formatVersion", out JsonElement version)
            && version.ValueKind == JsonValueKind.Number && version.TryGetInt32(out int number)
            ? number
            : null;

    /// <summary>The serializer checks the members of a record for null, but not the entries of a list.</summary>
    private static IEnumerable<string> NullEntries(JsonElement element, string path) => element.ValueKind switch
    {
        JsonValueKind.Null when path.EndsWith(']') => [path],
        JsonValueKind.Array => element.EnumerateArray().SelectMany((entry, index) => NullEntries(entry, $"{path}[{index}]")),
        JsonValueKind.Object => element.EnumerateObject().SelectMany(member => NullEntries(member.Value, $"{path}.{member.Name}")),
        _ => [],
    };

    internal static bool IsValidId(string id) => IdPattern().IsMatch(id);

    [GeneratedRegex("^[a-z0-9-]+:[a-z0-9-]+$")]
    private static partial Regex IdPattern();

    /// <summary>Sounds have no ids. A pack replaces those of the packs before it that belong to the same thing.</summary>
    private static void CollectSounds(string pack, Dictionary<SoundCue, SoundDef> into, List<string> problems)
    {
        string list = Path.Combine(pack, "sounds.json");
        HashSet<SoundCue> seen = [];
        foreach (SoundDef sound in File.Exists(list) ? Read<List<SoundDef>>(list, problems) ?? [] : [])
        {
            string name = $"sounds.json: {JsonNamingPolicy.CamelCase.ConvertName(sound.Cue.ToString())}";
            if (!seen.Add(sound.Cue))
            {
                problems.Add($"{name} appears twice in this pack.");
            }

            if (sound.Files.Count == 0)
            {
                problems.Add($"{name} needs at least one file.");
            }

            if (sound.Volume is < 1 or > 100)
            {
                problems.Add($"{name}: volume must be from 1 to 100, not {sound.Volume}.");
            }

            problems.AddRange(sound.Files.Where(file => FileIn(pack, file, ".ogg") is null).Select(file => $"{name}: '{file}' is not an .ogg file in this pack."));
            into[sound.Cue] = sound with { Files = [.. sound.Files.Select(file => FileIn(pack, file, ".ogg")).OfType<string>()] };
        }
    }

    /// <summary>
    /// The whole path of a file that a pack names, or null if it has no such file. A pack comes from anybody, so it cannot make
    /// the game read files outside of its own folder. The name has to be written exactly like the file, with '/' between folders,
    /// or a pack would work on one system and not on another.
    /// </summary>
    internal static string? FileIn(string pack, string file, string extension)
    {
        string path = Path.GetFullPath(pack);
        foreach (string part in file.Split('/'))
        {
            if (!Directory.Exists(path) || !Directory.EnumerateFileSystemEntries(path).Any(entry => Path.GetFileName(entry) == part))
            {
                return null;
            }

            path = Path.Combine(path, part);
        }

        return path.EndsWith(extension, StringComparison.Ordinal) && File.Exists(path) ? path : null;
    }

    /// <param name="seen">Ids already used in this pack. Only a later pack may replace a record.</param>
    private static void Collect<T>(string file, Dictionary<string, T> into, Func<T, string> idOf, HashSet<string> seen, List<string> problems)
    {
        if (!File.Exists(file))
        {
            return;
        }

        foreach (T record in Read<List<T>>(file, problems) ?? [])
        {
            string id = idOf(record);
            if (!IsValidId(id))
            {
                problems.Add($"{Path.GetFileName(file)}: id '{id}' must look like 'pack:name', in lower case.");
            }

            if (!seen.Add(id))
            {
                problems.Add($"{Path.GetFileName(file)}: id '{id}' appears twice in this pack.");
            }

            into[id] = record;
        }
    }
}
