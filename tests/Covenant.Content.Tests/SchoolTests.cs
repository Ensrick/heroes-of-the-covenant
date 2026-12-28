using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>
/// The schools of the guilds as buildings, what a pack can say about them, and what the computer does with them. What it is like to study
/// there is in <see cref="StudyTests"/>.
/// </summary>
public sealed class SchoolTests : IDisposable
{
    private const string Captain = "base:captain";
    private const string Warrior = "base:warrior";
    private const string Light = "base:light-infantry";
    private const string Academy = "base:military-academy";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly MapSite Home = new("home", "base:capital", "Home", 4, 4, 0, []);
    private static readonly MapSite Away = new("away", "base:capital", "Away", 28, 28, 0, []);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-schools-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>Every guild has one with three steps, they need the second and the third hall, and never an industry.</summary>
    [Theory]
    [InlineData("base:warriors-guild", "base:warriors-hall", Academy)]
    [InlineData("base:thieves-guild", "base:thieves-hall", "base:rogues-school")]
    [InlineData("base:mages-guild", "base:mages-tower", "base:mages-school")]
    public void Every_guild_has_a_school_of_three_steps(string guild, string hall, string first)
    {
        BuildingDef[] school = [.. Content.Buildings.Values.Where(building => building.IsSchool && building.District == guild).OrderBy(building => building.Tier)];
        Assert.Equal([first, $"{first}-2", $"{first}-3"], school.Select(step => step.Id));
        Assert.Equal([(75, 4), (100, 6), (150, 8)], school.Select(step => (step.Price, step.Turns)));
        Assert.Equal([hall, $"{hall}-2", .. school.Take(2).Select(step => step.Id)], Content.NeededFor(school[1], []).Select(step => step.Id));
        Assert.Equal(new[] { hall, $"{hall}-2", $"{hall}-3" }.Concat(school.Select(step => step.Id)).Order(StringComparer.Ordinal), Content.NeededFor(school[2], []).Select(step => step.Id).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(school.SelectMany(step => Content.NeededFor(step, [])), step => step.Pays);
        Assert.All(school, step => Assert.True(step.IsService && step.Needs == default && Content.DoesSomething(step, [], [])));

        // The first two teach something new, and the last one all of it to the end.
        Assert.Equal([true, true, false], school.Select(step => step.Studies is { Count: > 0 }));
        Assert.Equal([false, false, true], school.Select(step => step.Masters));
        Assert.True(Content.HasStudents(guild));
    }

    /// <summary>All skills that somebody can choose at a new level are taught somewhere, and each of them at one school.</summary>
    [Fact]
    public void Every_skill_is_taught_at_exactly_one_school()
    {
        string[] taught = [.. Content.Buildings.Values.SelectMany(building => building.Studies ?? [])];
        Assert.Equal(Content.Skills.Keys.Order(StringComparer.Ordinal), taught.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("\"studies\": [\"base:protection\", \"base:logistics\"]", "\"studies\": [\"base:protection\", \"base:cooking\"]", "base:military-academy: teaches unknown skill 'base:cooking'")]
    [InlineData("\"studies\": [\"base:protection\", \"base:logistics\"]", "\"studies\": []", "base:military-academy: 'studies' says what champions can study there, and it is empty")]
    [InlineData("\"studies\": [\"base:fighting\"]", "\"studies\": [\"base:protection\"]", "base:military-academy-2: 'studies' names what is new there, so no skill twice")]
    [InlineData("\"studies\": [\"base:fighting\"]", "\"studies\": [\"base:fighting\", \"base:fighting\"]", "base:military-academy-2: 'studies' names what is new there, so no skill twice")]
    [InlineData("\"studies\": [\"base:fighting\"]", "\"masters\": true", "base:military-academy-3: 'masters' is for one step of a school")]
    [InlineData("\"studies\": [\"base:concentration\"]", "\"studies\": [\"base:logistics\"]", "base:concentration: 'schoolOnly' says that only schools teach it, and none does")]
    [InlineData("\"id\": \"base:smithy\",", "\"id\": \"base:smithy\", \"masters\": true,", "base:smithy: 'masters' is for one step of a school, and something has to be taught there or before it")]
    [InlineData("\"id\": \"base:smithy\",", "\"id\": \"base:smithy\", \"studies\": [\"base:fighting\"],", "base:smithy: no champion belongs to")]
    public void A_school_that_makes_no_sense_says_what_is_wrong(string before, string after, string problem) => Refuses("buildings.json", before, after, problem);

    [Theory]
    [InlineData("\"studies\": { \"first\": 75", "\"studies\": { \"first\": -1", "rules: studies.first is -1, outside 0 to 100000")]
    [InlineData("\"more\": 25, \"turns\": 4", "\"more\": 25, \"turns\": 0", "rules: studies.turns is 0, outside 1 to")]
    [InlineData("\"schoolsAfter\": 10", "\"schoolsAfter\": -1", "rules: opponent.schoolsAfter is -1, outside 0 to 1000")]
    [InlineData("\"studyAbsence\": 150", "\"studyAbsence\": -1", "rules: opponent.studyAbsence is -1, outside 0 to 10000")]
    [InlineData("\"studyMarches\": 2", "\"studyMarches\": -1", "rules: opponent.studyMarches is -1, outside 0 to 10")]
    [InlineData("\"studyWorth\": 20000", "\"studyWorth\": -1", "rules: opponent.studyWorth is -1, outside 0 to 1000000")]
    public void Rules_for_studies_that_make_no_sense_say_what_is_wrong(string before, string after, string problem) => Refuses("rules.json", before, after, problem);

    [Fact]
    public void A_guild_that_takes_in_a_champion_has_to_exist_and_nobody_has_two()
    {
        Refuses("units/champions.json", "\"guild\": \"base:warriors-guild\"", "\"guild\": \"base:cooks\"", "base:captain: unknown guild 'base:cooks'");
        Refuses("units/champions.json", "\"district\": \"base:thieves-guild\"", "\"guild\": \"base:thieves-guild\", \"district\": \"base:thieves-guild\"", "base:rogue: 'guild' is for a hero who comes without a district");
    }

    /// <summary>A champion who joins at home learns something first, if the leading army gains more from it than it costs.</summary>
    [Fact]
    public void The_computer_has_a_champion_study_who_stands_at_a_school()
    {
        Campaign campaign = Computer(squads: 10, gold: 400);
        (Site home, Squad warrior) = (campaign.State.Sites[1], Recruit(campaign));
        home.Buildings.Add(Academy);
        StudyBegan began = Assert.Single(CampaignAi.PlayTurn(campaign, _ => false, joins: _ => false).OfType<StudyBegan>());
        Assert.Equal((1, "away", warrior.Id), (began.Player, began.Site, began.Squad));

        // They stay until they are done, although everybody else is somewhere else.
        for (int turn = 1; turn < Content.Rules.Studies.Turns; turn++)
        {
            Others(campaign);
            Assert.DoesNotContain(CampaignAi.PlayTurn(campaign, _ => false, joins: _ => false), happened => happened is StudyEnded or StudyBegan);
            Assert.NotNull(warrior.Study);
        }

        Others(campaign);
        Assert.Equal([began.Skill], warrior.Studied);
        CampaignAi.PlayTurn(campaign, _ => false, _ => false, _ => false);
        Assert.NotEqual(home.Position, campaign.State.Armies.Single(army => army.Squads.Contains(warrior)).Position);
    }

    /// <summary>The lord leads everything, an enemy close by needs everybody, and what helps nobody much is not worth its price.</summary>
    [Fact]
    public void The_computer_keeps_nobody_at_home_who_is_needed()
    {
        Campaign alone = Computer(squads: 10, gold: 400);
        alone.State.Sites[1].Buildings.Add(Academy);
        alone.State.Armies[1].Position = alone.State.Sites[1].Position;
        Assert.DoesNotContain(CampaignAi.PlayTurn(alone, _ => false, joins: _ => false), happened => happened is StudyBegan);

        Campaign threatened = Computer(squads: 10, gold: 400);
        Recruit(threatened);
        threatened.State.Sites[1].Buildings.Add(Academy);
        threatened.State.Armies[0].Position = new GridPoint(Away.X + 3, Away.Y);
        Assert.DoesNotContain(CampaignAi.PlayTurn(threatened, _ => false, joins: _ => false), happened => happened is StudyBegan);

        // What helps nobody much is not worth its price.
        Campaign thrifty = Computer(squads: 10, gold: 400, Content with { Rules = Content.Rules with { Opponent = Content.Rules.Opponent with { StudyWorth = 1000 } } });
        Recruit(thrifty);
        thrifty.State.Sites[1].Buildings.Add(Academy);
        Assert.DoesNotContain(CampaignAi.PlayTurn(thrifty, _ => false, joins: _ => false), happened => happened is StudyBegan);
    }

    /// <summary>A small army needs squads more than lessons. Whoever has left it for a school still counts, or they would turn around on the way.</summary>
    [Theory]
    [InlineData(8, false)]
    [InlineData(9, true)]
    public void The_computer_has_nobody_study_before_its_army_is_large_enough(int squads, bool studies)
    {
        Campaign campaign = Computer(squads, gold: 400);
        Recruit(campaign);
        Site home = campaign.State.Sites[1];
        home.Buildings.Add(Academy);
        Assert.Equal(10, Content.Rules.Opponent.SchoolsAfter);
        Assert.Equal(studies ? Content.Rules.Studies.First : 0, StudyLots.PriceToBegin(campaign, campaign.State.Armies[1], home, Content.Units[Warrior], learns: null));
        Assert.Equal(studies, CampaignAi.PlayTurn(campaign, _ => false, joins: _ => false).Any(happened => happened is StudyBegan));
    }

    /// <summary>An army without two champions at once conquers too little meanwhile. Another one has more use for somebody who joins it than for the gold.</summary>
    [Fact]
    public void The_computer_has_one_champion_study_after_the_other()
    {
        Campaign campaign = Computer(squads: 12, gold: 2000);
        (Site home, Squad first, Squad second) = (campaign.State.Sites[1], Recruit(campaign), Recruit(campaign));
        home.Buildings.Add(Academy);
        Assert.Single(CampaignAi.PlayTurn(campaign, _ => false, joins: _ => false).OfType<StudyBegan>());
        Assert.Single((Squad[])[first, second], squad => squad.Study is not null);
        Assert.Equal(0, StudyLots.PriceToBegin(campaign, campaign.State.Armies[1], home, Content.Units[Warrior], learns: null));
    }

    /// <summary>
    /// What is new there has to be worth the price of all that is missing for it, and there has to be gold to study it as well. The first squads
    /// come before it, and whoever has just joined counts as one of them.
    /// </summary>
    [Theory]
    [InlineData(14, 6, 20_000, 2000, true)]
    [InlineData(14, 6, 20_000, 100, false)]
    [InlineData(14, 6, 1000, 2000, false)]
    [InlineData(5, 6, 20_000, 2000, true)]
    [InlineData(5, 7, 20_000, 2000, false)]
    public void The_computer_builds_a_school_when_that_is_worth_it(int squads, int after, int worth, int gold, bool builds)
    {
        Campaign campaign = Computer(squads, gold, Content with { Rules = Content.Rules with { Opponent = Content.Rules.Opponent with { StudyWorth = worth, SchoolsAfter = after } } });
        Site home = campaign.State.Sites[1];
        home.Buildings.AddRange(Content.WayTo(Content.Buildings["base:warriors-hall-2"]).Select(step => step.Id).Except(home.Buildings).ToArray());
        Recruit(campaign);
        string[] began = [.. CampaignAi.PlayTurn(campaign, building => building.IsSchool, joins: _ => false).OfType<BuildingBegan>().Select(work => work.Building).OfType<string>()];
        Assert.Equal(builds, began.Contains(Academy));
        Assert.All(began, building => Assert.True(Content.Buildings[building].IsSchool));
    }

    /// <summary>A larger hall of any guild comes first, and two schools at once would leave no gold for squads.</summary>
    [Theory]
    [InlineData("", true)]
    [InlineData("base:thieves-hall-2", false)]
    [InlineData("base:mages-school", false)]
    [InlineData("base:barracks", true)]
    public void The_computer_builds_one_school_at_a_time(string underWay, bool builds)
    {
        Campaign campaign = Computer(squads: 14, gold: 2000);
        Site home = campaign.State.Sites[1];
        home.Buildings.AddRange(Content.WayTo(Content.Buildings["base:warriors-hall-2"]).Select(step => step.Id).Except(home.Buildings).ToArray());
        if (underWay.Length > 0)
        {
            home.Buildings.Remove(underWay);
            home.UnderWay.Add(new Construction(underWay, campaign.State.Turn, campaign.State.Turn + 3, 100));
        }

        Recruit(campaign);
        Assert.Equal(builds, CampaignAi.PlayTurn(campaign, building => building.IsSchool, joins: _ => false).OfType<BuildingBegan>().Any(work => work.Building == Academy));
    }

    /// <summary>Nobody studies at the same time as somebody else, so a school is only worth the lessons for which there is time.</summary>
    [Theory]
    [InlineData(4, false)]
    [InlineData(8, true)]
    public void The_computer_counts_only_the_lessons_for_which_there_is_time(int turns, bool builds)
    {
        Campaign campaign = Computer(squads: 14, gold: 2000, Content with { Rules = Content.Rules with { Opponent = Content.Rules.Opponent with { StudyWorth = 14_000, WorkshopTurns = turns } } });
        Site home = campaign.State.Sites[1];
        home.Buildings.AddRange(Content.WayTo(Content.Buildings["base:warriors-hall-2"]).Select(step => step.Id).Except(home.Buildings).ToArray());
        Recruit(campaign);
        Assert.Equal(builds, CampaignAi.PlayTurn(campaign, building => building.IsSchool, joins: _ => false).OfType<BuildingBegan>().Any(work => work.Building == Academy));
    }

    /// <summary>The first step can be worth its price although only a later one teaches what helps, and nobody builds it if none does.</summary>
    [Theory]
    [InlineData("base:fighting", true)]
    [InlineData("base:archery", false)]
    public void The_computer_builds_the_first_step_of_a_school_for_what_a_later_one_teaches(string only, bool builds)
    {
        Assert.DoesNotContain(only, Content.Buildings[Academy].Studies!);
        Campaign campaign = Computer(squads: 14, gold: 2000);
        Site home = campaign.State.Sites[1];
        home.Buildings.AddRange(Content.WayTo(Content.Buildings["base:warriors-hall-2"]).Select(step => step.Id).Except(home.Buildings).ToArray());
        Recruit(campaign);
        IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign, building => building.IsSchool, learns: skill => skill.Id == only, joins: _ => false);
        Assert.Equal(builds, events.OfType<BuildingBegan>().Any(work => work.Building == Academy));
    }

    /// <summary>The army does without them until they are back, so what helps it only a little is worth neither a long time nor a long way.</summary>
    [Fact]
    public void The_computer_counts_what_it_costs_to_do_without_a_champion()
    {
        foreach ((int absence, int away, bool studies) in (IEnumerable<(int, int, bool)>)[(0, 0, true), (0, 2, true), (10_000, 0, false), (10_000, 2, false)])
        {
            Campaign campaign = Computer(squads: 10, gold: 400, Content with { Rules = Content.Rules with { Opponent = Content.Rules.Opponent with { StudyAbsence = absence } } });
            (Site home, Squad warrior) = (campaign.State.Sites[1], Recruit(campaign));
            home.Buildings.Add(Academy);
            Army alone = campaign.State.Armies.Single(army => army.Squads.Contains(warrior));
            alone.Position = new GridPoint(home.Position.X - away, home.Position.Y);
            Assert.Equal(studies, CampaignAi.PlayTurn(campaign, _ => false, joins: _ => false).Any(happened => happened is StudyBegan));
        }
    }

    /// <summary>Whoever can be there today goes to the school and begins at once. The army that they leave stays as it is.</summary>
    [Fact]
    public void A_champion_of_the_computer_goes_to_a_school_close_by()
    {
        Campaign campaign = Computer(squads: 10, gold: 2000);
        Site home = campaign.State.Sites[1];
        home.Buildings.Add(Academy);
        Army army = campaign.State.Armies[1];
        army.Position = new GridPoint(home.Position.X - 2, home.Position.Y);
        Squad warrior = Squad.Fresh(Content, campaign.State.TakeId(), Warrior, level: 1);
        warrior.Specialization = "base:archery";
        army.Squads.Add(warrior);
        IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign, _ => false, joins: _ => false);
        Assert.Contains(events, happened => happened is StudyBegan began && began.Squad == warrior.Id);
        Assert.Equal(home.Position, campaign.State.Armies.Single(army => army.Squads.Contains(warrior)).Position);
        Assert.DoesNotContain(warrior, army.Squads);
    }

