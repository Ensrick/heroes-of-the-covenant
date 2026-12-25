using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>The colours that a culture names for the land around its homes. The rules are in docs/procedures/make-a-pack.md.</summary>
public sealed class LandTests : IDisposable
{
    private const string Delta = "mod:delta";

    /// <summary>Their land is green like the sea, and under Fire that of a heath. There nobody finds another road, and the hills are as usual.</summary>
    private const string Own = """
        {
          "id": "mod:delta", "name": "Delta", "races": ["base:human"],
          "land": { "base:grass": "4f9a7a", "base:forest": "1f5f56", "base:hills": "748794", "base:road": "b8a07a" },
          "sides": [{ "elements": ["base:fire"], "land": { "base:grass": "96748a", "base:mountain": "7d8591", "base:hills": null, "base:road": null } }]
        }
        """;

    private static readonly GameContent Base = ContentLoader.Load(Folders.BaseContent);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-land-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>A side only writes what is different, one terrain after the other, and null takes a colour back.</summary>
    [Fact]
    public void A_side_is_completed_from_its_culture()
    {
        GameContent content = Load(Own);
        Assert.Equal(["base:forest 1f5f56", "base:grass 4f9a7a", "base:hills 748794", "base:road b8a07a"], LandOf(content, Delta, "base:water"));
        Assert.Equal(["base:forest 1f5f56", "base:grass 96748a", "base:mountain 7d8591"], LandOf(content, Delta, "base:life-fire"));
        Assert.Null(content.StyleOf("base:celtic", "base:life-fire").Land);
    }

    [Fact]
    public void Somebody_who_is_like_another_culture_has_its_land()
    {
        GameContent content = Load(
            Own,
            """{ "id": "mod:lagoon", "like": "mod:delta", "name": "Lagoon", "land": { "base:grass": "5aa07a", "base:forest": null } }""",
            """{ "id": "mod:island", "like": "mod:delta", "name": "Island", "land": null, "sides": null }""");
        Assert.Equal(["base:grass 5aa07a", "base:hills 748794", "base:road b8a07a"], LandOf(content, "mod:lagoon", "base:water"));
        Assert.Equal(["base:grass 96748a", "base:mountain 7d8591"], LandOf(content, "mod:lagoon", "base:fire"));
        Assert.Null(content.StyleOf("mod:island", "base:fire").Land);
    }

    /// <summary>Around each home is the land of whoever began there, a saved game has the same, and nothing of it is a part of what players compare.</summary>
    [Fact]
    public void The_land_of_a_game_is_that_of_its_homes()
    {
        GameContent content = Load(Own);
        (MapFile map, Campaign campaign) = Begin(content);
        Torus grid = campaign.Map.Grid;
        Homelands lands = map.HomelandsOf(content);
        Assert.Equal("6f9a4d", content.Terrains["base:grass"].Color);
        Assert.Equal(Rgb.Parse("96748a"), Rgb.Parse("6f9a4d") + lands.At(campaign.State.Starts[0])!.For(content.Terrains["base:grass"]));
        Assert.Null(lands.At(campaign.State.Starts[1]));
        Assert.Equal(["base:forest", "base:grass", "base:mountain"], content.Terrains.Values.Where(terrain => lands.At(campaign.State.Starts[0])!.For(terrain) != default).Select(terrain => terrain.Id).Order(StringComparer.Ordinal));

        string file = Path.Combine(_folder, "land.save");
        SaveFile.Write(file, map, campaign.State);
        (MapFile again, Campaign loaded) = SaveFile.Load(file, content);
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        Homelands same = again.HomelandsOf(content);
        Assert.All(Enumerable.Range(0, grid.Count).Select(grid.PointAt), tile =>
            Assert.All(content.Terrains.Values, terrain => Assert.Equal(lands.At(tile)?.For(terrain), same.At(tile)?.For(terrain))));

        // Without the colours it is the same game.
        (_, Campaign plain) = Begin(Load(Culture()));
        Assert.Equal(plain.State.Hash(), campaign.State.Hash());
    }

    /// <summary>Another owner changes nothing, because only the start counts.</summary>
    [Fact]
    public void The_land_stays_when_a_home_falls()
    {
        GameContent content = Load(Own);
        (MapFile map, Campaign campaign) = Begin(content);
        Site home = campaign.State.Sites.Single(site => site.Position == campaign.State.Starts[0]);
        (home.Owner, campaign.State.Players[0].IsDefeated, campaign.State.Players[0].Lord, campaign.State.Winner) = (1, true, null, 1);
        campaign.State.Armies.RemoveAll(army => army.Owner == 0);
        string file = Path.Combine(_folder, "fallen.save");
        SaveFile.Write(file, map, campaign.State);
        Assert.NotNull(SaveFile.Load(file, content).Map.HomelandsOf(content).At(home.Position));
    }

