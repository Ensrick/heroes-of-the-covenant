using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Whom a tavern draws, what they tell there, and when the computer builds one. The rules are in docs/design/settlements.md, "The tavern".</summary>
public sealed class TavernTests : IDisposable
{
    private const string Tavern = "base:tavern";
    private const string Second = "base:tavern-2";
    private const string Third = "base:tavern-3";
    private const string Hall = "base:thieves-hall";
    private const string Goblin = "base:goblin";
    private const string Ranger = "base:ranger";
    private const string Rogue = "base:rogue";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly TravellerRules Rules = Content.Rules.Travellers;
    private static readonly MapSite West = new("west", "base:capital", "West", 4, 4, 0, []);
    private static readonly MapSite Town = new("town", "base:town", "Town", 4, 14, 0, []);
    private static readonly MapSite East = new("east", "base:capital", "East", 28, 28, 0, []);
    private static readonly MapSite Den = new("den", "base:wolf-den", "Den", 27, 7, 100, [new SquadSpec("base:wolf")]);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-taverns-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Everyone_who_visits_a_player_comes_to_the_tavern()
    {
        string[] without = [.. PlacesVisited(hasTavern: false).Distinct().Order()];
        Assert.Equal([Town.Id, West.Id], without);
        string[] with = [.. PlacesVisited(hasTavern: true)];
        Assert.True(with.Length > 20 && with.All(place => place == Town.Id), $"They came to {string.Join(", ", with)}.");

        static IEnumerable<string> PlacesVisited(bool hasTavern)
        {
            for (ulong seed = 0; seed < 4; seed++)
            {
                Campaign campaign = Start(seed: seed);
                Site town = campaign.State.Sites[1];
                if (hasTavern)
                {
                    town.Buildings.Add(Tavern);

                    // Whoever has set out before it stood goes on to where they were going.
                    campaign.State.Travellers.ForEach(traveller => traveller.Goal = traveller.Host == 0 ? null : traveller.Goal);
                }

                foreach (TravellerArrived arrived in PlayUntil(campaign, 60).OfType<TravellerArrived>().Where(arrived => arrived.Player == 0))
                {
                    yield return arrived.Site;
                }
            }
        }
    }

    /// <summary>It brings nobody more visits, and takes none from anybody. With a single place to go to it changes nothing about the way of anyone.</summary>
    [Fact]
    public void A_tavern_changes_nobodys_visits()
    {
        (Campaign without, Campaign with) = (Start(others: []), Start(others: []));
        with.State.Sites[0].Buildings.Add(Tavern);
        while (with.State.Turn < 60)
        {
            CampaignTests.PlayRound(without);
            CampaignTests.PlayRound(with);
            Assert.Equal(WhereAll(without), WhereAll(with));
        }

        static IEnumerable<(int, GridPoint, string?, string?, int, int)> WhereAll(Campaign campaign) =>
            campaign.State.Travellers.Select(traveller => (traveller.Host, traveller.Position, traveller.Site, traveller.Goal, traveller.Until, traveller.Squads.Count));
    }

    /// <summary>The most steps, then the most followers, then the order of the world, and only where somebody on foot can come.</summary>
    [Fact]
    public void Of_several_taverns_everybody_can_tell_which_one_it_is()
    {
        Campaign campaign = Start();
        (Site west, Site town) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        Assert.Null(campaign.TavernFor(0));
        west.Buildings.Add(Tavern);
        town.Buildings.Add(Tavern);
        (west.Followers, town.Followers) = (3, 3);
        Assert.Same(west, campaign.TavernFor(0));
        town.Followers = 4;
        Assert.Same(town, campaign.TavernFor(0));
        west.Buildings.Add(Second);
        Assert.Same(west, campaign.TavernFor(0));
        Assert.Null(campaign.TavernFor(1));

        // One that lies on an island is of no use to those on the land.
        MapFile map = Map([Town, Den]);
        Campaign flooded = (map with
        {
            Legend = new Dictionary<string, string>(map.Legend) { ["~"] = "base:sea" },
            Rows = [.. map.Rows.Select((row, y) => new string([.. row.Select((tile, x) => Math.Max(Math.Abs(x - West.X), Math.Abs(y - West.Y)) == 2 ? '~' : tile)]))],
        }).StartCampaign(Content, 1, humanStart: 0);
        flooded.State.Sites[1].Owner = 0;
        flooded.State.Sites[0].Buildings.AddRange([Tavern, Second]);
        Assert.Null(flooded.TavernFor(0, new GridPoint(20, 20)));
        flooded.State.Sites[1].Buildings.Add(Tavern);
        Assert.Same(flooded.State.Sites[1], flooded.TavernFor(0, new GridPoint(20, 20)));
        Assert.Same(flooded.State.Sites[0], flooded.TavernFor(0, new GridPoint(5, 5)));
    }

