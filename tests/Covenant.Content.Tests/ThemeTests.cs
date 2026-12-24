using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Nodes;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>
/// Who those are who belong to nobody, and what one hears of them and of whoever joins a player. The pack is the one of
/// docs/procedures/make-a-pack.md, "Words for whom one meets".
/// </summary>
public sealed class ThemeTests : IDisposable
{
    private const string Camp = "base:bandit-camp";
    private const string Post = "base:outlaw-post";
    private const string Thieves = "marsh:lantern-thieves";
    private const string Hall = "marsh:lantern-hall";

    /// <summary>Bandits and Goblins can both live there, and here they have nothing to do with each other.</summary>
    private const string TwoAtThePost = """
        [
          { "id": "base:outlaw-post", "like": "base:outlaw-post", "units": ["base:goblin"] },
          { "id": "marsh:lantern-post", "name": "Lantern post", "places": ["base:outlaw-post"], "units": ["base:bandit"], "lair": ["Blue."], "empty": ["Dark."], "road": ["Unlit."], "guards": ["Lit."] }
        ]
        """;

    private static readonly GameContent Base = ContentLoader.Load(Folders.BaseContent);
    private static readonly GameContent Wordless = Base with { Themes = FrozenDictionary<string, ThemeDef>.Empty, RecruitWords = FrozenDictionary<string, RecruitWordsDef>.Empty };

    /// <summary>Two near each start of the map of these tests.</summary>
    private static readonly GridPoint[] LairsOnTheMap = [new(12, 10), new(10, 14), new(34, 22), new(22, 34)];

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-theme-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void The_theme_with_the_weightiest_conditions_speaks()
    {
        GameContent content = Marsh(OnThePage("themes.json"));

        // The thieves and the usual bandits fit equally well. So the camp has to remember who came, and without that it is the first by name.
        Site camp = At(Camp, "Bandit camp", "base:bandit", "base:outlaw-archer");
        Assert.Equal(Camp, Themes.Of(content, camp)?.Id);
        camp.Folk = "marsh:lantern-thieves";
        Assert.Equal(("Lantern thieves", "One blue lantern hangs over the gate. Every other lamp in the camp is dark."), Heard(content, camp));
        Assert.Equal(Hall, Themes.Of(content, At(Camp, "Lantern Hall", "base:bandit"))?.Id);
        Assert.NotEqual(Heard(content, At(Camp, "Bandit camp", "base:bandit")).Line, Heard(content, At(Camp, "Lantern Hall", "base:bandit")).Line);

        // The place alone does not make anybody a thief, nor does the name alone, and the first squad says who all of them are.
        Assert.Equal("base:ogres", Themes.Of(content, At(Camp, "Lantern Hall", "base:ogre", "base:bandit"))?.Id);
        Assert.Equal("base:bandits", Themes.Of(content, At("base:village", "Lantern Hall", "base:bandit"))?.Id);
        Assert.Equal("base:wolf-den", Themes.Of(content, At("base:wolf-den", "Lantern Hall", "base:wolf"))?.Id);
    }

    /// <summary>Whoever has no word for a moment leaves it to the next one who fits, and in the end to those who fit anybody.</summary>
    [Fact]
    public void Somebody_always_has_a_word()
    {
        GameContent content = Marsh("""
            [
              { "id": "marsh:mutes", "name": "Mutes", "places": ["base:bandit-camp"], "units": ["base:bandit"], "home": "Here" },
              { "id": "marsh:others", "name": "Others", "units": ["base:unicorn"], "road": ["They pass."] }
            ]
            """);
        Assert.Equal(("Mutes", Base.Themes[Camp].Lair![0]), Heard(content, At(Camp, "Here", "base:bandit")));
        Assert.Equal(("Mutes", Base.Themes[Camp].Empty![0]), Heard(content, At(Camp, "Here")));
        Assert.Equal(("Others", Base.Themes["base:anybody"].Guards![0]), Heard(content, At("base:village", "Village", "base:unicorn")));
        Assert.Equal(("Mutes", Base.Themes["base:bandits"].Road![0]), Heard(content, Band("marsh:mutes", "base:bandit")));
        Assert.Equal(("Creatures", Base.Themes["base:anybody"].Road![0]), Heard(content, Band(null, "base:lion")));
    }

    [Fact]
    public void Without_the_files_nobody_has_a_name_or_a_word()
    {
        Assert.Equal((string.Empty, string.Empty), Heard(Wordless, At(Camp, "Bandit camp", "base:bandit")));
        Assert.Equal((string.Empty, string.Empty), Heard(Wordless, Band(Camp, "base:bandit")));
        Assert.Equal(string.Empty, Themes.ForRecruit(Wordless, Base.Units["base:archer"], Celts, Celts, "town"));
    }

