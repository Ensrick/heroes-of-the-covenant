using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content;

/// <summary>Finds mistakes in what a pack says about races that stand in for others, about single types of a race and about its people.</summary>
internal static class BranchChecks
{
    /// <summary>How many times as strong or as heavy one figure can be, or how many times as weak. A squad of two has to be worth as much as one of six.</summary>
    private const int MostTimes = 5;

    public static IEnumerable<string> Run(GameContent content)
    {
        RaceDef[] races = [.. content.Races.Values.OrderBy(race => race.Id, StringComparer.Ordinal)];
        return
        [
            .. races.SelectMany(race => race.Branch is { } branch ? CheckBranch(race, branch, content) : []),
            .. CheckPlaces(races, content),
            .. content.Cultures.Values.OrderBy(culture => culture.Id, StringComparer.Ordinal).SelectMany(culture => culture.Races
                .Where(race => content.Races.TryGetValue(race, out RaceDef? listed) && listed.Branch is not null)
                .Select(race => $"{culture.Id}: '{race}' stands in for another race, so no culture lists it.")),
            .. races.SelectMany(race => CheckTypes(race, content)),
            .. races.SelectMany(race => CheckKinds(race, content)),
            .. races.SelectMany(race => CheckResistance(race, content)),
            .. CheckReadyMade(content),
        ];
    }

    /// <summary>Two ready-made factions can become the same people when a race takes the place of another. No game could begin with both.</summary>
    private static IEnumerable<string> CheckReadyMade(GameContent content)
    {
        FactionDef[] known =
        [
            .. content.Factions.Values.Where(faction => content.Faiths.ContainsKey(faction.Faith) && faction.Races.Count == FactionDef.RacePicks)
                .OrderBy(faction => faction.Id, StringComparer.Ordinal).Select(content.AsPlayed),
        ];
        return known.SelectMany((faction, number) => known.Take(number).Where(earlier => earlier.IsSamePeopleAs(faction))
            .Select(earlier => $"{faction.Id}: in a new game this is the same people as {earlier.Id}."));
    }

    private static IEnumerable<string> CheckBranch(RaceDef race, BranchDef branch, GameContent content) =>
    [
        .. !content.Races.TryGetValue(branch.Of, out RaceDef? family) ? [$"{race.Id}: branch.of names an unknown race, '{branch.Of}'."]
            : family.Branch is not null ? (string[])[$"{race.Id}: branch.of has to name a race that stands in for no other, and '{branch.Of}' does."] : [],
        .. race.Traits is null ? (string[])[$"{race.Id}: a race that stands in for another needs traits."] : [],
        .. branch.Elements is not { Count: > 0 } && branch.Cultures is not { Count: > 0 } ? (string[])[$"{race.Id}: branch needs an element or a culture where the race stands in."] : [],
        .. branch.Except is { Elements: not { Count: > 0 }, Cultures: not { Count: > 0 } } ? (string[])[$"{race.Id}: branch.except needs an element or a culture."] : [],
        .. branch.Except is not null && IsEverThere(branch with { Except = null }, content) && !IsEverThere(branch, content)
            ? (string[])[$"{race.Id}: branch.except leaves no faith in any culture, so nobody ever meets this race."] : [],
        .. CheckElements(race.Id, "branch.elements", branch.Elements ?? [], content),
        .. CheckElements(race.Id, "branch.beside", branch.Beside ?? [], content),
        .. CheckElements(race.Id, "branch.except.elements", branch.Except?.Elements ?? [], content),
        .. CheckCultures(race.Id, "branch.cultures", branch, branch.Cultures ?? [], content),
        .. CheckCultures(race.Id, "branch.except.cultures", branch, branch.Except?.Cultures ?? [], content),
        .. ((string[])[.. branch.Elements ?? [], .. branch.Beside ?? [], .. branch.Except?.Elements ?? []]).GroupBy(element => element).Where(same => same.Count() > 1)
            .Select(same => $"{race.Id}: branch names the element '{same.Key}' twice."),
        .. ((string[])[.. branch.Cultures ?? [], .. branch.Except?.Cultures ?? []]).GroupBy(culture => culture).Where(same => same.Count() > 1)
            .Select(same => $"{race.Id}: branch names the culture '{same.Key}' twice."),
    ];

    private static bool IsEverThere(BranchDef branch, GameContent content) => content.Cultures.Values.Where(culture => culture.Races.Contains(branch.Of)).Any(culture =>
        content.Faiths.Values.Any(faith => branch.TakesPlaceIn(faith.Elements, culture.Id) || branch.IsBesideIn(faith.Elements, culture.Id)));

    /// <summary>
    /// Nobody shares a place: in every culture and under every element at most one branch stands in for a family. A pure faith tells all
    /// of it. Of two elements each can call somebody else, and then there is room for both.
    /// </summary>
    private static IEnumerable<string> CheckPlaces(RaceDef[] races, GameContent content) =>
        from element in content.Elements.Keys.Order(StringComparer.Ordinal)
        from culture in content.Cultures.Values.OrderBy(culture => culture.Id, StringComparer.Ordinal)
        from claims in races.Where(race => race.Branch is { } branch && culture.Races.Contains(branch.Of) && branch.TakesPlaceIn([element], culture.Id)).GroupBy(race => race.Branch!.Of)
        where claims.Count() > 1
        group culture.Id by (Races: string.Join(" and ", claims.Select(race => race.Id)), Of: claims.Key, Element: element) into places
        let isEverywhere = places.Count() == content.Cultures.Values.Count(culture => culture.Races.Contains(places.Key.Of))
        select $"races: {places.Key.Races} both stand in for '{places.Key.Of}' under '{places.Key.Element}'{(isEverywhere ? string.Empty : $" in {string.Join(" and ", places.Select(culture => $"'{culture}'"))}")}.";

