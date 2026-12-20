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
    /// <param name="isBlocked">Extra obstacles, such as tiles held by others. They can be entered, but the way ends there.</param>
    /// <param name="limit">Tiles that cost more than this count as unreachable. The fewer are left, the faster it is.</param>
    public static int[] CostsFrom(WorldMap map, GridPoint start, Func<GridPoint, bool>? isBlocked = null, int limit = Unreachable)
    {
        Torus grid = map.Grid;
        int[] costs = new int[grid.Count];
        Array.Fill(costs, Unreachable);
        costs[grid.IndexOf(start)] = 0;
        PriorityQueue<int, (int Cost, int Index)> open = new();
        open.Enqueue(grid.IndexOf(start), (0, grid.IndexOf(start)));
        while (open.TryDequeue(out int current, out (int Cost, int Index) entry))
        {
            if (entry.Cost > costs[current])
            {
                continue;
            }

            GridPoint point = grid.PointAt(current);
            if (point != start && isBlocked?.Invoke(point) == true)
            {
                continue;
            }

            foreach (GridPoint direction in Torus.Directions)
            {
                GridPoint next = grid.Offset(point, direction);
                int index = grid.IndexOf(next);
                int cost = entry.Cost + StepCost(map, next, direction);

                // Whether the step is possible takes longest to find out, so that comes last.
                if (cost < costs[index] && cost <= limit && map.CanStep(point, direction))
                {
                    costs[index] = cost;
                    open.Enqueue(index, (cost, index));
                }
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
            GridPoint point = grid.PointAt(current);
            foreach (GridPoint direction in Torus.Directions)
            {
                GridPoint next = grid.Offset(point, direction);
                int index = grid.IndexOf(next);
                int cost = costSoFar[current] + StepCost(map, next, direction);
                if (cost < costSoFar[index] && !closed[index] && map.CanStep(point, direction) && (index == goal || isBlocked?.Invoke(next) != true))
                {
                    costSoFar[index] = cost;
                    cameFrom[index] = current;
                    int estimate = cost + Estimate(grid, next, to, cheapest);
                    open.Enqueue(index, (estimate, index));
                }
            }
        }

        return null;
    }

    private static int StepCost(WorldMap map, GridPoint onto, GridPoint direction)
    {
        int length = direction.X != 0 && direction.Y != 0 ? Torus.DiagonalStep : Torus.StraightStep;
        return map.TerrainAt(onto).MoveCost * length / Torus.StraightStep;
    }

    /// <summary>Rounds like <see cref="StepCost"/>, so it never overestimates.</summary>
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
