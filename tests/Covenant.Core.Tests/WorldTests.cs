using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;
using FsCheck.Xunit;

namespace Covenant.Core.Tests;

public class WorldTests
{
    private static readonly TerrainDef Grass = new("t:grass", "Grass", 50, "00ff00");
    private static readonly TerrainDef Forest = new("t:forest", "Forest", 75, "008800");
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
        return Grid.TilesWithin(centre, 3 * distance).ToHashSet()
            .SetEquals(Enumerable.Range(0, Grid.Count).Select(Grid.PointAt).Where(tile => Grid.Distance(centre, tile) <= 3 * distance));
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
            .All(index => costs[index] == (Pathfinder.Find(map, from, Grid.PointAt(index), held)?.TotalCost ?? Pathfinder.Unreachable));
    }

    /// <summary>A search goes on where the last question left it, so the order of the questions must not matter.</summary>
    [Property(MaxTest = 60)]
    public bool A_search_that_stops_early_knows_the_same_costs(ulong seed)
    {
        (WorldMap map, GridPoint from, HashSet<GridPoint> held, Rng rng) = RandomWorld(seed);
        int[] costs = Pathfinder.CostsFrom(map, from, held);
        TravelField field = new(map, from, held);
        return Enumerable.Range(0, 40).All(_ =>
        {
            int tile = rng.Next(Grid.Count);
            int limit = rng.Next(1000);
            return field.IsWithin(Grid.PointAt(tile), limit) == costs[tile] <= limit && (limit % 3 > 0 || field.CostOf(Grid.PointAt(tile)) == costs[tile]);
        });
    }

    /// <summary>Whoever is as close as somebody else keeps their place in the order.</summary>
    [Property(MaxTest = 60)]
    public bool The_closest_tiles_come_first(ulong seed)
    {
        (WorldMap map, GridPoint from, HashSet<GridPoint> held, Rng rng) = RandomWorld(seed);
        int[] costs = Pathfinder.CostsFrom(map, from, held);
        (int Tile, int Cost)[] reachable = [.. costs.Index().Where(tile => tile.Item < Pathfinder.Unreachable)];
        int[] some = [.. Enumerable.Range(0, 30).Select(_ => rng.Next(Grid.Count))];
        TravelField field = new(map, from, held);
        (int, int)[] closest = [.. field.Closest(some, Grid.PointAt)];
        (int Tile, int Cost)[] outwards = [.. field.Outwards()];
        return closest.SequenceEqual(some.Where(tile => costs[tile] < Pathfinder.Unreachable).OrderBy(tile => costs[tile]).Select(tile => (tile, costs[tile])))
            && outwards.OrderBy(tile => tile.Tile).SequenceEqual(reachable)
            && outwards.Select(tile => tile.Cost).SequenceEqual(reachable.Select(tile => tile.Cost).Order());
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
        int limit = 150 + rng.Next(750);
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

    /// <summary>A world with some sea, tiles that others hold, and a tile to set out from.</summary>
    private static (WorldMap Map, GridPoint From, HashSet<GridPoint> Held, Rng Rng) RandomWorld(ulong seed)
    {
        Rng rng = new(seed);
        TerrainDef[] tiles = [.. Enumerable.Range(0, Grid.Count).Select(_ => rng.Next(10) switch { 0 or 1 => Sea, < 5 => Forest, _ => Grass })];
        HashSet<GridPoint> held = [.. Enumerable.Range(0, Grid.Count / 5).Select(_ => Grid.PointAt(rng.Next(Grid.Count)))];
        return (new WorldMap(Grid, tiles), Grid.PointAt(rng.Next(Grid.Count)), held, rng);
    }

    private static WorldMap Map(Func<GridPoint, TerrainDef> terrain) =>
        new(Grid, [.. Enumerable.Range(0, Grid.Count).Select(index => terrain(Grid.PointAt(index)))]);
}
