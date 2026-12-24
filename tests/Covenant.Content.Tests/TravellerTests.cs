using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Mercenaries and merchants: who comes where and when, how they get there, what they cost, and what the computer does with them.</summary>
public sealed class TravellerTests : IDisposable
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly TravellerRules Rules = Content.Rules.Travellers;
    private static readonly MapSite West = new("west", "base:capital", "West", 4, 4, 0, []);
    private static readonly MapSite East = new("east", "base:capital", "East", 28, 28, 0, []);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-travellers-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Travellers_come_stay_for_their_time_and_go_on_to_the_next_player()
    {
        Campaign campaign = Start();
        Assert.Equal((Rules.Bands + Rules.Merchants) * 2, campaign.State.Travellers.Count);
        Assert.All(campaign.State.Travellers, traveller => Assert.Null(traveller.Site));

        // They have what they offer from the beginning.
        Traveller band = campaign.State.Travellers.First(traveller => traveller.Kind == TravellerKind.Mercenaries);
        int[] squads = [.. band.Squads.Select(squad => squad.Id)];
        Assert.Equal(Rules.Squads, squads.Length);
        Assert.All(band.Squads, squad => Assert.True(Content.Units[squad.Unit].Mercenary));

        List<TravellerArrived> arrived = PlayUntil(campaign, Rules.First).OfType<TravellerArrived>().ToList();
        Assert.Equal(campaign.State.Travellers.Count, arrived.Count);
        foreach (int player in (int[])[0, 1])
        {
            Site home = campaign.State.Sites.Single(site => site.Owner == player);
            Assert.Equal([TravellerKind.Mercenaries, TravellerKind.Merchant], arrived.Where(arrival => arrival.Player == player).Select(arrival => arrival.Kind).Order());
            Assert.All(arrived.Where(arrival => arrival.Player == player), arrival => Assert.Equal((home.Id, Rules.First + campaign.StayAt(home)), (arrival.Site, arrival.Leaves)));
            Assert.All(campaign.TravellersAt(home), traveller => Assert.Equal(home.Position, traveller.Position));
        }

        Assert.Equal(squads, band.Squads.Select(squad => squad.Id));
        (int host, GridPoint stay) = (band.Host, band.Position);

        // They leave at once, on their way to the place of the next player, with others than before.
        PlayUntil(campaign, band.Until);
        Assert.Null(band.Site);
        Assert.Equal(Rules.Squads, band.Squads.Count);
        Assert.DoesNotContain(band.Squads, squad => squads.Contains(squad.Id));
        Assert.Equal(1 - host, band.Host);
        Assert.Equal(campaign.State.Sites.Single(site => site.Owner == 1 - host).Id, band.Goal);
        Assert.NotEqual(stay, band.Position);
        Assert.InRange(band.Until, campaign.State.Turn + Rules.RoamLeast, campaign.State.Turn + Rules.RoamMost);

        TravellerArrived next = PlayUntil(campaign, band.Until).OfType<TravellerArrived>().First(arrival => arrival.Kind == TravellerKind.Mercenaries);
        Assert.Equal(1 - host, next.Player);
    }

    /// <summary>
    /// Every part of their way lies on a cheapest way to their goal, with the same costs and the same water as for an army, and
    /// they arrive in the turn that chance gave them. The lake lies across the straight way.
    /// </summary>
    [Fact]
    public void Travellers_walk_the_cheapest_way_and_arrive_in_the_time_drawn()
    {
        MapFile map = Map() with
        {
            Legend = new Dictionary<string, string> { ["."] = "base:grass", ["h"] = "base:hills", ["~"] = "base:sea" },
            Rows = [.. Enumerable.Range(0, 48).Select(y => new string([.. Enumerable.Range(0, 48).Select(x => Ground(x, y))]))],
        };
        Campaign campaign = Start(map);
        WorldMap world = campaign.Map;
        Dictionary<Traveller, (GridPoint From, string? Site, string? Goal, int Until)> before = [];
        (int walked, int arrivals, int departures) = (0, 0, 0);
        while (campaign.State.Turn < 40)
        {
            campaign.State.Travellers.ForEach(traveller => before[traveller] = (traveller.Position, traveller.Site, traveller.Goal, traveller.Until));
            List<CampaignEvent> events = CampaignTests.PlayRound(campaign);
            foreach (Traveller traveller in campaign.State.Travellers)
            {
                Assert.True(world.TerrainAt(traveller.Position).IsPassable, $"A traveller stands on {world.TerrainAt(traveller.Position).Name}.");
                (GridPoint from, string? site, string? goal, int until) = before[traveller];
                GridPoint to = campaign.State.Sites.Single(place => place.Id == (traveller.Goal ?? traveller.Site)).Position;
                Assert.Equal(Cost(from, to), Cost(from, traveller.Position) + Cost(traveller.Position, to));
                walked += from == traveller.Position ? 0 : 1;
                if (site is not null && traveller.Site is null)
                {
                    // They have set out. Chance has given them the time, and the way is short enough for it.
                    Assert.True(Cost(from, to) <= (traveller.Until - campaign.State.Turn + 1) * Rules.March);
                    Assert.InRange(traveller.Until - campaign.State.Turn, Rules.RoamLeast, Rules.RoamMost);
                    departures++;
                }
                else if (site is null && traveller.Site is not null)
                {
                    Assert.Equal((campaign.State.Turn, to), (until, traveller.Position));
                    Assert.Contains(new TravellerArrived(traveller.Host, traveller.Site, traveller.Kind, traveller.Until), events);
                    arrivals++;
                }
                else
                {
                    Assert.Equal((site, goal, until), (traveller.Site, traveller.Goal, traveller.Until));
                }
            }
        }

        Assert.True(walked > 50, $"They walked only {walked} times.");
        Assert.True(arrivals > 8 && departures > 4, $"They arrived {arrivals} times and set out {departures} times.");

        int Cost(GridPoint from, GridPoint to) => Pathfinder.Find(world, from, to)?.TotalCost ?? 0;

        static char Ground(int x, int y) => x is >= 8 and <= 19 && y is >= 8 and <= 21 ? '~'
            : ((x * 7) + (y * 3)) % 11 == 0 ? 'h'
            : '.';
    }

    /// <summary>The way to the other player costs 1704. At a pace of 100 per turn that takes 18 turns, not the 4 that chance gave them.</summary>
    [Fact]
    public void A_way_too_long_for_the_time_drawn_takes_as_long_as_it_takes_at_the_pace_of_an_army()
    {
        GameContent slow = Content with { Rules = Content.Rules with { Travellers = Rules with { March = 100, RoamLeast = 4, RoamMost = 4 } } };
        Campaign campaign = CampaignTests.Map([West, East]).StartCampaign(slow, 1, humanStart: 0);
        PlayUntil(campaign, Rules.First);
        Traveller band = campaign.State.Travellers.First(traveller => traveller.Kind == TravellerKind.Mercenaries);
        Assert.NotNull(band.Site);

        PlayUntil(campaign, band.Until);
        Assert.Equal(1704, Pathfinder.Find(campaign.Map, new GridPoint(4, 4), new GridPoint(28, 28))!.TotalCost);
        int arrives = campaign.State.Turn + 17;
        Assert.Equal(arrives, band.Until);
        PlayUntil(campaign, arrives - 1);
        Assert.Null(band.Site);
        PlayUntil(campaign, arrives);
        Assert.Equal(campaign.State.Sites.Single(site => site.Owner == band.Host).Id, band.Site);
    }

    /// <summary>A world for two, with room to come from out of sight. Nobody sees them at first, and all of them come on the same turn.</summary>
    [Fact]
    public void Travellers_come_from_afar_and_all_arrive_on_the_same_turn_at_first()
    {
        Campaign campaign = MapGenerator.Generate(Content, new MapSettings(128, Content.ReadyMadeFactions()), seed: 1).StartCampaign(Content, 1, humanStart: null);
        CampaignState state = campaign.State;
        Assert.All(state.Travellers, traveller => Assert.True(state.Starts.Min(start => campaign.Map.Grid.Distance(start, traveller.Position)) > Content.Rules.Sight.Homeland));
        Assert.All(Enumerable.Range(0, state.Players.Count), player => Assert.Empty(campaign.ViewOf(player).State.Travellers));

        List<TravellerArrived> arrived = PlayUntil(campaign, Rules.First).OfType<TravellerArrived>().ToList();
        Assert.Equal(state.Travellers.Count, arrived.Count);
        Assert.All(Enumerable.Range(0, state.Players.Count), player => Assert.Equal(Rules.Bands + Rules.Merchants, arrived.Count(arrival => arrival.Player == player)));
    }

    /// <summary>When their host loses the place that they walk to, they turn to another place of the same player.</summary>
    [Fact]
    public void Travellers_turn_to_another_place_when_their_host_loses_theirs()
    {
        MapFile map = Map(new MapSite("hamlet", "base:village", "Hamlet", 40, 40, 0, []));
        Campaign campaign = Start(map);
        Site hamlet = campaign.State.Sites.Single(site => site.Id == "hamlet");
        hamlet.Owner = 1;
        Traveller band = campaign.State.Travellers.First(traveller => traveller.Kind == TravellerKind.Mercenaries && traveller.Host == 1);
        band.Goal = East.Id;
        campaign.State.Sites.Single(site => site.Id == East.Id).Owner = 0;

        TravellerArrived arrival = PlayUntil(campaign, Rules.First).OfType<TravellerArrived>().Single(arrived => arrived.Kind == TravellerKind.Mercenaries && arrived.Player == 1);
        Assert.Equal((hamlet.Id, hamlet.Position), (arrival.Site, band.Position));
    }

    /// <summary>The mercenaries of later turns have more experience, like creatures who move into a lair then.</summary>
    [Fact]
    public void Mercenaries_who_come_later_have_higher_levels()
    {
        Campaign campaign = Start();
        PlayUntil(campaign, Rules.First);
        Assert.All(campaign.State.Travellers.SelectMany(traveller => traveller.Squads), squad => Assert.Equal(1, squad.Level));
        PlayUntil(campaign, 3 * Content.Rules.Wild.TurnsPerLevel);

        // What counts is the turn in which they have set out.
        Traveller band = campaign.State.Travellers.First(traveller => traveller.Kind == TravellerKind.Mercenaries);
        while (band.Site is null)
        {
            CampaignTests.PlayRound(campaign);
        }

        PlayUntil(campaign, band.Until);
        int level = Math.Min(1 + (campaign.State.Turn / Content.Rules.Wild.TurnsPerLevel), Combat.MaximumLevel);
        Assert.True(level > 1);
        Assert.All(band.Squads, squad => Assert.Equal(level, squad.Level));
    }

    [Fact]
    public void Hiring_costs_what_a_squad_is_worth_and_takes_neither_a_follower_nor_a_recruit()
    {
        Campaign campaign = Start();
        PlayUntil(campaign, Rules.First);
        Player player = campaign.State.Players[0];
        player.Gold = 10_000;
        Site west = campaign.State.Sites.Single(site => site.Id == West.Id);
        Army army = campaign.ArmyAt(west.Position)!;
        Squad squad = campaign.MercenariesAt(west)[0];
        (int followers, int recruits, int squads, int price) = (west.Followers, campaign.RecruitsLeftAt(west), army.Squads.Count, campaign.WorthOf(squad));

        CommandResult result = campaign.Execute(new HireMercenary(west.Id, squad.Id));
        Assert.Equal(new MercenaryHired(0, west.Id, army.Id, west.Position, squad.Id, squad.Unit), Assert.Single(result.Events.OfType<MercenaryHired>()));
        Assert.Equal(10_000 - price, player.Gold);
        Assert.Equal((followers, recruits, squads + 1), (west.Followers, campaign.RecruitsLeftAt(west), army.Squads.Count));
        Assert.Contains(squad, army.Squads);
        Assert.DoesNotContain(squad, campaign.MercenariesAt(west));

        // Nobody else at the place has to come along, and they need what any squad of theirs needs.
        west.Followers = 0;
        Squad another = campaign.MercenariesAt(west)[0];
        int perTurn = campaign.NetIncomeOf(west, another);
        Assert.True(campaign.Execute(new HireMercenary(west.Id, another.Id)).IsDone);
        Assert.Equal(perTurn, campaign.NetIncomeOf(0));
    }

    [Fact]
    public void A_merchant_sells_an_artifact_for_its_price_and_a_champion_takes_it()
    {
        foreach (bool hasChampion in (bool[])[false, true])
        {
            MapFile map = Map();
            SquadSpec[] squads = hasChampion ? [new SquadSpec("base:captain"), new SquadSpec("base:heavy-infantry")] : [new SquadSpec("base:heavy-infantry")];
            Campaign campaign = Start(map with { Starts = [map.Starts[0] with { Squads = squads }, map.Starts[1]] });
            PlayUntil(campaign, Rules.First);
            Player player = campaign.State.Players[0];
            player.Gold = 10_000;
            Site west = campaign.State.Sites.Single(site => site.Id == West.Id);
            Traveller merchant = Assert.Single(campaign.MerchantsAt(west));
            string sold = merchant.Artifact!;

            CommandResult result = campaign.Execute(new BuyArtifact(west.Id, sold));
            Assert.Contains(new ArtifactBought(0, west.Id, sold), result.Events);
            Assert.Equal(10_000 - Content.Artifacts[sold].Price, player.Gold);
            Assert.Null(merchant.Artifact);
            Artifact bought = Assert.Single(campaign.State.Artifacts, artifact => artifact.Id == sold);
            Assert.Equal(hasChampion ? (null, player.Lord) : (west.Id, null), (bought.Site, bought.Bearer));
            Assert.Contains(campaign.ViewOf(0).State.Artifacts, artifact => artifact.Id == sold);
            if (!hasChampion)
            {
                Assert.DoesNotContain(campaign.ViewOf(1).State.Artifacts, artifact => artifact.Id == sold);

                // A hero who joins the army there takes it at once.
                west.Followers = 10;
                Assert.True(campaign.Execute(new RecruitSquad(west.Id, "base:warrior")).IsDone);
                Assert.Equal((null, campaign.ArmyAt(west.Position)!.Squads[^1].Id), (bought.Site, bought.Bearer));
            }
        }
    }

    /// <summary>An artifact that waits at a place goes with the place: whoever takes it with a champion carries it off.</summary>
    [Fact]
    public void Whoever_takes_the_place_takes_the_artifact_that_waits_there()
    {
        MapFile map = Map(new MapSite("hamlet", "base:village", "Hamlet", 16, 16, 0, []));
        Campaign campaign = Start(map with { Starts = [map.Starts[0], map.Starts[1] with { Squads = [new SquadSpec("base:captain"), new SquadSpec("base:goblin")] }] });
        PlayUntil(campaign, Rules.First);
        Site hamlet = campaign.State.Sites.Single(site => site.Id == "hamlet");
        hamlet.Owner = 0;
        Player buyer = campaign.State.Players[0];
        (buyer.Gold, buyer.DirectsFollowers) = (10_000, true);
        Traveller merchant = campaign.State.Travellers.First(traveller => traveller.Kind == TravellerKind.Merchant && traveller.Host == 0);
        (merchant.Site, merchant.Goal, merchant.Position) = (hamlet.Id, null, hamlet.Position);
        string sold = merchant.Artifact!;
        Assert.True(campaign.Execute(new BuyArtifact(hamlet.Id, sold)).IsDone);
        Artifact bought = Assert.Single(campaign.State.Artifacts, artifact => artifact.Id == sold);
        Assert.Equal((hamlet.Id, null), (bought.Site, bought.Bearer));

        Assert.True(campaign.Execute(new EndTurn()).IsDone);
        Army rival = campaign.State.Armies.Single(army => army.Owner == 1);
        int captain = rival.Squads[0].Id;
        rival.Position = new GridPoint(18, 16);
        CommandResult taken = campaign.Execute(new MoveArmy(rival.Id, hamlet.Position));
        Assert.Equal(1, hamlet.Owner);
        Assert.Contains(new ArtifactTaken(1, sold, captain), taken.Events);
        Assert.Equal((null, captain), (bought.Site, bought.Bearer));
    }

    /// <summary>It costs gold, and the goods bring more and cost less for a few turns.</summary>
    [Fact]
    public void Better_trade_lasts_its_turns()
    {
        MapFile map = Map();
        Campaign campaign = Start(map with { Starts = [map.Starts[0] with { Squads = [.. Enumerable.Repeat(new SquadSpec("base:heavy-cavalry"), 6)] }, map.Starts[1]] });
        PlayUntil(campaign, Rules.First);
        Player player = campaign.State.Players[0];
        player.Gold = 10_000;
        (int usual, int better) = (campaign.NetIncomeOf(0), campaign.NetIncomeWithDeal(0));
        Assert.True(better > usual, $"Better trade brings {better} instead of {usual}.");

        Assert.Contains(new TradeImproved(0, West.Id, Rules.TradeTurns), campaign.Execute(new BuyTrade(West.Id)).Events);
        Assert.Equal((10_000 - Rules.TradePrice, Rules.TradeTurns, better), (player.Gold, player.TradeDeal, campaign.NetIncomeOf(0)));
        for (int turn = 0; turn < Rules.TradeTurns; turn++)
        {
            int gold = player.Gold;
            Assert.Equal(better, campaign.NetIncomeOf(0));
            CampaignTests.PlayRound(campaign);
            Assert.Equal(gold + better, player.Gold);
        }

        Assert.Equal((0, Content.Rules.Trade), (player.TradeDeal, campaign.TradeRulesOf(0)));
        Assert.Equal(usual, campaign.NetIncomeOf(0));
    }

    /// <summary>Each of them leaves the campaign exactly as it was.</summary>
    [Fact]
    public void Whatever_is_refused_changes_nothing()
    {
        Campaign campaign = Start();
        PlayUntil(campaign, Rules.First);
        Site west = campaign.State.Sites.Single(site => site.Id == West.Id);
        Squad mercenary = campaign.MercenariesAt(west)[0];
        string artifact = Assert.Single(campaign.MerchantsAt(west)).Artifact!;
        string elsewhere = campaign.State.Travellers.Select(traveller => traveller.Artifact).OfType<string>().First(other => other != artifact);
        Squad theirs = campaign.MercenariesAt(campaign.State.Sites.Single(site => site.Id == East.Id))[0];
        campaign.State.Players[0].Gold = 0;
        Refused(new HireMercenary(west.Id, mercenary.Id), "refusal.no-gold");
        Refused(new BuyArtifact(west.Id, artifact), "refusal.no-gold");
        Refused(new BuyTrade(west.Id), "refusal.no-gold");

        campaign.State.Players[0].Gold = 10_000;
        Refused(new HireMercenary(East.Id, theirs.Id), "refusal.not-your-place");
        Refused(new HireMercenary(west.Id, theirs.Id), "refusal.no-mercenary");
        Refused(new HireMercenary("nowhere", mercenary.Id), "refusal.not-your-place");
        Refused(new BuyArtifact(East.Id, elsewhere), "refusal.not-your-place");
        Refused(new BuyArtifact(west.Id, elsewhere), "refusal.not-for-sale");
        Refused(new BuyTrade(East.Id), "refusal.not-your-place");
        Assert.True(campaign.Execute(new BuyTrade(west.Id)).IsDone);
        Refused(new BuyTrade(west.Id), "refusal.has-deal");

        PlayUntil(campaign, Assert.Single(campaign.MerchantsAt(west)).Until);
        campaign.State.Players[0].TradeDeal = 0;
        Refused(new BuyTrade(west.Id), "refusal.no-merchant");
        Refused(new HireMercenary(west.Id, mercenary.Id), "refusal.no-mercenary");

        void Refused(CampaignCommand command, string refusal)
        {
            ulong before = campaign.State.Hash();
            Assert.Equal(refusal, campaign.Execute(command).Refusal);
            Assert.Equal(before, campaign.State.Hash());
        }
    }

    [Fact]
    public void Only_so_many_travel_at_once_and_everyone_meets_about_as_many_of_them()
    {
        Campaign campaign = Start();
        int travellers = campaign.State.Travellers.Count;
        Dictionary<(int Player, TravellerKind Kind), int> visits = [];
        while (campaign.State.Turn < 60)
        {
            foreach (TravellerArrived arrival in CampaignTests.PlayRound(campaign).OfType<TravellerArrived>())
            {
                visits[(arrival.Player, arrival.Kind)] = visits.GetValueOrDefault((arrival.Player, arrival.Kind)) + 1;
            }

            Assert.Equal(travellers, campaign.State.Travellers.Count);
        }

        foreach (TravellerKind kind in Enum.GetValues<TravellerKind>())
        {
            (int first, int second) = (visits.GetValueOrDefault((0, kind)), visits.GetValueOrDefault((1, kind)));
            Assert.InRange(first, 6, 12);
            Assert.InRange(Math.Abs(first - second), 0, 1);
        }
    }

    /// <summary>
    /// A player without a settlement when travellers are due has nowhere to welcome them, so the next one has the visit, in
    /// time, at the place closest to them: here the one that they walked to.
    /// </summary>
    [Fact]
    public void Whoever_has_no_settlement_is_left_out()
    {
        Campaign campaign = Start();
        campaign.State.Sites.Single(site => site.Id == East.Id).Owner = 0;
        List<TravellerArrived> arrived = PlayUntil(campaign, Rules.First).OfType<TravellerArrived>().ToList();
        Assert.Equal(campaign.State.Travellers.Count, arrived.Count);
        Assert.All(arrived, arrival => Assert.Equal(0, arrival.Player));
        Assert.Equal(Rules.Bands + Rules.Merchants, arrived.Count(arrival => arrival.Site == East.Id));
    }

    /// <summary>
    /// A player who loses every settlement while travellers walk to them, and has one again when they are due, still has the
    /// visit. They walk on to where they were going in the meantime.
    /// </summary>
    [Fact]
    public void A_host_who_has_a_place_again_in_time_keeps_the_visit()
    {
        Campaign campaign = Start();
        Site east = campaign.State.Sites.Single(site => site.Id == East.Id);
        east.Owner = 0;
        PlayUntil(campaign, Rules.First - 1);
        Assert.All(campaign.State.Travellers.Where(traveller => traveller.Host == 1), traveller => Assert.Equal(East.Id, traveller.Goal));

        east.Owner = 1;
        List<TravellerArrived> arrived = PlayUntil(campaign, Rules.First).OfType<TravellerArrived>().ToList();
        Assert.Equal(campaign.State.Travellers.Count, arrived.Count);
        Assert.All(Enumerable.Range(0, campaign.State.Players.Count), player => Assert.Equal(Rules.Bands + Rules.Merchants, arrived.Count(arrival => arrival.Player == player)));
    }

    /// <summary>
    /// When travellers set out while the next player has no settlement, they walk on to one of somebody else, and that player has
    /// the visit in the turn that chance gave them, unless the host has a settlement again by then.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Travellers_set_out_even_while_the_next_player_has_no_settlement(bool hasOneAgain)
    {
        // Chance gives them more time than the way across this map takes, wherever they turn.
        TravellerRules slow = Rules with { RoamLeast = 4, RoamMost = 10 };
        Campaign campaign = Map().StartCampaign(Content with { Rules = Content.Rules with { Travellers = slow } }, seed: 1, humanStart: 0);
        PlayUntil(campaign, Rules.First);
        Site east = campaign.State.Sites.Single(site => site.Id == East.Id);
        east.Owner = 0;
        PlayUntil(campaign, campaign.State.Travellers.Max(traveller => traveller.Until));
        Traveller[] leaving = [.. campaign.State.Travellers.Where(traveller => traveller.Host == 1)];
        Assert.Equal(Rules.Bands + Rules.Merchants, leaving.Length);
        Assert.All(leaving, traveller =>
        {
            Assert.NotNull(traveller.Goal);
            Assert.InRange(traveller.Until, campaign.State.Turn + slow.RoamLeast, campaign.State.Turn + slow.RoamMost);
        });

        int[] due = [.. leaving.Select(traveller => traveller.Until)];
        if (hasOneAgain)
        {
            PlayUntil(campaign, campaign.State.Turn + 1);
            east.Owner = 1;
        }

        Dictionary<Traveller, int> arrived = [];
        while (arrived.Count < leaving.Length)
        {
            PlayUntil(campaign, campaign.State.Turn + 1);
            Assert.True(campaign.State.Turn <= due.Max(), "Travellers are late.");
            foreach (Traveller traveller in leaving.Where(traveller => traveller.Site is not null && !arrived.ContainsKey(traveller)))
            {
                arrived[traveller] = campaign.State.Turn;
                Assert.Equal(hasOneAgain ? 1 : 0, traveller.Host);
            }
        }

        Assert.Equal(due, leaving.Select(traveller => arrived[traveller]));
    }

    /// <summary>Whoever is out of the game is no host any more, so travellers set out for the one after them at once.</summary>
    [Fact]
    public void Travellers_pass_over_whoever_is_out_of_the_game()
    {
        MapSite south = new("south", "base:capital", "South", 4, 28, 0, []);
        MapFile map = Map(south);
        Campaign campaign = Start(map with { Starts = [.. map.Starts, map.Starts[0] with { X = south.X, Y = south.Y }] });
        PlayUntil(campaign, Rules.First);
        Traveller[] guests = [.. campaign.State.Travellers.Where(traveller => traveller.Host == 0)];
        Assert.Equal(Rules.Bands + Rules.Merchants, guests.Length);
        campaign.State.Sites.Single(site => site.Id == East.Id).Owner = Player.Nobody;
        campaign.State.Armies.RemoveAll(army => army.Owner == 1);
        campaign.State.Players[1].IsDefeated = true;
        PlayUntil(campaign, guests.Max(traveller => traveller.Until));
        Assert.All(guests, traveller => Assert.Equal((2, south.Id), (traveller.Host, traveller.Goal)));
    }

    /// <summary>A player who starts without a settlement, and has one when the first travellers are due, has the visit like everyone else.</summary>
    [Fact]
    public void Whoever_starts_without_a_settlement_has_the_first_visit_if_they_have_one_in_time()
    {
        Campaign campaign = Start(CampaignTests.Map([West, East with { X = 34, Y = 28 }]));
        Site east = campaign.State.Sites.Single(site => site.Id == East.Id);
        Assert.NotEqual(1, east.Owner);
        Assert.Equal(Rules.Bands + Rules.Merchants, campaign.State.Travellers.Count(traveller => traveller.Host == 1));
        PlayUntil(campaign, 2);
        east.Owner = 1;
        List<TravellerArrived> arrived = PlayUntil(campaign, Rules.First).OfType<TravellerArrived>().ToList();
        Assert.Equal(Rules.Bands + Rules.Merchants, arrived.Count(arrival => arrival.Player == 1 && arrival.Site == East.Id));
        Assert.Equal(Rules.Bands + Rules.Merchants, arrived.Count(arrival => arrival.Player == 0));
    }

    [Fact]
    public void The_same_seed_brings_the_same_visits()
    {
        Assert.Equal(Visits(1), Visits(1));
        Assert.NotEqual(Visits(1), Visits(2));

        static string Visits(ulong seed)
        {
            Campaign campaign = Start(seed: seed);
            List<string> visits = [];
            while (campaign.State.Turn < 40)
            {
                visits.AddRange(CampaignTests.PlayRound(campaign).OfType<TravellerArrived>()
                    .Select(arrival => $"{campaign.State.Turn}:{arrival.Player}:{arrival.Kind}"));
            }

            return string.Join(' ', visits) + string.Concat(campaign.State.Travellers.SelectMany(traveller => traveller.Squads).Select(squad => squad.Unit));
        }
    }

    /// <summary>Only the owner of the place knows who stays there. Others who see the tile see who they are, and nothing more.</summary>
    [Fact]
    public void Only_the_owner_of_a_place_knows_who_stays_there()
    {
        Campaign campaign = Start();
        Assert.Empty(campaign.ViewOf(0).State.Travellers);
        PlayUntil(campaign, Rules.First);
        Assert.All(campaign.ViewOf(0).State.Travellers, traveller => Assert.Equal(West.Id, traveller.Site));
        Assert.All(campaign.ViewOf(1).State.Travellers, traveller => Assert.Equal(East.Id, traveller.Site));
        Assert.Equal(Rules.Bands + Rules.Merchants, campaign.ViewOf(0).State.Travellers.Count);

        // They stay where they are when the place falls, and its new owner can deal with them. The army of the first player
        // still stands there and sees them.
        campaign.State.Sites.Single(site => site.Id == West.Id).Owner = 1;
        Assert.All(campaign.ViewOf(0).State.Travellers, traveller => AssertOnlySeen(traveller, West.Id));
        Assert.Equal(Rules.Bands + Rules.Merchants, campaign.ViewOf(0).TravellersOn(new GridPoint(West.X, West.Y)).Count);
        Assert.Equal(2 * (Rules.Bands + Rules.Merchants), campaign.ViewOf(1).State.Travellers.Count);
        Assert.Equal(2 * (Rules.Bands + Rules.Merchants), campaign.ViewOf(1).State.Travellers.Count(traveller => traveller.Squads.Count > 0 || traveller.Kind == TravellerKind.Merchant));
    }

    /// <summary>Anyone sees them where they see the tile, like an army, but not whom they visit, what they offer, or until when.</summary>
    [Fact]
    public void Whoever_sees_their_tile_sees_who_they_are_and_nothing_more()
    {
        Campaign campaign = Start();
        Traveller near = campaign.State.Travellers.First(traveller => traveller.Host == 1);
        Traveller far = campaign.State.Travellers.Last(traveller => traveller.Host == 1);
        near.Position = new GridPoint(8, 6);
        far.Position = new GridPoint(28, 6);
        PlayerView view = campaign.ViewOf(0);
        Assert.True(view.IsInSight(near.Position));
        Assert.False(view.IsInSight(far.Position));
        Traveller seen = Assert.Single(view.State.Travellers);
        Assert.Equal((near.Kind, near.Position), (seen.Kind, seen.Position));
        AssertOnlySeen(seen);
        Assert.Same(seen, Assert.Single(view.TravellersOn(near.Position)));

        // Nothing that only their host may know changes what others know, and neither does anything out of sight.
        ulong known = view.State.Hash();
        (near.Until, near.Goal, near.Host) = (near.Until + 7, West.Id, 0);
        (far.Position, far.Until, far.Goal) = (new GridPoint(28, 8), far.Until + 3, West.Id);
        Assert.Equal(known, campaign.ViewOf(0).State.Hash());
        Assert.Empty(campaign.ViewOf(1).State.Travellers);
    }

    /// <summary>Nobody else can pick it up, so it has to come back into the world in some other way.</summary>
    [Fact]
    public void A_lost_artifact_turns_up_with_the_next_merchant_who_has_none()
    {
        Campaign campaign = Start();
        Traveller merchant = campaign.State.Travellers.First(traveller => traveller.Kind == TravellerKind.Merchant);
        string carried = merchant.Artifact!;
        merchant.Artifact = null;
        campaign.State.Artifacts.Add(new Artifact { Id = carried });

        // The field has no lairs. So that this is the only one left, all the others lie at a place.
        campaign.State.Artifacts.AddRange(Content.Artifacts.Keys.Order(StringComparer.Ordinal)
            .Where(id => id != carried && !campaign.State.Travellers.Exists(traveller => traveller.Artifact == id))
            .Select(id => new Artifact { Id = id, Site = East.Id }));
        PlayUntil(campaign, Rules.First);
        Assert.Equal(carried, merchant.Artifact);
        Assert.DoesNotContain(campaign.State.Artifacts, artifact => artifact.Id == carried);
    }

    /// <summary>They go on as they would have, wherever they are on the way.</summary>
    [Fact]
    public void Travellers_on_their_way_are_saved()
    {
        MapFile map = Map();
        Campaign campaign = Start(map);
        PlayUntil(campaign, 3);
        Assert.All(campaign.State.Travellers, traveller => Assert.NotNull(traveller.Goal));

        string file = Path.Combine(_folder, "on-the-way.save.json");
        SaveFile.Write(file, map, campaign.State);
        Campaign loaded = SaveFile.Load(file, Content).Campaign;
        Assert.Equal(campaign.State.Travellers.Select(traveller => (traveller.Position, traveller.Goal, traveller.Until)), loaded.State.Travellers.Select(traveller => (traveller.Position, traveller.Goal, traveller.Until)));
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        foreach (Campaign game in (Campaign[])[campaign, loaded])
        {
            PlayUntil(game, 20);
        }

        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
    }

    [Fact]
    public void Travellers_and_better_trade_are_saved()
    {
        MapFile map = Map();
        Campaign campaign = Start(map);
        PlayUntil(campaign, Rules.First);
        campaign.State.Players[0].Gold = 10_000;
        Assert.True(campaign.Execute(new BuyTrade(West.Id)).IsDone);
        Assert.True(campaign.Execute(new HireMercenary(West.Id, campaign.MercenariesAt(campaign.State.Sites[0])[0].Id)).IsDone);

        string file = Path.Combine(_folder, "travellers.save.json");
        SaveFile.Write(file, map, campaign.State);
        Campaign loaded = SaveFile.Load(file, Content).Campaign;
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        foreach (Campaign game in (Campaign[])[campaign, loaded])
        {
            for (int round = 0; round < 12; round++)
            {
                game.Execute(new EndTurn());
                CampaignTests.PlayOthers(game);
            }
        }

        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
    }

    /// <summary>Its places have no followers left, so it could recruit nobody else.</summary>
    [Fact]
    public void The_computer_hires_mercenaries_when_nobody_else_can_join()
    {
        Campaign campaign = Start();
        PlayUntil(campaign, Rules.First);
        Site east = campaign.State.Sites.Single(site => site.Id == East.Id);
        east.Followers = 0;
        campaign.State.Players[1].Gold = 5000;
        campaign.Execute(new EndTurn());
        IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign, _ => false);
        Assert.NotEmpty(events.OfType<MercenaryHired>());
        Assert.Empty(events.OfType<SquadRecruited>());
    }

    /// <summary>Its army is away from home, so it needs far more than its capital yields.</summary>
    [Fact]
    public void The_computer_buys_better_trade_when_it_pays()
    {
        MapFile map = Map();
        Campaign campaign = Start(map with { Starts = [map.Starts[0], map.Starts[1] with { Squads = [.. Enumerable.Repeat(new SquadSpec("base:wolf-rider"), 8)] }] });
        PlayUntil(campaign, Rules.First);
        campaign.State.Players[1].Gold = 1000;
        campaign.State.Armies[1].Position = new GridPoint(28, 22);
        Assert.True((campaign.NetIncomeWithDeal(1) - campaign.NetIncomeOf(1)) * Content.Rules.Opponent.Payback >= Rules.TradePrice);
        campaign.Execute(new EndTurn());
        Assert.Contains(new TradeImproved(1, East.Id, Rules.TradeTurns), CampaignAi.PlayTurn(campaign, _ => false));
    }

    /// <summary>
    /// The artifact waits at a village of its own, and the lord fetches it. It only gives mana, so the lord has to be somebody who casts.
    /// Without a guild no other champion can join and be there first.
    /// </summary>
    [Fact]
    public void The_computer_buys_an_artifact_and_its_lord_fetches_it()
    {
        MapFile map = Map(new MapSite("village", "base:village", "Village", 28, 16, 0, []));
        Campaign campaign = Start(map with { Starts = [map.Starts[0], map.Starts[1] with { Squads = [new SquadSpec("base:mage")] }] });
        Site village = campaign.State.Sites.Single(site => site.Id == "village");
        village.Owner = 1;
        campaign.State.Sites.Single(site => site.Id == East.Id).Buildings.Clear();
        campaign.State.Players[1].Gold = 5000;
        Traveller merchant = campaign.State.Travellers.First(traveller => traveller.Kind == TravellerKind.Merchant && traveller.Host == 1);
        (merchant.Site, merchant.Goal, merchant.Position, merchant.Until) = (village.Id, null, village.Position, 100);
        string artifact = merchant.Artifact!;
        campaign.Execute(new EndTurn());
        Assert.Contains(new ArtifactBought(1, village.Id, artifact), CampaignAi.PlayTurn(campaign, _ => false));
        for (int round = 0; round < 3 && campaign.State.Artifacts.Single(held => held.Id == artifact).Bearer is null; round++)
        {
            CampaignTests.PlayOthers(campaign);
            campaign.Execute(new EndTurn());
            CampaignAi.PlayTurn(campaign, _ => false);
        }

        Assert.Equal(campaign.State.Players[1].Lord, campaign.State.Artifacts.Single(held => held.Id == artifact).Bearer);
    }

    /// <param name="site">Where everybody sees that they have settled down, or null on the road.</param>
    private static void AssertOnlySeen(Traveller traveller, string? site = null)
    {
        Assert.Equal((Player.Nobody, site, null, 0, null), (traveller.Host, traveller.Site, traveller.Goal, traveller.Until, traveller.Artifact));
        Assert.Empty(traveller.Squads);
        Assert.Empty(traveller.Sets);
    }

    /// <summary>West belongs to the first player and East to the second, who both start there.</summary>
    private static MapFile Map(params MapSite[] others) => CampaignTests.Map([West, East, .. others]);

    private static Campaign Start(MapFile? map = null, ulong seed = 1) => (map ?? Map()).StartCampaign(Content, seed, humanStart: 0);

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
