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

    /// <summary>
    /// The same units without those that have all numbers of an earlier one of the same race and type, like a form that only has a
    /// name of its own. They would fight the same battles once more.
    /// </summary>
    /// <param name="about">A line that says whom it is about, or nothing if there is nobody.</param>
    public static UnitDef[] WithoutEquals(IReadOnlyList<UnitDef> units, out string[] about)
    {
        List<UnitDef> different = [];
        List<string> equal = [];
        foreach (UnitDef unit in units)
        {
            if (unit.Race is not null && different.Find(other => (other.Race, other.Type) == (unit.Race, unit.Type) && other.FightsLike(unit)) is { } same)
            {
                equal.Add($"{unit.Id} like {same.Id}");
            }
            else
            {
                different.Add(unit);
            }
        }

        about = equal.Count == 0 ? [] : [$"Measured once, because their numbers are the same: {string.Join(", ", equal)}."];
        return [.. different];
    }

    /// <summary>The ids of all races that stand in for others, in order.</summary>
    public static IEnumerable<string> Of(GameContent content) => content.Races.Keys.Except(content.Families()).Order(StringComparer.Ordinal);
}
