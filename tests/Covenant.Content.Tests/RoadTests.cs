using System.Text.Json.Nodes;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Armies that deal with mercenaries and merchants on the road, how long those stay at a place, and what becomes of a band when everybody is hired.</summary>
public sealed class RoadTests : IDisposable
{
    private const string Captain = "base:captain";
    private const string Heavy = "base:heavy-infantry";
    private const string Riders = "base:heavy-cavalry";
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly TravellerRules Rules = Content.Rules.Travellers;
    private static readonly MapSite West = new("west", "base:capital", "West", 4, 4, 0, []);
    private static readonly MapSite East = new("east", "base:capital", "East", 28, 28, 0, []);
    private static readonly Kit Axes = new(2, WeaponShape.Axe, Grip.BothHands);
    private static readonly GridPoint Road = new(12, 6);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-road-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>Longer than anywhere before even in a small village, and the longer the more people live there, up to a limit.</summary>
    [Theory]
    [InlineData(0, 3)]
    [InlineData(2, 4)]
    [InlineData(7, 4)]
    [InlineData(8, 5)]
    [InlineData(27, 6)]
    [InlineData(100, 7)]
    [InlineData(343, 10)]
    [InlineData(800, 12)]
    [InlineData(100_000, 12)]
    public void The_more_people_live_at_a_place_the_longer_they_stay(int followers, int turns)
    {
        Campaign campaign = Start([Captain]);
        Site west = campaign.State.Sites[0];
        west.Followers = followers;
        Assert.Equal(turns, campaign.StayAt(west));
        PlayUntil(campaign, Rules.First);
        west.Followers = 0;
        Assert.All(campaign.TravellersAt(west), traveller => Assert.Equal(Rules.First + turns, traveller.Until));
    }

    /// <summary>Most of their time is spent at places, as the player sees them.</summary>
    [Fact]
    public void They_stay_longer_than_they_walk()
    {
        Campaign campaign = Start([Captain]);
        PlayUntil(campaign, Rules.First);
        (int stays, int walks) = (0, 0);
        while (campaign.State.Turn < 60)
        {
            CampaignTests.PlayRound(campaign);
            stays += campaign.State.Travellers.Count(traveller => traveller.Site is not null);
            walks += campaign.State.Travellers.Count(traveller => traveller.Site is null);
        }

        Assert.True(stays > walks, $"They stayed for {stays} turns and walked for {walks}.");
    }

    [Fact]
    public void An_army_hires_whom_it_meets_on_the_road()
    {
        (Campaign campaign, Traveller band, Army army) = Met(TravellerKind.Mercenaries, [Captain, Heavy]);
        Player player = campaign.State.Players[0];
        Site west = campaign.State.Sites[0];
        Squad squad = band.Squads[1];
        (int followers, int price) = (west.Followers, campaign.WorthOf(squad));
        CommandResult result = campaign.Execute(new HireOnTheRoad(army.Id, squad.Id));
        Assert.Equal(new MercenaryHired(0, null, army.Id, army.Position, squad.Id, squad.Unit), Assert.Single(result.Events));
        Assert.Equal((1000 - price, followers), (player.Gold, west.Followers));
        Assert.Same(squad, army.Squads[^1]);
        Assert.Equal(Rules.Squads - 1, band.Squads.Count);
        Assert.Equal((null, Road), (band.Site, band.Position));
        Assert.True(squad.Movement > 0);
    }