    [Fact]
    public void The_second_step_keeps_travellers_and_the_third_one_brings_another_squad()
    {
        Campaign campaign = Start(others: []);
        (Site west, Site east) = (campaign.State.Sites[0], campaign.State.Sites.Single(site => site.Id == East.Id));
        int usual = campaign.StayAt(west);
        west.Buildings.Add(Tavern);
        Assert.Equal((new HostDef(), usual), (campaign.HostsAt(west), campaign.StayAt(west)));
        west.Buildings.Add(Second);
        Assert.Equal((new HostDef(3), usual + 3), (campaign.HostsAt(west), campaign.StayAt(west)));
        west.Buildings.Add(Third);
        Assert.Equal((new HostDef(3, 1), usual + 3), (campaign.HostsAt(west), campaign.StayAt(west)));

        // Those are turns on top of the most that anybody stays by themselves.
        west.Followers = 10_000;
        Assert.Equal(Rules.StayMost + 3, campaign.StayAt(west));
        west.Followers = 0;

        TravellerArrived[] arrived = [.. PlayUntil(campaign, Rules.First).OfType<TravellerArrived>()];
        Assert.All(arrived, arrival => Assert.Equal(Rules.First + campaign.StayAt(arrival.Player == 0 ? west : east), arrival.Leaves));
        Assert.Equal(Rules.Squads + 1, campaign.MercenariesAt(west).Count);
        Assert.Equal(Rules.Squads, campaign.MercenariesAt(east).Count);
        Assert.All(campaign.MercenariesAt(west), squad => Assert.True(Content.Units[squad.Unit].Mercenary));
        Assert.Equal(Rules.Squads + 1, campaign.MercenariesAt(west).Select(squad => squad.Id).Distinct().Count());

        // The other squad only joins the band for this visit. The next host meets as many as ever.
        Traveller band = campaign.TravellersAt(west).Single(traveller => traveller.Kind == TravellerKind.Mercenaries);
        PlayUntil(campaign, band.Until);
        Assert.Equal((null, Rules.Squads), (band.Site, band.Squads.Count));
    }

    /// <summary>What they tell is as old as their look at it, and nobody hears of it before they arrive.</summary>
    [Fact]
    public void Travellers_tell_what_they_saw_on_the_way_and_when()
    {
        Campaign campaign = Start(others: [Den]);
        Army rivals = Rivals(campaign, new GridPoint(22, 8), Goblin, Goblin, Goblin);
        Traveller merchant = SendToWest(campaign, arrives: 3);
        campaign.State.Sites[0].Buildings.Add(Tavern);
        Assert.Empty(CampaignTests.PlayRound(campaign).OfType<RumoursHeard>());
        Assert.Equal((2, 2), (Assert.Single(merchant.SeenArmies).Turn, merchant.SeenPlaces.Single(seen => seen.Site.Id == Den.Id).Turn));
        Assert.Null(campaign.ViewOf(0).SiteAt(new GridPoint(Den.X, Den.Y)));

        // Meanwhile the army goes elsewhere and somebody takes the den. The merchant knows of neither.
        rivals.Position = new GridPoint(30, 20);
        Site den = campaign.State.Sites.Single(site => site.Id == Den.Id);
        den.Owner = 1;
        RumoursHeard heard = Assert.Single(CampaignTests.PlayRound(campaign).OfType<RumoursHeard>());
        Assert.Equal((0, West.Id, TravellerKind.Merchant), (heard.Player, heard.Site, heard.Kind));
        Rumour[] rumours = [.. heard.Rumours];
        Assert.Equal([(2, new GridPoint(22, 8)), (2, den.Position)], rumours.Select(rumour => (rumour.Turn, rumour.Position)));
        Assert.Equal((1, 3, null), (rumours[0].Army!.Owner, rumours[0].Army!.Squads.Count, rumours[0].Place));
        Assert.Equal((Player.Nobody, null), (rumours[1].Place!.Owner, rumours[1].Army));

        // The place is on the map like any other that is out of sight. The army on the open road is not, because nobody knows where it is now.
        PlayerView view = campaign.ViewOf(0);
        Site remembered = view.SiteAt(den.Position)!;
        Assert.Equal((2, Player.Nobody, 1), (view.SeenOn(remembered), remembered.Owner, remembered.Guards.Count));
        Assert.DoesNotContain(view.State.Armies, army => army.Owner == 1);
        Assert.False(view.IsInSight(den.Position));
        Assert.Empty(merchant.SeenArmies);
        Assert.Empty(merchant.SeenPlaces);
    }

