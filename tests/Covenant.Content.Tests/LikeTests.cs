using System.Text.Json;
using System.Text.Json.Nodes;
using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>Records of packs that are like others. The rules are in docs/procedures/make-a-pack.md, "Like another one".</summary>
public sealed class LikeTests : IDisposable
{
    private const string Creatures = "units/creatures.json";
    private const string Places = "places.json";

    private const string ReedBoar = """
        { "id": "marsh:reed-boar", "like": "base:boar", "price": 230, "health": 3500, "glyph": "Rb",
          "melee": { "attack": 210 }, "look": { "skin": "4a5a3c" } }
        """;

    private static readonly GameContent Base = ContentLoader.Load(Folders.BaseContent);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-like-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>The two examples of the page.</summary>
    [Fact]
    public void A_pack_writes_only_what_is_different()
    {
        Write("marsh", Creatures, $"[{ReedBoar}]");
        Write("marsh", Places, """[{ "id": "base:boar-wood", "like": "base:boar-wood", "otherGuards": ["...", [{ "unit": "marsh:reed-boar" }]] }]""");
        GameContent content = ContentLoader.Load([Folders.BaseContent, Pack("marsh")], out IReadOnlyList<string> kept);

        UnitDef boar = Base.Units["base:boar"];
        UnitDef reedBoar = content.Units["marsh:reed-boar"];
        UnitDef written = boar with { Id = "marsh:reed-boar", Price = 230, Health = 3500, Glyph = "Rb", Melee = boar.Melee with { Attack = 210 }, Look = boar.Look! with { Skin = "4a5a3c" } };
        AssertSame(written with { Follows = null, Building = null }, reedBoar);

        PlaceDef wood = Base.Places["base:boar-wood"];
        PlaceDef wider = content.Places["base:boar-wood"];
        AssertSame(wood with { OtherGuards = wider.OtherGuards }, wider);
        Assert.Equal((wood.OtherGuards?.Count ?? 0) + 1, wider.OtherGuards!.Count);
        Assert.Equal("marsh:reed-boar", Assert.Single(wider.OtherGuards[^1]).Unit);

        // Only the new one needs a look at what it kept. Who changes something that exists knows it.
        string line = Assert.Single(kept);
        Assert.StartsWith("creatures.json: 'marsh:reed-boar' is like 'base:boar' and keeps name, role, ", line, StringComparison.Ordinal);
        Assert.Contains(" melee.intervalMs,", line, StringComparison.Ordinal);
        Assert.DoesNotContain("melee.attack", line, StringComparison.Ordinal);
        Assert.Contains(" It goes without building, follows.", line, StringComparison.Ordinal);
    }

    /// <summary>Whatever the pack adds, everything else is as it was.</summary>
    [Fact]
    public void All_others_stay_as_they_are()
    {
        Write("marsh", Creatures, $"[{ReedBoar}]");
        GameContent content = ContentLoader.Load(Folders.BaseContent, Pack("marsh"));
        Assert.All(Base.Units.Values, unit => AssertSame(unit, content.Units[unit.Id]));
        Assert.All(Base.Places.Values, place => AssertSame(place, content.Places[place.Id]));
        Assert.Equal(Base.Units.Count + 1, content.Units.Count);
    }

    /// <summary>A file with one such record is read record by record, and all of them have to come out the same as from the list as a whole.</summary>
    [Fact]
    public void Those_beside_it_are_read_as_ever()
    {
        string all = File.ReadAllText(Path.Combine(Folders.BaseContent, Creatures)).TrimEnd();
        Write("marsh", Creatures, $"{all[..all.LastIndexOf(']')].TrimEnd().TrimEnd(',')}, {ReedBoar}]");
        GameContent content = ContentLoader.Load(Folders.BaseContent, Pack("marsh"));
        Assert.All(Base.Units.Values, unit => AssertSame(unit, content.Units[unit.Id]));
        Assert.Equal(3500, content.Units["marsh:reed-boar"].Health);
    }