    /// <summary>The open set leaves its land as it is, and so does whoever says nothing.</summary>
    [Fact]
    public void Nobody_has_other_land_who_says_nothing()
    {
        Assert.All(Base.Cultures.Values, culture => Assert.Null(culture.Land));
        (MapFile map, _) = Begin(Load(Culture()));
        Assert.True(map.HomelandsOf(Base).AreAsUsual);
        Assert.True((map with { Starts = [] }).HomelandsOf(Base).AreAsUsual);
    }

    [Theory]
    [InlineData("""{}""", "'land' needs an entry")]
    [InlineData("""{ "base:sand": "8f9a55" }""", "land names the unknown terrain 'base:sand'")]
    [InlineData("""{ "base:grass": "green" }""", "land, 'base:grass': color 'green' must be six hex digits")]
    [InlineData("""{ "base:grass": "#6f9a4d" }""", "land, 'base:grass': color '#6f9a4d' must be six hex digits")]
    [InlineData("""{ "base:grass": null }""", "land, 'base:grass': has no color")]
    [InlineData("""{ "base:sea": "2d567d" }""", "land cannot change 'base:sea'")]
    [InlineData("""{ "base:grass": 7 }""", "land")]
    [InlineData("""["base:grass"]""", "land")]
    [InlineData("""{ "base:grass": "e6d9b0", "base:road": "ffffff" }""", "'base:grass': has a brightness of 216. It needs from 40 to 180 of 255")]
    [InlineData("""{ "base:forest": "101810" }""", "'base:forest': has a brightness of 20. It needs from 40 to 180 of 255")]
    [InlineData("""{ "base:road": "f0e0c8" }""", "'base:road': has a brightness of 226. It needs from 40 to 210 of 255")]
    [InlineData("""{ "base:grass": "a8a060" }""", "makes 'base:grass' and 'base:road' hard to tell apart. The brightness of 'base:road' is 156 and that of 'base:grass' 155, and a road has to be 20 brighter than the ground.")]
    [InlineData("""{ "base:road": "5a4a3a" }""", "makes 'base:road' and 'base:grass' hard to tell apart. The brightness of 'base:road' is 76")]
    [InlineData("""{ "base:forest": "5a8a50" }""", "makes 'base:forest' and 'base:grass' hard to tell apart. The brightness of 'base:grass' is 132 and that of 'base:forest' 117, and open ground has to be 24 brighter than a wood.")]
    [InlineData("""{ "base:shallows": "3a6a95" }""", "makes 'base:shallows' and 'base:sea' hard to tell apart. The brightness of 'base:shallows' is 96 and that of 'base:sea' 78, and water that somebody can enter has to be 40 brighter than water that nobody can.")]
    [InlineData("""{ "base:marsh": "46704a" }""", "makes 'base:marsh' and 'base:forest' hard to tell apart. Their colors differ by 18, and need 30.")]
    [InlineData("""{ "base:hills": "709848", "base:grass": "6f9a4d" }""", "makes 'base:grass' and 'base:hills' hard to tell apart. Their colors differ by 5, and need 30.")]
    public void Land_that_makes_no_sense_says_why(string land, string expected) => Refuse(Culture($"\"land\": {land}"), expected);

    [Theory]
    [InlineData("""{ "base:gras": null }""", "sides, entry 1: land names the unknown terrain 'base:gras'")]
    [InlineData("""{ "base:road": null }""", "sides, entry 1: land, 'base:road': has no color")]
    [InlineData("""{ "base:grass": "4f9a7a" }""", "sides, entry 1: changes nothing")]
    [InlineData("""{ "base:hills": "4f9a7a" }""", "sides, entry 1: land makes 'base:grass' and 'base:hills' hard to tell apart")]
    public void The_land_of_a_side_that_makes_no_sense_says_why(string land, string expected) =>
        Refuse(Culture($$"""
            "land": { "base:grass": "4f9a7a" }, "sides": [{ "elements": ["base:fire"], "land": {{land}} }]
            """), expected);

    /// <summary>An empty list says as little as none, also where the culture has no land that it could take back.</summary>
    [Fact]
    public void A_side_with_an_empty_land_changes_nothing() =>
        Refuse(Culture("""
            "sides": [{ "elements": ["base:fire"], "land": {} }]
            """), "sides, entry 1: changes nothing");