    /// <summary>An army that stands in a place of its own is remembered with the place, the same as after a look of one's own.</summary>
    [Fact]
    public void A_place_is_remembered_with_the_army_in_it()
    {
        Campaign campaign = Start(others: [Den]);
        Site den = campaign.State.Sites.Single(site => site.Id == Den.Id);
        den.Owner = 1;
        den.Guards.Clear();
        Rivals(campaign, den.Position, Goblin, Goblin);
        SendToWest(campaign, arrives: 2);
        campaign.State.Sites[0].Buildings.Add(Tavern);
        Rumour rumour = Assert.Single(Assert.Single(CampaignTests.PlayRound(campaign).OfType<RumoursHeard>()).Rumours);
        Assert.Equal((2, den.Position, 1, 2), (rumour.Turn, rumour.Position, rumour.Place!.Owner, rumour.Army!.Squads.Count));
        PlayerView view = campaign.ViewOf(0);
        Assert.Equal((1, 2), (view.LastSeenAt(den.Position)!.Owner, view.LastSeenAt(den.Position)!.Squads.Count));
        Assert.Null(view.ArmyAt(den.Position));
        Assert.Equal(2, view.SeenOn(view.SiteAt(den.Position)!));
    }

    /// <summary>The traveller overlooks whom an army would overlook that walked the same way. The way leads along the row of the town.</summary>
    [Theory]
    [InlineData(10, true, Goblin, Goblin, Goblin)]
    [InlineData(11, false, Goblin, Goblin, Goblin)]
    [InlineData(2, true, Ranger, Ranger)]
    [InlineData(3, false, Ranger, Ranger)]
    [InlineData(6, true, Goblin, Goblin, Goblin, Goblin, Rogue)]
    [InlineData(7, false, Goblin, Goblin, Goblin, Goblin, Rogue)]
    public void Nobody_tells_of_an_army_that_they_could_not_see(int tilesAway, bool isTold, params string[] units)
    {
        Campaign campaign = Start(others: []);
        Rivals(campaign, new GridPoint(20, West.Y + tilesAway), units);
        SendToWest(campaign, arrives: 2);
        campaign.State.Sites[0].Buildings.Add(Tavern);
        Assert.Equal(isTold, CampaignTests.PlayRound(campaign).OfType<RumoursHeard>().Any(heard => heard.Rumours.Any(rumour => rumour.Army is not null)));
    }

    /// <summary>Whoever was there later knows better, even if it was in the same turn.</summary>
    [Fact]
    public void What_the_player_has_seen_later_is_no_news()
    {
        Campaign campaign = Start(others: [Den]);
        Site den = campaign.State.Sites.Single(site => site.Id == Den.Id);
        SendToWest(campaign, arrives: 3);
        campaign.State.Sites[0].Buildings.Add(Tavern);
        CampaignTests.PlayRound(campaign);
        Army scouts = campaign.State.Armies[0];
        GridPoint home = scouts.Position;
        scouts.Position = new GridPoint(27, 5);
        den.Guards.Clear();
        campaign.Execute(new EndTurn());
        scouts.Position = home;
        Assert.Equal(2, campaign.ViewOf(0).SeenOn(campaign.ViewOf(0).SiteAt(den.Position)!));
        Assert.Empty(CampaignTests.PlayRound(campaign).OfType<RumoursHeard>());
        Assert.Equal(3, campaign.State.Turn);
        Assert.Empty(campaign.ViewOf(0).SiteAt(den.Position)!.Guards);
    }