    /// <summary>Every creature that can be recruited, hired or is a troop of everybody makes a copy of whom nobody can have.</summary>
    [Fact]
    public void Nobody_can_recruit_a_copy_by_accident()
    {
        UnitDef[] models = [.. Base.Units.Values.Where(unit => unit.Race is not { } race || Base.Races[race].Traits is null)];
        Assert.Contains(models, unit => unit.Follows is not null);
        Assert.Contains(models, unit => unit.Mercenary);
        Assert.Contains(models, unit => unit.District is not null);
        Write("marsh", Creatures, JsonSerializer.Serialize(models.Select(unit => new { id = Copy(unit), like = unit.Id, glyph = "Co" })));
        GameContent content = ContentLoader.Load(Folders.BaseContent, Pack("marsh"));
        Assert.All(models, unit => Assert.Equal((null, null, null, false, false), Ways(content.Units[Copy(unit)])));
        Assert.All(models, unit => Assert.Equal((unit.Name, unit.Health, unit.Mana), (content.Units[Copy(unit)].Name, content.Units[Copy(unit)].Health, content.Units[Copy(unit)].Mana)));

        static string Copy(UnitDef unit) => unit.Id.Replace("base:", "marsh:", StringComparison.Ordinal);
        static (object?, string?, string?, bool, bool) Ways(UnitDef unit) => (unit.Follows, unit.Building, unit.District, unit.Mercenary, unit.Conventional);
    }

    /// <summary>What it writes itself about that, it has.</summary>
    [Fact]
    public void A_copy_can_say_who_recruits_it()
    {
        Write("marsh", Creatures, """[{ "id": "marsh:reed-boar", "like": "base:boar", "glyph": "Rb", "mercenary": true, "building": "base:larger-circle", "follows": [{ "faith": "base:water" }] }]""");
        UnitDef boar = ContentLoader.Load(Folders.BaseContent, Pack("marsh")).Units["marsh:reed-boar"];
        Assert.Equal((true, "base:larger-circle", "base:water"), (boar.Mercenary, boar.Building, Assert.Single(boar.Follows!).Faith));
    }

    /// <summary>A new unit has nothing of its model there, so there are no entries to add to, and nobody claims that there were.</summary>
    [Fact]
    public void A_copy_cannot_add_to_whom_its_model_follows()
    {
        string creature = Base.Units.Values.Where(unit => !unit.TakesFollower && unit.Follows is { Count: > 0 }).MinBy(unit => unit.Id, StringComparer.Ordinal)!.Id;
        Write("marsh", Creatures, $$"""[{ "id": "marsh:copy", "like": "{{creature}}", "glyph": "Co", "follows": ["...", { "faith": "base:water" }], "strongAgainst": ["...", "champion"] }]""");
        UnitDef copy = ContentLoader.Load([Folders.BaseContent, Pack("marsh")], out IReadOnlyList<string> kept).Units["marsh:copy"];
        Assert.Equal("base:water", Assert.Single(copy.Follows!).Faith);
        Assert.Equal([.. Base.Units[creature].StrongAgainst, UnitRole.Champion], copy.StrongAgainst);
        Assert.DoesNotContain("follows", Assert.Single(kept), StringComparison.Ordinal);
    }

