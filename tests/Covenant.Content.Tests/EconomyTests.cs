using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Food, drink, armaments and crystal, and what they are worth. The rules are in docs/design/economy.md.</summary>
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

    /// <summary>Two units of food trade like one of another good, always rounded against the player.</summary>
    [Theory]
    [InlineData(200, 30)]
    [InlineData(100, 30)]
    [InlineData(50, 21)]
    [InlineData(40, 18)]
    [InlineData(20, 10)]
    [InlineData(5, 2)]
    [InlineData(1, 0)]
    [InlineData(-1, -1)]
    [InlineData(-5, -3)]
    [InlineData(-10, -5)]
    [InlineData(-20, -12)]
    [InlineData(-40, -32)]
    public void Food_is_the_cheapest_good(int balance, int gold)
    {
        Assert.Equal(gold, Trade.GoldForFood(Rules, balance));
        Assert.Equal(gold, Trade.GoldFor(Rules, new Goods(Food: balance)));
    }

    /// <summary>Half of what the goods made of them would bring on top of what is left over. What is missing changes nothing.</summary>
    [Theory]
    [InlineData(0, 16, 74_000)]
    [InlineData(10, 16, 58_000)]
    [InlineData(-30, 16, 74_000)]
    [InlineData(45, 16, 5000)]
    [InlineData(50, 16, 0)]
    [InlineData(-3, 0, 0)]
    public void Raw_goods_sell_for_half_and_end_no_shortage(int balance, int raw, long worth)
    {
        Assert.Equal(worth, Trade.RawWorthOf(Rules, new Goods(Drink: balance), new Goods(Drink: raw)));

        // Twice as much food is worth as much as any other good.
        Assert.Equal(worth, Trade.RawWorthOf(Rules, new Goods(Food: 2 * balance), new Goods(Food: 2 * raw)));
    }

    /// <summary>Everyone who lives somewhere or travels eats, and those who fight eat by what their squad needs.</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(10, 1)]
    [InlineData(11, 2)]
    public void Ten_followers_eat_one_food(int followers, int food)
    {
        Campaign campaign = WithCapital(Content);
        campaign.State.Sites.ForEach(site => site.Followers = 0);
        int before = campaign.NeedsOf(0).Food;
        campaign.State.Sites[0].Followers = followers / 2;
        campaign.State.Journeys.Add(new Journey { Owner = 0, Followers = followers - (followers / 2), From = "far", To = campaign.State.Sites[0].Id, Arrives = 99 });
        campaign.State.Journeys.Add(new Journey { Owner = 1, Followers = 500, From = "far", To = campaign.State.Sites[0].Id, Arrives = 99 });
        Assert.Equal(before + food, campaign.NeedsOf(0).Food);
    }

    /// <summary>As long as there is gold, it buys the food, and that comes before everything else.</summary>
    [Fact]
    public void Nobody_goes_hungry_while_there_is_gold()
    {
        Campaign campaign = Starving(gold: 10_000);
        int followers = campaign.State.Sites[0].Followers;
        Assert.Equal(0, campaign.HungerOf(0).Missing);
        Assert.Empty(CampaignTests.PlayRound(campaign).OfType<HungerStruck>());
        Assert.Equal(followers, campaign.State.Sites[0].Followers);

        // Without gold, nearly all that is missing stays missing. The little that the capital pays buys some of it.
        campaign.GiveGold(0, 0);
        Hunger hunger = campaign.HungerOf(0);
        Goods balance = campaign.YieldsOf(0) - campaign.NeedsOf(0);
        Assert.InRange(hunger.Missing, 1, -balance.Food);
        Assert.Equal(campaign.NeedsOf(0).Food, hunger.Needed);
        int spent = -Trade.GoldForFood(Rules, balance.Food + hunger.Missing);
        int spentWithOneMore = -Trade.GoldForFood(Rules, balance.Food + hunger.Missing - 1);
        int there = campaign.IncomeOf(0) + Trade.GoldFor(Rules, (balance with { Food = 0 }).Each(amount => Math.Max(0, amount)));
        Assert.True(spent <= there && spentWithOneMore > there);
    }

    /// <summary>
    /// Armaments cost far more than there is, so the turn is not paid and nobody heals. But what gold there is buys food first,
    /// so nobody goes hungry either.
    /// </summary>
    [Fact]
    public void Gold_buys_food_before_anything_else()
    {
        Campaign campaign = Starving(gold: 40);
        campaign.State.Sites[0].Followers = 0;
        campaign.State.Armies[0].Squads.AddRange(Enumerable.Range(0, 6).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-cavalry", level: 1)));
        Goods balance = campaign.YieldsOf(0) - campaign.NeedsOf(0);
        Assert.True(balance.Food < 0 && campaign.State.Players[0].Gold + campaign.NetIncomeOf(0) < 0);
        Assert.Equal(0, campaign.HungerOf(0).Missing);
        IReadOnlyList<CampaignEvent> events = CampaignTests.PlayRound(campaign);
        Assert.Contains(new TurnBegan(2, 0, IsPaid: false), events);
        Assert.Empty(events.OfType<HungerStruck>());
    }

    /// <summary>Followers leave and starve by chance, soldiers lose health but live, and the player hears of it. Champions need no food.</summary>
    [Fact]
    public void Without_food_and_gold_people_leave_starve_and_grow_weak()
    {
        Campaign campaign = Starving(gold: 0);
        Site capital = campaign.State.Sites[0];
        Squad guard = Squad.Fresh(Content, campaign.State.TakeId(), "base:light-infantry", level: 1);
        capital.Guards.Add(guard);
        campaign.State.Journeys.Add(new Journey { Owner = 0, Followers = 1000, From = capital.Id, To = capital.Id, Arrives = 99 });
        Squad lord = campaign.State.Armies[0].Squads[0];
        Squad hungry = campaign.State.Armies[0].Squads[1];
        hungry.FigureHealth[0] = 1;
        (int followers, int health, int lordly) = (capital.Followers, hungry.FigureHealth[1], lord.FigureHealth[0]);
        Hunger hunger = campaign.HungerOf(0);
        IReadOnlyList<CampaignEvent> events = CampaignTests.PlayRound(campaign);
        HungerStruck struck = Assert.Single(events.OfType<HungerStruck>());
        Assert.Equal((0, hunger), (struck.Player, struck.Hunger));
        Assert.Contains(new TurnBegan(2, 0, IsPaid: false), events);

        // Among 2,000 followers, at home and on their way, chance is never far from the average. This allows for four standard deviations.
        FoodRules rules = Content.Rules.Food;
        (int left, int starved) = (ShareOf(2 * followers, rules.Leave), ShareOf(2 * followers, rules.Starve));
        Assert.InRange(struck.Left, left - 60, left + 60);
        Assert.InRange(struck.Starved, starved - 40, starved + 40);
        Assert.Equal((2 * followers) - struck.Left - struck.Starved, capital.Followers + campaign.State.Journeys.Single(journey => journey.Arrives == 99).Followers);
        Assert.InRange(capital.Followers, followers * 3 / 4, followers - 1);
        Assert.InRange(campaign.State.Journeys.Single(journey => journey.Arrives == 99).Followers, followers * 3 / 4, followers - 1);
        Assert.Equal(2, struck.Weakened);
        Assert.Equal(1, hungry.FigureHealth[0]);
        int lost = ShareOf(Content.Units[hungry.Unit].Health, rules.Weaken);
        Assert.Equal(health - lost, hungry.FigureHealth[1]);
        Assert.Equal(health - lost, guard.FigureHealth[1]);
        Assert.Equal(lordly, lord.FigureHealth[0]);
        Assert.Equal(0, campaign.State.Players[0].Gold);

        // Whoever lacks only half of the food suffers half as much.
        int ShareOf(int amount, int basisPoints) => FixedMath.ApplyBasisPoints(amount, FixedMath.MulDiv(basisPoints, hunger.Missing, hunger.Needed));
    }

    /// <summary>A smithy pays for itself faster than a market here, but there would be no gold left for food.</summary>
    [Fact]
    public void The_computer_never_goes_hungry_for_a_building()
    {
        Campaign campaign = WithCapital(Content);
        campaign.GiveGold(0, 75);
        string[] riders = [.. Enumerable.Repeat("base:light-cavalry", 4), .. Enumerable.Repeat("base:heavy-cavalry", 3)];
        campaign.State.Armies[0].Squads.AddRange(riders.Select(unit => Squad.Fresh(Content, campaign.State.TakeId(), unit, level: 1)));
        campaign.State.Armies[0].Position = new GridPoint(20, 16);
        Site capital = campaign.State.Sites[0];
        (BuildingDef smithy, BuildingDef market) = (Content.Buildings["base:smithy"], Content.Buildings["base:market"]);
        Assert.Equal(0, campaign.HungerOf(0).Missing);
        Assert.True(campaign.NetIncomeOf(capital, smithy) > campaign.NetIncomeOf(capital, market));
        Assert.True(campaign.HungerAfterPaying(0, smithy.Price).Missing > 0);
        CampaignAi.PlayTurn(campaign);
        Assert.DoesNotContain(smithy, campaign.UnderWayAt(capital));
        Assert.Equal(0, campaign.HungerOf(0).Missing);
    }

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
        int gold = Content.Rules.StartingGold;
        for (int turn = 1; turn <= 3; turn++)
        {
            // Followers eat too, and new ones come to the village.
            int eaten = (campaign.FollowersOf(0) + 9) / 10;
            gold += places.Sum(place => place.Income) + Trade.GoldFor(Rules, balance - new Goods(Food: eaten));
            CampaignTests.PlayRound(campaign);
            Assert.Equal(gold, campaign.State.Players[0].Gold);
        }
    }

    /// <summary>The game shows what a recruit, a guard who joins an army or a building will change before anyone pays for it, and that is paid.</summary>
    [Fact]
    public void What_the_game_foresees_comes_true()
    {
        Campaign campaign = WithCapital(Content);
        Site capital = campaign.State.Sites[0];

        // The recruits join their lord, who stays at the capital. Without villages no new followers come, so the town has enough
        // for all of them from the start.
        capital.Followers = Content.Units.Count;
        Army led = campaign.State.Armies[0];
        led.Position = capital.Position;
        led.Squads.AddRange(Enumerable.Range(0, 6).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-cavalry", level: 1)));
        while (campaign.OffersAt(capital) is [{ } building, ..])
        {
            int foreseen = campaign.NetIncomeOf(capital, building);
            CampaignTests.Raise(campaign, capital, building.Id);
            Assert.Equal(foreseen, campaign.NetIncomeOf(0));
            if (campaign.RecruitableTroops(capital).LastOrDefault(unit => unit.Building == building.Id) is { } recruit)
            {
                Foresee(() => campaign.NetIncomeOf(capital, recruit), new RecruitSquad(capital.Id, recruit.Id));
            }

            Pay();
        }

        Assert.Equal(Content.Buildings.Count, capital.Buildings.Count);
        Assert.Equal(led, Assert.Single(campaign.State.Armies, army => army.Owner == 0));
        Assert.True(led.Squads.Count > 12);

        // Once the lord has gone, the next recruit forms an army that stays at the capital, and a guard joins it a turn later.
        led.Position = new GridPoint(24, 24);
        capital.Followers = Content.Units.Count;
        UnitDef infantry = campaign.TroopsReadyAt(capital)[0];
        Foresee(() => campaign.NetIncomeOf(capital, infantry), new RecruitSquad(capital.Id, infantry.Id));
        Assert.Equal(Supply.AtPlace, campaign.SupplyOf(campaign.ArmyAt(capital.Position)!));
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

    /// <summary>
    /// Many figures drink more, and heavy armour has to be repaired. Creatures of magic live on crystal. Whoever drinks also eats,
    /// at least as much.
    /// </summary>
    [Fact]
    public void What_a_squad_needs_follows_its_price()
    {
        foreach (UnitDef unit in Content.Units.Values)
        {
            int needs = unit.Needs.Drink + unit.Needs.Armaments + unit.Needs.Crystal;
            Assert.True(unit.Role == UnitRole.Champion ? unit.Needs == new Goods(Crystal: 5) : Math.Abs((needs * 20) - unit.Price) <= 20, unit.Id);
            bool isMagical = unit.Building is { } building && Content.Buildings.Values.Any(other => other.Mana > 0 && other.District == Content.Buildings[building].District);
            Assert.True(unit.Needs.Crystal > 0 || !isMagical, unit.Id);
            Assert.True(unit.Needs.Drink > 0 ? unit.Needs.Food >= unit.Needs.Drink : unit.Needs.Food == 0, unit.Id);
        }
    }

    [Fact]
    public void Every_good_has_a_village_and_a_district_of_its_own()
    {
        foreach (Func<Goods, int> good in (Func<Goods, int>[])[goods => goods.Drink, goods => goods.Armaments, goods => goods.Crystal])
        {
            Assert.Single(Content.Places.Values, place => place.Kind == PlaceKind.Village && good(place.Yields) > 0);
            Assert.Single(Content.Buildings.Values.Where(building => good(building.YieldsPerWorker) > 0).Select(building => building.District).Distinct());
        }

        // Food comes from every village and town, and one district makes more of it.
        Assert.All(Content.Places.Values.Where(place => place.Kind is PlaceKind.Village or PlaceKind.Town), place => Assert.True(place.Yields.Food > 0, place.Id));
        Assert.Single(Content.Buildings.Values.Where(building => building.YieldsPerWorker.Food > 0).Select(building => building.District).Distinct());
    }

    /// <summary>Cellars for the brewery are for realms with many troops. Without them nobody would pay for what fifteen brewers make more there.</summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(11, true)]
    public void The_computer_makes_no_more_of_what_it_has_enough_of(int squads, bool builds)
    {
        const string Cellars = "base:cellars";
        Campaign campaign = WithCapital(Content with
        {
            Rules = Content.Rules with { Opponent = Content.Rules.Opponent with { BuildingOdds = FixedMath.Whole } },
        });
        campaign.State.Sites[0].Buildings.Add("base:brewery");
        campaign.State.Sites[0].Followers = 15;
        campaign.State.Armies[0].Squads.AddRange(Enumerable.Range(0, squads).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-cavalry", level: 1)));
        Assert.Equal(builds, CampaignAi.PlayTurn(campaign, building => building.Id == Cellars).OfType<BuildingBegan>().Any());
    }

    /// <summary>A capital with far more followers than it can feed, and a lord with one squad of soldiers.</summary>
    private static Campaign Starving(int gold)
    {
        Campaign campaign = WithCapital(Content);
        campaign.GiveGold(0, gold);
        campaign.State.Players[0].DirectsFollowers = true;
        campaign.State.Sites[0].Followers = 1000;
        campaign.State.Armies[0].Squads.Add(Squad.Fresh(Content, campaign.State.TakeId(), "base:light-infantry", level: 1));
        return campaign;
    }

    /// <summary>
    /// The card of somebody who can join says what the squad costs every turn on the march. That is the same whether the armies
    /// of the player are at home or not, and it comes true once the squad marches in an army of its own.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Whoever_joins_costs_on_the_march_what_the_game_says_before(bool isGuard)
    {
        Campaign campaign = WithCapital(Content);
        (Site capital, Army led) = (campaign.State.Sites[0], campaign.State.Armies[0]);
        led.Squads.AddRange(Enumerable.Range(0, 3).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-cavalry", level: 1)));
        Squad guard = Squad.Fresh(Content, campaign.State.TakeId(), "base:light-infantry", level: 1);
        capital.Guards.Add(guard);
        capital.Buildings.Add("base:barracks");
        capital.Followers = 5;
        UnitDef infantry = campaign.TroopsReadyAt(capital)[0];
        led.Position = capital.Position;
        int foreseen = Foresee();
        led.Position = new GridPoint(24, 24);
        Assert.Equal(foreseen, Foresee());

        CampaignCommand joining = isGuard ? new EnlistGuard(capital.Id, guard.Id) : new RecruitSquad(capital.Id, infantry.Id);
        Assert.True(campaign.Execute(joining).IsDone);
        Assert.True(campaign.NetIncomeOf(0) > foreseen, "An army at a place of its own needs less.");
        campaign.ArmyAt(capital.Position)!.Position = new GridPoint(24, 26);
        Assert.Equal(foreseen, campaign.NetIncomeOf(0));

        int Foresee() => isGuard ? campaign.NetIncomeOnTheMarch(capital, guard) : campaign.NetIncomeOnTheMarch(capital, infantry);
    }

    /// <summary>The first player has 100,000 gold and a capital.</summary>
    private static Campaign WithCapital(GameContent content)
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord")], distance: 28);
        Campaign campaign = (map with { Sites = [new MapSite("capital", "base:capital", "Capital", 8, 16, 0, [])] }).StartCampaign(content, seed: 1, humanStart: null);
        campaign.State.Sites[0].Owner = 0;
        campaign.GiveGold(0, 100_000);
        return campaign;
    }
}
