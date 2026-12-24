using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>
/// Who those are who belong to nobody, and what one sees or hears of them and of whoever joins a player. This is the only place that
/// chooses a <see cref="ThemeDef"/> or a line. A site and a band remember their theme. What they do not know, because a save is older
/// or a pack is gone, comes from the place and the first squad there, so everybody always has one.
/// </summary>
public static class Themes
{
    /// <summary>What the conditions of a theme count for. The highest sum wins, and each of them counts more than all smaller ones together.</summary>
    private const int HomeCounts = 4;
    private const int PlaceCounts = 2;
    private const int UnitCounts = 1;

    /// <summary>The same for the words about somebody who joins a player.</summary>
    private const int CultureCounts = 16;
    private const int RaceCounts = 8;
    private const int ElementsCount = 4;
    private const int RecruitCounts = 2;
    private const int RoleCounts = 1;

    /// <summary>Who holds a place that belongs to nobody, or who has left an empty lair. Null where there is nobody to speak of, or no theme for them.</summary>
    public static ThemeDef? Of(GameContent content, Site site) => MomentAt(content, site) is null ? null : AllAt(content, site).FirstOrDefault();

    /// <summary>Who marches in a band of nobody.</summary>
    public static ThemeDef? Of(GameContent content, Army band) => AllIn(content, band).FirstOrDefault();

    /// <summary>What one sees or hears at such a place. The same place always says the same. Empty if there is nothing to say.</summary>
    public static string LineAt(GameContent content, Site site) =>
        MomentAt(content, site) is { } moment ? LineOf(AllAt(content, site), moment, $"words-{moment.ToString().ToLowerInvariant()}-{site.Id}") : string.Empty;

    /// <summary>What one sees or hears of a band.</summary>
    public static string LineOf(GameContent content, Army band) => LineOf(AllIn(content, band), Moment.Road, $"words-road-{band.Id}");

    /// <summary>How one meets those who are at a place now. Null for a place of a player that is no lair, and where nobody is and nobody was.</summary>
    public static Moment? MomentAt(GameContent content, Site site) =>
        content.Places[site.Place].Kind == PlaceKind.Lair ? site.Guards.Count > 0 ? Moment.Lair : Moment.Empty
        : site.Owner == Player.Nobody && site.IsDefended ? Moment.Guards
        : null;

    /// <summary>
    /// What one sees or hears of somebody who joins a player. Those words win of which the most weighty conditions are true: the
    /// culture counts more than all others together, then the race, the faith and the unit, and the role the least.
    /// </summary>
    /// <param name="people">Those who send them, like the people of a town. Null for mercenaries, captives and whoever comes by an event.</param>
    /// <param name="owner">The faction that they will fight for.</param>
    /// <param name="where">Whatever stays the same wherever one reads of them, like the id of the place. Then the line does, too.</param>
    public static string ForRecruit(GameContent content, UnitDef unit, FactionDef? people, FactionDef owner, string where)
    {
        string? race = unit.Race ?? (unit.Role == UnitRole.Champion ? people?.LeadingRace : null);
        string[] lines =
        [
            .. content.RecruitWords.Values.Where(Fits).GroupBy(WeightOf).MaxBy(same => same.Key)?
                .OrderBy(words => words.Id, StringComparer.Ordinal).SelectMany(words => words.Lines) ?? [],
        ];
        return OneOf(lines, $"words-{where}-{unit.Id}");

        bool Fits(RecruitWordsDef words) =>
            words.Lines.Count > 0
            && (words.Roles is null || words.Roles.Contains(unit.Role))
            && (words.Units is null || IsNamed(content, words.Units, unit.Id))
            && (words.Races is null || (race is not null && words.Races.Contains(race)))
            && (words.Cultures is null || (people is not null && words.Cultures.Contains(people.Culture)))
            && (words.Elements is null || (people is not null && HasAll(content.Faiths[people.Faith].Elements, words.Elements)))
            && (words.Grip is null || words.Grip == unit.GripFor(owner));

        static int WeightOf(RecruitWordsDef words) =>
            (words.Cultures is null ? 0 : CultureCounts) + (words.Races is null ? 0 : RaceCounts) + (words.Elements is null ? 0 : ElementsCount)
            + (words.Units is null ? 0 : RecruitCounts) + (words.Roles is null ? 0 : RoleCounts);

        static bool HasAll(IReadOnlyList<string> faith, IReadOnlyList<string> wanted) =>
            wanted.GroupBy(element => element).All(element => faith.Count(own => own == element.Key) >= element.Count());
    }

    /// <summary>Whether a list of units is about this one. A conventional type stands for the versions that all races have of it, and for all their forms.</summary>
    public static bool IsNamed(GameContent content, IReadOnlyList<string> units, string unit) =>
        units.Contains(unit) || (content.Units.GetValueOrDefault(unit)?.Type is { } type && units.Contains(type));

