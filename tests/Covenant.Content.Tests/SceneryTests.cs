using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

public sealed class SceneryTests : IDisposable
{
    private const string Manifest = """
        {
          "place": "base:village", "canvas": [96, 48], "pivot": [48, 21.5], "fps": 4,
          "atlas": { "file": "wheel.png", "cell": [8, 8], "columns": 3, "rows": 2, "frames": 5, "pivot": [4, 4] },
          "parts": [
            { "fromTier": 1, "centre": [20, 10], "initialCell": 4, "cellsPerSecond": 8, "sizePixels": 10 },
            { "fromTier": 2, "centre": [64.25, 20], "initialCell": 0, "cellsPerSecond": 2, "sizePixels": 8 }
          ],
          "tiers": { "1": "one.png", "2": "two.png" }
        }
        """;

    private const string Growing = """
        {
          "place": "base:village", "culture": "base:norse", "canvas": [96, 48], "pivot": [48, 21.5],
          "grownBy": ["base:guardhouse", "base:guards-quarters"], "tiers": { "1": "one.png", "3": "two.png" }
        }
        """;

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-scenery-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Parts_keep_their_own_speeds_and_never_use_the_empty_cell_at_the_end()
    {
        string folder = Write(_folder, Manifest.Replace("\"fps\": 4", "\"fps\": 4, \"widthPixels\": 72, \"pixelsPerMetre\": 22.857, \"road\": [12.5, 40]", StringComparison.Ordinal));
        ContentLoader.Load(Folders.BaseContent, _folder);
        SceneryDef picture = SceneryFiles.In([_folder])[("base:village", null, null)];
        Assert.Equal(Path.Combine(folder, "wheel.png"), picture.Atlas!.File);
        Assert.Equal(Path.Combine(folder, "two.png"), picture.Tiers[2]);
        Assert.Equal(64.25f, picture.Parts![1].Centre[0]);
        Assert.Equal(72, picture.WidthPixels);
        Assert.Equal(22.857f, picture.PixelsPerMetre);
        Assert.Equal([12.5f, 40], picture.Road!);
        Assert.Equal((4, 0), FramesAt(0));
        Assert.Equal((4, 0), FramesAt(0.24));
        Assert.Equal((1, 0), FramesAt(0.25));
        Assert.Equal((3, 1), FramesAt(0.5));
        Assert.Equal((4, 0), FramesAt(2.5));

        (int Fast, int Slow) FramesAt(double seconds) => (picture.FrameAt(picture.Parts[0], seconds), picture.FrameAt(picture.Parts[1], seconds));
    }

    [Fact]
    public void Two_places_can_start_at_different_points_and_keep_the_same_speed()
    {
        Write(_folder);
        SceneryDef picture = SceneryFiles.In([_folder])[("base:village", null, null)];
        SceneryPart wheel = picture.Parts![0];
        Assert.Equal((0, 2), FramesAt(0));
        Assert.Equal((2, 4), FramesAt(0.25));
        Assert.Equal((4, 1), FramesAt(0.5));

        (int One, int Other) FramesAt(double seconds) => (picture.FrameAt(wheel, seconds, phase: 2), picture.FrameAt(wheel, seconds, phase: 5));
    }

    [Fact]
    public void The_last_usable_picture_wins()
    {
        string later = Path.Combine(_folder, "later");
        Assert.Empty(SceneryFiles.In([_folder]));
        string first = Write(_folder);
        string last = Write(later);
        Assert.Equal(Path.Combine(last, "one.png"), Chosen());
        File.WriteAllText(Path.Combine(last, "wheel.png"), "broken");
        Assert.Equal(Path.Combine(first, "one.png"), Chosen());

        string Chosen() => Assert.Single(SceneryFiles.In([_folder, later])).Value.Tiers[1];
    }

    [Fact]
    public void A_broken_manifest_does_not_hide_other_pictures_or_prevent_play()
    {
        string broken = Directory.CreateDirectory(Path.Combine(_folder, "scenery", "broken")).FullName;
        File.WriteAllText(Path.Combine(broken, "manifest.json"), "{");
        Write(_folder);
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Contains("scenery/broken/manifest.json", error.Message, StringComparison.Ordinal);
        ContentLoader.LoadToPlay([Folders.BaseContent, _folder]);
        Assert.Equal(("base:village", null, null), Assert.Single(SceneryFiles.In([_folder])).Key);
    }

