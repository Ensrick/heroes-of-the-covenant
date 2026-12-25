using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content;

/// <summary>Finds mistakes in what a pack says about races that stand in for others, about single types of a race and about its people.</summary>
internal static class BranchChecks
{
    /// <summary>How many times as strong or as heavy one figure can be, or how many times as weak. A single one has to be worth as much as a squad of six.</summary>
    private const int MostTimes = 8;

    public static IEnumerable<string> Run(GameContent content)
    {
        RaceDef[] races = [.. content.Races.Values.OrderBy(race => race.Id, StringComparer.Ordinal)];
        return
        [
            .. CheckJoined(content),
            .. races.SelectMany(race => race.Branch is { } branch ? CheckBranch(race, branch, content) : []),
            .. CheckPlaces(races, content),
            .. content.Cultures.Values.OrderBy(culture => culture.Id, StringComparer.Ordinal).SelectMany(culture => culture.Races
                .Where(race => content.Races.TryGetValue(race, out RaceDef? listed) && listed.Branch is not null)
                .Select(race => $"{culture.Id}: '{race}' stands in for another race, so no culture lists it.")),
            .. races.SelectMany(race => CheckTypes(race, content)),
            .. races.SelectMany(race => CheckKinds(race, content)),
            .. races.SelectMany(race => CheckNature(race.Id, race.Resistance, race.Gift, race.Learning, content)),
            .. races.SelectMany(race => (race.Types ?? []).SelectMany(own => CheckNature(NameOf(race, own), own.Resistance, own.Gift, own.Learning, content))),
            .. CheckReadyMade(content),
        ];
    }

