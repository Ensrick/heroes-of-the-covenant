using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Core.Tests;

/// <summary>Whose land a tile looks like. No rule asks for any of it.</summary>
public sealed class LandTests
{
    private static readonly TerrainDef Grass = new("mod:grass", "Grass", 50, "646464", LandShape.Meadow);
    private static readonly TerrainDef Moor = new("mod:moor", "Moor", 50, "646464", LandShape.Meadow);
    private static readonly TerrainDef Wood = new("mod:wood", "Wood", 100, "323232", LandShape.Trees);
    private static readonly TerrainDef[] Terrains = [Moor, Grass, Wood];

    private static readonly LandTint Red = LandTint.Of(Terrains, new Dictionary<string, string> { ["mod:grass"] = "c86464" })!;
    private static readonly LandTint Blue = LandTint.Of(Terrains, new Dictionary<string, string> { ["mod:grass"] = "6464c8", ["mod:wood"] = "003232" })!;

    [Fact]
    public void A_colour_is_read_and_compared_in_whole_numbers()
    {
        Rgb color = Rgb.Parse("6F9a4d");
        Assert.Equal(new Rgb(0x6f, 0x9a, 0x4d), color);
        Assert.Equal(new Rgb(0, 0, 0), color - color);
        Assert.Equal(color, Rgb.Parse("000000") + color);
        Assert.Equal((0, 132, 255), (Rgb.Parse("000000").Brightness, color.Brightness, Rgb.Parse("ffffff").Brightness));
        Assert.Equal(1 + 4 + 9, new Rgb(1, 2, 3).SquaredDistanceTo(new Rgb(2, 4, 0)));
    }

    /// <summary>A tuft of grass or a tree in a meadow is no terrain. It goes with the first terrain of its kind that is named.</summary>
    [Fact]
    public void A_tint_is_what_differs()
    {
        Assert.Equal((new Rgb(100, 0, 0), default, default), (Red.For(Grass), Red.For(Moor), Red.For(Wood)));
        Assert.Equal((new Rgb(100, 0, 0), default), (Red.For(LandShape.Meadow), Red.For(LandShape.Trees)));
        Assert.Equal((new Rgb(0, 0, 100), new Rgb(-50, 0, 0), new Rgb(-50, 0, 0)), (Blue.For(Grass), Blue.For(Wood), Blue.For(LandShape.Trees)));
        LandTint both = LandTint.Of(Terrains, new Dictionary<string, string> { ["mod:moor"] = "646465", ["mod:grass"] = "646466" })!;
        Assert.Equal(new Rgb(0, 0, 2), both.For(LandShape.Meadow));
        Assert.Null(LandTint.Of(Terrains, null));
        Assert.Null(LandTint.Of(Terrains, new Dictionary<string, string>()));
    }

    /// <summary>All of its own close by, less and less of it farther away, and then nothing.</summary>
    [Fact]
    public void Land_is_like_its_home_and_far_away_as_usual()
    {
        Torus grid = new(256, 256);
        GridPoint home = new(250, 3);
        Homelands homes = new(grid, [(home, Red)]);
        Assert.False(homes.AreAsUsual);
        int[] reds = [.. Enumerable.Range(0, 128).Select(step => homes.At(grid.Offset(home, new GridPoint(step, 0)))?.For(Grass).Red ?? 0)];
        int near = Homelands.Near / Torus.StraightStep;
        int far = Homelands.Far / Torus.StraightStep;
        Assert.All(reds.Take(near + 1), red => Assert.Equal(100, red));
        Assert.Equal(50, reds[(near + far) / 2]);
        Assert.All(reds.Skip(far), red => Assert.Equal(0, red));
        Assert.All(reds.Zip(reds.Skip(1)), step => Assert.InRange(step.First - step.Second, 0, 5));
        Assert.Same(Red, homes.At(home));
        Assert.Same(Red, homes.At(grid.Offset(home, new GridPoint(near, 0))));
        Assert.Null(homes.At(grid.Offset(home, new GridPoint(far, 0))));
    }

