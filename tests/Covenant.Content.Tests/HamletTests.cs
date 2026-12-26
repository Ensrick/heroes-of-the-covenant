using System.Collections.Frozen;
using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Hamlets, whose raw goods settlements work up. The rules are in docs/design/economy.md, "Hamlets".</summary>
public class HamletTests
{
    private const string Brewery = "base:brewery";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly PlaceDef Vineyard = Content.Places["base:vineyard"];
    private static readonly PlaceDef Mine = Content.Places["base:mine"];

    [Fact]
    public void Nobody_builds_recruits_or_lives_in_a_hamlet()
    {
        PlaceDef[] hamlets = [.. Content.Places.Values.Where(place => place.Kind == PlaceKind.Hamlet)];
        Assert.Equal(5, hamlets.Length);
        Assert.All(hamlets, hamlet => Assert.Equal((0, 0, 0, 0, false), (hamlet.Ceiling, hamlet.Recruits, hamlet.Followers, hamlet.Fame, hamlet.IsSettled)));
        Assert.All(hamlets, hamlet => Assert.True(hamlet.Income > 0 && (hamlet.Yields != default || hamlet.Raw is not null)));

        (Campaign campaign, Site vineyard, Site capital, _) = WithHamlet();
        capital.Followers = 5;
        Assert.Empty(campaign.BuildingsFor(vineyard));
        Assert.Equal("refusal.nobody-lives-there", campaign.Execute(new SendFollowers(capital.Id, vineyard.Id, 1)).Refusal);

        // But somebody can guard it.
        UnitDef guard = campaign.GuardsOffered(capital, vineyard)[0];
        Assert.True(campaign.Execute(new SendFollowers(capital.Id, vineyard.Id, 1, guard.Id)).IsDone);
    }

    /// <summary>What a hamlet is worth to a realm that lacks nothing and has nothing left over: worth the way there, but less than a village.</summary>
    [Theory]
    [InlineData("base:fields", 7)]
    [InlineData("base:pasture", 8)]
    [InlineData("base:fishery", 8)]
    [InlineData("base:vineyard", 9)]
    [InlineData("base:mine", 14)]
    public void A_hamlet_pays_from_the_first_turn_on(string hamlet, int gold)
    {
        (Campaign campaign, Site site) = AtBalance(hamlet, 0);
        int before = campaign.NetIncomeOf(0);
        site.Owner = 0;
        Assert.Equal(gold, campaign.NetIncomeOf(0) - before);
        PlaceDef village = Content.Places["base:village"];
        Assert.True(gold < village.Income + Trade.GoldFor(Content.Rules.Trade, village.Yields), "a village is worth more");
    }

    /// <summary>
    /// Whatever is left over or missing, goods are worth more than what they are made of, as long as that brings any gold. When there
    /// is far too much of them, neither does. No single building is ever a loss, and the game knows before what each of them brings.
    /// </summary>
    [Theory]
    [InlineData("base:fields", "base:market")]
    [InlineData("base:vineyard", "base:brewery")]
    [InlineData("base:mine", "base:smithy", "base:town-temple", "base:counting-house")]
    [InlineData("base:mine", "base:counting-house", "base:town-temple", "base:smithy")]
    public void Goods_are_worth_more_than_what_they_are_made_of(string hamlet, params string[] buildings)
    {
        foreach (int balance in Enumerable.Range(-60, 121))
        {
            (Campaign campaign, Site site) = AtBalance(hamlet, balance);
            Site capital = campaign.State.Sites[0];
            site.Owner = 0;
            PlaceDef place = campaign.PlaceOf(site);
            int sold = campaign.IncomeOf(site) - place.Income;
            int raw = campaign.NetIncomeOf(0);
            Assert.Equal(sold, campaign.RawGoodsOf(site, 0).Sold);
            foreach (string building in buildings)
            {
                int before = campaign.NetIncomeOf(0);
                int foreseen = campaign.NetIncomeOnceBuilt(capital, Content.Buildings[building]);
                Assert.Equal(foreseen - before, campaign.GainOf(capital, Content.Buildings[building]).Net);
                capital.Buildings.Add(building);
                Assert.Equal(foreseen, campaign.NetIncomeOf(0));
                Assert.True(foreseen >= before, $"{building} costs {before - foreseen} at {balance}");
            }

            int gain = campaign.NetIncomeOf(0) - raw;
            Assert.True(sold > 0 ? gain > 0 : gain >= 0, $"{gain} more than {sold} at {balance}");
            Assert.Equal((place.Income + place.Raw!.Income, place.Raw.Yields), (campaign.IncomeOf(site), campaign.YieldsOf(site)));
        }
    }