    [Theory]
    [InlineData("\"fps\": 4", "\"fps\": 0", "fps")]
    [InlineData("\"fps\": 4", "\"fps\": 4, \"widthPixels\": 97", "widthPixels")]
    [InlineData("\"fps\": 4", "\"fps\": 4, \"pixelsPerMetre\": 0", "pixelsPerMetre")]
    [InlineData("\"fps\": 4", "\"fps\": 4, \"pixelsPerMetre\": 1001", "pixelsPerMetre")]
    [InlineData("\"fps\": 4", "\"fps\": 4, \"road\": [97, 40]", "road")]
    [InlineData("\"fps\": 4", "\"fps\": 4, \"road\": [12]", "road")]
    [InlineData("\"columns\": 3", "\"columns\": 2147483647", "atlas")]
    [InlineData("\"frames\": 5", "\"frames\": 7", "atlas")]
    [InlineData("\"frames\": 5", "\"frames\": 1", "atlas")]
    [InlineData("\"cellsPerSecond\": 8", "\"cellsPerSecond\": 40", "parts[0]")]
    [InlineData("[8, 8]", "[8]", "atlas")]
    [InlineData("[4, 4]", "[9, 4]", "atlas")]
    [InlineData("\"fromTier\": 1", "\"fromTier\": 2", "tier 1")]
    [InlineData("\"initialCell\": 4", "\"initialCell\": 5", "parts[0]")]
    [InlineData("[64.25, 20]", "[64.25, 200]", "parts[1]")]
    [InlineData("\"1\":", "\"3\":", "tiers")]
    [InlineData("\"two.png\"", "null", ".png")]
    [InlineData("wheel.png", "../wheel.png", "beside")]
    [InlineData("wheel.png", "Wheel.png", "beside")]
    [InlineData("wheel.png", "one.png", "24 x 16")]
    [InlineData("two.png", "wheel.png", "96 x 48")]
    [InlineData("\"fps\": 4", "\"unknown\": 4", "unknown")]
    public void An_unusable_picture_is_named_by_the_checker_and_left_out_of_the_game(string right, string wrong, string problem)
    {
        Write(_folder, Manifest.Replace(right, wrong, StringComparison.Ordinal));
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Contains(problem, error.Message, StringComparison.Ordinal);
        Assert.Empty(SceneryFiles.In([_folder]));
    }

    [Fact]
    public void A_picture_without_moving_parts_grows_with_the_buildings_of_the_place()
    {
        Write(_folder, Growing);
        ContentLoader.Load(Folders.BaseContent, _folder);
        SceneryDef picture = SceneryFiles.In([_folder])[("base:village", "base:norse", null)];
        Assert.Null(picture.Atlas);
        Assert.Equal(1, picture.TierWith(null));
        Assert.Equal(1, picture.TierWith(["base:barracks"]));
        Assert.Equal(1, picture.TierWith(["base:guardhouse"]));
        Assert.Equal(3, picture.TierWith(["base:guards-quarters", "base:barracks", "base:guardhouse"]));
    }

    [Fact]
    public void One_culture_can_have_a_picture_of_its_own_beside_that_of_everybody()
    {
        Write(_folder);
        Write(_folder, Growing, "own");
        ContentLoader.Load(Folders.BaseContent, _folder);
        IReadOnlyDictionary<(string Place, string? Culture, string? Terrain), SceneryDef> pictures = SceneryFiles.In([_folder]);
        Assert.Equal(2, pictures.Count);
        Assert.NotNull(pictures[("base:village", null, null)].Atlas);
        Assert.Null(pictures[("base:village", "base:norse", null)].Atlas);
    }

    [Fact]
    public void A_place_shows_the_picture_for_the_terrain_that_it_stands_on()
    {
        Write(_folder);
        Write(_folder, OnTerrains("\"base:forest\", \"base:marsh\""), "wooded");
        ContentLoader.Load(Folders.BaseContent, _folder);
        IReadOnlyDictionary<(string Place, string? Culture, string? Terrain), SceneryDef> pictures = SceneryFiles.In([_folder]);
        Assert.Equal("wooded", Chosen("base:norse", "base:forest"));
        Assert.Equal("wooded", Chosen(null, "base:marsh"));
        Assert.Equal("wooded", Chosen(null, "base:hills", "base:grass", "base:forest"));
        Assert.Equal("wheels", Chosen("base:norse", "base:hills", "base:grass"));

        string? Chosen(string? culture, params string[] terrains) => FolderOf(pictures.For("base:village", culture, terrains));
    }

    [Fact]
    public void The_closest_of_several_terrains_with_a_picture_counts()
    {
        Write(_folder, OnTerrains("\"base:forest\""));
        Write(_folder, OnTerrains("\"base:marsh\""), "marshy");
        IReadOnlyDictionary<(string Place, string? Culture, string? Terrain), SceneryDef> pictures = SceneryFiles.In([_folder]);
        Assert.Equal("marshy", FolderOf(pictures.For("base:village", null, ["base:hills", "base:marsh", "base:forest"])));
        Assert.Equal("wheels", FolderOf(pictures.For("base:village", null, ["base:forest", "base:marsh"])));
        Assert.Null(pictures.For("base:village", null, ["base:hills"]));
    }