    /// <summary>Two marches are not too far. They go on by themselves on the next day, and nobody else goes with them.</summary>
    [Fact]
    public void A_champion_of_the_computer_comes_from_two_marches_away()
    {
        Campaign campaign = Computer(squads: 10, gold: 2000);
        Site home = campaign.State.Sites[1];
        home.Buildings.Add(Academy);
        Army army = campaign.State.Armies[1];
        army.Position = new GridPoint(home.Position.X - 4, home.Position.Y);
        Squad warrior = Squad.Fresh(Content, campaign.State.TakeId(), Warrior, level: 1);
        (warrior.Specialization, warrior.Movement) = ("base:archery", Torus.StraightStep);
        army.Squads.Add(warrior);
        Assert.DoesNotContain(CampaignAi.PlayTurn(campaign, _ => false, joins: _ => false), happened => happened is StudyBegan);
        Army alone = campaign.State.Armies.Single(other => other.Squads.Contains(warrior));
        Assert.Equal((1, 3 * Torus.StraightStep), (alone.Squads.Count, campaign.Map.Grid.Distance(alone.Position, home.Position)));
        Others(campaign);
        Assert.Contains(CampaignAi.PlayTurn(campaign, _ => false, joins: _ => false), happened => happened is StudyBegan began && began.Squad == warrior.Id);
    }