    /// <summary>
    /// A second hamlet of a kind never brings more than the first, raw or not, and takes nothing away from it. What the places pay is what
    /// each of them says, so nothing gets lost on the way.
    /// </summary>
    [Theory]
    [InlineData("base:fields", "base:market")]
    [InlineData("base:vineyard", "base:brewery")]
    [InlineData("base:mine", "base:smithy")]
    [InlineData("base:pasture", "base:market")]
    public void Two_hamlets_never_bring_more_than_twice_one(string hamlet, string building)
    {
        foreach (int balance in Enumerable.Range(-60, 121))
        {
            (Campaign campaign, Site first) = AtBalance(hamlet, balance);
            Site second = new() { Id = "second", Place = first.Place, Name = "Second", Position = first.Position, Guards = [] };
            campaign.State.Sites.Add(second);
            foreach (bool isBuilt in (bool[])[false, true])
            {
                (first.Owner, second.Owner) = (Player.Nobody, Player.Nobody);
                campaign.State.Sites[0].Buildings.AddRange(isBuilt ? [building] : []);
                (int income, int net) = (campaign.IncomeOf(0), campaign.NetIncomeOf(0));
                first.Owner = 0;
                int alone = campaign.IncomeOf(first);
                int one = campaign.NetIncomeOf(0) - net;
                second.Owner = 0;
                Assert.Equal(alone, campaign.IncomeOf(first));
                Assert.True(campaign.IncomeOf(second) <= alone, $"at {balance}");
                Assert.Equal(income + alone + campaign.IncomeOf(second), campaign.IncomeOf(0));

                // What is made of them is traded together with everything else, and one gold piece can turn up there by rounding.
                bool isRaw = campaign.YieldsOf(first) == default;
                int two = campaign.NetIncomeOf(0) - net;
                Assert.True(two <= (2 * one) + (isRaw ? 0 : 1), $"{two} for both and {one} for one at {balance}");
            }
        }
    }

    /// <summary>What nobody can use yet ends no shortage, however much there is of it.</summary>
    [Theory]
    [InlineData(-30)]
    [InlineData(-1)]
    public void Raw_goods_feed_nobody(int balance)
    {
        (Campaign campaign, Site fields) = AtBalance("base:fields", balance);
        int before = campaign.NetIncomeOf(0);
        Hunger hunger = campaign.HungerOf(0);
        fields.Owner = 0;
        Assert.Equal(7, campaign.NetIncomeOf(0) - before);
        Assert.Equal(balance, (campaign.YieldsOf(0) - campaign.NeedsOf(0)).Food);
        Assert.True(campaign.HungerOf(0).Missing <= hunger.Missing, "their gold buys food");
    }

    /// <summary>The panel of a hamlet of somebody else says what it would bring the player. That comes true when they take it.</summary>
    [Theory]
    [InlineData(-10)]
    [InlineData(0)]
    [InlineData(25)]
    public void What_a_hamlet_would_bring_comes_true(int balance)
    {
        (Campaign campaign, Site mine) = AtBalance(Mine.Id, balance);
        campaign.State.Sites[0].Buildings.Add("base:smithy");
        foreach (int owner in (int[])[Player.Nobody, 1])
        {
            mine.Owner = owner;
            RawGoods foreseen = campaign.RawGoodsOf(mine, 0);
            Assert.Equal((0, new Goods(Armaments: Mine.Raw!.Yields.Armaments)), (foreseen.Income, foreseen.Yields));
            Assert.Equal(campaign.State.Sites[0], foreseen.Market);
            mine.Owner = 0;
            Assert.Equal(foreseen, campaign.RawGoodsOf(mine, 0));
            Assert.Equal(Mine.Income + foreseen.Sold, campaign.IncomeOf(mine));
        }
    }

    /// <summary>Nobody works anything up in a damaged town, but whoever buys raw goods still does.</summary>
    [Fact]
    public void Raw_goods_still_sell_while_their_town_is_damaged()
    {
        (Campaign campaign, Site vineyard, Site capital, _) = WithHamlet();
        int raw = campaign.IncomeOf(vineyard);
        capital.Buildings.Add(Brewery);
        Assert.Equal((Vineyard.Income, Vineyard.Raw!.Yields), (campaign.IncomeOf(vineyard), campaign.YieldsOf(vineyard)));
        capital.Rests = 2;
        Assert.Equal(default, campaign.YieldsOf(vineyard));
        Assert.InRange(campaign.IncomeOf(vineyard), raw, raw + Vineyard.Raw.Yields.Drink);
    }