    /// <summary>Nobody speaks for a place that a player holds, unless it is a lair, where one hears of those who are gone.</summary>
    [Fact]
    public void Only_those_have_a_theme_who_belong_to_nobody()
    {
        Site village = At("base:village", "Village", "base:light-infantry");
        Assert.Equal("base:townsfolk", Themes.Of(Base, village)?.Id);
        village.Owner = 0;
        Assert.Equal((string.Empty, string.Empty), Heard(Base, village));
        Assert.Equal((string.Empty, string.Empty), Heard(Base, At("base:village", "Village")));
        Site camp = At(Camp, "Bandit camp");
        camp.Owner = 0;
        Assert.Equal(Base.Themes[Camp].Empty![0], Heard(Base, camp).Line);
    }

    /// <summary>
    /// A town of nobody has no guards of its own any more, because its people defend it. They are who holds it, whatever creatures
    /// have held it in between.
    /// </summary>
    [Fact]
    public void Those_who_defend_a_town_of_nobody_have_words_as_well()
    {
        Campaign campaign = CampaignTests.Map(new MapSite("town", "base:town", "Town", 8, 4, 0, [])).StartCampaign(Base, 1, humanStart: 0);
        Site town = campaign.State.Sites[0];
        Assert.Empty(town.Guards);
        Assert.NotEmpty(town.Home);
        ThemeDef people = Base.Themes["base:townsfolk"];
        Assert.Equal((people.Name, people.Guards![0]), Heard(Base, town));
        Assert.Equal(people.Id, town.Folk);
        Assert.Equal(Heard(Base, town), Heard(Base, Assert.Single(campaign.ViewOf(0).State.Sites)));

        // An older save does not say who they are.
        town.Folk = null;
        Assert.Equal((people.Name, people.Guards[0]), Heard(Base, town));

        // Wolves take it, and die there. The first who stands up again is no wolf.
        town.Home.Clear();
        town.Guards.Add(Squad.Fresh(Base, campaign.State.TakeId(), "base:wolf", level: 1));
        town.Folk = "base:wolf-den";
        Assert.Equal(Base.Themes["base:wolf-den"].Name, Heard(Base, town).Name);
        PlayTheWild(campaign);
        Assert.Empty(town.Home);
        town.Guards.Clear();
        Assert.Equal((string.Empty, string.Empty), Heard(Base, town));
        PlayTheWild(campaign);
        Assert.Single(town.Home);
        Assert.Equal((people.Name, people.Guards[0]), Heard(Base, town));
    }

    /// <summary>The culture counts for more than everything else together, then the race, then the faith.</summary>
    [Fact]
    public void The_words_for_a_recruit_are_those_of_the_closest_people()
    {
        GameContent page = Marsh(recruits: OnThePage("recruits.json"));
        FactionDef celts = Celts with { Faith = "base:water", Races = [MarshPack.Reedfolk, "base:human", "base:human"] };
        UnitDef archer = page.Units["marsh:reedfolk-archer"];
        Assert.Equal("They try every string on the reeds along the road.", Themes.ForRecruit(page, archer, celts, celts, "town"));

        // Everybody else has the words of the open set: another race, another culture, and whom nobody sends.
        string usual = Base.RecruitWords["base:archer"].Lines[0];
        Assert.Equal(usual, Themes.ForRecruit(page, page.Units["base:archer"], celts, celts, "town"));
        Assert.Equal(usual, Themes.ForRecruit(page, archer, celts with { Culture = "base:norse" }, celts, "town"));
        Assert.Equal(usual, Themes.ForRecruit(page, archer, people: null, celts, "town"));

        GameContent content = Marsh(recruits: """
            [
              { "id": "marsh:a", "units": ["base:archer", "base:light-infantry", "base:warrior"], "cultures": ["base:celtic"], "lines": ["Culture."] },
              { "id": "marsh:b", "units": ["base:archer", "base:warrior"], "races": ["marsh:reedfolk"], "elements": ["base:water", "base:water"], "lines": ["Race and faith."] },
              { "id": "marsh:c", "units": ["base:archer"], "elements": ["base:water"], "lines": ["Faith."] },
              { "id": "marsh:d", "units": ["base:light-infantry"], "cultures": ["base:celtic"], "races": ["marsh:reedfolk"], "grip": "shield", "lines": ["Behind a shield."] }
            ]
            """);
        FactionDef norse = celts with { Culture = "base:norse" };
        Assert.Equal("Culture.", Themes.ForRecruit(content, content.Units["marsh:reedfolk-archer"], celts, celts, "town"));
        Assert.Equal("Race and faith.", Themes.ForRecruit(content, content.Units["marsh:reedfolk-archer"], norse, norse, "town"));
        Assert.Equal("Faith.", Themes.ForRecruit(content, content.Units["base:archer"], norse, norse, "town"));

        // An element that is named twice has to be in the faith twice.
        FactionDef mixed = norse with { Faith = content.FaithOf("base:water", "base:earth")!.Id };
        Assert.Equal("Faith.", Themes.ForRecruit(content, content.Units["marsh:reedfolk-archer"], mixed, mixed, "town"));

        // A hero is of the leading race of those who send them, and it matters how somebody will fight, not how others do.
        Assert.Equal("Race and faith.", Themes.ForRecruit(content, content.Units["base:warrior"], norse, celts, "guild"));
        UnitDef light = content.Units["marsh:reedfolk-light-infantry"];
        Assert.Equal("Behind a shield.", Themes.ForRecruit(content, light, celts, celts with { Grip = Grip.Shield }, "town"));
        Assert.Equal("Culture.", Themes.ForRecruit(content, light, celts, celts with { Grip = Grip.BothHands }, "town"));
    }

