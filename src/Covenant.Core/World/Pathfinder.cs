namespace Covenant.Core.World;

public sealed record PathStep(GridPoint Point, int Cost);

/// <param name="Steps">Tiles in travel order, without the starting tile.</param>
public sealed record TravelPath(IReadOnlyList<PathStep> Steps)
{
    public int TotalCost => Steps.Sum(step => step.Cost);

    public GridPoint Destination => Steps[^1].Point;
}

/// <summary>Finds the cheapest ways across the wrapped map.</summary>
public static class Pathfinder
{
    /// <summary>Value of tiles that <see cref="CostsFrom"/> cannot reach.</summary>
    public const int Unreachable = int.MaxValue;

    /// <summary>
    /// Cheapest travel cost from one tile to every tile, by tile index. Whoever does not need all of them asks a
    /// <see cref="TravelField"/>, which is faster.
    /// </summary>
    /// <param name="obstacles">Tiles held by others, for example. They can be entered, but the way ends there.</param>
    /// <param name="limit">Tiles that cost more than this count as unreachable. The fewer are left, the faster it is.</param>
    public static int[] CostsFrom(WorldMap map, GridPoint start, IEnumerable<GridPoint>? obstacles = null, int limit = Unreachable) =>
        new TravelField(map, start, obstacles, limit).All();

    /// <summary>
    /// Cheapest travel cost from every tile to one tile, by tile index. Nobody sets out from where nobody can stand, so such
    /// tiles count as unreachable.
    /// </summary>
    /// <param name="limit">Tiles from which it costs more than this count as unreachable.</param>
    public static int[] CostsTo(WorldMap map, GridPoint goal, int limit = Unreachable) => new TravelField(map, goal, limit: limit, isBackwards: true).All();

    /// <summary>The cheapest way from one tile to another. Whoever asks for several from the same tile asks a <see cref="TravelField"/>.</summary>
    /// <param name="obstacles">Tiles that nobody can pass, such as those held by others. The destination does not count.</param>
    /// <returns>Null when there is no way, or when it would be empty.</returns>
    public static TravelPath? Find(WorldMap map, GridPoint from, GridPoint to, IEnumerable<GridPoint>? obstacles = null) =>
        new TravelField(map, from, obstacles).PathTo(to);
}