    /// <summary>A race that has joined another one is only a sign that says where its people are now.</summary>
    private static IEnumerable<string> CheckJoined(GameContent content)
    {
        foreach (RaceDef race in content.JoinedRaces.Values.OrderBy(race => race.Id, StringComparer.Ordinal))
        {
            if (race.Joined == race.Id)
            {
                yield return $"{race.Id}: joined names the race itself.";
            }
            else if (content.JoinedRaces.TryGetValue(race.Joined!, out RaceDef? target))
            {
                yield return $"{race.Id}: joined has to name a race that is still there, and '{target.Id}' has joined '{target.Joined}'.";
            }
            else if (!content.Races.ContainsKey(race.Joined!))
            {
                yield return $"{race.Id}: joined names an unknown race, '{race.Joined}'.";
            }

            (string Name, bool IsGiven)[] fields =
            [
                ("traits", race.Traits is not null), ("deeper", race.Deeper is not null), ("weapons", race.Weapons is not null), ("branch", race.Branch is not null),
                ("types", race.Types is not null), ("kinds", race.Kinds is not null), ("resistance", race.Resistance is not null), ("gift", race.Gift is not null),
                ("learning", race.Learning != FixedMath.Whole), ("pictures", race.Pictures != PictureUse.Any),
            ];
            string[] given = [.. fields.Where(field => field.IsGiven).Select(field => field.Name)];
            if (given.Length > 0)
            {
                string all = given.Length == 1 ? given[0] : $"{string.Join(", ", given[..^1])} and {given[^1]}";
                yield return $"{race.Id}: a race that has joined another has nothing but an id and a name, so leave out {all}.";
            }
        }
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
            .. types.Where(own => (own.Type is null) == (own.Types is not { Count: > 0 })).Select(_ => $"{race.Id}: every entry of types needs either one 'type' or several 'types'."),
            .. types.SelectMany(own => own.AllTypes(), (own, type) => (own.Form, Type: type)).GroupBy(named => named).Where(same => same.Count() > 1)
                .Select(same => $"{race.Id}: types names '{same.Key.Type}'{(same.Key.Form is { } form ? $" as '{form}'" : string.Empty)} twice."),
            .. types.SelectMany(own => own.AllTypes()).Distinct()
                .Where(named => !content.Units.TryGetValue(named, out UnitDef? type) || !type.Conventional || (type.Race is { } owner && content.Races[owner].Traits is not null))
                .Select(named => $"{race.Id}: types names '{named}', which is not a conventional type."),
            .. types.SelectMany(own => CheckType(NameOf(race, own), own)),
            .. types.SelectMany(own => CheckForm(NameOf(race, own), own, content)),
            .. types.SelectMany(own => CheckMount(NameOf(race, own), race, own, content)),
            .. types.Where(own => own.Form is not null).SelectMany(own => own.AllTypes()).Distinct().SelectMany(type => CheckOrder(race, type)),
        ];
    }

    /// <summary>How a mistake in one entry of <see cref="RaceDef.Types"/> begins.</summary>
    private static string NameOf(RaceDef race, RaceTypeDef own) =>
        $"{race.Id}: types, {string.Join(" and ", own.AllTypes())}{(own.Form is null ? string.Empty : $" as '{own.Form}'")}";

    /// <summary>Everybody has the usual version, and a form is for those whom it names.</summary>
    private static IEnumerable<string> CheckForm(string id, RaceTypeDef own, GameContent content) =>
    [
        .. own.Form is not null && !ContentLoader.IsValidId($"form:{own.Form}") ? (string[])[$"{id}: a form is the end of an id, so it is made of small letters, digits and hyphens."] : [],
        .. own.Form is null && own.Follows is not null ? (string[])[$"{id}: 'follows' says who has a form, and this has none. Without a 'form' it is for everybody."] : [],
        .. own.Form is not null && own.Follows is null ? (string[])[$"{id}: a form needs 'follows', or nobody knows who has it. An empty list is for nobody."] : [],
        .. (own.Follows ?? []).SelectMany(allegiance => ContentChecks.CheckAllegiance(id, allegiance, content)),
    ];

    /// <summary>Only riders have a mount that could fall or live, and nothing is left of a rider who grows from it.</summary>
    private static IEnumerable<string> CheckMount(string id, RaceDef race, RaceTypeDef own, GameContent content) => own.MountFalls is not { } falls ? [] :
    [
        .. own.AllTypes().Where(type => content.Units.TryGetValue(type, out UnitDef? unit) && (unit.Look ?? LookDef.Of(unit.Role)).Mount is null)
            .Select(type => $"{id}: mountFalls is about a mount, and '{type}' has none."),
        .. own.AllTypes().Where(type => !falls && content.Units.TryGetValue(race.VersionOf(type, own.Form), out UnitDef? version) && version.Look is { Joined: true })
            .Select(type => $"{id}: mountFalls is false, but the riders of '{type}' are joined to their mount, so it cannot live without them."),
    ];

    /// <summary>The first form that fits a faction wins. One that can never be the first is a mistake: the one for fewer factions has to stand before that for more.</summary>
    private static IEnumerable<string> CheckOrder(RaceDef race, string type)
    {
        List<AllegianceDef> before = [];
        foreach (RaceTypeDef form in race.FormsOf(type))
        {
            IReadOnlyList<AllegianceDef> follows = form.Follows ?? [];
            if (follows.Count > 0 && follows.All(own => before.Exists(other => (other.Faith ?? own.Faith) == own.Faith && (other.Culture ?? own.Culture) == own.Culture)))
            {
                yield return $"{race.Id}: types, {type} as '{form.Form}': nobody ever has it, because forms before it follow the same factions. If nobody shall, its 'follows' is an empty list.";
            }

            before.AddRange(follows);
        }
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

    /// <summary>What a race, or one of its types, has by nature.</summary>
    private static IEnumerable<string> CheckNature(string id, IReadOnlyDictionary<string, int>? resistance, GiftDef? gift, int? learning, GameContent content) =>
    [
        .. CheckElements(id, "resistance", resistance?.Keys ?? [], content),
        .. (resistance ?? new Dictionary<string, int>()).SelectMany(entry => ContentChecks.InRange(id, $"resistance.{entry.Key}", entry.Value, 0, RaceDef.MostResistance)),
        .. ContentChecks.InRange(id, "gift.attack", gift?.Attack ?? 0, 0, GiftDef.MostAttack),
        .. ContentChecks.InRange(id, "gift.worth", gift?.Worth ?? 0, 0, GiftDef.MostWorth),
        .. ContentChecks.InRange(id, "learning", learning ?? FixedMath.Whole, RaceDef.LeastLearning, FixedMath.Whole),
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