    /// <summary>A line for all infantry of a culture names their types, so it never speaks for the Goblins whom one can hire there.</summary>
    [Fact]
    public void Outsiders_keep_their_own_words()
    {
        GameContent content = Marsh(recruits: """[{ "id": "marsh:celts", "units": ["base:light-infantry", "base:heavy-infantry"], "cultures": ["base:celtic"], "lines": ["Celts."] }]""");
        Assert.Equal("Celts.", Themes.ForRecruit(content, content.Units["base:light-infantry"], Celts, Celts, "town"));
        Assert.Equal(Base.RecruitWords["base:goblin"].Lines[0], Themes.ForRecruit(content, content.Units["base:goblin"], Celts, Celts, "town"));
    }

    [Fact]
    public void A_type_stands_for_the_versions_of_all_races()
    {
        Assert.Equal("base:townsfolk", Themes.Of(Base, At("base:town", "Town", "base:dwarf-heavy-cavalry"))?.Id);
        Assert.Equal(Base.RecruitWords["base:ranger"].Lines[0], Themes.ForRecruit(Base, Base.Units["base:elf-ranger"], people: null, Celts, "lair"));
        Assert.All(Base.Units.Values.Where(unit => unit.Conventional), unit => Assert.True(Themes.IsNamed(Base, Base.Themes["base:townsfolk"].Units!, unit.Id), unit.Id));
        Assert.False(Themes.IsNamed(Base, ["base:dwarf-archer"], "base:archer"));
        Assert.False(Themes.IsNamed(Base, ["base:archer"], "base:goblin"));
    }

    /// <summary>Some factions have a form of a type instead of the usual version of their race. A line can also speak of that form alone.</summary>
    [Fact]
    public void A_type_stands_for_the_forms_of_all_races_too()
    {
        File.WriteAllText(Path.Combine(_folder, "recruits.json"), """[{ "id": "marsh:low", "units": ["marsh:stiltfolk-archer-low"], "cultures": ["marsh:delta"], "lines": ["Low."] }]""");
        GameContent content = MarshPack.Load(_folder, MarshPack.Stilters, cultures: MarshPack.Cultures);
        FactionDef delta = Celts with { Culture = "marsh:delta", Races = ["marsh:stiltfolk", "base:human", "base:elf"] };
        (UnitDef usual, UnitDef low) = (content.Units["marsh:stiltfolk-archer"], content.Units["marsh:stiltfolk-archer-low"]);
        Assert.Equal("Low.", Themes.ForRecruit(content, low, delta, delta, "town"));
        Assert.Equal(Base.RecruitWords["base:archer"].Lines[0], Themes.ForRecruit(content, usual, delta, delta, "town"));
        Assert.Equal(Base.RecruitWords["base:archer"].Lines[0], Themes.ForRecruit(content, low, people: null, delta, "lair"));
        Assert.Equal("base:townsfolk", Assert.Single(Themes.Best(content, "base:town", "Town", "marsh:stiltfolk-heavy-infantry-tall")).Id);
        Assert.Empty(ThemeChecks.Missing(content));
    }

    /// <summary>The lair names everybody who can live there, so chance has nothing to choose, and a band is always one of them.</summary>
    [Fact]
    public void Everybody_in_the_open_set_has_words_of_their_own()
    {
        foreach (PlaceDef place in Base.Places.Values.Where(place => place.Kind == PlaceKind.Lair))
        {
            Assert.All(place.Groups, group => Assert.Equal([place.Id], Themes.Best(Base, place.Id, place.Name, group[0].Unit).Select(theme => theme.Id)));
        }

        Assert.Empty(ThemeChecks.Missing(Base));
        Assert.DoesNotContain(Base.Themes.Values, theme => theme.Home is not null);
    }