    /// <summary>Each of them leaves the campaign exactly as it was.</summary>
    [Fact]
    public void What_cannot_be_done_on_the_road_is_refused()
    {
        (Campaign campaign, Traveller band, Army army) = Met(TravellerKind.Mercenaries, [Heavy]);
        Traveller merchant = campaign.State.Travellers.First(traveller => traveller.Kind == TravellerKind.Merchant);
        (merchant.Position, merchant.Goal) = (Road, null);
        merchant.Sets.Clear();
        merchant.Sets.Add(new Kit(1, WeaponShape.Bow));
        int squad = band.Squads[0].Id;
        int theirs = campaign.State.Armies[1].Id;
        Refused(new HireOnTheRoad(theirs, squad), "refusal.not-your-army");
        Refused(new BuyArtifactOnTheRoad(theirs, merchant.Artifact!), "refusal.not-your-army");
        Refused(new BuySetOnTheRoad(theirs, 0), "refusal.not-your-army");
        Refused(new BuyTradeOnTheRoad(77), "refusal.not-your-army");
        Refused(new HireOnTheRoad(army.Id, 77), "refusal.no-mercenary");
        Refused(new BuyArtifactOnTheRoad(army.Id, "base:nothing"), "refusal.not-for-sale");
        Refused(new BuySetOnTheRoad(army.Id, 1), "refusal.not-for-sale");

        // Nobody in the army could carry it, and there is no place where it could wait.
        Refused(new BuyArtifactOnTheRoad(army.Id, merchant.Artifact!), "refusal.no-champion-here");
        army.Squads[0].Kit = new Kit(1, WeaponShape.Axe, Grip.Shield);
        Refused(new BuySetOnTheRoad(army.Id, 0), "refusal.nobody-better-off");

        campaign.State.Players[0].Gold = 0;
        Refused(new HireOnTheRoad(army.Id, squad), "refusal.no-gold");
        Refused(new BuyTradeOnTheRoad(army.Id), "refusal.no-gold");
        campaign.State.Players[0].Gold = 1000;
        while (campaign.HasRoom(army))
        {
            army.Squads.Add(Squad.Fresh(Content, campaign.State.TakeId(), Heavy, level: 1));
        }

        Refused(new HireOnTheRoad(army.Id, squad), "refusal.army-full");

        // Two tiles away is too far.
        army.Squads.RemoveRange(1, army.Squads.Count - 1);
        army.Position = new GridPoint(Road.X + 2, Road.Y);
        Refused(new HireOnTheRoad(army.Id, squad), "refusal.no-mercenary");
        Refused(new BuyTradeOnTheRoad(army.Id), "refusal.no-merchant");

        // Whoever stays at a place only deals with its owner there, and not with an army, whoever it belongs to.
        army.Position = new GridPoint(West.X + 1, West.Y);
        foreach (int owner in (int[])[0, 1])
        {
            campaign.State.Sites[0].Owner = owner;
            (band.Site, band.Goal, band.Position) = (West.Id, null, new GridPoint(West.X, West.Y));
            Refused(new HireOnTheRoad(army.Id, squad), "refusal.no-mercenary");
            Assert.Equal(owner == 0, campaign.Execute(new HireMercenary(West.Id, band.Squads[^1].Id)).IsDone);
        }

        void Refused(CampaignCommand command, string refusal)
        {
            ulong before = campaign.State.Hash();
            Assert.Equal(refusal, campaign.Execute(command).Refusal);
            Assert.Equal(before, campaign.State.Hash());
        }
    }

    /// <summary>
    /// A band without anybody left is gone at once, and a new one comes from far away. The next player has the visit, unless
    /// somebody else has hired those who were on their way to one.
    /// </summary>
    [Theory]
    [InlineData(true, 0, 1)]
    [InlineData(true, 1, 1)]
    [InlineData(false, 0, 1)]
    public void When_the_last_one_is_hired_a_new_band_sets_out_from_afar(bool isOnTheRoad, int host, int next)
    {
        (Campaign campaign, Traveller band, Army army) = Met(TravellerKind.Mercenaries, [Captain]);
        band.Host = host;
        campaign.State.Players[0].Gold = 10_000;
        if (!isOnTheRoad)
        {
            (band.Site, band.Goal, band.Position) = (West.Id, null, new GridPoint(West.X, West.Y));
        }

        int[] hired = [.. band.Squads.Select(squad => squad.Id)];
        foreach (int squad in hired)
        {
            Assert.True(campaign.Execute(isOnTheRoad ? new HireOnTheRoad(army.Id, squad) : new HireMercenary(West.Id, squad)).IsDone);
        }

        Assert.Equal((next, null, Rules.Squads), (band.Host, band.Site, band.Squads.Count));
        Assert.DoesNotContain(band.Squads, squad => hired.Contains(squad.Id));
        Assert.Equal(campaign.State.Sites.Single(site => site.Owner == next).Id, band.Goal);
        Assert.All(Enumerable.Range(0, 2), player => Assert.False(campaign.ViewOf(player).IsInSight(band.Position)));
        Assert.True(band.Until >= campaign.State.Turn + Rules.First - 1);

        // It arrives like any other.
        int[] squads = [.. band.Squads.Select(squad => squad.Id)];
        PlayUntil(campaign, band.Until);
        Assert.Equal(next, campaign.State.Sites.Single(site => site.Id == band.Site).Owner);
        Assert.Equal(squads, band.Squads.Select(squad => squad.Id));
    }

