using System.Collections.Frozen;
using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>What people wear and what their bodies look like, and whose pictures they show. No rule reads any of it.</summary>
public sealed class DressTests : IDisposable
{
    private const string Delta = "mod:delta";
    private const string Light = "base:light-infantry";
    private const string Heavy = "base:heavy-infantry";
    private const string Captain = "base:captain";
    private const string Fire = "base:fire";

    /// <summary>Under Fire they wear something else.</summary>
    private const string Cultures = """
        [{
          "id": "mod:delta", "name": "Delta", "races": ["base:human", "base:elf", "base:dwarf"], "shield": "kite",
          "dress": { "cap": { "top": "knot", "rim": "wide" }, "helmet": { "top": "comb", "height": 7000 }, "cut": "skirt", "second": "8f9a55", "metal": "7f8a7c" },
          "sides": [{ "elements": ["base:fire"], "dress": { "cut": "wrap", "cap": null }, "shield": "small" }]
        }]
        """;

    private static readonly GameContent Base = ContentLoader.Load(Folders.BaseContent);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-dress-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>Nobody of the open set wears anything of their own, so everybody looks as before.</summary>
    [Fact]
    public void Who_says_nothing_looks_as_before()
    {
        FactionDef[] factions = [.. Base.Cultures.Keys.Select(culture => Base.Factions["base:order"] with { Culture = culture })];
        Assert.All(factions, faction => Assert.All(Base.Units.Values, unit =>
        {
            foreach (Grip grip in Enum.GetValues<Grip>())
            {
                LookDef look = Base.LookOf(unit, faction with { Grip = grip });
                Assert.Null(look.Dress);
                Assert.Null(look.Headgear);
                if (look.Shield != ShieldShape.None && (unit.Conventional || unit.Id == Captain))
                {
                    Assert.Equal(Base.Cultures[faction.Culture].Shield, look.Shield);
                }
            }
        }));
    }

    /// <summary>Its troops of every race and its captains wear it. Creatures, people for hire and all others do not.</summary>
    [Fact]
    public void The_dress_reaches_troops_and_captains_and_nobody_else()
    {
        GameContent content = Load(Cultures);
        FactionDef own = Of("base:order");
        DressDef dress = content.Cultures[Delta].Dress!;
        Assert.All(content.Units.Values, unit => Assert.Equal(unit.Conventional || unit is { Role: UnitRole.Champion, Race: null } ? dress : null, content.LookOf(unit, own).Dress));
        Assert.All(content.Units.Values, unit => Assert.Null(content.LookOf(unit, null).Dress));
        Assert.All(content.Units.Values, unit => Assert.Null(content.LookOf(unit, own with { Culture = "base:norse" }).Dress));

        LookDef capped = content.LookOf(content.Units[Light], own) with { Helmet = false };
        Assert.Equal((dress.Cap, dress.Helmet), (capped.Headgear, (capped with { Helmet = true }).Headgear));

        // All else is as it would be without the clothes, and so are shields and great weapons.
        GameContent bare = Load(Cultures.Replace("\"dress\": { \"cap\"", "\"dress\": null, \"pictures\": \"any\" }, { \"id\": \"mod:other\", \"name\": \"Other\", \"races\": [\"base:human\"], \"dress\": { \"cap\"", StringComparison.Ordinal));
        foreach (UnitDef unit in content.Units.Values)
        {
            foreach (Grip grip in Enum.GetValues<Grip>())
            {
                Assert.Equal(bare.LookOf(bare.Units[unit.Id], own with { Grip = grip }), content.LookOf(unit, own with { Grip = grip }) with { Dress = null });
            }
        }
    }

