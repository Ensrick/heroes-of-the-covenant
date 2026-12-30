using System.Text.Json;
using System.Text.Json.Nodes;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Castles out in the country, and what their lords want. The rules are in docs/design/world.md, "Castles".</summary>
public class CastleTests
{
    private const string Castle = "castle";
    private const string Lair = "lair";
    private const string Village = "village";

    private static readonly GameContent Content = TestContent.WithoutSkills;

    /// <summary>A lord at peace on the way to the east, with a lair and a village in their land, and a second lair far away.</summary>
    private static readonly MapFile Peaceful = CampaignTests.Map(
        Site("capital", "base:capital", 4, 4),
        Site(Castle, "base:castle", 10, 4),
        Site(Lair, "base:bandit-camp", 13, 4, "base:goblin"),
        Site(Village, "base:village", 10, 8),
        Site("far", "base:bandit-camp", 10, 27, "base:goblin"));

    [Fact]
    public void Nobody_can_attack_or_enter_a_castle_at_peace()
    {
        Campaign campaign = Start(Peaceful);
        Site castle = Find(campaign, Castle);
        Assert.True(campaign.IsAtPeace(castle));
        Assert.Equal(campaign.Content.Places["base:castle"].Home!.Count, castle.Home.Count);
        Army army = ArmyOf(campaign, 0);
        TravelPlan visit = campaign.PlanTravel(army, castle.Position)!;
        Assert.Equal((true, false), (visit.EndsAtGate, visit.EndsInBattle));

        // The straight way leads through the castle, so everybody goes around it.
        TravelPlan around = campaign.PlanTravel(army, new GridPoint(12, 4))!;
        Assert.DoesNotContain(around.Path.Steps, step => step.Point == castle.Position);
        Assert.True(campaign.Execute(new MoveArmy(army.Id, new GridPoint(12, 4))).IsDone);
        Assert.Null(campaign.State.Pending);

        // Whoever visits the lord stops beside the castle.
        Assert.True(campaign.Execute(new MoveArmy(army.Id, castle.Position)).IsDone);
        Assert.Null(campaign.State.Pending);
        Assert.True(campaign.Map.Grid.AreAdjacent(army.Position, castle.Position));
        Assert.Equal("refusal.at-peace", campaign.Execute(new MoveArmy(army.Id, castle.Position)).Refusal);
        Assert.True(campaign.IsAtPeace(castle));
    }

    [Fact]
    public void A_lord_asks_for_what_lies_in_their_land_and_for_nothing_else()
    {
        Campaign campaign = Start(Peaceful);
        Site castle = Find(campaign, Castle);
        Assert.Equal([Lair, Village], campaign.WishesOf(castle, 0).Select(wish => wish.Place.Id));
        Assert.All(campaign.WishesOf(castle, 0), wish => Assert.False(wish.IsDone));
        Assert.Null(Find(campaign, "far").Castle);

        // Halfway to the next castle, their land ends.
        Campaign two = Start(Peaceful with { Sites = [.. Peaceful.Sites, Site("other", "base:castle", 10, 10)] });
        Assert.Equal((Castle, "other"), (Find(two, Lair).Castle, Find(two, Village).Castle));
    }

    /// <summary>The lord speaks of the whole land, so whoever sees the castle knows what there is to do.</summary>
    [Fact]
    public void Whoever_sees_a_castle_at_peace_hears_of_every_place_in_its_land()
    {
        MapFile map = Peaceful with { Sites = [.. Peaceful.Sites, Site("behind", "base:raider-fort", 24, 4, "base:goblin")] };
        Campaign campaign = Start(map);
        PlayerView view = campaign.ViewOf(0);
        Assert.True(view.IsAtPeace(Find(view, Castle)));
        Assert.Contains(view.State.Sites, site => site.Id == "behind");
        Assert.DoesNotContain(view.State.Sites, site => site.Id == "far");
        Assert.Equal(campaign.WishesOf(Find(campaign, Castle), 0).Count, view.WishesOf(Find(view, Castle), 0).Count);
    }

    [Fact]
    public void A_lord_joins_whoever_has_done_everything_with_all_who_defend_the_castle()
    {
        Campaign campaign = Start(Peaceful);
        Site castle = Find(campaign, Castle);
        int[] defenders = [.. castle.Home.Select(squad => squad.Id)];
        Assert.DoesNotContain(Go(campaign, 0, Village), happened => happened is CastleJoined);
        Assert.Equal([(Lair, false), (Village, true)], campaign.WishesOf(castle, 0).Select(wish => (wish.Place.Id, wish.IsDone)));
        Assert.True(campaign.IsAtPeace(castle));

        List<CampaignEvent> events = Go(campaign, 0, Lair);
        Assert.Contains(new CastleJoined(Castle, 0), events);
        Assert.Contains(new SiteTaken(Castle, Player.Nobody, 0), events);
        Assert.Equal(0, castle.Owner);
        Assert.Equal(defenders, castle.Home.Select(squad => squad.Id));
        Assert.False(campaign.IsAtPeace(castle));
        Assert.True(campaign.Execute(new MoveArmy(ArmyOf(campaign, 0).Id, castle.Position)).IsDone);
    }

