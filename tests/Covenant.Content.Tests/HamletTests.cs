using System.Collections.Frozen;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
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

    /// <summary>A little gold comes from everything, and more only once somebody can work it up.</summary>
    [Fact]
    public void Raw_goods_become_goods_where_a_building_works_them_up()
    {
        (Campaign campaign, Site vineyard, Site capital, _) = WithHamlet();
        Goods before = campaign.YieldsOf(0);
        int income = campaign.IncomeOf(0);
        Assert.Equal((Vineyard.Income, default(Goods)), (campaign.IncomeOf(vineyard), campaign.YieldsOf(vineyard)));

        // What a building would change is known before anybody pays for it, even when nobody is there to work in it.
        BuildingDef brewery = Content.Buildings[Brewery];
        Assert.True(campaign.NetIncomeOf(capital, brewery) > campaign.NetIncomeOf(0));
        capital.Buildings.Add("base:smithy");
        Assert.Equal(before, campaign.YieldsOf(0));
        capital.Buildings.Add(Brewery);
        Assert.Equal(Vineyard.Raw!.Yields, campaign.YieldsOf(vineyard));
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
        Assert.Equal((Mine.Income, default(Goods)), (campaign.IncomeOf(mine), campaign.YieldsOf(mine)));
        capital.Buildings.Add("base:smithy");
        Assert.Equal((Mine.Income, new Goods(Armaments: Mine.Raw!.Yields.Armaments)), (campaign.IncomeOf(mine), campaign.YieldsOf(mine)));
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
    public void Without_a_settlement_a_hamlet_only_brings_a_little_gold()
    {
        (Campaign campaign, Site vineyard, Site capital, Site village) = WithHamlet();
        capital.Buildings.Add(Brewery);
        (capital.Owner, village.Owner) = (1, 1);
        Assert.Null(campaign.MarketOf(vineyard));
        Assert.Equal((Vineyard.Income, default(Goods)), (campaign.IncomeOf(0), campaign.YieldsOf(0)));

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