    /// <summary>A squad keeps the clothes of its own faith when it serves a faction with another one.</summary>
    [Fact]
    public void The_faith_of_the_squad_decides()
    {
        GameContent content = Load(Cultures);
        (FactionDef order, FactionDef fire) = (Of("base:order"), Of(Fire));
        UnitDef unit = content.Units[Light];
        Assert.Equal((CutShape.Skirt, CutShape.Wrap), (content.LookOf(unit, order).Dress!.Cut, content.LookOf(unit, fire).Dress!.Cut));
        Assert.Equal((CutShape.Wrap, CutShape.Skirt), (content.LookOf(unit, order, faith: Fire).Dress!.Cut, content.LookOf(unit, fire, faith: "base:order").Dress!.Cut));
        Assert.Equal((ShieldShape.Kite, ShieldShape.Small), (content.LookOf(unit, order with { Grip = Grip.Shield }).Shield, content.LookOf(unit, order with { Grip = Grip.Shield }, faith: Fire).Shield));
        Assert.Null((content.LookOf(unit, fire) with { Helmet = false }).Headgear);
    }

    /// <summary>What a form says comes before its race, and the colours of a faith before both. What only fits riders shows on nobody else.</summary>
    [Fact]
    public void A_race_says_what_its_bodies_look_like()
    {
        GameContent content = Load(Cultures, """
            [{
              "id": "mod:hornfolk", "name": "Hornfolk", "branch": { "of": "base:elf", "cultures": ["mod:delta"] },
              "traits": {
                "adjective": "Horn", "health": 10000, "blow": 10000, "interval": 10000, "shot": 10000, "range": 10000, "accuracy": 10000, "ears": true, "skin": "111111",
                "features": { "horn": true, "snout": "muzzle", "tail": true, "legs": "hooves", "wings": "skin", "joined": true, "beard": true, "skin": "8a6a4a", "hair": "3a2a1c" }
              },
              "types": [
                { "type": "base:heavy-infantry", "features": { "wings": "none", "skin": "222222" } },
                { "type": "base:light-infantry", "form": "small", "follows": [{ "faith": "base:air" }], "features": { "legs": "smoke", "beard": false, "ears": false, "longHair": true, "hair": "333333" } }
              ],
              "kinds": [{ "elements": ["base:fire", "base:fire"], "skin": "444444", "hair": "555555" }]
            }]
            """);
        LookDef light = LookOf("mod:hornfolk-light-infantry", "base:order");
        Assert.Equal((true, SnoutShape.Muzzle, true, LegShape.Hooves, WingShape.Skin, false), (light.Horn, light.Snout, light.Tail, light.Legs, light.Wings, light.Joined));
        Assert.Equal((true, true, "8a6a4a", "3a2a1c"), (light.Mane, light.Ears, light.Skin, light.Hair));

        LookDef rider = LookOf("mod:hornfolk-heavy-cavalry", "base:order");
        Assert.Equal((true, false, LegShape.None, SnoutShape.Muzzle), (rider.Joined, rider.Tail, rider.Legs, rider.Snout));
        LookDef heavy = LookOf("mod:hornfolk-heavy-infantry", "base:order");
        Assert.Equal((WingShape.None, SnoutShape.Muzzle, "222222", "3a2a1c"), (heavy.Wings, heavy.Snout, heavy.Skin, heavy.Hair));
        LookDef small = LookOf("mod:hornfolk-light-infantry-small", "base:air");
        Assert.Equal((LegShape.Smoke, WingShape.Skin, false, false, true, "8a6a4a", "333333"), (small.Legs, small.Wings, small.Mane, small.Ears, small.LongHair, small.Skin, small.Hair));

        // Every version has the colours of the faith, whatever its own ones are.
        Assert.All(content.Units.Values.Where(unit => unit.Race == "mod:hornfolk"), unit => Assert.Equal(("444444", "555555"), (LookOf(unit.Id, Fire).Skin, LookOf(unit.Id, Fire).Hair)));
        Assert.Equal("444444", content.LookOf(content.Units[Captain], Of(Fire) with { Races = ["mod:hornfolk", "mod:hornfolk", "base:human"] }).Skin);

        // Nobody else has any of it.
        Assert.All(Base.Units.Values.Where(unit => unit.Race is not null), unit => Assert.Equal(unit.Look, content.Units[unit.Id].Look));

        LookDef LookOf(string unit, string faith) => content.LookOf(content.Units[unit], Of(faith));
    }

