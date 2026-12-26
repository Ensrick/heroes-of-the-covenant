using System.Text.Json.Nodes;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content.Tests;

/// <summary>What a pack says about mounts that outlive their riders. When they do is told by the tests of battles.</summary>
public sealed class MountPackTests : IDisposable
{
    private const string LightCavalry = "base:light-cavalry";
    private const string Infantry = "base:light-infantry";
    private const string Pony = "marsh:pony";
    private const string Norse = "base:norse";

    /// <summary>What a record of riders says about the two whom it names.</summary>
    private const string Parted = "\"riderless\": { \"mount\": \"marsh:pony\", \"rider\": \"base:light-infantry\" }";
    private const string OnlyAFigure = "\"figureOnly\": true";
    private const string OfTheNorth = "\"culture\": \"base:norse\"";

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

    [Fact]
    public void A_pack_names_the_figure_of_a_mount_without_its_rider()
    {
        WritePictures(Record(Pony, OnlyAFigure, "walk"), Record(LightCavalry, Parted), Record(Infantry), Record("base:heavy-cavalry"));
        GameContent content = Load();
        (UnitPictures Mount, UnitPictures Body)? parted = PartedOf(content, LightCavalry, owner: null);
        Assert.Equal((new SpriteKey(Pony), new SpriteKey(Infantry)), (KeyOf(parted?.Mount), KeyOf(parted?.Body)));

        // A race borrows this together with the pictures of the type, and whoever has no such word falls together with the mount.
        Assert.Equal(new SpriteKey(Pony), KeyOf(PartedOf(content, "base:elf-light-cavalry", owner: null)?.Mount));
        Assert.Null(PartedOf(content, "base:heavy-cavalry", owner: null));
    }

    /// <summary>It needs no other motion, and somebody who is a unit still needs all four. Nobody takes it for a unit.</summary>
    [Fact]
    public void A_mount_needs_only_a_walk()
    {
        WritePictures(Record(Pony, OnlyAFigure, "walk"), Record(LightCavalry, Parted), Record(Infantry));
        GameContent content = Load();
        Assert.Equal(SpriteAction.Walk, Assert.Single(content.Sprites[new SpriteKey(Pony)].Motions).Action);
        Assert.DoesNotContain(Pony, content.Units.Keys);

        WritePictures(Record(Pony, OnlyAFigure, "idle"), Record(LightCavalry, Parted), Record(Infantry, more: null, "walk"));
        Assert.Equal(
            [
                "sprites.json: base:light-infantry needs 'attack'.", "sprites.json: base:light-infantry needs 'die'.", "sprites.json: base:light-infantry needs 'idle'.",
                "sprites.json: marsh:pony needs 'walk'.",
            ],
            Problems());
    }

    [Fact]
    public void The_culture_of_the_owner_chooses_the_mount()
    {
        WritePictures(
            Record(Pony, OnlyAFigure, "walk"), Record(Pony, $"{OnlyAFigure}, {OfTheNorth}", "walk"), Record(LightCavalry, Parted), Record(Infantry),
            Record(Infantry, "\"culture\": \"base:celtic\""), Record(Infantry, "\"grip\": \"shield\""));
        GameContent content = Load();
        Assert.Equal((new SpriteKey(Pony, Norse), new SpriteKey(Infantry)), KeysFor(Norse));
        Assert.Equal((new SpriteKey(Pony), new SpriteKey(Infantry, "base:celtic")), KeysFor("base:celtic"));
        Assert.Equal((new SpriteKey(Pony), new SpriteKey(Infantry)), KeysFor(culture: null));

        (SpriteKey? Mount, SpriteKey? Body) KeysFor(string? culture)
        {
            FactionDef? owner = culture is null ? null : content.Factions["base:order"] with { Culture = culture };
            return PartedOf(content, LightCavalry, owner) is { } parted ? (KeyOf(parted.Mount), KeyOf(parted.Body)) : default;
        }
    }

    /// <summary>The mount of somebody small does not grow when they fall from it.</summary>
    [Fact]
    public void A_mount_is_as_large_as_it_was_under_its_rider()
    {
        WritePictures(Record(Pony, OnlyAFigure, "walk"), Record(LightCavalry, Parted), Record(Infantry));
        GameContent content = Load();
        UnitPictures small = content.PicturesOf(content.Units["base:dwarf-light-cavalry"], owner: null)!.Value;
        Assert.NotEqual((FixedMath.Whole, FixedMath.Whole), (small.Width, small.Height));
        (UnitPictures mount, UnitPictures body) = content.RiderlessOf(small, owner: null)!.Value;
        Assert.Equal((small.Width, small.Height, small.Width, small.Height), (mount.Width, mount.Height, body.Width, body.Height));
    }

