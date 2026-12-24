using System.Collections.Frozen;
using System.Text.Json;
using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>Which pictures of a pack show whom, when it has several for the same unit.</summary>
public sealed class PictureTests : IDisposable
{
    private const string Light = "base:light-infantry";
    private const string Dwarf = "base:dwarf-light-infantry";
    private const string Captain = "base:captain";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    private static readonly FactionDef Norse =
        Content.Factions["base:order"] with { Culture = "base:norse", Races = ["base:human", "base:human", "base:human"], Grip = Grip.BothHands };

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void The_way_to_fight_matters_more_than_the_weapon_and_that_more_than_the_culture()
    {
        SpriteKey all = new(Light, "base:norse", Grip.BothHands, WeaponShape.Spear);
        SpriteKey[] best =
        [
            all, all with { Culture = null }, all with { Weapon = null }, all with { Culture = null, Weapon = null },
            all with { Grip = null }, all with { Culture = null, Grip = null }, all with { Grip = null, Weapon = null }, new SpriteKey(Light),
        ];
        SpriteKey[] others =
        [
            all with { Grip = Grip.Shield }, all with { Weapon = WeaponShape.Sword }, all with { Culture = "base:celtic" }, all with { Unit = Dwarf },
            new SpriteKey(Light, Grip: Grip.Shield), new SpriteKey(Light, Weapon: WeaponShape.Axe), new SpriteKey(Light, "base:celtic"),
        ];
        for (int missing = 0; missing <= best.Length; missing++)
        {
            GameContent content = With([.. best.Skip(missing), .. others]);
            Assert.Equal(missing < best.Length ? best[missing] : null, Shown(content, Light, Norse));
        }
    }

    [Fact]
    public void The_pictures_of_a_race_come_before_all_of_the_type()
    {
        SpriteKey axes = new(Light, "base:norse", Grip.BothHands, WeaponShape.Axe);
        FactionDef dwarves = Norse with { Races = ["base:dwarf", "base:dwarf", "base:dwarf"] };
        Assert.Equal(new SpriteKey(Dwarf), Shown(With(axes, new SpriteKey(Dwarf), new SpriteKey(Light)), Dwarf, dwarves));

        // Whoever borrows pictures borrows those with the weapon that they carry.
        GameContent content = With(axes, new SpriteKey(Light, "base:norse", Grip.BothHands, WeaponShape.Spear), new SpriteKey(Light));
        Assert.Equal(axes, Shown(content, Dwarf, dwarves));
        Assert.Equal((9750, 7800), content.PicturesOf(content.Units[Dwarf], dwarves) is { } borrowed ? (borrowed.Width, borrowed.Height) : default);
        Assert.Equal(new SpriteKey(Light), Shown(content, Dwarf, dwarves with { Grip = Grip.Shield }));
    }

    /// <summary>Dwarves shoot with crossbows and throw axes, and all others have bows and javelins.</summary>
    [Fact]
    public void Pictures_can_be_for_what_somebody_shoots_or_throws()
    {
        SpriteKey crossbows = new("base:archer", "base:norse", Weapon: WeaponShape.Crossbow);
        SpriteKey daggers = new("base:archer", "base:norse", Weapon: WeaponShape.Dagger);
        SpriteKey axes = new("base:skirmisher", Weapon: WeaponShape.ThrowingAxe);
        GameContent content = With(crossbows, daggers, new SpriteKey("base:archer"), axes, new SpriteKey("base:skirmisher", "base:norse"));
        FactionDef dwarves = Norse with { Races = ["base:dwarf", "base:dwarf", "base:dwarf"] };
        Assert.Equal((crossbows, daggers), (Shown(content, "base:dwarf-archer", dwarves), Shown(content, "base:archer", Norse)));
        Assert.Equal((axes, new SpriteKey("base:skirmisher", "base:norse")), (Shown(content, "base:dwarf-skirmisher", dwarves), Shown(content, "base:skirmisher", Norse)));
    }

    /// <summary>What a squad has found counts, and not what its faction and its type carry otherwise. Whoever has no choice always looks the same.</summary>
    [Fact]
    public void Pictures_follow_what_a_squad_has_found()
    {
        SpriteKey usual = new(Light, Grip: Grip.BothHands, Weapon: WeaponShape.Spear);
        SpriteKey found = new(Light, Grip: Grip.Shield, Weapon: WeaponShape.Axe);
        GameContent content = With(usual, found, new SpriteKey("base:archer"));
        Assert.Equal(usual, Shown(content, Light, Norse));
        Assert.Equal(found, Shown(content, Light, Norse, new Kit(1, WeaponShape.Axe, Grip.Shield)));
        Assert.Equal(new SpriteKey("base:archer"), Shown(content, "base:archer", Norse, new Kit(3)));
    }

