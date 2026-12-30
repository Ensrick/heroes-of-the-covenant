using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Content;

/// <summary>
/// Finds mistakes in what a pack says of those whom one meets, and everybody about whom it says nothing. A mistake stops the pack. A
/// missing word does not, because there is always a plain one: <c>covenant words</c> names them. See "Words for whom one meets" in
/// docs/procedures/make-a-pack.md.
/// </summary>
public static class ThemeChecks
{
    /// <summary>Everybody and every place without words of their own, a line for each. What fits anybody or a whole role does not count.</summary>
    public static IReadOnlyList<string> Missing(GameContent content) =>
    [
        .. from place in content.Places.Values.OrderBy(place => place.Id, StringComparer.Ordinal)
           from unit in place.Groups.Where(squads => squads.Count > 0).Select(squads => squads[0].Unit).Concat(place.Kind is PlaceKind.Town or PlaceKind.Castle ? (place.Home ?? []).Take(1) : []).Distinct()
           from gap in GapsAt(content, place, unit)
           select gap,
        .. from unit in WhoCanJoin(content)
           where !content.RecruitWords.Values.Any(words => words is { Units: { } units, IsForSomePeople: false } && Themes.IsNamed(content, units, unit))
           select $"{unit}: no line of its own for whoever recruits, hires or frees them.",
    ];

    internal static IEnumerable<string> Run(GameContent content) =>
    [
        .. content.Themes.Values.OrderBy(theme => theme.Id, StringComparer.Ordinal).SelectMany(theme => CheckTheme(theme, content)),
        .. content.RecruitWords.Values.OrderBy(words => words.Id, StringComparer.Ordinal).SelectMany(words => CheckRecruit(words, content)),
    ];

    /// <param name="unit">The first squad of a group that can hold the place.</param>
    private static IEnumerable<string> GapsAt(GameContent content, PlaceDef place, string unit)
    {
        // One of these places can also have the name that a theme gives to its home.
        IEnumerable<string> names = content.Themes.Values.Where(theme => theme.Home is not null).OrderBy(theme => theme.Id, StringComparer.Ordinal).Select(theme => theme.Home!).Prepend(place.Name);
        return
        [
            .. from holder in names.SelectMany(name => Themes.Best(content, place.Id, name, unit).DefaultIfEmpty(null).Select(theme => (Name: name, Theme: theme))).DistinctBy(holder => holder.Theme)
               from moment in MomentsOf(place)
               where !WhoSpeaks(holder.Name, holder.Theme, moment).Any(theme => theme is { IsForAnybody: false } && theme.LinesFor(moment).Count > 0)
               select $"{place.Id}: no line for '{moment.ToString().ToLowerInvariant()}' if {unit} comes first{(holder.Theme is { IsForAnybody: false } theme ? $", which is {theme.Id}" : string.Empty)}.",
        ];

        // Only a band brings those of a lair to another place.
        static Moment[] MomentsOf(PlaceDef place) =>
            place.Kind != PlaceKind.Lair ? [Moment.Guards] : place.SendsBands ? Enum.GetValues<Moment>() : [Moment.Lair, Moment.Empty];

        // A band can march and settle anywhere. Once it has left, it matters no more what else fits its lair.
        IEnumerable<ThemeDef?> WhoSpeaks(string name, ThemeDef? holder, Moment moment) =>
            place.Kind == PlaceKind.Lair && moment is Moment.Road or Moment.Guards
                ? content.Themes.Values.Where(theme => theme is { Places: null, Home: null, Units: { } units } && Themes.IsNamed(content, units, unit)).Prepend(holder)
                : Themes.Fitting(content, place.Id, name, unit);
    }