    /// <summary>In one pack, and over several of them. Whoever comes later is like what it finds.</summary>
    [Fact]
    public void Models_can_be_like_others_themselves()
    {
        Write("marsh", Creatures, $$"""[{{ReedBoar}}, { "id": "marsh:old-boar", "like": "marsh:reed-boar", "glyph": "Ob", "melee": { "accuracy": 7000 } }]""");
        Write("night", Creatures, """[{ "id": "base:boar", "like": "base:boar", "armour": 15 }, { "id": "night:boar", "like": "base:boar", "glyph": "Nb" }, { "id": "night:oldest", "like": "marsh:old-boar", "glyph": "No", "health": 5000 }]""");
        GameContent content = ContentLoader.Load(Folders.BaseContent, Pack("marsh"), Pack("night"));
        Assert.Equal((3500, 210, 7000, 10), Numbers("marsh:old-boar"));
        Assert.Equal((5000, 210, 7000, 10), Numbers("night:oldest"));
        Assert.Equal(15, content.Units["night:boar"].Armour);
        Assert.Equal(Base.Units["base:boar"].Building, content.Units["base:boar"].Building);

        (int Health, int Attack, int Accuracy, int Armour) Numbers(string id) =>
            (content.Units[id].Health, content.Units[id].Melee.Attack, content.Units[id].Melee.Accuracy, content.Units[id].Armour);
    }

    /// <summary>Null brings back the usual value, if there is one, also within a part. What always has to be written says that there is none.</summary>
    [Fact]
    public void Null_takes_a_field_away()
    {
        UnitDef archer = Base.Units["base:archer"];
        Assert.NotNull(archer.Ranged);
        Assert.NotEqual(default, archer.Needs);
        Write("marsh", Creatures, """
            [{ "id": "marsh:runner", "like": "base:archer", "glyph": "Ru", "arms": null, "ranged": null, "needs": null, "look": null },
             { "id": "marsh:thrifty", "like": "base:boar", "glyph": "Th", "needs": { "drink": null } }]
            """);
        GameContent content = ContentLoader.Load(Folders.BaseContent, Pack("marsh"));
        UnitDef runner = content.Units["marsh:runner"];
        Assert.Equal((null, default, null, archer.Health), (runner.Ranged, runner.Needs, runner.Look, runner.Health));
        Assert.Equal(Base.Units["base:boar"].Needs with { Drink = 0 }, content.Units["marsh:thrifty"].Needs);
    }

    /// <summary>A list is the whole list, unless it begins with the entries of the model.</summary>
    [Fact]
    public void Lists_take_the_place_of_others_or_add_to_them()
    {
        SpellDef frost = Base.Spells["base:frost"];
        string other = Base.Faiths.Values.First(faith => faith.Elements.Contains(frost.Element) && !frost.Faiths.Contains(faith.Id)).Id;
        Write("marsh", "spells.json", $$"""[{ "id": "base:frost", "like": "base:frost", "faiths": ["...", "{{other}}"] }, { "id": "base:chill", "like": "base:chill", "faiths": ["{{other}}"] }]""");
        GameContent content = ContentLoader.Load(Folders.BaseContent, Pack("marsh"));
        Assert.NotEmpty(frost.Faiths);
        Assert.Equal([.. frost.Faiths, other], content.Spells["base:frost"].Faiths);
        Assert.Equal([other], content.Spells["base:chill"].Faiths);
        AssertSame(frost with { Faiths = content.Spells["base:frost"].Faiths }, content.Spells["base:frost"]);
    }

    [Fact]
    public void A_race_can_be_like_another_one()
    {
        RaceDef dwarf = Base.Races["base:dwarf"];
        Write("marsh", "races.json", """[{ "id": "marsh:reed-people", "like": "base:dwarf", "name": "Reed People", "traits": { "adjective": "Reed", "health": 9000 } }]""");
        GameContent content = ContentLoader.Load(Folders.BaseContent, Pack("marsh"));
        AssertSame(dwarf with { Id = "marsh:reed-people", Name = "Reed People", Traits = dwarf.Traits! with { Adjective = "Reed", Health = 9000 } }, content.Races["marsh:reed-people"]);
        AssertSame(dwarf, content.Races["base:dwarf"]);
        Assert.Equal("Reed Archer", content.Units["marsh:reed-people-archer"].Name);
    }