    [Fact]
    public void Whoever_has_no_words_is_named()
    {
        GameContent content = Marsh(
            """[{ "id": "base:wolf-den", "like": "base:wolf-den", "road": null, "guards": null }, { "id": "base:wolves", "like": "base:wolves", "guards": null }]""",
            """[{ "id": "base:unicorn", "like": "base:unicorn", "cultures": ["base:celtic"] }]""");
        string[] missing = [.. ThemeChecks.Missing(content)];
        Assert.Contains("base:wolf-den: no line for 'guards' if base:wolf comes first, which is base:wolf-den.", missing);
        Assert.DoesNotContain(missing, line => line.Contains("'road'", StringComparison.Ordinal));
        Assert.Contains("base:unicorn: no line of its own for whoever recruits, hires or frees them.", missing);

        // Without any files everybody is missing, each of them once.
        IReadOnlyList<string> all = ThemeChecks.Missing(Wordless);
        Assert.Equal(all.Count, all.Distinct().Count());
        Assert.Contains("base:troll-cave: no line for 'empty' if base:cave-troll comes first.", all);
        Assert.Contains("base:temple: no line for 'guards' if base:bandit comes first.", all);
        Assert.Contains("base:town: no line for 'guards' if base:light-infantry comes first.", all);
        Assert.Contains(all, line => line.StartsWith("base:archer: ", StringComparison.Ordinal));
        Assert.DoesNotContain(all, line => line.StartsWith("base:elf-archer: ", StringComparison.Ordinal) || line.StartsWith("base:captain: ", StringComparison.Ordinal));
    }

    /// <summary>Nobody sets out from a lair with room for one squad, so nobody ever meets those who live there anywhere else.</summary>
    [Fact]
    public void A_lair_that_sends_no_bands_needs_no_words_for_them()
    {
        PlaceDef cave = Base.Places["base:troll-cave"];
        GameContent content = Wordless with { Places = Base.Places.Values.Select(place => place == cave ? cave with { Most = 1 } : place).ToFrozenDictionary(place => place.Id) };
        Assert.Equal(["'empty'", "'guards'", "'lair'", "'road'"], MomentsWithout(Wordless));
        Assert.Equal(["'empty'", "'lair'"], MomentsWithout(content));

        IEnumerable<string> MomentsWithout(GameContent pack) =>
            ThemeChecks.Missing(pack).Where(line => line.StartsWith($"{cave.Id}: ", StringComparison.Ordinal)).Select(line => line.Split(' ')[4]).Distinct().Order(StringComparer.Ordinal);
    }

    [Theory]
    [InlineData("""{ "id": "marsh:x", "name": "X", "places": ["base:nowhere"] }""", "marsh:x: unknown place 'base:nowhere'.")]
    [InlineData("""{ "id": "marsh:x", "name": "X", "units": ["base:nobody"] }""", "marsh:x: unknown unit 'base:nobody'.")]
    [InlineData("""{ "id": "marsh:x", "name": "X", "units": [] }""", "marsh:x: 'units' is empty, so it never fits.")]
    [InlineData("""{ "id": "marsh:x", "name": " " }""", "marsh:x needs a name.")]
    [InlineData("""{ "id": "marsh:x", "name": "The many thieves of Lantern Hall" }""", "marsh:x: the name has 32 letters, and there is room for 24.")]
    [InlineData("""{ "id": "marsh:x", "name": "X", "home": "Lantern Hall", "units": ["base:bandit"] }""", "marsh:x: 'home' needs 'places', which say what kind of place it is.")]
    [InlineData("""{ "id": "marsh:x", "name": "X", "road": [" "] }""", "marsh:x: a line is empty.")]
    [InlineData("""{ "id": "marsh:x", "name": "X", "road": ["One.\nTwo."] }""", "marsh:x: no line can have a line break, as in 'One. Two.'.")]
    [InlineData("""{ "id": "marsh:x", "name": "X", "road": ["A ro\u0308d."] }""", "marsh:x: a letter in 'A ro\u0308d.' and its accent are two signs. Write both as one.")]
    [InlineData("""{ "id": "marsh:x", "name": "Ro\u0308ds" }""", "marsh:x: a letter of the name 'Ro\u0308ds' and its accent are two signs. Write both as one.")]
    public void A_mistake_in_a_theme_has_a_name(string theme, string problem) => Assert.Equal(problem, FailureOf($"[{theme}]", "[]"));

