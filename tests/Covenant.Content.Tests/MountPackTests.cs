using System.Text.Json.Nodes;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content.Tests;

/// <summary>What a pack says about mounts that outlive their riders. When they do is told by the tests of battles.</summary>
public sealed class MountPackTests : IDisposable
{
    private const string LightCavalry = "base:light-cavalry";

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-mounts-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_pack_says_how_many_mounts_live()
    {
        WriteRules(rules => rules["mountsLive"] = 2500);
        WriteLook("mountFalls", true);
        GameContent content = Load();
        Assert.Equal(2500, content.Rules.MountsLive);
        Assert.Equal((false, true), (content.Units[LightCavalry].Look!.LeavesMount, content.Units["base:heavy-cavalry"].Look!.LeavesMount));
    }

    [Fact]
    public void Rules_without_a_word_about_mounts_have_the_usual_chance()
    {
        WriteRules(rules => Assert.True(rules.Remove("mountsLive")));
        Assert.Equal(FixedMath.Whole / 2, Load().Rules.MountsLive);
    }

    [Fact]
    public void Mounts_that_cannot_be_are_named()
    {
        WriteRules(rules => rules["mountsLive"] = 10_001);
        WriteLook("mountFalls", true, id: "marsh:poacher", like: "base:archer");
        ContentException error = Assert.Throws<ContentException>(Load);
        Assert.Equal(["marsh:poacher: look.mountFalls is about a mount, and there is none.", "rules: mountsLive is 10001, outside 0 to 10000."], error.Problems.Order(StringComparer.Ordinal));
    }

    private GameContent Load()
    {
        Write("pack.json", """{ "id": "marsh", "name": "Marsh", "version": "0.1.0" }""");
        return ContentLoader.Load(Folders.BaseContent, _folder);
    }

    private void WriteRules(Action<JsonObject> change)
    {
        JsonObject rules = JsonNode.Parse(File.ReadAllText(Path.Combine(Folders.BaseContent, "rules.json")))!.AsObject();
        change(rules);
        Write("rules.json", rules.ToJsonString());
    }

    /// <summary>A unit out of the open set, with one word more in its look.</summary>
    private void WriteLook(string part, bool value, string id = LightCavalry, string like = LightCavalry)
    {
        Directory.CreateDirectory(Path.Combine(_folder, "units"));
        Write(Path.Combine("units", "mounts.json"), $$"""[{ "id": "{{id}}", "glyph": "Mo", "like": "{{like}}", "look": { "{{part}}": {{(value ? "true" : "false")}} } }]""");
    }

    private void Write(string file, string text) => File.WriteAllText(Path.Combine(_folder, file), text);
}