    /// <summary>
    /// A culture without pictures of its own can ask to be drawn, rather than to look like everybody. What was made for just this
    /// version of a race still counts.
    /// </summary>
    [Fact]
    public void A_culture_can_do_without_the_pictures_of_others()
    {
        FactionDef own = Of("base:order") with { Races = ["base:dwarf", "base:dwarf", "base:human"], Grip = Grip.Shield };
        string[] units = [Light, "base:dwarf-light-infantry", Heavy, "base:dwarf-heavy-infantry", Captain, "base:wolf"];
        string[] made = [Record(Light), Record(Light, "\"grip\": \"shield\", \"weapon\": \"spear\""), Record("base:dwarf-light-infantry"), Record(Heavy), Record(Captain), Record("base:wolf")];
        Assert.Equal([Light, "base:dwarf-light-infantry", Heavy, Heavy, Captain, "base:wolf"], Shown("any", made));
        Assert.Equal([null, "base:dwarf-light-infantry", null, null, null, "base:wolf"], Shown("own", made));
        Assert.Equal([Light, Light, null, null, null, null], Shown("own", Record(Light, "\"culture\": \"mod:delta\"")));
        Assert.Equal([Light, Light, null, null, null, null], Shown("own", Record(Light, "\"culture\": \"mod:delta\", \"grip\": \"shield\"")));

        string?[] Shown(string use, params string[] sprites)
        {
            GameContent content = Load(Drawn(use), sprites: sprites);
            return [.. units.Select(unit => content.PicturesOf(content.Units[unit], own)?.Sprites.Unit)];
        }
    }

    [Fact]
    public void A_race_can_do_without_the_pictures_of_others()
    {
        string[] made = [Record(Light), Record("mod:hornfolk-heavy-infantry"), Record(Heavy), Record("base:elf-archer"), Record("base:archer")];
        Assert.Equal([Light, "mod:hornfolk-heavy-infantry", "mod:hornfolk-heavy-infantry", "base:elf-archer"], Shown("any"));
        Assert.Equal([null, "mod:hornfolk-heavy-infantry", null, null], Shown("own"));

        string?[] Shown(string use)
        {
            GameContent content = Load(Cultures, $$"""
                [{
                  "id": "mod:hornfolk", "name": "Hornfolk", "pictures": "{{use}}", "branch": { "of": "base:elf", "cultures": ["mod:delta"] },
                  "traits": { "adjective": "Horn", "health": 10000, "blow": 10000, "interval": 10000, "shot": 10000, "range": 10000, "accuracy": 10000 },
                  "types": [{ "type": "base:heavy-infantry", "form": "tall", "follows": [{ "faith": "base:air" }], "people": "Tall Hornfolk" }]
                }]
                """, made);
            return
            [
                .. ((string[])["light-infantry", "heavy-infantry", "heavy-infantry-tall", "archer"])
                    .Select(unit => content.PicturesOf(content.Units[$"mod:hornfolk-{unit}"], Of(unit.EndsWith("tall", StringComparison.Ordinal) ? "base:air" : "base:order"))?.Sprites.Unit),
            ];
        }
    }

