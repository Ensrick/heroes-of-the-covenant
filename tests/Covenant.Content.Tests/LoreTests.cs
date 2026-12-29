using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Serialization;
using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>What squads are called and what there is to tell of them. See docs/design/titles-and-texts.md.</summary>
public sealed class LoreTests : IDisposable
{
    private const string Archer = "base:archer";
    private const string Dwarf = "base:dwarf";
    private const string Norse = "base:norse";
    private const string Fire = "base:fire";
    private static readonly JsonSerializerOptions Written = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
    private static readonly GameContent Base = ContentLoader.Load(Folders.BaseContent);
    private static readonly FactionDef Owner = new("test:those", "Those", "ffffff", Fire, Norse, [Dwarf, "base:elf", "base:human"]);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>Each record that fits a squad, from the closest to the one that fits everybody. Whoever takes one away gets the next.</summary>
    [Fact]
    public void The_closest_record_counts_and_faith_comes_before_culture_before_race()
    {
        List<LoreDef> records =
        [
            new(Norse, Fire, Archer, Dwarf, "All three", "1"),
            new(Norse, Fire, Archer, Race: null, "Faith and culture", "2"),
            new(Culture: null, Fire, Archer, Dwarf, "Faith and race", "3"),
            new(Norse, Faith: null, Archer, Dwarf, "Culture and race", "4"),
            new(Culture: null, Fire, Archer, Race: null, "Faith", "5"),
            new(Norse, Faith: null, Archer, Race: null, "Culture", "6"),
            new(Culture: null, Faith: null, Archer, Dwarf, "Race", "7"),
            new(Culture: null, Faith: null, Archer, Race: null, "Everybody", "8"),
        ];
        LoreDef[] others =
        [
            new("base:celtic", Fire, Archer, Dwarf, "Other culture", "x"),
            new(Norse, "base:life", Archer, Dwarf, "Other faith", "x"),
            new(Norse, Fire, Archer, "base:elf", "Other race", "x"),
            new(Norse, Fire, "base:ranger", Dwarf, "Other unit", "x"),
        ];
        UnitDef archer = VersionOf(Dwarf, Archer);
        foreach (LoreDef next in records.ToArray())
        {
            GameContent content = With([.. records, .. others]);
            Assert.Equal((next.Title, next.Text), (content.TitleOf(archer, Owner), content.StoryOf(archer, Owner)));
            records.RemoveAt(0);
        }

        GameContent rest = With(others);
        Assert.Equal((archer.Name, string.Empty), (rest.TitleOf(archer, Owner), rest.StoryOf(archer, Owner)));
    }

    /// <summary>So a pack can give a title to one people, and tell the same of all.</summary>
    [Fact]
    public void A_record_without_a_title_or_without_a_text_leaves_it_to_the_next_one()
    {
        GameContent content = With(new(Norse, Fire, Archer, Title: "Title"), new(Unit: Archer, Text: "Text."));
        Assert.Equal(("Title", "Text."), (content.TitleOf(VersionOf(Dwarf, Archer), Owner), content.StoryOf(VersionOf(Dwarf, Archer), Owner)));
    }

    [Fact]
    public void There_is_a_text_about_the_unit_and_one_about_its_people()
    {
        GameContent content = With(new(Unit: Archer, Text: "They shoot."), new(Race: Dwarf, Text: "They dig."), new(Norse, Race: Dwarf, Text: "They dig in the north."), new(Race: "base:elf", Text: "They sing."));
        Assert.Equal(("They shoot.", "They dig in the north."), StoriesOf(content, VersionOf(Dwarf, Archer)));
        Assert.Equal(("They shoot.", "They sing."), StoriesOf(content, VersionOf("base:elf", Archer)));
        Assert.Equal(("They shoot.", string.Empty), StoriesOf(content, VersionOf("base:human", Archer)));
        Assert.Equal((string.Empty, "They dig in the north."), StoriesOf(content, VersionOf(Dwarf, "base:ranger")));
        Assert.Equal(VersionOf(Dwarf, Archer).Name, content.TitleOf(VersionOf(Dwarf, Archer), Owner));
    }