    private static IEnumerable<string> CheckTypes(RaceDef race, GameContent content)
    {
        IReadOnlyList<RaceTypeDef> types = race.Types ?? [];
        return
        [
            .. types.Count > 0 && race.Traits is null ? (string[])[$"{race.Id}: only a race with traits can have 'types'. The troops of this one are those in the unit files."] : [],
            .. types.GroupBy(own => own.Type).Where(same => same.Count() > 1).Select(same => $"{race.Id}: types names '{same.Key}' twice."),
            .. types.Where(own => !content.Units.TryGetValue(own.Type, out UnitDef? type) || !type.Conventional || (type.Race is { } owner && content.Races[owner].Traits is not null))
                .Select(own => $"{race.Id}: types names '{own.Type}', which is not a conventional type."),
            .. types.SelectMany(own => CheckType($"{race.Id}: types, {own.Type}", own)),
        ];
    }

    private static IEnumerable<string> CheckType(string id, RaceTypeDef own)
    {
        (string Name, int? Value)[] strength = [("health", own.Health), ("blow", own.Blow), ("shot", own.Shot), ("mass", own.Mass)];
        (string Name, int? Value)[] others =
        [
            ("interval", own.Interval), ("range", own.Range), ("accuracy", own.Accuracy), ("speed", own.Speed), ("radius", own.Radius), ("reach", own.Reach),
            ("size", own.Size), ("girth", own.Girth), ("march", own.March), ("impact", own.Impact),
        ];
        return
        [
            .. ContentChecks.InRange(id, "figures", own.Figures ?? 1, 1, UnitDef.MaximumFigures),
            .. strength.SelectMany(part => ContentChecks.InRange(id, part.Name, part.Value ?? FixedMath.Whole, FixedMath.Whole / MostTimes, MostTimes * FixedMath.Whole)),
            .. others.SelectMany(part => ContentChecks.InRange(id, part.Name, part.Value ?? FixedMath.Whole, FixedMath.Whole / 2, 2 * FixedMath.Whole)),
            .. CheckArmour(id, own.Armour, own.NaturalArmour),
            .. CheckWord(id, "people", own.People),
            .. CheckWord(id, "adjective", own.Adjective),
        ];
    }

    /// <summary>
    /// What a race, or one of its types, says about armour. Somebody can go without what others wear, so the share begins at nothing.
    /// How much a unit has in the end is checked like that of every other unit.
    /// </summary>
    public static IEnumerable<string> CheckArmour(string id, int? share, int? points) =>
    [
        .. ContentChecks.InRange(id, "armour", share ?? FixedMath.Whole, 0, 2 * FixedMath.Whole),
        .. ContentChecks.InRange(id, "naturalArmour", points ?? 0, 0, RaceTraits.MostNaturalArmour),
    ];

    private static IEnumerable<string> CheckResistance(RaceDef race, GameContent content) =>
    [
        .. CheckElements(race.Id, "resistance", race.Resistance?.Keys ?? [], content),
        .. (race.Resistance ?? new Dictionary<string, int>()).SelectMany(entry => ContentChecks.InRange(race.Id, $"resistance.{entry.Key}", entry.Value, 0, RaceDef.MostResistance)),
    ];

    private static IEnumerable<string> CheckKinds(RaceDef race, GameContent content)
    {
        IReadOnlyList<KindDef> kinds = race.Kinds ?? [];
        return
        [
            .. kinds.Where(kind => kind.Elements.Count != 2).Select(_ => $"{race.Id}: every entry of kinds needs two elements. For a pure faith it is the same one twice."),
            .. kinds.SelectMany(kind => CheckElements(race.Id, "kinds", kind.Elements, content)),
            .. kinds.GroupBy(kind => string.Join(" and ", kind.Elements.Order(StringComparer.Ordinal))).Where(same => same.Count() > 1)
                .Select(same => $"{race.Id}: kinds has {same.Key} twice."),
            .. kinds.SelectMany(kind => ((string?[])[kind.Skin, kind.Hair]).OfType<string>()).SelectMany(color => ContentChecks.IsColor(race.Id, color)),
            .. kinds.SelectMany(kind => CheckWord($"{race.Id}: kinds", "word", kind.Word)),
        ];
    }

    /// <summary>A culture without the family has no place that a branch could take, so a pack that names it there means something else.</summary>
    private static IEnumerable<string> CheckCultures(string race, string part, BranchDef branch, IEnumerable<string> cultures, GameContent content) =>
        cultures.Distinct().Select(id => !content.Cultures.TryGetValue(id, out CultureDef? culture) ? $"{race}: {part} names an unknown culture, '{id}'."
            : !culture.Races.Contains(branch.Of) ? $"{race}: {part} names '{id}', which does not have the race '{branch.Of}'." : null).OfType<string>();

    private static IEnumerable<string> CheckWord(string id, string part, string? word) =>
        word is not null && string.IsNullOrWhiteSpace(word) ? [$"{id}: {part} is empty. Leave it out if there is none."] : [];

    private static IEnumerable<string> CheckElements(string race, string part, IEnumerable<string> elements, GameContent content) =>
        elements.Distinct().Where(element => !content.Elements.ContainsKey(element)).Select(element => $"{race}: {part} names an unknown element, '{element}'.");
}
