using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Drink, armaments and crystal, and what they are worth. The rules are in docs/design/economy.md.</summary>
public class EconomyTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly TradeRules Rules = Content.Rules.Trade;

    [Theory]
    [InlineData(50, 30)]
    [InlineData(40, 28)]
    [InlineData(30, 24)]
    [InlineData(20, 18)]
    [InlineData(15, 14)]
    [InlineData(10, 10)]
    [InlineData(5, 5)]
    [InlineData(0, 0)]
    [InlineData(-5, -5)]
    [InlineData(-6, -7)]
    [InlineData(-10, -12)]
    [InlineData(-15, -21)]
    [InlineData(-20, -32)]
    [InlineData(-30, -60)]
    public void Goods_are_worth_what_the_design_says(int balance, int gold) => Assert.Equal(gold, Trade.GoldFor(Rules, balance));

    [Fact]
    public void More_of_a_good_is_never_worse()
    {
        int[] worth = [.. Enumerable.Range(-200, 401).Select(balance => Trade.GoldFor(Rules, balance))];
        Assert.Equal(worth.Order(), worth);
    }

    /// <summary>The example of the design: +18, -7 and +5. Together the goods are 19 units, which would be 17.</summary>
    [Fact]
    public void Goods_never_make_up_for_each_other() => Assert.Equal(16, Trade.GoldFor(Rules, new Goods(Drink: 20, Armaments: -6, Crystal: 5)));

    [Fact]
    public void Places_pay_and_squads_need_goods_every_turn()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain"), new SquadSpec("base:archer"), new SquadSpec("base:heavy-cavalry", 5)], [new SquadSpec("base:warlord")], distance: 28);
        Campaign campaign = CampaignTests.Start(map with { Sites = [new MapSite("temple", "base:temple", "Temple", 8, 4, 0, []), new MapSite("village", "base:village", "Village", 16, 16, 0, [])] });
        campaign.State.Sites.ForEach(site => site.Owner = 0);
        PlaceDef[] places = [Content.Places["base:temple"], Content.Places["base:village"]];

        // Their lord needs nothing, and the others in the army do without a share.
        Goods needs = (Content.Units["base:archer"].Needs + Content.Units["base:heavy-cavalry"].Needs).Each(amount => amount - FixedMath.ApplyBasisPoints(amount, Content.Rules.Lord.Relief));
        Goods balance = places[0].Yields + places[1].Yields - needs;
        int perTurn = places.Sum(place => place.Income) + Trade.GoldFor(Rules, balance);
        for (int turn = 1; turn <= 3; turn++)
        {
            CampaignTests.PlayRound(campaign);
            Assert.Equal(Content.Rules.StartingGold + (turn * perTurn), campaign.State.Players[0].Gold);
        }
    }

    /// <summary>The game shows what a recruit, a guard who joins an army or a building will change before anyone pays for it, and that is paid.</summary>
    [Fact]
    public void What_the_game_foresees_comes_true()
    {
        Campaign campaign = WithCapital(Content);
        Site capital = campaign.State.Sites[0];

        // The first recruits join their lord, who stays at the capital, and the others gather beside the town when there is
        // no more room. Without villages no new followers come, so the town has enough for all of them from the start.
        capital.Followers = Content.Units.Count;
        Army led = campaign.State.Armies[0];
        led.Position = capital.Position;
        led.Squads.AddRange(Enumerable.Range(0, 6).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-cavalry", level: 1)));
        while (campaign.OffersAt(capital) is [{ } building, ..])
        {
            Foresee(() => campaign.NetIncomeOf(capital, building), new ConstructBuilding(capital.Id, building.Id));
            if (campaign.RecruitableTroops(capital).LastOrDefault(unit => unit.Building == building.Id) is { } recruit)
            {
                Foresee(() => campaign.NetIncomeOf(capital, recruit), new RecruitSquad(capital.Id, recruit.Id));
            }

            Pay();
        }

        Assert.Equal(Content.Buildings.Count, capital.Buildings.Count);
        Assert.Contains(campaign.State.Armies, army => army.Owner == 0 && !campaign.IsAtHome(army));

        // Once the lord has gone, the next recruit forms an army that stays at the capital, and a guard joins it a turn later.
        led.Position = new GridPoint(24, 24);
        capital.Followers = Content.Units.Count;
        UnitDef infantry = campaign.TroopsReadyAt(capital)[0];
        Foresee(() => campaign.NetIncomeOf(capital, infantry), new RecruitSquad(capital.Id, infantry.Id));
        Assert.True(campaign.IsAtHome(campaign.ArmyAt(capital.Position)!));
        Pay();
        Squad guard = capital.Guards[0];
        Foresee(() => campaign.NetIncomeOf(capital, guard), new EnlistGuard(capital.Id, guard.Id));
        Assert.Contains(guard, campaign.ArmyAt(capital.Position)!.Squads);
        Pay();

        void Foresee(Func<int> foresight, CampaignCommand command)
        {
            int foreseen = foresight();
            Assert.True(campaign.Execute(command).IsDone);
            Assert.Equal(foreseen, campaign.NetIncomeOf(0));
        }

        // The next turn of the player begins with what the game shows now.
        void Pay()
        {
            int gold = campaign.State.Players[0].Gold + campaign.NetIncomeOf(0);
            CampaignTests.PlayRound(campaign);
            Assert.Equal(gold, campaign.State.Players[0].Gold);
        }
    }

    /// <summary>Many figures drink more, and heavy armour has to be repaired. Creatures of magic live on crystal.</summary>
    [Fact]
    public void What_a_squad_needs_follows_its_price()
    {
        foreach (UnitDef unit in Content.Units.Values)
        {
            int needs = unit.Needs.Drink + unit.Needs.Armaments + unit.Needs.Crystal;
            Assert.True(unit.Role == UnitRole.Champion ? unit.Needs == new Goods(Crystal: 5) : Math.Abs((needs * 20) - unit.Price) <= 20, unit.Id);
            bool isMagical = unit.Building is { } building && Content.Buildings.Values.Any(other => other.Mana > 0 && other.District == Content.Buildings[building].District);
            Assert.True(unit.Needs.Crystal > 0 || !isMagical, unit.Id);
        }
    }

    [Fact]
    public void Every_good_has_a_village_and_a_district_of_its_own()
    {
        foreach (Func<Goods, int> good in (Func<Goods, int>[])[goods => goods.Drink, goods => goods.Armaments, goods => goods.Crystal])
        {
            Assert.Single(Content.Places.Values, place => place.Kind == PlaceKind.Village && good(place.Yields) > 0);
            Assert.Single(Content.Buildings.Values.Where(building => good(building.Yields) > 0).Select(building => building.District).Distinct());
        }
    }

    /// <summary>A great brewery is for realms with many troops. Without them nobody would pay for the drink.</summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(11, true)]
    public void The_computer_makes_no_more_of_what_it_has_enough_of(int squads, bool builds)
    {
        const string Brewery = "base:great-brewery";
        Campaign campaign = WithCapital(Content with
        {
            Rules = Content.Rules with { Opponent = Content.Rules.Opponent with { BuildingOdds = FixedMath.Whole } },
        });
        campaign.State.Sites[0].Buildings.AddRange(["base:brewery", "base:cellars"]);
        campaign.State.Armies[0].Squads.AddRange(Enumerable.Range(0, squads).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-cavalry", level: 1)));
        Assert.Equal(builds, CampaignAi.PlayTurn(campaign, building => building.Id == Brewery).OfType<BuildingFinished>().Any());
    }

    /// <summary>The first player has 100,000 gold and a capital.</summary>
    private static Campaign WithCapital(GameContent content)
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord")], distance: 28);
        Campaign campaign = (map with { Sites = [new MapSite("capital", "base:capital", "Capital", 8, 16, 0, [])] }).StartCampaign(content, seed: 1, humanStart: null);
        campaign.State.Sites[0].Owner = 0;
        campaign.State.Players[0].Gold = 100_000;
        return campaign;
    }
}
