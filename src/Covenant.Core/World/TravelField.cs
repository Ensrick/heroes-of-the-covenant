namespace Covenant.Core.World;

/// <summary>
/// What it costs to travel from one tile to all others. The search goes outwards from there, the cheapest tiles first, and only
/// as far as somebody asks: a world is large, and most questions are about what is close.
/// </summary>
public sealed class TravelField
{
    private readonly WorldMap _map;
    private readonly int _limit;
    private readonly bool _isBackwards;
    private readonly bool[] _isObstacle;
    private readonly int[] _costs;
    private readonly OpenTiles _open;

    /// <summary>The tiles that the search has passed, in that order.</summary>
    private readonly int[] _passed;
    private int _count;

    /// <summary>What the last of them costs. Nothing that costs as little can change any more.</summary>
    private int _reached;

    /// <param name="obstacles">Tiles held by others, for example. They can be entered, but the way ends there.</param>
    /// <param name="limit">Tiles that cost more than this count as unreachable.</param>
    /// <param name="isBackwards">
    /// Whether to go from all others to that tile. The way there can cost more or less than the way back, because every step
    /// costs what the tile that it enters costs.
    /// </param>
    public TravelField(WorldMap map, GridPoint from, IEnumerable<GridPoint>? obstacles = null, int limit = Pathfinder.Unreachable, bool isBackwards = false)
    {
        Torus grid = map.Grid;
        int origin = grid.IndexOf(from);
        (_map, _limit, _isBackwards) = (map, limit, isBackwards);
        _isObstacle = new bool[grid.Count];
        foreach (GridPoint tile in obstacles ?? [])
        {
            _isObstacle[grid.IndexOf(tile)] = true;
        }

        _isObstacle[origin] = false;
        _costs = GC.AllocateUninitializedArray<int>(grid.Count);
        Array.Fill(_costs, Pathfinder.Unreachable);
        _costs[origin] = 0;
        _passed = GC.AllocateUninitializedArray<int>(grid.Count);
        _open = new OpenTiles(grid.Count, map.MostExpensiveStep);
        _open.Add(origin, 0);
    }

    /// <returns><see cref="Pathfinder.Unreachable"/> when there is no way.</returns>
    public int CostOf(GridPoint tile)
    {
        IsWithin(tile, Pathfinder.Unreachable - 1);
        return _costs[_map.Grid.IndexOf(tile)];
    }

    /// <summary>Whether there is a way to a tile that costs no more than this. Much faster than <see cref="CostOf"/> when it is far away.</summary>
    public bool IsWithin(GridPoint tile, int cost)
    {
        int index = _map.Grid.IndexOf(tile);
        while (_costs[index] > _reached && _reached <= cost && GoOn())
        {
        }

        return _costs[index] <= cost;
    }

    /// <summary>All tiles that can be reached, by their numbers, with what they cost. The cheapest come first.</summary>
    public IEnumerable<(int Tile, int Cost)> Outwards()
    {
        for (int index = 0; index < _count || GoOn(); index++)
        {
            yield return (_passed[index], _costs[_passed[index]]);
        }
    }

    /// <summary>Those that can be reached, the cheapest first. Among equals the order stays.</summary>
    public IEnumerable<(T Item, int Cost)> Closest<T>(IEnumerable<T> items, Func<T, GridPoint> positionOf)
    {
        List<(T Item, int Tile)> left = [.. items.Select(item => (item, _map.Grid.IndexOf(positionOf(item))))];
        HashSet<int> wanted = [.. left.Select(item => item.Tile)];
        while (left.Count > 0)
        {
            int cost = left.Min(item => _costs[item.Tile]);
            while (cost > _reached && GoOn())
            {
                cost = wanted.Contains(_passed[_count - 1]) ? _reached : cost;
            }

            if (cost == Pathfinder.Unreachable)
            {
                yield break;
            }

            foreach ((T item, int _) in left.FindAll(item => _costs[item.Tile] == cost))
            {
                yield return (item, cost);
            }

            left.RemoveAll(item => _costs[item.Tile] == cost);
        }
    }

    /// <summary>What every tile costs, by its number.</summary>
    internal int[] All()
    {
        while (GoOn())
        {
        }

        return _costs;
    }

    /// <returns>False when there is nothing left to reach.</returns>
    private bool GoOn()
    {
        if (!_open.TryTake(out int tile))
        {
            return false;
        }

        _reached = _costs[tile];
        _passed[_count++] = tile;
        if (_isObstacle[tile])
        {
            return true;
        }

        // A step from a neighbour onto this tile is as long as the step back, and possible whenever that one is.
        ReadOnlySpan<int> around = _map.Grid.NeighboursOf(tile);
        for (int direction = 0; direction < around.Length; direction++)
        {
            int next = around[direction];
            int cost = _reached + _map.StepCost(_isBackwards ? tile : next, direction);
            if (cost >= _costs[next] || cost > _limit || !_map.CanStep(around, direction))
            {
                continue;
            }

            if (_costs[next] != Pathfinder.Unreachable)
            {
                _open.Remove(next, _costs[next]);
            }

            _costs[next] = cost;
            _open.Add(next, cost);
        }

        return true;
    }
}