    [Fact]
    public void A_merchant_on_the_road_sells_the_same_as_at_a_place()
    {
        (Campaign campaign, Traveller merchant, Army army) = Met(TravellerKind.Merchant, [Captain, Heavy, Riders]);
        Player player = campaign.State.Players[0];
        player.Gold = 10_000;
        merchant.Sets.Clear();
        merchant.Sets.Add(Axes);
        string artifact = merchant.Artifact!;

        CommandResult result = campaign.Execute(new BuyArtifactOnTheRoad(army.Id, artifact));
        Assert.Equal([new ArtifactBought(0, null, artifact), new ArtifactTaken(0, artifact, army.Squads[0].Id)], result.Events);
        Assert.Equal((null, army.Squads[0].Id), (merchant.Artifact, campaign.State.Artifacts.Single(bought => bought.Id == artifact).Bearer));

        // Whoever gains the most takes it, as at a place.
        SetOffer offer = Assert.Single(campaign.SetOffersFor(army));
        Assert.Equal((0, Axes, 2 * Rules.SetPrice, Riders, null), (offer.Number, offer.Set, offer.Price, offer.Taker?.Unit, offer.Refusal));
        Assert.Equal(new SetBought(0, null, army.Squads[2].Id, Axes), Assert.Single(campaign.Execute(new BuySetOnTheRoad(army.Id, 0)).Events));
        Assert.Equal(new NewSet(army.Squads[2].Id, Axes), Assert.Single(player.NewSets));
        Assert.Empty(merchant.Sets);

        Assert.Equal(new TradeImproved(0, null, Rules.TradeTurns), Assert.Single(campaign.Execute(new BuyTradeOnTheRoad(army.Id)).Events));
        Assert.Equal("refusal.has-deal", campaign.Execute(new BuyTradeOnTheRoad(army.Id)).Refusal);
        Assert.Equal(10_000 - Content.Artifacts[artifact].Price - (2 * Rules.SetPrice) - Rules.TradePrice, player.Gold);

        // With nothing left to sell, they have found something by the time they arrive.
        PlayUntil(campaign, merchant.Until);
        Assert.NotNull(merchant.Site);
        Assert.Equal(Rules.Sets, merchant.Sets.Count);
    }

    /// <summary>A player sees who they are from afar, and what they offer only when an army stands with them. Where they go nobody tells.</summary>
    [Fact]
    public void Only_whoever_stands_with_them_knows_what_they_offer()
    {
        (Campaign campaign, Traveller band, Army army) = Met(TravellerKind.Mercenaries, [Captain]);
        PlayerView view = campaign.ViewOf(0);
        Traveller met = Assert.Single(view.TravellersWith(army));
        Assert.Equal((Player.Nobody, null, null, 0), (met.Host, met.Site, met.Goal, met.Until));
        Assert.Equal(band.Squads, met.Squads);
        Assert.Equal(band.Squads, view.MercenariesWith(army));
        int number = view.NumberOf(met);
        Assert.Same(band, campaign.State.Travellers[number]);

        army.Position = new GridPoint(Road.X + 4, Road.Y);
        view = campaign.ViewOf(0);
        Assert.Empty(view.TravellersWith(army));
        Traveller seen = view.FindTraveller(number)!;
        Assert.Equal((band.Position, 0), (seen.Position, seen.Squads.Count));
        Assert.Null(campaign.ViewOf(1).FindTraveller(number));

        // Somebody else at whose place they stay knows all of it, and whoever stands before the gates only that they stay there.
        campaign.State.Sites[0].Owner = 1;
        (band.Site, band.Goal, band.Position, army.Position) = (West.Id, null, new GridPoint(West.X, West.Y), new GridPoint(West.X + 1, West.Y));
        seen = campaign.ViewOf(0).FindTraveller(number)!;
        Assert.Equal((West.Id, 0, 0), (seen.Site, seen.Until, seen.Squads.Count));
        Assert.Empty(campaign.ViewOf(0).TravellersWith(army));
        Assert.Equal(band.Squads, campaign.ViewOf(1).FindTraveller(number)!.Squads);
    }

