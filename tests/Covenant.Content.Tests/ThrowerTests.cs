using System.Text.Json.Nodes;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content.Tests;

/// <summary>
/// Units of packs whose shots do damage of an element or burst over an area. The open set has none, so both of these are the examples
/// of docs/procedures/make-a-pack.md, "Somebody who throws at crowds".
/// </summary>
public sealed class ThrowerTests : IDisposable
{
    private const string Creatures = "units/creatures.json";

    private const string KettleOgre = """
        {
          "id": "marsh:kettle-ogre", "like": "base:ogre", "name": "Kettle Ogre", "glyph": "Ko", "price": 240,
          "ranged": {
            "attack": 400, "intervalMs": 3000, "range": 6000, "shots": 3, "projectileSpeed": 10000, "accuracy": 8000, "force": 2000,
            "element": "base:water", "burst": { "radius": 1000, "share": 5000 }
          },
          "look": { "shot": "javelin" }
        }
        """;

    private const string PotThrower = """
        {
          "id": "marsh:pot-thrower", "like": "base:skirmisher", "name": "Pot Thrower", "glyph": "Pt",
          "ranged": { "attack": 120, "element": "base:water", "burst": { "radius": 800, "share": 5000 } }
        }
        """;

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-thrower-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_pack_can_have_somebody_who_throws_at_crowds()
    {
        GameContent content = Load($"[{KettleOgre}, {PotThrower}]");
        Assert.Equal(new RangedDef(400, 3000, 6000, 3, 10000, 8000, 2000, Element: "base:water", Burst: new(1000, 5000)), content.Units["marsh:kettle-ogre"].Ranged);

        // The second one takes the rest from its model.
        RangedDef javelins = content.Units["base:skirmisher"].Ranged!;
        Assert.Equal(javelins with { Attack = 120, Element = "base:water", Burst = new(800, 5000) }, content.Units["marsh:pot-thrower"].Ranged);
        Assert.All(content.Units.Values.Where(unit => unit.Id.StartsWith("base:", StringComparison.Ordinal)), unit => Assert.Equal((null, null), (unit.Ranged?.Element, unit.Ranged?.Burst)));
    }

    /// <summary>Every race has a version of its own of a type of troops, and it throws the same.</summary>
    [Fact]
    public void The_version_of_a_race_throws_the_same()
    {
        GameContent content = Load("""[{ "id": "base:skirmisher", "like": "base:skirmisher", "ranged": { "element": "base:water", "burst": { "radius": 800, "share": 5000 } } }]""");
        UnitDef[] versions = [.. content.Units.Values.Where(unit => unit.Type == "base:skirmisher")];
        Assert.True(versions.Length > 1);
        Assert.All(versions, unit => Assert.Equal(("base:water", new BurstDef(800, 5000)), (unit.Ranged!.Element, unit.Ranged.Burst)));
    }

    /// <summary>No bowyer makes anything out of an element, but a hand weapon and armour are of use to everybody with arms.</summary>
    [Fact]
    public void Better_bows_and_arrows_are_only_for_shots_of_steel()
    {
        GameContent content = Load($$"""
            [{{PotThrower}}, { "id": "marsh:scatterer", "like": "base:skirmisher", "glyph": "Sc", "ranged": { "burst": { "radius": 800, "share": 5000 } } }]
            """);
        Assert.Equal([GearKind.Weapon, GearKind.Armour], KindsOf("marsh:pot-thrower"));
        Assert.Equal(KindsOf("base:skirmisher"), KindsOf("marsh:scatterer"));
        Assert.Equal(Kit.Kinds.Order(), KindsOf("base:skirmisher"));

        UnitDef thrower = content.Units["marsh:pot-thrower"];
        Assert.Empty(content.CraftOf(thrower, new Kit(0, Bow: 3, Arrows: 3)));
        Assert.NotEmpty(content.CraftOf(thrower, new Kit(3)));

        GearKind[] KindsOf(string unit) => [.. Kit.Kinds.Where(kind => GameContent.Uses(content.Units[unit], kind)).Order()];
    }

    [Theory]
    [InlineData("\"radius\": 1000", "\"radius\": 499", "marsh:kettle-ogre: ranged.burst.radius is 499, outside 500 to 4000.")]
    [InlineData("\"radius\": 1000", "\"radius\": 4001", "marsh:kettle-ogre: ranged.burst.radius is 4001, outside 500 to 4000.")]
    [InlineData("\"share\": 5000", "\"share\": 900", "marsh:kettle-ogre: ranged.burst.share is 900, outside 1000 to 10000.")]
    [InlineData("\"share\": 5000", "\"share\": 10001", "marsh:kettle-ogre: ranged.burst.share is 10001, outside 1000 to 10000.")]
    [InlineData("\"radius\": 1000, \"share\": 5000", "\"radius\": 1000", "'marsh:kettle-ogre': ")]
    [InlineData("\"radius\": 1000", "\"radios\": 1000", "'marsh:kettle-ogre': ")]
    [InlineData("base:water", "base:watr", "marsh:kettle-ogre: unknown element 'base:watr'.")]
    [InlineData("\"force\": 2000", "\"offence\": 20", "marsh:kettle-ogre: ranged.offence goes through defence, and ranged.element ignores defence anyway. Leave one out.")]
    public void What_is_wrong_is_told(string text, string instead, string expected)
    {
        Assert.Contains(text, KettleOgre, StringComparison.Ordinal);
        ContentException error = Assert.Throws<ContentException>(() => Load($"[{KettleOgre.Replace(text, instead, StringComparison.Ordinal)}]"));
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    /// <summary>The limits themselves, and either of the two without the other.</summary>
    [Theory]
    [InlineData("""{ "element": "base:water" }""")]
    [InlineData("""{ "burst": { "radius": 500, "share": 1000 } }""")]
    [InlineData("""{ "offence": 20, "burst": { "radius": 4000, "share": 10000 } }""")]
    public void Either_goes_without_the_other(string ranged) =>
        Assert.NotNull(Load($$"""[{ "id": "marsh:pot-thrower", "like": "base:skirmisher", "glyph": "Pt", "ranged": {{ranged}} }]""").Units["marsh:pot-thrower"].Ranged);

    [Theory]
    [InlineData(-1)]
    [InlineData((10 * FixedMath.Whole) + 1)]
    public void The_rules_say_within_limits_how_many_stand_close(int burst)
    {
        JsonNode rules = JsonNode.Parse(File.ReadAllText(Path.Combine(Folders.BaseContent, "rules.json")))!;
        rules["pricing"]!["burst"] = burst;
        Write("rules.json", rules.ToJsonString());
        ContentException error = Assert.Throws<ContentException>(() => Load("[]"));
        Assert.Contains($"rules: pricing.burst is {burst}, outside 0 to 100000.", error.Message, StringComparison.Ordinal);
    }

    private GameContent Load(string creatures)
    {
        Write(Creatures, creatures);
        Write("pack.json", """{ "id": "marsh", "name": "Marsh", "version": "1.0.0" }""");
        return ContentLoader.Load(Folders.BaseContent, _folder);
    }

    private void Write(string file, string json)
    {
        string path = Path.Combine(_folder, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, json);
    }
}
