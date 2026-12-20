using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Making a map by hand.</summary>
public sealed class MapEditorTests : IDisposable
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    private readonly string _file = Path.GetTempFileName();

    public void Dispose() => File.Delete(_file);

    [Fact]
    public void The_brush_paints_across_the_seams_and_nothing_else()
    {
        MapEditor editor = new(Content, MapEditor.Blank("Islands", 32));
        editor.Paint(new GridPoint(0, 31), reach: 150, "base:sea");
        (int, int)[] sea = [.. Enumerable.Range(0, 32 * 32).Select(index => (X: index % 32, Y: index / 32)).Where(tile => editor.Map.Rows[tile.Y][tile.X] == MapLegend.Sea)];
        Assert.Equal([(0, 0), (1, 0), (31, 0), (0, 30), (1, 30), (31, 30), (0, 31), (1, 31), (31, 31)], sea);
    }

    [Fact]
    public void One_stroke_is_one_step_back_and_forth()
    {
        MapFile blank = MapEditor.Blank("Islands", 32);
        MapEditor editor = new(Content, blank);
        Stroke("base:forest", 4);
        MapFile forest = editor.Map;
        Stroke("base:sea", 8);
        MapFile sea = editor.Map;

        editor.Undo();
        Assert.Same(forest.Rows, editor.Map.Rows);
        editor.Undo();
        Assert.Same(blank.Rows, editor.Map.Rows);
        Assert.False(editor.CanUndo);
        editor.Redo();
        editor.Redo();
        Assert.Same(sea.Rows, editor.Map.Rows);
        Assert.False(editor.CanRedo);

        // A new step leaves the way that was undone.
        editor.Undo();
        Stroke("base:hills", 12);
        Assert.False(editor.CanRedo);
        editor.Undo();
        Assert.Same(forest.Rows, editor.Map.Rows);

        void Stroke(string terrain, int y)
        {
            editor.BeginStep();
            for (int x = 0; x < 10; x++)
            {
                editor.Paint(new GridPoint(x, y), reach: 0, terrain);
            }
        }
    }

    [Fact]
    public void A_stroke_that_changes_nothing_is_no_step()
    {
        MapEditor editor = new(Content, MapEditor.Blank("Meadow", 32));
        editor.BeginStep();
        editor.Paint(new GridPoint(3, 3), reach: 300, "base:grass");
        editor.Clear(new GridPoint(3, 3));
        Assert.False(editor.CanUndo);
    }

    [Fact]
    public void Every_tile_holds_one_thing_and_a_people_starts_once()
    {
        FactionDef order = Content.Factions["base:order"];
        GridPoint one = new(5, 5);
        GridPoint other = new(20, 9);
        MapEditor editor = new(Content, MapEditor.Blank("Camps", 32));
        editor.PutPlace(one, Content.Places["base:wolf-den"]);
        editor.PutPlace(other, Content.Places["base:wolf-den"]);
        Assert.Equal(["wolf-den-1", "wolf-den-2"], editor.Map.Sites.Select(site => site.Id));

        editor.PutStart(one, order);
        Assert.Equal("wolf-den-2", Assert.Single(editor.Map.Sites).Id);
        editor.PutStart(other, order);
        Assert.Empty(editor.Map.Sites);
        Assert.Equal((other.X, other.Y), (editor.Map.Starts[0].X, editor.Map.Starts[0].Y));
        Assert.Single(editor.Map.Starts);

        editor.Clear(other);
        Assert.Empty(editor.Map.Starts);
        editor.Undo();
        Assert.Single(editor.Map.Starts);
    }

    [Fact]
    public void A_terrain_without_a_sign_gets_one()
    {
        MapFile map = MapEditor.Blank("Plain", 32) with { Legend = new Dictionary<string, string> { [MapLegend.Grass.ToString()] = "base:grass" } };
        MapEditor editor = new(Content, map);
        editor.Paint(new GridPoint(1, 1), reach: 0, "base:road");
        Assert.Equal("base:road", editor.Map.BuildWorld(Content).TerrainAt(new GridPoint(1, 1)).Id);
        Assert.Equal("base:grass", editor.Map.BuildWorld(Content).TerrainAt(new GridPoint(2, 1)).Id);
    }

    [Fact]
    public void An_unfinished_map_can_be_kept_and_a_finished_one_played()
    {
        MapEditor editor = new(Content, MapEditor.Blank("The Old Bridge: Part 1!", 32));
        Assert.Equal("own:the-old-bridge-part-1", editor.Map.Id);
        editor.PutPlace(new GridPoint(8, 8), Content.Places["base:temple"]);
        editor.PutStart(new GridPoint(4, 4), Content.Factions["base:order"]);
        editor.Map.Write(_file);
        Assert.Contains("two starts", Assert.Throws<ContentException>(() => MapFile.Load(_file, Content)).Message, StringComparison.Ordinal);

        editor = new MapEditor(Content, MapFile.LoadDraft(_file, Content));
        editor.PutStart(new GridPoint(20, 20), Content.Factions["base:chaos"]);
        editor.Rename("Bridge");
        editor.Undo();
        editor.Redo();
        Assert.Equal("Bridge", editor.Map.Name);
        editor.Map.Write(_file);

        Campaign campaign = MapFile.Load(_file, Content).StartCampaign(Content, 1, humanStart: 0);
        Assert.Equal(Content.Rules.StartingArmy.Select(squad => squad.Unit), campaign.State.Armies[0].Squads.Select(squad => squad.Unit));
        Assert.Equal(new GridPoint(20, 20), campaign.State.Armies[1].Position);
        Assert.Equal(Content.Places["base:temple"].Guards.Count, campaign.State.Sites[0].Guards.Count);
    }
}