    [Fact]
    public void Captains_follow_the_choice_of_their_faction_and_people_of_nobody_have_shields()
    {
        SpriteKey shields = new(Light, Grip: Grip.Shield);
        SpriteKey free = new(Light, Grip: Grip.BothHands);
        SpriteKey behind = new(Captain, Grip: Grip.Shield);
        SpriteKey great = new(Captain, Grip: Grip.BothHands);
        GameContent content = With(shields, free, behind, great, new SpriteKey(Captain));
        Assert.Equal((free, great), (Shown(content, Light, Norse), Shown(content, Captain, Norse)));
        Assert.Equal((shields, behind), (Shown(content, Light, Norse with { Grip = Grip.Shield }), Shown(content, Captain, Norse with { Grip = Grip.Shield })));
        Assert.Equal((shields, new SpriteKey(Captain)), (Shown(content, Light, null), Shown(content, Captain, null)));
        Assert.Null(Shown(content, "base:archer", Norse));
    }

    [Fact]
    public void A_pack_names_pictures_for_a_way_to_fight_and_a_weapon()
    {
        Write(Record(Light), Record(Light, "\"grip\": \"bothHands\""), Record(Light, "\"weapon\": \"mace\", \"culture\": \"base:norse\""), Record("base:archer", "\"weapon\": \"dagger\""));
        GameContent content = ContentLoader.Load(Folders.BaseContent, _folder);
        Assert.Equal(
            [new SpriteKey("base:archer", Weapon: WeaponShape.Dagger), new SpriteKey(Light), new SpriteKey(Light, "base:norse", Weapon: WeaponShape.Mace), new SpriteKey(Light, Grip: Grip.BothHands)],
            content.Sprites.Keys.OrderBy(key => key.ToString(), StringComparer.Ordinal).OrderBy(key => key.Unit, StringComparer.Ordinal).ThenBy(key => key.Grip).ThenBy(key => key.Culture, StringComparer.Ordinal));
        Assert.Equal(new SpriteKey(Light, Grip: Grip.BothHands), Shown(content, Light, Norse));
        Assert.Equal(new SpriteKey(Light), Shown(content, Light, Norse with { Grip = Grip.Shield }));
    }

    [Fact]
    public void Records_that_can_never_be_right_say_what_is_wrong()
    {
        Write(
            Record(Light, "\"grip\": \"shield\", \"weapon\": \"axe\""), Record(Light, "\"weapon\": \"axe\", \"grip\": \"shield\""), Record("base:archer", "\"grip\": \"shield\""),
            Record("base:wolf", "\"grip\": \"bothHands\""), Record(Light, "\"weapon\": \"bow\""), Record("mod:nobody", "\"grip\": \"shield\""), Record("mod:nobody"));
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Equal(
            [
                "sprites.json: base:archer with shield: nobody chooses between a shield and both hands for them, so there cannot be a 'grip'.",
                "sprites.json: base:light-infantry with bow: they neither shoot nor throw anything.",
                "sprites.json: base:light-infantry with shield and axe appears twice in this pack.",
                "sprites.json: base:wolf with bothHands: nobody chooses between a shield and both hands for them, so there cannot be a 'grip'.",
                "sprites.json: unknown unit 'mod:nobody'.",
            ],
            error.Problems.Order(StringComparer.Ordinal));
    }

    /// <summary>What flies is a motion of its own, and a view of whoever throws says where it leaves.</summary>
    [Fact]
    public void A_pack_has_pictures_of_what_somebody_throws()
    {
        Write(Record("base:skirmisher", motions: [Motion("shoot", "\"contact\": 3", "\"from\": [[4, -12]]"), Motion("shot")]));
        SpriteDef sprites = ContentLoader.Load(Folders.BaseContent, _folder).Sprites[new SpriteKey("base:skirmisher")];
        Assert.All(Views(sprites, SpriteAction.Shoot), view => Assert.Equal([4, -12], Assert.Single(view.From!)));
        Assert.All(sprites.Motions.Where(motion => motion.Action != SpriteAction.Shoot).SelectMany(motion => motion.Views), view => Assert.Null(view.From));
        Assert.Equal(8, Views(sprites, SpriteAction.Shot).Count);

        // Whoever presses the sheets writes the list anew.
        List<SpriteDef>? again = JsonSerializer.Deserialize<List<SpriteDef>>(JsonSerializer.Serialize<SpriteDef[]>([sprites], ContentJson.Options), ContentJson.Options);
        Assert.All(Views(Assert.Single(again!), SpriteAction.Shoot), view => Assert.Equal([4, -12], Assert.Single(view.From!)));

        static IReadOnlyList<SpriteSheet> Views(SpriteDef sprites, SpriteAction action) => sprites.Motions.Single(motion => motion.Action == action).Views;
    }