    /// <summary>
    /// Captains are people of the leading race. Where that one would rather be drawn, nobody leads it who looks like somebody else, unless
    /// a pack has pictures of just these captains.
    /// </summary>
    [Fact]
    public void The_captains_of_a_race_that_is_drawn_are_drawn_as_well()
    {
        string[] usual = [Record(Captain), Record(Captain, "\"culture\": \"mod:delta\""), Record("base:mage")];
        string[] led = [Captain, "base:mage"];
        (string?, string?, int)?[] both = [(Captain, Delta, 13200), ("base:mage", null, 13200)];
        Assert.Equal(both, Shown("any", Hornfolk, usual));
        Assert.Equal([null, null], Shown("own", Hornfolk, usual));

        // Whoever only has them among its people is led by others, and nobody has no people at all.
        (string?, string?, int)?[] asEver = [(Captain, Delta, 10000), ("base:mage", null, 10000)];
        Assert.Equal(asEver, Shown("any", Human, usual));
        Assert.Equal(asEver, Shown("own", Human, usual));
        Assert.Equal([(Captain, null, 10000), ("base:mage", null, 10000)], Shown("own", null, usual));

        // What was made for them is as large as they are.
        const string Horned = "mod:hornfolk-captain";
        Assert.Equal([(Horned, null, 10000), ("base:mage", null, 13200)], Shown("any", Hornfolk, [.. usual, Record(Horned)]));
        Assert.Equal([(Horned, null, 10000), null], Shown("own", Hornfolk, [.. usual, Record(Horned)]));
        Assert.Equal([(Horned, Delta, 10000), null], Shown("own", Hornfolk, [.. usual, Record(Horned), Record(Horned, "\"culture\": \"mod:delta\"")]));
        Assert.Equal(asEver, Shown("own", Human, [.. usual, Record(Horned)]));

        // A branch asks its family before everybody else, like its troops.
        Assert.Equal([("base:elf-captain", null, 12336), ("base:mage", null, 13200)], Shown("any", Hornfolk, [.. usual, Record("base:elf-captain")]));
        Assert.Equal([null, null], Shown("own", Hornfolk, [.. usual, Record("base:elf-captain")]));

        Refuse("sprites.json: unknown unit 'mod:hornfolk-wolf'.", Cultures, Horns("own"), sprites: [Record("mod:hornfolk-wolf")]);
        Refuse($"{Horned} with bow: they neither shoot nor throw anything.", Cultures, Horns("own"), sprites: [Record(Horned, "\"weapon\": \"bow\"")]);

        // Whom they show, for which culture, and how much higher than in the pictures.
        (string?, string?, int)?[] Shown(string use, FactionDef? owner, string[] sprites)
        {
            GameContent content = Load(Cultures, Horns(use), sprites);
            Assert.All(led, unit => Assert.Equal(owner?.LeadingRace == "mod:hornfolk" ? 13200 : 10000, content.LookOf(content.Units[unit], owner).Size * 10000L / (content.Units[unit].Look?.Size ?? 10000)));
            return [.. led.Select(unit => content.PicturesOf(content.Units[unit], owner) is { } shown ? (shown.Sprites.Unit, shown.Sprites.Culture, shown.Height) : ((string?, string?, int)?)null)];
        }
    }

    /// <summary>
    /// Whatever a pack has pictures of, captains look for theirs as the troops of the leading race do, and are as large in them. That goes
    /// for every race that somebody can lead with, and whatever the race and the culture say about the pictures of others.
    /// </summary>
    [Theory]
    [InlineData("any", "any")]
    [InlineData("any", "own")]
    [InlineData("own", "any")]
    [InlineData("own", "own")]
    public void Captains_look_for_pictures_as_troops_do(string race, string culture)
    {
        GameContent content = Load(Drawn(culture), Horns(race), [Record(Light)]);
        SpriteDef some = Assert.Single(content.Sprites).Value;
        (string Of, string? Culture)[] all =
            [("base", null), ("base", Delta), ("base:elf", null), ("base:elf", Delta), ("base:dwarf", null), ("mod:hornfolk", null), ("mod:hornfolk", Delta), ("mod:hornfolk", "base:norse")];
        HashSet<(string?, string?, int, int)> seen = [];
        for (int made = 0; made < 1 << all.Length; made++)
        {
            (string Of, string? Culture)[] there = [.. all.Where((_, number) => (made >> number & 1) == 1)];
            GameContent with = content with
            {
                Sprites = there.SelectMany(one => (string[])["light-infantry", "captain"], (one, unit) => some with { Unit = one.Of == "base" ? $"base:{unit}" : $"{one.Of}-{unit}", Culture = one.Culture })
                    .ToFrozenDictionary(SpriteKey.Of),
            };
            foreach (string leading in (string[])["base:human", "base:elf", "base:dwarf", "mod:hornfolk"])
            {
                FactionDef owner = Of("base:order") with { Races = [leading, leading, leading] };
                (string?, string?, int, int) troop = Shown(with, Light, owner);
                Assert.Equal(troop, Shown(with, Captain, owner));
                seen.Add(troop);
            }
        }

        // Otherwise it would be easy for them to agree.
        Assert.True(seen.Count >= 6, $"{seen.Count} ways to look");

        static (string? Of, string? Culture, int Width, int Height) Shown(GameContent content, string type, FactionDef owner) =>
            content.PicturesOf(content.Units[content.VersionFor(owner, type)], owner) is not { } shown ? default
                : (shown.Sprites.Unit.Replace("light-infantry", "captain", StringComparison.Ordinal), shown.Sprites.Culture, shown.Width, shown.Height);
    }

