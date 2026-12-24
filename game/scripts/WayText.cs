using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>The way to a building that cannot begin yet, in words: what comes first, and all that it takes.</summary>
internal static class WayText
{
    /// <summary>
    /// What to build next on the way to a building: the first that can begin now, or the building itself if nothing else is missing.
    /// While nothing can begin, it is whatever stands first of all that is under way.
    /// </summary>
    /// <param name="goal">One that does not stand in the town yet.</param>
    public static BuildingDef Next(PlayerView campaign, Site town, BuildingDef goal)
    {
        IReadOnlyList<BuildingDef> way = campaign.Content.NeededFor(goal, town.Buildings);
        return way.FirstOrDefault(step => WorkOn(town, step) is null && campaign.Content.LacksOf(step, town.Buildings).Count == 0)
            ?? way.Where(step => WorkOn(town, step) is not null).MinBy(step => WorkOn(town, step)!.Stands) ?? way[0];
    }

    /// <summary>For the card of a building that has to wait: what comes before it, and for how long if that is under way.</summary>
    public static string First(PlayerView campaign, Site town, BuildingDef goal)
    {
        BuildingDef next = Next(campaign, town, goal);

        // Cards are narrow, and a line must not end between the number and the word.
        return $"First: {next.Name}{(WorkOn(town, next) is { } work ? $" ({ConstructionText.Turns(campaign.TurnsLeft(work)).Replace(' ', '\u00a0')})" : string.Empty)}";
    }

    /// <summary>
    /// For the explanation of a building that has to wait: what the whole way takes, every step of it with its price and its turns,
    /// and what all of them use up every turn once they stand. One line each.
    /// </summary>
    public static string Explain(PlayerView campaign, Site town, BuildingDef goal)
    {
        IReadOnlyList<BuildingDef> way = campaign.Content.NeededFor(goal, town.Buildings);
        int price = way.Where(step => WorkOn(town, step) is null).Sum(step => step.Price);
        Goods upkeep = Goods.Sum(way.Select(step => step.Needs));
        string[] lines =
        [
            $"What it takes: {EffectText.Gold(price)} gold, at least {ConstructionText.Turns(TurnsFor(campaign, town, way))}",
            .. way.Select(step => $"{step.Name}: {ConstructionText.LeftOf(campaign, town, step) ?? ConstructionText.CostOf(step.Price, step.Turns)}"),
        ];
        return string.Join('\n', upkeep == default ? lines : [.. lines, $"Upkeep: {EffectText.Amounts(0, upkeep)} per turn"]);
    }

    /// <summary>How long all of it takes for somebody who always has the gold: each step begins as soon as it can, and several can be under way at once.</summary>
    private static int TurnsFor(PlayerView campaign, Site town, IReadOnlyList<BuildingDef> way)
    {
        HashSet<string> standing = [.. town.Buildings];
        Dictionary<string, int> stands = way.Where(step => WorkOn(town, step) is not null).ToDictionary(step => step.Id, step => campaign.TurnsLeft(WorkOn(town, step)!));
        int turn = 0;
        while (stands.Count < way.Count)
        {
            foreach (BuildingDef step in way.Where(step => !stands.ContainsKey(step.Id) && campaign.Content.LacksOf(step, standing).Count == 0))
            {
                stands[step.Id] = turn + step.Turns;
            }

            // The way leads somewhere, so there is always something that comes next.
            turn = stands.Values.Where(end => end > turn).Min();
            standing.UnionWith(stands.Where(step => step.Value <= turn).Select(step => step.Key));
        }

        return stands.Values.Max();
    }

    private static Construction? WorkOn(Site town, BuildingDef building) => town.UnderWay.Find(work => work.Building == building.Id);
}
