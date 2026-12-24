using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>The maps that a player keeps.</summary>
public sealed class MapFolderTests : IDisposable
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"covenant-maps-{Guid.NewGuid()}");

    public void Dispose() => Directory.Delete(_path, recursive: true);

    [Fact]
    public void Maps_can_be_kept_renamed_and_found_again()
    {
        MapFolder folder = new(_path, Content);
        Directory.CreateDirectory(_path);
        Assert.Empty(folder.Load().Maps);
        Assert.Equal("New map", folder.FreeName("New map"));

        string file = folder.WriteAs(MapEditor.Blank("New map", 32), before: null);
        Assert.Equal("New map 2", folder.FreeName("New map"));
        Assert.False(folder.IsFree("new MAP!", except: null));
        Assert.True(folder.IsFree("new MAP!", except: file));
        folder.WriteAs(MapEditor.Blank(folder.FreeName("New map"), 32), before: null);
        string renamed = folder.WriteAs(MapEditor.Blank("Żelazne Wzgórza", 32), file);

        Assert.False(File.Exists(file));
        (IReadOnlyList<(string File, MapFile Map)> maps, IReadOnlyList<string> problems) = folder.Load();
        Assert.Equal(["New map 2", "Żelazne Wzgórza"], maps.Select(map => map.Map.Name));
        Assert.Equal(renamed, maps[1].File);
        Assert.Empty(problems);
    }

    [Fact]
    public void Numbers_in_names_count_up()
    {
        MapFolder folder = new(_path, Content);
        foreach (string name in (string[])["Map 10", "map 9", "Map 2", "Islands"])
        {
            folder.WriteAs(MapEditor.Blank(name, 32), before: null);
        }

        Assert.Equal(["Islands", "Map 2", "map 9", "Map 10"], folder.Load().Maps.Select(map => map.Map.Name));
    }

    [Fact]
    public void Letters_with_accents_stand_beside_those_without()
    {
        MapFolder folder = new(_path, Content);
        foreach (string name in (string[])["Öremarsh 10", "Zealand", "öremarsh 9", "Oremarsh", "Æblefen", "Fen"])
        {
            folder.WriteAs(MapEditor.Blank(name, 32), before: null);
        }

        Assert.Equal(["Æblefen", "Fen", "Oremarsh", "öremarsh 9", "Öremarsh 10", "Zealand"], folder.Load().Maps.Select(map => map.Map.Name));
    }

    [Fact]
    public void A_map_that_cannot_be_read_does_not_hide_the_others()
    {
        MapFolder folder = new(_path, Content);
        folder.WriteAs(MapEditor.Blank("Meadow", 32), before: null);
        File.WriteAllText(Path.Combine(_path, "broken.map.json"), "{");
        File.WriteAllText(Path.Combine(_path, "notes.txt"), "not a map");
        Assert.Equal("Meadow", Assert.Single(folder.Load().Maps).Map.Name);
        Assert.StartsWith("broken.map.json", Assert.Single(folder.Load().Problems), StringComparison.Ordinal);
    }
}