    /// <summary>Two races cannot take the same place, and what is told about the people of one is not true of another. Their squads can be alike.</summary>
    [Fact]
    public void A_race_like_one_that_stands_in_for_another_says_itself_where_it_does()
    {
        Write("marsh", "races.json", $$"""
            [{{MarshPack.Reedlings}},
             { "id": "marsh:saltfolk", "like": "marsh:reedfolk", "name": "Saltling", "traits": { "adjective": "Salt" }, "branch": { "of": "base:elf", "elements": ["base:fire"] } }]
            """);
        GameContent content = ContentLoader.Load([Folders.BaseContent, Pack("marsh")], out IReadOnlyList<string> kept);
        (RaceDef reed, RaceDef salt) = (content.Races[MarshPack.Reedfolk], content.Races["marsh:saltfolk"]);
        AssertSame(reed with { Id = "marsh:saltfolk", Name = "Saltling", Traits = reed.Traits! with { Adjective = "Salt" }, Branch = new("base:elf", ["base:fire"]), Kinds = null }, salt);
        Assert.Equal(3, content.Units["marsh:saltfolk-heavy-infantry"].Figures);
        Assert.EndsWith("It goes without kinds.", Assert.Single(kept), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""[{ "id": "marsh:reed-boar", "like": "base:bore", "glyph": "Rb" }]""", "creatures.json: 'marsh:reed-boar' is like 'base:bore', which nothing before it provides.")]
    [InlineData("""[{ "id": "marsh:first", "like": "marsh:second", "glyph": "Fi" }, { "id": "marsh:second", "like": "base:boar", "glyph": "Se" }]""", "'marsh:first' is like 'marsh:second', which nothing before it provides.")]
    [InlineData("""[{ "id": "marsh:self", "like": "marsh:self", "glyph": "Se" }]""", "'marsh:self' is like 'marsh:self', which nothing before it provides.")]
    [InlineData("""[{ "id": "marsh:dwarf", "like": "base:dwarf-archer", "glyph": "Dw" }]""", "'marsh:dwarf' is like 'base:dwarf-archer', which nothing before it provides.")]
    [InlineData("""[{ "id": "marsh:wood", "like": "base:boar-wood", "glyph": "Wo" }]""", "'marsh:wood' is like 'base:boar-wood', which nothing before it provides.")]
    [InlineData("""[{ "id": "marsh:reed-boar", "like": 5, "glyph": "Rb" }]""", "'marsh:reed-boar': 'like' has to be the id of another record.")]
    [InlineData("""[{ "id": "marsh:reed-boar", "like": "base:boar", "glyph": "Rb", "helth": 3500 }]""", "'marsh:reed-boar': The JSON property 'helth' could not be mapped")]
    [InlineData("""[{ "id": "marsh:reed-boar", "like": "base:boar", "glyph": "Rb", "helth": null }]""", "'marsh:reed-boar': The JSON property 'helth' could not be mapped")]
    [InlineData("""[{ "id": "marsh:reed-boar", "like": "base:boar", "glyph": "Rb", "melee": { "atack": 1 } }]""", "'marsh:reed-boar': The JSON property 'atack' could not be mapped")]
    [InlineData("""[{ "id": "marsh:reed-boar", "like": "base:boar", "glyph": "Rb", "health": null }]""", "'marsh:reed-boar': ")]
    [InlineData("""[{ "id": "marsh:reed-boar", "like": "base:boar", "glyph": "Rb", "melee": 5 }]""", "'marsh:reed-boar': ")]
    [InlineData("""[{ "id": "marsh:reed-boar", "like": "base:boar" }]""", "'marsh:reed-boar': JSON deserialization")]
    [InlineData("""[{ "like": "base:boar", "glyph": "Rb" }]""", "creatures.json: record 1: JSON deserialization")]
    [InlineData("""[null, { "id": "marsh:reed-boar", "like": "base:boar", "glyph": "Rb" }]""", "creatures.json: record 1 has to be in braces.")]
    [InlineData("""[{ "id": "marsh:reed-boar", "like": "base:boar", "glyph": "Rb" }, { "id": "marsh:reed-boar", "like": "marsh:reed-boar", "health": 4000 }]""", "id 'marsh:reed-boar' appears twice in this pack.")]
    [InlineData("""[{ "id": "marsh:reed-boar", "like": "base:boar", "glyph": "Rb", "health": -5 }]""", "marsh:reed-boar: health is -5, outside")]
    [InlineData("""[{ "id": "marsh:reed-boar", "like": "base:boar", "glyph": "Rb", "strongAgainst": ["cavalry", "..."] }]""", "'marsh:reed-boar': ")]
    [InlineData("""[{ "id": "marsh:reed-boar", "like": "base:boar", "glyph": "Rb", "name": { "en": "Reed Boar" } }]""", "'marsh:reed-boar': ")]
    [InlineData("""[{ "id": "marsh:reed-boar", "like": "base:boar", "glyph": "Rb", "health": { "most": 3500 } }]""", "'marsh:reed-boar': ")]
    [InlineData("""[{ "id": "marsh:reed-boar", "like": "base:boar", "glyph": "Rb", "strongAgainst": { "role": "cavalry" } }]""", "'marsh:reed-boar': ")]
    [InlineData("""[{ "id": "marsh:reed-boar", "like": "base:boar", "glyph": "Rb", "health": ["...", 3500] }]""", "'marsh:reed-boar': ")]
    [InlineData("""[{ "id": "marsh:reed-boar", "like": "base:boar", "glyph": "Rb", "melee": ["...", { "attack": 210 }] }]""", "'marsh:reed-boar': ")]
    [InlineData("""[{ "id": "marsh:reed-boar", "like": "base:boar", "glyph": "Rb", "strongAgainst": [null] }]""", "'marsh:reed-boar': ")]
    [InlineData("""[{ "id": null, "like": "base:boar", "glyph": "Rb" }]""", "creatures.json: record 1: ")]
    [InlineData("""[{ "id": "Reed Boar", "like": "base:boar", "glyph": "Rb" }]""", "creatures.json: id 'Reed Boar' must look like 'pack:name', in lower case.")]
    [InlineData("""[{ "id": "marsh:reed-boar", "like": "base:boar", "glyph": "Rb" ]""", "creatures.json: ")]
    [InlineData("""{ "id": "marsh:reed-boar", "like": "base:boar", "glyph": "Rb" }""", "creatures.json: ")]
    public void What_is_wrong_is_told_as_ever(string json, string expected)
    {
        Write("marsh", Creatures, json);
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, Pack("marsh")));
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    /// <summary>One mistake hides no others, not even in the same file.</summary>
    [Fact]
    public void All_mistakes_of_a_file_are_told_at_once()
    {
        Write("marsh", Creatures, """[{ "id": "marsh:one", "like": "base:bore" }, { "id": "marsh:two", "like": "base:boar", "glyph": "Tw", "helth": 1 }, { "id": "marsh:three", "like": "base:boar", "glyph": "Th", "health": 0 }]""");
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, Pack("marsh")));
        Assert.All((string[])["'marsh:one' is like", "'marsh:two': ", "marsh:three: health is 0"], problem => Assert.Contains(problem, error.Message, StringComparison.Ordinal));
    }

    /// <summary>Records hold lists, which are only equal to themselves. What they say is compared.</summary>
    private static void AssertSame<T>(T expected, T actual) => Assert.True(
        JsonNode.DeepEquals(JsonSerializer.SerializeToNode(expected, ContentJson.Options), JsonSerializer.SerializeToNode(actual, ContentJson.Options)),
        $"{JsonSerializer.Serialize(actual, ContentJson.Options)} should be {JsonSerializer.Serialize(expected, ContentJson.Options)}");

    private string Pack(string name) => Path.Combine(_folder, name);

    private void Write(string pack, string file, string json)
    {
        string path = Path.Combine(Pack(pack), file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, json);
        File.WriteAllText(Path.Combine(Pack(pack), "pack.json"), $$"""{ "id": "{{pack}}", "name": "{{pack}}", "version": "1.0.0" }""");
    }
}
