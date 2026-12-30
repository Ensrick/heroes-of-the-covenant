using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

public sealed class ContentTests : IDisposable
{
    /// <summary>What is said about a pressed sheet, see <see cref="WritePressed"/>.</summary>
    private const string Broken = "'sheets/any.dds' is not a .dds file as the game makes them.";
    private const string Small = "'sheets/any.dds' is 40 x 28 pixels. Its frames need 40 x 32, and no more than 8192 each way.";
    private const string Turned = "'sheets/any.dds' is 32 x 40 pixels. Its frames need 40 x 32, and no more than 8192 each way.";

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void The_base_content_and_all_its_maps_are_valid()
    {
        Assert.NotEmpty(MapFile.LoadAll(ContentLoader.Load(Folders.BaseContent), Folders.BaseContent));
    }

    /// <summary>GitHub plays the self-test with this pack. A scene that reads the maps of one folder with the content of another fails there, but only as long as a map needs what no other pack has.</summary>
    [Fact]
    public void The_map_of_the_pack_for_the_self_test_needs_people_and_troops_of_that_pack()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent, Folders.PackForTheSelfTest);
        MapFile map = Assert.Single(MapFile.LoadAll(content, Folders.PackForTheSelfTest));
        Assert.All(map.Starts, start => Assert.Contains(start.Squads, squad => !squad.Unit.StartsWith("base:", StringComparison.Ordinal)));
        ContentException error = Assert.Throws<ContentException>(() => MapFile.LoadAll(ContentLoader.Load(Folders.BaseContent), Folders.PackForTheSelfTest));
        Assert.Contains(error.Problems, problem => problem.Contains("heath:mudfolk", StringComparison.Ordinal));
    }

    /// <summary>The others may build on the open set, or replace some of it.</summary>
    [Fact]
    public void Packs_are_loaded_by_name_after_the_open_set()
    {
        foreach (string pack in (string[])["zeal", "sounds", "base", "alms"])
        {
            Directory.CreateDirectory(Path.Combine(_folder, pack));
            Write(Path.Combine(pack, "pack.json"), "{}");
        }

        Directory.CreateDirectory(Path.Combine(_folder, "no-pack"));
        Assert.Equal(["base", "sounds", "alms", "zeal"], ContentLoader.PacksIn(_folder).Select(Path.GetFileName));
        Assert.Empty(ContentLoader.PacksIn(Path.Combine(_folder, "nowhere")));
    }

    [Fact]
    public void A_mod_can_add_maps_and_replace_them()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent);
        IReadOnlyList<MapFile> before = MapFile.LoadAll(content, Folders.BaseContent);
        WritePack();
        Directory.CreateDirectory(Path.Combine(_folder, "maps"));
        (before[0] with { Name = "Last Steps" }).Write(Path.Combine(_folder, "maps", "last-steps.map.json"));
        (before[0] with { Id = "mod:lake", Name = "Lake" }).Write(Path.Combine(_folder, "maps", "lake.map.json"));

        IReadOnlyList<MapFile> maps = MapFile.LoadAll(content, Folders.BaseContent, _folder);
        Assert.Equal(before.Count + 1, maps.Count);
        Assert.Equal("Last Steps", maps[0].Name);
        Assert.Equal("Lake", maps[^1].Name);
    }

    [Fact]
    public void The_spells_of_every_element_look_different()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent);
        Assert.Equal(content.Elements.Count, content.Elements.Values.Select(element => element.Look).Distinct().Count());
        Assert.Equal(content.Elements.Count, content.Elements.Values.Select(element => element.Color).Distinct().Count());
    }

    /// <summary>Nothing may count on the elements, cultures and races that the game comes with.</summary>
    [Fact]
    public void A_mod_can_add_every_part_of_a_faction()
    {
        WritePack();
        Write("elements.json", """
            [
              { "id": "mod:moon", "name": "Moon", "opposes": "mod:sun", "color": "ffffff", "look": "ice" },
              { "id": "mod:sun", "name": "Sun", "opposes": "mod:moon", "color": "ffff00" }
            ]
            """);
        Write("faiths.json", """[{ "id": "mod:tides", "name": "Tides", "elements": ["mod:moon", "base:water"], "startingArmy": [{ "unit": "base:wolf" }] }]""");
        Write("races.json", """
            [{ "id": "mod:giant", "name": "Giant", "traits": { "adjective": "Giant", "health": 12000, "blow": 12000, "interval": 14000, "shot": 10000, "range": 10000, "accuracy": 8000 } }]
            """);
        Write("cultures.json", """[{ "id": "mod:island", "name": "Island", "races": ["mod:giant", "base:elf"] }]""");
        Write("factions.json", """
            [{ "id": "mod:tide-folk", "name": "Tide Folk", "color": "00ffff", "faith": "mod:tides", "culture": "mod:island",
               "races": ["mod:giant", "base:elf", "mod:giant"] }]
            """);
        GameContent content = ContentLoader.Load(Folders.BaseContent, _folder);
        Assert.Equal((SpellLook.Ice, SpellLook.Light), (content.Elements["mod:moon"].Look, content.Elements["mod:sun"].Look));
        FactionDef faction = content.ReadyMadeFactions()[^1];
        Assert.Equal("Tide Folk", faction.Name);
        Assert.Equal("Giant Archer", content.Units["mod:giant-archer"].Name);

        MapFile map = MapGenerator.Generate(content, new MapSettings(128, content.ReadyMadeFactions()), 1);
        Assert.Equal(content.ReadyMadeFactions(), map.Starts.Select(start => start.Faction));
    }

    [Theory]
    [InlineData("elements.json", """[{ "id": "mod:moon", "name": "Moon", "opposes": "mod:sun", "color": "ffffff" }]""", "unknown element 'mod:sun'")]
    [InlineData("elements.json", """[{ "id": "mod:moon", "name": "Moon", "opposes": "base:life", "color": "ffffff" }]""", "base:life opposes base:death")]
    [InlineData("elements.json", """[{ "id": "mod:moon", "name": "Moon", "opposes": "mod:moon", "color": "ffffff" }]""", "cannot oppose itself")]
    [InlineData("elements.json", """[{ "id": "Moon", "name": "Moon", "opposes": "Moon", "color": "ffffff" }]""", "must look like 'pack:name'")]
    [InlineData("elements.json", """[{ "id": "mod:moon", "name": "Moon", "opposes": "mod:moon", "colour": "ffffff" }]""", "colour")]
    [InlineData("elements.json", "[{", "elements.json")]
    [InlineData("artifacts.json", """[{ "id": "mod:stone", "name": "Stone" }]""", "mod:stone: does nothing")]
    [InlineData("artifacts.json", """[{ "id": "mod:plate", "name": "Plate", "bearer": { "armour": 900 } }]""", "bearer.armour is 900, outside")]
    [InlineData("artifacts.json", """[{ "id": "mod:string", "name": "String", "shoots": true, "march": 100 }]""", "mod:string: 'shoots' says whom 'army' is for, and there is no 'army'.")]
    [InlineData("skills.json", """[{ "id": "mod:cooking", "name": "Cooking", "loot": 0 }]""", "mod:cooking: does nothing")]
    [InlineData("skills.json", """[{ "id": "Cooking", "name": "Cooking", "march": 100 }]""", "must look like 'pack:name'")]
    [InlineData("skills.json", """[{ "id": "mod:cooking", "name": "Cooking", "heals": 100 }]""", "heals")]
    [InlineData("skills.json", """[{ "id": "mod:drill", "name": "Drill", "shoots": false, "bearer": { "armour": 5 } }]""", "mod:drill: 'shoots' says whom 'army' is for, and there is no 'army'.")]
    [InlineData(
        "skills.json",
        """[{ "id": "mod:haste", "name": "Haste", "army": { "armour": 900 }, "march": 2000, "sight": -1, "healing": 20000, "loot": 10001 }]""",
        "mod:haste: army.armour is 900, outside",
        "mod:haste: march is 2000, outside",
        "mod:haste: sight is -1, outside",
        "mod:haste: healing is 20000, outside",
        "mod:haste: loot is 10001, outside")]
    [InlineData("elements.json", "[null]", "$[0] must not be null")]
    [InlineData("faiths.json", """[{ "id": "mod:one", "name": "One", "elements": ["base:life"] }]""", "joins two elements, not 1")]
    [InlineData("faiths.json", """[{ "id": "mod:moon", "name": "Moon", "elements": ["mod:moon", "mod:moon"] }]""", "unknown element 'mod:moon'")]
    [InlineData(
        "faiths.json",
        """
        [
          { "id": "mod:one", "name": "One", "elements": ["base:life", "base:death"] },
          { "id": "mod:two", "name": "Two", "elements": ["base:death", "base:life"] }
        ]
        """,
        "another faith joins the same two elements")]
    [InlineData("faiths.json", """[{ "id": "base:order", "name": "Order", "elements": ["base:order", "base:order"], "startingArmy": [] }]""", "base:order: startingArmy is 0, outside")]
    [InlineData("races.json", """[{ "id": "base:elf", "name": "Elf" }]""", "exactly one race has no traits")]
    [InlineData(
        "races.json",
        """[{ "id": "mod:giant", "name": "Giant", "traits": { "adjective": "Giant", "health": 90000, "blow": 12000, "interval": 14000, "shot": 10000, "range": 10000, "accuracy": 8000 } }]""",
        "mod:giant: health is 90000, outside")]
    [InlineData(
        "races.json",
        """[{ "id": "base:armoured", "name": "Turtle", "traits": { "adjective": "Turtle", "health": 11000, "blow": 10000, "interval": 11000, "shot": 10000, "range": 10000, "accuracy": 10000 } }]""",
        "base:armoured-archer: no unit can have this id, because it is the version of base:archer that base:armoured has.")]
    [InlineData("cultures.json", """[{ "id": "mod:sky", "name": "Sky", "races": ["mod:bird"] }]""", "unknown race 'mod:bird'")]
    [InlineData("cultures.json", """[{ "id": "base:norse", "name": "Norse", "races": ["base:elf"] }]""", "'base:norse' has no race 'base:human'")]
    [InlineData("cultures.json", """[{ "id": "base:norse", "like": "base:norse", "startingRaces": [] }]""", "'startingRaces' needs at least one family")]
    [InlineData("cultures.json", """[{ "id": "base:norse", "like": "base:norse", "startingRaces": ["mod:bird"] }]""", "'startingRaces' names 'mod:bird'")]
    [InlineData("cultures.json", """[{ "id": "base:norse", "like": "base:norse", "startingRaces": ["base:human", "base:human"] }]""", "'startingRaces' lists 'base:human' twice")]
    [InlineData(
        "factions.json",
        """[{ "id": "mod:few", "name": "Few", "color": "ffffff", "faith": "base:order", "culture": "base:norse", "races": ["base:elf", "base:elf"] }]""",
        "2 races were picked instead of 3")]
    [InlineData(
        "factions.json",
        """[{ "id": "mod:lost", "name": "Lost", "color": "ffffff", "faith": "mod:doubt", "culture": "base:norse", "races": ["base:elf", "base:elf", "base:elf"] }]""",
        "unknown faith 'mod:doubt'")]
    [InlineData(
        "places.json",
        """
        [{ "id": "base:temple", "name": "Temple", "kind": "village", "tier": 1, "lootMinimum": 0, "lootMaximum": 0,
           "guards": [{ "unit": "base:wolf" }], "garrison": [] }]
        """,
        "Random worlds need a temple of tier 1.")]
    [InlineData(
        "places.json",
        """
        [{ "id": "mod:ruin", "name": "Ruin", "kind": "lair", "tier": 1, "lootMinimum": 0, "lootMaximum": 0,
           "guards": [{ "unit": "base:wolf" }], "garrison": [{ "unit": "mod:ghost" }] }]
        """,
        "mod:ruin: unknown unit 'mod:ghost'")]
    [InlineData(
        "places.json",
        """
        [{ "id": "mod:nest", "name": "Nest", "kind": "lair", "tier": 1, "lootMinimum": 0, "lootMaximum": 0,
           "guards": [{ "unit": "base:wolf" }], "otherGuards": [[{ "unit": "base:wolf" }], [{ "unit": "mod:dragon" }]], "garrison": [] }]
        """,
        "mod:nest: unknown unit 'mod:dragon'")]
    [InlineData(
        "places.json",
        """
        [{ "id": "mod:nest", "name": "Nest", "kind": "lair", "tier": 1, "lootMinimum": 0, "lootMaximum": 0,
           "guards": [{ "unit": "base:wolf" }], "otherGuards": [[]], "garrison": [] }]
        """,
        "mod:nest: a group in otherGuards is 0, outside")]
    [InlineData(
        "places.json",
        """
        [{ "id": "mod:nest", "name": "Nest", "kind": "lair", "tier": 2, "slots": 4, "most": 1, "lootMinimum": 0, "lootMaximum": 0,
           "guards": [{ "unit": "base:wolf" }], "otherGuards": [[{ "unit": "base:wolf" }], [{ "unit": "base:wolf" }, { "unit": "base:boar" }]], "garrison": [] }]
        """,
        "mod:nest: 'most' is 1, but one of its groups of guards has 2 squads.")]
    [InlineData(
        "places.json",
        """
        [{ "id": "mod:nest", "name": "Nest", "kind": "lair", "tier": 2, "slots": 4, "most": 0, "lootMinimum": 0, "lootMaximum": 0,
           "guards": [{ "unit": "base:wolf" }], "garrison": [] }]
        """,
        "mod:nest: most is 0, outside 1 to 40")]
    [InlineData(
        "places.json",
        """
        [{ "id": "mod:nest", "name": "Nest", "kind": "lair", "tier": 2, "slots": 4, "gate": [1, 2], "lootMinimum": 0, "lootMaximum": 0,
           "guards": [{ "unit": "base:wolf" }], "garrison": [] }]
        """,
        "mod:nest: 'gate' needs two numbers from -4 to 4")]
    [InlineData(
        "places.json",
        """
        [{ "id": "mod:nest", "name": "Nest", "kind": "lair", "tier": 2, "slots": 4, "gate": [0, 5], "lootMinimum": 0, "lootMaximum": 0,
           "guards": [{ "unit": "base:wolf" }], "garrison": [] }]
        """,
        "mod:nest: 'gate' needs two numbers from -4 to 4")]
    [InlineData(
        "places.json",
        """
        [{ "id": "mod:nest", "name": "Nest", "kind": "village", "tier": 1, "slots": 10, "most": 3, "lootMinimum": 0, "lootMaximum": 0,
           "guards": [{ "unit": "base:wolf" }], "garrison": [] }]
        """,
        "mod:nest: only a lair can have 'most', because nobody joins the guards of other places.")]
    [InlineData(
        "places.json",
        """
        [{ "id": "mod:pit", "name": "Pit", "kind": "village", "tier": 1, "yields": { "drink": -1 }, "lootMinimum": 0, "lootMaximum": 0,
           "guards": [{ "unit": "base:wolf" }], "garrison": [] }]
        """,
        "mod:pit: yields.drink is -1, outside",
        "mod:pit: slots is 0, outside 4 to 40")]
    [InlineData(
        "places.json",
        """
        [{ "id": "mod:ford", "name": "Ford", "kind": "town", "tier": 2, "slots": 41, "ceiling": 1, "lootMinimum": 0, "lootMaximum": 0,
           "guards": [{ "unit": "base:wolf" }], "garrison": [] }]
        """,
        "mod:ford: something can be built here, so followers need 'workplaces'",
        "mod:ford: slots is 41, outside 4 to 40")]
    [InlineData(
        "places.json",
        """
        [{ "id": "mod:mill", "name": "Mill", "kind": "village", "tier": 1, "ceiling": 1, "workplaces": 5, "lootMinimum": 0, "lootMaximum": 0,
           "grows": { "into": "base:nowhere", "followers": 100, "price": 10, "turns": 5 }, "guards": [{ "unit": "base:wolf" }], "garrison": [] }]
        """,
        "mod:mill: cannot grow into 'base:nowhere'")]
    [InlineData(
        "places.json",
        """
        [{ "id": "mod:mill", "name": "Mill", "kind": "village", "tier": 1, "ceiling": 1, "workplaces": 5, "lootMinimum": 0, "lootMaximum": 0,
           "grows": { "into": "base:smithing-village", "followers": 100, "price": 10, "turns": 5 }, "guards": [{ "unit": "base:wolf" }], "garrison": [] }]
        """,
        "mod:mill: cannot grow into 'base:smithing-village'")]
    [InlineData(
        "places.json",
        """
        [{ "id": "mod:mill", "name": "Mill", "kind": "village", "tier": 1, "ceiling": 1, "workplaces": 5, "lootMinimum": 0, "lootMaximum": 0,
           "grows": { "into": "base:town", "followers": 0, "price": 10, "turns": 5 }, "guards": [{ "unit": "base:wolf" }], "garrison": [] }]
        """,
        "mod:mill: grows.followers is 0, outside")]
    [InlineData("buildings.json", """[{ "id": "mod:hut", "name": "Hut", "district": "mod:none", "tier": 1, "price": 10, "turns": 1 }]""", "mod:hut: unknown district 'mod:none'")]
    [InlineData(
        "units/heroes.json",
        """
        [{ "id": "mod:squire", "name": "Squire", "role": "infantry", "district": "base:warriors-guild", "follows": [{}], "price": 100, "figures": 4,
           "health": 800, "armour": 0, "melee": { "attack": 50, "intervalMs": 1250, "reach": 400 }, "ranged": null, "speed": 1800, "radius": 350,
           "march": 650, "strongAgainst": [], "glyph": "Sq" }]
        """,
        "mod:squire: only a hero can come with a whole district, and then without a building.")]
    [InlineData(
        "spells.json",
        """
        [
          { "id": "mod:spark", "name": "Spark", "faiths": ["base:fire", "base:order"], "element": "base:fire", "mana": 10, "castMs": 1000, "range": 8000, "target": "foe", "damage": 100 },
          { "id": "mod:secret", "name": "Secret", "faiths": [], "element": "base:fire", "mana": 10, "castMs": 1000, "range": 8000, "target": "foe", "damage": 100 },
          { "id": "mod:rumour", "name": "Rumour", "faiths": ["mod:doubt", "base:fire", "base:fire"], "element": "base:fire", "mana": 10, "castMs": 1000, "range": 8000, "target": "foe", "damage": 100 }
        ]
        """,
        "mod:spark: belongs to 'base:fire', which is not an element of 'base:order'.",
        "mod:secret: no faith knows it.",
        "mod:rumour: names a faith twice.",
        "mod:rumour: unknown faith 'mod:doubt' knows it.")]
    [InlineData(
        "spells.json",
        """[{ "id": "mod:spark", "name": "Spark", "faith": "base:fire", "element": "base:fire", "mana": 10, "castMs": 1000, "range": 8000, "target": "foe", "damage": 100 }]""",
        "spells.json: ")]
    [InlineData(
        "units/painted.json",
        """
        [{ "id": "mod:squire", "name": "Squire", "role": "infantry", "price": 100, "figures": 4, "health": 800, "armour": 0,
           "melee": { "attack": 50, "intervalMs": 1250, "reach": 400 }, "ranged": null, "speed": 1800, "radius": 350, "march": 650,
           "strongAgainst": [], "look": { "weapon": "javelin", "shot": "bow", "mount": "person", "skin": "pink" }, "glyph": "Sq" }]
        """,
        "mod:squire: color 'pink' must be six hex digits.",
        "mod:squire: look.mount must be an animal.",
        "mod:squire: look.weapon is for hand to hand. What shoots or is thrown belongs to look.shot.",
        "mod:squire: look.shot belongs to units that shoot.")]
    [InlineData(
        "units/giant.json",
        """
        [{ "id": "mod:giant", "name": "Giant", "role": "infantry", "conventional": true, "price": 100, "figures": 4, "health": 800, "armour": 0,
           "melee": { "attack": 50, "intervalMs": 1250, "reach": 400 }, "ranged": null, "speed": 1800, "radius": 350, "march": 650,
           "strongAgainst": [], "look": { "size": 2100000000 }, "glyph": "Gi" }]
        """,
        "mod:giant: look.size is 2100000000, outside")]
    [InlineData("buildings.json", """[{ "id": "mod:hut", "name": "Hut", "district": "base:treasury", "tier": 6, "price": 10, "turns": 1 }]""", "mod:hut: tier is 6, outside")]
    [InlineData("buildings.json", """[{ "id": "mod:hut", "name": "Hut", "district": "base:treasury", "tier": 1, "price": 10 }]""", "'turns'")]
    [InlineData("buildings.json", """[{ "id": "mod:hut", "name": "Hut", "district": "base:treasury", "tier": 1, "price": 10, "turns": 0 }]""", "mod:hut: turns is 0, outside")]
    [InlineData("buildings.json", """[{ "id": "mod:hut", "name": "Hut", "district": "base:treasury", "tier": 1, "price": 10, "turns": 21 }]""", "mod:hut: turns is 21, outside")]
    [InlineData(
        "buildings.json",
        """[{ "id": "mod:hut", "name": "Hut", "district": "base:treasury", "tier": 2, "price": 150, "turns": 2, "after": "base:counting-house" }]""",
        "mod:hut: costs twice as much as what it extends or more, so 'turns' must be at least 3.")]
    [InlineData(
        "buildings.json",
        """[{ "id": "mod:hut", "name": "Hut", "district": "base:treasury", "tier": 1, "price": 10, "turns": 1, "after": "base:mint" }]""",
        "mod:hut: can only extend a building of a lower tier in the same district, and 'base:mint' is none.")]
    [InlineData(
        "districts.json",
        """[{ "id": "mod:harbour", "name": "Harbour", "main": "base:barracks" }]""",
        "mod:harbour: 'main' has to be a building of the district that extends no other one, and 'base:barracks' is none.")]
    [InlineData(
        "buildings.json",
        """[{ "id": "mod:hut", "name": "Hut", "district": "base:treasury", "tier": 1, "price": 10, "turns": 1, "asks": [{ "of": ["base:vaults", "mod:nowhere"] }, { "of": ["base:smithy"], "steps": 0 }] }]""",
        "mod:hut: 'asks' names branches by their first building, and 'base:vaults' is none.",
        "mod:hut: 'asks' names branches by their first building, and 'mod:nowhere' is none.",
        "mod:hut: each entry in 'asks' needs different buildings in 'of', and at least 1 in 'steps'.")]
    [InlineData(
        "buildings.json",
        """[{ "id": "mod:hut", "name": "Hut", "district": "base:treasury", "tier": 1, "price": 10, "turns": 1, "asks": [{ "of": ["base:barracks", "base:drill-ground"], "steps": 3 }] }]""",
        "mod:hut: asks for 3 buildings of the branch 'base:drill-ground', which has 2.")]
    [InlineData(
        "buildings.json",
        """
        [{ "id": "mod:hut", "name": "Hut", "district": "base:treasury", "tier": 1, "price": 10, "turns": 1, "asks": [{ "of": ["base:smithy", "mod:shed"] }] },
         { "id": "mod:shed", "name": "Shed", "district": "base:treasury", "tier": 1, "price": 10, "turns": 1, "asks": [{ "of": ["mod:hut"] }] },
         { "id": "mod:loft", "name": "Loft", "district": "base:treasury", "tier": 2, "price": 10, "turns": 1, "after": "mod:shed" }]
        """,
        "mod:hut: waits for itself, or for something that does.",
        "mod:shed: waits for itself, or for something that does.",
        "mod:loft: waits for itself, or for something that does.")]
    [InlineData(
        "buildings.json",
        """
        [{ "id": "mod:hut", "name": "Hut", "district": "base:warriors-guild", "tier": 1, "price": 10, "turns": 1, "room": 1, "asks": [{ "of": ["base:stables", "base:smithy"] }] },
         { "id": "mod:shed", "name": "Shed", "district": "base:warriors-guild", "tier": 1, "price": 10, "turns": 1, "room": 1, "asks": [{ "of": ["mod:hut"] }] }]
        """,
        "mod:hut: belongs to a guild, so 'base:smithy', in which followers work, can never have to stand first.",
        "mod:shed: belongs to a guild, so 'base:smithy', in which followers work, can never have to stand first.")]
    [InlineData(
        "buildings.json",
        """
        [{ "id": "mod:hut", "name": "Hut", "district": "base:garrison", "tier": 1, "price": 10, "turns": 1 },
         { "id": "mod:shed", "name": "Shed", "district": "base:garrison", "tier": 2, "price": 10, "turns": 1, "after": "mod:hut", "training": 1 }]
        """,
        "mod:hut: does nothing, and nothing that does something needs it.",
        "mod:shed: does nothing, and nothing that does something needs it.")]
    [InlineData(
        "buildings.json",
        """[{ "id": "mod:hut", "name": "Hut", "district": "base:treasury", "tier": 1, "price": 10, "turns": 1, "asks": [{ "of": ["base:counting-house"], "steps": 3 }] }]""",
        "base:town: has room for 'mod:hut' but not for 'base:mint', which can have to stand first.")]
    [InlineData(
        "buildings.json",
        """[{ "id": "mod:hut", "name": "Hut", "district": "base:treasury", "tier": 1, "price": 10, "turns": 1, "paths": [{ "from": "base:mages-guild", "to": "mod:nowhere" }, { "from": "base:garrison", "to": "base:garrison" }] }]""",
        "mod:hut: unknown district 'mod:nowhere' in 'paths'.",
        "mod:hut: each entry in 'paths' leads from one district to another, and no two are the same.")]
    [InlineData(
        "places.json",
        """
        [{ "id": "mod:hamlet", "name": "Hamlet", "kind": "town", "tier": 1, "ceiling": 1, "buildings": ["base:vaults"], "lootMinimum": 0, "lootMaximum": 0,
           "guards": [{ "unit": "base:wolf" }], "garrison": [] }]
        """,
        "mod:hamlet: 'base:vaults' cannot stand there from the beginning.")]
    [InlineData(
        "places.json",
        """
        [{ "id": "mod:farm", "name": "Farm", "kind": "hamlet", "tier": 1, "recruits": 1, "raw": { "name": "hay" }, "beside": ["mod:lava"], "pull": 0,
           "lootMinimum": 0, "lootMaximum": 0, "guards": [{ "unit": "base:wolf" }], "garrison": [] }]
        """,
        "mod:farm: nobody builds, recruits or lives in a hamlet",
        "mod:farm: something has to come of its 'raw' goods.",
        "mod:farm: unknown terrain 'mod:lava'.",
        "mod:farm: pull is 0, outside")]
    [InlineData(
        "places.json",
        """
        [{ "id": "mod:mill", "name": "Mill", "kind": "village", "tier": 1, "raw": { "name": "flour", "yields": { "food": 5 } }, "lootMinimum": 0, "lootMaximum": 0,
           "guards": [{ "unit": "base:wolf" }], "garrison": [] }]
        """,
        "mod:mill: only a hamlet can have 'raw' goods.")]
    [InlineData(
        "places.json",
        """
        [{ "id": "mod:den", "name": "Den", "kind": "village", "tier": 1, "lootMinimum": 0, "lootMaximum": 0, "home": ["base:archer", "base:wolf"],
           "guards": [], "garrison": [] },
         { "id": "mod:farm", "name": "Farm", "kind": "hamlet", "tier": 1, "lootMinimum": 0, "lootMaximum": 0, "home": ["base:archer"],
           "guards": [{ "unit": "base:wolf" }], "garrison": [] }]
        """,
        "mod:den: 'base:wolf' cannot defend its home",
        "mod:den: guards is 0, outside",
        "mod:farm: only in villages, towns and castles do people live")]
    public void Broken_content_says_what_is_wrong(string file, string json, params string[] expected)
    {
        WritePack();
        Write(file, json);
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.All(expected, problem => Assert.Contains(problem, error.Message, StringComparison.Ordinal));
    }

    /// <summary>Nobody can leave and starve, and food stays the cheapest good, also for whoever trades with a merchant.</summary>
    [Theory]
    [InlineData("food.starve", 9000, "rules: food.starve is 9000, outside")]
    [InlineData("food.followers", 0, "rules: food.followers is 0, outside")]
    [InlineData("trade.foodPrice", 12000, "rules: trade.foodPrice is 12000, outside")]
    [InlineData("trade.foodPrice", 0, "rules: trade.foodPrice is 0, outside")]
    [InlineData("trade.rawPrice", 12000, "rules: trade.rawPrice is 12000, outside")]
    [InlineData("skills.ranks", 0, "rules: skills.ranks is 0, outside")]
    [InlineData("skills.ownRanks", 1, "rules: skills.ownRanks is 1, outside")]
    [InlineData("sharing.absent", -1, "rules: sharing.absent is -1, outside")]
    [InlineData("sharing.usual", 0, "rules: sharing.usual is 0, outside")]
    [InlineData("opponent.skillLoot", -5, "rules: opponent.skillLoot is -5, outside")]
    [InlineData("opponent.placeOdds", -1, "rules: opponent.placeOdds is -1, outside")]
    [InlineData("garrisons.homeTurns", 0, "rules: garrisons.homeTurns is 0, outside")]
    [InlineData("garrisons.homeNewOwner", 0, "rules: garrisons.homeNewOwner is 0, outside")]
    [InlineData("travellers.trade.foodPrice", 2500, "rules: travellers.trade.foodPrice has to be the same as trade.foodPrice.")]
    [InlineData("travellers.trade.rawPrice", 2500, "rules: travellers.trade.rawPrice has to be the same as trade.rawPrice.")]
    public void Rules_with_a_number_that_makes_no_sense_are_refused(string number, int value, string expected)
    {
        JsonNode rules = JsonNode.Parse(File.ReadAllText(Path.Combine(Folders.BaseContent, "rules.json")))!;
        string[] way = number.Split('.');
        way[..^1].Aggregate(rules, (part, name) => part[name]!)[way[^1]] = value;
        WritePack();
        Write("rules.json", rules.ToJsonString());
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    /// <summary>A pack from before that still loads, and everybody in it shares exactly what the enemy has lost.</summary>
    [Fact]
    public void Rules_that_do_not_say_how_experience_is_shared_share_all_of_it()
    {
        JsonNode rules = JsonNode.Parse(File.ReadAllText(Path.Combine(Folders.BaseContent, "rules.json")))!;
        Assert.True(rules.AsObject().Remove("sharing"));
        WritePack();
        Write("rules.json", rules.ToJsonString());
        GameRules old = ContentLoader.Load(Folders.BaseContent, _folder).Rules;
        Assert.Equal([600, 300, 200, 50], ((int[])[1, 2, 3, 12]).Select(present => Combat.ShareOf(old, 600, present)));
    }

    /// <summary>A pack from before there were captives, whose rules do not name any, still loads.</summary>
    [Theory]
    [InlineData("""[{ "tier": 5, "odds": 10001, "units": [] }]""", "rules: captives.tier is 5, outside", "rules: captives.odds is 10001, outside", "rules: captives of tier 5 need 'units'.")]
    [InlineData(
        """[{ "tier": 3, "odds": 1, "units": ["mod:nobody"] }, { "tier": 3, "odds": 1, "units": ["base:bandit"] }]""",
        "rules: unknown unit 'mod:nobody' in captives.",
        "rules: the captives of tier 3 are listed twice.")]
    [InlineData(null)]
    public void Rules_of_captives_make_sense(string? captives, params string[] expected)
    {
        JsonNode rules = JsonNode.Parse(File.ReadAllText(Path.Combine(Folders.BaseContent, "rules.json")))!;
        rules.AsObject().Remove("captives");
        if (captives is not null)
        {
            rules["captives"] = JsonNode.Parse(captives);
        }

        WritePack();
        Write("rules.json", rules.ToJsonString());
        if (expected.Length == 0)
        {
            Assert.Empty(ContentLoader.Load(Folders.BaseContent, _folder).Rules.Captives);
            return;
        }

        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.All(expected, problem => Assert.Contains(problem, error.Message, StringComparison.Ordinal));
    }

    [Fact]
    public void The_open_set_has_a_sound_for_everything_that_can_be_heard()
    {
        Assert.Empty(ContentLoader.Load(Folders.BaseContent).Sounds);
        GameContent content = ContentLoader.Load(Folders.BaseContent, Folders.Sounds);
        Assert.Equal(Enum.GetValues<SoundCue>(), content.Sounds.Keys.Order());

        string[] used = [.. content.Sounds.Values.SelectMany(sound => sound.Files).Distinct().Order(StringComparer.Ordinal)];
        Assert.Equal(Directory.GetFiles(Path.Combine(Folders.Sounds, "files")).Order(StringComparer.Ordinal), used);
    }

    [Fact]
    public void A_later_pack_replaces_only_the_sounds_that_it_has()
    {
        WritePack();
        Write("bell.ogg", string.Empty);
        Write("sounds.json", """[{ "cue": "turn", "files": ["bell.ogg"] }]""");
        GameContent before = ContentLoader.Load(Folders.BaseContent, Folders.Sounds);

        // A folder may be given with a separator at its end.
        GameContent after = ContentLoader.Load(Folders.BaseContent, Folders.Sounds, _folder + Path.DirectorySeparatorChar);
        Assert.Equal(Path.GetFullPath(Path.Combine(_folder, "bell.ogg")), Assert.Single(after.Sounds[SoundCue.Turn].Files));
        Assert.Equal(100, after.Sounds[SoundCue.Turn].Volume);
        Assert.Equal(before.Sounds[SoundCue.Blow].Files, after.Sounds[SoundCue.Blow].Files);
    }

    /// <summary>A pack comes from anybody, so it cannot make the game read files outside of its own folder.</summary>
    [Fact]
    public void Sounds_that_cannot_be_played_are_named()
    {
        WritePack();
        Write("horn.wav", string.Empty);
        Write("sounds.json", """
            [{ "cue": "turn", "files": ["nowhere.ogg"] }, { "cue": "turn", "files": [] }, { "cue": "blowOnArmour", "volume": 101, "files": ["horn.wav"] },
             { "cue": "spell", "files": ["../outside.ogg"] }]
            """);
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Equal(
            [
                "sounds.json: turn: 'nowhere.ogg' is not an .ogg file in this pack.",
                "sounds.json: turn appears twice in this pack.",
                "sounds.json: turn needs at least one file.",
                "sounds.json: blowOnArmour: volume must be from 1 to 100, not 101.",
                "sounds.json: blowOnArmour: 'horn.wav' is not an .ogg file in this pack.",
                "sounds.json: spell: '../outside.ogg' is not an .ogg file in this pack.",
            ],
            error.Problems);
    }

    [Fact]
    public void A_pack_brings_pictures_for_a_unit()
    {
        Assert.Empty(ContentLoader.Load(Folders.BaseContent).Sprites);
        WritePack();
        WritePng("sheets/any.png", width: 40, height: 30);
        Write("sprites.json", Sprites("base:light-infantry", [.. FourMotions(), Motion("attack", contact: 2)]));
        SpriteDef sprites = Assert.Single(ContentLoader.Load(Folders.BaseContent, _folder).Sprites).Value;
        Assert.Equal(("base:light-infantry", 24, 2, true), (sprites.Unit, sprites.FramesPerSecond, sprites.Scale, sprites.Dyed));
        Assert.Equal([0, 2], sprites.Motions.Where(motion => motion.Action == SpriteAction.Attack).Select(motion => motion.Contact));
        Assert.All(sprites.Motions.SelectMany(motion => motion.Views), sheet => Assert.Equal(Path.GetFullPath(Path.Combine(_folder, "sheets", "any.png")), sheet.File));
    }

    /// <summary>The same unit can look different in every culture. Races without pictures borrow them, in their own size.</summary>
    [Fact]
    public void Pictures_can_be_made_for_one_culture_and_borrowed_by_a_race()
    {
        WritePack();
        WritePng("sheets/any.png", width: 40, height: 30);
        string everybody = Sprites("base:light-infantry", FourMotions());
        string norse = everybody.Replace("\"unit\"", "\"culture\": \"base:norse\", \"unit\"", StringComparison.Ordinal);
        string elves = Sprites("base:elf-light-infantry", FourMotions());
        Write("sprites.json", $"[{string.Join(", ", ((string[])[everybody, norse, elves]).Select(list => list.Trim()[1..^1]))}]");
        GameContent content = ContentLoader.Load(Folders.BaseContent, _folder);
        Assert.Equal(3, content.Sprites.Count);

        UnitDef human = content.Units["base:light-infantry"];
        FactionDef dwarves = new("mod:dwarves", "Dwarves", "ffffff", "base:order", "base:norse", ["base:dwarf", "base:dwarf", "base:dwarf"]);
        Assert.Equal(new UnitPictures(content.Sprites[new SpriteKey(human.Id, "base:norse")]), content.PicturesOf(human, dwarves));
        Assert.Equal(new UnitPictures(content.Sprites[new SpriteKey(human.Id)]), content.PicturesOf(human, dwarves with { Culture = "base:celtic" }));
        Assert.Equal(new UnitPictures(content.Sprites[new SpriteKey(human.Id)]), content.PicturesOf(human, owner: null));

        UnitDef dwarf = content.Units["base:dwarf-light-infantry"];
        Assert.Equal(new UnitPictures(content.Sprites[new SpriteKey(human.Id, "base:norse")], Width: 9750, Height: 7800), content.PicturesOf(dwarf, dwarves));
        Assert.Equal(new UnitPictures(content.Sprites[new SpriteKey("base:elf-light-infantry")]), content.PicturesOf(content.Units["base:elf-light-infantry"], dwarves));
        Assert.All((string[])["base:captain", "base:archer", "base:dwarf-archer", "base:wolf"], unit => Assert.Null(content.PicturesOf(content.Units[unit], dwarves)));

        Write("sprites.json", norse.Replace("base:norse", "base:nobody", StringComparison.Ordinal));
        Assert.Equal(["sprites.json: unknown culture 'base:nobody'."], Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Problems);
    }

    /// <summary>Whoever makes a pack gets to know every mistake at once, and not when somebody plays with it.</summary>
    [Fact]
    public void Pictures_that_cannot_be_shown_are_named()
    {
        WritePack();
        WritePng("sheets/any.png", width: 40, height: 30);
        WritePng("sheets/small.png", width: 40, height: 20);
        Write("sheets/text.png", "This is not a picture, but it is long enough to be one.");
        Write("sprites.json", Sprites(
            "base:nobody",
            [Motion("idle", file: "sheets/small.png"), Motion("walk"), Motion("attack", contact: 5, file: "sheets/text.png"), Motion("block", stride: 3, views: 7, file: "../any.png"), Motion("idle", file: "Sheets/any.png")]));
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Equal(
            [
                "sprites.json: base:nobody needs 'die'.",
                "sprites.json: base:nobody has 'idle' twice. Only 'attack' can have several.",
                "sprites.json: base:nobody: idle: 'sheets/small.png' is 40 x 20 pixels. Its frames need 40 x 30, and no more than 8192 each way.",
                "sprites.json: base:nobody: walk: stride is 0, outside 1 to 100000.",
                "sprites.json: base:nobody: attack: contact is 5, outside 0 to 4.",
                "sprites.json: base:nobody: attack: 'sheets/text.png' is not a .png file.",
                "sprites.json: base:nobody: block: stride is 3, outside 0 to 0.",
                "sprites.json: base:nobody: block needs 8 views, not 7.",
                "sprites.json: base:nobody: block: '../any.png' is not a .png or .dds file in this pack.",
                "sprites.json: base:nobody: idle: 'Sheets/any.png' is not a .png or .dds file in this pack.",
                "sprites.json: unknown unit 'base:nobody'.",
            ],
            error.Problems.Distinct());
    }

    /// <summary>The first screen shows the one of the last pack. What is no picture, or a huge one, has to be named before somebody plays.</summary>
    [Fact]
    public void A_pack_brings_the_name_of_the_game_as_a_picture()
    {
        Assert.Null(TitleFile.In([Folders.BaseContent, _folder]));
        WritePack();
        WritePng("title.png", width: 200, height: 60);
        ContentLoader.Load(Folders.BaseContent, _folder);
        Assert.Equal(Path.Combine(_folder, "title.png"), TitleFile.In([Folders.BaseContent, _folder]));
        Assert.Equal(Path.Combine(_folder, "title.png"), TitleFile.In([_folder, Folders.BaseContent]));

        WritePng("title.png", width: 200, height: 0);
        Assert.Equal(["title.png is 200 x 0 pixels. It can be up to 4096 each way."], Problems());
        WritePng("title.png", width: 200, height: 60);
        byte[] huge = File.ReadAllBytes(Path.Combine(_folder, "title.png"));
        huge[18] = 0x10;
        File.WriteAllBytes(Path.Combine(_folder, "title.png"), huge);
        Assert.Equal(["title.png is 4296 x 60 pixels. It can be up to 4096 each way."], Problems());
        Write("title.png", "This is not a picture, but it is long enough to be one.");
        Assert.Equal(["title.png is not a .png file."], Problems());

        IReadOnlyList<string> Problems() => Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Problems;
    }

    /// <summary>A pressed sheet goes to the graphics card as it is. Its frames of 40 x 30 pixels need 10 x 8 whole blocks.</summary>
    [Fact]
    public void A_pressed_sheet_has_to_be_complete()
    {
        WritePack();
        byte[] sheet = Dds(width: 40, height: 32, blocks: 80 + 20 + 6 + 2 + 1 + 1);
        Assert.Equal([], Problems(sheet));
        Assert.Equal(["'sheets/any.dds' is 40 x 28 pixels. Its frames need 40 x 32, and no more than 8192 each way."], Problems(Dds(width: 40, height: 28, blocks: 70 + 20 + 6 + 2 + 1 + 1)));
        string[] refused = ["'sheets/any.dds' is not a .dds file as the game makes them."];
        Assert.Equal(refused, Problems(sheet[..^1]));
        Assert.Equal(refused, Problems([.. sheet, 0]));
        Assert.Equal(refused, Problems(sheet[..100]));
        Assert.Equal(refused, Problems(With(at: 0, value: (byte)'d')));
        Assert.Equal(refused, Problems(With(at: 128, value: 77)));
        Assert.Equal(refused, Problems(With(at: 28, value: 1)));
        Assert.Equal(refused, Problems(With(at: 19, value: 0xFF)));

        byte[] With(int at, byte value) => [.. sheet[..at], value, .. sheet[(at + 1)..]];

        string[] Problems(byte[] file)
        {
            WritePressed(file);
            return ProblemsOfIdle(() => ContentLoader.Load(Folders.BaseContent, _folder));
        }
    }

    /// <summary>
    /// The start of the game only looks how long the pressed sheets are, which finds nearly everything, with the same words. What it does
    /// not find is found when the sheet is shown.
    /// </summary>
    [Fact]
    public void The_start_of_the_game_opens_no_sheet_that_is_as_long_as_it_has_to_be()
    {
        WritePack();
        byte[] sheet = Dds(width: 40, height: 32, blocks: 80 + 20 + 6 + 2 + 1 + 1);
        byte[] turned = Dds(width: 32, height: 40, blocks: 80 + 20 + 6 + 2 + 1 + 1);
        byte[] stranger = [.. sheet];
        stranger[128] = 77;
        Assert.Equal((null, null, null), Problems(sheet));
        Assert.Equal((null, Turned, Turned), Problems(turned));
        Assert.Equal((null, Broken, Broken), Problems(stranger));
        Assert.Equal((Broken, Broken, null), Problems(sheet[..^16]));
        Assert.Equal((Broken, Broken, null), Problems([.. sheet, 0]));
        Assert.Equal((Broken, Broken, null), Problems([]));
        Assert.Equal((Small, Small, null), Problems(Dds(width: 40, height: 28, blocks: 70 + 20 + 6 + 2 + 1 + 1)));

        // What the start says, what a whole check says, and what whoever shows the sheet hears if there was a start.
        (string? Start, string? Check, string? Show) Problems(byte[] file)
        {
            WritePressed(file);
            GameContent? content = null;
            string? start = ProblemsOfIdle(() => content = ContentLoader.LoadToPlay([Folders.BaseContent, _folder])).SingleOrDefault();
            string? check = ProblemsOfIdle(() => ContentLoader.Load(Folders.BaseContent, _folder)).SingleOrDefault();
            SpriteSheet? shown = content is null ? null : Assert.Single(content.Sprites).Value.Motions[0].Views[0];
            Assert.True(shown is null or { Rows: 2 });
            return (start, check, shown is null || SheetFile.ProblemOf(shown, file, file.Length) is not { } problem ? null : $"'sheets/any.dds' {problem}");
        }
    }

    /// <summary>Sheets are opened side by side, and a list of mistakes that changes from one run to the next would be hard to work with.</summary>
    [Fact]
    public void Mistakes_in_many_sheets_come_in_the_order_of_the_file()
    {
        const int Sheets = 240;
        WritePack();
        for (int number = 0; number < Sheets; number++)
        {
            WritePng($"sheets/{number}.png", width: 40, height: (byte)(number % 3 == 0 ? 30 : 31 + (number % 100)));
        }

        string[] motions = [.. Enumerable.Range(0, Sheets / 8).Select(motion => Motion("attack", contact: motion % 2 == 0 ? 2 : 7, files: Enumerable.Range(motion * 8, 8).Select(number => $"sheets/{number}.png")))];
        Write("sprites.json", Sprites("base:light-infantry", [.. motions, Motion("idle", file: "sheets/0.png"), Motion("walk", stride: 900, file: "sheets/0.png"), Motion("die", file: "sheets/0.png")]));
        string[] expected =
        [
            .. Enumerable.Range(0, Sheets / 8).SelectMany(motion => Enumerable.Range(motion * 8, 8).Where(number => number % 3 != 0)
                .Select(number => $"sprites.json: base:light-infantry: attack: 'sheets/{number}.png' is 40 x {31 + (number % 100)} pixels. Its frames need 40 x 30, and no more than 8192 each way.")
                .Prepend(motion % 2 == 0 ? string.Empty : "sprites.json: base:light-infantry: attack: contact is 7, outside 0 to 4.")).Where(problem => problem.Length > 0),
        ];
        for (int time = 0; time < 5; time++)
        {
            Assert.Equal(expected, Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Problems);
            Assert.Equal(expected, Assert.Throws<ContentException>(() => ContentLoader.LoadToPlay([Folders.BaseContent, _folder])).Problems);
        }
    }

    /// <summary>The loader counts them. Whoever wrote another number would wonder why nothing changes.</summary>
    [Fact]
    public void Nobody_says_how_many_rows_a_sheet_has()
    {
        WritePack();
        WritePng("sheets/any.png", width: 40, height: 30);
        Write("sprites.json", Sprites("base:light-infantry", [.. FourMotions().Select(motion => motion.Replace("\"columns\": 4", "\"columns\": 4, \"rows\": 2", StringComparison.Ordinal))]));
        Assert.Contains("rows", Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Message, StringComparison.Ordinal);
    }

    /// <summary>The folder does not know how long the file is that a link leads to, so that one is opened.</summary>
    [Fact]
    public void A_sheet_can_be_a_link()
    {
        WritePack();
        WritePressed(Dds(width: 40, height: 32, blocks: 80 + 20 + 6 + 2 + 1 + 1));
        string sheet = Path.Combine(_folder, "sheets", "any.dds");
        string elsewhere = Path.Combine(_folder, "elsewhere.dds");
        File.Move(sheet, elsewhere);
        try
        {
            File.CreateSymbolicLink(sheet, elsewhere);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("Windows does not let everybody make links.");
        }

        Assert.Empty(ProblemsOfIdle(() => ContentLoader.LoadToPlay([Folders.BaseContent, _folder])));
        File.WriteAllBytes(elsewhere, Dds(width: 32, height: 40, blocks: 80 + 20 + 6 + 2 + 1 + 1));
        Assert.Equal([Turned], ProblemsOfIdle(() => ContentLoader.LoadToPlay([Folders.BaseContent, _folder])));
        File.Delete(elsewhere);
        Assert.Single(ProblemsOfIdle(() => ContentLoader.LoadToPlay([Folders.BaseContent, _folder])));
    }

    /// <summary>
    /// The sheets of a large pack can lie on another disk, with only a link to them in the pack. Without that disk nobody can play, but the
    /// game has to say so, and the check of the pack as well.
    /// </summary>
    [Fact]
    public void The_folder_of_the_sheets_can_be_gone()
    {
        WritePack();
        WritePressed(Dds(width: 40, height: 32, blocks: 80 + 20 + 6 + 2 + 1 + 1));
        (string sheets, string far) = (Path.Combine(_folder, "sheets"), Path.Combine(_folder, "far"));
        Directory.Move(sheets, far);
        LinkFolder(sheets, far);
        Assert.Single(ContentLoader.LoadToPlay([Folders.BaseContent, _folder]).Sprites);
        Assert.Single(ContentLoader.Load(Folders.BaseContent, _folder).Sprites);
        Directory.Move(far, $"{far}-away");
        IReadOnlyList<string> problems = Assert.Throws<ContentException>(() => ContentLoader.LoadToPlay([Folders.BaseContent, _folder])).Problems;
        Assert.Contains("sheets", problems[0], StringComparison.Ordinal);
        Assert.Equal(problems, Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Problems);

        // The disk is back, and trying again is enough.
        Directory.Move($"{far}-away", far);
        Assert.Single(ContentLoader.LoadToPlay([Folders.BaseContent, _folder]).Sprites);
        Directory.Delete(sheets);
    }

    /// <summary>The same goes for the maps of a pack, which are read later than everything else.</summary>
    [Fact]
    public void The_folder_of_the_maps_can_be_gone()
    {
        WritePack();
        GameContent content = ContentLoader.Load(Folders.BaseContent);
        int maps = MapFile.LoadAll(content, Folders.BaseContent).Count;
        (string near, string far) = (Path.Combine(_folder, "maps"), Path.Combine(_folder, "far"));
        Directory.CreateDirectory(far);
        LinkFolder(near, far);
        Assert.Equal(maps, MapFile.LoadAll(content, Folders.BaseContent, _folder).Count);
        Directory.Move(far, $"{far}-away");
        IReadOnlyList<string> problems = Assert.Throws<ContentException>(() => MapFile.LoadAll(content, Folders.BaseContent, _folder)).Problems;
        Assert.Contains("maps", Assert.Single(problems), StringComparison.Ordinal);

        // The disk is back, and trying again is enough.
        Directory.Move($"{far}-away", far);
        Assert.Equal(maps, MapFile.LoadAll(content, Folders.BaseContent, _folder).Count);
        Directory.Delete(near);
    }

    private static void LinkFolder(string folder, string target)
    {
        if (OperatingSystem.IsWindows())
        {
            // Not everybody may make a symbolic link there, but everybody a junction.
            using Process link = Process.Start(new ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", folder, target]) { RedirectStandardOutput = true })!;
            link.WaitForExit();
        }
        else
        {
            Directory.CreateSymbolicLink(folder, target);
        }
    }

    /// <summary>The game draws a map by what its lands and places say, and does not know any of them by name.</summary>
    [Fact]
    public void Lands_and_places_say_what_they_look_like()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent);
        Assert.DoesNotContain(content.Terrains.Values, terrain => terrain.Shape == LandShape.Plain);
        Assert.All(content.Terrains.Values.Where(terrain => !terrain.IsPassable), terrain => Assert.Equal(LandShape.Water, terrain.Shape));
        Assert.Equal(Enum.GetValues<PlaceShape>().Order(), content.Places.Values.Select(place => place.Appearance).Distinct().Order());
        Assert.Equal((PlaceShape.Village, PlaceShape.Temple), (content.Places["base:village"].Appearance, content.Places["base:temple"].Appearance));

        WritePack();
        Write("places.json", """
            [{ "id": "mod:ruin", "name": "Ruin", "kind": "lair", "tier": 1, "slots": 4, "lootMinimum": 0, "lootMaximum": 0, "guards": [{ "unit": "base:wolf" }], "garrison": [] },
             { "id": "mod:tower", "name": "Tower", "kind": "lair", "shape": "fort", "tier": 1, "slots": 40, "lootMinimum": 0, "lootMaximum": 0, "guards": [{ "unit": "base:wolf" }], "garrison": [] }]
            """);
        GameContent changed = ContentLoader.Load(Folders.BaseContent, _folder);
        Assert.Equal((PlaceShape.Cave, PlaceShape.Fort), (changed.Places["mod:ruin"].Appearance, changed.Places["mod:tower"].Appearance));
    }

    /// <summary>Every culture of the open set builds in its own way, and a place looks like those who lived closest when the world began.</summary>
    [Fact]
    public void Cultures_say_how_they_build()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent);
        Assert.Equal(Enum.GetValues<HouseShape>(), content.Cultures.Values.Select(culture => culture.Houses).Order());

        FactionDef[] factions = [.. content.ReadyMadeFactions().Zip(["base:norse", "base:celtic"], (faction, culture) => faction with { Culture = culture })];
        MapFile map = MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(factions.Length), factions), seed: 5);
        CampaignState state = map.StartCampaign(content, seed: 5, humanStart: 0).State;
        Assert.All(state.Sites.Where(site => site.People is not null), site => Assert.Equal(content.Cultures[site.People!.Culture].Houses, site.Houses));
        Assert.Equal([HouseShape.Longhouse, HouseShape.Roundhouse], state.Sites.Where(site => content.Places[site.Place].Kind == PlaceKind.Village).Select(site => site.Houses).Distinct().Order());
    }

    /// <summary>The picture of a town shows a kind of building for each of them.</summary>
    [Fact]
    public void Districts_say_what_they_look_like()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent);
        Assert.Equal(Enum.GetValues<DistrictShape>().Where(shape => shape != DistrictShape.Houses), content.Districts.Values.Where(district => !content.IsShared(district.Id)).Select(district => district.Shape).Order());

        // What two guilds build together looks like what one of them builds.
        Assert.All(content.Districts.Values.Where(district => content.IsShared(district.Id)), district => Assert.Contains(
            district.Shape, content.NeededFor(content.FirstOf(district.Id)!, []).Where(step => step.District != district.Id).Select(step => content.Districts[step.District].Shape)));

        WritePack();
        Write("districts.json", """[{ "id": "mod:harbour", "name": "Harbour" }]""");
        Assert.Equal(DistrictShape.Houses, ContentLoader.Load(Folders.BaseContent, _folder).Districts["mod:harbour"].Shape);
    }

    /// <summary>The open set says something about what buildings need, but a pack can say more. See docs/procedures/make-a-pack.md.</summary>
    [Fact]
    public void A_pack_can_say_what_has_to_stand_before_a_building()
    {
        WritePack();
        Write("districts.json", """[{ "id": "mod:harbour", "name": "Harbour", "main": "mod:quay" }]""");
        Write("buildings.json", """
            [{ "id": "mod:quay", "name": "Quay", "district": "mod:harbour", "tier": 1, "price": 50, "turns": 2 },
             { "id": "mod:school", "name": "School", "district": "mod:harbour", "tier": 3, "price": 100, "turns": 3, "room": 1,
               "asks": [{ "of": ["base:barracks", "base:range"], "steps": 2 }, { "of": ["base:guardhouse"] }],
               "paths": [{ "from": "base:warriors-guild", "to": "base:thieves-guild" }] }]
            """);
        GameContent content = ContentLoader.Load(Folders.BaseContent, _folder);
        BuildingDef school = content.Buildings["mod:school"];
        Assert.Equal([2, 1], school.Asks!.Select(ask => ask.Steps));
        Assert.Equal([new PathDef("base:warriors-guild", "base:thieves-guild")], school.Paths!);
        Assert.Equal(["mod:quay", "base:guardhouse", "base:archers-armoury", "mod:school"], content.NeededFor(school, ["base:range"]).Select(building => building.Id));
    }

    /// <summary>The picture of a building follows from what it is for. Its neighbours have no say in it, nor has its owner.</summary>
    [Fact]
    public void A_building_shows_what_it_is_for()
    {
        WritePack();
        Write("buildings.json", """
            [{ "id": "mod:academy", "name": "Academy", "district": "base:mages-guild", "tier": 2, "price": 50, "turns": 2, "room": 1 },
             { "id": "mod:kennels", "name": "Kennels", "district": "base:warriors-guild", "tier": 1, "price": 50, "turns": 2, "room": 1 }]
            """);
        foreach (GameContent content in (GameContent[])[ContentLoader.Load(Folders.BaseContent), ContentLoader.Load(Folders.BaseContent, _folder)])
        {
            Assert.Equal(["base:drill-ground", "base:master-archers", "base:practice-yard", "base:weapon-masters"], For(BuildingUse.Practice));
            Assert.Equal(["base:coursers", "base:destriers", "base:magic-stables", "base:magic-stables-2", "base:magic-stables-3", "base:stables"], For(BuildingUse.Horses));
            Assert.Equal(["base:great-library", "base:larger-library", "base:library", "base:mages-tower"], For(BuildingUse.Spells));
            Assert.Equal(["base:healers"], For(BuildingUse.Healing));

            string[] For(BuildingUse use) => [.. content.Buildings.Values.Where(building => content.UseOf(building) == use).Select(building => building.Id).Order(StringComparer.Ordinal)];
        }
    }

    /// <summary>
    /// Whoever shoots shows it, all cavalry rides, and the races can be told apart without reading their names. What comes out of a
    /// circle is a creature, also when it rides.
    /// </summary>
    [Fact]
    public void Every_unit_of_the_open_set_has_a_look_that_fits()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent);
        Assert.All(content.Units.Values, unit =>
        {
            LookDef look = Assert.IsType<LookDef>(unit.Look);
            Assert.Equal(unit.Ranged is not null, look.Shot != WeaponShape.None);
            Assert.Equal(unit.Role == UnitRole.Cavalry, look.Mount is not null && unit.Role != UnitRole.Creature);
        });
        foreach (UnitDef type in content.Units.Values.Where(unit => unit is { Conventional: true } && content.Races[unit.Race!].Traits is null))
        {
            LookDef[] looks = [.. content.Races.Values.Select(race => content.Units[race.VersionOf(type.Id)].Look!)];
            Assert.Equal(looks.Length, looks.Select(look => look.Size).Distinct().Count());
            Assert.All(looks, look => Assert.Equal((type.Look!.Shield, type.Look.Mount), (look.Shield, look.Mount)));
        }
    }

    [Fact]
    public void One_pack_cannot_contain_the_same_unit_twice()
    {
        string units = Path.Combine(Folders.BaseContent, "units");
        WritePack();
        Directory.CreateDirectory(Path.Combine(_folder, "units"));
        File.Copy(Path.Combine(units, "champions.json"), Path.Combine(_folder, "units", "first.json"));
        Assert.Equal(ContentLoader.Load(Folders.BaseContent).Units.Count, ContentLoader.Load(Folders.BaseContent, _folder).Units.Count);

        File.Copy(Path.Combine(units, "champions.json"), Path.Combine(_folder, "units", "second.json"));
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Contains("second.json: id 'base:captain' appears twice in this pack.", error.Problems);
    }

    [Theory]
    [InlineData("troops.json", "price", 1, "base:light-infantry: price is 1, outside")]
    [InlineData("troops.json", "accuracy", 10_001, "base:skirmisher: ranged.accuracy is 10001, outside")]
    [InlineData("troops.json", "runUp", 5, "base:light-cavalry: charge.runUp is 5, outside")]
    [InlineData("troops.json", "impact", 0, "base:heavy-cavalry: charge.impact is 0, outside")]
    [InlineData("troops.json", "offence", 101, "base:heavy-infantry: melee.offence is 101, outside")]
    [InlineData("creatures.json", "offence", -1, "base:ogre: melee.offence is -1, outside")]
    [InlineData("creatures.json", "defence", 101, "base:cave-troll: defence is 101, outside")]
    [InlineData("creatures.json", "defence", -1, "base:ogre: defence is -1, outside")]
    public void Units_out_of_bounds_say_which_number_is_wrong(string file, string field, int value, string expected)
    {
        string units = File.ReadAllText(Path.Combine(Folders.BaseContent, "units", file));
        WritePack();
        Directory.CreateDirectory(Path.Combine(_folder, "units"));
        Write(Path.Combine("units", file), Regex.Replace(units, $"\"{field}\": \\d+", $"\"{field}\": {value}"));
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    /// <summary>It was counted in tiles once, and those were larger. A pack from that time should hear of it.</summary>
    [Fact]
    public void How_far_bands_wander_is_counted_in_movement_points()
    {
        string rules = File.ReadAllText(Path.Combine(Folders.BaseContent, "rules.json"));
        WritePack();
        Write("rules.json", Regex.Replace(rules, "\"roam\": \\d+", "\"roam\": 5"));
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Contains("rules: wild.roam is 5, outside", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void One_level_of_difficulty_has_to_be_fair()
    {
        WritePack();
        Write("rules.json", File.ReadAllText(Path.Combine(Folders.BaseContent, "rules.json")).Replace("\"income\": 10000", "\"income\": 10001", StringComparison.Ordinal));
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Contains("one of them has to be fair", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Only_one_level_of_difficulty_is_the_usual_one()
    {
        WritePack();
        Write("rules.json", File.ReadAllText(Path.Combine(Folders.BaseContent, "rules.json")).Replace("\"id\": \"hard\",", "\"id\": \"hard\", \"usual\": true,", StringComparison.Ordinal));
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Contains("rules: only one difficulty can be the usual one.", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Everyone can recruit all nine, so there is one of each kind for every way to fight. Elite squads come on top of them, three of a
    /// kind as well.
    /// </summary>
    [Fact]
    public void There_are_three_conventional_types_each_of_infantry_cavalry_and_archers()
    {
        UnitDef[] troops = [.. ContentLoader.Load(Folders.BaseContent).Units.Values.Where(unit => unit.Conventional)];
        Assert.All(troops.GroupBy(unit => (unit.Race, unit.Elite)), group => Assert.Equal(
            [(UnitRole.Infantry, 3), (UnitRole.Cavalry, 3), (UnitRole.Missile, 3)],
            group.GroupBy(unit => unit.Role).OrderBy(role => role.Key).Select(role => (role.Key, role.Count()))));
        Assert.All(troops.Where(unit => unit.Role == UnitRole.Missile), unit => Assert.NotNull(unit.Ranged));
        Assert.All(troops, unit => Assert.Equal(unit.Role == UnitRole.Cavalry, unit.Charge is not null));
    }

    /// <summary>A longer reach belongs to single attacks. Every unit has only one so far, so spearmen reach farther with all of theirs.</summary>
    [Fact]
    public void Troops_of_human_size_all_reach_as_far_except_spearmen()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent);
        int humanSize = content.Units["base:light-infantry"].Radius;
        UnitDef[] troops = [.. content.Units.Values.Where(unit => unit.Role is UnitRole.Infantry or UnitRole.Missile && unit.Radius == humanSize)];
        int[] reaches = [.. troops.Where(unit => !unit.Braces).Select(unit => unit.Melee.Reach).Distinct()];
        Assert.True(troops.Length >= 9, $"{troops.Length} troops of human size");
        Assert.Single(reaches);
        Assert.All(troops.Where(unit => unit.Braces), unit => Assert.True(unit.Melee.Reach > reaches[0], unit.Id));
    }

    [Fact]
    public void Nobody_starts_with_a_better_army()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent);
        IEnumerable<IReadOnlyList<SquadSpec>[]> games = MapFile.LoadAll(content, Folders.BaseContent)
            .Select(map => map.Starts.Select(start => start.Squads).ToArray())
            .Append([.. content.Faiths.Values.Select(faith => faith.StartingArmy ?? content.Rules.StartingArmy)]);
        foreach (IReadOnlyList<SquadSpec>[] armies in games)
        {
            int[] prices = [.. armies.Select(army => army.Sum(squad => content.Units[squad.Unit].Price))];
            Assert.InRange(prices.Max(), prices.Min(), prices.Min() * 103 / 100);
        }
    }

    [Fact]
    public void Broken_maps_say_what_is_wrong()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent);
        MapFile map = CampaignTests.Map();
        string[] sea = [.. map.Rows.Select((row, y) => y == 4 ? ".." + new string('~', 6) + row[8..] : row)];
        MapFile coast = map with { Rows = sea, Legend = new Dictionary<string, string>(map.Legend) { ["~"] = "base:sea" } };
        Assert.Contains("start of 'Order' at (4, 4) is on ground that nobody can enter", Problem(coast), StringComparison.Ordinal);
        Assert.Contains("unknown terrain ''", Problem(map with { Legend = new Dictionary<string, string> { ["."] = null! } }), StringComparison.Ordinal);
        Assert.Contains("outside the map", Problem(map with { Starts = [map.Starts[0], map.Starts[1] with { X = 99 }] }), StringComparison.Ordinal);
        Assert.Contains("shares its tile", Problem(map with { Starts = [map.Starts[0], map.Starts[1] with { X = 4, Y = 4 }] }), StringComparison.Ordinal);
        Assert.Contains("'den' shares its tile", Problem(map with { Sites = [new MapSite("den", "base:wolf-den", "Den", 4, 4, 0, [])] }), StringComparison.Ordinal);
        Assert.Contains("not in the legend", Problem(map with { Rows = [.. map.Rows.Skip(1), new string('?', 48)] }), StringComparison.Ordinal);
        Assert.Contains("format version 9", Problem(map with { FormatVersion = 9 }), StringComparison.Ordinal);
        Assert.Contains("unknown place, 'mod:ruin'", Problem(map with { Sites = [new MapSite("ruin", "mod:ruin", "Ruin", 8, 4, 0, [])] }), StringComparison.Ordinal);
        Assert.Contains("loot of -5", Problem(map with { Sites = [new MapSite("camp", "base:bandit-camp", "Camp", 8, 4, -5, [])] }), StringComparison.Ordinal);

        string Problem(MapFile broken) => Assert.Single(broken.Check(content));
    }

    /// <summary>The editor made maps of 32 tiles when tiles were twice as wide. They are small now, but they still belong to whoever made them.</summary>
    [Fact]
    public void Small_maps_that_the_editor_once_made_still_start_a_game()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent);
        IReadOnlyList<MapStart> starts = CampaignTests.Map().Starts;
        MapFile small = MapEditor.Blank("Small", 32) with { Starts = [starts[0] with { X = 4, Y = 4 }, starts[1] with { X = 20, Y = 20 }] };
        Assert.Empty(small.Check(content));
        Campaign campaign = small.StartCampaign(content, 1, humanStart: null);
        for (int turn = 0; turn < 12; turn++)
        {
            CampaignAi.PlayTurn(campaign);
        }

        MapFile tiny = small with { Rows = [.. small.Rows.Take(31).Select(row => row[..31])] };
        Assert.Contains("must be 32 to 512 tiles", Assert.Single(tiny.Check(content)), StringComparison.Ordinal);
    }

    /// <summary>Half a turn puts one side of the first map on top of the other, so only the peoples and their leaders decide.</summary>
    [Fact]
    public void The_first_map_is_the_same_for_both_sides()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent);
        MapFile map = MapFile.Load(Path.Combine(Folders.BaseContent, "maps", "first-steps.map.json"), content);
        WorldMap world = map.BuildWorld(content);
        Assert.Equal(2, map.Starts.Count);
        Assert.All(Enumerable.Range(0, world.Grid.Count).Select(world.Grid.PointAt), tile =>
            Assert.Equal(world.TerrainAt(tile), world.TerrainAt(AfterHalfATurn(tile.X, tile.Y))));
        Assert.All(map.Sites, site => Assert.Contains(map.Sites, other => AfterHalfATurn(other.X, other.Y) == new GridPoint(site.X, site.Y)
            && other.Place == site.Place && other.Loot == site.Loot && other.Guards.SequenceEqual(site.Guards)));

        GridPoint AfterHalfATurn(int x, int y) => world.Grid.Wrap(map.Starts[0].X + map.Starts[1].X - x, map.Starts[0].Y + map.Starts[1].Y - y);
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

    /// <summary>An old file rarely fits the records of today. The player should read why, not which field is missing.</summary>
    [Fact]
    public void Files_of_another_version_say_so()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent);
        Write("old.json", """{ "formatVersion": 1, "starts": [{ "faith": "base:order" }] }""");
        string file = Path.Combine(_folder, "old.json");
        Assert.Contains("another version of the game", Assert.Throws<ContentException>(() => MapFile.Load(file, content)).Message, StringComparison.Ordinal);
        Assert.Contains("another version of the game", Assert.Throws<ContentException>(() => SaveFile.Load(file, content)).Message, StringComparison.Ordinal);
    }

    /// <summary>Saving halfway must not change how the campaign goes on, even with a battle waiting.</summary>
    [Fact]
    public void A_loaded_game_continues_exactly_like_the_original()
    {
        (string file, MapFile map, Campaign original) = NewGame();
        original.Execute(new MoveArmy(original.State.Armies[0].Id, new GridPoint(8, 4)));
        Assert.NotNull(original.State.Pending);

        SaveFile.Write(file, map, original.State);
        Campaign loaded = SaveFile.Load(file, original.Content).Campaign;
        Assert.Equal(original.State.Hash(), loaded.State.Hash());
        foreach (Campaign campaign in (Campaign[])[original, loaded])
        {
            for (int turn = 0; turn < 10 && campaign.State.Winner is null; turn++)
            {
                campaign.Execute(new FightAutomatically());
                CampaignAi.PlayTurn(campaign);
            }
        }

        Assert.Equal(original.State.Hash(), loaded.State.Hash());
    }

    /// <summary>The first screen says which game it goes on with, and must not stumble over a broken one.</summary>
    [Fact]
    public void A_save_says_what_it_is_about()
    {
        (string file, MapFile map, Campaign campaign) = NewGame();
        campaign.State.Turn = 12;
        SaveFile.Write(file, map, campaign.State);
        Assert.Equal(new SaveSummary(campaign.State.Players[0].Faction.Name, 12, campaign.State.Seed), SaveFile.Describe(file));

        string json = File.ReadAllText(file);
        string older = json.Replace($"\"formatVersion\": {SaveFile.CurrentVersion},", "\"formatVersion\": 1,", StringComparison.Ordinal);
        Assert.NotEqual(json, older);
        foreach (string broken in (string[])[string.Empty, "[]", "{}", json[..(json.Length / 2)], older, json.Replace("\"isHuman\": true", "\"isHuman\": false", StringComparison.Ordinal)])
        {
            File.WriteAllText(file, broken);
            Assert.Null(SaveFile.Describe(file));
        }

        File.Delete(file);
        Assert.Null(SaveFile.Describe(file));
    }

    /// <summary>A full disk or a file that somebody else holds costs the new save, but never the one before it.</summary>
    [Fact]
    public void A_save_that_fails_leaves_everything_as_it_was()
    {
        (string file, MapFile map, Campaign campaign) = NewGame();
        SaveFile.Write(file, map, campaign.State);
        string before = File.ReadAllText(file);
        Directory.CreateDirectory(file + ".new");
        campaign.State.Turn = 12;
        Assert.ThrowsAny<SystemException>(() => SaveFile.Write(file, map, campaign.State));
        Assert.Equal(before, File.ReadAllText(file));

        string taken = Path.Combine(_folder, "taken");
        Directory.CreateDirectory(taken);
        Assert.ThrowsAny<SystemException>(() => SaveFile.Write(taken, map, campaign.State));
        Assert.False(File.Exists(taken + ".new"));
    }

    /// <summary>A save holds its own armies, so it can still be played after the numbers of the game have changed.</summary>
    [Fact]
    public void A_save_outlives_changes_to_the_rules()
    {
        MapFile map = CampaignTests.Map();
        MapStart veterans = map.Starts[0] with { Squads = [.. Enumerable.Repeat(new SquadSpec("base:light-infantry", 3), 4)] };
        map = map with { Starts = [veterans, map.Starts[1]] };
        Campaign campaign = CampaignTests.Start(map);
        string file = Path.Combine(_folder, "game.save.json");
        SaveFile.Write(file, map, campaign.State);
        GameContent after = campaign.Content with { Rules = campaign.Content.Rules with { Levels = new LevelRules(2000, 2000) } };
        Assert.Equal(campaign.State.Hash(), SaveFile.Load(file, after).Campaign.State.Hash());
    }

    /// <summary>Each of these once crashed the game or left it stuck.</summary>
    [Fact]
    public void Broken_saves_say_what_is_wrong()
    {
        Assert.Contains("nobody's turn", Problem(state => state.ActivePlayer = 2), StringComparison.Ordinal);
        Assert.Contains("no human player", Problem(state => state.Players[0] = OfTheComputer(state.Players[0])), StringComparison.Ordinal);
        Assert.Contains("a lord is in none", Problem(state => state.Players[0].Lord = state.Armies[1].Squads[0].Id), StringComparison.Ordinal);
        Assert.Contains(
            "no loaded pack provides the place 'mod:ruin'",
            Problem(state => state.Sites[0] = Ruin(state, "ruin")),
            StringComparison.Ordinal);
        Assert.Contains("no end", Problem(state => state.Players.ForEach(player => player.IsDefeated = true)), StringComparison.Ordinal);
        Assert.Contains("no end", Problem(state => state.Winner = 7), StringComparison.Ordinal);
        Assert.Contains("who does not exist", Problem(state => state.Sites[0].Owner = 2), StringComparison.Ordinal);
        Assert.Contains("started where nobody can be", Problem(state => state.Starts.RemoveAt(0)), StringComparison.Ordinal);
        Assert.Contains("where it cannot be", Problem(state => state.Armies[0].Position = new GridPoint(198, 4)), StringComparison.Ordinal);
        Assert.Contains("where it cannot be", Problem(state => state.Armies[0].Position = state.Armies[1].Position), StringComparison.Ordinal);
        Assert.Contains("two places have the same id", Problem(state => state.Sites.Add(Twin(state.Sites[0]))), StringComparison.Ordinal);
        Assert.Contains("no squads", Problem(state => state.Armies[0].Squads.Clear()), StringComparison.Ordinal);
        Assert.Contains("the artifact 'mod:stone'", Problem(state => state.Artifacts.Add(new Artifact { Id = "mod:stone" })), StringComparison.Ordinal);
        Assert.Contains("impossible level", Problem(state => state.Armies[0].Squads[0].Level = int.MaxValue), StringComparison.Ordinal);
        Assert.Contains("impossible level", Problem(state => state.Armies[0].Squads[0].FigureHealth.Clear()), StringComparison.Ordinal);
        Assert.Contains("impossible level", Problem(state => state.Armies[0].Squads[0].FigureHealth[0] = int.MaxValue), StringComparison.Ordinal);
        Assert.Contains("impossible level", Problem(state => state.Armies[0].Squads[0].Mana = int.MaxValue), StringComparison.Ordinal);
        Assert.Contains("unknown faith, 'mod:none'", Problem(state => state.Armies[0].Squads[0] = new Squad { Id = 1, Unit = "base:wolf", Faith = "mod:none", FigureHealth = [100] }), StringComparison.Ordinal);
        Assert.Contains("unknown culture, 'mod:none'", Problem(state => state.Armies[0].Squads[0] = new Squad { Id = 1, Unit = "base:wolf", Culture = "mod:none", FigureHealth = [100] }), StringComparison.Ordinal);
        Assert.Contains("same id", Problem(state => state.NextId = 1), StringComparison.Ordinal);
        Assert.Contains("no attacker", Problem(state => state.Pending = new PendingBattle(77, state.Sites[0].Position)), StringComparison.Ordinal);
        Assert.Contains("no attacker", Problem(state => state.Pending = new PendingBattle(state.Armies[0].Id, new GridPoint(18, 18))), StringComparison.Ordinal);
        AssertDamaged("$.state.armies[2] must not be null", Refusal(state => state.Armies.Add(null!)));
        Assert.Contains("remembers something that cannot be", Problem(state => state.Players[1].Knowledge.Sites.Add(new SeenSite(1, Ruin(state, "ruin")))), StringComparison.Ordinal);
        Assert.Contains("no loaded pack provides the place 'mod:ruin'", Problem(state => state.Players[1].Knowledge.Sites.Add(new SeenSite(1, Ruin(state, state.Sites[0].Id)))), StringComparison.Ordinal);

        Assert.Contains("remembers something that cannot be", Problem(state => state.Players[1].Knowledge.Armies.Add(Band("base:wolf", x: 99))), StringComparison.Ordinal);
        Assert.Contains("the artifact 'mod:stone'", Problem(state => Merchant(state).Artifact = "mod:stone"), StringComparison.Ordinal);
        Assert.Contains("somewhere else too", Problem(state => state.Artifacts.Add(new Artifact { Id = Merchant(state).Artifact!, Site = state.Sites[0].Id })), StringComparison.Ordinal);
        Assert.Contains("a traveller visits", Problem(state => state.Travellers[0].Host = 2), StringComparison.Ordinal);
        Assert.Contains("a traveller visits", Problem(state => state.Travellers[0].Site = "nowhere"), StringComparison.Ordinal);
        Assert.Contains("a traveller visits", Problem(state => state.Travellers[0].Artifact = "base:war-banner"), StringComparison.Ordinal);
        Assert.Contains("a traveller visits", Problem(state => Merchant(state).Squads.Add(new Squad { Id = state.TakeId(), Unit = "base:bandit", FigureHealth = [100] })), StringComparison.Ordinal);
        Assert.Contains("a traveller is where nobody can be", Problem(state => state.Travellers[0].Position = new GridPoint(198, 4)), StringComparison.Ordinal);
        Assert.Contains("a traveller is where nobody can be", Problem(state => state.Travellers[0].Goal = "nowhere"), StringComparison.Ordinal);
        Assert.Contains("a traveller is where nobody can be", Problem(state => state.Travellers[0].Site = state.Sites[0].Id), StringComparison.Ordinal);
        Assert.Contains("impossible level", Problem(state =>
        {
            (state.Travellers[0].Site, state.Travellers[0].Goal, state.Travellers[0].Position) = (state.Sites[0].Id, null, state.Sites[0].Position);
            state.Travellers[0].Squads.Add(new Squad { Id = state.TakeId(), Unit = "base:bandit", Level = 0, FigureHealth = [100] });
        }), StringComparison.Ordinal);
        Assert.Contains("impossible time", Problem(state => state.Players[0].TradeDeal = -1), StringComparison.Ordinal);
        Assert.Contains("no loaded pack provides the unit 'mod:imp'", Problem(state => state.Players[1].Knowledge.Armies.Add(Band("mod:imp", x: 2))), StringComparison.Ordinal);

        static Army Band(string unit, int x) => new()
        {
            Id = 1,
            Owner = Player.Nobody,
            Position = new GridPoint(x, 2),
            Squads = [new Squad { Id = 1, Unit = unit, FigureHealth = [100] }],
        };

        static Traveller Merchant(CampaignState state) => state.Travellers.Find(traveller => traveller.Kind == TravellerKind.Merchant)!;

        static Site Ruin(CampaignState state, string id) => new() { Id = id, Place = "mod:ruin", Name = "Ruin", Position = state.Sites[0].Position, Guards = [] };

        string Problem(Action<CampaignState> spoil) => Refusal(spoil).Message;

        ContentException Refusal(Action<CampaignState> spoil)
        {
            (string file, MapFile map, Campaign campaign) = NewGame();
            spoil(campaign.State);
            SaveFile.Write(file, map, campaign.State);
            return Assert.Throws<ContentException>(() => SaveFile.Load(file, campaign.Content));
        }

        // Beside the other, where nobody stands.
        static Site Twin(Site site) => new() { Id = site.Id, Place = site.Place, Name = site.Name, Position = site.Position with { X = site.Position.X + 1 }, Guards = [] };

        static Player OfTheComputer(Player player) => new() { Faction = player.Faction, IsHuman = false, Knowledge = player.Knowledge, Income = player.Income };
    }

    /// <summary>The player reads that the file is damaged, and nothing about its format. The log says where it breaks off.</summary>
    [Fact]
    public void A_save_that_nobody_can_read_says_so_in_plain_words()
    {
        (string file, MapFile map, Campaign campaign) = NewGame();
        SaveFile.Write(file, map, campaign.State);
        string json = File.ReadAllText(file);
        foreach (string broken in (string[])[string.Empty, "{", "[]", json[..(json.Length / 2)]])
        {
            File.WriteAllText(file, broken);
            AssertDamaged(string.Empty, Assert.Throws<ContentException>(() => SaveFile.Load(file, campaign.Content)));
        }

        File.Delete(file);
        Assert.StartsWith("game.save.json: ", Assert.Throws<ContentException>(() => SaveFile.Load(file, campaign.Content)).Message, StringComparison.Ordinal);
    }

    private static void AssertDamaged(string where, ContentException refusal)
    {
        Assert.Equal("This saved game is damaged and cannot be loaded.", refusal.Message);
        Assert.Contains(where, Assert.IsType<JsonException>(refusal.InnerException, exactMatch: false).Message, StringComparison.Ordinal);
    }

    /// <summary>Whatever is changed in a save, it is either refused with a reason or can be played.</summary>
    [Fact]
    public void A_damaged_save_never_crashes_the_game()
    {
        (string file, MapFile map, Campaign campaign) = NewGame();
        campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, campaign.State.Sites[0].Position));
        Assert.NotNull(campaign.State.Pending);
        SaveFile.Write(file, map, campaign.State);
        string json = File.ReadAllText(file);
        int played = 0;
        const int Files = 800;
        for (int seed = 0; seed < Files; seed++)
        {
            Rng rng = new((ulong)seed);
            JsonNode save = JsonNode.Parse(json)!;
            for (int change = rng.Between(1, 2); change > 0; change--)
            {
                Damage(save, rng);
            }

            File.WriteAllText(file, save.ToJsonString());
            try
            {
                Campaign loaded = SaveFile.Load(file, campaign.Content).Campaign;
                for (int turn = 0; turn < 6; turn++)
                {
                    loaded.Execute(new FightAutomatically());
                    CampaignTests.PlayOthers(loaded);
                    loaded.Execute(new EndTurn());
                }

                played++;
            }
            catch (ContentException)
            {
                // Refused, which is as good as playable.
            }
            catch (Exception error)
            {
                Assert.Fail($"seed {seed}: {error}\n{save["state"]}");
            }
        }

        // Neither outcome may be so rare that the test proves nothing.
        Assert.InRange(played, Files / 20, Files * 19 / 20);
    }

    /// <summary>Replaces or repeats one value somewhere in the state.</summary>
    private static void Damage(JsonNode save, Rng rng)
    {
        List<(JsonNode Parent, string Name, int Index)> places = [];
        Collect(save["state"]);
        (JsonNode parent, string name, int index) = places[rng.Next(places.Count)];
        JsonNode? old = parent is JsonArray list ? list[index] : parent[name];
        JsonNode? value = rng.Next(10) switch
        {
            0 => null,
            1 => int.MaxValue,
            2 => int.MinValue,
            3 => -1,
            4 => 0,
            5 => "x",
            6 => new JsonArray(),
            7 => old?.DeepClone(),
            8 => rng.Next(2) == 0,
            _ => rng.Next(40),
        };
        if (parent is not JsonArray entries)
        {
            parent[name] = value;
        }
        else if (rng.Next(3) == 0)
        {
            entries.Add(value);
        }
        else
        {
            entries[index] = value;
        }

        void Collect(JsonNode? node)
        {
            if (node is JsonObject record)
            {
                foreach ((string name, JsonNode? member) in record)
                {
                    places.Add((record, name, 0));
                    Collect(member);
                }
            }
            else if (node is JsonArray list)
            {
                for (int index = 0; index < list.Count; index++)
                {
                    places.Add((list, string.Empty, index));
                    Collect(list[index]);
                }
            }
        }
    }

    private (string File, MapFile Map, Campaign Campaign) NewGame()
    {
        MapFile map = CampaignTests.Map(new MapSite("camp", "base:bandit-camp", "Camp", 8, 4, 150, [new SquadSpec("base:wolf")]));
        return (Path.Combine(_folder, "game.save.json"), map, CampaignTests.Start(map));
    }

    /// <summary>Those that no pictures go without.</summary>
    private static string[] FourMotions() => [Motion("idle"), Motion("walk", stride: 900), Motion("attack"), Motion("die")];

    private static string Sprites(string unit, string[] motions) =>
        $$"""[{ "unit": "{{unit}}", "framesPerSecond": 24, "scale": 2, "motions": [{{string.Join(", ", motions)}}] }]""";

    /// <summary>Five frames of 10 x 15 pixels, four of them in the first row.</summary>
    private static string Motion(string action, int contact = 0, int stride = 0, int views = 8, string file = "sheets/any.png", IEnumerable<string>? files = null) =>
        $$"""
        { "action": "{{action}}", "frames": 5, "contact": {{contact}}, "stride": {{stride}}, "views": [
          {{string.Join(", ", (files ?? Enumerable.Repeat(file, views)).Select(sheet => $$"""{ "file": "{{sheet}}", "width": 10, "height": 15, "columns": 4, "x": 5, "y": 14 }"""))}}] }
        """;

    /// <summary>A pack whose light infantry has only one pressed sheet, for every motion and every view.</summary>
    private void WritePressed(byte[] sheet)
    {
        Write("sheets/any.dds", string.Empty);
        File.WriteAllBytes(Path.Combine(_folder, "sheets/any.dds"), sheet);
        Write("sprites.json", Sprites("base:light-infantry", [.. FourMotions().Select(motion => motion.Replace(".png", ".dds"))]));
    }

    /// <summary>What is wrong with the first motion of the light infantry, each thing once.</summary>
    private static string[] ProblemsOfIdle(Func<GameContent> load)
    {
        const string Name = "sprites.json: base:light-infantry: idle: ";
        try
        {
            load();
            return [];
        }
        catch (ContentException error)
        {
            return [.. error.Problems.Where(problem => problem.StartsWith(Name, StringComparison.Ordinal)).Select(problem => problem[Name.Length..]).Distinct()];
        }
    }

    /// <summary>The beginning of a picture, which is all that the checks read.</summary>
    private void WritePng(string file, byte width, byte height)
    {
        Write(file, string.Empty);
        File.WriteAllBytes(Path.Combine(_folder, file), [0x89, .. "PNG\r\n"u8, 0x1A, (byte)'\n', 0, 0, 0, 13, .. "IHDR"u8, 0, 0, 0, width, 0, 0, 0, height]);
    }

    /// <summary>An empty pressed sheet with all its smaller copies.</summary>
    private static byte[] Dds(byte width, byte height, int blocks)
    {
        byte[] file = new byte[148 + (16 * blocks)];
        "DDS "u8.CopyTo(file);
        "DX10"u8.CopyTo(file.AsSpan(84));
        (file[12], file[16], file[28], file[128]) = (height, width, 6, 98);
        return file;
    }

    private void WritePack() => Write("pack.json", """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");

    private void Write(string file, string json)
    {
        string path = Path.Combine(_folder, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, json);
    }
}

internal static class Folders
{
    public static string BaseContent { get; } = Path.Combine(FindRoot(), "content", "base");

    public static string Sounds { get; } = Path.Combine(FindRoot(), "content", "sounds");

    public static string PackForTheSelfTest { get; } = Path.Combine(FindRoot(), "tests", "packs", "heath");

    /// <summary>A pack with two invented units who throw at crowds.</summary>
    public static string Throwers { get; } = Path.Combine(FindRoot(), "tests", "packs", "marsh");

    public static string Pages { get; } = Path.Combine(FindRoot(), "docs");

    /// <summary>Games that older versions have written, exactly as they did.</summary>
    public static string OldSaves { get; } = Path.Combine(FindRoot(), "tests", "Covenant.Content.Tests", "Saves");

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
