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
    private const string Toad = "marsh:steam-toad";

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

    /// <summary>
    /// A pack has the records on the left. "2" is for armour from step 2 on, and "all" is for everybody. Whose armour is better looks
    /// like it, whatever they hold, but nobody who fights with both hands may show a shield if there is a record without one.
    /// </summary>
    [Theory]
    [InlineData("all, 2", Grip.Shield, 0, "all")]
    [InlineData("all, 2", Grip.Shield, 1, "all")]
    [InlineData("all, 2", Grip.Shield, 2, "2")]
    [InlineData("all, 2", Grip.BothHands, 3, "2")]
    [InlineData("all, 1, 3", Grip.Shield, 2, "1")]
    [InlineData("2", Grip.Shield, 1, null)]
    [InlineData("shield, 2", Grip.Shield, 2, "2")]
    [InlineData("shield, 2, shield 1", Grip.Shield, 2, "2")]
    [InlineData("shield, 2, shield 2", Grip.Shield, 2, "shield 2")]
    [InlineData("all, bothHands 2", Grip.Shield, 2, "all")]
    [InlineData("shield, 2", Grip.BothHands, 2, "2")]
    [InlineData("all, shield 2", Grip.BothHands, 2, "all")]
    [InlineData("bothHands, 2", Grip.BothHands, 2, "bothHands")]
    [InlineData("bothHands, 2, bothHands 1", Grip.BothHands, 2, "bothHands 1")]
    [InlineData("spear, norse, 1", Grip.Shield, 1, "1")]
    [InlineData("spear 1, norse 1, 1", Grip.Shield, 1, "spear 1")]
    [InlineData("shield 1, spear norse 1", Grip.Shield, 1, "shield 1")]
    [InlineData("norse 1, 1, axe 1", Grip.Shield, 1, "norse 1")]
    public void Better_armour_shows_whatever_somebody_holds(string pack, Grip grip, int armour, string? shown)
    {
        GameContent content = With([.. pack.Split(", ").Select(record => KeyFrom(Light, record))]);
        Assert.Equal(shown is null ? null : KeyFrom(Light, shown), Shown(content, Light, Norse with { Grip = grip }, new Kit(0, Armour: armour)));
    }

    /// <summary>The two promises of the table above, for every pack that has any of these eight records.</summary>
    [Fact]
    public void Nobody_shows_a_shield_or_older_armour_if_there_is_something_better()
    {
        SpriteKey[] all = [.. ((int?[])[null, 1, 3]).SelectMany(armour => ((Grip?[])[null, Grip.Shield, Grip.BothHands]).Select(grip => new SpriteKey(Light, Grip: grip, Armour: armour))).Skip(1)];
        for (int pack = 0; pack < 1 << all.Length; pack++)
        {
            SpriteKey[] records = [.. all.Where((_, number) => (pack >> number & 1) > 0)];
            GameContent content = With(records);
            foreach (Grip grip in Enum.GetValues<Grip>())
            {
                for (int armour = 0; armour <= 3; armour++)
                {
                    SpriteKey[] fitting = [.. records.Where(key => (key.Grip ?? grip) == grip && (key.Armour ?? 0) <= armour)];
                    SpriteKey[] free = [.. fitting.Where(key => key.Grip == Grip.BothHands)];
                    SpriteKey[] wanted = free.Length > 0 ? free : fitting;
                    SpriteKey? shown = Shown(content, Light, Norse with { Grip = grip }, new Kit(0, Armour: armour));
                    if (wanted.Length == 0)
                    {
                        Assert.Null(shown);
                        continue;
                    }

                    Assert.Contains(shown!.Value, wanted);
                    Assert.Equal(wanted.Max(key => key.Armour ?? 0), shown.Value.Armour ?? 0);
                }
            }
        }
    }

    /// <summary>Only the armour counts, whoever lends the pictures. Whoever takes no better things looks as always.</summary>
    [Fact]
    public void Whoever_borrows_pictures_borrows_those_for_better_armour()
    {
        SpriteKey[] keys = [new(Light), new(Light, Armour: 2), new(Captain), new(Captain, Armour: 1), new("base:archer"), new("base:archer", Armour: 1)];
        GameContent content = With(keys);
        FactionDef dwarves = Norse with { Races = ["base:dwarf", "base:dwarf", "base:dwarf"] };
        Assert.Equal((keys[0], keys[1]), (Shown(content, Dwarf, dwarves, new Kit(3, Armour: 1)), Shown(content, Dwarf, dwarves, new Kit(0, Armour: 2))));
        Assert.Equal(content.PicturesOf(content.Units[Dwarf], dwarves)!.Value with { Sprites = content.Sprites[keys[1]] }, content.PicturesOf(content.Units[Dwarf], dwarves, new Kit(2)));
        Assert.Equal((keys[4], keys[5]), (Shown(content, "base:dwarf-archer", dwarves, new Kit(1, Armour: 0)), Shown(content, "base:dwarf-archer", dwarves, new Kit(0, Armour: 1))));
        Assert.Equal(keys[2], Shown(content, Captain, dwarves, new Kit(3)));

        // A pack can let captains take better things.
        UnitDef armed = Content.Units[Captain] with { Arms = new ArmsDef() };
        content = content with { Units = Content.Units.Values.Select(unit => unit.Id == Captain ? armed : unit).ToFrozenDictionary(unit => unit.Id) };
        Assert.Equal((keys[2], keys[3]), (Shown(content, Captain, dwarves), Shown(content, Captain, dwarves, new Kit(0, Armour: 3))));

        // Pictures of their own race still come first, or somebody would turn into a human with every step.
        Assert.Equal(new SpriteKey(Dwarf), Shown(With([.. keys, new SpriteKey(Dwarf)]), Dwarf, dwarves, new Kit(3)));
    }

    /// <summary>
    /// A pack has the records on the left, and "lord" is for lords alone. Whoever leads a realm shows that before anything else, and nobody
    /// else ever looks like a lord. What fits best among several records for lords is the same as among all others.
    /// </summary>
    [Theory]
    [InlineData("all, lord", Grip.Shield, 0, "lord", "all")]
    [InlineData("lord", Grip.Shield, 3, "lord", null)]
    [InlineData("all, lord, lord norse", Grip.Shield, 0, "lord norse", "all")]
    [InlineData("norse, lord", Grip.Shield, 0, "lord", "norse")]
    [InlineData("all, shield sword norse 3, lord", Grip.Shield, 3, "lord", "shield sword norse 3")]
    [InlineData("bothHands sword 3, lord", Grip.BothHands, 3, "lord", "bothHands sword 3")]
    [InlineData("all, 2, lord, lord 2", Grip.Shield, 2, "lord 2", "2")]
    [InlineData("all, 2, lord, lord 2", Grip.Shield, 1, "lord", "all")]
    [InlineData("all, lord norse, lord 2", Grip.Shield, 2, "lord 2", "all")]
    [InlineData("all, lord bothHands, lord 2", Grip.BothHands, 2, "lord bothHands", "all")]
    [InlineData("all, 1, lord 2", Grip.Shield, 1, "1", "1")]
    [InlineData("all, lord shield", Grip.BothHands, 0, "all", "all")]
    [InlineData("all, lord axe", Grip.Shield, 0, "all", "all")]
    public void Only_a_lord_shows_what_was_made_for_lords(string pack, Grip grip, int armour, string? lord, string? other)
    {
        UnitDef armed = Content.Units[Captain] with { Arms = new ArmsDef(Hands: true) };
        GameContent content = With([.. pack.Split(", ").Select(record => KeyFrom(Captain, record))]) with
        {
            Units = Content.Units.Values.Select(unit => unit.Id == Captain ? armed : unit).ToFrozenDictionary(unit => unit.Id),
        };
        FactionDef owner = Norse with { Grip = grip };
        Kit kit = new(0, Armour: armour);
        Assert.Equal((KeyOf(lord), KeyOf(other)), (Shown(content, Captain, owner, kit, isLord: true), Shown(content, Captain, owner, kit)));

        static SpriteKey? KeyOf(string? words) => words is null ? null : KeyFrom(Captain, words);
    }

    /// <summary>Without a record for lords it makes no difference who leads.</summary>
    [Fact]
    public void Packs_without_pictures_for_lords_show_them_like_everybody_else()
    {
        SpriteKey[] keys = [.. ((string[])["all", "norse", "shield", "bothHands norse", "sword", "2"]).Select(record => KeyFrom(Captain, record))];
        for (int pack = 0; pack < 1 << keys.Length; pack++)
        {
            GameContent content = With([.. keys.Where((_, number) => (pack >> number & 1) > 0)]);
            foreach (FactionDef? owner in (FactionDef?[])[Norse, Norse with { Grip = Grip.Shield }, Norse with { Culture = "base:celtic" }, null])
            {
                Assert.Equal(content.PicturesOf(content.Units[Captain], owner), content.PicturesOf(content.Units[Captain], owner, isLord: true));
            }
        }
    }

    /// <summary>
    /// The lord of a people is one of them before anything else. So pictures of their own champions come before those of a lord of the
    /// type, which are as large as they are when they borrow them.
    /// </summary>
    [Fact]
    public void A_lord_looks_like_the_people_whom_they_lead()
    {
        const string OfDwarves = "base:dwarf-captain";
        FactionDef dwarves = Norse with { Races = ["base:dwarf", "base:dwarf", "base:dwarf"] };
        SpriteKey lord = new(Captain, Lord: true);
        UnitPictures borrowed = With(new(Captain), lord).PicturesOf(Content.Units[Captain], dwarves, isLord: true)!.Value;
        Assert.Equal((lord, 7800), (SpriteKey.Of(borrowed.Sprites), borrowed.Height));
        Assert.Equal(new SpriteKey(OfDwarves), Shown(With(new(Captain), lord, new(OfDwarves)), Captain, dwarves, isLord: true));
        Assert.Equal(new SpriteKey(OfDwarves, Lord: true), Shown(With(new(Captain), lord, new(OfDwarves), new(OfDwarves, Lord: true)), Captain, dwarves, isLord: true));

        // Whoever would rather be drawn than borrow is drawn as a lord as well, unless the pictures are of their culture.
        GameContent own = With(new(Captain), lord) with { Cultures = Changed(Content.Cultures, culture => culture with { Pictures = PictureUse.Own }) };
        Assert.Null(Shown(own, Captain, Norse, isLord: true));
        own = own with { Sprites = With(new(Captain), lord, lord with { Culture = Norse.Culture }).Sprites };
        Assert.Equal((lord with { Culture = Norse.Culture }, null), (Shown(own, Captain, Norse, isLord: true), Shown(own, Captain, Norse)));
        own = With(new(Captain), lord) with { Races = Changed(Content.Races, race => race with { Pictures = PictureUse.Own }) };
        Assert.Null(Shown(own, Captain, dwarves, isLord: true));

        static FrozenDictionary<string, T> Changed<T>(FrozenDictionary<string, T> all, Func<T, T> change) => all.ToFrozenDictionary(entry => entry.Key, entry => change(entry.Value));
    }

    /// <summary>What a record for lords lacks of a shot comes from the usual one.</summary>
    [Fact]
    public void A_lord_shoots_like_every_other_champion_of_their_kind()
    {
        const string Rogue = "base:rogue";
        GameContent content = WithShots(Rogue, "all shot from, lord");
        UnitPictures lord = content.PicturesOf(content.Units[Rogue], Norse, isLord: true)!.Value;
        SpriteKey usual = new(Rogue);
        Assert.Equal((usual with { Lord = true }, usual, usual), (Key(lord.Sprites), Key(lord.Shot), Key(lord.Hand)));
        content = WithShots(Rogue, "all shot from, lord shot from");
        lord = content.PicturesOf(content.Units[Rogue], Norse, isLord: true)!.Value;
        Assert.Equal((lord.Sprites, lord.Sprites), (lord.Shot, lord.Hand));
        UnitPictures other = content.PicturesOf(content.Units[Rogue], Norse)!.Value;
        Assert.Equal((usual, usual, usual), (Key(other.Sprites), Key(other.Shot), Key(other.Hand)));
    }

    [Fact]
    public void A_pack_names_pictures_for_lords()
    {
        const string OfDwarves = "base:dwarf-captain";
        Write(Record(Captain), Record(Captain, "\"lord\": true"), Record(Captain, "\"culture\": \"base:norse\", \"lord\": true"), Record(OfDwarves, "\"lord\": true"), Record("base:mage", "\"lord\": false"));
        GameContent content = ContentLoader.Load(Folders.BaseContent, _folder);
        Assert.Equal(
            new HashSet<SpriteKey> { new(Captain), new(Captain, Lord: true), new(Captain, "base:norse", Lord: true), new(OfDwarves, Lord: true), new("base:mage") },
            content.Sprites.Keys.ToHashSet());
        Assert.All(content.Sprites, made => Assert.Equal(made.Key, SpriteKey.Of(made.Value)));
        Assert.Equal((new SpriteKey(Captain, "base:norse", Lord: true), new SpriteKey(Captain)), (Shown(content, Captain, Norse, isLord: true), Shown(content, Captain, Norse)));

        // Whoever presses the sheets writes the list anew.
        Assert.Contains("\"lord\": true", JsonSerializer.Serialize(content.Sprites[new SpriteKey(Captain, Lord: true)], ContentJson.Options), StringComparison.Ordinal);
        Assert.DoesNotContain("lord", JsonSerializer.Serialize(content.Sprites[new SpriteKey(Captain)], ContentJson.Options), StringComparison.Ordinal);
    }

    /// <summary>Only champions can lead, and a lord has to stand, walk, strike and die like everybody else.</summary>
    [Fact]
    public void Mistakes_in_pictures_for_lords_are_named()
    {
        Write(
            Record(Captain, "\"lord\": true, \"culture\": \"base:norse\""), Record(Captain, "\"culture\": \"base:norse\", \"lord\": true"), Record(Light, "\"lord\": true, \"grip\": \"shield\""),
            Record(Dwarf, "\"lord\": true"), Record("base:wolf", "\"lord\": true"), Record("mod:nobody", "\"lord\": true"),
            Record("base:mage", "\"lord\": true").Replace("\"action\": \"die\"", "\"action\": \"rise\"", StringComparison.Ordinal));
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Equal(
            [
                "sprites.json: base:captain as lord of base:norse appears twice in this pack.",
                "sprites.json: base:dwarf-light-infantry as lord: only champions can be lords, so there cannot be a 'lord'.",
                "sprites.json: base:light-infantry as lord with shield: only champions can be lords, so there cannot be a 'lord'.",
                "sprites.json: base:mage as lord needs 'die'.",
                "sprites.json: base:wolf as lord: only champions can be lords, so there cannot be a 'lord'.",
                "sprites.json: unknown unit 'mod:nobody'.",
            ],
            error.Problems.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_pack_names_pictures_for_better_armour()
    {
        Write(Record(Light), Record(Light, "\"armour\": 2"), Record(Light, "\"armour\": 3"), Record(Light, "\"grip\": \"shield\", \"armour\": 2"));
        GameContent content = ContentLoader.Load(Folders.BaseContent, _folder);
        Assert.Equal(
            [new SpriteKey(Light), new SpriteKey(Light, Armour: 2), new SpriteKey(Light, Grip: Grip.Shield, Armour: 2), new SpriteKey(Light, Armour: 3)],
            content.Sprites.Keys.OrderBy(key => key.Armour).ThenBy(key => key.Grip));
        Assert.All(content.Sprites, made => Assert.Equal(made.Key, SpriteKey.Of(made.Value)));
        Assert.Equal(new SpriteKey(Light, Armour: 3), Shown(content, Light, Norse, new Kit(3)));

        // Whoever writes the list of a pack anew, like the engine when it presses sheets, keeps the field and adds none.
        Assert.Contains("\"armour\": 3", JsonSerializer.Serialize(content.Sprites[new SpriteKey(Light, Armour: 3)], ContentJson.Options), StringComparison.Ordinal);
        Assert.DoesNotContain("armour", JsonSerializer.Serialize(content.Sprites[new SpriteKey(Light)], ContentJson.Options), StringComparison.Ordinal);
    }

    [Fact]
    public void Armour_that_nobody_ever_wears_is_named()
    {
        Write(
            Record(Light, "\"armour\": 0"), Record(Light, "\"armour\": 4, \"grip\": \"shield\""), Record("base:wolf", "\"armour\": 1"), Record(Captain, "\"armour\": 2"),
            Record("base:archer", "\"armour\": 1, \"weapon\": \"dagger\""), Record("base:archer", "\"weapon\": \"dagger\", \"armour\": 1"), Record("mod:nobody", "\"armour\": 1"));
        Assert.Equal(
            [
                "sprites.json: base:archer with dagger and armour 1 appears twice in this pack.",
                "sprites.json: base:captain with armour 2: they never take better armour, because their unit has no 'arms', so there cannot be an 'armour'.",
                "sprites.json: base:light-infantry with armour 0: 'armour' begins at 1. Leave it out for those with plain armour.",
                "sprites.json: base:light-infantry with shield and armour 4: nobody ever has armour as good as that, because equipment.best in rules.json is 3.",
                "sprites.json: base:wolf with armour 1: they never take better armour, because their unit has no 'arms', so there cannot be an 'armour'.",
                "sprites.json: unknown unit 'mod:nobody'.",
            ],
            Problems());

        Write(Record(Light, "\"armor\": 2"));
        Assert.Contains("'armor'", Assert.Single(Problems()), StringComparison.Ordinal);
        Write(Record(Light, "\"armour\": 2.5"));
        Assert.Contains("armour", Assert.Single(Problems()), StringComparison.Ordinal);

        string[] Problems() => [.. Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Problems.Order(StringComparer.Ordinal)];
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

    /// <summary>
    /// The records are written as above, with "shot" for one that has pictures of what flies and "from" for one that says where the hand
    /// is. What a record lacks comes from the next one that fits, or somebody would throw something else as soon as they get better
    /// armour. Nothing comes from a record that does not fit.
    /// </summary>
    [Theory]
    [InlineData("all shot from", Grip.Shield, 0, "all", "all", "all")]
    [InlineData("all shot from, 2", Grip.Shield, 2, "2", "all", "all")]
    [InlineData("all shot from, 2 shot from", Grip.Shield, 2, "2", "2", "2")]
    [InlineData("all shot from, 2 shot from", Grip.Shield, 1, "all", "all", "all")]
    [InlineData("all shot, 2 from", Grip.Shield, 3, "2", "all", "2")]
    [InlineData("all shot from, 1 shot, 3", Grip.Shield, 3, "3", "1", "all")]
    [InlineData("all shot from, bothHands", Grip.BothHands, 0, "bothHands", "all", "all")]
    [InlineData("all shot from, bothHands, bothHands 2 from", Grip.BothHands, 2, "bothHands 2", "all", "bothHands 2")]
    [InlineData("all shot from, shield, 2", Grip.Shield, 2, "2", "all", "all")]
    [InlineData("all shot from, norse", Grip.Shield, 0, "norse", "all", "all")]
    [InlineData("all, 2 shot from", Grip.Shield, 1, "all", null, null)]
    [InlineData("all, shield shot from", Grip.BothHands, 3, "all", null, null)]
    [InlineData("all, throwingAxe shot from", Grip.Shield, 3, "all", null, null)]
    [InlineData("all, 2", Grip.Shield, 2, "2", null, null)]
    [InlineData("2 shot from", Grip.Shield, 1, null, null, null)]
    public void Whoever_gets_better_armour_goes_on_throwing_the_same(string pack, Grip grip, int armour, string? shown, string? shot, string? hand)
    {
        const string Thrower = "base:skirmisher";
        GameContent content = WithShots(Thrower, pack);
        UnitPictures? pictures = content.PicturesOf(content.Units[Thrower], Norse with { Grip = grip }, new Kit(0, Armour: armour));
        Assert.Equal((KeyOf(shown), KeyOf(shot), KeyOf(hand)), (Key(pictures?.Sprites), Key(pictures?.Shot), Key(pictures?.Hand)));

        SpriteKey? KeyOf(string? words) => words is null ? null : KeyFrom(Thrower, words);
    }

    /// <summary>People of another race may throw something else and are not as large, so only records of one unit complete each other.</summary>
    [Fact]
    public void Nobody_throws_what_only_another_unit_has_pictures_of()
    {
        const string Dwarves = "base:dwarf-skirmisher";
        FactionDef owner = Norse with { Races = ["base:dwarf", "base:dwarf", "base:dwarf"] };
        GameContent content = WithShots("base:skirmisher", "all shot from, 2");
        UnitPictures borrowed = content.PicturesOf(content.Units[Dwarves], owner, new Kit(2))!.Value;
        SpriteDef usual = content.Sprites[new SpriteKey("base:skirmisher")];
        Assert.Equal((content.Sprites[new SpriteKey("base:skirmisher", Armour: 2)], usual, usual), (borrowed.Sprites, borrowed.Shot, borrowed.Hand));
        Assert.Equal((9750, 7800), (borrowed.Width, borrowed.Height));

        SpriteDef own = usual with { Unit = Dwarves, Motions = [] };
        content = content with { Sprites = content.Sprites.Values.Append(own).ToFrozenDictionary(SpriteKey.Of) };
        Assert.Equal(new UnitPictures(own), content.PicturesOf(content.Units[Dwarves], owner, new Kit(2)));
    }

    [Fact]
    public void Pictures_for_better_armour_have_a_throw_of_their_own()
    {
        const string Thrower = "base:skirmisher";
        Write(
            Record(Thrower, motions: [Motion("shoot", view: "\"from\": [[4, -12]]"), Motion("shot")]),
            Record(Thrower, "\"armour\": 2, \"grip\": \"bothHands\"", [Motion("shoot", view: "\"from\": [[7, -20]]"), Motion("shot")]));
        GameContent content = ContentLoader.Load(Folders.BaseContent, _folder);
        Assert.Equal([4, -12], HandOf(Grip.BothHands, 1));
        Assert.Equal([4, -12], HandOf(Grip.Shield, 2));
        Assert.Equal([7, -20], HandOf(Grip.BothHands, 3));

        // Whoever presses the sheets writes the list anew, and nothing of it gets lost.
        SpriteDef armoured = content.Sprites[new SpriteKey(Thrower, Grip: Grip.BothHands, Armour: 2)];
        SpriteDef again = JsonSerializer.Deserialize<SpriteDef>(JsonSerializer.Serialize(armoured, ContentJson.Options), ContentJson.Options)!;
        Assert.Equal(SpriteKey.Of(armoured), SpriteKey.Of(again));
        Assert.Equal(armoured.Motions.Select(motion => (motion.Action, motion.Views.Count, motion.Views[0].File)), again.Motions.Select(motion => (motion.Action, motion.Views.Count, motion.Views[0].File)));
        Assert.All(again.Motions.Single(motion => motion.Action == SpriteAction.Shoot).Views, view => Assert.Equal([7, -20], Assert.Single(view.From!)));

        int[] HandOf(Grip grip, int armour)
        {
            UnitPictures shown = content.PicturesOf(content.Units[Thrower], Norse with { Grip = grip }, new Kit(0, Armour: armour))!.Value;
            Assert.Equal((shown.Sprites, shown.Sprites), (shown.Shot, shown.Hand));
            return [.. shown.Hand!.Motions.Single(motion => motion.Action == SpriteAction.Shoot).Views[0].From![0]];
        }
    }

    [Fact]
    public void Mistakes_in_what_somebody_throws_are_named()
    {
        Write(
            Record("base:archer", motions: [Motion("shoot", view: "\"from\": [[1, 2], [3, 4]]"), Motion("shot", "\"contact\": 2")]),
            Record("base:skirmisher", motions: [Motion("shoot", view: "\"from\": [[9000, -9000]]"), Motion("shot", views: 7)]),
            Record("base:dwarf-archer", motions: [Motion("shoot", view: "\"from\": [[1]]"), Motion("cast", view: "\"from\": [[1, 2]]")]),
            Record(Light, motions: [Motion("shoot"), Motion("shot", "\"stride\": 5")]),
            Record(Light, "\"armour\": 2", [Motion("shot")]));
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Equal(
            [
                "sprites.json: base:archer: shoot: 'any.png' has 'from' with 2 points. A shot leaves from one.",
                "sprites.json: base:archer: shot: what flies has no 'contact'. The motion of whoever throws is 'shoot'.",
                "sprites.json: base:dwarf-archer: cast: 'from' belongs to 'shoot' and 'breathe'.",
                "sprites.json: base:dwarf-archer: shoot: 'any.png': a point of 'from' has two numbers, not 1.",
                "sprites.json: base:light-infantry with armour 2: they neither shoot nor throw anything, so there cannot be a 'shot'.",
                "sprites.json: base:light-infantry: shot: stride is 5, outside 0 to 0.",
                "sprites.json: base:light-infantry: they neither shoot nor throw anything, so there cannot be a 'shot'.",
                "sprites.json: base:skirmisher: shoot: 'any.png': from.x is 9000, outside -8192 to 8192.",
                "sprites.json: base:skirmisher: shoot: 'any.png': from.y is -9000, outside -8192 to 8192.",
                "sprites.json: base:skirmisher: shot needs 8 views, not 7.",
            ],
            error.Problems.Distinct().Order(StringComparer.Ordinal));
    }

    /// <summary>One point for all frames in which it breathes, or one for each of them. Without any of it the whole motion after the contact is the breath.</summary>
    [Theory]
    [InlineData("\"contact\": 2", 4, "\"from\": [[3, -9]]", 1)]
    [InlineData("\"contact\": 2, \"until\": 3", 3, "\"from\": [[3, -9], [4, -8]]", 2)]
    [InlineData("\"contact\": 0", 4, null, 0)]
    [InlineData("\"contact\": 4, \"until\": 4", 4, "\"from\": [[3, -9]]", 1)]
    public void A_breath_says_where_its_mouth_is(string more, int last, string? from, int points)
    {
        Write(Record(Toad, motions: [Motion("breathe", more, from)]));
        SpriteMotion breathe = ContentLoader.Load(Folders.BaseContent, Folders.Throwers, _folder).Sprites[new SpriteKey(Toad)].Motions.Single(motion => motion.Action == SpriteAction.Breathe);
        Assert.Equal((last, points), (breathe.LastOfBreath(), breathe.Views[7].From?.Count ?? 0));

        // Whoever presses the sheets of a pack writes the list anew. Nothing of it may be lost, and what nobody has said stays unsaid.
        string again = JsonSerializer.Serialize(breathe, ContentJson.Options);
        Assert.Equal(more.Contains("until", StringComparison.Ordinal), again.Contains("until", StringComparison.Ordinal));
        Assert.Equal(from is not null, again.Contains("from", StringComparison.Ordinal));
        Assert.DoesNotContain("blow", again, StringComparison.Ordinal);
        Assert.DoesNotContain("last", again, StringComparison.OrdinalIgnoreCase);
        SpriteMotion read = JsonSerializer.Deserialize<SpriteMotion>(again, ContentJson.Options)!;
        Assert.Equal((breathe.Contact, breathe.Until), (read.Contact, read.Until));
        Assert.Equal(breathe.Views[7].From?.Select(point => (point[0], point[1])), read.Views[7].From?.Select(point => (point[0], point[1])));
    }

    [Fact]
    public void Mistakes_in_a_breath_are_named()
    {
        Assert.Equal(
            [
                "breathe: 'any.png' has 'from' with 2 points. It needs one, or 3: one for every frame from 'contact' to 'until'.",
                "breathe: 'any.png': a point of 'from' has two numbers, not 3.",
                "breathe: 'any.png': from.x is 9000, outside -8192 to 8192.",
                "breathe: contact is 5, outside 0 to 4.",
                "breathe: until is 1, outside 2 to 4.",
                "breathe: until is 5, outside 2 to 4.",
                "cast: 'blow' belongs to 'attack'.",
                "walk: 'until' belongs to 'breathe'.",
                "has 'breathe' twice. Only 'attack' can have several.",
            ],
            ((string[])
            [
                .. ProblemsWith(Motion("breathe", "\"contact\": 2", "\"from\": [[1, 2], [3, 4]]")),
                .. ProblemsWith(Motion("breathe", "\"contact\": 4", "\"from\": [[1, 2, 3]]")),
                .. ProblemsWith(Motion("breathe", "\"contact\": 3", "\"from\": [[9000, 1], [1, 1]]")),
                .. ProblemsWith(Motion("breathe", "\"contact\": 5")),
                .. ProblemsWith(Motion("breathe", "\"contact\": 2, \"until\": 1")),
                .. ProblemsWith(Motion("breathe", "\"contact\": 2, \"until\": 5")),
                .. ProblemsWith(Motion("cast", "\"blow\": \"bite\"")),
                .. ProblemsWith(Motion("breathe"), Motion("breathe")),
                .. ProblemsWith(Motion("run", "\"stride\": 900, \"until\": 2")).Select(problem => problem.Replace("run", "walk", StringComparison.Ordinal)),
            ]).Order(StringComparer.Ordinal).OrderBy(problem => problem.StartsWith("has", StringComparison.Ordinal)));

        Write(Record("base:giant", motions: [Motion("breathe")]));
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Equal(["sprites.json: base:giant: they have no breath, so there cannot be a 'breathe'."], error.Problems);
    }

    /// <summary>The four that every record has are there already, so all of them have an attack for whatever blow has none of its own.</summary>
    [Fact]
    public void Pictures_of_a_blow_need_a_unit_that_has_it()
    {
        Assert.Equal([], ProblemsWith(Motion("attack", "\"blow\": \"bite\""), Motion("attack", "\"blow\": \"bite\"")));
        Assert.Equal(["attack: 'marsh:steam-toad' has no blow 'horn'."], ProblemsWith(Motion("attack", "\"blow\": \"horn\"")));

        // Without that one, a blow that nothing shows is named.
        string usual = Motion("attack");
        string whole = Record(Toad, motions: [Motion("attack", "\"blow\": \"bite\""), Motion("attack", "\"blow\": \"right-foot\"")]);
        string part = whole.Replace($"{usual}, ", string.Empty, StringComparison.Ordinal);
        Assert.NotEqual(whole, part);
        Write(part);
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, Folders.Throwers, _folder));
        Assert.Equal(["sprites.json: marsh:steam-toad: attack: nothing shows the blow 'left-foot'. A motion without 'blow' shows all that have none of their own."], error.Problems);

        Write(Record("base:giant", motions: [Motion("attack", "\"blow\": \"bite\"")]));
        error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder));
        Assert.Equal(["sprites.json: base:giant: attack: 'base:giant' has no blow 'bite'."], error.Problems);
    }

    /// <summary>What is wrong with a toad that has these motions, without the beginning that all of it has.</summary>
    private string[] ProblemsWith(params string[] motions)
    {
        const string Name = "sprites.json: marsh:steam-toad";
        Write(Record(Toad, motions: motions));
        try
        {
            ContentLoader.Load(Folders.BaseContent, Folders.Throwers, _folder);
            return [];
        }
        catch (ContentException error)
        {
            Assert.All(error.Problems, problem => Assert.StartsWith(Name, problem, StringComparison.Ordinal));
            return [.. error.Problems.Select(problem => problem[Name.Length..].TrimStart(':', ' ')).Distinct()];
        }
    }

    private static GameContent With(params SpriteKey[] keys) => Content with
    {
        Sprites = keys.ToFrozenDictionary(key => key, key => new SpriteDef(key.Unit, FramesPerSecond: 10, Scale: 1, [], Dyed: true, key.Culture, key.Grip, key.Weapon, key.Armour, Lord: key.Lord)),
    };

    /// <summary>Records of one unit, separated by commas. Those with the words "shot" and "from" have pictures of what flies and of a throw that says where the hand is.</summary>
    private static GameContent WithShots(string unit, string pack)
    {
        SpriteMotion shot = new(SpriteAction.Shot, 1, []);
        SpriteMotion shoot = new(SpriteAction.Shoot, 1, [new SpriteSheet("any.png", 10, 15, 4, 5, 14, [[4, -12]])]);
        GameContent content = With([.. pack.Split(", ").Select(record => KeyFrom(unit, record))]);
        return content with
        {
            Sprites = pack.Split(", ").Select(record => content.Sprites[KeyFrom(unit, record)] with
            {
                Motions = [.. record.Contains("shot", StringComparison.Ordinal) ? [shot] : Array.Empty<SpriteMotion>(), record.Contains("from", StringComparison.Ordinal) ? shoot : shoot with { Views = [] }],
            }).ToFrozenDictionary(SpriteKey.Of),
        };
    }

    /// <summary>Whom a record is for, in words like "shield 2", "norse" or "lord".</summary>
    private static SpriteKey KeyFrom(string unit, string words) => words.Split(' ').Aggregate(new SpriteKey(unit), (key, word) =>
        word is "all" or "shot" or "from" ? key
        : word == "norse" ? key with { Culture = "base:norse" }
        : word == "lord" ? key with { Lord = true }
        : int.TryParse(word, out int steps) ? key with { Armour = steps }
        : Enum.TryParse(word, ignoreCase: true, out Grip holds) ? key with { Grip = holds }
        : key with { Weapon = Enum.Parse<WeaponShape>(word, ignoreCase: true) });

    private static SpriteKey? Key(SpriteDef? made) => made is null ? null : SpriteKey.Of(made);

    /// <summary>Which record shows somebody, or null if the game draws them.</summary>
    private static SpriteKey? Shown(GameContent content, string unit, FactionDef? owner, Kit? kit = null, bool isLord = false) =>
        Key(content.PicturesOf(content.Units[unit], owner, kit, isLord)?.Sprites);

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
