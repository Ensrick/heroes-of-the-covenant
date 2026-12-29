using Covenant.Core.Definitions;

namespace Covenant.Content;

/// <summary>Every name in the content that a player can read, for whoever has to look at all of them.</summary>
public static class ContentNames
{
    /// <summary>
    /// The names in the order of the ids, and whose they are. What the troops of a race are called is made of the name of the type and
    /// the words of the race, so only those are here.
    /// </summary>
    public static IEnumerable<(string Id, string Name)> Of(GameContent content) =>
    [
        .. All(content.Elements.Values, element => element.Id, element => [element.Name]),
        .. All(content.Faiths.Values, faith => faith.Id, faith => [faith.Name]),
        .. All(content.Cultures.Values, culture => culture.Id, culture => [culture.Name]),
        .. All(content.Races.Values, race => race.Id, race =>
            [race.Name, race.Adjective, .. ((string?[])[.. (race.Types ?? []).SelectMany(own => (string?[])[own.People, own.Adjective]), .. (race.Kinds ?? []).Select(kind => kind.Word)]).OfType<string>()]),
        .. All(content.Factions.Values, faction => faction.Id, faction => [faction.Name]),
        .. All(content.Units.Values.Where(unit => unit.Race is null || content.Races[unit.Race].Traits is null), unit => unit.Id, unit => [unit.Name, .. unit.Breath is { } breath ? (string[])[breath.Name] : []]),
        .. All(content.Terrains.Values, terrain => terrain.Id, terrain => [terrain.Name]),
        .. All(content.Landscapes.Values, landscape => landscape.Id, landscape => [landscape.Name]),
        .. All(content.Places.Values, place => place.Id, place => [place.Name, .. place.Raw is { } raw ? (string[])[raw.Name] : []]),
        .. All(content.Districts.Values, district => district.Id, district => [district.Name]),
        .. All(content.Buildings.Values, building => building.Id, building => [building.Name]),
        .. All(content.Spells.Values, spell => spell.Id, spell => [spell.Name]),
        .. All(content.Artifacts.Values, artifact => artifact.Id, artifact => [artifact.Name]),
        .. All(content.Skills.Values, skill => skill.Id, skill => [skill.Name]),
        .. All(content.Abilities.Values, ability => ability.Id, ability => [ability.Name]),
        .. All(content.Paths.Values, path => path.Id, path => [path.Name]),
        .. All(content.Themes.Values, theme => theme.Id, theme => [theme.Name, .. theme.Home is { } home ? (string[])[home] : []]),
        .. All(content.Rules.Difficulties, level => level.Id, level => [level.Name]),
        .. All(content.Lore, record => LoreFiles.NameOf(record.Key), record => record.Value.Title is { } title ? [title] : []),
    ];

    /// <summary>What one sees or hears of those whom one meets, in the same order.</summary>
    public static IEnumerable<(string Id, string Line)> LinesOf(GameContent content) =>
    [
        .. All(content.Themes.Values, theme => theme.Id, theme => [.. Enum.GetValues<Moment>().SelectMany(theme.LinesFor)]),
        .. All(content.RecruitWords.Values, words => words.Id, words => [.. words.Lines]),
        .. All(content.Lore, record => LoreFiles.NameOf(record.Key), record => record.Value.Text is { } text ? text.Split('\n', StringSplitOptions.RemoveEmptyEntries) : []),
    ];

    /// <summary>The same for a map, which also names its places, its people and what happens on it.</summary>
    public static IEnumerable<(string Id, string Name)> Of(MapFile map) =>
    [
        (map.Id, map.Name),
        .. map.Starts.Select(start => (start.Faction.Id, start.Faction.Name)),
        .. map.Sites.Select(site => (site.Id, site.Name)),
        .. map.Events.Select(happening => (happening.Id, happening.Name)),
    ];

    private static IEnumerable<(string Id, string Name)> All<T>(IEnumerable<T> records, Func<T, string> idOf, Func<T, string[]> namesOf) =>
        records.Select(record => (Id: idOf(record), Names: namesOf(record))).OrderBy(record => record.Id, StringComparer.Ordinal).SelectMany(record => record.Names.Select(name => (record.Id, name)));
}
