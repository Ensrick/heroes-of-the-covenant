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
        editor.Paint(new GridPoint(0, 31), reach: 75, "base:sea");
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
        editor.Paint(new GridPoint(3, 3), reach: 150, "base:grass");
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
    public void A_people_can_start_at_a_place_of_their_own_but_not_in_a_lair()
    {
        (GridPoint home, GridPoint far) = (new(8, 8), new(20, 20));
        MapEditor editor = new(Content, MapEditor.Blank("Homes", 32));
        editor.PutPlace(home, Content.Places["base:capital"]);
        editor.PutStart(home, Content.Factions["base:order"]);
        editor.PutStart(far, Content.Factions["base:chaos"]);
        editor.PutPlace(far, Content.Places["base:village"]);
        Assert.Empty(editor.Map.Check(Content));
        Assert.Equal([0, 1], editor.Map.StartCampaign(Content, 1, humanStart: 0).State.Sites.Select(site => site.Owner));

        editor.PutPlace(far, Content.Places["base:wolf-den"]);
        Assert.Null(editor.StartAt(far));
        editor.PutStart(far, Content.Factions["base:chaos"]);
        Assert.Null(editor.SiteAt(far));

        // Whoever starts there goes first.
        editor.Clear(home);
        Assert.Equal((null, "Capital"), (editor.StartAt(home), editor.SiteAt(home)?.Name));
        editor.Clear(home);
        Assert.True(editor.IsFree(home));
    }

    [Fact]
    public void Places_and_starts_can_be_changed_where_they_are()
    {
        GridPoint tile = new(5, 5);
        GridPoint camp = new(9, 9);
        PlaceDef village = Content.Places["base:village"];
        MapEditor editor = new(Content, MapEditor.Blank("Camps", 32));
        editor.PutPlace(tile, village);
        editor.PutPlace(new GridPoint(20, 20), village);
        editor.PutStart(camp, Content.Factions["base:order"]);

        editor.Set(editor.SiteAt(tile)! with { Name = "Old Mill", Loot = 75, Guards = [new SquadSpec("base:ogre", 2)] });
        editor.Set(editor.StartAt(camp)! with { Squads = [new SquadSpec("base:captain", 3)], Kind = StartKind.Fixed });
        Assert.Equal(["Old Mill", village.Name], editor.Map.Sites.Select(site => site.Name));
        Assert.Equal((75, "base:ogre"), (editor.SiteAt(tile)!.Loot, Assert.Single(editor.SiteAt(tile)!.Guards).Unit));
        Assert.Equal(3, Assert.Single(editor.StartAt(camp)!.Squads).Level);

        editor.Undo();
        Assert.Equal(StartKind.Open, editor.StartAt(camp)!.Kind);
        editor.Undo();
        Assert.Equal(village.Name, editor.SiteAt(tile)!.Name);
        Assert.Null(editor.SiteAt(camp));
    }

    [Fact]
    public void Players_can_put_other_people_on_every_open_start()
    {
        MapFile map = MapFile.LoadAll(Content, Folders.BaseContent)[0];
        FactionDef[] before = [.. map.Starts.Select(start => start.Faction)];
        FactionWish[] same = [.. before.Select(faction => FactionWish.For(Content, faction))];
        FactionWish others = same[0] with { Culture = "base:celtic" };
        Assert.Equal(map, map.WithFactions(Content, same, seed: 1));

        MapFile played = map.WithFactions(Content, [same[0], others], seed: 1);
        Assert.Empty(played.Check(Content));
        Assert.Equal((map.Starts[0], "Celtic Order"), (played.Starts[0], played.Starts[1].Faction.Name));
        Assert.Equal((map.Starts[1].X, map.Starts[1].Y), (played.Starts[1].X, played.Starts[1].Y));
        Assert.Equal(Content.StartingArmyOf(played.Starts[1].Faction), played.Starts[1].Squads);

        // Those who change places are still the people whom everybody knows.
        Assert.Equal(before.Reverse(), map.WithFactions(Content, [same[1], same[0]], seed: 1).Starts.Select(start => start.Faction));

        (map with { Starts = [map.Starts[0] with { Kind = StartKind.Fixed }, map.Starts[1]] }).Write(_file);
        MapFile story = MapFile.Load(_file, Content).WithFactions(Content, [others, FactionWish.Any], seed: 1);
        Assert.Equal(before[0].Name, story.Starts[0].Faction.Name);
        Assert.False(story.Starts[1].Faction.IsSamePeopleAs(before[0]));
        Assert.Throws<ContentException>(() => map.WithFactions(Content, [others, others], seed: 1));
    }

    [Fact]
    public void Events_know_their_starts_even_when_others_go()
    {
        FactionDef order = Content.Factions["base:order"];
        MapEditor editor = new(Content, MapEditor.Blank("Story", 32));
        GridPoint[] camps = [new(4, 4), new(12, 4), new(20, 4)];
        GridPoint tile = new(8, 20);
        editor.PutStart(camps[0], order);
        editor.PutStart(camps[1], Content.Factions["base:chaos"]);
        editor.PutStart(camps[2], order with { Culture = "base:celtic" });
        editor.Set(editor.NewEventAt(tile) with { Name = "Revenge", When = new EventCause(Player: 2, Fallen: 1) });

        editor.PutStart(new GridPoint(4, 12), order);
        Assert.Equal(new EventCause(Player: 2, Fallen: 1), editor.EventAt(tile)!.When);
        Assert.Empty(editor.Map.Check(Content));

        editor.Clear(new GridPoint(4, 12));
        Assert.Equal(new EventCause(Player: 1, Fallen: 0), editor.EventAt(tile)!.When);
        Assert.Empty(editor.Map.Check(Content));

        editor.PutStart(new GridPoint(28, 28), order);
        editor.Clear(camps[1]);
        Assert.Contains("'Revenge' speaks of a faction", Assert.Single(editor.Map.Check(Content)), StringComparison.Ordinal);
        editor.Undo();
        Assert.Empty(editor.Map.Check(Content));
    }

    [Fact]
    public void A_new_place_or_event_never_takes_over_what_was_meant_for_another()
    {
        GridPoint one = new(5, 5);
        GridPoint other = new(9, 5);
        MapEditor editor = new(Content, MapEditor.Blank("Story", 32));
        editor.PutPlace(one, Content.Places["base:village"]);
        editor.Set(editor.NewEventAt(other) with { When = new EventCause(Holds: "village-1", After: "event-2") });
        editor.Clear(one);
        editor.PutPlace(one, Content.Places["base:village"]);
        editor.Set(editor.NewEventAt(new GridPoint(13, 5)));
        Assert.Equal("village-2", editor.SiteAt(one)!.Id);
        Assert.Equal("event-3", editor.Map.Events[1].Id);

        editor.Clear(other);
        Assert.Equal("event-3", Assert.Single(editor.Map.Events).Id);
    }

    [Fact]
    public void A_map_can_keep_starts_for_the_computer_but_not_all()
    {
        MapFile map = MapFile.LoadAll(Content, Folders.BaseContent)[0];
        MapStart[] starts = [.. map.Starts.Select(start => start with { Kind = StartKind.Computer })];
        MapFile story = map with { Starts = [map.Starts[0], starts[1]] };
        Assert.Empty(story.Check(Content));
        Assert.Equal([0], story.StartsForPlayers());
        Assert.Contains("only the computer", Assert.Single((map with { Starts = starts }).Check(Content)), StringComparison.Ordinal);
    }

    [Fact]
    public void A_place_has_no_more_guards_than_can_ever_stand_there()
    {
        MapFile map = MapFile.LoadAll(Content, Folders.BaseContent)[0];
        SquadSpec[] guards = [.. Enumerable.Repeat(new SquadSpec("base:goblin"), MapFile.MostGuards + 1)];
        MapFile crowded = map with { Sites = [map.Sites[0] with { Guards = guards }, .. map.Sites.Skip(1)] };
        Assert.Contains("squads of guards", Assert.Single(crowded.Check(Content)), StringComparison.Ordinal);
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