    /// <summary>
    /// A pack can have somebody whose id is what the captain of a race would be called. Their pictures are those of nobody else, and those
    /// that they have as a lord show no other lord.
    /// </summary>
    [Fact]
    public void Nobody_leads_in_the_pictures_of_somebody_with_a_similar_name()
    {
        const string Hero = "mod:hornfolk-captain";
        const string Units = """[{ "id": "mod:hornfolk-captain", "like": "base:captain", "glyph": "He" }]""";
        Assert.Equal((Hero, Captain), Shown("any", Hornfolk));
        Assert.Equal((null, null), Shown("own", Hornfolk));
        Assert.Equal((Hero, Captain), Shown("own", Human));

        (string? Hero, string? Captain) Shown(string use, FactionDef owner)
        {
            GameContent content = Load(Cultures, Horns(use), [Record(Captain), Record(Hero), Record(Hero, "\"lord\": true")], Units);
            Assert.Equal(Hero, content.ShownAs(Hero)?.Id);
            SpriteDef? captain = content.PicturesOf(content.Units[Captain], owner)?.Sprites;
            Assert.Equal(captain, content.PicturesOf(content.Units[Captain], owner, isLord: true)?.Sprites);
            return (content.PicturesOf(content.Units[Hero], owner)?.Sprites.Unit, captain?.Unit);
        }
    }

    /// <summary>A unit file cannot say of which race somebody is. Nobody should believe that it does.</summary>
    [Theory]
    [InlineData("\"race\": \"base:dwarf\"")]
    [InlineData("\"people\": \"Dwarves\"")]
    public void No_unit_file_says_whose_people_somebody_is(string field) =>
        Refuse(field.Split('"')[1], units: $$"""[{ "id": "mod:hero", "like": "base:captain", "glyph": "He", {{field}} }]""");

    /// <summary>Whoever is drawn has a drawn mount, too. With pictures the two part as those say, and stay as large as they were together.</summary>
    [Fact]
    public void Captains_on_mounts_do_the_same()
    {
        const string Rider = "mod:rider";
        const string Pony = "mod:pony";
        const string Parted = "\"riderless\": { \"mount\": \"mod:pony\", \"rider\": \"base:light-infantry\" }";
        GameContent content = Load(
            Cultures, Horns("own"), [Record(Rider, Parted), Record("base:dwarf-rider", Parted), Record(Light), Record(Pony, "\"figureOnly\": true")],
            """[{ "id": "mod:rider", "like": "base:captain", "glyph": "Ri", "look": { "weapon": "sword", "mount": "horse" } }]""");
        Assert.Equal((Rider, 10700, 10700, 10700), SizesFor("base:elf"));
        Assert.Equal(("base:dwarf-rider", 10000, 10000, 10000), SizesFor("base:dwarf"));
        Assert.Null(SizesFor("mod:hornfolk"));
        Assert.True(content.LookOf(content.Units[Rider], Hornfolk).LeavesMount);

        // Who shows them, and how high they, the mount alone and the body are.
        (string, int, int, int)? SizesFor(string race)
        {
            FactionDef owner = Human with { Races = [race, race, "base:human"] };
            if (content.PicturesOf(content.Units[Rider], owner) is not { } shown)
            {
                return null;
            }

            (UnitPictures mount, UnitPictures body) = content.RiderlessOf(shown, owner)!.Value;
            Assert.Equal((Pony, Light), (mount.Sprites.Unit, body.Sprites.Unit));
            return (shown.Sprites.Unit, shown.Height, mount.Height, body.Height);
        }
    }

