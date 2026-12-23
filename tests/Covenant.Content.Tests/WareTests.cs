using System.Text.Json.Nodes;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Merchants who sell weapons and armour for whole squads: which, when, to whom, and when the computer buys them.</summary>
public sealed class WareTests : IDisposable
{
    private const string Captain = "base:captain";
    private const string Light = "base:light-infantry";
    private const string Heavy = "base:heavy-infantry";
    private const string Riders = "base:heavy-cavalry";
    private const string Archers = "base:archer";
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly TravellerRules Rules = Content.Rules.Travellers;
    private static readonly MapSite West = new("west", "base:capital", "West", 4, 4, 0, []);
    private static readonly MapSite East = new("east", "base:capital", "East", 28, 28, 0, []);
    private static readonly Kit Swords = new(1, WeaponShape.Sword, Grip.Shield);
    private static readonly Kit Axes = new(2, WeaponShape.Axe, Grip.BothHands);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-wares-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(5, 1)]
    [InlineData(11, 1)]
    [InlineData(12, 2)]
    [InlineData(23, 2)]
    [InlineData(24, 3)]
    [InlineData(50, 3)]
    public void A_merchant_sets_out_with_two_sets_that_get_better_with_time(int turn, int craft)
    {
        // What they have at the beginning is as good as at any other time before the first steps.
        Campaign campaign = Start([Captain], Content);
        Assert.Equal([1, 1], campaign.State.Travellers.First(traveller => traveller.Kind == TravellerKind.Merchant).Sets.Select(set => set.Craft));

        // All of them have come, and leave on this turn.
        PlayUntil(campaign, turn - 1);
        campaign.State.Travellers.ForEach(traveller => (traveller.Site, traveller.Goal, traveller.Position, traveller.Until) = (West.Id, null, new GridPoint(West.X, West.Y), turn));
        PlayUntil(campaign, turn);
        foreach (Traveller traveller in campaign.State.Travellers)
        {
            Assert.Null(traveller.Site);
            Assert.Equal(traveller.Kind == TravellerKind.Merchant ? [craft, craft] : [], traveller.Sets.Select(set => set.Craft));

            // One for each way to fight, so there is always one that a faction does not have to change anything for.
            Assert.Equal(traveller.Sets.Count, traveller.Sets.Select(set => set.Grip).Distinct().Count());
            Assert.All(traveller.Sets, set => Assert.True(set.Weapon!.Value.HasFamily()));
        }

        // They bring the same along to the next place.
        Dictionary<Traveller, Kit[]> brought = campaign.State.Travellers.ToDictionary(traveller => traveller, traveller => traveller.Sets.ToArray());
        PlayUntil(campaign, campaign.State.Travellers.Max(traveller => traveller.Until));
        Assert.All(campaign.State.Travellers.Where(traveller => traveller.Site is not null), traveller => Assert.Equal(brought[traveller], traveller.Sets));
        Assert.Contains(campaign.State.Travellers, traveller => traveller is { Site: not null, Kind: TravellerKind.Merchant });
    }

    /// <summary>All weapons come up, and what a merchant sells changes nothing about where anybody goes and what else they bring.</summary>
    [Fact]
    public void Wares_have_dice_of_their_own()
    {
        HashSet<WeaponShape> seen = [];
        for (ulong seed = 1; seed <= 5; seed++)
        {
            (Campaign with, Campaign without) = (Start([Captain], Content, seed), Start([Captain], With(Rules with { Sets = 0 }), seed));
            while (with.State.Turn < 40)
            {
                CampaignTests.PlayRound(with);
                CampaignTests.PlayRound(without);
                Assert.Equal(without.State.Travellers.Select(Visit), with.State.Travellers.Select(Visit));
                Assert.All(without.State.Travellers, traveller => Assert.Empty(traveller.Sets));
                seen.UnionWith(with.State.Travellers.SelectMany(traveller => traveller.Sets).Select(set => set.Weapon!.Value));
            }
        }

        Assert.Equal(Enum.GetValues<WeaponShape>().Where(weapon => weapon.HasFamily()), seen.Order());

        static (int Host, object Position, string? Site, string? Goal, int Until, string? Artifact, string Squads) Visit(Traveller traveller) =>
            (traveller.Host, traveller.Position, traveller.Site, traveller.Goal, traveller.Until, traveller.Artifact, string.Join(',', traveller.Squads.Select(squad => squad.Unit)));
    }

    [Fact]
    public void Whoever_gains_the_most_takes_what_the_player_buys()
    {
        Campaign campaign = Visited([Captain, Light, Riders, Archers], Swords, Axes);
        (Player player, Army army, Site west) = (campaign.State.Players[0], campaign.State.Armies[0], campaign.State.Sites[0]);
        IReadOnlyList<SetOffer> offers = campaign.SetOffersAt(west);
        Assert.Equal([(0, Swords, 25, Riders, null), (1, Axes, 50, Riders, null)], offers.Select(offer => (offer.Number, offer.Set, offer.Price, offer.Taker?.Unit, offer.Refusal)));

        CommandResult result = campaign.Execute(new BuySet(West.Id, 1));
        Squad riders = army.Squads[2];
        Assert.Equal(new SetBought(0, West.Id, riders.Id, Axes), Assert.Single(result.Events));
        Assert.Equal((1000 - 50, Swords), (player.Gold, Assert.Single(campaign.MerchantsAt(west)[0].Sets)));

        // Like a set out of a lair, it is put on when the turn ends, and until then somebody else can have it. They can still march.
        Assert.Null(riders.Kit);
        Assert.Equal(new NewSet(riders.Id, Axes), Assert.Single(player.NewSets));
        Assert.True(riders.Movement > 0);

        // The other one is for somebody else now, because the riders have better already.
        Assert.NotEqual(Riders, Assert.Single(campaign.SetOffersAt(west)).Taker!.Unit);
        Assert.True(campaign.Execute(new BuySet(West.Id, 0)).IsDone);
        Assert.Empty(campaign.SetOffersAt(west));
        campaign.Execute(new EndTurn());
        Assert.Equal(new Kit(2), riders.Kit);
        Assert.Equal(2, army.Squads.Count(squad => squad.Kit is not null));
    }

    [Fact]
    public void Nobody_buys_what_nobody_can_use()
    {
        Campaign campaign = Visited([Captain, Heavy], Swords);
        Army army = campaign.State.Armies[0];
        ulong before = campaign.State.Hash();
        Refuse("refusal.not-your-place", East.Id, 0);
        Refuse("refusal.not-your-place", "nowhere", 0);
        Refuse("refusal.not-for-sale", West.Id, 1);
        Refuse("refusal.not-for-sale", West.Id, -1);
        Assert.Equal(before, campaign.State.Hash());

        campaign.State.Players[0].Gold = 24;
        Refuse("refusal.no-gold", West.Id, 0);
        army.Squads[1].Kit = new Kit(1, WeaponShape.Axe, Grip.Shield);
        Refuse("refusal.nobody-better-off", West.Id, 0);
        army.Squads[1].Kit = null;
        army.Position = new GridPoint(6, 4);
        Refuse("refusal.no-army-here", West.Id, 0);
        Assert.Null(Assert.Single(campaign.SetOffersAt(campaign.State.Sites[0])).Taker);
        Assert.Equal((24, 0), (campaign.State.Players[0].Gold, campaign.State.Players[0].NewSets.Count));

        void Refuse(string refusal, string site, int number) => Assert.Equal(refusal, campaign.Execute(new BuySet(site, number)).Refusal);
    }

    [Fact]
    public void Only_the_owner_of_the_place_knows_what_a_merchant_sells()
    {
        Campaign campaign = Visited([Captain, Heavy], Swords, Axes);
        Assert.Equal([Swords, Axes], campaign.ViewOf(0).State.Travellers.SelectMany(traveller => traveller.Sets));
        Assert.Equal(2, campaign.ViewOf(0).SetOffersAt(campaign.State.Sites[0]).Count);
        campaign.State.Armies[1].Position = new GridPoint(6, 4);

        // The other player stands before the gates, and only sees that a merchant is there.
        Traveller seen = Assert.Single(campaign.ViewOf(1).State.Travellers);
        Assert.Equal(campaign.State.Sites[0].Position, seen.Position);
        Assert.Empty(seen.Sets);
    }

    /// <summary>A merchant stays when others take the place, and deals with whoever it belongs to.</summary>
    [Fact]
    public void Whoever_takes_the_place_can_buy_there()
    {
        Campaign campaign = Visited([Captain, Heavy], Swords);
        (Site west, Army army) = (campaign.State.Sites[0], campaign.State.Armies[1]);
        campaign.State.Armies[0].Position = new GridPoint(10, 4);
        (west.Owner, army.Position) = (1, west.Position);
        campaign.State.Players[1].Gold = 100;
        Assert.Empty(campaign.ViewOf(0).State.Travellers.SelectMany(traveller => traveller.Sets));
        Assert.Equal("refusal.not-your-place", campaign.Execute(new BuySet(West.Id, 0)).Refusal);

        campaign.Execute(new EndTurn());
        Assert.Equal(1, campaign.State.ActivePlayer);
        int taker = Assert.Single(campaign.ViewOf(1).SetOffersAt(west)).Taker!.Id;
        Assert.Contains(army.Squads, squad => squad.Id == taker);
        Assert.True(campaign.Execute(new BuySet(West.Id, 0)).IsDone);
        Assert.Equal((new NewSet(taker, Swords), 0), (Assert.Single(campaign.State.Players[1].NewSets), campaign.State.Players[0].NewSets.Count));
    }

    /// <summary>Whoever goes on with an older game finds a merchant with nothing of the kind, and the next one brings some.</summary>
    [Fact]
    public void A_save_from_before_merchants_had_sets_goes_on()
    {
        Campaign campaign = Visited([Captain, Heavy], Swords, Axes);
        string file = Save(campaign);
        JsonNode save = JsonNode.Parse(File.ReadAllText(file))!;
        foreach (JsonNode? traveller in save["state"]!["travellers"]!.AsArray())
        {
            Assert.True(traveller!.AsObject().Remove("sets"));
        }

        File.WriteAllText(file, save.ToJsonString());
        Campaign older = SaveFile.Load(file, Content).Campaign;
        Assert.Empty(older.SetOffersAt(older.State.Sites[0]));
        Traveller merchant = older.MerchantsAt(older.State.Sites[0]).Single();
        merchant.Until = older.State.Turn + 1;
        for (int round = 0; round < 30 && merchant.Sets.Count == 0; round++)
        {
            CampaignTests.PlayRound(older);
        }

        Assert.Equal(Rules.Sets, merchant.Sets.Count);
    }

    [Fact]
    public void What_a_merchant_sells_is_saved()
    {
        Campaign campaign = Visited([Captain, Heavy], Swords, Axes);
        Campaign loaded = SaveFile.Load(Save(campaign), Content).Campaign;
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        Assert.Equal([Swords, Axes], loaded.MerchantsAt(loaded.State.Sites[0]).Single().Sets);
        ulong before = campaign.State.Hash();
        campaign.MerchantsAt(campaign.State.Sites[0]).Single().Sets.RemoveAt(0);
        Assert.NotEqual(before, campaign.State.Hash());

        foreach (Action<Traveller> spoil in (Action<Traveller>[])
        [
            merchant => merchant.Sets.Add(new Kit(0)),
            merchant => merchant.Sets.Add(new Kit(4)),
            merchant => merchant.Sets.Add(new Kit(1, WeaponShape.Bow)),
            merchant => merchant.Sets.AddRange(Enumerable.Repeat(Swords, 11)),
        ])
        {
            campaign = Visited([Captain, Heavy], Swords);
            spoil(campaign.MerchantsAt(campaign.State.Sites[0]).Single());
            Assert.Contains("sells weapons and armour that cannot exist", Assert.Throws<ContentException>(() => SaveFile.Load(Save(campaign), Content)).Message, StringComparison.Ordinal);
        }
    }

    /// <summary>It buys for those for whom smiths would ask about as much, and only where one of its armies stands.</summary>
    [Fact]
    public void The_computer_buys_a_set_for_its_best_troops()
    {
        Assert.Contains(Bought([Captain, Riders], at: East), happened => happened.Set == Axes);
        Assert.Empty(Bought([Captain, Light, Archers], at: East));
        Assert.Empty(Bought([Captain, Riders], at: null));

        IEnumerable<SetBought> Bought(string[] squads, MapSite? at)
        {
            Campaign campaign = Visited([Captain], Swords, Axes);
            Traveller merchant = campaign.MerchantsAt(campaign.State.Sites[0]).Single();
            Site east = campaign.State.Sites[1];
            (merchant.Host, merchant.Site, merchant.Position, merchant.Artifact) = (1, east.Id, east.Position, null);
            Army army = campaign.State.Armies[1];
            army.Squads.Clear();
            army.Squads.AddRange(squads.Select(unit => Squad.Fresh(Content, campaign.State.TakeId(), unit, level: 1)));
            army.Position = at is null ? new GridPoint(28, 20) : east.Position;
            campaign.State.Players[1].Lord = army.Squads[0].Id;
            campaign.Execute(new EndTurn());

            // Nobody else can join, and nobody comes home.
            (campaign.State.Players[1].Gold, east.Followers) = (1000, 0);
            army.Squads.ForEach(squad => squad.Movement = 0);
            return CampaignAi.PlayTurn(campaign, _ => false).OfType<SetBought>();
        }
    }

    [Fact]
    public void Rules_for_wares_that_make_no_sense_say_what_is_wrong()
    {
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        string own = File.ReadAllText(Path.Combine(Folders.BaseContent, "rules.json"));
        foreach ((string before, string after, string problem) in ((string, string, string)[])
        [
            ("\"sets\": 2", "\"sets\": 11", "rules: travellers.sets is 11, outside 0 to 10"),
            ("\"setPrice\": 25", "\"setPrice\": 0", "rules: travellers.setPrice is 0, outside 1 to 100000"),
            ("\"setTurns\": 12", "\"setTurns\": 0", "rules: travellers.setTurns is 0, outside 1 to 1000"),
        ])
        {
            Assert.Contains(before, own, StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(_folder, "rules.json"), own.Replace(before, after, StringComparison.Ordinal));
            Assert.Contains(problem, Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Message, StringComparison.Ordinal);
        }
    }

    private static GameContent With(TravellerRules rules) => Content with { Rules = Content.Rules with { Travellers = rules } };

    private static Campaign Start(IReadOnlyList<string> squads, GameContent content, ulong seed = 1)
    {
        return Map(squads).StartCampaign(content, seed, humanStart: 0);
    }

    private static MapFile Map(IReadOnlyList<string> squads)
    {
        MapFile map = CampaignTests.Map(West, East);
        return map with { Starts = [map.Starts[0] with { Squads = [.. squads.Select(unit => new SquadSpec(unit))] }, map.Starts[1]] };
    }

    /// <summary>The army of the first player stands at its capital, where a merchant sells these sets. The player has 1000 gold.</summary>
    private static Campaign Visited(IReadOnlyList<string> squads, params Kit[] sets)
    {
        Campaign campaign = Start(squads, Content);
        campaign.State.Players[0].Gold = 1000;
        campaign.State.Travellers.RemoveAll(traveller => traveller.Kind != TravellerKind.Merchant || traveller.Host != 0);
        Traveller merchant = campaign.State.Travellers.Single();
        Site west = campaign.State.Sites[0];
        (merchant.Site, merchant.Goal, merchant.Position, merchant.Until) = (west.Id, null, west.Position, 100);
        merchant.Sets.Clear();
        merchant.Sets.AddRange(sets);
        return campaign;
    }

    private string Save(Campaign campaign)
    {
        string file = Path.Combine(_folder, "wares.save.json");
        SaveFile.Write(file, Map([Captain, Heavy]), campaign.State);
        return file;
    }

    private static void PlayUntil(Campaign campaign, int turn)
    {
        while (campaign.State.Turn < turn)
        {
            CampaignTests.PlayRound(campaign);
        }
    }
}