    [Theory]
    [InlineData("""{ "id": "marsh:x", "units": ["base:archer"], "lines": [] }""", "marsh:x needs a line.")]
    [InlineData("""{ "id": "marsh:x", "roles": ["missile"], "units": ["base:archer"], "lines": ["A."] }""", "marsh:x: 'roles' stands alone. Name the units instead.")]
    [InlineData("""{ "id": "marsh:x", "units": ["base:archer"], "races": ["base:gnome"], "lines": ["A."] }""", "marsh:x: unknown race 'base:gnome'.")]
    [InlineData("""{ "id": "marsh:x", "units": ["base:archer"], "cultures": ["base:none"], "lines": ["A."] }""", "marsh:x: unknown culture 'base:none'.")]
    [InlineData("""{ "id": "marsh:x", "units": ["base:archer"], "elements": ["base:none"], "lines": ["A."] }""", "marsh:x: unknown element 'base:none'.")]
    [InlineData("""{ "id": "marsh:x", "grip": "shield", "lines": ["A."] }""", "marsh:x: 'races', 'cultures', 'elements' and 'grip' need 'units', or it would speak for everybody who can be hired there, too.")]
    public void A_mistake_in_the_words_for_a_recruit_has_a_name(string words, string problem) => Assert.Equal(problem, FailureOf("[]", $"[{words}]"));

    [Fact]
    public void A_line_has_to_fit_into_the_panel_of_a_place()
    {
        string longest = new('a', ThemeDef.LongestLine);
        Assert.Equal(longest, Marsh($$"""[{ "id": "marsh:x", "name": "X", "road": ["{{longest}}"] }]""").Themes["marsh:x"].Road![0]);
        Assert.Equal($"marsh:x: '{longest[..30]}...' has 171 letters, and there is room for 170.", FailureOf($$"""[{ "id": "marsh:x", "name": "X", "road": ["{{longest}}a"] }]""", "[]"));
    }

    /// <summary>Words are only words: every world and every turn of the computer is the same with them.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void The_same_game_goes_on_with_and_without_words(int seed)
    {
        MapSettings settings = new(96, Base.ReadyMadeFactions());
        MapFile map = MapGenerator.Generate(Base, settings, (ulong)seed);
        Assert.Equal(JsonSerializer.Serialize(MapGenerator.Generate(Wordless, settings, (ulong)seed)), JsonSerializer.Serialize(map));
        Campaign told = map.StartCampaign(Base, (ulong)seed, humanStart: null);
        Campaign silent = map.StartCampaign(Wordless, (ulong)seed, humanStart: null);
        while (told.State.Turn <= 40 && told.State.Winner is null)
        {
            CampaignAi.PlayTurn(told);
            CampaignAi.PlayTurn(silent);
            Assert.Equal(silent.State.Hash(), told.State.Hash());
        }

        // Only where a player was who is out of the game, nobody knows who they are.
        Assert.All(told.State.Sites.Where(site => told.PlaceOf(site).Kind == PlaceKind.Lair), site => Assert.NotNull(site.Folk));
        Assert.All(silent.State.Sites, site => Assert.Null(site.Folk));
    }

    /// <summary>Whatever becomes of the lair, and also in a save.</summary>
    [Fact]
    public void A_band_stays_who_it_was_when_it_set_out()
    {
        GameContent content = Marsh(TwoAtThePost);
        (Campaign campaign, MapFile map) = WithPosts(content, "base:bandit");
        Site lair = campaign.State.Sites[0];
        Assert.All(campaign.State.Sites, site => Assert.Equal("marsh:lantern-post", site.Folk));
        Army band = BandsOf(campaign).First();
        Assert.Equal(("marsh:lantern-post", "base:bandit"), (band.Folk, band.Squads[0].Unit));

        // Somebody clears the lair, which remembers them. Then others move in.
        lair.Guards.Clear();
        (lair.Owner, lair.EmptyUntil) = (0, 1000);
        Assert.Equal(("Lantern post", "Dark."), Heard(content, lair));
        for (int day = 0; lair.Folk == "marsh:lantern-post"; day++)
        {
            Assert.InRange(day, 0, 40);
            lair.Guards.Clear();
            lair.EmptyUntil = campaign.State.Turn;
            CampaignTests.PlayRound(campaign);
        }

        Assert.Equal((Post, "base:goblin"), (lair.Folk, lair.Guards[0].Unit));
        Assert.Equal(("Lantern post", "Unlit."), Heard(content, band));

        // A band without its first squads is still the same one. Others may have come to where it was.
        band.Squads.Clear();
        band.Squads.Add(Squad.Fresh(content, campaign.State.TakeId(), "base:outlaw-archer", level: 1));
        band.Position = FreeTileNear(campaign, band.Position);
        campaign.State.Armies.Add(band);

        // The game goes on after each of three saves, and every time as it would have gone without them.
        Campaign loaded = campaign;
        for (int time = 0; time < 3; time++)
        {
            loaded = SaveAndLoad(loaded, map, content, older: false);
            Assert.Equal(("Lantern post", "Unlit."), Heard(content, loaded.State.Armies.Single(army => army.Id == band.Id)));
            Assert.Equal(campaign.State.Sites.Select(site => site.Folk), loaded.State.Sites.Select(site => site.Folk));
            Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
            CampaignTests.PlayRound(campaign);
            CampaignTests.PlayRound(loaded);
        }
    }