    /// <summary>Without the gold for both, nobody would begin anything there before they march off.</summary>
    [Fact]
    public void The_computer_hires_a_champion_beside_a_school_when_it_can_pay_for_the_first_lesson_too()
    {
        foreach (int missing in (int[])[1, 0])
        {
            Campaign campaign = Computer(squads: 10, gold: 0);
            Site home = campaign.State.Sites[1];
            home.Buildings.AddRange(Content.WayTo(Content.Buildings[Academy]).Select(step => step.Id).Except(home.Buildings).ToArray());
            campaign.State.Armies[1].Position = new GridPoint(Away.X - 8, Away.Y - 8);
            UnitDef warrior = Content.Units[Warrior];

            // It also keeps enough for what everybody needs in the next turns.
            int needs = Math.Max(0, -campaign.NetIncomeOnTheMarch(home, warrior) * Content.Rules.Opponent.PlannedTurns);
            campaign.GiveGold(1, campaign.PriceAt(home, warrior) + Content.Rules.Studies.First + needs - missing);
            IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign, _ => false, joins: unit => unit == warrior);
            Assert.Equal(missing == 0, events.Any(happened => happened is SquadRecruited));
            Assert.Equal(missing == 0, events.Any(happened => happened is StudyBegan));
        }

        Campaign other = Computer(squads: 10, gold: 0);
        Site town = other.State.Sites[1];
        Assert.Equal(0, PriceFor(Warrior));
        town.Buildings.Add(Academy);
        Assert.Equal((Content.Rules.Studies.First, 0, 0), (PriceFor(Warrior), PriceFor("base:rogue"), PriceFor(Light)));

