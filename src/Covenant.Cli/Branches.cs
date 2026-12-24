using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <summary>Helps reports to compare races that are only there under some faiths or in some cultures with all others.</summary>
internal static class Branches
{
    /// <summary>A line about the races of a report that stand in for others, or nothing if there are none.</summary>
    public static IEnumerable<string> About(GameContent content)
    {
        string[] names = [.. Of(content).Select(race => content.Races[race].Name)];
        return names.Length == 0 ? [] : [$"Only there under some faiths{(content.HasRacesOfCultures() ? " or in some cultures" : string.Empty)}, and measured like all others: {string.Join(", ", names)}."];
    }

    /// <summary>The ids of all races that stand in for others, in order.</summary>
    public static IEnumerable<string> Of(GameContent content) => content.Races.Keys.Except(content.Families()).Order(StringComparer.Ordinal);

    /// <summary>
    /// The same people with a faith and a culture that have these races. They keep their own if no others have more of them, and
    /// change their culture only if no faith alone helps as much.
    /// </summary>
    public static FactionDef Under(GameContent content, FactionDef people, IReadOnlyList<string> races)
    {
        FaithDef[] faiths = [.. content.Faiths.Values.OrderBy(faith => faith.Id != people.Faith).ThenBy(faith => faith.Id, StringComparer.Ordinal)];
        (CultureDef culture, FaithDef faith) = content.Cultures.Values.OrderBy(culture => culture.Id != people.Culture).ThenBy(culture => culture.Id, StringComparer.Ordinal)
            .SelectMany(_ => faiths, (culture, faith) => (culture, faith))
            .MaxBy(home => content.RacesFor(home.faith, home.culture).Count(races.Contains));
        return people with { Faith = faith.Id, Culture = culture.Id };
    }
}
