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
}
