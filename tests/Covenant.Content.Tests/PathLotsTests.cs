using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Which paths the champions of the computer take, and when it builds an academy. What a path is, is in <see cref="PathTests"/>.</summary>
public class PathLotsTests
{
    private const string Mage = "base:mage";
    private const string Warrior = "base:warrior";
    private const string Light = "base:light-infantry";
    private const string Academy = "base:monument-academy";
    private const string MageAndWarrior = "base:mage-and-warrior";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    /// <summary>Paths are worth a lot to it here, so that no test depends on what each of them is worth today.</summary>
    private static readonly GameContent Generous = Weighing(100_000);

    private static readonly MapSite Home = new("home", "base:capital", "Home", 4, 4, 0, []);
    private static readonly MapSite Away = new("away", "base:capital", "Away", 28, 28, 0, []);

    /// <summary>It comes before a lesson, because it stays theirs for good.</summary>
    [Fact]
    public void A_champion_of_the_computer_takes_a_path_where_it_is_taught()
    {
        Campaign campaign = Computer(Mage, Generous, Academy, "base:mages-school");
        Squad mage = campaign.State.Armies[^1].Squads[0];
        IReadOnlyList<CampaignEvent> events = Play(campaign);
        Assert.Equal(new PathBegan(1, "away", mage.Id, MageAndWarrior, campaign.State.Turn + Content.Rules.Paths.Turns), Assert.Single(events.OfType<PathBegan>()));
        Assert.DoesNotContain(events, happened => happened is StudyBegan);
        for (int turn = 1; turn <= Content.Rules.Paths.Turns; turn++)
        {
            Assert.Null(mage.Path);
            campaign.Execute(new EndTurn());
            events = Play(campaign);
            Assert.DoesNotContain(events, happened => happened is PathEnded or PathBegan);
        }

        Assert.Equal((MageAndWarrior, 1), (mage.Path, mage.PathStep));
        Assert.Contains(events, happened => happened is StudyBegan began && began.Squad == mage.Id);
    }

    /// <summary>The same reasons as for a lesson, and it can be told to leave a path alone.</summary>
    [Fact]
    public void Nobody_takes_a_path_who_is_needed_or_gets_too_little_from_it()
    {
        Assert.DoesNotContain(Play(Computer(Mage, Weighing(1000), Academy)), happened => happened is PathBegan);
        Assert.DoesNotContain(Play(Computer(Mage, Generous, Academy), takes: path => path.Id != MageAndWarrior), happened => happened is PathBegan);
        Assert.DoesNotContain(Play(Computer(Mage, Generous, "base:shared-hall")), happened => happened is PathBegan);

        Campaign beginner = Computer(Mage, Generous, Academy);
        beginner.State.Armies[^1].Squads[0].Level = Content.Rules.Paths.Level - 1;
        Assert.DoesNotContain(Play(beginner), happened => happened is PathBegan);

        Campaign threatened = Computer(Mage, Generous, Academy);
        threatened.State.Armies[0].Position = new GridPoint(Away.X + 3, Away.Y);
        Assert.DoesNotContain(Play(threatened), happened => happened is PathBegan);

        Campaign small = Computer(Mage, Generous, Academy);
        small.State.Armies[1].Squads.RemoveRange(Content.Rules.Opponent.SchoolsAfter - 2, small.State.Armies[1].Squads.Count - Content.Rules.Opponent.SchoolsAfter + 2);
        Assert.DoesNotContain(Play(small), happened => happened is PathBegan);

        Campaign poor = Computer(Mage, Generous, Academy);
        poor.GiveGold(1, Content.Rules.Paths.Price - 1);
        Assert.DoesNotContain(Play(poor), happened => happened is PathBegan);

        // The lord leads everything, also at home.
        Campaign alone = Computer(Mage, Generous, Academy);
        alone.State.Armies.RemoveAt(alone.State.Armies.Count - 1);
        alone.State.Armies[1].Position = alone.State.Sites[1].Position;
        alone.State.Armies[1].Squads[0].Level = 5;
        Assert.DoesNotContain(Play(alone), happened => happened is PathBegan);
    }

    /// <summary>Rivals differ, and each path that is worth its price has its lots.</summary>
    [Fact]
    public void Champions_draw_their_path_by_lot()
    {
        string[] taken = [.. Enumerable.Range(1, 30).AsParallel().Select(seed =>
            Assert.Single(Play(Computer(Mage, Generous, (ulong)seed, Academy, "base:shared-academy", "base:mages-tower-3")).OfType<PathBegan>()).Path)];
        Assert.Equal([Mage, "base:mage-and-rogue", MageAndWarrior], taken.Distinct().Order(StringComparer.Ordinal));
    }