    /// <summary>Creatures come back to a lair, but whoever has beaten them once has done what they were asked for.</summary>
    [Fact]
    public void Nobody_has_to_clear_the_same_lair_twice()
    {
        Campaign campaign = Start(Peaceful);
        Go(campaign, 0, Lair);
        Site lair = Find(campaign, Lair);
        Assert.Contains(Lair, campaign.State.Players[0].Cleared);
        lair.Guards.Add(Squad.Fresh(Content, campaign.State.TakeId(), "base:goblin", level: 1));
        Site castle = Find(campaign, Castle);
        Assert.True(campaign.WishesOf(castle, 0).Single(wish => wish.Place == lair).IsDone);
        Assert.False(campaign.WishesOf(castle, 1).Single(wish => wish.Place == lair).IsDone);
        Assert.Contains(new CastleJoined(Castle, 0), Go(campaign, 0, Village));
    }

    [Fact]
    public void A_lord_without_any_wishes_stays_at_peace_with_everybody()
    {
        Campaign campaign = Start(CampaignTests.Map(Site(Castle, "base:castle", 10, 4)));
        for (int turn = 0; turn < 3; turn++)
        {
            CampaignTests.PlayRound(campaign);
        }

        Assert.True(campaign.IsAtPeace(campaign.State.Sites[0]));
    }

    /// <summary>The people of the castle are gone while others hold it, and come back for whoever has freed it.</summary>
    [Fact]
    public void Marauders_hold_a_castle_until_somebody_beats_them_and_then_its_people_come_back()
    {
        Campaign campaign = Start(CampaignTests.Map(Site("capital", "base:capital", 4, 4), Site(Castle, "base:castle", 8, 4, "base:goblin")));
        Site castle = Find(campaign, Castle);
        Assert.False(campaign.IsAtPeace(castle));
        Assert.Empty(castle.Home);
        Assert.Contains(new SiteTaken(Castle, Player.Nobody, 0), Go(campaign, 0, Castle));
        Assert.Empty(castle.Home);
        for (int turn = 0; turn <= campaign.Content.Rules.Garrisons.HomeNewOwner + 1; turn++)
        {
            CampaignTests.PlayRound(campaign);
        }

        Assert.NotEmpty(castle.Home);
        Assert.Equal(0, castle.Owner);
    }

    [Fact]
    public void A_computer_player_neither_attacks_a_castle_at_peace_nor_waits_for_it()
    {
        Campaign campaign = Peaceful.StartCampaign(Content, 1, humanStart: null);
        for (int turn = 0; turn < 12 && campaign.State.Winner is null; turn++)
        {
            Assert.DoesNotContain(CampaignAi.PlayTurn(campaign), happened => happened is BattleBegan battle && battle.Target == new GridPoint(10, 4) && campaign.State.Sites.Single(site => site.Id == Castle).Owner == Player.Nobody);
        }
    }

    [Fact]
    public void A_saved_game_knows_whose_land_it_is_and_what_has_been_done()
    {
        Campaign campaign = Start(Peaceful);
        Go(campaign, 0, Lair);
        string file = Path.Combine(Path.GetTempPath(), $"covenant-castle-{Guid.NewGuid()}.json");
        try
        {
            SaveFile.Write(file, Peaceful, campaign.State);
            Campaign loaded = SaveFile.Load(file, Content).Campaign;
            Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
            Assert.Equal(campaign.WishesOf(Find(campaign, Castle), 0).Select(wish => (wish.Place.Id, wish.IsDone)), loaded.WishesOf(Find(loaded, Castle), 0).Select(wish => (wish.Place.Id, wish.IsDone)));
        }
        finally
        {
            File.Delete(file);
        }
    }

    /// <summary>Two to four in the vicinity of every capital, and eight to sixteen farther out that marauders hold.</summary>
    [Theory]
    [InlineData(2, 2, 8, 24)]
    [InlineData(4, 3, 16, 8)]
    [InlineData(8, 4, 16, 3)]
    public void Random_worlds_have_castles_at_peace_close_by_and_others_far_away(int players, int near, int far, int worlds)
    {
        Parallel.For(0, worlds, new ParallelOptions { MaxDegreeOfParallelism = 4 }, seed =>
        {
            MapFile map = MapGenerator.Generate(Content, new MapSettings(MapSettings.SizeFor(players), Factions.ForGame(Content, players, (ulong)seed)), (ulong)seed);
            Campaign campaign = map.StartCampaign(Content, 1, humanStart: null);
            Site[] castles = [.. campaign.State.Sites.Where(site => campaign.PlaceOf(site).Kind == PlaceKind.Castle)];
            Site[] peaceful = [.. castles.Where(campaign.IsAtPeace)];
            Assert.Equal((near * players, far), (peaceful.Length, castles.Length - peaceful.Length));
            GridPoint[] starts = [.. map.Starts.Select(start => new GridPoint(start.X, start.Y))];
            List<int[]> ways = [.. starts.Select(start => Pathfinder.CostsFrom(campaign.Map, start))];
            Assert.All(peaceful.CountBy(castle => ways.Index().MinBy(way => way.Item[campaign.Map.Grid.IndexOf(castle.Position)]).Index), start => Assert.Equal(near, start.Value));
            Assert.All(peaceful, castle =>
            {
                IReadOnlyList<Wish> wishes = campaign.WishesOf(castle, 0);
                Assert.InRange(wishes.Count, 2, 7);
                Assert.Contains(wishes, wish => campaign.PlaceOf(wish.Place).Kind == PlaceKind.Lair);
                Assert.Contains(wishes, wish => campaign.PlaceOf(wish.Place).Kind != PlaceKind.Lair);
            });
        });
    }

