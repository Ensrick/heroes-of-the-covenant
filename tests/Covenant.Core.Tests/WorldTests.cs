using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;
using FsCheck.Xunit;

namespace Covenant.Core.Tests;

public class WorldTests
{
    private static readonly TerrainDef Grass = new("t:grass", "Grass", 100, "00ff00");
    private static readonly TerrainDef Forest = new("t:forest", "Forest", 150, "008800");
    private static readonly TerrainDef Sea = new("t:sea", "Sea", 0, "0000ff");
    private static readonly Torus Grid = new(20, 14);

    [Property]
    public bool Distance_is_symmetric(short ax, short ay, short bx, short by) =>
        Grid.Distance(new GridPoint(ax, ay), new GridPoint(bx, by)) == Grid.Distance(new GridPoint(bx, by), new GridPoint(ax, ay));

    [Property]
    public bool Distance_does_not_depend_on_where_the_map_is_cut(short ax, short ay, short bx, short by, short dx, short dy) =>
        Grid.Distance(new GridPoint(ax, ay), new GridPoint(bx, by))
        == Grid.Distance(Grid.Wrap(ax + dx, ay + dy), Grid.Wrap(bx + dx, by + dy));

    [Property(MaxTest = 60)]
    public bool The_tiles_within_a_distance_are_all_that_are_so_close(byte x, byte y, byte distance)
    {
        GridPoint centre = Grid.Wrap(x, y);
        return Grid.TilesWithin(centre, 5 * distance).ToHashSet()
            .SetEquals(Enumerable.Range(0, Grid.Count).Select(Grid.PointAt).Where(tile => Grid.Distance(centre, tile) <= 5 * distance));
    }

    [Property]
    public bool Delta_leads_to_the_target(short ax, short ay, short bx, short by)
    {
        GridPoint from = new(ax, ay);
        return Grid.Offset(from, Grid.Delta(from, new GridPoint(bx, by))) == Grid.Wrap(bx, by);
    }

    [Fact]
    public void Paths_take_the_short_way_across_both_seams()
    {
        TravelPath path = Pathfinder.Find(Map(_ => Grass), new GridPoint(1, 1), new GridPoint(18, 12))!;
        Assert.Equal(3, path.Steps.Count);
        Assert.Equal(3 * Torus.DiagonalStep, path.TotalCost);
    }

    /// <summary>Moving a whole world sideways must not change any route's cost.</summary>
    [Property(MaxTest = 60)]
    public bool Path_cost_does_not_depend_on_where_the_map_is_cut(ulong seed, byte dx, byte dy)
    {
        Rng rng = new(seed);
        TerrainDef[] tiles = [.. Enumerable.Range(0, Grid.Count).Select(_ => rng.Next(10) switch { 0 or 1 => Sea, < 5 => Forest, _ => Grass })];
        GridPoint from = Grid.PointAt(rng.Next(Grid.Count));
        GridPoint to = Grid.PointAt(rng.Next(Grid.Count));
        GridPoint shift = new(dx, dy);
        int? original = Pathfinder.Find(Map(point => tiles[Grid.IndexOf(point)]), from, to)?.TotalCost;
        int? shifted = Pathfinder.Find(
            Map(point => tiles[Grid.IndexOf(new GridPoint(point.X - dx, point.Y - dy))]),
            Grid.Offset(from, shift),
            Grid.Offset(to, shift))?.TotalCost;
        return original == shifted;
    }

    /// <summary>The computer compares costs to pick a goal, and then asks for the path to it.</summary>
    [Property(MaxTest = 60)]
    public bool The_cost_of_a_tile_is_that_of_the_path_to_it_whoever_stands_in_the_way(ulong seed)
    {
        Rng rng = new(seed);
        TerrainDef[] tiles = [.. Enumerable.Range(0, Grid.Count).Select(_ => rng.Next(10) switch { 0 => Sea, < 5 => Forest, _ => Grass })];
        HashSet<GridPoint> held = [.. Enumerable.Range(0, Grid.Count / 5).Select(_ => Grid.PointAt(rng.Next(Grid.Count)))];
        WorldMap map = Map(point => tiles[Grid.IndexOf(point)]);
        GridPoint from = Grid.PointAt(rng.Next(Grid.Count));
        int[] costs = Pathfinder.CostsFrom(map, from, held);
        return Enumerable.Range(0, Grid.Count).Where(index => index != Grid.IndexOf(from))
            .All(index => costs[index] == (Pathfinder.Find(map, from, Grid.PointAt(index), held.Contains)?.TotalCost ?? Pathfinder.Unreachable));
    }

    /// <summary>
    /// Travellers set out from where they can reach their goal in time. Every step costs what the tile that it enters costs, so
    /// the way there differs from the way back. Nobody stands on the sea, so it counts as unreachable.
    /// </summary>
    [Property(MaxTest = 60)]
    public bool The_cost_to_a_tile_is_that_of_the_path_from_every_other_one(ulong seed)
    {
        Rng rng = new(seed);
        TerrainDef[] tiles = [.. Enumerable.Range(0, Grid.Count).Select(_ => rng.Next(10) switch { 0 => Sea, < 5 => Forest, _ => Grass })];
        WorldMap map = Map(point => tiles[Grid.IndexOf(point)]);
        GridPoint goal = Grid.PointAt(rng.Next(Grid.Count));
        int limit = 300 + rng.Next(1500);
        int[] costs = Pathfinder.CostsTo(map, goal, limit);
        return !map.TerrainAt(goal).IsPassable || Enumerable.Range(0, Grid.Count).Where(index => index != Grid.IndexOf(goal))
            .All(index => costs[index] == (tiles[index].IsPassable && Pathfinder.Find(map, Grid.PointAt(index), goal)?.TotalCost is int cost && cost <= limit
                ? cost : Pathfinder.Unreachable));
    }

    [Fact]
    public void There_is_no_path_across_open_sea()
    {
        // On a wrapped map one wall can be walked around, so it takes two to separate two regions.
        Assert.NotNull(Pathfinder.Find(Map(point => point.X == 5 ? Sea : Grass), new GridPoint(2, 2), new GridPoint(8, 2)));
        Assert.Null(Pathfinder.Find(Map(point => point.X is 5 or 15 ? Sea : Grass), new GridPoint(2, 2), new GridPoint(8, 2)));
    }

    [Fact]
    public void Paths_do_not_cut_corners_of_impassable_tiles()
    {
        TravelPath path = Pathfinder.Find(Map(point => point == new GridPoint(3, 2) ? Sea : Grass), new GridPoint(2, 2), new GridPoint(3, 3))!;
        Assert.Equal([new GridPoint(2, 3), new GridPoint(3, 3)], path.Steps.Select(step => step.Point));
    }

    private static WorldMap Map(Func<GridPoint, TerrainDef> terrain) =>
        new(Grid, [.. Enumerable.Range(0, Grid.Count).Select(index => terrain(Grid.PointAt(index)))]);
}
