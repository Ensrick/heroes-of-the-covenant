using System.Collections.Frozen;

namespace Covenant.Core.Definitions;

/// <content>
/// Which races are there under a faith and in a culture, and in which form. A pack can let a race stand in for another one, see
/// <see cref="BranchDef"/>, and give its types forms of their own, see <see cref="RaceTypeDef.Form"/>. Nobody but these methods looks
/// at that.
/// </content>
public sealed partial record GameContent
{
    /// <summary>The ids of all races that stand in for no other, in order.</summary>
    public IReadOnlyList<string> Families() => [.. Races.Values.Where(race => race.Branch is null).Select(race => race.Id).Order(StringComparer.Ordinal)];

    /// <summary>Whether it can depend on the culture who stands in for a race. In the open set nobody stands in for anybody.</summary>
    public bool HasRacesOfCultures() => Races.Values.Any(race => race.Branch?.DependsOnCulture == true);

    /// <summary>
    /// The ids of all races that a faction of this faith and culture can pick, always in the same order: those of the culture, or
    /// whoever stands in their place, and then those who stand beside them.
    /// </summary>
    public IReadOnlyList<string> RacesFor(FaithDef faith, CultureDef culture) => RacesFor(faith.Elements, culture.Id, culture.Races);

    /// <summary>Only the families offered at the start, with their branches under this faith.</summary>
    public IReadOnlyList<string> StartingRacesFor(FaithDef faith, CultureDef culture) => RacesFor(faith.Elements, culture.Id, culture.StartingRaces ?? culture.Races);

    /// <summary>
    /// The same for choices that are still open, in the order of <see cref="Families"/>. It is about all families, also those that the
    /// culture does not have, so whoever lists them still asks who fits.
    /// </summary>
    /// <param name="elements">Those that are chosen so far: two, one or none.</param>
    /// <param name="culture">Null while it is open. Then nobody is there who needs a certain one. One that does not exist counts as open, too.</param>
    public IReadOnlyList<string> RacesFor(IReadOnlyList<string> elements, string? culture) => RacesFor(elements, culture, Families());

    private string[] RacesFor(IReadOnlyList<string> elements, string? culture, IReadOnlyList<string> families)
    {
        List<string> inPlace = [];
        List<string> beside = [];
        foreach (string family in families)
        {
            RaceDef[] branches =
            [
                .. Races.Values.Where(race => race.Branch is { } branch && branch.Of == family && (branch.TakesPlaceIn(elements, culture) || branch.IsBesideIn(elements, culture)))
                    .OrderBy(race => race.Id, StringComparer.Ordinal),
            ];

            // Different packs can claim the same place for different elements. A faith with both has room for both.
            RaceDef? first = Array.Find(branches, race => race.Branch!.TakesPlaceIn(elements, culture));
            inPlace.Add(first?.Id ?? family);
            beside.AddRange(branches.Where(race => race != first).Select(race => race.Id));
        }

        return [.. inPlace, .. beside];
    }

    /// <summary>
    /// Whom somebody gets who asks for a race under a faith and in a culture: that race if it is there, or else whoever has its place,
    /// which is a branch for its family or the family for its branch.
    /// </summary>
    public string RaceIn(FaithDef faith, CultureDef culture, string race) => RaceIn(faith.Elements, culture.Id, race);

    /// <summary>
    /// The same for choices that are still open, see <see cref="RacesFor(IReadOnlyList{string}, string)"/>. A race that has joined another
    /// one means that one, see <see cref="RaceNow"/>. A race that does not exist stays what it is.
    /// </summary>
    public string RaceIn(IReadOnlyList<string> elements, string? culture, string race)
    {
        race = RaceNow(race);
        if (!Races.TryGetValue(race, out RaceDef? asked))
        {
            return race;
        }

        string[] there = RacesFor(elements, culture, [asked.Branch?.Of ?? race]);
        return there.Contains(race) ? race : there[0];
    }

    /// <summary>
    /// The cultures with which somebody can begin a new game, sorted by id. A pack can keep others for later: neither the lists nor luck
    /// bring them, and nobody begins with them. Games that run with them go on.
    /// </summary>
    public IReadOnlyList<CultureDef> OpenCultures() => [.. Cultures.Values.Where(culture => !culture.Later).OrderBy(culture => culture.Id, StringComparer.Ordinal)];

    /// <summary>The same content with every culture open, for tests and measurements. What is kept for later has to work on the day when it comes back.</summary>
    public GameContent WithEveryCulture() => this with { Cultures = Cultures.Values.Select(culture => culture with { Later = false, StartingRaces = null }).ToFrozenDictionary(culture => culture.Id) };

    /// <summary>The id of a culture for a new game. The first one that is open has the place of all that are kept for later.</summary>
    public string OpenCultureFor(string culture) => Cultures[culture].Later ? OpenCultures()[0].Id : culture;

    /// <summary>
    /// A faction as it begins a new game. Whoever made it can have known nothing of the packs that are there now, nor which cultures
    /// they keep for later. Never ask this about a game that runs already: its people stay who they are.
    /// </summary>
    /// <returns>The very same faction if nobody takes the place of anybody.</returns>
    public FactionDef AsPlayed(FactionDef faction)
    {
        string culture = OpenCultureFor(faction.Culture);
        string[] races = [.. faction.Races.Select(race => RaceIn(Faiths[faction.Faith].Elements, culture, race))];
        if (culture != faction.Culture || Cultures[culture].StartingRaces is not null)
        {
            // A map or preset can name a family that is kept for later, even in the same culture.
            IReadOnlyList<string> there = StartingRacesFor(Faiths[faction.Faith], Cultures[culture]);
            // The loader checks presets while collecting errors, including an empty family list.
            if (there.Count > 0)
            {
                races = [.. races.Select(race => there.Contains(race) ? race : there[0])];
            }
        }

        return culture == faction.Culture && races.SequenceEqual(faction.Races) ? faction : faction with { Culture = culture, Races = races };
    }

    /// <summary>
    /// The version of a conventional type that a race has for a faction: the first of its forms that follows this one, or else the
    /// usual version. No other place chooses a form. Everyone who is no such type stays who they are, and so does whoever is the
    /// version of a race already.
    /// </summary>
    /// <param name="faction">Null for nobody, like a captive. They are always as usual.</param>
    public UnitDef VersionOf(string race, string type, FactionDef? faction)
    {
        UnitDef unit = Units[type];
        if (!unit.Conventional || (unit.Type ?? unit.Id) != unit.Id)
        {
            return unit;
        }

        RaceDef people = Races[race];
        RaceTypeDef? form = faction is null ? null : people.FormsOf(type).FirstOrDefault(form => form.Follows?.Any(allegiance => allegiance.Fits(faction)) == true);
        return Units[people.VersionOf(type, form?.Form)];
    }

    /// <summary>What the people of a squad are called and what they are like. Null if there is nothing to tell but the name of their race.</summary>
    /// <param name="faith">That of the squad, or null for nobody's.</param>
    public PeopleWords? PeopleOf(UnitDef unit, string? faith)
    {
        if (unit.Race is not { } id || (Races[id].Kinds is null && unit.People is null))
        {
            return null;
        }

        string people = unit.People ?? Races[id].Name;
        KindDef? kind = KindOf(Races[id], faith);
        return new PeopleWords(kind?.Word is { } word ? $"{word} {people}" : people, kind?.Text ?? string.Empty);
    }

    private KindDef? KindOf(RaceDef race, string? faith) =>
        faith is null ? null : race.Kinds?.FirstOrDefault(kind => Faiths[faith].Joins(kind.Elements[0], kind.Elements[1]));
}
