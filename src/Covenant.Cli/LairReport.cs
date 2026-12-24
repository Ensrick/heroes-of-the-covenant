using System.Diagnostics;
using Covenant.Content;
using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <summary>
/// Looks at whoever guards places that belong to nobody: whether all groups of a place are about equally strong, whether everybody
/// turns up in random worlds, and what lies close to a start. Unlike the other reports it can fail.
/// </summary>
internal sealed class LairReport(GameContent content, int worlds)
{
    /// <returns>Whether nothing is wrong.</returns>
    public bool Print()
    {
        Stopwatch watch = Stopwatch.StartNew();
        PlaceDef[] places = [.. content.Places.Values.Where(place => place.Guards.Count > 0).OrderBy(place => place.Kind).ThenBy(place => place.Tier).ThenBy(place => place.Id, StringComparer.Ordinal)];
        Console.WriteLine($"What the usual guards of a place are worth on the first turn, and after turn {LairChecks.LastTurn} with those who have joined them, how many squads can live there in the end, and what all other groups are worth in percent of the usual ones. Groups are separated by a line, and a number stands for so many squads.");
        foreach (PlaceDef place in places)
        {
            int usual = LairChecks.WorthOf(content, place.Guards);
            Console.WriteLine($"{place.Id,-28}{place.Kind.ToString().ToLowerInvariant(),-9}{place.Tier}{usual,7}{LairChecks.WorthInTheEnd(content, place),7}{LairChecks.MostIn(content, place),4}  "
                + string.Join(" | ", (place.OtherGuards ?? []).Select(other => $"{LairChecks.WorthOf(content, other) * 100 / Math.Max(1, usual)}% {Short(other)}").Prepend(Short(place.Guards)))
                + (place.SendsBands ? string.Empty : "; no bands set out"));
        }

        IReadOnlyList<MapFile> maps = LairChecks.Worlds(content, worlds);
        IReadOnlyList<LairChecks.Start> starts = LairChecks.StartsOf(content, maps);
        Dictionary<string, int> near = starts.SelectMany(start => start.Near.SelectMany(place => place.Site.Guards.Select(squad => squad.Unit)).Distinct()).CountBy(unit => unit).ToDictionary();
        Console.WriteLine();
        Console.WriteLine($"Whom somebody meets who begins, in {maps.Count} random worlds with {starts.Count} starts: how many of 100 starts have the unit within {LairChecks.Turns} turns of marching on the first turn, and which places it can hold.");
        foreach (IGrouping<string, PlaceDef> unit in places.SelectMany(place => LairChecks.GroupsOf(place).SelectMany(group => group).Select(squad => squad.Unit).Distinct().Select(unit => (unit, place)))
            .GroupBy(pair => pair.unit, pair => pair.place).OrderByDescending(unit => near.GetValueOrDefault(unit.Key)).ThenBy(unit => unit.Key, StringComparer.Ordinal))
        {
            Console.WriteLine($"{unit.Key,-28}{100.0 * near.GetValueOrDefault(unit.Key) / Math.Max(1, starts.Count),4:F0}  {string.Join(", ", unit.Select(place => place.Id))}");
        }

        string[] problems = [.. LairChecks.OfGroups(content), .. LairChecks.OfGrowth(content), .. LairChecks.OfWorlds(content, maps), .. LairChecks.OfStarts(starts)];
        Console.WriteLine();
        Console.WriteLine(problems.Length == 0 ? "Nothing is wrong." : "What is wrong:");
        foreach (string problem in problems)
        {
            Console.WriteLine(problem);
        }

        Console.WriteLine($"Looked at in {watch.Elapsed.TotalSeconds:F0} s.");
        RoomProbe.Run(content, 120, 5000);
        RoomProbe.Run(content, 120, 90000);
        return problems.Length == 0;
    }

    /// <summary>The units without the name of the open set, like "2 wolf, marsh:reed-boar".</summary>
    private static string Short(IEnumerable<SquadSpec> group) => string.Join(", ", group.CountBy(squad => (squad.Unit.StartsWith("base:", StringComparison.Ordinal) ? squad.Unit["base:".Length..] : squad.Unit) + (squad.Level > 1 ? $" of level {squad.Level}" : string.Empty))
        .Select(squad => squad.Value > 1 ? $"{squad.Value} {squad.Key}" : squad.Key));
}