    /// <summary>Everybody whom a player can recruit, hire or free. A conventional type stands for the versions of all races.</summary>
    private static IEnumerable<string> WhoCanJoin(GameContent content)
    {
        HashSet<string> captives = [.. content.Rules.Captives.SelectMany(captives => captives.Units)];
        return content.Units.Values
            .Where(unit => unit.Conventional ? unit.Race is null || content.Races[unit.Race].Traits is null : unit.Follows is { Count: > 0 } || unit.Mercenary || captives.Contains(unit.Id))
            .Select(unit => unit.Id).Order(StringComparer.Ordinal);
    }

    private static IEnumerable<string> CheckTheme(ThemeDef theme, GameContent content) =>
    [
        .. theme.Name.Trim().Length == 0 ? (string[])[$"{theme.Id} needs a name."] : [],
        .. theme.Name.Length > ThemeDef.LongestName ? (string[])[$"{theme.Id}: the name has {theme.Name.Length} letters, and there is room for {ThemeDef.LongestName}."] : [],
        .. theme.Home is not null && theme.Home.Trim().Length == 0 ? (string[])[$"{theme.Id}: 'home' needs a name."] : [],
        .. theme.Home is not null && theme.Places is null ? (string[])[$"{theme.Id}: 'home' needs 'places', which say what kind of place it is."] : [],
        .. CheckIds(theme.Id, "places", "place", theme.Places, content.Places.ContainsKey),
        .. CheckIds(theme.Id, "units", "unit", theme.Units, content.Units.ContainsKey),
        .. Enum.GetValues<Moment>().SelectMany(moment => CheckLines(theme.Id, theme.LinesFor(moment))),
    ];

    private static IEnumerable<string> CheckRecruit(RecruitWordsDef words, GameContent content) =>
    [
        .. words.Lines.Count == 0 ? (string[])[$"{words.Id} needs a line."] : [],
        .. words.Roles is not null && (words.Units is not null || words.IsForSomePeople) ? (string[])[$"{words.Id}: 'roles' stands alone. Name the units instead."] : [],
        .. words.IsForSomePeople && words.Units is null ? (string[])[$"{words.Id}: 'races', 'cultures', 'elements' and 'grip' need 'units', or it would speak for everybody who can be hired there, too."] : [],
        .. words.Roles is { Count: 0 } ? (string[])[$"{words.Id}: 'roles' is empty, so it never fits."] : [],
        .. CheckIds(words.Id, "units", "unit", words.Units, content.Units.ContainsKey),
        .. CheckIds(words.Id, "races", "race", words.Races, content.Races.ContainsKey),
        .. CheckIds(words.Id, "cultures", "culture", words.Cultures, content.Cultures.ContainsKey),
        .. CheckIds(words.Id, "elements", "element", words.Elements, content.Elements.ContainsKey),
        .. CheckLines(words.Id, words.Lines),
    ];

    private static IEnumerable<string> CheckIds(string id, string field, string what, IReadOnlyList<string>? ids, Func<string, bool> exists) => ids switch
    {
        null => [],
        [] => [$"{id}: '{field}' is empty, so it never fits."],
        _ => ids.Where(named => !exists(named)).Select(named => $"{id}: unknown {what} '{named}'."),
    };

    private static IEnumerable<string> CheckLines(string id, IReadOnlyList<string> lines) =>
    [
        .. lines.Any(line => line.Trim().Length == 0) ? (string[])[$"{id}: a line is empty."] : [],
        .. lines.Where(line => line.Contains('\n') || line.Contains('\r')).Select(line => $"{id}: no line can have a line break, as in '{Beginning(line)}'."),
        .. lines.Where(line => line.Any(ContentChecks.IsLooseAccent)).Select(line => $"{id}: a letter in '{Beginning(line)}' and its accent are two signs. Write both as one."),
        .. lines.Where(line => line.Length > ThemeDef.LongestLine).Select(line => $"{id}: '{Beginning(line)}' has {line.Length} letters, and there is room for {ThemeDef.LongestLine}."),
    ];

    private static string Beginning(string line) => line.ReplaceLineEndings(" ") is { Length: > 30 } text ? $"{text[..30]}..." : line.ReplaceLineEndings(" ");
}