    /// <summary>Only for those who could take a path there or are on one, and never the halls that have to stand before it.</summary>
    [Fact]
    public void The_computer_builds_an_academy_for_those_who_have_the_level()
    {
        string[] way = [.. Content.NeededFor(Content.Buildings[Academy], []).Select(building => building.Id).Where(building => building != Academy)];
        Assert.Contains(Academy, Built(Computer(Mage, Generous, way)));
        Assert.DoesNotContain(Academy, Built(Computer(Mage, Weighing(1000), way)));
        Assert.Empty(Built(Computer(Mage, Generous, [.. way.SkipLast(1)])));

        Campaign beginner = Computer(Mage, Generous, way);
        beginner.State.Armies[^1].Squads[0].Level = Content.Rules.Paths.Level - 1;
        Assert.DoesNotContain(Academy, Built(beginner));

        // Its next step is there for those who are on a path already, and nobody else takes a second one for it.
        string[] all = [.. Content.NeededFor(Content.Buildings[$"{Academy}-2"], []).Select(building => building.Id).Where(building => building != $"{Academy}-2")];
        foreach ((string? path, int step, bool builds) in ((string?, int, bool)[])[(MageAndWarrior, 1, true), (MageAndWarrior, 3, false), ("base:mage-and-rogue", 1, false)])
        {
            Campaign campaign = Computer(Mage, Generous, all);
            Squad mage = campaign.State.Armies[^1].Squads[0];
            (mage.Path, mage.PathStep) = (path, step);
            Assert.Equal(builds, Built(campaign).Contains($"{Academy}-2"));
        }

        static string[] Built(Campaign campaign) =>
            [.. Play(campaign, building => Content.IsAcademy(building), takes: null).OfType<BuildingBegan>().Select(work => work.Building).OfType<string>()];
    }

    /// <summary>A pack without any paths plays as before, and a hall is no building for champions because of them.</summary>
    [Fact]
    public void Halls_stay_what_they_are()
    {
        Assert.All(Content.Buildings.Values.Where(building => building.Paths is not null), building => Assert.Equal(!building.Id.EndsWith("-hall-3", StringComparison.Ordinal) && building.Id != "base:mages-tower-3", Content.IsAcademy(building)));
        Assert.DoesNotContain(Play(Computer(Warrior, Generous with { Paths = System.Collections.Frozen.FrozenDictionary<string, PathDef>.Empty }, "base:mages-school")), happened => happened is PathBegan);
    }

    private static GameContent Weighing(int worth) => Content with { Rules = Content.Rules with { Opponent = Content.Rules.Opponent with { StudyWorth = worth } } };

    private static IReadOnlyList<CampaignEvent> Play(Campaign campaign, Predicate<BuildingDef>? builds = null, Predicate<PathDef>? takes = null)
    {
        while (campaign.State.ActivePlayer != 1)
        {
            campaign.Execute(new EndTurn());
        }

        return CampaignAi.PlayTurn(campaign, builds ?? (_ => false), joins: _ => false, takes: takes);
    }

    private static Campaign Computer(string champion, GameContent content, params string[] buildings) => Computer(champion, content, seed: 1, buildings);

    /// <summary>A computer whose large army is on the way somewhere else, and a champion with the level for a path who stands at its capital with these buildings.</summary>
    private static Campaign Computer(string champion, GameContent content, ulong seed, params string[] buildings)
    {
        MapFile map = CampaignTests.Map(Home, Away);
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Squads = [new SquadSpec(Light)] }, map.Starts[1]] }).StartCampaign(content, seed, humanStart: 0);
        Army army = campaign.State.Armies[1];
        army.Squads.Clear();
        army.Squads.AddRange(Enumerable.Range(0, 14).Select(number => Squad.Fresh(content, campaign.State.TakeId(), number == 0 ? "base:captain" : Light, level: 1)));
        army.Position = new GridPoint(Away.X - 8, Away.Y - 8);
        campaign.State.Players[1].Lord = army.Squads[0].Id;
        campaign.State.Travellers.Clear();
        Site home = campaign.State.Sites[1];
        home.Buildings.Clear();
        home.Buildings.AddRange(buildings);
        Squad hero = Squad.Fresh(content, campaign.State.TakeId(), champion, Content.Rules.Paths.Level);
        hero.Specialization = "base:scouting";
        campaign.State.Armies.Add(new Army { Id = campaign.State.TakeId(), Owner = 1, Position = home.Position, Squads = [hero] });
        campaign.GiveGold(1, 3000);
        return campaign;
    }
}