        int PriceFor(string unit) => StudyLots.PriceToBegin(other, other.State.Armies[1], town, Content.Units[unit], learns: null);
    }

    private void Refuses(string file, string before, string after, string problem)
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        string own = File.ReadAllText(Path.Combine(Folders.BaseContent, file));
        Assert.Contains(before, own, StringComparison.Ordinal);
        string path = Path.Combine(_folder, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        int first = own.IndexOf(before, StringComparison.Ordinal);
        File.WriteAllText(path, string.Concat(own.AsSpan(0, first), after, own.AsSpan(first + before.Length)));
        Assert.Contains(problem, Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Message, StringComparison.Ordinal);
        File.Delete(path);
    }

    private static void Others(Campaign campaign)
    {
        while (campaign.State.ActivePlayer != 1)
        {
            campaign.Execute(new EndTurn());
        }
    }

    /// <summary>A warrior who has just joined at the capital of the computer. Its army is on the way somewhere else.</summary>
    private static Squad Recruit(Campaign campaign)
    {
        Squad warrior = Squad.Fresh(Content, campaign.State.TakeId(), Warrior, level: 1);
        warrior.Specialization = "base:archery";
        campaign.State.Armies[1].Position = new GridPoint(Away.X - 8, Away.Y - 8);
        campaign.State.Armies.Add(new Army { Id = campaign.State.TakeId(), Owner = 1, Position = campaign.State.Sites[1].Position, Squads = [warrior] });
        return warrior;
    }

    /// <summary>It is the turn of the computer, whose army is a captain and otherwise only light infantry. Nobody is near.</summary>
    private static Campaign Computer(int squads, int gold, GameContent? content = null)
    {
        MapFile map = CampaignTests.Map(Home, Away);
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Squads = [new SquadSpec(Light)] }, map.Starts[1]] }).StartCampaign(content ?? Content, seed: 1, humanStart: 0);
        Army army = campaign.State.Armies[1];
        army.Squads.Clear();
        army.Squads.AddRange(Enumerable.Range(0, squads).Select(number => Squad.Fresh(Content, campaign.State.TakeId(), number == 0 ? Captain : Light, level: 1)));
        campaign.State.Players[1].Lord = army.Squads[0].Id;
        campaign.State.Travellers.Clear();
        campaign.GiveGold(1, 0);
        campaign.Execute(new EndTurn());
        Assert.Equal(1, campaign.State.ActivePlayer);
        campaign.GiveGold(1, gold);
        return campaign;
    }
}
