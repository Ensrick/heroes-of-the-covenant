using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>
/// A pack can let one race join another. Then nobody is of the old one any more, but every game, map and choice from before goes on. The
/// rules are in docs/design/factions.md. In these tests four peoples of the marsh have become two.
/// </summary>
public sealed class JoinedRaceTests : IDisposable
{
    private const string Reed = MarshPack.Reedfolk;
    private const string Bell = MarshPack.Bellfolk;
    private const string Mud = MarshPack.Mudfolk;
    private const string Stilt = MarshPack.Stiltfolk;
    private const string Shore = MarshPack.Shorefolk;
    private const string Human = "base:human";
    private const string Dwarf = "base:dwarf";
    private const string Captain = "base:captain";
    private const string AirEarth = "base:air-earth";
    private const string LifeWater = "base:life-water";

    private static readonly GameContent Base = ContentLoader.Load(Folders.BaseContent);

    /// <summary>A people of the Belltowers. The old word in their name is theirs, so it stays.</summary>
    private static readonly FactionDef Bells = Base.Factions["base:order"] with
    {
        Id = "test:bells",
        Name = "Bellfounder Court",
        Faith = AirEarth,
        Culture = MarshPack.Belltowers,
        Races = [Bell, Human, Dwarf],
    };

    private static readonly FactionDef Reeds = Bells with { Id = "test:reeds", Name = "Heron", Color = "18b8a6", Faith = LifeWater, Culture = MarshPack.Delta, Races = [Reed, Mud, Stilt] };