    /// <summary>A squad from a foreign town keeps its people. Whatever it does not say is that of its owner.</summary>
    [Fact]
    public void A_squad_can_be_of_another_people_than_its_owner()
    {
        GameContent content = With(new("base:celtic", Unit: Archer, Title: "Celts"), new(Norse, Unit: Archer, Title: "Norse"), new(Faith: "base:life", Unit: Archer, Title: "Of Life"));
        UnitDef archer = VersionOf(Dwarf, Archer);
        Assert.Equal("Norse", content.TitleOf(archer, Owner));
        Assert.Equal("Celts", content.TitleOf(archer, Owner, culture: "base:celtic"));
        Assert.Equal("Of Life", content.TitleOf(archer, Owner, faith: "base:life"));
        Assert.Equal("Of Life", content.TitleOf(archer, owner: null, faith: "base:life"));
        Assert.Equal(archer.Name, content.TitleOf(archer, owner: null));
    }

    /// <summary>That is how they look, too. Champions who follow nobody have no race.</summary>
    [Theory]
    [InlineData("base:captain")]
    [InlineData("base:mage")]
    public void A_champion_is_of_the_race_that_leads_the_faction(string champion)
    {
        GameContent content = With(new(Unit: champion, Race: Dwarf, Title: "Thane"), new(Unit: champion, Race: "base:elf", Title: "Nobody"), new(Race: Dwarf, Text: "They dig."));
        UnitDef unit = Base.Units[champion];
        Assert.Equal(("Thane", "They dig."), (content.TitleOf(unit, Owner), content.StoryOfPeople(unit, Owner)));
        Assert.Equal((unit.Name, string.Empty), (content.TitleOf(unit, owner: null), content.StoryOfPeople(unit, owner: null)));
    }

    [Fact]
    public void A_pack_can_have_one_file_and_a_folder_of_more_and_a_later_pack_replaces_records()
    {
        string first = Pack("first", ("lore.json", [new(Unit: Archer, Title: "One"), new(Unit: "base:ranger", Title: "Two")]), ("lore/more.json", [new(Race: Dwarf, Text: "Three.")]));
        string second = Pack("second", ("lore/z.json", [new(Unit: Archer, Text: "Only a text.")]));
        GameContent content = ContentLoader.Load(Folders.BaseContent, first, second);
        UnitDef archer = VersionOf(Dwarf, Archer);
        Assert.Equal(("Two", (string.Empty, "Three.")), (content.TitleOf(VersionOf(Dwarf, "base:ranger"), Owner), StoriesOf(content, VersionOf(Dwarf, "base:ranger"))));
        Assert.Equal((archer.Name, ("Only a text.", "Three.")), (content.TitleOf(archer, Owner), StoriesOf(content, archer)));
    }

    /// <summary>So a world can do without the stories of the open set before it has some of its own.</summary>
    [Fact]
    public void A_later_pack_takes_a_record_away_by_saying_nothing_in_its_place()
    {
        UnitDef archer = VersionOf(Dwarf, Archer);
        Assert.All((string[])[Base.StoryOf(archer, Owner), Base.StoryOfPeople(archer, Owner)], Assert.NotEmpty);
        string first = Pack("first", ("lore.json", [new(Norse, Unit: Archer, Title: "Of the north", Text: "They shoot.")]));
        string second = Pack("second", ("lore.json", [new(Unit: Archer), new(Race: Dwarf)]));
        GameContent content = ContentLoader.Load(Folders.BaseContent, second);
        Assert.Equal((archer.Name, (string.Empty, string.Empty)), (content.TitleOf(archer, Owner), StoriesOf(content, archer)));
        Assert.NotEmpty(content.StoryOf(VersionOf(Dwarf, "base:ranger"), Owner));
        Assert.Equal(("Of the north", "They shoot."), TitleAndStory(ContentLoader.Load(Folders.BaseContent, first, second)));

        string third = Pack("third", ("lore.json", [new(Norse, Unit: Archer)]));
        Assert.Equal((archer.Name, Base.StoryOf(archer, Owner)), TitleAndStory(ContentLoader.Load(Folders.BaseContent, first, third)));

        (string, string) TitleAndStory(GameContent all) => (all.TitleOf(archer, Owner), all.StoryOf(archer, Owner));
    }