    /// <summary>The difficulty changes what hamlets make for a computer in whole units, and they still add up.</summary>
    [Theory]
    [InlineData(3000)]
    [InlineData(5500)]
    [InlineData(20_000)]
    public void A_share_of_raw_goods_adds_up(int share)
    {
        (Campaign campaign, Site mine) = AtBalance(Mine.Id, 0);
        campaign.State.Players[0].Income = share;
        int before = campaign.IncomeOf(0);
        mine.Owner = 0;
        int sold = campaign.RawGoodsOf(mine, 0).Sold;
        Assert.InRange(sold, 1, FixedMath.ApplyBasisPoints(Mine.Raw!.Income + Mine.Raw.Yields.Armaments + Mine.Raw.Yields.Crystal, share) / 2);
        Assert.InRange(campaign.IncomeOf(0) - before - sold, FixedMath.ApplyBasisPoints(Mine.Income, share), FixedMath.ApplyBasisPoints(Mine.Income, share) + 1);
    }

    /// <summary>A little gold comes from everything, and more once somebody can work it up.</summary>
    [Fact]
    public void Raw_goods_become_goods_where_a_building_works_them_up()
    {
        (Campaign campaign, Site vineyard, Site capital, _) = WithHamlet();
        Goods before = campaign.YieldsOf(0);
        int raw = campaign.RawGoodsOf(vineyard, 0).Sold;
        int income = campaign.IncomeOf(0) - raw;
        Assert.InRange(raw, 1, Vineyard.Raw!.Yields.Drink / 2);
        Assert.Equal((Vineyard.Income + raw, default(Goods)), (campaign.IncomeOf(vineyard), campaign.YieldsOf(vineyard)));

        // What a building would change is known before anybody pays for it, even when nobody is there to work in it.
        BuildingDef brewery = Content.Buildings[Brewery];
        Assert.True(campaign.NetIncomeOf(capital, brewery) > campaign.NetIncomeOf(0));
        capital.Buildings.Add("base:smithy");
        Assert.Equal(before, campaign.YieldsOf(0));
        capital.Buildings.Add(Brewery);
        Assert.Equal((Vineyard.Income, Vineyard.Raw.Yields), (campaign.IncomeOf(vineyard), campaign.YieldsOf(vineyard)));
        Assert.Equal((income, before + Vineyard.Raw.Yields), (campaign.IncomeOf(0), campaign.YieldsOf(0)));

        // Whoever takes the hamlet takes all of it, but has to work it up at home.
        vineyard.Owner = 1;
        Assert.Equal((income - Vineyard.Income, before), (campaign.IncomeOf(0), campaign.YieldsOf(0)));
        Assert.Equal(default, campaign.YieldsOf(vineyard));
    }

    [Fact]
    public void Every_part_of_the_ore_needs_a_building_of_its_own()
    {
        (Campaign campaign, Site mine, Site capital, _) = WithHamlet(Mine.Id);
        int raw = campaign.IncomeOf(mine);
        Assert.Equal(default, campaign.YieldsOf(mine));
        capital.Buildings.Add("base:smithy");
        Assert.InRange(campaign.IncomeOf(mine), Mine.Income + 1, raw - 1);
        Assert.Equal(new Goods(Armaments: Mine.Raw!.Yields.Armaments), campaign.YieldsOf(mine));
        capital.Buildings.AddRange(["base:counting-house", "base:town-temple"]);
        Assert.Equal((Mine.Income + Mine.Raw.Income, Mine.Raw.Yields), (campaign.IncomeOf(mine), campaign.YieldsOf(mine)));
    }

    /// <summary>A town draws goods from three times as far as a village, so a village only gets what is made close to it.</summary>
    [Theory]
    [InlineData(1, "village")]
    [InlineData(4, "village")]
    [InlineData(6, "capital")]
    [InlineData(15, "capital")]
    public void Raw_goods_go_where_the_pull_is_the_strongest(int fromVillage, string market)
    {
        // The village lies 20 tiles east of the capital.
        (Campaign campaign, Site vineyard, _, Site village) = WithHamlet(at: new GridPoint(28 - fromVillage, 16));
        Assert.Equal(3, campaign.PlaceOf(campaign.State.Sites[0]).Pull);
        Assert.Equal(market, campaign.MarketOf(vineyard)?.Id);

        // Only settlements of its own side count.
        village.Owner = 1;
        Assert.Equal("capital", campaign.MarketOf(vineyard)?.Id);
        vineyard.Owner = Player.Nobody;
        Assert.Null(campaign.MarketOf(vineyard));
    }

    [Fact]
    public void Without_a_settlement_the_raw_goods_of_a_hamlet_are_sold()
    {
        (Campaign campaign, Site vineyard, Site capital, Site village) = WithHamlet();
        capital.Buildings.Add(Brewery);
        (capital.Owner, village.Owner) = (1, 1);
        Assert.Null(campaign.MarketOf(vineyard));
        Assert.Equal((Vineyard.Income + 7, default(Goods)), (campaign.IncomeOf(0), campaign.YieldsOf(0)));

        // Nobody goes on with nothing but a hamlet.
        campaign.State.Armies.RemoveAll(army => army.Owner == 0);
        Assert.False(campaign.CanGoOn(0));
    }