    private static readonly MapEvent Help = new(
        "help", "Help", 24, 10, new EventCause(Player: 1, Turn: 4),
        new EventEffect("They come.", Troops: [new SquadSpec($"{Mud}-archer"), new SquadSpec($"{Bell}-archer", 2)], Creatures: [new SquadSpec($"{Bell}-light-infantry")]));

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("""{ "id": "marsh:reedfolk", "name": "Reedling", "joined": "marsh:lost" }""", "marsh:reedfolk: joined names an unknown race, 'marsh:lost'.")]
    [InlineData("""{ "id": "marsh:reedfolk", "name": "Reedling", "joined": "marsh:reedfolk" }""", "marsh:reedfolk: joined names the race itself.")]
    [InlineData(
        """{ "id": "marsh:reedfolk", "name": "Reedling", "joined": "marsh:bellfolk" }, { "id": "marsh:bellfolk", "name": "Bellfounder", "joined": "marsh:shorefolk" }""",
        "marsh:reedfolk: joined has to name a race that is still there, and 'marsh:bellfolk' has joined 'marsh:shorefolk'.")]
    [InlineData(
        """{ "id": "marsh:reedfolk", "name": "Reedling", "joined": "marsh:shorefolk", "learning": 9000 }""",
        "marsh:reedfolk: a race that has joined another has nothing but an id and a name, so leave out learning.")]
    [InlineData(
        """{ "id": "marsh:reedfolk", "name": "Reedling", "joined": "marsh:shorefolk", "learning": 9000, "gift": { "attack": 100, "worth": 100 } }""",
        "marsh:reedfolk: a race that has joined another has nothing but an id and a name, so leave out gift and learning.")]
    [InlineData(
        """
        {
          "id": "marsh:reedfolk", "name": "Reedling", "joined": "marsh:shorefolk", "learning": 9000, "gift": { "attack": 100, "worth": 100 }, "resistance": {},
          "kinds": [], "types": [], "branch": { "of": "base:elf" }, "weapons": { "blows": [["spear"], ["sword"]], "shot": "bow", "throw": "javelin" }, "deeper": [],
          "traits": { "adjective": "Reed", "health": 9000, "blow": 9500, "interval": 8500, "shot": 10000, "range": 10500, "accuracy": 10500 }
        }
        """,
        "marsh:reedfolk: a race that has joined another has nothing but an id and a name, so leave out traits, deeper, weapons, branch, types, kinds, resistance, gift and learning.")]
    public void Mistakes_are_named(string joined, string expected) =>
        Assert.Equal([expected], Assert.Throws<ContentException>(() => After(joined)).Problems);

    /// <summary>What a pack says about its own world has to be right, so nothing there can still name an old race. And somebody has to be the plain people.</summary>
    [Fact]
    public void Everything_else_in_a_pack_stays_strict()
    {
        const string NoPlainPeople = "races: exactly one race has no traits. Its troops are those in the unit files.";
        Assert.Contains(NoPlainPeople, Problems(() => After("""{ "id": "base:human", "name": "Human", "joined": "base:dwarf" }""")));
        Assert.Contains(NoPlainPeople, Problems(() => After($$"""{{MarshPack.Joined}}, { "id": "marsh:lampfolk", "like": "marsh:bellfolk", "name": "Lamplighter" }""")));
        Assert.Contains(
            "marsh:lampfolk: branch.of names an unknown race, 'marsh:reedfolk'.",
            Problems(() => After($$"""{{MarshPack.Joined}}, { "id": "marsh:lampfolk", "like": "marsh:shorefolk", "name": "Lamplighter", "branch": { "of": "marsh:reedfolk", "cultures": ["marsh:delta"] } }""")));
        Assert.Contains("marsh:fen: unknown race 'marsh:reedfolk'.", Problems(() => MarshPack.Load(
            Folder("fen"), $"{MarshPack.Shorelings}, {MarshPack.Stilters}, {MarshPack.Joined}", cultures: $$"""{{MarshPack.Cultures}}, { "id": "marsh:fen", "name": "Fen", "races": ["base:human", "marsh:reedfolk"] }""")));

        static IReadOnlyList<string> Problems(Action load) => Assert.Throws<ContentException>(load).Problems;
    }

    /// <summary>Whoever lists, counts, prices or draws races need not know that anybody has joined another one.</summary>
    [Fact]
    public void Nobody_counts_a_race_that_has_joined_another()
    {
        GameContent content = After();
        GameContent without = MarshPack.Load(Folder("without"), $"{MarshPack.Shorelings}, {MarshPack.Stilters}", cultures: MarshPack.Cultures);
        Assert.Equal([Bell, Mud, Reed], content.JoinedRaces.Keys.Order(StringComparer.Ordinal));
        Assert.Empty(without.JoinedRaces);
        Assert.Equal((Shore, Shore, Stilt, Shore, "marsh:lost"), (content.RaceNow(Reed), content.RaceNow(Bell), content.RaceNow(Mud), content.RaceNow(Shore), content.RaceNow("marsh:lost")));
        AssertSame(all => all.Races.Keys.Order(StringComparer.Ordinal));
        AssertSame(all => all.Units.Keys.Order(StringComparer.Ordinal));
        AssertSame(all => all.Families());
        AssertSame(all => all.Cultures.Values.SelectMany(culture => all.Faiths.Values, (culture, faith) => $"{culture.Id} {faith.Id}: {string.Join(' ', all.RacesFor(faith, culture))}").Order(StringComparer.Ordinal));
        AssertSame(Offers.Lines);
        AssertSame(all => EveryPeople.Of(all).Select(people => people.ToString()));
        AssertSame(all => ContentNames.Of(all).Select(named => $"{named.Id}: {named.Name}"));
        AssertSame(all => Enumerable.Range(0, 200).SelectMany(seed => Factions.ForGame(all, 3, (ulong)seed)).Select(faction => $"{faction.Name} {faction.Faith} {faction.Culture} {string.Join(' ', faction.Races)}"));

        void AssertSame(Func<GameContent, IEnumerable<string>> told)
        {
            string[] lines = [.. told(content)];
            Assert.NotEmpty(lines);
            Assert.Equal(told(without), lines);
            Assert.DoesNotContain(lines, line => ((string[])[Reed, Bell, Mud]).Any(race => line.Contains(race, StringComparison.Ordinal)));
        }
    }

    [Fact]
    public void A_later_pack_can_bring_it_back_and_another_one_can_take_it_away()
    {
        string marsh = Pack("marsh", $"{MarshPack.Shorelings}, {MarshPack.Stilters}, {MarshPack.Joined}", MarshPack.Cultures);
        GameContent back = ContentLoader.Load(Folders.BaseContent, marsh, Pack("later", MarshPack.Mudlings));
        Assert.Equal([Bell, Reed], back.JoinedRaces.Keys.Order(StringComparer.Ordinal));
        Assert.Contains(Mud, back.Races.Keys);
        Assert.Contains($"{Mud}-archer", back.Units.Keys);

        string first = Pack("first", $"{MarshPack.Reedlings}, {MarshPack.Mudlings}, {MarshPack.Stilters}, {MarshPack.Bellfounders}", MarshPack.Cultures);
        GameContent gone = ContentLoader.Load(Folders.BaseContent, first, Pack("second", $"{MarshPack.Shorelings}, {MarshPack.Joined}"));
        Assert.Equal(After().Units.Keys.Order(StringComparer.Ordinal), gone.Units.Keys.Order(StringComparer.Ordinal));
    }

    /// <summary>It is a choice, like one that somebody remembers, and can stand in a pack that is older than this.</summary>
    [Fact]
    public void A_ready_made_faction_follows()
    {
        GameContent content = After(factions: $$"""
            { "id": "marsh:court", "name": "Court", "color": "406080", "faith": "{{LifeWater}}", "culture": "marsh:delta", "races": ["marsh:reedfolk", "marsh:mudfolk", "base:human"] }
            """);
        Assert.Equal((IEnumerable<string>)[Shore, Stilt, Human], content.Factions["marsh:court"].Races);
        Assert.Equal((IEnumerable<string>)[Shore, Stilt, Human], content.ReadyMadeFactions().Single(faction => faction.Id == "marsh:court").Races);
        Assert.Same(Bells, Base.PeopleNow(Bells));
    }

    /// <summary>Everybody goes on as who they are now: players, armies, guards, those on their way, and whatever somebody remembers. Nothing else about them changes.</summary>
    [Fact]
    public void A_game_from_before_goes_on()
    {
        (MapFile map, Campaign begun) = Crowded(Before());
        (Squad Squad, bool Serves)[] old = [.. Everybody(begun.State)];
        Assert.All((string[])[Reed, Bell, Mud], race => Assert.Equal(2, old.Where(one => one.Squad.Unit.StartsWith(race, StringComparison.Ordinal)).Select(one => one.Serves).Distinct().Count()));

        GameContent content = After();
        CampaignState state = Load(map, begun, content).State;
        FactionDef people = state.Players[0].Faction;
        Assert.Equal((Bells.Id, Bells.Name, Bells.Color, Bells.Faith, Bells.Culture, Bells.Grip), (people.Id, people.Name, people.Color, people.Faith, people.Culture, people.Grip));
        Assert.Equal((IEnumerable<string>)[Shore, Human, Dwarf], people.Races);
        Assert.Equal((IEnumerable<string>)[Shore, Stilt, Stilt], state.Players[1].Faction.Races);
        Assert.Equal(people.Races, state.Sites[0].People!.Races);
        Assert.Equal(state.Players[1].Faction.Races, state.Sites[2].People!.Races);
        Assert.Equal(state.Players[1].Faction.Races, Assert.Single(state.Players[0].Knowledge.Sites).Site.People!.Races);

        Assert.Equal(old.Select(one => Told(one.Squad, Now(one.Squad.Unit, one.Serves))), Everybody(state).Select(one => Told(one.Squad, one.Squad.Unit)));
        Assert.Equal([$"{Shore}-archer-reed", $"{Shore}-archer-bell", $"{Stilt}-light-infantry-low"], state.Journeys.Select(journey => journey.Guard));
        EventEffect then = Assert.Single(state.Events).Then;
        Assert.Equal((IEnumerable<SquadSpec>)[new SquadSpec($"{Stilt}-archer-low"), new SquadSpec($"{Shore}-archer-bell", 2)], then.Troops!);
        Assert.Equal((IEnumerable<SquadSpec>)[new SquadSpec($"{Shore}-light-infantry")], then.Creatures!);
        Assert.All(Everybody(state), one => Assert.InRange(one.Squad.FigureHealth.Count, 1, content.Units[one.Squad.Unit].Figures));

        // A story keeps its words, but nobody has an old id any more.
        ChronicleEntry story = Assert.Single(state.Players[0].Chronicle.Entries, entry => entry.Kind == ChronicleKind.CaptiveFreed);
        Assert.Equal(("Reed Archer", $"{Shore}-archer"), (Assert.Single(story.Units!), Assert.Single(story.Ids!)));

        static string Told(Squad squad, string unit) =>
            $"{squad.Id} {unit}, level {squad.Level}, {squad.Experience}, {squad.Movement}, {squad.Mana}, {squad.Faith}, {squad.Kit}";
    }

    /// <summary>They fight, recruit, heal and learn like everybody else, and no file knows an old race any more.</summary>
    [Fact]
    public void Opening_it_twice_changes_nothing()
    {
        (MapFile map, Campaign begun) = Crowded(Before());
        GameContent content = After();
        string file = Write(map, begun);
        Assert.Contains(Reed, File.ReadAllText(file), StringComparison.Ordinal);
        (MapFile land, Campaign once) = SaveFile.Load(file, content);
        file = Write(land, once);
        AssertNobodyIsOld();
        (MapFile same, Campaign twice) = SaveFile.Load(file, content);
        Assert.Equal(land.ToJson(), same.ToJson());
        Assert.Same(same, same.JoinRaces(content));
        Assert.Equal(once.State.Hash(), twice.State.Hash());

        PlayUntil(once, turn: 11);
        PlayUntil(twice, turn: 11);
        Assert.Equal(once.State.Hash(), twice.State.Hash());
        Assert.All(Everybody(once.State), one => Assert.Contains(one.Squad.Unit, content.Units.Keys));
        file = Write(land, once);
        AssertNobodyIsOld();

        void AssertNobodyIsOld()
        {
            string json = File.ReadAllText(file);
            Assert.All(content.JoinedRaces.Keys, race => Assert.DoesNotContain(race, json, StringComparison.Ordinal));
        }
    }

    /// <summary>Bands, travellers and the guards of wild places follow nobody, so no form of theirs could.</summary>
    [Fact]
    public void Whoever_serves_nobody_gets_the_usual_version()
    {
        (MapFile map, Campaign begun) = Crowded(Before());
        CampaignState state = Load(map, begun, After()).State;
        Assert.Equal([$"{Shore}-skirmisher", $"{Shore}-heavy-infantry"], state.Armies[^1].Squads.Select(squad => squad.Unit));
        Assert.Equal([$"{Stilt}-heavy-infantry", $"{Shore}-light-infantry"], state.Travellers.First(traveller => traveller.Kind == TravellerKind.Mercenaries).Squads.Select(squad => squad.Unit));
        Assert.Contains($"{Shore}-heavy-infantry", state.Sites[4].Guards.Select(guard => guard.Unit));
    }

    /// <summary>
    /// Guards are always of the people of their town. Whoever was recruited there remembers its faith if it is not that of the ruler. If it
    /// is the same and the ruler has that race too, nobody can tell them from the ruler's own, and they get the form of the ruler.
    /// </summary>
    [Theory]
    [InlineData("base:earth-fire", Bell, "-bell")]
    [InlineData(AirEarth, Human, "-bell")]
    [InlineData(AirEarth, Bell, "")]
    public void Recruits_of_a_captured_town_keep_the_form_of_that_town(string faith, string leading, string form)
    {
        MapFile map = World(Bells with { Culture = "base:norse", Races = [leading, leading, Human] }, Bells with { Id = "test:others", Name = "Others", Color = "18b8a6", Faith = faith });
        Campaign campaign = map.StartCampaign(Before(), 1, humanStart: 0);
        CampaignState state = campaign.State;
        Site town = state.Sites[1];
        state.Armies[1].Position = new GridPoint(30, 12);
        town.Owner = 0;
        campaign.GiveGold(0, 10_000);
        Assert.True(campaign.Execute(new RecruitSquad(town.Id, $"{Bell}-light-infantry")).IsDone);

        // Like recruits, guards of a town with another faith than its ruler remember that.
        Squad[] guards = [.. town.Guards];
        town.Guards.Clear();
        town.Guards.AddRange(guards.Select(guard => Squad.Fresh(campaign.Content, guard.Id, guard.Unit, guard.Level, faith == AirEarth ? null : faith)));
        Assert.Contains(town.Guards, guard => guard.Unit.StartsWith(Bell, StringComparison.Ordinal));

        state = Load(map, campaign, After()).State;
        Assert.Equal($"{Shore}-light-infantry{form}", state.Armies.Single(army => army.Position == town.Position).Squads[0].Unit);
        Assert.DoesNotContain(state.Sites[1].Guards, guard => guard.Unit.StartsWith(Shore, StringComparison.Ordinal) != guard.Unit.EndsWith("-bell", StringComparison.Ordinal));
        Assert.Equal(leading == Bell ? $"{Shore}-heavy-infantry" : "base:heavy-infantry", state.Armies[0].Squads[2].Unit);
    }

    /// <summary>
    /// Those who defend their homes follow like guards: in a capital, in a town of nobody, and in one with another faith than its ruler. They
    /// are who should stand there today, so nobody else stands up beside them. In a game from before anybody did that, the people of today do.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Those_who_defend_their_homes_follow(bool isFromBefore)
    {
        MapFile map = World(Bells, Reeds);
        Campaign campaign = map.StartCampaign(Before(), 1, humanStart: 0);
        Site captured = campaign.State.Sites[1];
        campaign.State.Armies[1].Position = new GridPoint(30, 12);
        captured.Owner = 0;
        captured.Home.Clear();
        captured.HomeBack = null;
        campaign.CallUpHomes();
        Site[] homes = [.. campaign.State.Sites.Where(site => site.Home.Count > 0)];
        Assert.Equal(["home-0", "home-1", "town"], homes.Select(site => site.Id));
        Assert.Equal((Player.Nobody, 0), (homes[2].Owner, homes[1].Owner));
        Assert.All(homes, site => Assert.All(site.Home, squad => Assert.StartsWith(site.People!.LeadingRace, squad.Unit, StringComparison.Ordinal)));
        Assert.All(captured.Home, squad => Assert.Equal(LifeWater, squad.Faith));
        string[] old = [.. homes.SelectMany(site => site.Home, (site, squad) => $"{site.Id} {(isFromBefore ? "new" : squad.Id)} {Now(squad.Unit, serves: true)} {squad.Level} {squad.Faith}")];
        if (isFromBefore)
        {
            campaign.State.Sites.ForEach(site =>
            {
                site.Home.Clear();
                site.HomeBack = null;
            });
        }

        Campaign loaded = Load(map, campaign, After());
        homes = [.. loaded.State.Sites.Where(site => site.Home.Count > 0)];
        Assert.Equal(old, homes.SelectMany(site => site.Home, (site, squad) => $"{site.Id} {(isFromBefore ? "new" : squad.Id)} {squad.Unit} {squad.Level} {squad.Faith}"));
        Assert.All(homes, site => Assert.Equal(loaded.HomeOf(site), site.Home.Select(squad => squad.Unit)));
        Assert.All(homes, site => Assert.Empty(loaded.MissingAt(site)));
        Assert.All(homes.SelectMany(site => site.Home), squad => Assert.InRange(squad.FigureHealth.Count, 1, loaded.Content.Units[squad.Unit].Figures));
    }

    /// <summary>
    /// People of the old race can live where nobody can pick the new one. A game that runs goes on with it all the same, also if the culture
    /// never had it. Whoever begins a new one there gets the race that has its place, on a map, from a ready-made faction and by their choice.
    /// </summary>
    [Fact]
    public void Where_nobody_can_pick_the_new_race_only_a_game_that_runs_has_it()
    {
        FactionDef celts = Reeds with { Culture = "base:celtic", Races = [Reed, Dwarf, Mud] };
        MapFile map = World(Bells, celts);
        Assert.Empty(map.Check(Before()));
        Campaign loaded = Load(map, map.StartCampaign(Before(), 1, humanStart: 0), After());
        Assert.Equal((IEnumerable<string>)[Shore, Dwarf, Stilt], loaded.State.Players[1].Faction.Races);
        PlayUntil(loaded, turn: 4);
        Assert.Equal(4, loaded.State.Turn);

        GameContent content = After(factions: $$"""
            { "id": "marsh:celts", "name": "Celts", "color": "406080", "faith": "{{LifeWater}}", "culture": "base:celtic", "races": ["{{Reed}}", "base:human", "{{Mud}}"] }
            """);
        Assert.Equal((IEnumerable<string>)["base:elf", Human, Dwarf], content.Factions["marsh:celts"].Races);
        string file = map.Write(Path.Combine(_folder, "celts.map.json"));
        Assert.Equal((IEnumerable<string>)["base:elf", Dwarf, Dwarf], MapFile.Load(file, content).Starts[1].Faction.Races);
        Assert.Equal((IEnumerable<string>)["base:elf", Dwarf, Dwarf], FactionWish.Recall(content, FactionWish.For(Base, celts).ToString()).Races);

        // The Fenfolk are a race of their own, which only one culture has.
        const string Fen = "marsh:fenfolk";
        string joined = MarshPack.Joined.Replace($"\"name\": \"Reedling\", \"joined\": \"{Shore}\"", $"\"name\": \"Reedling\", \"joined\": \"{Fen}\"", StringComparison.Ordinal);
        content = MarshPack.Load(
            Folder("fens"), $$"""{{MarshPack.Shorelings}}, {{MarshPack.Stilters}}, {{joined}}, { "id": "{{Fen}}", "like": "{{Shore}}", "name": "Fenling" }""",
            cultures: $$"""{{MarshPack.Cultures}}, { "id": "marsh:fen", "name": "Fen", "races": ["base:human", "{{Fen}}"] }""");
        Assert.Equal((IEnumerable<string>)[Fen, Dwarf, Stilt], Load(map, map.StartCampaign(Before(), 1, humanStart: 0), content).State.Players[1].Faction.Races);
    }

    /// <summary>
    /// Nobody knows any more what an unhurt squad of the old race was, so the health of the whole squad stays, as far as there is room for
    /// it. Six Stilters have 1,208 each where two Mudlings had 3,105, and four of heavy infantry have 4,253 where five had 3,240.
    /// </summary>
    [Theory]
    [InlineData($"{Mud}-light-infantry", 1, "3105 3105", "1208 1208 1208 1208 1208 170")]
    [InlineData($"{Mud}-light-infantry", 5, "4347 4347", "1691 1691 1691 1691 1691 239")]
    [InlineData($"{Mud}-light-infantry", 1, "2000", "1208 792")]
    [InlineData($"{Mud}-heavy-infantry", 1, "3240 3240 3240 3240 3240", "4253 4253 4253 3441")]
    [InlineData($"{Mud}-heavy-infantry", 1, "1000 1000 1000 1000 1000", "2000 1000 1000 1000")]
    [InlineData($"{Reed}-archer", 1, "1080 1080 1080 1080 1080", "1080 1080 1080 1080 1080")]
    [InlineData($"{Bell}-light-infantry", 1, "1093 1093 1093 1093 1093 1093", "1058 1058 1058 1058 1058 1058")]
    [InlineData($"{Bell}-light-infantry", 1, "1093 40", "1058 75")]
    public void Health_stays_as_far_as_there_is_room(string unit, int level, string before, string expected)
    {
        GameContent content = Before();
        MapFile map = World(Bells, Reeds);
        Campaign campaign = map.StartCampaign(content, 1, humanStart: 0);
        Squad squad = Squad.Fresh(content, campaign.State.TakeId(), unit, level);
        int[] health = [.. before.Split(' ').Select(int.Parse)];
        Assert.All(health, figure => Assert.InRange(figure, 1, squad.FigureHealth[0]));
        squad.FigureHealth.Clear();
        squad.FigureHealth.AddRange(health);
        campaign.State.Armies[unit.StartsWith(Bell, StringComparison.Ordinal) ? 0 : 1].Squads.Add(squad);

        Squad now = Everybody(Load(map, campaign, After()).State).Single(one => one.Squad.Id == squad.Id).Squad;
        Assert.Equal(expected, string.Join(' ', now.FigureHealth));
        Assert.True(now.FigureHealth.Sum() <= health.Sum(), "nobody is healed for nothing");
    }

    /// <summary>One of them had been as strong as sixteen are now. That is no damaged file.</summary>
    [Fact]
    public void Somebody_who_was_as_strong_as_a_whole_squad_becomes_one()
    {
        const string Two = "\"figures\": 2, \"health\": 27000";
        const string Strong = "\"health\": 10500";
        Assert.Contains(Two, MarshPack.Mudlings, StringComparison.Ordinal);
        Assert.Contains(Strong, MarshPack.Stilters, StringComparison.Ordinal);
        GameContent before = MarshPack.Load(
            Folder("before"), $"{MarshPack.Reedlings}, {MarshPack.Mudlings.Replace(Two, "\"figures\": 1, \"health\": 80000", StringComparison.Ordinal)}, {MarshPack.Stilters}, {MarshPack.Bellfounders}", cultures: MarshPack.Cultures);
        GameContent after = MarshPack.Load(
            Folder("after"), $"{MarshPack.Shorelings}, {MarshPack.Stilters.Replace(Strong, "\"health\": 5000", StringComparison.Ordinal)}, {MarshPack.Joined}", cultures: MarshPack.Cultures);
        MapFile map = World(Bells, Reeds);
        Campaign campaign = map.StartCampaign(before, 1, humanStart: 0);
        Squad squad = Squad.Fresh(before, campaign.State.TakeId(), $"{Mud}-light-infantry", level: 1);
        Assert.Equal([9200], squad.FigureHealth);
        campaign.State.Armies[1].Squads.Add(squad);
        Assert.Equal([575, 575, 575, 575, 575, 575], Load(map, campaign, after).State.Armies[1].Squads[^1].FigureHealth);
    }

    /// <summary>
    /// A pack can also make its troops weaker, and then nobody has joined anybody. Whoever has more health than a rested one of today loses
    /// what is too much, wherever they are. It heals nobody else, and everybody who has less stays as they are.
    /// </summary>
    [Fact]
    public void Nobody_keeps_more_health_than_a_rested_one_has()
    {
        GameContent before = Before();
        (MapFile map, Campaign begun) = Crowded(before);
        List<int> hurt = begun.State.Armies[0].Squads.Single(squad => squad.Unit == $"{Reed}-archer").FigureHealth;
        (hurt[1], hurt[3]) = (40, 700);
        Assert.Equal(begun.State.Hash(), Load(map, begun, before).State.Hash());

        GameContent weaker = MarshPack.Load(
            Folder("weaker"),
            $"{Weaker(MarshPack.Reedlings, 9000, 7000)}, {Weaker(Weaker(MarshPack.Mudlings, 27000, 20000), 10000, 8000)}, {MarshPack.Stilters}, {Weaker(MarshPack.Bellfounders, 9500, 9000)}",
            cultures: MarshPack.Cultures);
        Campaign loaded = Load(map, begun, weaker);
        (Squad Old, Squad Now, int Most)[] all =
        [
            .. Everybody(begun.State).Zip(Everybody(loaded.State), (old, now) => (old.Squad, now.Squad, Squad.Fresh(weaker, 0, now.Squad.Unit, now.Squad.Level).FigureHealth[0])),
        ];
        Assert.All(all, one => Assert.Equal((one.Old.Id, one.Old.Unit), (one.Now.Id, one.Now.Unit)));
        Assert.All(all, one => Assert.Equal(one.Old.FigureHealth.Select(health => Math.Min(health, one.Most)).OrderDescending(), one.Now.FigureHealth.OrderDescending()));
        Assert.Contains(all, one => one.Now.FigureHealth.Contains(40) && one.Now.FigureHealth.Contains(700) && one.Now.FigureHealth.Contains(one.Most));

        // In armies and bands, on guard, at home, with travellers and in what a player remembers of all of them.
        CampaignState state = loaded.State;
        Knowledge known = state.Players[0].Knowledge;
        IEnumerable<Squad>[] places =
        [
            state.Armies.Where(army => army.Owner >= 0).SelectMany(army => army.Squads), state.Armies.Where(army => army.Owner == Player.Nobody).SelectMany(army => army.Squads),
            state.Sites.SelectMany(site => site.Guards), state.Sites.SelectMany(site => site.Home), state.Travellers.SelectMany(traveller => traveller.Squads),
            known.Armies.SelectMany(army => army.Squads), known.Sites.SelectMany(seen => seen.Site.Guards), known.Sites.SelectMany(seen => seen.Site.Home),
        ];
        Assert.All(places, squads => Assert.Contains(squads, squad => all.Any(one => ReferenceEquals(one.Now, squad) && one.Old.FigureHealth.Max() > one.Most)));
        Assert.Equal(state.Hash(), Load(map, loaded, weaker).State.Hash());

        static string Weaker(string race, int health, int now)
        {
            Assert.Contains($"\"health\": {health},", race, StringComparison.Ordinal);
            return race.Replace($"\"health\": {health},", $"\"health\": {now},", StringComparison.Ordinal);
        }
    }

    /// <summary>Both picks keep their places, and from then on they are the same one twice. Nobody asks them to choose again.</summary>
    [Fact]
    public void Two_races_can_become_one()
    {
        const string Accurate = "\"accuracy\": 10300 },";
        Assert.Contains(Accurate, MarshPack.Shorelings, StringComparison.Ordinal);
        string shorelings = MarshPack.Shorelings.Replace(Accurate, $"{Accurate} \"deeper\": [{{ \"speed\": 200 }}, {{ \"speed\": 400 }}],", StringComparison.Ordinal);
        string joined = MarshPack.Joined.Replace($"\"joined\": \"{Stilt}\"", $"\"joined\": \"{Shore}\"", StringComparison.Ordinal);
        GameContent content = MarshPack.Load(Folder("after"), $"{shorelings}, {MarshPack.Stilters}, {joined}", cultures: MarshPack.Cultures);
        (MapFile map, Campaign begun) = Crowded(Before());
        Assert.Equal(begun.Content.Rules.ExperienceByRaces[2], begun.ExperienceShareOf(1));

        Campaign loaded = Load(map, begun, content);
        FactionDef people = loaded.State.Players[1].Faction;
        Assert.Equal((IEnumerable<string>)[Shore, Shore, Stilt], people.Races);
        Assert.Equal((Shore, 2, 2), (people.LeadingRace, people.RaceCount, people.PicksOf(Shore)));
        Assert.Equal(content.Rules.ExperienceByRaces[1], loaded.ExperienceShareOf(1));
        Assert.Equal(200, SquadChange.Sum(content.ChangesOf(people, content.Units[$"{Shore}-archer-reed"])).Speed);
        PlayUntil(loaded, turn: 11);
        Assert.True(loaded.State.Turn == 11 || loaded.State.Winner is not null, $"the game goes on, and does not stand still in turn {loaded.State.Turn}");
    }

    /// <summary>Whoever is led on comes before the checks, so it must not trust what is in the file. All of these get the same answer as ever.</summary>
    [Fact]
    public void A_broken_save_is_refused_and_does_not_crash()
    {
        (GameContent before, GameContent after) = (Before(), After());
        AssertRefused("who does not exist", state => state.Sites[1].Owner = 7);
        AssertRefused("who does not exist", state => state.Armies.Add(new Army { Id = state.TakeId(), Owner = 7, Position = new GridPoint(20, 40), Squads = [Squad.Fresh(before, state.TakeId(), $"{Reed}-archer", 1)] }));
        AssertRefused("impossible level", state => Old(state).Level = 0);
        AssertRefused("impossible level", state => Old(state).Level = int.MaxValue);
        AssertRefused("impossible level", state => Old(state).FigureHealth[0] = -5);
        AssertRefused("impossible level", state => Old(state).FigureHealth[0] = int.MaxValue);
        AssertRefused("impossible level", state => Old(state).FigureHealth.Clear());
        AssertRefused("impossible level", state => Old(state).FigureHealth.AddRange(Enumerable.Repeat(100, 90)));
        AssertRefused("no loaded pack provides the unit 'marsh:lostfolk-archer'", state => Old(state).Unit = "marsh:lostfolk-archer");
        AssertRefused("no loaded pack provides the unit 'marsh:reedfolk-dragon'", state => Old(state).Unit = "marsh:reedfolk-dragon");
        AssertRefused("no loaded pack provides the unit 'marsh:reedfolk'", state => Old(state).Unit = Reed);
        AssertRefused("unknown faith, 'marsh:mist'", state => state.Armies[0].Squads.Add(Squad.Fresh(before, state.TakeId(), $"{Reed}-archer", 1, "marsh:mist")));
        AssertRefused("a place that does not exist", state => state.Journeys.Add(new Journey { Owner = 0, Followers = 1, From = "nowhere", To = "nowhere", Arrives = 3, Guard = $"{Reed}-archer" }));
        AssertRefused("followers are too many", state => state.Journeys.Add(new Journey { Owner = 9, Followers = 1, From = "town", To = "town", Arrives = 3, Guard = $"{Reed}-archer" }));
        AssertRefused("'Help'", state => state.Events[0] = Help with { When = new EventCause(Player: 9) });
        AssertRefused("marsh:lostfolk", state => state.Sites[2].People = Reeds with { Races = [Reed, "marsh:lostfolk", Mud] });
        AssertRefused("marsh:lost", state => state.Players[1].Faction = Reeds with { Culture = "marsh:lost" });

        static Squad Old(CampaignState state) => state.Armies[0].Squads.First(squad => squad.Unit.StartsWith(Bell, StringComparison.Ordinal));

        void AssertRefused(string expected, Action<CampaignState> spoil)
        {
            (MapFile map, Campaign campaign) = Crowded(before);
            spoil(campaign.State);
            string file = Write(map, campaign);
            string message = Assert.Throws<ContentException>(() => SaveFile.Load(file, after)).Message;
            Assert.Contains(expected, message, StringComparison.Ordinal);
            Assert.Equal(Assert.Throws<ContentException>(() => SaveFile.Load(file, before)).Message, message);
        }
    }

    /// <summary>The next line that is written has the new names. Where nobody of the new race lives, somebody else has their place, as ever.</summary>
    [Theory]
    [InlineData("base:air base:earth marsh:belltowers marsh:bellfolk base:human marsh:bellfolk BothHands", "base:air base:earth marsh:belltowers marsh:shorefolk base:human marsh:shorefolk BothHands")]
    [InlineData("base:life base:water marsh:delta marsh:reedfolk marsh:mudfolk - Shield", "base:life base:water marsh:delta marsh:shorefolk marsh:stiltfolk - Shield")]
    [InlineData("- - marsh:delta marsh:reedfolk - marsh:bellfolk -", "- - marsh:delta marsh:shorefolk - marsh:shorefolk -")]
    [InlineData("base:life base:water base:celtic marsh:reedfolk marsh:mudfolk base:human Shield", "base:life base:water base:celtic base:elf base:dwarf base:human Shield")]
    [InlineData("- - - marsh:reedfolk marsh:mudfolk marsh:lostfolk -", "- - - base:elf base:dwarf marsh:lostfolk -")]
    public void A_remembered_choice_follows(string line, string expected) => Assert.Equal(expected, FactionWish.Recall(After(), line).ToString());

    [Fact]
    public void Maps_follow()
    {
        GameContent before = Before();
        MapFile map = World(Bells, Reeds) with { Events = [Help] };
        map = map with
        {
            Starts =
            [
                map.Starts[0] with { Squads = [.. map.Starts[0].Squads, new SquadSpec($"{Bell}-archer", 2), new SquadSpec($"{Reed}-ranger")] },
                map.Starts[1] with { Squads = [.. map.Starts[1].Squads, new SquadSpec($"{Mud}-archer"), new SquadSpec($"{Mud}-skirmisher")] },
            ],
        };
        Assert.Empty(map.Check(before));
        string maps = Path.Combine(Folder("old"), "maps");
        Directory.CreateDirectory(maps);
        string file = map.Write(Path.Combine(maps, "old.map.json"));

        GameContent content = After();
        MapFile read = MapFile.Load(file, content);
        Assert.Equal((IEnumerable<string>)[Shore, Human, Dwarf], read.Starts[0].Faction.Races);
        Assert.Equal((IEnumerable<string>)[Shore, Stilt, Stilt], read.Starts[1].Faction.Races);
        Assert.Equal((IEnumerable<SquadSpec>)[.. map.Starts[0].Squads.Take(4), new SquadSpec($"{Shore}-archer-bell", 2), new SquadSpec($"{Shore}-ranger-reed")], read.Starts[0].Squads);
        Assert.Equal((IEnumerable<SquadSpec>)[.. map.Starts[1].Squads.Take(4), new SquadSpec($"{Stilt}-archer-low"), new SquadSpec($"{Stilt}-skirmisher")], read.Starts[1].Squads);
        Assert.Equal((IEnumerable<SquadSpec>)[new SquadSpec($"{Shore}-heavy-infantry")], read.Sites[4].Guards);
        Assert.Equal((IEnumerable<SquadSpec>)[new SquadSpec($"{Stilt}-archer-low"), new SquadSpec($"{Shore}-archer-bell", 2)], read.Events[0].Then.Troops!);
        Assert.Equal(read.ToJson(), Assert.Single(MapFile.LoadAll(content, Path.Combine(_folder, "old"))).ToJson());
        Assert.DoesNotContain(content.JoinedRaces.Keys, race => read.ToJson().Contains(race, StringComparison.Ordinal));
        Campaign campaign = read.StartCampaign(content, 1, humanStart: 0);
        PlayUntil(campaign, turn: 6);
        Assert.Equal(6, campaign.State.Turn);

        // Nobody on it has joined anybody, or nobody ever has.
        Assert.Same(read, read.JoinRaces(content));
        Assert.Same(map, map.JoinRaces(before));

        // An unfinished one opens as well, also if two of its starts have become the same people. Nobody can begin a game with that.
        string draft = (map with { Starts = [map.Starts[0]] }).Write(Path.Combine(_folder, "draft.map.json"));
        Assert.Equal(Shore, Assert.Single(MapFile.LoadDraft(draft, content).Starts).Faction.LeadingRace);
        string twice = (map with { Starts = [map.Starts[0], map.Starts[1] with { Faction = Bells with { Name = "Twins", Races = [Reed, Human, Dwarf] } }] }).Write(Path.Combine(_folder, "twice.map.json"));
        Assert.Equal(["twice.map.json: the faction 'Twins' is the same people as an earlier one."], Assert.Throws<ContentException>(() => MapFile.Load(twice, content)).Problems);
    }

    /// <summary>Who somebody of an old race has to be now, written down once more in other words than in the game.</summary>
    /// <param name="serves">Whether they serve a player. In these games all Bellfounders of a player are from the Belltowers, and all others from the Delta.</param>
    private static string Now(string unit, bool serves)
    {
        string type = unit[(unit.IndexOf('-', StringComparison.Ordinal) + 1)..];
        return unit.Split('-')[0] switch
        {
            Bell => $"{Shore}-{type}{(serves ? "-bell" : string.Empty)}",
            Reed => $"{Shore}-{type}{(serves && type is "light-infantry" or "skirmisher" or "archer" or "ranger" ? "-reed" : string.Empty)}",
            Mud => $"{Stilt}-{type}{(serves && type is "light-infantry" or "heavy-infantry" or "archer" ? "-low" : string.Empty)}",
            _ => unit,
        };
    }

    /// <summary>All squads of a game, also those that somebody only remembers, and whether they serve a player.</summary>
    private static IEnumerable<(Squad Squad, bool Serves)> Everybody(CampaignState state) =>
    [
        .. state.Armies.Concat(state.Players.SelectMany(player => player.Knowledge.Armies)).SelectMany(army => army.Squads, (army, squad) => (squad, army.Owner != Player.Nobody)),
        .. state.Sites.Concat(state.Players.SelectMany(player => player.Knowledge.Sites).Select(seen => seen.Site)).SelectMany(site => site.Defenders(), (site, squad) => (squad, site.Owner != Player.Nobody)),
        .. state.Travellers.SelectMany(traveller => traveller.Squads).Select(squad => (squad, false)),
    ];

    /// <summary>Two capitals far from each other, a town, a village and a lair.</summary>
    private static MapFile World(FactionDef one, FactionDef other)
    {
        SquadSpec[] army = [.. ((string[])[Captain, "base:light-infantry", "base:heavy-infantry", "base:archer"]).Select(unit => new SquadSpec(unit))];
        MapFile map = CampaignTests.Duel(army, army, distance: 28);
        return map with
        {
            Starts = [map.Starts[0] with { Faction = one }, map.Starts[1] with { Faction = other }],
            Sites =
            [
                .. map.Starts.Select((start, number) => new MapSite($"home-{number}", "base:capital", $"Home {number}", start.X, start.Y, 0, [])),
                new MapSite("town", "base:town", "Town", 16, 24, 0, []),
                new MapSite("village", "base:village", "Village", 10, 36, 0, []),
                new MapSite("lair", "base:cursed-keep", "Lair", 40, 40, 100, [new SquadSpec($"{Bell}-heavy-infantry")]),
            ],
        };
    }

    /// <summary>A game with somebody of an old race wherever squads can be. The first player has taken a town of the second one.</summary>
    private static (MapFile Map, Campaign Campaign) Crowded(GameContent content)
    {
        MapFile map = World(Bells, Reeds) with { Events = [Help] };
        Assert.Empty(map.Check(content));
        Campaign campaign = map.StartCampaign(content, 1, humanStart: 0);
        CampaignState state = campaign.State;
        (Site away, Site town, Site village) = (state.Sites[1], state.Sites[2], state.Sites[3]);
        (town.Owner, village.Owner, town.People) = (0, 0, state.Players[1].Faction);
        town.Guards.AddRange([New("ranger", Reed), New("heavy-infantry", Mud, level: 2)]);

        Squad veterans = New("light-cavalry", Bell, level: 4);
        (veterans.Experience, veterans.Movement, veterans.Kit) = (veterans.Experience + 17, 3, new Kit(1));
        state.Armies[0].Squads.AddRange([veterans, New("archer", Reed, level: 2, LifeWater), New("archer", Mud), New("archer", Dwarf)]);
        state.Armies.Add(new Army { Id = state.TakeId(), Owner = Player.Nobody, Position = new GridPoint(24, 40), Squads = [New("skirmisher", Bell), New("heavy-infantry", Reed)] });
        state.Journeys.AddRange([Guard("home-0", "town", $"{Reed}-archer"), Guard("town", "home-0", $"{Bell}-archer"), Guard("town", "village", $"{Mud}-light-infantry")]);
        Traveller band = state.Travellers.First(traveller => traveller.Kind == TravellerKind.Mercenaries);
        band.Squads.Clear();
        band.Squads.AddRange([New("heavy-infantry", Mud), New("light-infantry", Reed, level: 2)]);

        // They are so close that the first player has seen some of it already.
        Knowledge known = state.Players[0].Knowledge;
        known.Sites.Clear();
        known.Armies.Clear();
        known.Sites.Add(new SeenSite(1, new Site { Id = away.Id, Place = away.Place, Name = away.Name, Position = away.Position, Owner = 1, People = away.People, Guards = [New("skirmisher", Reed)], Home = [New("archer", Reed)] }));
        known.Armies.Add(new Army { Id = state.Armies[1].Id, Owner = 1, Position = state.Armies[1].Position, Squads = [New("light-infantry", Mud)] });
        state.Players[0].Chronicle.Entries.Add(new ChronicleEntry(1, ChronicleKind.CaptiveFreed, [new ChroniclePlace(state.Sites[4].Position, "Lair")], Units: ["Reed Archer"], Ids: [$"{Reed}-archer"]));
        return (map, campaign);

        Squad New(string type, string race, int level = 1, string? faith = null) => Squad.Fresh(content, state.TakeId(), $"{race}-{type}", level, faith);

        static Journey Guard(string from, string to, string unit) => new() { Owner = 0, Followers = 1, From = from, To = to, Arrives = 3, Guard = unit };
    }

    /// <summary>Computers play for everybody. Whoever is attacked fights as captains do.</summary>
    private static void PlayUntil(Campaign campaign, int turn)
    {
        while (campaign.State.Turn < turn && campaign.State.Winner is null)
        {
            _ = campaign.IsHumanAttacked ? campaign.Execute(new FightAutomatically()).Events : CampaignAi.Step(campaign);
        }
    }

    private Campaign Load(MapFile map, Campaign campaign, GameContent content) => SaveFile.Load(Write(map, campaign), content).Campaign;

    private string Write(MapFile map, Campaign campaign)
    {
        string file = Path.Combine(_folder, "marsh.save.json");
        SaveFile.Write(file, map, campaign.State);
        return file;
    }

    /// <summary>The pack as it was, with all four peoples.</summary>
    private GameContent Before() =>
        MarshPack.Load(Folder("before"), $"{MarshPack.Reedlings}, {MarshPack.Mudlings}, {MarshPack.Stilters}, {MarshPack.Bellfounders}", cultures: MarshPack.Cultures);

    /// <summary>The same pack in a later version, with two peoples.</summary>
    /// <param name="joined">What is left of those who have joined others.</param>
    private GameContent After(string joined = MarshPack.Joined, string factions = "") =>
        MarshPack.Load(Folder("after"), $"{MarshPack.Shorelings}, {MarshPack.Stilters}, {joined}", factions, MarshPack.Cultures);

    private string Folder(string name) => Directory.CreateDirectory(Path.Combine(_folder, name)).FullName;

    private string Pack(string id, string races, string cultures = "")
    {
        string folder = Folder($"pack-{id}");
        File.WriteAllText(Path.Combine(folder, "pack.json"), $$"""{ "id": "{{id}}", "name": "Marsh", "version": "0.1.0" }""");
        File.WriteAllText(Path.Combine(folder, "races.json"), $"[{races}]");
        File.WriteAllText(Path.Combine(folder, "cultures.json"), $"[{cultures}]");
        return folder;
    }
}