    /// <summary>That is several thousand of them, in a file for each people.</summary>
    [Fact]
    public void A_pack_can_tell_of_every_unit_of_every_people()
    {
        string text = string.Join(' ', Enumerable.Repeat("words", 90));
        UnitDef[] types = [.. Base.Units.Values.Where(unit => unit.Race is null && unit.Type is null)];
        (string Culture, string Faith)[] peoples = [.. Base.Cultures.Keys.SelectMany(culture => Base.Faiths.Keys.Select(faith => (culture, faith)))];
        string pack = Pack("all", [.. peoples.Select((people, number) => ($"lore/{number}.json", types.Select(unit => new LoreDef(people.Culture, people.Faith, unit.Id, Title: $"{unit.Role} {number}", Text: text)).ToArray()))]);
        GameContent content = ContentLoader.Load(Folders.BaseContent, pack);
        Assert.True(content.Lore.Count > types.Length * peoples.Length, $"{types.Length} units of {peoples.Length} peoples");
        Assert.All(peoples.Index(), people => Assert.All(types, unit =>
            Assert.Equal($"{unit.Role} {people.Index}", content.TitleOf(unit, owner: null, people.Item.Culture, people.Item.Faith))));
    }

    /// <summary>A pack with mistakes hears of all of them at once, in words that say where they are.</summary>
    [Fact]
    public void Every_mistake_in_a_record_has_a_message()
    {
        string pack = Pack(
            "wrong",
            ("lore.json",
            [
                new(Culture: Norse, Text: "A."),
                new(Norse, Unit: Archer),
                new(Race: Dwarf, Title: "Diggers"),
                new(Unit: "base:ranger", Title: " "),
                new(Unit: "base:mage", Title: "Mage "),
                new(Unit: "base:rogue", Title: "Two\nlines"),
                new(Unit: "base:warrior", Title: "Twenty-five letters or so", Text: new string('a', 901)),
                new(Unit: "base:warlord", Text: string.Empty),
                new(Unit: "base:captain", Text: "One\ntwo"),
                new(Unit: "base:skirmisher", Text: "One\n\n\ntwo"),
                new(Unit: "base:heavy-infantry", Title: "Fits, 24 letters, really", Text: $"{new string('a', 449)}\n\n{new string('b', 449)}"),
            ]),
            ("lore/a.json", [new(Norse, Unit: Archer), new(Unit: "base:mage", Title: "Mage")]));
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, pack));
        Assert.Equal(
            [
                "lore.json: culture base:norse needs a 'unit' or a 'race'.",
                "lore.json: base:archer, culture base:norse has neither a 'title' nor a 'text', and no earlier pack has a record that it could take away.",
                "lore.json: race base:dwarf has a 'title' without a 'unit'. Only squads of a unit can have one.",
                "lore.json: base:ranger has an empty title.",
                "lore.json: base:mage has a title that begins or ends with a space.",
                "lore.json: base:rogue has a title on more than one line.",
                "lore.json: base:warrior has a title with 25 letters. There is room for 24.",
                "lore.json: base:warrior has a text with 901 letters. There is room for 900.",
                "lore.json: base:warlord has an empty text.",
                "lore.json: base:captain has a text with a wrong line break. Only two of them can stand together, for one empty line between two paragraphs.",
                "lore.json: base:skirmisher has a text with a wrong line break. Only two of them can stand together, for one empty line between two paragraphs.",
                "a.json: base:archer, culture base:norse appears twice in this pack, also in lore.json.",
                "a.json: base:archer, culture base:norse has neither a 'title' nor a 'text', and no earlier pack has a record that it could take away.",
                "a.json: base:mage appears twice in this pack, also in lore.json.",
            ],
            error.Problems);
    }

    /// <summary>These only make sense once all packs are there, so they come when nothing else is wrong.</summary>
    [Fact]
    public void Nobody_can_write_about_a_people_that_does_not_exist()
    {
        string pack = Pack("wrong", ("lore.json",
        [
            new(Unit: "base:archers", Title: "A"),
            new(Unit: "base:dwarf-archer", Title: "A"),
            new(Unit: Archer, Race: "base:gnome", Text: "A."),
            new("base:nowhere", "base:void", Archer, Title: "A"),
        ]));
        ContentException error = Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, pack));
        Assert.Equal(
            [
                "lore: base:archer, culture base:nowhere, faith base:void: there is no culture 'base:nowhere'.",
                "lore: base:archer, culture base:nowhere, faith base:void: there is no faith 'base:void'.",
                "lore: base:archer, race base:gnome: there is no race 'base:gnome'.",
                "lore: base:archers: there is no unit 'base:archers'.",
                "lore: base:dwarf-archer: 'base:dwarf-archer' is what a race makes of a type. Write \"unit\": \"base:archer\" and \"race\": \"base:dwarf\".",
            ],
            error.Problems);
    }

    /// <summary>The panel of a recruit would look empty without one. That the versions of races have one follows from it.</summary>
    [Fact]
    public void Everybody_in_the_open_set_has_a_text()
    {
        Assert.All(Base.Units.Values, unit => Assert.NotEmpty(Base.StoryOf(unit, owner: null)));
        Assert.All(Base.Units.Values.Where(unit => unit.Race is not null), unit => Assert.NotEmpty(Base.StoryOfPeople(unit, owner: null)));
    }

    /// <summary>
    /// GitHub plays the self-test with this pack. Whatever says the plain name of somebody where their title belongs fails there, but only as
    /// long as really everybody has one, and some are as long as a title can be.
    /// </summary>
    [Fact]
    public void Everybody_in_the_pack_for_the_self_test_has_a_title_and_a_text()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent, Folders.PackForTheSelfTest);
        Assert.All(content.Units.Values, unit => Assert.NotEqual(unit.Name, content.TitleOf(unit, owner: null)));
        Assert.All(content.Units.Values, unit => Assert.NotEmpty(content.StoryOf(unit, owner: null)));
        string[] titles = [.. content.Lore.Values.Where(record => record is { Title: not null, Culture: null }).Select(record => record.Title!)];
        Assert.Distinct(titles);
        Assert.True(titles.Count(title => title.Length == 24) > 4, "only a few titles are as long as they can be");
    }

    /// <summary>A pack that gives nobody a title changes no name.</summary>
    [Fact]
    public void Without_records_everybody_has_the_name_of_their_unit()
    {
        GameContent content = Base with { Lore = With().Lore };
        Assert.All(content.Units.Values, unit => Assert.Equal((unit.Name, string.Empty), (content.TitleOf(unit, Owner), content.StoryOf(unit, Owner))));
    }

    private static (string Unit, string People) StoriesOf(GameContent content, UnitDef unit) => (content.StoryOf(unit, Owner), content.StoryOfPeople(unit, Owner));

    private static UnitDef VersionOf(string race, string type) => Base.Units[Base.Races[race].VersionOf(type)];

    private static GameContent With(params LoreDef[] records) => Base with { Lore = records.ToFrozenDictionary(LoreKey.Of) };

    private string Pack(string name, params (string File, LoreDef[] Records)[] files)
    {
        string folder = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.Combine(folder, "lore"));
        File.WriteAllText(Path.Combine(folder, "pack.json"), $$"""{ "id": "{{name}}", "name": "{{name}}", "version": "1" }""");
        foreach ((string file, LoreDef[] records) in files)
        {
            File.WriteAllText(Path.Combine(folder, file), JsonSerializer.Serialize(records, Written));
        }

        return folder;
    }
}
