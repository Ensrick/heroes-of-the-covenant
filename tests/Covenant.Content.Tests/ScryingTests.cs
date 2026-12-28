using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>What a player sees through the magic of a town, how often, and what stays hidden. The rules are in docs/design/settlements.md, "Scrying".</summary>
public sealed class ScryingTests : IDisposable
{
    private const string First = "base:scrying-chamber";
    private const string Second = "base:scrying-chamber-2";
    private const string Third = "base:scrying-chamber-3";
    private const string Goblin = "base:goblin";
    private const string Ranger = "base:ranger";
    private const string Rogue = "base:rogue";
    private const string TooSoon = "refusal.scried";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly ScryRules Rules = Content.Rules.Scrying;
    private static readonly int Reach = Rules.Reach / Torus.StraightStep;
    private static readonly int Sight = Rules.Sight / Torus.StraightStep;
    private static readonly MapSite West = new("west", "base:capital", "West", 4, 4, 0, []);
    private static readonly MapSite East = new("east", "base:capital", "East", 60, 60, 0, []);

    /// <summary>Far out of sight of the capital, and of whatever else the first player has.</summary>
    private static readonly GridPoint Spot = new(4 + 32, 4);
    private static readonly MapSite Den = new("den", "base:wolf-den", "Den", Spot.X + 3, Spot.Y, 100, [new SquadSpec("base:wolf")]);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-scrying-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Magic_shows_the_land_the_places_and_who_is_there_until_the_turn_ends()
    {
        Campaign campaign = Start(First);
        Army rivals = Rivals(campaign, new GridPoint(Spot.X, Spot.Y + Sight), Goblin);
        PlayerView view = campaign.ViewOf(0);
        Assert.False(view.IsExplored(Spot) || view.IsInSight(Spot) || view.SiteAt(new GridPoint(Den.X, Den.Y)) is not null || view.State.Armies.Contains(rivals));

        CommandResult result = campaign.Execute(new Scry(West.Id, Spot));
        Assert.Equal([new SpotScried(0, West.Id, Spot)], result.Events);
        view = campaign.ViewOf(0);
        Assert.All(
            Enumerable.Range(0, campaign.Map.Grid.Count).Select(campaign.Map.Grid.PointAt).Where(tile => campaign.Map.Grid.Distance(Spot, tile) <= Rules.Sight),
            tile => Assert.True(view.IsExplored(tile) && view.IsInSight(tile)));
        Assert.False(view.IsExplored(new GridPoint(Spot.X, Spot.Y + Sight + 1)));
        Assert.Equal("base:wolf", Assert.Single(view.SiteAt(new GridPoint(Den.X, Den.Y))!.Guards).Unit);

        // A place would overlook a single squad from so far away. Magic does not.
        Assert.Contains(rivals, view.State.Armies);
        Assert.True(campaign.VisibilityOf(rivals.Squads) < Rules.Sight);

        // What was there is remembered like everything else that somebody has seen, and nothing new comes to it.
        int turn = campaign.State.Turn;
        campaign.Execute(new EndTurn());
        view = campaign.ViewOf(0);
        Assert.Equal((false, true, turn), (view.IsInSight(Spot), view.IsExplored(Spot), view.SeenOn(Spot)));
        Assert.DoesNotContain(rivals, view.State.Armies);
        Assert.Equal((rivals.Id, turn), (Assert.Single(view.OutOfSight).Id, view.SeenOn(view.SiteAt(new GridPoint(Den.X, Den.Y))!)));
        CampaignTests.PlayOthers(campaign);
        Assert.Equal((0, turn), (campaign.State.ActivePlayer, campaign.ViewOf(0).SeenOn(Spot)));
        Assert.Empty(campaign.ViewOf(0).OutOfSight);
    }

    [Theory]
    [InlineData(3, First)]
    [InlineData(2, First, Second)]
    [InlineData(1, First, Second, Third)]
    public void Every_step_does_it_more_often(int every, params string[] buildings)
    {
        Campaign campaign = Start(buildings);
        Site west = campaign.State.Sites[0];
        for (int time = 0; time < 2; time++)
        {
            Assert.Equal(new ScryOffer(every, 0, null), campaign.ScryingAt(west));
            Assert.True(campaign.Execute(new Scry(West.Id, Spot)).IsDone);
            for (int wait = every; wait > 0; wait--)
            {
                Assert.Equal(new ScryOffer(every, wait, TooSoon), campaign.ScryingAt(west));
                Assert.Equal(TooSoon, campaign.Execute(new Scry(West.Id, Spot)).Refusal);
                CampaignTests.PlayRound(campaign);
            }
        }
    }