    /// <summary>
    /// Each record says for itself whether the two part, or a horse in barding would go on without it. And whoever falls from it still has
    /// their better armour on, if a pack shows it.
    /// </summary>
    [Fact]
    public void Whoever_rides_in_better_armour_falls_in_it()
    {
        WritePictures(
            Record(Pony, OnlyAFigure, "walk"), Record(LightCavalry, Parted), Record(LightCavalry, "\"armour\": 2"), Record(LightCavalry, $"\"armour\": 3, {Parted}"),
            Record(Infantry), Record(Infantry, "\"armour\": 1"), Record(Infantry, $"\"armour\": 1, {OfTheNorth}"));
        GameContent content = Load();
        FactionDef north = content.Factions["base:order"] with { Culture = Norse };
        Assert.Equal((new SpriteKey(Infantry), new SpriteKey(Infantry)), (Fallen(armour: 0, owner: null), Fallen(armour: 1, owner: null)));
        Assert.Null(Fallen(armour: 2, owner: null));
        Assert.Equal(new SpriteKey(Infantry, Armour: 1), Fallen(armour: 3, owner: null));
        Assert.Equal(new SpriteKey(Infantry, Norse, Armour: 1), Fallen(armour: 3, north));

        SpriteKey? Fallen(int armour, FactionDef? owner) =>
            content.RiderlessOf(content.PicturesOf(content.Units[LightCavalry], owner, new Kit(0, Armour: armour))!.Value, owner) is { } parted
                ? SpriteKey.Of(parted.Body.Sprites)
                : null;
    }

    /// <summary>A lord who rides is still one when they fall, if a pack shows it, and nobody else falls like a lord.</summary>
    [Fact]
    public void A_lord_who_rides_falls_as_one()
    {
        const string Marshal = "marsh:marshal";
        Directory.CreateDirectory(Path.Combine(_folder, "units"));
        Write(Path.Combine("units", "marshal.json"), $$"""[{ "id": "{{Marshal}}", "glyph": "Ma", "like": "base:captain", "look": { "mount": "horse", "mountFalls": false } }]""");
        WritePictures(
            Record(Pony, OnlyAFigure, "walk"), Record(Marshal, Parted.Replace(Infantry, "base:captain", StringComparison.Ordinal)),
            Record(Marshal, $"\"lord\": true, {Parted.Replace(Infantry, "base:captain", StringComparison.Ordinal)}"),
            Record("base:captain"), Record("base:captain", "\"lord\": true"), Record("base:captain", $"\"lord\": true, {OfTheNorth}"));
        GameContent content = Load();
        FactionDef north = content.Factions["base:order"] with { Culture = Norse, Races = ["base:human", "base:human", "base:human"] };
        Assert.Equal((new SpriteKey("base:captain", Lord: true), new SpriteKey("base:captain")), (Fallen(north with { Culture = "base:celtic" }, isLord: true), Fallen(north, isLord: false)));
        Assert.Equal(new SpriteKey("base:captain", Norse, Lord: true), Fallen(north, isLord: true));

        SpriteKey? Fallen(FactionDef owner, bool isLord) =>
            content.RiderlessOf(content.PicturesOf(content.Units[Marshal], owner, isLord: isLord)!.Value, owner) is { } parted ? SpriteKey.Of(parted.Body.Sprites) : null;
    }

