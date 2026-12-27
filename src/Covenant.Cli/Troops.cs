using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <summary>The types of troops that every people has, as they are in the unit files. The version of a race is the same for all reports but those about races.</summary>
internal static class Troops
{
    /// <summary>Against these everybody is measured, the cheapest first. Elite squads are not among them, so a new one changes no number of the others.</summary>
    public static IEnumerable<UnitDef> Ordinary(GameContent content) => All(content).Where(unit => !unit.Elite);

    /// <summary>The few and dear ones on top of them, in the same order.</summary>
    public static IEnumerable<UnitDef> Elite(GameContent content) => All(content).Where(unit => unit.Elite);

    /// <summary>The same with other numbers for some of them, like "base:archer.ranged.attack=200,price=100", see <see cref="Numbers.With"/>.</summary>
    /// <param name="options">Whatever does not begin with one of them is left alone.</param>
    public static UnitDef[] WithNumbers(IEnumerable<UnitDef> troops, IReadOnlyList<string> options) =>
        [.. troops.Select(unit => options.Where(option => option.StartsWith($"{unit.Id}.", StringComparison.Ordinal)).Aggregate(unit, (changed, option) => Numbers.With(changed, option[(unit.Id.Length + 1)..])))];

    private static IEnumerable<UnitDef> All(GameContent content) => content.Units.Values
        .Where(unit => unit.Conventional && (unit.Race is null || content.Races[unit.Race].Traits is null)).OrderBy(unit => unit.Price).ThenBy(unit => unit.Id, StringComparer.Ordinal);
}