    /// <summary>In the middle between two homes the land has as much of one as of the other, and no step shows a line. The world has no edge there either.</summary>
    [Fact]
    public void Two_homes_flow_into_each_other()
    {
        Torus grid = new(64, 64);
        (GridPoint one, GridPoint other) = (new(56, 10), new(20, 10));
        Homelands homes = new(grid, [(one, Red), (other, Blue)]);
        LandTint middle = homes.At(new GridPoint(6, 10))!;
        Assert.Equal((new Rgb(50, 0, 50), new Rgb(-25, 0, 0)), (middle.For(Grass), middle.For(Wood)));
        Assert.Equal(new Rgb(50, 0, 50), middle.For(LandShape.Meadow));
        int width = Homelands.Border / Torus.StraightStep / 2;
        Assert.Same(Red, homes.At(new GridPoint(grid.Wrap(6 - width, 10).X, 10)));
        Assert.Same(Blue, homes.At(new GridPoint(6 + width, 10)));

        for (int tile = 0; tile < grid.Count; tile++)
        {
            Rgb here = ChangeAt(grid.PointAt(tile));
            Assert.All(grid.NeighboursOf(tile).ToArray(), beside =>
            {
                Rgb there = ChangeAt(grid.PointAt(beside));
                Assert.InRange(Math.Max(Math.Abs(here.Red - there.Red), Math.Abs(here.Blue - there.Blue)), 0, 14);
            });
        }

        Rgb ChangeAt(GridPoint tile) => homes.At(tile)?.For(Grass) ?? default;
    }

    /// <summary>A map made by hand can have a single home, or many of them side by side. Then no step shows a line either, and nowhere is more than all of a colour.</summary>
    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(3, 9)]
    [InlineData(20, 1)]
    [InlineData(20, 5)]
    public void Any_number_of_homes_at_any_distance_makes_a_land(int count, int apart)
    {
        Torus grid = new(120, 90);
        Homelands homes = new(grid, [.. Enumerable.Range(0, count).Select(number => (grid.Wrap(5 + (number % 5 * apart), 85 + (number / 5 * apart)), number % 3 == 2 ? null : number % 2 == 0 ? Red : Blue))]);
        Assert.Contains(Enumerable.Range(0, grid.Count), tile => homes.At(grid.PointAt(tile)) is not null);
        for (int tile = 0; tile < grid.Count; tile++)
        {
            Rgb here = ChangeAt(grid.PointAt(tile));
            Assert.True(here is { Red: >= 0, Green: 0, Blue: >= 0 } && here.Red + here.Blue <= 101, $"{here} at {grid.PointAt(tile)}");
            Assert.All(grid.NeighboursOf(tile).ToArray(), beside =>
            {
                Rgb there = ChangeAt(grid.PointAt(beside));
                Assert.InRange(Math.Max(Math.Abs(here.Red - there.Red), Math.Abs(here.Blue - there.Blue)), 0, 16);
            });
        }

        Rgb ChangeAt(GridPoint tile) => homes.At(tile)?.For(Grass) ?? default;
    }

    /// <summary>Somebody who names no colours has land as well, and it is as usual.</summary>
    [Fact]
    public void Those_who_name_nothing_keep_theirs()
    {
        Torus grid = new(64, 64);
        Homelands homes = new(grid, [(new GridPoint(0, 0), null), (new GridPoint(20, 0), Red)]);
        Assert.Null(homes.At(new GridPoint(0, 0)));
        Assert.Equal(new Rgb(50, 0, 0), homes.At(new GridPoint(10, 0))!.For(Grass));
        Assert.Same(Red, homes.At(new GridPoint(20, 0)));
    }

    /// <summary>The houses of a place are those of the closest home, and so is the land around them.</summary>
    [Fact]
    public void Land_and_houses_ask_the_same_question()
    {
        Torus grid = new(48, 48);
        GridPoint[] homes = [new(4, 4), new(30, 8), new(14, 40)];
        LandTint?[] tints = [Red, null, Blue];
        Homelands lands = new(grid, [.. homes.Zip(tints)]);
        int pure = 0;
        for (int tile = 0; tile < grid.Count; tile++)
        {
            GridPoint at = grid.PointAt(tile);
            int[] distances = [.. homes.Select(home => grid.Distance(home, at)).Order()];
            if (distances[1] - distances[0] >= Homelands.Border && distances[0] <= Homelands.Near)
            {
                Assert.Same(tints[grid.ClosestTo(at, homes)], lands.At(at));
                pure++;
            }
        }

        Assert.InRange(pure, grid.Count / 5, grid.Count);
    }

    [Fact]
    public void A_world_in_which_nobody_names_colours_is_as_usual()
    {
        Torus grid = new(48, 48);
        Homelands[] worlds = [new(grid, []), new(grid, [(new GridPoint(1, 1), null), (new GridPoint(20, 20), null)])];
        Assert.All(worlds, world =>
        {
            Assert.True(world.AreAsUsual);
            Assert.All(Enumerable.Range(0, grid.Count), tile => Assert.Null(world.At(grid.PointAt(tile))));
        });
    }
}
