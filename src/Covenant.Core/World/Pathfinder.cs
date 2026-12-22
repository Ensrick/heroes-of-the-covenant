using System.Buffers;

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

    /// <summary>A* from one tile to another.</summary>
    /// <param name="obstacles">Tiles that nobody can pass, such as those held by others. The destination does not count.</param>
    /// <returns>The cheapest path, or null when there is none or it would be empty.</returns>
    public static TravelPath? Find(WorldMap map, GridPoint from, GridPoint to, IEnumerable<GridPoint>? obstacles = null)
    {
        Torus grid = map.Grid;
        int start = grid.IndexOf(from);
        int goal = grid.IndexOf(to);
        if (start == goal || !map.TerrainAt(goal).IsPassable)
        {
            return null;
        }

        // Most ways are short, so new memory for the whole world would take longer than the search itself.
        int[] costSoFar = ArrayPool<int>.Shared.Rent(grid.Count);
        int[] cameFrom = ArrayPool<int>.Shared.Rent(grid.Count);
        bool[] isClosed = ArrayPool<bool>.Shared.Rent(grid.Count);
        Array.Fill(costSoFar, Unreachable, 0, grid.Count);
        Array.Clear(isClosed, 0, grid.Count);
        foreach (GridPoint tile in obstacles ?? [])
        {
            isClosed[grid.IndexOf(tile)] = true;
        }

        isClosed[start] = isClosed[goal] = false;
        TravelPath? path = Search(map, start, goal, costSoFar, cameFrom, isClosed) ? Rebuild(grid, cameFrom, costSoFar, start, goal) : null;
        ArrayPool<int>.Shared.Return(costSoFar);
        ArrayPool<int>.Shared.Return(cameFrom);
        ArrayPool<bool>.Shared.Return(isClosed);
        return path;
    }

    /// <returns>Whether there is a way. Then the arrays tell which one.</returns>
    private static bool Search(WorldMap map, int start, int goal, int[] costSoFar, int[] cameFrom, bool[] isClosed)
    {
        Torus grid = map.Grid;
        GridPoint to = grid.PointAt(goal);
        costSoFar[start] = 0;

        // The index is part of the priority so that equal paths always resolve the same way.
        PriorityQueue<int, long> open = new();
        open.Enqueue(start, PriorityOf(0, start));
        while (open.TryDequeue(out int current, out _))
        {
            if (current == goal)
            {
                return true;
            }

            if (isClosed[current])
            {
                continue;
            }

            isClosed[current] = true;
            ReadOnlySpan<int> around = grid.NeighboursOf(current);
            for (int direction = 0; direction < around.Length; direction++)
            {
                int next = around[direction];
                int cost = costSoFar[current] + map.StepCost(next, direction);
                if (cost < costSoFar[next] && !isClosed[next] && map.CanStep(around, direction))
                {
                    costSoFar[next] = cost;
                    cameFrom[next] = current;
                    open.Enqueue(next, PriorityOf(cost + Estimate(grid, grid.PointAt(next), to, map.CheapestTile), next));
                }
            }
        }

        return false;

        static long PriorityOf(int estimate, int index) => ((long)estimate << 32) | (uint)index;
    }

    /// <summary>Rounds like <see cref="WorldMap.StepCost"/>, so it never overestimates.</summary>
    private static int Estimate(Torus grid, GridPoint from, GridPoint to, int cheapest)
    {
        GridPoint delta = grid.Delta(from, to);
        int x = Math.Abs(delta.X);
        int y = Math.Abs(delta.Y);
        int diagonal = Math.Min(x, y);
        return (diagonal * (cheapest * Torus.DiagonalStep / Torus.StraightStep)) + ((Math.Max(x, y) - diagonal) * cheapest);
    }

    private static TravelPath Rebuild(Torus grid, int[] cameFrom, int[] costSoFar, int start, int goal)
    {
        List<PathStep> steps = [];
        for (int index = goal; index != start; index = cameFrom[index])
        {
            steps.Add(new PathStep(grid.PointAt(index), costSoFar[index] - costSoFar[cameFrom[index]]));
        }

        steps.Reverse();
        return new TravelPath(steps);
    }
}
