using System.Text.Json;
using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>A pack can have a large sheet of somebody for the panel that says all about them. See docs/procedures/make-a-pack.md.</summary>
public sealed class PortraitTests : IDisposable
{
    private const string Fine = """{ "file": "sheets/portrait.png", "width": 20, "height": 25, "columns": 4, "x": 10, "y": 24, "frames": 9, "framesPerSecond": 12, "scale": 16 }""";
    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public PortraitTests()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "sheets"));
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1" }""");
        WritePng("any.png", width: 40, height: 30);
        WritePng("portrait.png", width: 80, height: 75);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_record_of_pictures_can_name_a_portrait_with_a_speed_and_a_scale_of_its_own()
    {
        Write(Fine);
        SpriteDef sprites = Assert.Single(ContentLoader.Load(Folders.BaseContent, _folder).Sprites).Value;
        string file = Path.GetFullPath(Path.Combine(_folder, "sheets", "portrait.png"));
        Assert.Equal(new PortraitDef(file, Width: 20, Height: 25, Columns: 4, X: 10, Y: 24, Frames: 9, FramesPerSecond: 12, Scale: 16), sprites.Portrait);
        Assert.Equal(new SpriteSheet(file, 20, 25, 4, 10, 24) { Rows = 3 }, sprites.Portrait!.Sheet());
        Assert.Equal((24, 2), (sprites.FramesPerSecond, sprites.Scale));
        Assert.Contains("\"portrait\"", JsonSerializer.Serialize(sprites, ContentJson.Options), StringComparison.Ordinal);
        Assert.Equal(sprites.Portrait, JsonSerializer.Deserialize<SpriteDef>(JsonSerializer.Serialize(sprites, ContentJson.Options), ContentJson.Options)!.Portrait);
    }

    [Fact]
    public void Nobody_needs_a_portrait()
    {
        Write(portrait: null);
        SpriteDef sprites = Assert.Single(ContentLoader.Load(Folders.BaseContent, _folder).Sprites).Value;
        Assert.Null(sprites.Portrait);
        Assert.DoesNotContain("portrait", JsonSerializer.Serialize(sprites, ContentJson.Options), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"frames\": 9", "\"frames\": 0", "frames is 0, outside 1 to 1000.")]
    [InlineData("\"frames\": 9", "\"frames\": 13", "'sheets/portrait.png' is 80 x 75 pixels. Its frames need 80 x 100, and no more than 8192 each way.")]
    [InlineData("\"framesPerSecond\": 12", "\"framesPerSecond\": 0", "framesPerSecond is 0, outside 1 to 120.")]
    [InlineData("\"scale\": 16", "\"scale\": 17", "scale is 17, outside 1 to 16.")]
    [InlineData("\"columns\": 4", "\"columns\": 0", "'sheets/portrait.png': columns is 0, outside 1 to 8192.")]
    [InlineData("portrait.png", "nobody.png", "'sheets/nobody.png' is not a .png or .dds file in this pack.")]
    public void A_portrait_that_cannot_be_shown_is_named(string right, string wrong, string problem)
    {
        Write(Fine.Replace(right, wrong, StringComparison.Ordinal));
        Assert.Equal([$"sprites.json: base:archer: portrait: {problem}"], Problems());
    }

    [Fact]
    public void A_mount_alone_has_no_portrait()
    {
        Write(Fine, more: "\"figureOnly\": true, ");
        Assert.Contains("sprites.json: base:archer has a 'portrait', but nobody ever looks at a mount alone.", Problems());
    }

    /// <summary>As for every other sheet, the loader counts them.</summary>
    [Fact]
    public void Nobody_says_how_many_rows_a_portrait_has()
    {
        Write(Fine.Replace("\"frames\"", "\"rows\": 3, \"frames\"", StringComparison.Ordinal));
        Assert.Contains("rows", Assert.Single(Problems()), StringComparison.Ordinal);
    }

    private IReadOnlyList<string> Problems() => Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Problems;

    private void Write(string? portrait, string more = "")
    {
        string views = string.Join(", ", Enumerable.Repeat("""{ "file": "sheets/any.png", "width": 10, "height": 15, "columns": 4, "x": 5, "y": 14 }""", 8));
        string motions = string.Join(", ", ((string[])["idle", "walk", "attack", "die"]).Select(action => $$"""{ "action": "{{action}}", "frames": 5, "stride": {{(action == "walk" ? 900 : 0)}}, "views": [{{views}}] }"""));
        File.WriteAllText(
            Path.Combine(_folder, "sprites.json"),
            $$"""[{ "unit": "base:archer", {{more}}"framesPerSecond": 24, "scale": 2, {{(portrait is null ? string.Empty : $"\"portrait\": {portrait}, ")}}"motions": [{{motions}}] }]""");
    }

    /// <summary>Only the beginning of a picture, which has its measures.</summary>
    private void WritePng(string file, byte width, byte height) => File.WriteAllBytes(
        Path.Combine(_folder, "sheets", file), [0x89, .. "PNG\r\n"u8, 0x1A, (byte)'\n', 0, 0, 0, 13, .. "IHDR"u8, 0, 0, 0, width, 0, 0, 0, height]);
}
