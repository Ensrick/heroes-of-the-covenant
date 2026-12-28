using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

public sealed class GroundSheetTests
{
    private static GroundSheet Example() => new(3, 1, 2, ["a", "b", "c"], new()
    {
        ["base:order"] = ["a", "b", "c"],
        ["base:chaos"] = ["c", "b", "a"],
    });

    [Fact]
    public void Every_cell_has_room_and_every_surface_has_a_name()
    {
        byte[] header = Convert.FromHexString("89504E470D0A1A0A0000000D494844520000006000000020");
        GroundSheet sheet = Example();
        Assert.Null(sheet.ProblemOf(header));
        Assert.NotNull(sheet.ProblemOf([]));
        Assert.NotNull((sheet with { Padding = 13 }).ProblemOf(header));
        Assert.NotNull((sheet with { Columns = 4 }).ProblemOf(header));
        Assert.NotNull((sheet with { Materials = ["a", "a", "b"] }).ProblemOf(header));
        sheet.Climates["base:order"] = ["a", "b", "missing"];
        Assert.NotNull(sheet.ProblemOf(header));
        sheet.Climates["base:order"] = ["a", "b"];
        Assert.NotNull(sheet.ProblemOf(header));
    }

    [Fact]
    public void Regions_follow_the_starting_faith_and_wrap_with_the_world()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent);
        MapSettings settings = new(128, [content.Factions["base:order"], content.Factions["base:chaos"]]);
        MapFile map = MapGenerator.Generate(content, settings, 42);
        Torus grid = map.BuildWorld(content).Grid;
        GroundSheet sheet = Example();
        GroundPattern first = new(sheet, map, grid);
        GroundPattern again = new(sheet, map, grid);
        GroundPattern other = new(sheet, map with { Id = "elsewhere" }, grid);
        MapStart one = map.Starts[0];
        MapStart two = map.Starts[1];
        Assert.Equal(0, first.At(one.X, one.Y));
        Assert.Equal(2, first.At(two.X, two.Y));
        HashSet<int> seen = [];
        int changes = 0;
        for (int i = 0; i < grid.Count; i++)
        {
            GridPoint tile = grid.PointAt(i);
            int surface = first.At(tile.X, tile.Y);
            seen.Add(surface);
            Assert.Equal(surface, again.At(tile.X + grid.Width, tile.Y - grid.Height));
            if (surface != other.At(tile.X, tile.Y))
            {
                changes++;
            }
        }

        Assert.Equal([0, 1, 2], seen.Order());
        Assert.True(changes > grid.Count / 8);
        sheet.Climates.Remove(two.Faction.Faith);
        GroundPattern partial = new(sheet, map, grid);
        Assert.Equal(-1, partial.At(two.X, two.Y));
        Assert.Equal(0, partial.At(one.X, one.Y));
    }
}