    [Theory]
    [InlineData("""{ "cap": {} }""", "dress.cap needs a 'top' or a 'rim'")]
    [InlineData("""{ "helmet": { "top": "none", "rim": "none", "height": 3000 } }""", "dress.helmet needs a 'top' or a 'rim'")]
    [InlineData("""{ "cap": { "top": "round", "rim": "face" } }""", "dress.cap cannot have the rim 'face'")]
    [InlineData("""{ "cap": { "top": "point", "height": 12001 } }""", "dress.cap.height")]
    [InlineData("""{ "helmet": { "top": "point", "height": -1 } }""", "dress.helmet.height")]
    [InlineData("""{ "cap": { "top": "point", "color": "red" } }""", "dress.cap.color")]
    [InlineData("""{ "helmet": { "top": "comb", "rimColor": "12345" } }""", "dress.helmet.rimColor")]
    [InlineData("""{ "second": "8f9a5" }""", "dress.second")]
    [InlineData("""{ "metal": "" }""", "dress.metal")]
    [InlineData("""{ "cut": "toga" }""", "dress.cut")]
    [InlineData("""{ "shoes": "red" }""", "shoes")]
    public void Clothes_that_make_no_sense_say_why(string dress, string expected) =>
        Refuse(expected, $$"""[{ "id": "mod:delta", "name": "Delta", "races": ["base:human"], "dress": {{dress}} }]""");

    [Theory]
    [InlineData("\"mount\": \"hound\", \"joined\": true", "look.joined needs a look.mount that is a horse")]
    [InlineData("\"joined\": true", "look.joined needs a look.mount that is a horse")]
    [InlineData("\"mount\": \"horse\", \"legs\": \"hooves\"", "look.legs are those of a person on foot")]
    [InlineData("\"body\": \"hound\", \"legs\": \"smoke\"", "look.legs are those of a person on foot")]
    [InlineData("\"body\": \"cat\", \"tail\": true", "look.tail is that of a person on foot")]
    [InlineData("\"body\": \"serpent\", \"wings\": \"skin\"", "look.wings do not belong to a serpent")]
    [InlineData("\"body\": \"bird\", \"weapon\": \"sword\"", "look.body is a bird, which carries no weapon")]
    [InlineData("\"body\": \"dragon\", \"shield\": \"round\"", "look.body is a dragon, which carries no weapon")]
    [InlineData("\"body\": \"serpent\", \"mount\": \"horse\"", "look.body is a serpent, which carries no weapon")]
    [InlineData("\"mount\": \"dragon\"", "look.mount must be a horse, a hound or a cat")]
    [InlineData("\"wings\": \"paper\"", "look.wings")]
    [InlineData("\"dress\": { \"cut\": \"robe\" }", "dress")]
    public void Bodies_that_make_no_sense_say_why(string look, string expected) =>
        Refuse(expected, units: $$"""[{ "id": "mod:beast", "like": "base:wolf", "glyph": "Be", "look": null }, { "id": "mod:beast-two", "like": "base:wolf", "glyph": "Bf", "look": { "body": "person", {{look}} } }]""".Replace("\"body\": \"person\", \"body\"", "\"body\"", StringComparison.Ordinal));