    [Fact]
    public void Mistakes_in_what_somebody_throws_are_named()
    {
        Write(
            Record("base:archer", motions: [Motion("shoot", view: "\"from\": [[1, 2], [3, 4]]"), Motion("shot", "\"contact\": 2")]),
            Record("base:skirmisher", motions: [Motion("shoot", view: "\"from\": [[9000, -9000]]"), Motion("shot", views: 7)]),
            Record("base:dwarf-archer", motions: [Motion("shoot", view: "\"from\": [[1]]"), Motion("cast", view: "\"from\": [[1, 2]]")]),
            Record(Light, motions: [Motion("shoot"), Motion("shot", "\"stride\": 5")]));
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Equal(
            [
                "sprites.json: base:archer: shoot: 'any.png' has 'from' with 2 points. A shot leaves from one.",
                "sprites.json: base:archer: shot: what flies has no 'contact'. The motion of whoever throws is 'shoot'.",
                "sprites.json: base:dwarf-archer: cast: 'from' belongs to 'shoot'.",
                "sprites.json: base:dwarf-archer: shoot: 'any.png': a point of 'from' has two numbers, not 1.",
                "sprites.json: base:light-infantry: shot: stride is 5, outside 0 to 0.",
                "sprites.json: base:light-infantry: they neither shoot nor throw anything, so there cannot be a 'shot'.",
                "sprites.json: base:skirmisher: shoot: 'any.png': from.x is 9000, outside -8192 to 8192.",
                "sprites.json: base:skirmisher: shoot: 'any.png': from.y is -9000, outside -8192 to 8192.",
                "sprites.json: base:skirmisher: shot needs 8 views, not 7.",
            ],
            error.Problems.Distinct().Order(StringComparer.Ordinal));
    }

    private static GameContent With(params SpriteKey[] keys) => Content with
    {
        Sprites = keys.ToFrozenDictionary(key => key, key => new SpriteDef(key.Unit, FramesPerSecond: 10, Scale: 1, [], Dyed: true, key.Culture, key.Grip, key.Weapon)),
    };

    /// <summary>Which record shows somebody, or null if the game draws them.</summary>
    private static SpriteKey? Shown(GameContent content, string unit, FactionDef? owner, Kit? kit = null) =>
        content.PicturesOf(content.Units[unit], owner, kit) is { Sprites: var made } ? new SpriteKey(made.Unit, made.Culture, made.Grip, made.Weapon) : null;

    /// <param name="motions">What it has beside the four that no pictures go without.</param>
    private static string Record(string unit, string? more = null, string[]? motions = null)
    {
        string all = string.Join(", ", ((string[])["idle", "walk", "attack", "die"]).Select(action => Motion(action, action == "walk" ? "\"stride\": 900" : null)).Concat(motions ?? []));
        return $$"""{ "unit": "{{unit}}", {{(more is null ? string.Empty : $"{more}, ")}}"framesPerSecond": 24, "scale": 2, "motions": [{{all}}] }""";
    }

    private static string Motion(string action, string? more = null, string? view = null, int views = 8)
    {
        string sheet = $$"""{ "file": "any.png", "width": 10, "height": 15, "columns": 4, "x": 5, "y": 14{{(view is null ? string.Empty : $", {view}")}} }""";
        return $$"""{ "action": "{{action}}", "frames": 5, {{(more is null ? string.Empty : $"{more}, ")}}"views": [{{string.Join(", ", Enumerable.Repeat(sheet, views))}}] }""";
    }

    private void Write(params string[] records)
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        File.WriteAllBytes(Path.Combine(_folder, "any.png"), [0x89, .. "PNG\r\n"u8, 0x1A, (byte)'\n', 0, 0, 0, 13, .. "IHDR"u8, 0, 0, 0, 40, 0, 0, 0, 30]);
        File.WriteAllText(Path.Combine(_folder, "sprites.json"), $"[{string.Join(", ", records)}]");
    }
}