    /// <summary>The turns since the last time count for the next step as well, so nobody waits longer because they have built it.</summary>
    [Fact]
    public void A_further_step_is_ready_as_if_it_had_always_been_there()
    {
        Campaign campaign = Start(First);
        Site west = campaign.State.Sites[0];
        Assert.True(campaign.Execute(new Scry(West.Id, Spot)).IsDone);
        CampaignTests.PlayRound(campaign);
        Assert.Equal(new ScryOffer(3, 2, TooSoon), campaign.ScryingAt(west));
        west.Buildings.Add(Second);
        Assert.Equal(new ScryOffer(2, 1, TooSoon), campaign.ScryingAt(west));
        west.Buildings.Add(Third);
        Assert.Equal(new ScryOffer(1, 0, null), campaign.ScryingAt(west));
    }

    [Fact]
    public void The_spot_has_to_be_in_reach_of_the_town_and_the_town_has_to_be_their_own()
    {
        Campaign campaign = Start(First);
        Refuse("refusal.too-far-to-scry", West.Id, new GridPoint(West.X + Reach + 1, West.Y));
        Refuse("refusal.not-your-place", East.Id, Spot);
        Refuse("refusal.not-your-place", Den.Id, Spot);
        Refuse("refusal.not-your-place", "nowhere", Spot);
        Refuse("refusal.no-scrying", West.Id, Spot, Start());

        // The world is round, so the other way counts too, and a spot has only one name.
        Assert.True(campaign.Execute(new Scry(West.Id, new GridPoint(West.X, West.Y - Reach))).IsDone);
        Assert.Equal(new Vision(1, new GridPoint(West.X, West.Y - Reach + campaign.Map.Grid.Height)), campaign.State.Sites[0].Vision);
        Campaign other = Start(First);
        Assert.True(other.Execute(new Scry(West.Id, new GridPoint(West.X + Reach, West.Y))).IsDone);

        void Refuse(string refusal, string site, GridPoint spot, Campaign? where = null)
        {
            ulong before = (where ?? campaign).State.Hash();
            CommandResult result = (where ?? campaign).Execute(new Scry(site, spot));
            Assert.Equal((refusal, 0, before), (result.Refusal, result.Events.Count, (where ?? campaign).State.Hash()));
        }
    }

    /// <summary>The same who hide from spies. Somebody who stands close by sees them all the same.</summary>
    [Theory]
    [InlineData(Ranger, Ranger, Ranger)]
    [InlineData(Rogue)]
    [InlineData(Goblin, Goblin, Goblin, Goblin, Rogue)]
    public void Whoever_hides_stays_hidden(params string[] units)
    {
        Campaign campaign = Start(First);
        Army hiding = Rivals(campaign, Spot, units);
        Assert.True(campaign.Hides(hiding.Squads));
        campaign.Execute(new Scry(West.Id, Spot));
        PlayerView view = campaign.ViewOf(0);
        Assert.True(view.IsInSight(Spot));
        Assert.DoesNotContain(view.State.Armies, army => army.Owner == 1);
        Assert.False(campaign.Sees(0, hiding));
        campaign.State.Armies[0].Position = new GridPoint(Spot.X + 1, Spot.Y);
        Assert.Contains(hiding, campaign.ViewOf(0).State.Armies);
    }

    /// <summary>Nobody sees through the magic of somebody else, or hears that anybody has looked at them.</summary>
    [Fact]
    public void Nobody_else_ever_knows_of_it()
    {
        Campaign campaign = Start(First);
        Assert.True(campaign.Execute(new Scry(West.Id, new GridPoint(West.X + Reach, West.Y))).IsDone);
        PlayerView rival = campaign.ViewOf(1);
        Assert.False(rival.IsInSight(Spot) || rival.IsExplored(Spot));
        Assert.Empty(rival.VisionsOf(0));
        Assert.Empty(campaign.VisionsOf(1));

        // They see the town itself, and what stands there, but not where its owner has looked.
        campaign.State.Armies[1].Position = new GridPoint(West.X + 2, West.Y);
        campaign.Execute(new EndTurn());
        Site seen = campaign.ViewOf(1).SiteAt(new GridPoint(West.X, West.Y))!;
        Assert.Contains(First, seen.Buildings);
        Assert.Null(seen.Vision);
    }

