using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>When this happens, do that: what the maker of a map can plan.</summary>
public sealed class EventTests : IDisposable
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly EventCause AtOnce = new();
    private static readonly EventEffect Nothing = new();

    /// <summary>South of the first army, which starts at (4, 4).</summary>
    private static readonly GridPoint Here = new(4, 12);

    private readonly string _file = Path.GetTempFileName();

    public void Dispose() => File.Delete(_file);

    [Fact]
    public void It_happens_once_to_every_player_in_their_own_turn()
    {
        Campaign campaign = Start(Plan(new EventCause(Turn: 2), Nothing));
        Assert.Equal([new EventHappened(0, "event")], StoryOf(CampaignTests.PlayRound(campaign)));
        Assert.Equal([new EventHappened(1, "event")], StoryOf(CampaignTests.PlayRound(campaign)));
        Assert.Empty(StoryOf(CampaignTests.PlayRound(campaign)));
        Assert.All(campaign.State.Players, player => Assert.Equal([new JournalEntry(2, "event")], player.Journal));
    }

    [Fact]
    public void Whatever_is_for_the_first_turn_happens_before_anyone_moves()
    {
        Campaign campaign = Start(Plan(AtOnce, new EventEffect(Gold: 30)));
        Assert.Equal(Content.Rules.StartingGold + 30, campaign.State.Players[0].Gold);
        Assert.Equal(Content.Rules.StartingGold, campaign.State.Players[1].Gold);
        campaign.Execute(new EndTurn());
        Assert.Equal(Content.Rules.StartingGold + 30, campaign.State.Players[1].Gold);
    }

    [Fact]
    public void It_can_be_for_one_player_or_only_for_the_first()
    {
        Campaign campaign = Start(
            Plan(new EventCause(IsForFirst: true), Nothing) with { Id = "first" },
            Plan(new EventCause(Player: 1), Nothing) with { Id = "chaos" });
        campaign.Execute(new EndTurn());
        Assert.Equal(["first"], campaign.State.Players[0].Journal.Select(entry => entry.Event));
        Assert.Equal(["chaos"], campaign.State.Players[1].Journal.Select(entry => entry.Event));
    }

    [Fact]
    public void Nobody_loses_more_gold_than_they_have()
    {
        Campaign campaign = Start(Plan(AtOnce, new EventEffect(Gold: -100_000)));
        Assert.Equal(0, campaign.State.Players[0].Gold);
    }

    [Fact]
    public void An_army_stops_when_its_player_is_told_something_and_can_go_on()
    {
        GridPoint goal = new(4, 14);
        Campaign campaign = Start(Plan(new EventCause(Within: 2), new EventEffect("Who goes there?")));
        Army army = campaign.State.Armies[0];
        Assert.Single(StoryOf(campaign.Execute(new MoveArmy(army.Id, goal)).Events));
        Assert.Equal(new GridPoint(4, 10), army.Position);
        Assert.Empty(StoryOf(campaign.Execute(new MoveArmy(army.Id, goal)).Events));
        Assert.Equal(goal, army.Position);
    }

    [Fact]
    public void An_army_does_not_stop_for_a_secret()
    {
        GridPoint goal = new(4, 14);
        Campaign campaign = Start(Plan(new EventCause(Within: 2), Nothing));
        Assert.Single(StoryOf(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, goal)).Events));
        Assert.Equal(goal, campaign.State.Armies[0].Position);
    }

    [Fact]
    public void Taking_a_place_can_set_it_off()
    {
        MapFile map = CampaignTests.Map(new MapSite("mill", "base:village", "Mill", 8, 4, 0, []));
        Campaign campaign = CampaignTests.Start(map with { Events = [Plan(new EventCause(Holds: "mill"), Nothing)] });
        Assert.Empty(campaign.State.Players[0].Journal);
        Assert.Single(StoryOf(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, new GridPoint(8, 4))).Events));
    }

    [Fact]
    public void Taking_any_place_of_a_kind_can_set_it_off()
    {
        MapFile map = CampaignTests.Map(new MapSite("mill", "base:village", "Mill", 8, 4, 0, []));
        Campaign campaign = CampaignTests.Start(map with
        {
            Events = [Plan(new EventCause(HoldsAny: PlaceKind.Village), Nothing), Plan(new EventCause(HoldsAny: PlaceKind.Temple), Nothing) with { Id = "temple" }],
        });
        Assert.Empty(campaign.State.Players[0].Journal);
        Assert.Equal([new EventHappened(0, "event")], StoryOf(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, new GridPoint(8, 4))).Events));
    }

    /// <summary>The second player is led by the computer.</summary>
    [Fact]
    public void Explanations_are_for_people_and_hold_no_army_up()
    {
        GridPoint goal = new(4, 14);
        Campaign campaign = Start(
            Plan(new EventCause(Within: 2), new EventEffect("Look around!")) with { IsLesson = true },
            Plan(new EventCause(Turn: 2), new EventEffect("Spring has come")) with { Id = "spring" },
            Plan(new EventCause(After: "spring"), new EventEffect("Take a village.")) with { Id = "village", IsLesson = true });
        Assert.Equal([new EventHappened(0, "event")], StoryOf(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, goal)).Events));
        Assert.Equal(goal, campaign.State.Armies[0].Position);
        Assert.Equal([new EventHappened(0, "spring"), new EventHappened(0, "village")], StoryOf(CampaignTests.PlayRound(campaign)));
        Assert.Equal([new EventHappened(1, "spring")], StoryOf(CampaignTests.PlayRound(campaign)));
    }

    /// <summary>The map that explains the game is also one of those on which the computer plays against itself.</summary>
    [Fact]
    public void Explanations_change_no_game()
    {
        MapFile map = FirstSteps();
        Assert.All(map.Events, planned => Assert.True(planned.IsLesson));
        MapFile silent = map with { Events = [.. map.Events.Select(planned => planned with { When = new EventCause(Turn: 1000) })] };
        Campaign[] games = [.. ((MapFile[])[map, silent]).Select(each => each.StartCampaign(Content, 5, humanStart: null))];
        while (games[0].State.Turn < 12)
        {
            Array.ForEach(games, game => CampaignAi.PlayTurn(game));
            Assert.Equal(games[1].State.Hash(), games[0].State.Hash());
        }

        Assert.All(games[0].State.Players, player => Assert.Empty(player.Journal));
    }

    /// <summary>Whoever plays there for the first time reads a few short texts, each at the right moment, about something that they can see.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void The_first_map_explains_the_game_to_whoever_starts_there(int start)
    {
        MapFile map = FirstSteps();
        MapEvent[] lessons = [.. map.Events.Where(planned => planned.When.Player == start)];
        Assert.InRange(lessons.Length, 5, 7);
        Assert.Equal(map.Events.Count / map.Starts.Count, lessons.Length);
        Campaign campaign = map.StartCampaign(Content, 1, humanStart: start);
        CampaignTests.PlayOthers(campaign);
        Assert.Equal([lessons[0].Id], campaign.State.Players[start].Journal.Select(entry => entry.Event));
        PlayerView view = campaign.ViewOf(start);
        GridPoint capital = view.State.Sites.Single(site => site.Owner == start).Position;
        Assert.All(lessons, lesson =>
        {
            Assert.InRange(lesson.Then.Message.Split(['.', ':', '!', '?'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length, 2, 5);
            Assert.InRange(lesson.Then.Message.Length, 80, 330);
            Assert.Null(view.SiteAt(lesson.Position));

            // A village is in sight when somebody takes it. The closest one is the most likely.
            Assert.True(
                lesson.When.HoldsAny == PlaceKind.Village
                    ? view.Map.Grid.Distance(lesson.Position, view.State.Sites.Where(site => view.PlaceOf(site).Kind == PlaceKind.Village).MinBy(site => view.Map.Grid.Distance(site.Position, capital))!.Position) < 300
                    : view.IsInSight(lesson.Position),
                $"nobody sees what {lesson.Id} is about");
        });

        // All of them come, at the latest once the player has a place of each kind and a few turns are over.
        foreach (PlaceKind kind in (PlaceKind[])[PlaceKind.Temple, PlaceKind.Village, PlaceKind.Hamlet])
        {
            campaign.State.Sites.First(site => campaign.PlaceOf(site).Kind == kind).Owner = start;
        }

        while (campaign.State.Turn < 10)
        {
            Assert.True(campaign.Execute(new EndTurn()).IsDone);
        }

        Assert.Equal(lessons.Select(lesson => lesson.Id).Order(), campaign.State.Players[start].Journal.Select(entry => entry.Event).Order());
    }

    [Fact]
    public void One_thing_can_wait_for_another()
    {
        Campaign campaign = Start(
            Plan(new EventCause(After: "warning"), Nothing) with { Id = "storm" },
            Plan(new EventCause(Turn: 2), Nothing) with { Id = "warning" });
        Assert.Equal([new EventHappened(0, "warning"), new EventHappened(0, "storm")], StoryOf(CampaignTests.PlayRound(campaign)));
        Assert.Equal([new EventHappened(1, "warning"), new EventHappened(1, "storm")], StoryOf(CampaignTests.PlayRound(campaign)));

        // What happens only once counts for everyone.
        campaign = Start(
            Plan(new EventCause(After: "warning"), Nothing) with { Id = "storm" },
            Plan(new EventCause(IsForFirst: true), Nothing) with { Id = "warning" });
        Assert.Equal([new EventHappened(1, "storm")], StoryOf(campaign.Execute(new EndTurn()).Events));
    }

    [Fact]
    public void Troops_join_the_player_and_creatures_belong_to_nobody()
    {
        FactionDef dwarves = Content.Factions["base:order"] with { Races = ["base:dwarf", "base:dwarf", "base:dwarf"] };
        EventEffect then = new(Troops: [new SquadSpec("base:archer", 2), new SquadSpec("base:captain")], Creatures: [new SquadSpec("base:ogre")]);
        MapFile map = CampaignTests.Map() with { Events = [Plan(new EventCause(Player: 0, Turn: 2), then)] };
        Campaign campaign = CampaignTests.Start(map with { Starts = [map.Starts[0] with { Faction = dwarves }, map.Starts[1]] });
        List<CampaignEvent> events = CampaignTests.PlayRound(campaign);

        Army troops = campaign.ArmyAt(Here)!;
        Assert.Equal(0, troops.Owner);
        Assert.Equal([(Content.VersionFor(dwarves, "base:archer"), 2), ("base:captain", 1)], troops.Squads.Select(squad => (squad.Unit, squad.Level)));
        Assert.NotEqual("base:archer", troops.Squads[0].Unit);
        Army band = campaign.FindArmy(events.OfType<BandSetOut>().Single().Army)!;
        Assert.Equal(Player.Nobody, band.Owner);
        Assert.True(campaign.Map.Grid.AreAdjacent(Here, band.Position));
        Assert.Equal("base:ogre", Assert.Single(band.Squads).Unit);
    }

    [Fact]
    public void An_army_that_finds_no_room_waits()
    {
        Campaign campaign = Start(Plan(new EventCause(Player: 0, Turn: 2), new EventEffect(Troops: [new SquadSpec("base:archer")])));
        List<Army> crowd = [.. campaign.Map.Grid.TilesWithin(Here, Torus.DiagonalStep).Select(tile => CampaignTests.Reinforcement(campaign, tile, 1))];
        Assert.Equal(9, crowd.Count);
        Assert.Empty(StoryOf(CampaignTests.PlayRound(campaign)));
        Assert.Single(StoryOf(campaign.Execute(new MoveArmy(crowd[^1].Id, new GridPoint(4, 20))).Events));
    }

    [Fact]
    public void It_can_show_land_that_nobody_has_seen()
    {
        MapFile map = CampaignTests.Map(new MapSite("mill", "base:village", "Mill", 26, 4, 0, []));
        MapEvent planned = Plan(new EventCause(Player: 0, Turn: 2), new EventEffect(Reveals: 6)) with { X = 28, Y = 4 };
        Campaign campaign = CampaignTests.Start(map with { Events = [planned] });
        Assert.Null(campaign.ViewOf(0).SiteAt(new GridPoint(26, 4)));
        CampaignTests.PlayRound(campaign);
        PlayerView view = campaign.ViewOf(0);
        Assert.Equal("Mill", view.SiteAt(new GridPoint(26, 4))?.Name);
        Assert.True(view.IsExplored(new GridPoint(28, 10)));
        Assert.False(view.IsExplored(new GridPoint(28, 11)));
    }

    [Fact]
    public void It_can_end_the_game()
    {
        Campaign campaign = Start(Plan(new EventCause(Player: 1), new EventEffect(Ending: EventEnding.Victory)));
        Assert.Contains(new CampaignEnded(1), campaign.Execute(new EndTurn()).Events);
        Assert.Equal(1, campaign.State.Winner);
        Assert.All(campaign.State.Players, player => Assert.False(player.IsDefeated));
        Assert.Equal("refusal.game-over", campaign.Execute(new EndTurn()).Refusal);

        Assert.Equal(1, Start(Plan(new EventCause(Player: 0), new EventEffect(Ending: EventEnding.Defeat))).State.Winner);
    }

    [Fact]
    public void Others_go_on_after_a_defeat_and_can_wait_for_it()
    {
        MapFile map = CampaignTests.Map();
        map = map with
        {
            Starts = [.. map.Starts, new MapStart(Content.Factions["base:order"] with { Culture = "base:celtic" }, 40, 8, [new SquadSpec("base:archer")])],
            Events =
            [
                Plan(new EventCause(Player: 1, Turn: 2), new EventEffect(Ending: EventEnding.Defeat)) with { Id = "end" },
                Plan(new EventCause(Fallen: 1), Nothing) with { Id = "news" },
            ],
        };
        Campaign campaign = CampaignTests.Start(map);
        Assert.Empty(StoryOf(CampaignTests.PlayRound(campaign)));
        Assert.Equal([new EventHappened(1, "end"), new EventHappened(2, "news"), new EventHappened(0, "news")], StoryOf(CampaignTests.PlayRound(campaign)));
        Assert.Null(campaign.State.Winner);
        Assert.DoesNotContain(campaign.State.Armies, army => army.Owner == 1);
    }

    [Fact]
    public void Nobody_can_look_up_what_is_planned()
    {
        Campaign campaign = Start(Plan(new EventCause(Turn: 2), new EventEffect("Beware!", Creatures: [new SquadSpec("base:wolf")])));
        Assert.Empty(campaign.ViewOf(0).State.Events);
        CampaignTests.PlayRound(campaign);
        MapEvent known = Assert.Single(campaign.ViewOf(0).State.Events);
        Assert.Equal("Beware!", known.Then.Message);
        Assert.Null(known.Then.Creatures);
        Assert.Equal(new EventCause(), known.When);
        Assert.Empty(campaign.ViewOf(1).State.Events);
        Assert.Empty(campaign.ViewOf(1).State.Players[0].Journal);
    }

    [Fact]
    public void A_saved_game_remembers_what_has_happened()
    {
        MapFile map = CampaignTests.Map() with
        {
            Events = [Plan(AtOnce, new EventEffect(Gold: 10)), Plan(new EventCause(Turn: 3), new EventEffect(Troops: [new SquadSpec("base:archer")])) with { Id = "later" }],
        };
        Campaign original = CampaignTests.Start(map);
        SaveFile.Write(_file, map, original.State);
        Campaign loaded = SaveFile.Load(_file, Content).Campaign;
        Assert.Equal(original.State.Hash(), loaded.State.Hash());
        for (int round = 0; round < 3; round++)
        {
            Assert.Equal(StoryOf(CampaignTests.PlayRound(original)), StoryOf(CampaignTests.PlayRound(loaded)));
        }

        Assert.Equal(original.State.Hash(), loaded.State.Hash());
        Assert.Equal(["event", "later"], loaded.State.Players[0].Journal.Select(entry => entry.Event));
    }

    [Fact]
    public void A_map_file_only_says_what_is_unusual()
    {
        MapFile map = CampaignTests.Map() with { Events = [Plan(new EventCause(Turn: 3), new EventEffect("Hello"))] };
        string json = map.ToJson();
        Assert.All((string[])["turn", "message"], name => Assert.Contains($"\"{name}\"", json, StringComparison.Ordinal));
        Assert.All((string[])["within", "holds", "gold", "troops", "ending", "kind", "level"], name => Assert.DoesNotContain($"\"{name}\"", json, StringComparison.Ordinal));
        File.WriteAllText(_file, json);
        Assert.Equal(map.Events, MapFile.Load(_file, Content).Events);
    }

    [Fact]
    public void Plans_that_cannot_work_are_refused()
    {
        Assert.Contains("a faction that is not", ProblemOf(new EventCause(Player: 2), Nothing), StringComparison.Ordinal);
        Assert.Contains("a faction that is not", ProblemOf(new EventCause(Fallen: -1), Nothing), StringComparison.Ordinal);
        Assert.Contains("a place that is not", ProblemOf(new EventCause(Holds: "mill"), Nothing), StringComparison.Ordinal);
        Assert.Contains("an event that is not", ProblemOf(new EventCause(After: "storm"), Nothing), StringComparison.Ordinal);
        Assert.Contains("waits for itself", ProblemOf(new EventCause(After: "event"), Nothing), StringComparison.Ordinal);
        Assert.Contains("turn", ProblemOf(new EventCause(Turn: 0), Nothing), StringComparison.Ordinal);
        Assert.Contains("unknown unit", ProblemOf(AtOnce, new EventEffect(Troops: [new SquadSpec("base:nobody")])), StringComparison.Ordinal);

        // An explanation that gave something away would be for people alone.
        MapEvent lesson = Plan(AtOnce, new EventEffect("Look around!")) with { IsLesson = true };
        Assert.Empty((CampaignTests.Map() with { Events = [lesson] }).Check(Content));
        Assert.All(
            (EventEffect[])[Nothing, new("Gold!", Gold: 5), new("Land!", Reveals: 3), new("Help!", Troops: [new SquadSpec("base:archer")]), new("The end", Ending: EventEnding.Victory)],
            then => Assert.Contains("explains the game", Assert.Single((CampaignTests.Map() with { Events = [lesson with { Then = then }] }).Check(Content)), StringComparison.Ordinal));
        Assert.Contains(
            "never happens to the computer",
            Assert.Single((CampaignTests.Map() with { Events = [lesson, Plan(new EventCause(After: "event"), Nothing) with { Id = "later" }] }).Check(Content)),
            StringComparison.Ordinal);

        MapEvent planned = Plan(AtOnce, new EventEffect(Creatures: [new SquadSpec("base:wolf")]));
        MapFile map = CampaignTests.Map() with { Events = [planned] };
        MapFile sea = map with
        {
            Legend = new Dictionary<string, string> { ["."] = "base:grass", ["~"] = "base:sea" },
            Rows = [.. map.Rows.Select((row, y) => y == Here.Y ? $"....~{row[5..]}" : row)],
        };
        Assert.Contains("where nobody can go", Assert.Single(sea.Check(Content)), StringComparison.Ordinal);
        Assert.Empty((sea with { Events = [planned with { Then = Nothing }] }).Check(Content));
        Assert.Contains("outside the map", Assert.Single((map with { Events = [planned with { X = 48 }] }).Check(Content)), StringComparison.Ordinal);
        Assert.Contains("used twice", Assert.Single((map with { Events = [planned, planned] }).Check(Content)), StringComparison.Ordinal);
    }

    [Fact]
    public void Computer_players_get_through_a_map_full_of_events()
    {
        MapFile map = MapFile.LoadAll(Content, Folders.BaseContent)[0];
        MapFile story = map with
        {
            Events =
            [
                .. map.Sites.SelectMany((site, number) => (MapEvent[])
                    [
                        new MapEvent($"near-{number}", "Near", site.X, site.Y, new EventCause(Within: 4), new EventEffect(Gold: 5)),
                        new MapEvent($"taken-{number}", "Taken", site.X, site.Y, new EventCause(Holds: site.Id), new EventEffect(Creatures: [new SquadSpec("base:wolf")], Reveals: 8)),
                        new MapEvent($"help-{number}", "Help", site.X, site.Y, new EventCause(IsForFirst: true, After: $"taken-{number}"), new EventEffect(Troops: [new SquadSpec("base:archer")])),
                    ]),
            ],
        };
        for (ulong seed = 0; seed < 3; seed++)
        {
            Campaign campaign = story.StartCampaign(Content, seed, humanStart: null);
            while (campaign.State.Winner is null && campaign.State.Turn < 30)
            {
                CampaignAi.PlayTurn(campaign);
                Assert.Equal(campaign.State.Armies.Count, campaign.State.Armies.Select(army => army.Position).Distinct().Count());
            }

            Assert.Contains(campaign.State.Players, player => player.Journal.Count > 5);
            Assert.All(campaign.State.Players, player => Assert.Equal(player.Journal.Count, player.Journal.Select(entry => entry.Event).Distinct().Count()));
        }
    }

    private static MapFile FirstSteps() => MapFile.Load(Path.Combine(Folders.BaseContent, "maps", "first-steps.map.json"), Content);

    private static MapEvent Plan(EventCause when, EventEffect then) => new("event", "Event", Here.X, Here.Y, when, then);

    private static Campaign Start(params MapEvent[] events) => CampaignTests.Start(CampaignTests.Map() with { Events = events });

    private static IEnumerable<EventHappened> StoryOf(IEnumerable<CampaignEvent> events) => events.OfType<EventHappened>();

    private static string ProblemOf(EventCause when, EventEffect then) => Assert.Single((CampaignTests.Map() with { Events = [Plan(when, then)] }).Check(Content));
}