    /// <summary>The forest lies this far to the right and below. The map has no edges, so the corner is close, too.</summary>
    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(1, 0, true)]
    [InlineData(2, 2, true)]
    [InlineData(-2, -1, true)]
    [InlineData(3, 0, false)]
    [InlineData(-3, 2, false)]
    public void A_terrain_counts_up_to_two_tiles_away(int right, int below, bool isClose)
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent);
        Torus grid = new(20, 20);
        GridPoint place = new(1, 1);
        GridPoint forest = grid.Offset(place, new GridPoint(right, below));
        IReadOnlyList<string> terrains = SceneryFiles.TerrainsAround(grid, place, tile => content.Terrains[tile == forest ? "base:forest" : "base:hills"]);
        Assert.Equal(isClose, terrains.Contains("base:forest"));
        Assert.Equal(forest == place ? "base:forest" : "base:hills", terrains[0]);
    }

    [Fact]
    public void The_picture_of_a_culture_comes_before_one_for_a_terrain()
    {
        Write(_folder);
        Write(_folder, OnTerrains("\"base:forest\""), "wooded");
        Write(_folder, Growing, "own");
        Write(_folder, OnTerrains("\"base:marsh\"", Growing), "own-on-marsh");
        ContentLoader.Load(Folders.BaseContent, _folder);
        IReadOnlyDictionary<(string Place, string? Culture, string? Terrain), SceneryDef> pictures = SceneryFiles.In([_folder]);
        Assert.Equal("own", FolderOf(pictures.For("base:village", "base:norse", ["base:forest"])));
        Assert.Equal("own-on-marsh", FolderOf(pictures.For("base:village", "base:norse", ["base:marsh"])));
        Assert.Equal("wooded", FolderOf(pictures.For("base:village", "base:celtic", ["base:forest"])));
        Assert.Null(pictures.For("base:town", "base:norse", ["base:forest"]));
    }

    [Theory]
    [InlineData("\"base:forest\", \"other:missing\"", "unknown terrain 'other:missing'")]
    [InlineData("\"base:forest\", \"base:forest\"", "appears twice")]
    [InlineData("", "terrains must name at least one")]
    public void The_checker_names_what_is_wrong_with_the_terrains_of_a_picture(string terrains, string problem)
    {
        Write(_folder, OnTerrains(terrains));
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Contains(problem, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Two_pictures_of_a_pack_cannot_share_a_terrain()
    {
        Write(_folder, OnTerrains("\"base:forest\", \"base:marsh\""));
        Write(_folder, OnTerrains("\"base:hills\", \"base:marsh\""), "wooded");
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Contains("scenery/wooded/manifest.json: 'base:village' appears twice", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("base:norse", "other:missing", "unknown culture 'other:missing'")]
    [InlineData("base:guardhouse", "other:missing", "unknown building 'other:missing'")]
    [InlineData("base:guardhouse", "base:guards-quarters", "different buildings")]
    [InlineData("\"tiers\"", "\"fps\": 4, \"tiers\"", "need an atlas")]
    [InlineData("\"1\":", "\"2\":", "tiers must include 1")]
    public void The_checker_names_what_is_wrong_with_a_picture_that_grows(string right, string wrong, string problem)
    {
        Write(_folder, Growing.Replace(right, wrong, StringComparison.Ordinal));
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Contains(problem, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_checker_names_unknown_places()
    {
        Write(_folder, Manifest.Replace("base:village", "other:missing", StringComparison.Ordinal));
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Contains("other:missing", error.Message, StringComparison.Ordinal);
    }

    private static string OnTerrains(string terrains, string manifest = Manifest) =>
        manifest.Replace("\"canvas\"", $"\"terrains\": [{terrains}], \"canvas\"", StringComparison.Ordinal);

    private static string? FolderOf(SceneryDef? picture) => picture is null ? null : Path.GetFileName(Path.GetDirectoryName(picture.Tiers[1]));

    private static string Write(string pack, string manifest = Manifest, string name = "wheels")
    {
        string folder = Directory.CreateDirectory(Path.Combine(pack, "scenery", name)).FullName;
        File.WriteAllText(Path.Combine(pack, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1" }""");
        File.WriteAllText(Path.Combine(folder, "manifest.json"), manifest);
        WritePng("one.png", 96, 48);
        WritePng("two.png", 96, 48);
        WritePng("wheel.png", 24, 16);
        return folder;

        void WritePng(string file, byte width, byte height) => File.WriteAllBytes(
            Path.Combine(folder, file), [0x89, .. "PNG\r\n"u8, 0x1A, (byte)'\n', 0, 0, 0, 13, .. "IHDR"u8, 0, 0, 0, width, 0, 0, 0, height]);
    }
}
