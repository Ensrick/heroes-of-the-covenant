using Covenant.Content;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>Says what cultures mean to whoever chooses one: whom each of them has, and what each of them is good at. There can be many.</summary>
internal static class CultureText
{
    /// <summary>
    /// Whom each culture has under some elements, or nobody would find a people that is only there in some. Cultures with the same
    /// people share a line, and everybody whom they only have with other elements stands below. Empty as long as the culture makes no
    /// difference.
    /// </summary>
    /// <param name="elements">Those that are chosen so far: two, one or none.</param>
    public static string AboutPeoples(GameContent content, IReadOnlyList<string> elements)
    {
        if (!content.HasRacesOfCultures())
        {
            return string.Empty;
        }

        CultureDef[] all = [.. content.OpenCultures().OrderBy(culture => culture.Name, NameOrder.Instance).ThenBy(culture => culture.Id, StringComparer.Ordinal)];
        ILookup<string, RaceDef> there = all.SelectMany(culture => content.RacesFor(elements, culture.Id).Select(race => content.Races[race])
            .Where(race => (culture.StartingRaces ?? culture.Races).Contains(race.Branch?.Of ?? race.Id)), (culture, race) => (culture.Id, Race: race)).ToLookup(entry => entry.Id, entry => entry.Race);
        string[] elsewhere = LinesOf(culture => content.Races.Values.Where(race => race.Branch?.Cultures?.Contains(culture.Id) == true
            && (culture.StartingRaces ?? culture.Races).Contains(race.Branch.Of) && !there[culture.Id].Contains(race)));
        bool isOpen = elements.Count == 0;
        return string.Join('\n',
        [
            isOpen ? "Whom each culture has:" : "Whom each culture has with these elements:",
            .. LinesOf(culture => there[culture.Id]),
            .. elsewhere.Length == 0 ? [] : elsewhere.Prepend(isOpen ? "With some elements also:" : "With other elements also:"),
        ]);

        // A line for all cultures with the same people. The first name decides about its place.
        string[] LinesOf(Func<CultureDef, IEnumerable<RaceDef>> peopleOf) =>
        [
            .. all.GroupBy(culture => Listed(peopleOf(culture).Select(race => race.Name))).Where(same => same.Key.Length > 0)
                .Select(same => $"{(all.Length > 1 && same.Count() == all.Length ? "All cultures" : Listed(same.Select(culture => culture.Name)))}: {same.Key}"),
        ];
    }

    /// <summary>What the customs of a culture do for its troops, like "Norse infantry do 10% more damage.", each on a line of its own.</summary>
    public static string AboutCustoms(CultureDef culture) => culture.Customs is { Count: > 0 } customs
        ? string.Join('\n', customs.Select(custom => $"{culture.Name} {(custom.Role is { } role ? EffectText.Name(role) : "troops")} {EffectText.Does(custom.Change)}."))
        : $"{culture.Name} troops fight as usual.";

    /// <summary>
    /// In the order of the names. Those spaces that do not break keep a name of several words on one line, so that long lines break
    /// after a comma.
    /// </summary>
    private static string Listed(IEnumerable<string> names) => string.Join(", ", names.Order(NameOrder.Instance).Select(name => name.Replace(' ', '\u00a0')));
}