    /// <summary>The land is compared with the usual colours, and one of those can be wrong itself. Then that is what the player reads, and nothing breaks.</summary>
    [Fact]
    public void A_terrain_without_a_colour_is_told_of_by_itself()
    {
        File.WriteAllText(Path.Combine(_folder, "terrains.json"), """[{ "id": "mod:sand", "name": "Sand", "moveCost": 60, "color": "yellow", "shape": "meadow" }]""");
        ContentException error = Assert.Throws<ContentException>(() => Load(Culture(""" "land": { "base:grass": "4f9a7a" } """)));
        Assert.Contains("mod:sand: color 'yellow' must be six hex digits", Assert.Single(error.Problems), StringComparison.Ordinal);
    }

    /// <summary>What is wrong with the land of a culture is not said again for each of its sides.</summary>
    [Fact]
    public void A_mistake_is_said_once()
    {
        ContentException error = Assert.Throws<ContentException>(() => Load(Culture("""
            "land": { "base:grass": "a8a060" }, "sides": [{ "elements": ["base:fire"], "shield": "small" }]
            """)));
        Assert.Contains("'base:road' hard to tell apart", Assert.Single(error.Problems), StringComparison.Ordinal);
    }

    /// <summary>
    /// The land that two homes share is a mixture. Whatever the checks demand of the land of each of them has to hold there too, or a
    /// road would be lost on the border.
    /// </summary>
    [Fact]
    public void Roads_and_woods_can_be_seen_on_every_border()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent, Folders.PackForTheSelfTest);
        LandTint?[] tints =
        [
            null, .. content.Cultures.Values.SelectMany(culture => content.Faiths.Keys.Select(faith => content.StyleOf(culture.Id, faith).Land)).OfType<IReadOnlyDictionary<string, string>>().Distinct()
                .Select(land => LandTint.Of(content.Terrains.Values, land)),
        ];
        Assert.True(tints.Length >= 3, "the pack of the self-test names land for a culture and for a side of it");
        Torus grid = new(64, 64);
        TerrainDef road = content.Terrains["base:road"];
        TerrainDef[] dry = [.. content.Terrains.Values.Where(terrain => terrain.Shape is not (LandShape.Road or LandShape.Water))];
        TerrainDef[] woods = [.. dry.Where(terrain => terrain.Shape == LandShape.Trees)];
        TerrainDef[] open = [.. dry.Where(terrain => terrain.Shape is LandShape.Meadow or LandShape.Plain)];
        foreach ((LandTint? one, LandTint? other) in tints.SelectMany(_ => tints, (one, other) => (one, other)))
        {
            Homelands lands = new(grid, [(new GridPoint(0, 0), one), (new GridPoint(20, 0), other)]);
            for (int x = 0; x < 64; x++)
            {
                LandTint? tint = lands.At(new GridPoint(x, 3));
                Assert.All(dry, ground => Assert.True(BrightnessOf(road) - BrightnessOf(ground) >= 19, $"the road on '{ground.Id}' at {x}"));
                Assert.All(woods, wood => Assert.All(open, ground => Assert.True(BrightnessOf(ground) - BrightnessOf(wood) >= 23, $"'{wood.Id}' on '{ground.Id}' at {x}")));

                int BrightnessOf(TerrainDef terrain) => (Rgb.Parse(terrain.Color) + (tint?.For(terrain) ?? default)).Brightness;
            }
        }
    }

    private static string[] LandOf(GameContent content, string culture, string faith) =>
        [.. content.StyleOf(culture, faith).Land!.OrderBy(land => land.Key, StringComparer.Ordinal).Select(land => $"{land.Key} {land.Value}")];

    /// <param name="fields">What the culture says beside its name, or nothing.</param>
    private static string Culture(string? fields = null) => $$"""{ "id": "mod:delta", "name": "Delta", "races": ["base:human"]{{(fields is null ? string.Empty : $", {fields}")}} }""";

    /// <summary>The first one lives in the delta and has fire in their faith.</summary>
    private static (MapFile Map, Campaign Campaign) Begin(GameContent content)
    {
        FactionDef[] factions =
        [
            .. content.ReadyMadeFactions().Zip([Delta, "base:celtic"], (faction, culture) => faction with { Culture = culture, Faith = culture == Delta ? "base:life-fire" : faction.Faith, Races = ["base:human", "base:human", "base:human"] }),
        ];
        MapFile map = MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(factions.Length), factions), seed: 5);
        return (map, map.StartCampaign(content, seed: 5, humanStart: 0));
    }

    private void Refuse(string culture, string expected)
    {
        ContentException error = Assert.Throws<ContentException>(() => Load(culture));
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    private GameContent Load(params string[] cultures)
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        File.WriteAllText(Path.Combine(_folder, "cultures.json"), $"[{string.Join(",\n", cultures)}]");
        return ContentLoader.Load(Folders.BaseContent, _folder);
    }
}
