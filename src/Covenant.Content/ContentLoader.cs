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
/// or replace earlier ones that have the same id. A record can also be like an earlier one, see <see cref="Likeness"/>.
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

    public static GameContent Load(params IReadOnlyList<string> packFolders) => Load(packFolders, out _);

    /// <param name="kept">
    /// What each new record that is like another one has kept of it, a line for each. Of several packs not those of the first, because whoever adds a pack to
    /// it has not written them.
    /// </param>
    public static GameContent Load(IReadOnlyList<string> packFolders, out IReadOnlyList<string> kept) => Load(packFolders, opensAll: true, out kept);

    /// <summary>
    /// The same for the game, where somebody waits for it. It does not open pressed sheets that are as long as they have to be, because
    /// that can take a minute for ten thousand of them. So whoever shows one has to ask <see cref="SheetFile.ProblemOf"/> first.
    /// </summary>
    public static GameContent LoadToPlay(IReadOnlyList<string> packFolders) => Load(packFolders, opensAll: false, out _);

    private static GameContent Load(IReadOnlyList<string> packFolders, bool opensAll, out IReadOnlyList<string> kept)
    {
        try
        {
            return LoadAll(packFolders, opensAll, out kept);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A folder of a pack can lead to a disk that is not there any more, or nobody may look into it.
            throw new ContentException([error.Message], error);
        }
    }

    private static GameContent LoadAll(IReadOnlyList<string> packFolders, bool opensAll, out IReadOnlyList<string> kept)
    {
        List<string> problems = [];
        Likeness records = new();
        kept = records.Kept;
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
        Dictionary<string, AbilityDef> abilities = [];
        Dictionary<string, ThemeDef> themes = [];
        Dictionary<string, RecruitWordsDef> recruits = [];
        Dictionary<SoundCue, SoundDef> sounds = [];
        Dictionary<SpriteKey, SpriteDef> sprites = [];
        Dictionary<LoreKey, LoreDef> lore = [];
        foreach ((int number, string folder) in packFolders.Index())
        {
            if (number == 1)
            {
                records.Kept.Clear();
            }

            Read<PackInfo>(Path.Combine(folder, "pack.json"), problems);
            string rulesFile = Path.Combine(folder, "rules.json");
            rules = File.Exists(rulesFile) ? Read<GameRules>(rulesFile, problems) : rules;
            Collect(Path.Combine(folder, "elements.json"), records, elements, element => element.Id, [], problems);
            Collect(Path.Combine(folder, "faiths.json"), records, faiths, faith => faith.Id, [], problems);
            Collect(Path.Combine(folder, "cultures.json"), records, cultures, culture => culture.Id, [], problems);
            Collect(Path.Combine(folder, "races.json"), records, races, race => race.Id, [], problems);
            Collect(Path.Combine(folder, "factions.json"), records, factions, faction => faction.Id, [], problems);
            Collect(Path.Combine(folder, "terrains.json"), records, terrains, terrain => terrain.Id, [], problems);
            Collect(Path.Combine(folder, "landscapes.json"), records, landscapes, landscape => landscape.Id, [], problems);
            Collect(Path.Combine(folder, "places.json"), records, places, place => place.Id, [], problems);
            Collect(Path.Combine(folder, "districts.json"), records, districts, district => district.Id, [], problems);
            Collect(Path.Combine(folder, "buildings.json"), records, buildings, building => building.Id, [], problems);
            Collect(Path.Combine(folder, "spells.json"), records, spells, spell => spell.Id, [], problems);
            Collect(Path.Combine(folder, "artifacts.json"), records, artifacts, artifact => artifact.Id, [], problems);
            Collect(Path.Combine(folder, "skills.json"), records, skills, skill => skill.Id, [], problems);
            Collect(Path.Combine(folder, "abilities.json"), records, abilities, ability => ability.Id, [], problems);
            Collect(Path.Combine(folder, "themes.json"), records, themes, theme => theme.Id, [], problems);
            Collect(Path.Combine(folder, "recruits.json"), records, recruits, words => words.Id, [], problems);
            LoreFiles.Collect(folder, lore, problems);
            PackFiles files = new(folder);
            CollectSounds(folder, files, sounds, problems);
            SpriteFiles.Collect(folder, files, opensAll, sprites, problems);
            if (opensAll && TitleFile.In([folder]) is { } title && TitleFile.ProblemOf(File.ReadAllBytes(title)) is { } problem)
            {
                problems.Add($"{TitleFile.Name} {problem}");
            }

            if (opensAll)
            {
                try
                {
                    GroundSheet.Read(folder);
                }
                catch (Exception e) when (e is JsonException or IOException or InvalidDataException or UnauthorizedAccessException)
                {
                    problems.Add($"{GroundSheet.Name} {e.Message}");
                }
            }

            string unitFolder = Path.Combine(folder, "units");
            if (Directory.Exists(unitFolder))
            {
                HashSet<string> seen = [];
                foreach (string file in Directory.EnumerateFiles(unitFolder, "*.json").Order(StringComparer.Ordinal))
                {
                    Collect(file, records, units, unit => unit.Id, seen, problems);
                }
            }
        }

        if (opensAll)
        {
            SceneryFiles.Check(packFolders, places, cultures, buildings, terrains, problems);
        }

        if (rules is null)
        {
            problems.Add("No pack provides a valid rules.json.");
            throw new ContentException(problems);
        }

        // Whoever has joined another race is only there for saves, maps and choices from before. No unit is made for them, and nobody counts them.
        Dictionary<string, RaceDef> joined = races.Values.Where(race => race.Joined is not null).ToDictionary(race => race.Id);
        foreach (string race in joined.Keys)
        {
            races.Remove(race);
        }

        // Whoever takes the place of somebody else comes from the same building, so nobody has to write that down again. The checks look at the rest.
        foreach (UnitDef unit in units.Values.Where(unit => unit.Replaces is not null).ToArray())
        {
            if (units.TryGetValue(unit.Replaces!, out UnitDef? before))
            {
                units[unit.Id] = unit with { Building = unit.Building ?? before.Building, Elite = unit.Elite || before.Elite };
            }
        }

        foreach (UnitDef type in units.Values.Where(unit => unit.Conventional).ToArray())
        {
            // Every race has its usual version, and every form that it names comes on top of that.
            foreach ((RaceDef race, RaceTypeDef? form) in races.Values.SelectMany(
                race => race.FormsOf(type.Id).DistinctBy(form => form.Form).Prepend<RaceTypeDef?>(null), (race, form) => (race, form)))
            {
                UnitDef version;
                try
                {
                    version = race.VersionOf(type, form);
                }
                catch (OverflowException)
                {
                    // Numbers that large are far outside of what is allowed, and the checks below name them.
                    continue;
                }

                if (version.Id != type.Id && units.ContainsKey(version.Id))
                {
                    problems.Add($"{version.Id}: no unit can have this id, because it is {(form is null ? "the version" : $"the form '{form.Form}'")} of {type.Id} that {version.Race} has.");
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
            JoinedRaces = joined.ToFrozenDictionary(),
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
            Abilities = abilities.ToFrozenDictionary(),
            Themes = themes.ToFrozenDictionary(),
            RecruitWords = recruits.ToFrozenDictionary(),
            Sounds = sounds.ToFrozenDictionary(),
            Sprites = sprites.ToFrozenDictionary(),
            Lore = lore.ToFrozenDictionary(),
        };

        // A ready-made faction is a choice like one that somebody remembers, and can come from a pack that is older than this.
        content = content with { Factions = content.Factions.Values.Select(content.ChoiceNow).ToFrozenDictionary(faction => faction.Id) };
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
        where T : class => ParseText<T>(File.ReadAllText(file), version);

    internal static T ParseText<T>(string json, int? version)
        where T : class
    {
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

    [GeneratedRegex(@"^[a-z0-9-]+:[a-z0-9-]+\z")]
    private static partial Regex IdPattern();

    /// <summary>Sounds have no ids. A pack replaces those of the packs before it that belong to the same thing.</summary>
    private static void CollectSounds(string pack, PackFiles files, Dictionary<SoundCue, SoundDef> into, List<string> problems)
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

            problems.AddRange(sound.Files.Where(file => files.Find(file, ".ogg") is null).Select(file => $"{name}: '{file}' is not an .ogg file in this pack."));
            into[sound.Cue] = sound with { Files = [.. sound.Files.Select(file => files.Find(file, ".ogg")?.Path).OfType<string>()] };
        }
    }

    /// <param name="seen">Ids already used in this pack. Only a later pack may replace a record.</param>
    private static void Collect<T>(string file, Likeness records, Dictionary<string, T> into, Func<T, string> idOf, HashSet<string> seen, List<string> problems)
        where T : class
    {
        if (!File.Exists(file))
        {
            return;
        }

        foreach (T record in records.Read<T>(file, problems))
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