    /// <summary>Whoever makes a map can put anybody into a lair. Those who set out from there are still who they usually are.</summary>
    [Fact]
    public void A_band_is_not_called_after_strangers_in_its_lair()
    {
        MapFile map = CampaignTests.Map([.. LairsOnTheMap.Select((point, number) => new MapSite($"cave-{number}", "base:troll-cave", "Troll cave", point.X, point.Y, 0, [new SquadSpec("base:wolf")]))]);
        Campaign campaign = map.StartCampaign(Base, 1, humanStart: 0);
        Assert.All(campaign.State.Sites, cave => Assert.Equal("base:wolves", cave.Folk));
        Army band = BandsOf(campaign).First();
        Assert.Equal((null, "base:cave-troll"), (band.Folk, band.Squads[0].Unit));
        Assert.Equal(("Cave trolls", Base.Themes["base:troll-cave"].Road![0]), Heard(Base, band));
    }

    [Theory]
    [InlineData("base:bandit", "marsh:lantern-post")]
    [InlineData("base:goblin", Post)]
    public void Two_themes_in_one_kind_of_lair_never_march_together(string first, string theme)
    {
        (Campaign campaign, _) = WithPosts(Marsh(TwoAtThePost), first);
        Army[] bands = [.. BandsOf(campaign).Take(12)];
        Assert.All(bands, band => Assert.Equal((theme, first), (band.Folk, band.Squads[0].Unit)));

        // Where they are all of one theme, everybody can come who lives in such a place.
        (Campaign usual, _) = WithPosts(Base, first);
        Assert.Equal(["base:bandit", "base:goblin"], BandsOf(usual).Take(24).Select(band => band.Squads[0].Unit).Distinct().Order(StringComparer.Ordinal));
    }

    /// <summary>Chance decides between equals, once, and with dice that nothing else uses.</summary>
    [Fact]
    public void Equals_share_the_lairs()
    {
        GameContent content = Marsh("""[{ "id": "marsh:rivals", "name": "Rivals", "places": ["base:bandit-camp"], "units": ["base:bandit"], "lair": ["Here."] }]""");
        MapFile map = CampaignTests.Map(new MapSite("camp", Camp, "Bandit camp", 20, 20, 0, [new SquadSpec("base:bandit")]));
        string?[] drawn = [.. Enumerable.Range(1, 40).Select(seed => map.StartCampaign(content, (ulong)seed, humanStart: 0).State.Sites[0].Folk)];
        Assert.Equal([Camp, "marsh:rivals"], drawn.Distinct().Order(StringComparer.Ordinal));
        Assert.InRange(drawn.Count(folk => folk == Camp), 10, 30);
    }