    [Fact]
    public void Without_a_tavern_that_works_nobody_tells_anything()
    {
        foreach ((bool isBuilt, bool isDamaged) in ((bool, bool)[])[(true, false), (false, false), (true, true)])
        {
            Campaign campaign = Start(others: [Den]);
            Site west = campaign.State.Sites[0];
            Traveller merchant = SendToWest(campaign, arrives: 3);
            west.Buildings.AddRange(isBuilt ? [Tavern, Second, Third] : []);
            CampaignTests.PlayRound(campaign);
            Assert.Equal(isBuilt, merchant.SeenPlaces.Count > 0);
            west.Rests = isDamaged ? 2 : 0;
            Assert.Equal(isBuilt && !isDamaged, campaign.HostsAt(west) is not null);
            Assert.Equal(isBuilt && !isDamaged, CampaignTests.PlayRound(campaign).Exists(happened => happened is RumoursHeard));
            Assert.Equal((West.Id, 0), (merchant.Site, merchant.SeenPlaces.Count));
        }
    }

    /// <summary>Whoever takes the town gets the tavern with it, and it is of no use any more to those who have lost it.</summary>
    [Fact]
    public void A_tavern_works_for_whoever_holds_the_town()
    {
        Campaign campaign = Start();
        Site town = campaign.State.Sites[1];
        town.Buildings.Add(Tavern);
        Assert.Same(town, campaign.TavernFor(0));
        town.Owner = 1;
        Assert.Equal((null, town), (campaign.TavernFor(0), campaign.TavernFor(1)));
    }

    /// <summary>They go on as they would have, and a file from before the taverns says nothing about it.</summary>
    [Fact]
    public void A_save_keeps_what_travellers_have_seen()
    {
        MapFile map = Map([Den]);
        Campaign campaign = map.StartCampaign(Content, 1, humanStart: 0);
        Rivals(campaign, new GridPoint(22, 8), Goblin, Goblin, Goblin);
        Traveller merchant = SendToWest(campaign, arrives: 3);
        campaign.State.Sites[0].Buildings.Add(Tavern);
        CampaignTests.PlayRound(campaign);
        Assert.NotEmpty(merchant.SeenArmies);
        string file = Path.Combine(_folder, "tavern.save.json");
        SaveFile.Write(file, map, campaign.State);
        Campaign loaded = SaveFile.Load(file, Content).Campaign;
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        ulong before = campaign.State.Hash();
        Assert.Equal(Told(campaign), Told(loaded));
        Assert.NotEqual(before, campaign.State.Hash());
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());

        // Nobody has seen anything there, so the file has no word about it that an older one lacks.
        SaveFile.Write(file, map, campaign.State);
        Assert.DoesNotContain("\"seenPlaces\": [\n", File.ReadAllText(file).ReplaceLineEndings("\n"), StringComparison.Ordinal);
        File.WriteAllText(file, string.Join('\n', File.ReadAllLines(file).Where(line => !line.Contains("\"seenPlaces\"", StringComparison.Ordinal) && !line.Contains("\"seenArmies\"", StringComparison.Ordinal))));
        Assert.Equal(campaign.State.Hash(), SaveFile.Load(file, Content).Campaign.State.Hash());