    /// <summary>
    /// All themes that fit those who hold a place, the best one first and equals in the order of their ids. If one has no line for a
    /// moment, the next one speaks.
    /// </summary>
    /// <param name="place">Id of the <see cref="PlaceDef"/>.</param>
    /// <param name="name">What the place is called on the map.</param>
    /// <param name="unit">The first squad there. Null for nobody.</param>
    public static IReadOnlyList<ThemeDef> Fitting(GameContent content, string place, string name, string? unit) =>
    [
        .. content.Themes.Values
            .Where(theme => theme.Places?.Contains(place) != false && (theme.Home is null || theme.Home == name)
                && (theme.Units is null || (unit is not null && IsNamed(content, theme.Units, unit))))
            .OrderByDescending(WeightOf).ThenBy(theme => theme.Id, StringComparer.Ordinal),
    ];

    /// <summary>The best of them. There are several if they fit equally well.</summary>
    public static IReadOnlyList<ThemeDef> Best(GameContent content, string place, string name, string? unit) =>
        Fitting(content, place, name, unit) is [var first, ..] all ? [.. all.TakeWhile(theme => WeightOf(theme) == WeightOf(first))] : [];

    /// <summary>
    /// The theme of those who have just come to a place, for it to remember. Where several fit equally well, chance decides, with dice
    /// that nothing else uses.
    /// </summary>
    /// <returns>The id of a <see cref="ThemeDef"/>, or null.</returns>
    public static string? Draw(GameContent content, CampaignState state, Site site)
    {
        IReadOnlyList<ThemeDef> best = MomentAt(content, site) is null ? [] : Best(content, site.Place, site.Name, FirstAt(content, site));
        return best.Count == 0 ? null : best[best.Count == 1 ? 0 : Rng.ForPurpose(state.Seed, $"folk-{site.Id}", state.Turn).Next(best.Count)].Id;
    }

    /// <summary>Those groups of a lair of whom a band can be: all who are of the same theme as its inhabitants. Every group if none is.</summary>
    internal static IReadOnlyList<IReadOnlyList<SquadSpec>> KinOf(GameContent content, Site lair)
    {
        IReadOnlyList<IReadOnlyList<SquadSpec>> groups = content.Places[lair.Place].Groups;
        IReadOnlyList<SquadSpec>[] kin = [.. groups.Where(group => OfBandFrom(content, lair, group[0].Unit) is not null)];
        return kin.Length > 0 ? kin : groups;
    }

    /// <summary>
    /// What a band remembers that sets out from a lair: the theme of its inhabitants, if somebody of that theme leads the band. A map can
    /// put others into a lair than those who usually live there. Then the band says itself who it is.
    /// </summary>
    /// <param name="unit">Its first squad.</param>
    /// <returns>The id of a <see cref="ThemeDef"/>, or null.</returns>
    internal static string? OfBandFrom(GameContent content, Site lair, string unit) =>
        Of(content, lair) is { } folk && Best(content, lair.Place, lair.Name, unit).Contains(folk) ? folk.Id : null;

    /// <summary>All themes that can speak for those at a place, the one that it remembers first.</summary>
    private static IEnumerable<ThemeDef> AllAt(GameContent content, Site site) =>
        WithFirst(content, site.Folk, Fitting(content, site.Place, site.Name, FirstAt(content, site)));

    /// <summary>
    /// The same for a band. Nobody knows any more where one without a memory has come from, so a theme for those squads anywhere is
    /// better than one for a certain place, and it never is the only place of its name.
    /// </summary>
    private static IEnumerable<ThemeDef> AllIn(GameContent content, Army band) =>
        WithFirst(content, band.Folk, content.Themes.Values
            .Where(theme => theme.IsForAnybody || (theme is { Home: null, Units: { } units } && band.Squads is [var first, ..] && IsNamed(content, units, first.Unit)))
            .OrderBy(theme => theme.IsForAnybody).ThenBy(theme => theme.Places is not null).ThenBy(theme => theme.Id, StringComparer.Ordinal));

    private static IEnumerable<ThemeDef> WithFirst(GameContent content, string? folk, IEnumerable<ThemeDef> themes) =>
        folk is not null && content.Themes.TryGetValue(folk, out ThemeDef? known) ? themes.Where(theme => theme != known).Prepend(known) : themes;

    /// <summary>Who says who all of them are: the first who defends the place. For an empty lair it is the first of those who usually live there.</summary>
    private static string? FirstAt(GameContent content, Site site) =>
        site.Defenders() is [var first, ..] ? first.Unit : FirstOf(content.Places[site.Place].Guards);

    private static string? FirstOf(IReadOnlyList<SquadSpec> group) => group is [var first, ..] ? first.Unit : null;

    private static int WeightOf(ThemeDef theme) =>
        (theme.Home is null ? 0 : HomeCounts) + (theme.Places is null ? 0 : PlaceCounts) + (theme.Units is null ? 0 : UnitCounts);

    private static string LineOf(IEnumerable<ThemeDef> themes, Moment moment, string purpose) =>
        OneOf(themes.Select(theme => theme.LinesFor(moment)).FirstOrDefault(lines => lines.Count > 0) ?? [], purpose);

    /// <summary>Without the seed of the game. A player's view has another one, and must neither tell the real one nor say something else.</summary>
    private static string OneOf(IReadOnlyList<string> lines, string purpose) =>
        lines.Count == 0 ? string.Empty : lines[lines.Count == 1 ? 0 : Rng.ForPurpose(0, purpose).Next(lines.Count)];
}