    [Fact]
    public void Small_worlds_have_no_room_for_castles()
    {
        MapFile map = MapGenerator.Generate(Content, new MapSettings(128, Content.ReadyMadeFactions()), 1);
        Assert.DoesNotContain(map.Sites, site => Content.Places[site.Place].Kind == PlaceKind.Castle);
    }

    [Theory]
    [InlineData("income", "5")]
    [InlineData("followers", "1")]
    [InlineData("recruits", "1")]
    [InlineData("yields", "{ \"food\": 1 }")]
    [InlineData("home", "null")]
    [InlineData("land", "0")]
    public void Nobody_farms_or_trades_in_a_castle_and_somebody_has_to_live_there(string what, string value) =>
        Assert.Contains(ProblemsWith(what, value), problem => problem.StartsWith("base:castle", StringComparison.Ordinal));

    [Theory]
    [InlineData("""{ "into": "base:castle", "followers": 0, "price": 100, "turns": 5 }""")]
    [InlineData("""{ "into": "base:town", "followers": 0, "price": 100, "turns": 5 }""")]
    [InlineData("""{ "into": "base:strong-castle", "followers": 5, "price": 100, "turns": 5 }""")]
    public void A_castle_only_becomes_one_that_more_people_defend(string grows) =>
        Assert.Contains(ProblemsWith("grows", grows), problem => problem.StartsWith("base:castle", StringComparison.Ordinal));

    /// <summary>What a pack is told that changes one thing about castles.</summary>
    private static IReadOnlyList<string> ProblemsWith(string what, string value)
    {
        JsonNode castle = JsonNode.Parse(File.ReadAllText(Path.Combine(Folders.BaseContent, "places.json")), documentOptions: new() { CommentHandling = JsonCommentHandling.Skip })!
            .AsArray().Single(place => (string?)place!["id"] == "base:castle")!.DeepClone();
        castle[what] = JsonNode.Parse(value);
        string folder = Directory.CreateTempSubdirectory("covenant-castle-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "pack.json"), """{ "formatVersion": 1, "id": "test", "name": "Test" }""");
            File.WriteAllText(Path.Combine(folder, "places.json"), new JsonArray(castle).ToJsonString());
            return Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, folder)).Problems;
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static Campaign Start(MapFile map) => map.StartCampaign(Content, 1, humanStart: 0);

    private static MapSite Site(string id, string place, int x, int y, params string[] guards) => new(id, place, id, x, y, 0, [.. guards.Select(unit => new SquadSpec(unit))]);

    private static Site Find(CampaignView campaign, string id) => campaign.State.Sites.Single(site => site.Id == id);

    private static Army ArmyOf(Campaign campaign, int player) => campaign.State.Armies.Single(army => army.Owner == player);

    /// <summary>The army of a player walks to a place and beats whoever is there, however many turns it takes. A castle it besieges first.</summary>
    private static List<CampaignEvent> Go(Campaign campaign, int player, string id)
    {
        List<CampaignEvent> events = [];
        GridPoint goal = Find(campaign, id).Position;
        if (ArmyOf(campaign, player).Squads.Count == 1)
        {
            // Nobody here asks how a battle ends.
            ArmyOf(campaign, player).Squads.AddRange(Enumerable.Range(0, 6).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:cave-troll", level: 20)));
        }

        for (int turn = 0; turn < 10 && ArmyOf(campaign, player).Position != goal; turn++)
        {
            if (campaign.CanBesiege(ArmyOf(campaign, player), Find(campaign, id)))
            {
                campaign.GiveGold(player, campaign.Content.Rules.Sieges!.Price);
                events.AddRange(campaign.Execute(new Besiege(ArmyOf(campaign, player).Id, id)).Events);
            }

            CommandResult march = campaign.Execute(new MoveArmy(ArmyOf(campaign, player).Id, goal));
            events.AddRange(march.Events);
            if (campaign.State.Pending is not null)
            {
                Battle battle = campaign.CreatePendingBattle();
                BattleAi.PlayOut(battle);
                events.AddRange(campaign.FinishPendingBattle(battle).Events);
            }

            if (ArmyOf(campaign, player).Position != goal)
            {
                events.AddRange(CampaignTests.PlayRound(campaign));
            }
        }

        return events;
    }
}