    [Theory]
    [InlineData("""{}""", "mod:hornfolk: traits: 'features' says nothing")]
    [InlineData("""{ "skin": "brown" }""", "features.skin")]
    [InlineData("""{ "hair": "0" }""", "features.hair")]
    [InlineData("""{ "legs": "wheels" }""", "features.legs")]
    public void Features_that_make_no_sense_say_why(string features, string expected) => Refuse(expected, races: $$"""
        [{
          "id": "mod:hornfolk", "name": "Hornfolk", "branch": { "of": "base:elf", "cultures": ["base:norse"] },
          "traits": { "adjective": "Horn", "health": 10000, "blow": 10000, "interval": 10000, "shot": 10000, "range": 10000, "accuracy": 10000, "features": {{features}} }
        }]
        """);

    /// <summary>The culture of the pack, led by humans who have the others among them, and by the others.</summary>
    private static FactionDef Human => Of("base:order") with { Races = ["base:human", "mod:hornfolk", "base:dwarf"] };

    private static FactionDef Hornfolk => Human with { Races = ["mod:hornfolk", "mod:hornfolk", "base:human"] };

    /// <summary>The same cultures, if theirs shows any pictures or only its own ones.</summary>
    private static string Drawn(string use) => Cultures.Replace("\"dress\": { \"cap\"", $"\"pictures\": \"{use}\", \"dress\": {{ \"cap\"", StringComparison.Ordinal);

    /// <summary>A race that is larger than others, and shows any pictures or only its own ones.</summary>
    private static string Horns(string use) => $$"""
        [{
          "id": "mod:hornfolk", "name": "Hornfolk", "pictures": "{{use}}", "branch": { "of": "base:elf", "cultures": ["mod:delta"] },
          "traits": { "adjective": "Horn", "health": 10000, "blow": 10000, "interval": 10000, "shot": 10000, "range": 10000, "accuracy": 10000, "size": 13200, "features": { "horn": true } }
        }]
        """;

    private static FactionDef Of(string faith) => Base.Factions["base:order"] with { Culture = Delta, Faith = faith, Races = ["base:human", "base:elf", "base:dwarf"] };

    private static string Record(string unit, string? more = null)
    {
        string views = string.Join(", ", Enumerable.Repeat("""{ "file": "any.png", "width": 10, "height": 15, "columns": 4, "x": 5, "y": 14 }""", 8));
        string motions = string.Join(", ", ((string[])["idle", "walk", "attack", "die"]).Select(action => $$"""{ "action": "{{action}}", "frames": 5, "stride": {{(action == "walk" ? 900 : 0)}}, "views": [{{views}}] }"""));
        return $$"""{ "unit": "{{unit}}", {{(more is null ? string.Empty : $"{more}, ")}}"framesPerSecond": 24, "scale": 2, "motions": [{{motions}}] }""";
    }

    private void Refuse(string expected, string? cultures = null, string? races = null, string? units = null, IReadOnlyList<string>? sprites = null)
    {
        ContentException error = Assert.Throws<ContentException>(() => Load(cultures, races, sprites, units));
        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    private GameContent Load(string? cultures, string? races = null, IReadOnlyList<string>? sprites = null, string? units = null)
    {
        string folder = Directory.CreateDirectory(Path.Combine(_folder, Path.GetRandomFileName())).FullName;
        File.WriteAllText(Path.Combine(folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        File.WriteAllBytes(Path.Combine(folder, "any.png"), [0x89, .. "PNG\r\n"u8, 0x1A, (byte)'\n', 0, 0, 0, 13, .. "IHDR"u8, 0, 0, 0, 40, 0, 0, 0, 30]);
        Directory.CreateDirectory(Path.Combine(folder, "units"));
        foreach ((string file, string? text) in ((string, string?)[])[("cultures.json", cultures), ("races.json", races), ("units/beasts.json", units), ("sprites.json", sprites is null ? null : $"[{string.Join(", ", sprites)}]")])
        {
            if (text is not null)
            {
                File.WriteAllText(Path.Combine(folder, file), text);
            }
        }

        return ContentLoader.Load(Folders.BaseContent, folder);
    }
}
