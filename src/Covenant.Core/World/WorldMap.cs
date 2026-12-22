using Covenant.Core.Definitions;

namespace Covenant.Core.World;

/// <summary>Terrain of one world. It does not change during a campaign.</summary>
public sealed class WorldMap
{
    private readonly TerrainDef[] _tiles;
    private readonly int[] _moveCosts;

    public WorldMap(Torus grid, IReadOnlyList<TerrainDef> tiles)
    {
        if (tiles.Count != grid.Count)
        {
            throw new ArgumentException($"A {grid.Width} by {grid.Height} map needs {grid.Count} tiles, not {tiles.Count}.", nameof(tiles));
        }

        Grid = grid;
        _tiles = [.. tiles];
        _moveCosts = Array.ConvertAll(_tiles, terrain => terrain.MoveCost);
        (CheapestTile, MostExpensiveStep) = Extremes();
    }

    /// <summary>The same world with other terrain on some of its tiles.</summary>
    private WorldMap(WorldMap other, IReadOnlyCollection<(int Tile, TerrainDef Terrain)> changes)
    {
        Grid = other.Grid;
        _tiles = [.. other._tiles];
        _moveCosts = [.. other._moveCosts];
        foreach ((int tile, TerrainDef terrain) in changes)
        {
            (_tiles[tile], _moveCosts[tile]) = (terrain, terrain.MoveCost);
        }

        (CheapestTile, MostExpensiveStep) = Extremes();
    }

    public Torus Grid { get; }

    /// <summary>No step on this map costs more than this.</summary>
    public int MostExpensiveStep { get; }

    /// <summary>What a straight step onto the cheapest passable tile of this map costs.</summary>
    internal int CheapestTile { get; }

    public TerrainDef TerrainAt(GridPoint point) => _tiles[Grid.IndexOf(point)];

    /// <param name="tile">Its number, see <see cref="Torus.IndexOf"/>.</param>
    internal TerrainDef TerrainAt(int tile) => _tiles[tile];

    /// <summary>This map with other terrain on some of its tiles. This one stays as it is.</summary>
    internal WorldMap With(IReadOnlyCollection<(int Tile, TerrainDef Terrain)> changes) => new(this, changes);

    /// <param name="direction">One of the <see cref="Torus.Directions"/>.</param>
    public bool CanStep(GridPoint from, GridPoint direction) => CanStep(Grid.NeighboursOf(Grid.IndexOf(from)), Torus.Directions.IndexOf(direction));

    /// <summary>A diagonal step may not cut the corner of an impassable tile.</summary>
    /// <param name="around">See <see cref="Torus.NeighboursOf"/>.</param>
    /// <param name="direction">Number of one of the <see cref="Torus.Directions"/>.</param>
    internal bool CanStep(ReadOnlySpan<int> around, int direction)
    {
        const int Straight = Torus.StraightDirections;
        return _moveCosts[around[direction]] > 0
            && (direction < Straight || (_moveCosts[around[direction - Straight]] > 0 && _moveCosts[around[(direction + 1) % Straight]] > 0));
    }

    /// <summary>What it costs to step onto a tile, if that is possible.</summary>
    /// <param name="direction">Number of one of the <see cref="Torus.Directions"/>.</param>
    internal int StepCost(int onto, int direction) =>
        _moveCosts[onto] * (direction < Torus.StraightDirections ? Torus.StraightStep : Torus.DiagonalStep) / Torus.StraightStep;

    /// <summary>All tiles that can be walked to, including the start.</summary>
    public HashSet<GridPoint> ReachableFrom(GridPoint start)
    {
        HashSet<GridPoint> found = [start];
        Queue<GridPoint> open = new(found);
        while (open.TryDequeue(out GridPoint point))
        {
            foreach (GridPoint direction in Torus.Directions)
            {
                if (CanStep(point, direction) && found.Add(Grid.Offset(point, direction)))
                {
                    open.Enqueue(Grid.Offset(point, direction));
                }
            }
        }

        return found;
    }

    private (int CheapestTile, int MostExpensiveStep) Extremes()
    {
        (int least, int most) = (int.MaxValue, 0);
        foreach (int cost in _moveCosts)
        {
            least = cost > 0 && cost < least ? cost : least;
            most = Math.Max(most, cost);
        }

        return (least, most * Torus.DiagonalStep / Torus.StraightStep);
    }
}
