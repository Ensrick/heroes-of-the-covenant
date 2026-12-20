using Covenant.Core.Definitions;

namespace Covenant.Core.World;

/// <summary>Terrain of one world. It does not change during a campaign.</summary>
public sealed class WorldMap
{
    private readonly TerrainDef[] _tiles;

    public WorldMap(Torus grid, IReadOnlyList<TerrainDef> tiles)
    {
        if (tiles.Count != grid.Count)
        {
            throw new ArgumentException($"A {grid.Width} by {grid.Height} map needs {grid.Count} tiles, not {tiles.Count}.", nameof(tiles));
        }

        Grid = grid;
        _tiles = [.. tiles];
    }

    public Torus Grid { get; }

    public TerrainDef TerrainAt(GridPoint point) => _tiles[Grid.IndexOf(point)];

    /// <summary>A diagonal step may not cut the corner of an impassable tile.</summary>
    public bool CanStep(GridPoint from, GridPoint direction) =>
        TerrainAt(Grid.Offset(from, direction)).IsPassable
        && TerrainAt(Grid.Offset(from, direction with { Y = 0 })).IsPassable
        && TerrainAt(Grid.Offset(from, direction with { X = 0 })).IsPassable;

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
}