        static string Told(Campaign game) => string.Join(' ', CampaignTests.PlayRound(game).OfType<RumoursHeard>().SelectMany(heard => heard.Rumours).Select(rumour => $"{rumour.Turn} {rumour.Position} {rumour.Place?.Id} {rumour.Army?.Id}"));
    }

    [Fact]
    public void A_tavern_belongs_to_the_guild_of_the_thieves_and_needs_no_industry()
    {
        Assert.Equal([Hall, Tavern], Needed(Tavern));
        Assert.Equal([Hall, Tavern, "base:thieves-hall-2", Second], Needed(Second).OrderBy(id => id == Second).ThenBy(id => id.EndsWith("-2", StringComparison.Ordinal)));
        Assert.Contains("base:thieves-hall-3", Needed(Third));
        Assert.All((string[])[Tavern, Second, Third], id => Assert.True(Content.Buildings[id] is { District: "base:thieves-guild", IsService: true, WorksForSquads: false, Pays: false }));
        Assert.All(Needed(Third), id => Assert.Equal("base:thieves-guild", Content.Buildings[id].District));

        // In a world without travellers it is good for nothing.
        BuildingDef tavern = Content.Buildings[Tavern];
        Assert.True(Content.DoesSomething(tavern, [], []));
        Assert.False((Content with { Rules = Content.Rules with { Travellers = Rules with { Bands = 0, Merchants = 0 } } }).DoesSomething(tavern, [], []));

        static string[] Needed(string id) => [.. Content.NeededFor(Content.Buildings[id], []).Select(building => building.Id)];
    }

    /// <summary>Mercenaries need no follower, so it wants a tavern once nobody is left who could join, and has gold for its guests too.</summary>
    [Theory]
    [InlineData(0, 2000, true, true)]
    [InlineData(3, 2000, true, false)]
    [InlineData(0, 60, true, false)]
    [InlineData(0, 2000, false, false)]
    public void The_computer_builds_a_tavern_when_no_follower_is_left(int followers, int gold, bool hasHall, bool builds)
    {
        Campaign campaign = Start(others: []);
        campaign.State.Travellers.Clear();
        Site east = campaign.State.Sites.Single(site => site.Id == East.Id);
        Army army = campaign.State.Armies[1];
        army.Position = east.Position;
        army.Squads.AddRange(Enumerable.Range(0, 11).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), Goblin, level: 1)));
        campaign.GiveGold(1, 0);
        campaign.Execute(new EndTurn());
        campaign.GiveGold(1, gold);
        east.Followers = followers;
        if (!hasHall)
        {
            east.Buildings.Remove(Hall);
        }

        BuildingBegan[] began = [.. CampaignAi.PlayTurn(campaign, building => building.Hosts is not null).OfType<BuildingBegan>()];
        string[] expected = builds ? [Tavern] : [];
        Assert.Equal(expected, began.Select(building => building.Building));
    }

    [Fact]
    public void Taverns_that_make_no_sense_say_what_is_wrong()
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        foreach ((string before, string after, string problem) in ((string, string, string)[])
        [
            ("\"hosts\": { \"turns\": 3 }", "\"hosts\": { \"turns\": 101 }", "base:tavern-2: hosts.turns is 101, outside 0 to 100"),
            ("\"hosts\": { \"turns\": 3 }", "\"hosts\": {}", "base:tavern-2: extends a tavern, so 'hosts' has to say what it adds."),
            ("\"hosts\": { \"squads\": 1 }", "\"hosts\": { \"squads\": -1 }", "base:tavern-3: hosts.squads is -1, outside 0 to"),
            ("\"hosts\": { \"squads\": 1 }", "\"hosts\": { \"squad\": 1 }", "squad"),
        ])
        {
            string own = File.ReadAllText(Path.Combine(Folders.BaseContent, "buildings.json"));
            Assert.Contains(before, own, StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(_folder, "buildings.json"), own.Replace(before, after, StringComparison.Ordinal));
            Assert.Contains(problem, Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Message, StringComparison.Ordinal);
        }
    }

    /// <summary>The first player has a capital in the west, and holds every other town.</summary>
    private static Campaign Start(MapSite[]? others = null, ulong seed = 1)
    {
        Campaign campaign = Map(others ?? [Town]).StartCampaign(Content, seed, humanStart: 0);
        campaign.State.Sites.FindAll(site => site.Id == Town.Id).ForEach(town => town.Owner = 0);
        return campaign;
    }

    private static MapFile Map(MapSite[] others) => CampaignTests.Map([West, .. others, East]);

    /// <summary>The army of the other player, with these squads and in this place.</summary>
    private static Army Rivals(Campaign campaign, GridPoint position, params string[] units)
    {
        Army army = campaign.State.Armies[1];
        army.Position = position;
        army.Squads.Clear();
        army.Squads.AddRange(units.Select(unit => Squad.Fresh(Content, campaign.State.TakeId(), unit, level: 1)));
        return army;
    }

    /// <summary>A merchant is the only traveller in the world, and comes to the capital in the west along its row, from 22 tiles away.</summary>
    private static Traveller SendToWest(Campaign campaign, int arrives)
    {
        Traveller merchant = campaign.State.Travellers.First(traveller => traveller.Kind == TravellerKind.Merchant);
        campaign.State.Travellers.RemoveAll(traveller => traveller != merchant);
        (merchant.Host, merchant.Site, merchant.Goal, merchant.Until, merchant.Position) = (0, null, West.Id, arrives, new GridPoint(West.X + 22, West.Y));
        return merchant;
    }

    /// <summary>Ends turns until this turn has begun.</summary>
    private static List<CampaignEvent> PlayUntil(Campaign campaign, int turn)
    {
        List<CampaignEvent> events = [];
        while (campaign.State.Turn < turn)
        {
            events.AddRange(CampaignTests.PlayRound(campaign));
        }

        return events;
    }
}
