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
        string folder = Write(_folder, Manifest.Replace("\"fps\": 4", "\"fps\": 4, \"widthPixels\": 72", StringComparison.Ordinal));
        ContentLoader.Load(Folders.BaseContent, _folder);
        SceneryDef picture = SceneryFiles.In([_folder])[("base:village", null)];
        Assert.Equal(Path.Combine(folder, "wheel.png"), picture.Atlas!.File);
        Assert.Equal(Path.Combine(folder, "two.png"), picture.Tiers[2]);
        Assert.Equal(64.25f, picture.Parts![1].Centre[0]);
        Assert.Equal(72, picture.WidthPixels);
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
        SceneryDef picture = SceneryFiles.In([_folder])[("base:village", null)];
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
        Assert.Equal(("base:village", null), Assert.Single(SceneryFiles.In([_folder])).Key);
    }

    [Theory]
    [InlineData("\"fps\": 4", "\"fps\": 0", "fps")]
    [InlineData("\"fps\": 4", "\"fps\": 4, \"widthPixels\": 97", "widthPixels")]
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
        SceneryDef picture = SceneryFiles.In([_folder])[("base:village", "base:norse")];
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
        string own = Directory.CreateDirectory(Path.Combine(_folder, "scenery", "own")).FullName;
        File.WriteAllText(Path.Combine(own, "manifest.json"), Growing);
        File.Copy(Path.Combine(_folder, "scenery", "wheels", "one.png"), Path.Combine(own, "one.png"));
        File.Copy(Path.Combine(_folder, "scenery", "wheels", "two.png"), Path.Combine(own, "two.png"));
        ContentLoader.Load(Folders.BaseContent, _folder);
        IReadOnlyDictionary<(string Place, string? Culture), SceneryDef> pictures = SceneryFiles.In([_folder]);
        Assert.Equal(2, pictures.Count);
        Assert.NotNull(pictures[("base:village", null)].Atlas);
        Assert.Null(pictures[("base:village", "base:norse")].Atlas);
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

    private static string Write(string pack, string manifest = Manifest)
    {
        string folder = Directory.CreateDirectory(Path.Combine(pack, "scenery", "wheels")).FullName;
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