    /// <summary>All starts find the same ones on land that suits them, and nearly every world has all of them.</summary>
    [Fact]
    public void Random_worlds_have_hamlets_where_they_belong()
    {
        MapSettings settings = new(128, [Content.Factions["base:order"], Content.Factions["base:chaos"]]);
        int[] pairs = new int[60];
        Parallel.For(0, pairs.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, seed =>
        {
            MapFile map = MapGenerator.Generate(Content, settings, (ulong)seed);
            WorldMap world = map.BuildWorld(Content);
            MapSite[] hamlets = [.. map.Sites.Where(site => Content.Places[site.Place].Kind == PlaceKind.Hamlet)];
            Assert.All(hamlets.Chunk(2), pair => Assert.Equal(pair[0].Place, pair[1].Place));
            foreach (MapSite hamlet in hamlets)
            {
                PlaceDef place = Content.Places[hamlet.Place];
                GridPoint point = new(hamlet.X, hamlet.Y);
                Assert.Contains(world.TerrainAt(point).Id, place.Terrains!);
                Assert.True(place.Beside is null || world.Grid.TilesWithin(point, Torus.DiagonalStep).Any(tile => place.Beside.Contains(world.TerrainAt(tile).Id)));
            }

            pairs[seed] = hamlets.Length / 2;
        });
        Assert.All(pairs, count => Assert.InRange(count, 2, 5));
        Assert.True(pairs.Count(count => count >= 4) * 100 >= pairs.Length * 80, string.Join(' ', pairs));
    }

    /// <summary>A hamlet that likes no land in particular can lie anywhere, and does not take the turn of the others.</summary>
    [Fact]
    public void A_hamlet_can_lie_on_any_land()
    {
        PlaceDef camp = Vineyard with { Id = "test:camp", Terrains = null, Beside = null };
        GameContent content = Content with { Places = Content.Places.Values.Append(camp).ToFrozenDictionary(place => place.Id) };
        MapSettings settings = new(128, [Content.Factions["base:order"], Content.Factions["base:chaos"]]);
        int[] camps = [.. Enumerable.Range(0, 8).Select(seed => MapGenerator.Generate(content, settings, (ulong)seed).Sites.Count(site => site.Place == camp.Id))];
        Assert.Contains(camps, count => count > 0);
        Assert.All(camps, count => Assert.True(count % 2 == 0, string.Join(' ', camps)));
    }

    /// <summary>A pack can do without hamlets.</summary>
    [Fact]
    public void Nobody_needs_hamlets()
    {
        GameContent without = Content with { Places = Content.Places.Values.Where(place => place.Kind != PlaceKind.Hamlet).ToFrozenDictionary(place => place.Id) };
        MapFile map = MapGenerator.Generate(without, new MapSettings(128, [Content.Factions["base:order"], Content.Factions["base:chaos"]]), seed: 3);
        Assert.Empty(map.Check(without));
    }

    /// <summary>A hamlet that nobody holds yet, and a first player who has as much of every good left over, or missing. Nothing stands in the capital.</summary>
    private static (Campaign Campaign, Site Hamlet) AtBalance(string hamlet, int balance)
    {
        (Campaign campaign, Site site, Site capital, _) = WithHamlet(hamlet);
        site.Owner = Player.Nobody;
        capital.Buildings.Clear();
        PlaceDef usual = campaign.PlaceOf(capital);
        PlaceDef other = usual with { Yields = usual.Yields + new Goods(balance, balance, balance, balance) + campaign.NeedsOf(0) - campaign.YieldsOf(0) };
        GameContent content = Content with { Places = Content.Places.Values.Select(place => place == usual ? other : place).ToFrozenDictionary(place => place.Id) };
        return (new Campaign(content, campaign.Map, campaign.State), site);
    }

    /// <summary>The first player has a hamlet, a capital in the west and a village 20 tiles east of it. Nobody works anywhere.</summary>
    private static (Campaign Campaign, Site Hamlet, Site Capital, Site Village) WithHamlet(string hamlet = "base:vineyard", GridPoint? at = null)
    {
        GridPoint point = at ?? new GridPoint(14, 16);
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord")], distance: 28) with
        {
            Sites =
            [
                new MapSite("capital", "base:capital", "Capital", 8, 16, 0, []),
                new MapSite("village", "base:village", "Village", 28, 16, 0, []),
                new MapSite("hamlet", hamlet, "Hamlet", point.X, point.Y, 0, []),
            ],
        };
        Campaign campaign = map.StartCampaign(Content, seed: 1, humanStart: 0);
        foreach (Site site in campaign.State.Sites)
        {
            (site.Owner, site.Followers) = (0, 0);
        }

        return (campaign, campaign.State.Sites[2], campaign.State.Sites[0], campaign.State.Sites[1]);
    }
}
