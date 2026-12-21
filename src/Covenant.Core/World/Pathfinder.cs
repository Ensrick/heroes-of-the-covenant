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

    /// <summary>Cheapest travel cost from one tile to every tile, by tile index.</summary>
    /// <param name="obstacles">Tiles held by others, for example. They can be entered, but the way ends there.</param>
    /// <param name="limit">Tiles that cost more than this count as unreachable. The fewer are left, the faster it is.</param>
    public static int[] CostsFrom(WorldMap map, GridPoint start, IEnumerable<GridPoint>? obstacles = null, int limit = Unreachable)
    {
        Torus grid = map.Grid;
        int origin = grid.IndexOf(start);
        bool[] isObstacle = new bool[grid.Count];
        foreach (GridPoint tile in obstacles ?? [])
        {
            isObstacle[grid.IndexOf(tile)] = true;
        }

        isObstacle[origin] = false;
        int[] costs = new int[grid.Count];
        Array.Fill(costs, Unreachable);
        costs[origin] = 0;
        OpenTiles open = new(grid.Count, map.MostExpensiveStep);
        open.Add(origin, 0);
        while (open.TryTake(out int tile))
        {
            if (isObstacle[tile])
            {
                continue;
            }

            ReadOnlySpan<int> around = grid.NeighboursOf(tile);
            for (int direction = 0; direction < around.Length; direction++)
            {
                int next = around[direction];
                int cost = costs[tile] + map.StepCost(next, direction);
                if (cost >= costs[next] || cost > limit || !map.CanStep(around, direction))
                {
                    continue;
                }

                if (costs[next] != Unreachable)
                {
                    open.Remove(next, costs[next]);
                }

                costs[next] = cost;
                open.Add(next, cost);
            }
        }

        return costs;
    }

    /// <summary>
    /// Cheapest travel cost from every tile to one tile, by tile index. The way there can cost more or less than the way back,
    /// because every step costs what the tile that it enters costs. Nobody sets out from where nobody can stand, so such tiles
    /// count as unreachable.
    /// </summary>
    /// <param name="limit">Tiles from which it costs more than this count as unreachable.</param>
    public static int[] CostsTo(WorldMap map, GridPoint goal, int limit = Unreachable)
    {
        Torus grid = map.Grid;
        int[] costs = new int[grid.Count];
        Array.Fill(costs, Unreachable);
        costs[grid.IndexOf(goal)] = 0;
        OpenTiles open = new(grid.Count, map.MostExpensiveStep);
        open.Add(grid.IndexOf(goal), 0);
        while (open.TryTake(out int tile))
        {
            // A step from a neighbour onto this tile is as long as the step back, and possible whenever that one is.
            ReadOnlySpan<int> around = grid.NeighboursOf(tile);
            for (int direction = 0; direction < around.Length; direction++)
            {
                int previous = around[direction];
                int cost = costs[tile] + map.StepCost(tile, direction);
                if (cost >= costs[previous] || cost > limit || !map.CanStep(around, direction))
                {
                    continue;
                }

                if (costs[previous] != Unreachable)
                {
                    open.Remove(previous, costs[previous]);
                }

                costs[previous] = cost;
                open.Add(previous, cost);
            }
        }

        return costs;
    }

    /// <summary>A* from one tile to another.</summary>
    /// <param name="isBlocked">Extra obstacles, such as tiles held by others. The destination is never tested.</param>
    /// <returns>The cheapest path, or null when there is none or it would be empty.</returns>
    public static TravelPath? Find(WorldMap map, GridPoint from, GridPoint to, Func<GridPoint, bool>? isBlocked = null)
    {
        Torus grid = map.Grid;
        int start = grid.IndexOf(from);
        int goal = grid.IndexOf(to);
        if (start == goal || !map.TerrainAt(to).IsPassable)
        {
            return null;
        }

        int cheapest = CheapestTile(map);
        int[] costSoFar = new int[grid.Count];
        int[] cameFrom = new int[grid.Count];
        bool[] closed = new bool[grid.Count];
        Array.Fill(costSoFar, int.MaxValue);
        costSoFar[start] = 0;

        // The index is part of the priority so that equal paths always resolve the same way.
        PriorityQueue<int, (int Estimate, int Index)> open = new();
        open.Enqueue(start, (0, start));
        while (open.TryDequeue(out int current, out _))
        {
            if (current == goal)
            {
                return Rebuild(grid, cameFrom, costSoFar, start, goal);
            }

            if (closed[current])
            {
                continue;
            }

            closed[current] = true;
            ReadOnlySpan<int> around = grid.NeighboursOf(current);
            for (int direction = 0; direction < around.Length; direction++)
            {
                int next = around[direction];
                int cost = costSoFar[current] + map.StepCost(next, direction);
                if (cost < costSoFar[next] && !closed[next] && map.CanStep(around, direction) && (next == goal || isBlocked?.Invoke(grid.PointAt(next)) != true))
                {
                    costSoFar[next] = cost;
                    cameFrom[next] = current;
                    int estimate = cost + Estimate(grid, grid.PointAt(next), to, cheapest);
                    open.Enqueue(next, (estimate, next));
                }
            }
        }

        return null;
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

    private static int CheapestTile(WorldMap map)
    {
        int cheapest = int.MaxValue;
        for (int index = 0; index < map.Grid.Count; index++)
        {
            int cost = map.TerrainAt(map.Grid.PointAt(index)).MoveCost;
            cheapest = cost > 0 ? Math.Min(cheapest, cost) : cheapest;
        }

        return cheapest;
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