    /// <summary>It has the gold, and nobody could join it anywhere else.</summary>
    [Fact]
    public void The_computer_deals_with_whomever_its_army_passes()
    {
        (Campaign campaign, Traveller band, _) = Met(TravellerKind.Mercenaries, [Heavy]);
        Traveller merchant = campaign.State.Travellers.First(traveller => traveller.Kind == TravellerKind.Merchant);
        Army army = campaign.State.Armies[1];
        army.Squads.Clear();
        army.Squads.AddRange(((string[])[Captain, Riders]).Select(unit => Squad.Fresh(Content, campaign.State.TakeId(), unit, level: 1)));
        army.Position = new GridPoint(28, 20);
        (campaign.State.Players[1].Lord, campaign.State.Players[1].Gold, campaign.State.Sites[1].Followers) = (army.Squads[0].Id, 5000, 0);
        foreach (Traveller traveller in (Traveller[])[band, merchant])
        {
            (traveller.Goal, traveller.Position, traveller.Until) = (null, new GridPoint(28, 21), 100);
        }

        merchant.Sets.Clear();
        merchant.Sets.Add(Axes);
        string artifact = merchant.Artifact!;
        int[] squads = [.. band.Squads.Select(squad => squad.Id)];
        campaign.Execute(new EndTurn());
        IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign, _ => false);
        MercenaryHired[] hired = [.. events.OfType<MercenaryHired>()];
        Assert.NotEmpty(hired);
        Assert.All(hired, squad => Assert.Equal((1, null, army.Id), (squad.Player, squad.Site, squad.Army)));
        Assert.Contains(hired, squad => squads.Contains(squad.Squad));
        Assert.Contains(new ArtifactBought(1, null, artifact), events);
        Assert.Contains(events.OfType<SetBought>(), set => set is { Player: 1, Site: null } && set.Set == Axes);
    }

    /// <summary>
    /// What they offer on the road is saved. In older games bands had nobody with them there, so they get somebody when such a game
    /// goes on, and an army that stands with them does not find an empty band.
    /// </summary>
    [Fact]
    public void Those_on_the_road_are_saved_with_what_they_offer()
    {
        (Campaign campaign, Traveller band, Army army) = Met(TravellerKind.Mercenaries, [Captain]);
        string file = Path.Combine(_folder, "road.save.json");
        SaveFile.Write(file, Map([Captain]), campaign.State);
        Campaign loaded = SaveFile.Load(file, Content).Campaign;
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        Assert.True(loaded.Execute(new HireOnTheRoad(army.Id, band.Squads[0].Id)).IsDone);

        JsonNode save = JsonNode.Parse(File.ReadAllText(file))!;
        foreach (JsonNode? traveller in save["state"]!["travellers"]!.AsArray())
        {
            traveller!["squads"] = new JsonArray();
            traveller["sets"] = new JsonArray();
        }

        File.WriteAllText(file, save.ToJsonString());
        Campaign older = SaveFile.Load(file, Content).Campaign;
        Assert.Equal(Rules.Squads, older.MercenariesWith(older.State.Armies[0]).Count);
        Assert.All(older.State.Travellers.Where(traveller => traveller.Kind == TravellerKind.Mercenaries), traveller => Assert.Equal(Rules.Squads, traveller.Squads.Count));
        Assert.True(older.Execute(new HireOnTheRoad(older.State.Armies[0].Id, older.MercenariesWith(older.State.Armies[0])[0].Id)).IsDone);
        PlayUntil(older, Rules.First);
        Assert.All(older.State.Travellers.Where(traveller => traveller.Kind == TravellerKind.Merchant), traveller => Assert.Equal(Rules.Sets, traveller.Sets.Count));
    }

    /// <summary>One of those who visit the first player stands on the road, with that player's army right beside them. Nobody else is near.</summary>
    private static (Campaign Campaign, Traveller Traveller, Army Army) Met(TravellerKind kind, IReadOnlyList<string> squads)
    {
        Campaign campaign = Start(squads);
        campaign.State.Players[0].Gold = 1000;
        Traveller met = campaign.State.Travellers.First(traveller => traveller.Kind == kind && traveller.Host == 0);
        met.Position = Road;
        Army army = campaign.State.Armies[0];
        army.Position = new GridPoint(Road.X - 1, Road.Y - 1);
        campaign.State.Travellers.FindAll(traveller => traveller != met).ForEach(traveller => traveller.Position = new GridPoint(40, 6));
        return (campaign, met, army);
    }

    private static Campaign Start(IReadOnlyList<string> squads) => Map(squads).StartCampaign(Content, seed: 1, humanStart: 0);

    private static MapFile Map(IReadOnlyList<string> squads)
    {
        MapFile map = CampaignTests.Map(West, East);
        return map with { Starts = [map.Starts[0] with { Squads = [.. squads.Select(unit => new SquadSpec(unit))] }, map.Starts[1]] };
    }

    private static void PlayUntil(Campaign campaign, int turn)
    {
        while (campaign.State.Turn < turn)
        {
            CampaignTests.PlayRound(campaign);
        }
    }
}