    /// <summary>Whoever takes a village from a player speaks there. Whoever comes after a player does not know them any more.</summary>
    [Fact]
    public void A_band_of_every_lair_has_a_word_in_a_village()
    {
        foreach (PlaceDef place in Base.Places.Values.Where(place => place.Kind == PlaceKind.Lair))
        {
            Campaign campaign = CampaignTests.Start(CampaignTests.Map(new MapSite("village", "base:village", "Village", 20, 20, 0, [])));
            Site village = campaign.State.Sites[0];
            village.Owner = 0;
            campaign.State.Armies.Add(BandIn(campaign, place.Id, [.. place.Guards.Select(squad => squad.Unit)], new GridPoint(22, 20)));
            PlayTheWild(campaign);
            Assert.Equal((Player.Nobody, place.Id), (village.Owner, village.Folk));
            Assert.Equal((Base.Themes[place.Id].Name, Base.Themes[place.Id].Guards![0]), Heard(Base, village));

            // The player comes back, and later nobody holds it but the guards of that player.
            village.Guards.Clear();
            campaign.State.Armies[0].Position = new GridPoint(19, 20);
            Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, village.Position)).IsDone);
            Assert.Equal((0, null), (village.Owner, village.Folk));
            village.Owner = Player.Nobody;
            village.Guards.Add(Squad.Fresh(Base, campaign.State.TakeId(), "base:elf-light-infantry", level: 1));
            Assert.Equal("base:townsfolk", Themes.Of(Base, village)?.Id);
        }
    }

    /// <summary>Saves from before this know nothing of themes, and a pack can be gone.</summary>
    [Fact]
    public void Everybody_has_words_in_an_older_save_and_when_a_pack_is_gone()
    {
        MapFile map = MapGenerator.Generate(Base, new MapSettings(96, Base.ReadyMadeFactions()), seed: 1);
        Campaign campaign = map.StartCampaign(Base, 1, humanStart: 0);
        campaign.State.Armies.Add(BandIn(campaign, "base:wolf-den", ["base:wolf"], FreeTileNear(campaign, campaign.State.Starts[1])));
        Campaign older = SaveAndLoad(campaign, map, Base, older: true);
        Assert.Equal(campaign.State.Hash(), older.State.Hash());
        Assert.All(older.State.Sites, site => Assert.Null(site.Folk));
        Assert.All(older.State.Sites.Zip(campaign.State.Sites), site => Assert.Equal(Heard(Base, site.Second), Heard(Base, site.First)));
        Assert.Contains(older.State.Sites, site => Heard(Base, site).Line.Length > 0);

        // Without its lair it is one of many.
        Assert.Equal(("Wolves", Base.Themes["base:wolves"].Road![0]), Heard(Base, older.State.Armies[^1]));

        campaign.State.Sites.ForEach(site => site.Folk = "marsh:gone");
        Campaign without = SaveAndLoad(campaign, map, Base, older: false);
        Assert.All(without.State.Sites.Zip(older.State.Sites), site => Assert.Equal(Heard(Base, site.Second), Heard(Base, site.First)));
    }

    /// <summary>The view of a player has other dice than the game, so that it tells nothing. Still it has to say the same.</summary>
    [Fact]
    public void A_player_hears_the_same_as_the_truth()
    {
        GameContent content = Base with
        {
            Themes = Base.Themes.Values.Select(theme => theme with { Lair = Many(theme.Lair), Empty = Many(theme.Empty), Road = Many(theme.Road), Guards = Many(theme.Guards) }).ToFrozenDictionary(theme => theme.Id),
        };
        HashSet<char> heard = [];
        for (ulong seed = 1; seed <= 6; seed++)
        {
            Campaign campaign = MapGenerator.Generate(content, new MapSettings(96, content.ReadyMadeFactions()), seed).StartCampaign(content, seed, humanStart: 0);
            campaign.State.Armies.Add(BandIn(campaign, "base:ogre-den", ["base:ogre", "base:goblin"], FreeTileNear(campaign, campaign.State.Starts[0])));
            PlayerView view = campaign.ViewOf(0);
            Assert.NotEqual(campaign.State.Seed, view.State.Seed);
            Assert.All(view.State.Sites, site => Assert.Equal(Heard(content, campaign.State.Sites.Single(real => real.Id == site.Id)), Heard(content, site)));
            Assert.Equal(Heard(content, campaign.State.Armies[^1]), Heard(content, view.State.Armies.Single(army => army.Owner == Player.Nobody)));
            heard.UnionWith(view.State.Sites.Select(site => Heard(content, site).Line).Where(line => line.Length > 0).Select(line => line[^1]));
        }

        Assert.Equal(3, heard.Count);

        static string[]? Many(IReadOnlyList<string>? lines) => lines is null ? null : [lines[0], $"{lines[0]}!", $"{lines[0]}?"];
    }

    /// <summary>The farthest lair that its people hold from the beginning, and nothing else about the world is different.</summary>
    [Fact]
    public void A_home_is_there_at_most_once()
    {
        GameContent content = Marsh(OnThePage("themes.json"));
        MapSettings settings = new(96, Base.ReadyMadeFactions());
        int homes = 0;
        for (ulong seed = 0; seed < 12; seed++)
        {
            MapFile usual = MapGenerator.Generate(Base, settings, seed);
            MapFile map = MapGenerator.Generate(content, settings, seed);
            Assert.Equal(JsonSerializer.Serialize(usual), JsonSerializer.Serialize(map with { Sites = [.. map.Sites.Select(site => site.Name == "Lantern Hall" ? site with { Name = Base.Places[site.Place].Name } : site)] }));
            MapSite[] camps = [.. usual.Sites.Where(site => site.Place == Camp && site.Guards is [{ Unit: "base:bandit" }, ..])];
            MapSite[] named = [.. map.Sites.Where(site => site.Name == "Lantern Hall")];
            Assert.Equal(Math.Min(1, camps.Length), named.Length);
            homes += named.Length;
            if (named is [var home])
            {
                Torus grid = new(settings.Size, settings.Size);
                Assert.Equal(camps.Max(DistanceToTheClosest), DistanceToTheClosest(home));
                Campaign campaign = map.StartCampaign(content, seed, humanStart: 0);
                Assert.Equal(home.Id, Assert.Single(campaign.State.Sites, site => site.Folk == Hall).Id);

                int DistanceToTheClosest(MapSite site) => map.Starts.Min(start => grid.Distance(new GridPoint(start.X, start.Y), new GridPoint(site.X, site.Y)));
            }
        }

        Assert.InRange(homes, 1, 12);
    }

    private static FactionDef Celts => Base.ReadyMadeFactions()[0] with { Culture = "base:celtic" };

    /// <summary>What a player reads of somebody. Both are empty if there is nothing to read.</summary>
    private static (string Name, string Line) Heard(GameContent content, Site site) => (Themes.Of(content, site)?.Name ?? string.Empty, Themes.LineAt(content, site));

    private static (string Name, string Line) Heard(GameContent content, Army band) => (Themes.Of(content, band)?.Name ?? string.Empty, Themes.LineOf(content, band));

    private static Site At(string place, string name, params string[] units) => new()
    {
        Id = "site",
        Place = place,
        Name = name,
        Position = default,
        Guards = [.. units.Select((unit, number) => Squad.Fresh(Base, number + 1, unit, level: 1))],
    };

    private static Army Band(string? folk, params string[] units) => new()
    {
        Id = 1,
        Owner = Player.Nobody,
        Position = default,
        Folk = folk,
        Squads = [.. units.Select((unit, number) => Squad.Fresh(Base, number + 1, unit, level: 1))],
    };

    /// <summary>One that has numbers of its own, so that the game can be saved.</summary>
    private static Army BandIn(Campaign campaign, string folk, string[] units, GridPoint position) => new()
    {
        Id = campaign.State.TakeId(),
        Owner = Player.Nobody,
        Position = position,
        Folk = folk,
        Squads = [.. units.Select(unit => Squad.Fresh(Base, campaign.State.TakeId(), unit, level: 1))],
    };

    private static GridPoint FreeTileNear(Campaign campaign, GridPoint point) => campaign.Map.Grid.TilesWithin(point, 3 * Torus.StraightStep)
        .First(tile => campaign.Map.TerrainAt(tile).IsPassable && campaign.ArmyAt(tile) is null && campaign.SiteAt(tile) is null);

    /// <summary>Two lairs near each start in which these creatures live.</summary>
    private static (Campaign Campaign, MapFile Map) WithPosts(GameContent content, string first)
    {
        IReadOnlyList<SquadSpec> group = content.Places[Post].Groups.First(group => group[0].Unit == first);
        MapFile map = CampaignTests.Map([.. LairsOnTheMap.Select((point, number) => new MapSite($"post-{number}", Post, "Outlaw post", point.X, point.Y, 0, group))]);
        return (map.StartCampaign(content, 1, humanStart: 0), map);
    }

    /// <summary>One band after the other sets out. Each is gone when the next one comes.</summary>
    private static IEnumerable<Army> BandsOf(Campaign campaign)
    {
        campaign.State.Turn = Math.Max(campaign.State.Turn, 60);
        for (int turn = 0; turn < 600; turn++)
        {
            CampaignTests.PlayRound(campaign);
            foreach (Army band in campaign.State.Armies.Where(army => army.Owner == Player.Nobody).ToArray())
            {
                campaign.State.Armies.Remove(band);
                yield return band;
            }
        }
    }

    private static void PlayTheWild(Campaign campaign)
    {
        while (campaign.State.ActivePlayer != Player.Nobody)
        {
            campaign.Execute(new EndTurn());
        }

        CampaignAi.PlayTurn(campaign);
    }

    /// <param name="older">Whether the save is from before anybody remembered a theme.</param>
    private Campaign SaveAndLoad(Campaign campaign, MapFile map, GameContent content, bool older)
    {
        string file = Path.Combine(_folder, "game.save.json");
        SaveFile.Write(file, map, campaign.State);
        if (older)
        {
            JsonNode save = JsonNode.Parse(File.ReadAllText(file))!;
            Assert.True(Forget(save) > 1);
            File.WriteAllText(file, save.ToJsonString());
        }

        return SaveFile.Load(file, content).Campaign;

        static int Forget(JsonNode? node) => node switch
        {
            JsonObject fields => (fields.Remove("folk") ? 1 : 0) + fields.Sum(field => Forget(field.Value)),
            JsonArray entries => entries.Sum(Forget),
            _ => 0,
        };
    }

    /// <summary>Whoever copies a file from the page gets what these tests play with.</summary>
    private static string OnThePage(string file)
    {
        string page = File.ReadAllText(Path.Combine(Folders.Pages, "procedures", "make-a-pack.md")).ReplaceLineEndings("\n");
        string part = page.Split("### Words for whom one meets")[1].Split("\n### ")[0];
        return part.Split($"`{file}`")[1].Split("```json\n")[1].Split("```")[0];
    }

    private GameContent Marsh(string themes = "[]", string recruits = "[]")
    {
        File.WriteAllText(Path.Combine(_folder, "themes.json"), themes);
        File.WriteAllText(Path.Combine(_folder, "recruits.json"), recruits);

        // The race of the pack is only there for whoever needs it. Otherwise other peoples would begin the random worlds.
        return MarshPack.Load(_folder, recruits.Contains(MarshPack.Reedfolk, StringComparison.Ordinal) ? MarshPack.Reedlings : string.Empty);
    }

    private string FailureOf(string themes, string recruits) => Assert.Throws<ContentException>(() => Marsh(themes, recruits)).Message;
}