    [Fact]
    public void Every_mistake_about_riderless_mounts_is_named()
    {
        WriteLook("mountFalls", true, id: "marsh:lancer");
        WritePictures(
            Record(Pony, OnlyAFigure, "walk"), Record(Pony, $"{OnlyAFigure}, \"grip\": \"shield\"", "walk"), Record("marsh:goat", OnlyAFigure, "walk"),
            Record(Pony, $"{OnlyAFigure}, \"armour\": 1", "walk"), Record(Pony, $"{OnlyAFigure}, \"lord\": true", "walk"), Record(Infantry, "\"armour\": 1"),
            Record("base:wolf", OnlyAFigure, "walk"), Record("marsh:nobody"), Record(Infantry, Parted), Record("marsh:lancer", Parted),
            Record(LightCavalry, "\"riderless\": { \"mount\": \"base:wolf\", \"rider\": \"marsh:pony\" }"),
            Record("base:heavy-cavalry", "\"riderless\": { \"mount\": \"base:light-cavalry\", \"rider\": \"base:light-cavalry\" }"),
            Record("base:heavy-cavalry", $"{OfTheNorth}, \"riderless\": {{ \"mount\": \"marsh:mule\", \"rider\": \"base:archer\" }}"),
            Record("base:mounted-archer", "\"riderless\": { \"mount\": \"marsh:mule\", \"rider\": \"base:light-infantry\" }"));
        Assert.Equal(
            [
                "sprites.json: base:heavy-cavalry of base:norse: riderless.mount is 'marsh:mule', and there is no record for it without 'grip', 'weapon', 'armour' and 'lord', neither for 'base:norse' nor for every culture.",
                "sprites.json: base:heavy-cavalry of base:norse: riderless.rider is 'base:archer', and there is no record for it without 'grip', 'weapon', 'armour' and 'lord', neither for 'base:norse' nor for every culture.",
                "sprites.json: base:heavy-cavalry: riderless.mount is 'base:light-cavalry', who has a rider too.",
                "sprites.json: base:heavy-cavalry: riderless.rider is 'base:light-cavalry', who falls with a mount too. It has to be somebody on foot.",
                "sprites.json: base:light-cavalry: riderless.rider is 'marsh:pony', a mount that only walks, so nothing shows how it falls.",
                "sprites.json: base:light-infantry: riderless is for riders whose mount can go on alone, and 'base:light-infantry' has none.",
                "sprites.json: base:mounted-archer: riderless.mount is 'marsh:mule', and there is no record for it without 'grip', 'weapon', 'armour' and 'lord' for every culture.",
                "sprites.json: base:wolf: figureOnly is for somebody who is no unit, and 'base:wolf' is one.",
                "sprites.json: marsh:goat: figureOnly is for a mount, and nobody names this one in 'riderless'.",
                "sprites.json: marsh:lancer: riderless is for riders whose mount can go on alone, and 'marsh:lancer' has none.",
                "sprites.json: marsh:pony as lord: a mount without a rider has no 'grip', no 'weapon', no 'armour' and no 'lord'.",
                "sprites.json: marsh:pony with armour 1: a mount without a rider has no 'grip', no 'weapon', no 'armour' and no 'lord'.",
                "sprites.json: marsh:pony with shield: a mount without a rider has no 'grip', no 'weapon', no 'armour' and no 'lord'.",
                "sprites.json: unknown unit 'marsh:nobody'.",
            ],
            Problems());
    }

    private static (UnitPictures Mount, UnitPictures Body)? PartedOf(GameContent content, string unit, FactionDef? owner) =>
        content.PicturesOf(content.Units[unit], owner) is { } rider ? content.RiderlessOf(rider, owner) : null;

    private static SpriteKey? KeyOf(UnitPictures? pictures) =>
        pictures is { Sprites: var made } ? SpriteKey.Of(made) : null;

    private IEnumerable<string> Problems() => Assert.Throws<ContentException>(Load).Problems.Order(StringComparer.Ordinal);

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

    private void WritePictures(params string[] records)
    {
        File.WriteAllBytes(Path.Combine(_folder, "any.png"), [0x89, .. "PNG\r\n"u8, 0x1A, (byte)'\n', 0, 0, 0, 13, .. "IHDR"u8, 0, 0, 0, 40, 0, 0, 0, 30]);
        Write("sprites.json", $"[{string.Join(", ", records)}]");
    }

    /// <param name="more">What the record says beside its motions.</param>
    /// <param name="actions">Its motions, or nothing for those that every unit needs.</param>
    private static string Record(string unit, string? more = null, params string[] actions)
    {
        string views = string.Join(", ", Enumerable.Repeat("""{ "file": "any.png", "width": 10, "height": 15, "columns": 4, "x": 5, "y": 14 }""", 8));
        string motions = string.Join(", ", (actions.Length > 0 ? actions : ["idle", "walk", "attack", "die"])
            .Select(action => $$"""{ "action": "{{action}}", "frames": 5, "stride": {{(action == "walk" ? 900 : 0)}}, "views": [{{views}}] }"""));
        return $$"""{ "unit": "{{unit}}", {{(more is null ? string.Empty : $"{more}, ")}}"framesPerSecond": 24, "scale": 2, "motions": [{{motions}}] }""";
    }

    private void Write(string file, string text) => File.WriteAllText(Path.Combine(_folder, file), text);
}