    [Fact]
    public void It_ends_when_the_town_is_lost_or_damaged()
    {
        Campaign campaign = Start(First);
        Site west = campaign.State.Sites[0];
        campaign.Execute(new Scry(West.Id, Spot));
        Assert.Equal([Spot], campaign.VisionsOf(0));
        west.Rests = 1;
        Assert.Empty(campaign.VisionsOf(0));
        Assert.False(campaign.ViewOf(0).IsInSight(Spot));
        Assert.Equal("refusal.damaged", campaign.ScryingAt(west)!.Refusal);
        west.Vision = null;
        Assert.Equal("refusal.damaged", campaign.Execute(new Scry(West.Id, Spot)).Refusal);
        west.Rests = 0;
        campaign.Execute(new Scry(West.Id, Spot));

        // Whoever takes the town does not learn where the others have looked, and does not wait because they did.
        campaign.State.Armies[0].Position = new GridPoint(20, 20);
        Rivals(campaign, new GridPoint(West.X + 2, West.Y), Goblin, Goblin, Goblin, Goblin);
        west.Guards.Clear();
        west.Home.Clear();
        campaign.Execute(new EndTurn());
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[1].Id, west.Position)).IsDone);
        Assert.Equal((1, null), (west.Owner, west.Vision));
        Assert.Empty(campaign.VisionsOf(1));
        Assert.True(campaign.Execute(new Scry(West.Id, Spot)).IsDone);
        Assert.True(campaign.ViewOf(1).IsInSight(Spot));
        Assert.False(campaign.ViewOf(0).IsInSight(Spot));
    }

    /// <summary>Two chambers are two questions, and each town waits for its own.</summary>
    [Fact]
    public void Every_town_with_a_chamber_shows_a_spot_of_its_own()
    {
        Campaign campaign = Start([Den, new MapSite("town", "base:town", "Town", 40, 40, 0, [])], First);
        Site town = campaign.State.Sites.Single(site => site.Id == "town");
        town.Owner = 0;
        town.Buildings.Add(First);
        GridPoint other = new(town.Position.X, town.Position.Y - 20);
        Assert.True(campaign.Execute(new Scry(West.Id, Spot)).IsDone);
        Assert.Null(campaign.ScryingAt(town)!.Refusal);
        Assert.True(campaign.Execute(new Scry(town.Id, other)).IsDone);
        PlayerView view = campaign.ViewOf(0);
        Assert.Equal([Spot, other], view.VisionsOf(0));
        Assert.True(view.IsInSight(Spot) && view.IsInSight(other));
    }

    /// <summary>A game goes on where it was, and a file from before there was any magic of this kind says nothing about it.</summary>
    [Fact]
    public void A_save_keeps_it_and_older_ones_know_nothing_of_it()
    {
        MapFile map = Map([Den]);
        Campaign campaign = map.StartCampaign(Content, 1, humanStart: 0);
        campaign.State.Sites[0].Buildings.Add(First);
        ulong before = campaign.State.Hash();
        string file = Path.Combine(_folder, "scrying.save.json");
        SaveFile.Write(file, map, campaign.State);
        File.WriteAllLines(file, File.ReadAllLines(file).Where(line => !line.Contains("\"vision\"", StringComparison.Ordinal)));
        Assert.Equal(before, SaveFile.Load(file, Content).Campaign.State.Hash());

        campaign.Execute(new Scry(West.Id, Spot));
        SaveFile.Write(file, map, campaign.State);
        Campaign loaded = SaveFile.Load(file, Content).Campaign;
        Assert.Equal((campaign.State.Hash(), campaign.State.Sites[0].Vision), (loaded.State.Hash(), loaded.State.Sites[0].Vision));
        Assert.True(loaded.ViewOf(0).IsInSight(Spot));
        CampaignTests.PlayRound(campaign);
        CampaignTests.PlayRound(loaded);
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        Assert.Equal(new ScryOffer(3, 2, TooSoon), loaded.ScryingAt(loaded.State.Sites[0]));

        foreach (Vision broken in (Vision[])[new(0, Spot), new(99, Spot), new(1, new GridPoint(-1, 4)), new(1, new GridPoint(4, 4000))])
        {
            campaign.State.Sites[0].Vision = broken;
            SaveFile.Write(file, map, campaign.State);
            Assert.Contains("a player has looked at a spot", Assert.Throws<ContentException>(() => SaveFile.Load(file, Content)).Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void It_belongs_to_what_two_guilds_have_together_and_needs_no_industry()
    {
        string[] ids = [First, Second, Third];
        Assert.All(ids, id => Assert.True(Content.Buildings[id] is { District: "base:thieves-and-mages", IsService: true, WorksForSquads: false, Pays: false } && Content.DoesSomething(Content.Buildings[id], [], [])));
        Assert.All(ids.SelectMany(id => Content.NeededFor(Content.Buildings[id], [])), building => Assert.Contains(building.District, (string[])["base:thieves-guild", "base:mages-guild", "base:thieves-and-mages"]));
        Assert.Equal((false, true), (Needed(First).Contains("base:thieves-hall-3"), Needed(Second).Contains("base:thieves-hall-3") && Needed(Second).Contains("base:mages-tower-3")));

        static string[] Needed(string id) => [.. Content.NeededFor(Content.Buildings[id], []).Select(building => building.Id)];
    }

    /// <summary>They have no questions yet, so they do not pay for the answers.</summary>
    [Fact]
    public void Computers_do_not_build_what_they_have_no_use_for()
    {
        Campaign campaign = Start();
        campaign.State.Sites.Single(site => site.Id == East.Id).Buildings.AddRange(["base:thieves-hall", "base:thieves-hall-2", "base:mages-tower", "base:mages-tower-2", "base:shared-hall"]);
        campaign.Execute(new EndTurn());
        campaign.GiveGold(1, 5000);
        Assert.Contains(campaign.OffersAt(campaign.State.Sites.Single(site => site.Id == East.Id)), building => building.Id == First);
        Assert.Empty(CampaignAi.PlayTurn(campaign, building => building.Scries > 0).OfType<BuildingBegan>());
    }

    [Fact]
    public void Numbers_that_make_no_sense_say_what_is_wrong()
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        string rules = $"\"scrying\": {{ \"reach\": {Rules.Reach}, \"sight\": {Rules.Sight} }}";
        foreach ((string file, string before, string after, string problem) in ((string, string, string, string)[])
        [
            ("rules.json", rules, "\"scrying\": { \"reach\": -1 }", "rules: scrying.reach is -1, outside 0 to 3000"),
            ("rules.json", rules, "\"scrying\": { \"sight\": 3001 }", "rules: scrying.sight is 3001, outside 0 to 3000"),
            ("buildings.json", "\"scries\": 3", "\"scries\": 101", "base:scrying-chamber: scries is 101, outside 0 to 100"),
            ("buildings.json", "\"scries\": 1", "\"scries\": -1", "base:scrying-chamber-3: scries is -1, outside 0 to 100"),
            ("buildings.json", "\"scries\": 1", "\"scries\": 2", "base:scrying-chamber-3: 'scries' has to be less than the 2 turns of what it extends."),
        ])
        {
            string own = File.ReadAllText(Path.Combine(Folders.BaseContent, file));
            Assert.Contains(before, own, StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(_folder, file), own.Replace(before, after, StringComparison.Ordinal));
            Assert.Contains(problem, Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Message, StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(_folder, file), own);
        }
    }

    /// <summary>The first player has a capital in the west with these buildings.</summary>
    private static Campaign Start(params string[] buildings) => Start([Den], buildings);

    private static Campaign Start(MapSite[] others, params string[] buildings)
    {
        Campaign campaign = Map(others).StartCampaign(Content, 1, humanStart: 0);
        campaign.State.Travellers.Clear();
        campaign.State.Sites[0].Buildings.AddRange(buildings);
        return campaign;
    }

    /// <summary>Large enough for the reach of a town. The players begin in two corners of it, which are not next to each other on a round world.</summary>
    private static MapFile Map(MapSite[] others)
    {
        MapFile map = CampaignTests.Map([West, .. others, East]);
        return map with { Rows = [.. Enumerable.Repeat(new string('.', 128), 128)], Starts = [map.Starts[0], map.Starts[1] with { X = East.X, Y = East.Y }] };
    }

    /// <summary>The army of the other player, with these squads.</summary>
    private static Army Rivals(Campaign campaign, GridPoint position, params string[] units)
    {
        Army army = campaign.State.Armies[1];
        army.Position = position;
        army.Squads.Clear();
        army.Squads.AddRange(units.Select(unit => Squad.Fresh(Content, campaign.State.TakeId(), unit, level: 1)));
        return army;
    }
}
