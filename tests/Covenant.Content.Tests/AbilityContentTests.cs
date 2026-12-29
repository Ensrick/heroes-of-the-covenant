using System.Text.Json.Nodes;
using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>Abilities are content like everything else: a pack can add and replace them, and hears what is wrong with them.</summary>
public sealed class AbilityContentTests : IDisposable
{
    private const string Units = "\"units\": [\"base:mage\"]";

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("""{ "units": [], "kind": "order", "worth": 10, "durationMs": 1000, "force": 20000 }""", "mod:cry: is for nobody.")]
    [InlineData("""{ "units": ["mod:bard"], "kind": "order", "worth": 10, "durationMs": 1000, "force": 20000 }""", "mod:cry: is for the unknown unit 'mod:bard'.")]
    [InlineData("""{ "units": ["base:wolf"], "kind": "order", "worth": 10, "durationMs": 1000, "force": 20000 }""", "mod:cry: is for champions, who fight alone, and base:wolf does not.")]
    [InlineData($$"""{ {{Units}}, "kind": "order", "worth": 10, "durationMs": 1000 }""", "mod:cry: does nothing.")]
    [InlineData($$"""{ {{Units}}, "kind": "battle", "worth": 10, "radius": 1000 }""", "mod:cry: does nothing.")]
    [InlineData($$"""{ {{Units}}, "kind": "order", "worth": 0, "force": 200 }""", "mod:cry: worth is 0, outside", "mod:cry: durationMs is 0, outside", "mod:cry: force is 200, outside")]
    [InlineData($$"""{ {{Units}}, "kind": "order", "worth": 10, "durationMs": 1000, "force": 20000, "radius": 5000 }""", "mod:cry: 'radius' says whom 'change' and 'worst' reach, and there is neither.")]
    [InlineData(
        $$"""{ {{Units}}, "kind": "order", "worth": 10, "durationMs": 1000, "worst": "light", "radius": 20000, "spared": 10, "whileFightingMs": 10 }""",
        "mod:cry: radius is 20000, outside", "mod:cry: 'spared' is not for orders.", "mod:cry: 'whileFightingMs' is not for orders.")]
    [InlineData(
        $$"""{ {{Units}}, "kind": "order", "worth": 10, "durationMs": 1000, "sweep": { "arc": 10, "targets": 1, "share": 50 } }""",
        "mod:cry: sweep.arc is 10, outside", "mod:cry: sweep.targets is 1, outside", "mod:cry: sweep.share is 50, outside")]
    [InlineData($$"""{ {{Units}}, "kind": "order", "worth": 10, "durationMs": 1000, "sweep": { "arc": 30, "targets": 12, "share": 5000 } }""", "mod:cry: sweep.targets is 12, but only")]
    [InlineData(
        $$"""{ {{Units}}, "kind": "order", "worth": 10, "durationMs": 1000, "hide": { "clear": -1, "unhurtMs": 20000, "strikesHardMs": 20000 } }""",
        "mod:cry: hide.clear is -1, outside", "mod:cry: hide.unhurtMs is 20000, outside", "mod:cry: hide.strikesHardMs is 20000, outside")]
    [InlineData($$"""{ {{Units}}, "kind": "battle", "worth": 10, "spared": 9500 }""", "mod:cry: spared is 9500, outside", "mod:cry: 'radius' has to be at least 1000")]
    [InlineData(
        $$"""{ {{Units}}, "kind": "battle", "worth": 10, "radius": 4000, "change": { "armour": 900 }, "whileFightingMs": 20000, "durationMs": 1000, "worst": "none", "force": 20000 }""",
        "mod:cry: change.armour is 900, outside", "mod:cry: whileFightingMs is 20000, outside", "mod:cry: 'durationMs' is not for what works by itself.",
        "mod:cry: 'worst' is not for what works by itself.", "mod:cry: 'force' is not for what works by itself.")]
    [InlineData($$"""{ {{Units}}, "kind": "battle", "worth": 10, "radius": 1000, "change": { "supply": 2500 } }""", "mod:cry: change.supply is how many shots somebody brings")]
    [InlineData($$"""{ {{Units}}, "kind": "battle", "worth": 10, "radius": 1000, "spared": 100, "quiet": 5000 }""", "mod:cry: 'quiet' is not for battles.")]
    [InlineData($$"""{ {{Units}}, "kind": "march" }""", "mod:cry: does nothing.")]
    [InlineData(
        $$"""{ {{Units}}, "kind": "march", "quiet": 10000, "worth": 10, "spared": 10 }""",
        "mod:cry: quiet is 10000, outside", "mod:cry: 'worth' is not for the map.", "mod:cry: 'spared' is not for the map.")]
    [InlineData($$"""{ {{Units}}, "kind": "march", "quiet": 5000, "tends": 25 }""", "mod:cry: has 'quiet' and 'tends', and one ability is one thing.")]
    [InlineData($$"""{ {{Units}}, "kind": "march", "tends": 2000 }""", "mod:cry: tends is 2000, outside")]
    [InlineData($$"""{ {{Units}}, "kind": "march", "quiet": 5000, "deed": "steal" }""", "mod:cry: 'deed' is not for a march.")]
    [InlineData($$"""{ {{Units}}, "kind": "battle", "worth": 10, "radius": 1000, "spared": 100, "deed": "steal" }""", "mod:cry: 'deed' is not for battles.")]
    [InlineData($$"""{ {{Units}}, "kind": "deed" }""", "mod:cry: needs 'deed', which says what it does.")]
    [InlineData($$"""{ {{Units}}, "kind": "deed", "deed": "steal", "quiet": 5000, "worth": 10 }""", "mod:cry: 'quiet' is not for deeds.", "mod:cry: 'worth' is not for the map.")]
    [InlineData($$"""{ {{Units}}, "kind": "deed", "deed": "murder" }""", "abilities.json")]
    [InlineData($$"""{ {{Units}}, "kind": "song", "worth": 10 }""", "abilities.json")]
    public void An_ability_that_makes_no_sense_is_refused(string ability, params string[] expected)
    {
        ContentException error = Assert.Throws<ContentException>(() => LoadWith(Named("cry", ability)));
        Assert.All(expected, problem => Assert.Contains(problem, error.Message, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("reach", "10", "deeds.reach is 10, outside")]
    [InlineData("movement", "-1", "deeds.movement is -1, outside")]
    [InlineData("odds", "[]", "deeds.odds needs 1 to 8 numbers that fall.")]
    [InlineData("odds", "[5000, 5000]", "deeds.odds needs 1 to 8 numbers that fall.")]
    [InlineData("odds", "[11000, 0]", "deeds.odds is 11000, outside", "deeds.odds is 0, outside")]
    [InlineData("harm", "10000", "deeds.harm is 10000, outside")]
    [InlineData("watch", "51", "deeds.watch is 51, outside")]
    [InlineData("stolenTurns", "0", "deeds.stolenTurns is 0, outside")]
    [InlineData("sabotagedTurns", "21", "deeds.sabotagedTurns is 21, outside")]
    [InlineData("lairShare", "10001", "deeds.lairShare is 10001, outside")]
    [InlineData("lairMost", "-1", "deeds.lairMost is -1, outside")]
    [InlineData("strongLair", "0", "deeds.strongLair is 0, outside")]
    [InlineData("easierAt", "[5, 3]", "deeds.easierAt needs levels that rise.")]
    [InlineData("easierAt", "[1]", "deeds.easierAt is 1, outside")]
    public void Rules_for_deeds_that_make_no_sense_are_refused(string number, string value, params string[] expected)
    {
        ContentException error = Assert.Throws<ContentException>(() => LoadWithRules(rules => rules["deeds"]![number] = JsonNode.Parse(value)));
        Assert.All(expected, problem => Assert.Contains($"rules: {problem}", error.Message, StringComparison.Ordinal));
    }

    /// <summary>A pack can take all deeds out of the game, but then nobody can have an ability for one.</summary>
    [Fact]
    public void Without_rules_for_deeds_there_is_no_ability_for_any()
    {
        ContentException error = Assert.Throws<ContentException>(() => LoadWithRules(rules => rules.Remove("deeds")));
        Assert.Contains("base:steal: is a deed, and the rules have no 'deeds'.", error.Message, StringComparison.Ordinal);
    }

    /// <summary>More would be hard to choose from, and there is no room for them on the screen.</summary>
    [Fact]
    public void Nobody_has_more_orders_than_there_is_room_for()
    {
        const string Cry = $$"""{ {{Units}}, "kind": "order", "worth": 10, "durationMs": 1000, "force": 20000 }""";
        GameContent content = LoadWith(Named("one", Cry), Named("two", Cry));
        Assert.Equal(["mod:one", "mod:two"], content.AbilitiesOf(content.Units["base:mage"]).Where(ability => ability.Kind == AbilityKind.Order).Select(ability => ability.Id));
        ContentException error = Assert.Throws<ContentException>(() => LoadWith(Named("one", Cry), Named("two", Cry), Named("three", Cry)));
        Assert.Contains("base:mage: has 3 abilities for orders, and there is room for 2.", error.Message, StringComparison.Ordinal);
    }

    /// <summary>First what is done by a click, and of each kind the most precious one.</summary>
    [Fact]
    public void The_abilities_of_a_champion_are_always_in_the_same_order()
    {
        GameContent content = LoadWith(
            Named("a", $$"""{ {{Units}}, "kind": "battle", "worth": 90, "radius": 4000, "spared": 100 }"""),
            Named("b", $$"""{ {{Units}}, "kind": "order", "worth": 10, "durationMs": 1000, "force": 20000 }"""),
            Named("c", $$"""{ {{Units}}, "kind": "order", "worth": 20, "durationMs": 1000, "force": 20000 }"""));
        Assert.Equal(["mod:c", "mod:b", "mod:a"], content.AbilitiesOf(content.Units["base:mage"]).Select(ability => ability.Id).Where(id => id.StartsWith("mod:", StringComparison.Ordinal)));

        // Whoever takes other abilities along gets those, and not what was sorted before.
        Assert.Empty((content with { Abilities = System.Collections.Frozen.FrozenDictionary<string, AbilityDef>.Empty }).AbilitiesOf(content.Units["base:mage"]));
    }

    private static string Named(string name, string ability) => $$"""{ "id": "mod:{{name}}", "name": "{{name}}", {{ability.TrimStart()[1..]}}""";

    private GameContent LoadWithRules(Action<JsonObject> change)
    {
        JsonObject rules = JsonNode.Parse(File.ReadAllText(Path.Combine(Folders.BaseContent, "rules.json")))!.AsObject();
        change(rules);
        File.WriteAllText(Path.Combine(_folder, "rules.json"), rules.ToJsonString());
        return LoadWith();
    }

    private static string WithoutOrders(string path) => $$"""{ "id": "{{path}}", "name": "Path", {{Units}}, "steps": [{ "mana": 1 }, { "mana": 1 }, { "mana": 1 }] }""";

    private GameContent LoadWith(params string[] abilities)
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        File.WriteAllText(Path.Combine(_folder, "abilities.json"), $"[{string.Join(',', abilities)}]");

        // Two paths of the open set give a mage orders, and then there is no room for those of the pack.
        File.WriteAllText(Path.Combine(_folder, "paths.json"), $"[{WithoutOrders("base:mage-and-rogue")}, {WithoutOrders("base:mage-and-warrior")}]");
        return ContentLoader.Load(Folders.BaseContent, _folder);
    }
}
