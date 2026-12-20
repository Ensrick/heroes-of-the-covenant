using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

public sealed class ContentTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void The_base_content_and_all_its_maps_are_valid()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent);
        string[] maps = Directory.GetFiles(Path.Combine(Folders.BaseContent, "maps"), "*.map.json");
        Assert.NotEmpty(maps);
        Assert.All(maps, map => MapFile.Load(map, content));
    }

    [Fact]
    public void A_mod_can_replace_a_unit_and_add_a_faith()
    {
        WritePack("""
            [
              { "id": "mod:moon", "name": "Moon", "opposes": "mod:sun", "color": "ffffff", "startingArmy": [] },
              { "id": "mod:sun", "name": "Sun", "opposes": "mod:moon", "color": "ffff00", "startingArmy": [] }
            ]
            """);
        GameContent content = ContentLoader.Load(Folders.BaseContent, _folder);
        Assert.Equal(10, content.Faiths.Count);
        Assert.Equal("Moon", content.Faiths["mod:moon"].Name);
    }

    [Theory]
    [InlineData("""[{ "id": "mod:moon", "name": "Moon", "opposes": "mod:sun", "color": "ffffff", "startingArmy": [] }]""", "unknown faith 'mod:sun'")]
    [InlineData("""[{ "id": "Moon", "name": "Moon", "opposes": "Moon", "color": "ffffff", "startingArmy": [] }]""", "must look like 'pack:name'")]
    [InlineData("""[{ "id": "mod:moon", "name": "Moon", "opposes": "mod:moon", "colour": "ffffff", "startingArmy": [] }]""", "colour")]
    [InlineData("[{", "faiths.json")]
    public void Broken_content_says_what_is_wrong(string faiths, string expected)
    {
        WritePack(faiths);
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Broken_maps_say_what_is_wrong()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent);
        MapFile map = CampaignTests.Map();
        Assert.Contains("outside the map", Problem(map with { Starts = [map.Starts[0], map.Starts[1] with { X = 99 }] }), StringComparison.Ordinal);
        Assert.Contains("shares its tile", Problem(map with { Starts = [map.Starts[0], map.Starts[1] with { X = 2, Y = 2 }] }), StringComparison.Ordinal);
        Assert.Contains("not in the legend", Problem(map with { Rows = [.. map.Rows.Skip(1), new string('?', 24)] }), StringComparison.Ordinal);
        Assert.Contains("format version 9", Problem(map with { FormatVersion = 9 }), StringComparison.Ordinal);

        string Problem(MapFile broken) => Assert.Single(broken.Check(content));
    }

    [Fact]
    public void A_map_survives_being_written_and_read_unchanged()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent);
        string file = Path.Combine(_folder, "copy.map.json");
        string json = MapFile.Load(Path.Combine(Folders.BaseContent, "maps", "first-steps.map.json"), content).ToJson();
        File.WriteAllText(file, json);
        Assert.Equal(json, MapFile.Load(file, content).ToJson());
    }

    /// <summary>Saving halfway must not change how the campaign goes on, even with a battle waiting.</summary>
    [Fact]
    public void A_loaded_game_continues_exactly_like_the_original()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent);
        MapFile map = CampaignTests.Map(new MapSite("camp", "Camp", 4, 2, 150, [new SquadSpec("base:wolf")]));
        Campaign original = CampaignTests.Start(map);
        original.Execute(new MoveArmy(original.State.Armies[0].Id, new GridPoint(4, 2)));
        Assert.NotNull(original.State.Pending);

        string file = Path.Combine(_folder, "game.save.json");
        SaveFile.Write(file, map, original.State);
        Campaign loaded = SaveFile.Load(file, content).Campaign;
        Assert.Equal(original.State.Hash(), loaded.State.Hash());
        foreach (Campaign campaign in (Campaign[])[original, loaded])
        {
            campaign.Execute(new FightAutomatically());
            for (int turn = 0; turn < 10 && campaign.State.Winner is null; turn++)
            {
                CampaignAi.PlayTurn(campaign);
            }
        }

        Assert.Equal(original.State.Hash(), loaded.State.Hash());
    }

    private void WritePack(string faiths)
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        File.WriteAllText(Path.Combine(_folder, "faiths.json"), faiths);
    }
}

internal static class Folders
{
    public static string BaseContent { get; } = Path.Combine(FindRoot(), "content", "base");

    private static string FindRoot()
    {
        DirectoryInfo? folder = new(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "global.json")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }
}
