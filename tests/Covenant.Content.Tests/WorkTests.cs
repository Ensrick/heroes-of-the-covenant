using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content.Tests;

/// <summary>Who works in the districts of a town, and what comes of it. The rules are in docs/design/settlements.md, "Work".</summary>
public class WorkTests
{
    private const string Treasury = "base:treasury";
    private const string Provisions = "base:provisions";
    private const string Brewing = "base:brewing";
    private const string Smithing = "base:smithing";
    private const string Temple = "base:temple-district";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    /// <summary>A counting house alone, then with the vaults, then with the mint. Nobody finds work where there is no room left.</summary>
    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(1, 4, 8)]
    [InlineData(2, 4, 12)]
    [InlineData(3, 4, 16)]
    [InlineData(3, 25, 100)]
    [InlineData(3, 40, 100)]
    public void Every_follower_who_works_makes_more_with_every_building_of_the_district(int buildings, int followers, int gold)
    {
        (Campaign campaign, Site capital) = WithCapital([.. ((string[])["base:counting-house", "base:vaults", "base:mint"]).Take(buildings)], followers);
        Industry treasury = Assert.Single(campaign.WorkAt(capital));
        Assert.Equal((Treasury, 25, Math.Min(followers, 25)), (treasury.District, treasury.Places, treasury.Workers));
        Assert.Equal(campaign.PlaceOf(capital).Income + gold, campaign.IncomeOf(capital));
        Assert.Equal(campaign.IncomeOf(capital), campaign.IncomeOf(0));
        Assert.Equal(Math.Max(0, followers - 25), campaign.IdleAt(capital));
        Assert.Equal(campaign.PlaceOf(capital).Yields, campaign.YieldsOf(0));

        // It is paid when the next turn begins.
        (int before, int perTurn) = (campaign.State.Players[0].Gold, campaign.NetIncomeOf(0));
        CampaignTests.PlayRound(campaign);
        Assert.Equal(before + perTurn, campaign.State.Players[0].Gold);
    }

    /// <summary>First where food is short, then where anything else is, and only then where they bring the most gold.</summary>
    [Fact]
    public void Followers_end_a_shortage_of_food_first_then_others_and_then_earn_the_most()
    {
        (Campaign campaign, Site capital) = WithCapital(["base:counting-house", "base:market", "base:brewery", "base:smithy", "base:town-temple"], followers: 0);
        campaign.State.Armies[0].Squads.AddRange(Enumerable.Range(0, 7).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:light-infantry", level: 1)));
        (Goods made, Goods needs) = (campaign.YieldsOf(0), campaign.NeedsOf(0));
        Assert.True(needs.Food > made.Food && needs.Drink > made.Drink && needs.Crystal == made.Crystal);

        // Every follower eats a little too, so this looks at the balance before each of them comes.
        string? last = null;
        List<string> order = [];
        for (int followers = 1; followers <= 40; followers++)
        {
            Goods balance = campaign.YieldsOf(0) - campaign.NeedsOf(0);
            Dictionary<string, int> before = campaign.WorkAt(capital).ToDictionary(industry => industry.District, industry => industry.Workers);
            capital.Followers = followers;
            if (campaign.WorkAt(capital).Where(industry => industry.Workers > before[industry.District]).ToArray() is not [{ District: { } next }])
            {
                // Once in a while the food of one more follower moves somebody else.
                continue;
            }

            Assert.True(balance.Food >= 0 || next == Provisions, $"with {followers} followers food is short, but the next goes to {next}");
            Assert.True(balance.Food < 0 || balance.Drink >= 0 || next == Brewing || (balance.Armaments < 0 && next == Smithing), $"with {followers} followers drink is short, but the next goes to {next}");
            if (next != last)
            {
                order.Add(next);
            }

            last = next;
        }

        Assert.Equal(Provisions, order[0]);
        Assert.Contains(Treasury, order);
        Assert.True(order.IndexOf(Brewing) < order.IndexOf(Treasury));
    }

    /// <summary>
    /// The capital could end the shortage too, but whoever forges there leaves the vaults. In the town nobody has anything
    /// better to do.
    /// </summary>
    [Fact]
    public void A_shortage_is_ended_where_that_costs_the_least()
    {
        MapFile map = MapWithCapital();
        Campaign campaign = (map with { Sites = [map.Sites[0], new MapSite("town", "base:town", "Town", 14, 16, 0, [])] }).StartCampaign(Content, seed: 1, humanStart: 0);
        Site[] towns = [.. campaign.State.Sites];
        foreach (Site town in towns)
        {
            (town.Owner, town.Followers) = (0, 20);
            town.Buildings.Add("base:smithy");
        }

        towns[0].Buildings.AddRange(["base:counting-house", "base:vaults"]);
        campaign.State.Armies[0].Squads.AddRange(Enumerable.Range(0, 6).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-infantry", level: 1)));
        Assert.Equal((0, 20), (campaign.WorkAt(towns[0]).Single(industry => industry.District == Smithing).Workers, campaign.WorkAt(towns[0]).Single(industry => industry.District == Treasury).Workers));
        Assert.True(campaign.YieldsOf(0).Armaments >= campaign.NeedsOf(0).Armaments);

        // Nobody could do better by hand.
        int perTurn = campaign.NetIncomeOf(0);
        for (int smiths = 1; smiths <= 20; smiths++)
        {
            Assert.True(campaign.Execute(new AssignWorkers("capital", Smithing, smiths)).IsDone);
            Assert.True(campaign.NetIncomeOf(0) < perTurn, $"{smiths} smiths in the capital");
        }
    }

    /// <summary>
    /// What nobody buys any more is not worth the work. Those who are left over have nothing to do, and go on guard. The level of
    /// difficulty can leave a player less than a whole unit of what one follower makes, and that counts too.
    /// </summary>
    [Theory]
    [InlineData(10_000)]
    [InlineData(7000)]
    [InlineData(20_000)]
    public void Nobody_works_for_less_than_a_gold_piece(int share)
    {
        (Campaign campaign, Site capital) = WithCapital(["base:brewery"], followers: 40);
        campaign.State.Players[0].Income = share;
        Industry brewing = Assert.Single(campaign.WorkAt(capital));
        Assert.InRange(brewing.Workers, 1, brewing.Places - 1);
        int idle = campaign.IdleAt(capital);
        Assert.Equal(40 - brewing.Workers, idle);

        // The next one would bring less than that, and the last one who works brings as much.
        Assert.True(GainOfOneMore() < FixedMath.Whole);
        Assert.True(campaign.Execute(new AssignWorkers(capital.Id, Brewing, brewing.Workers - 1)).IsDone);
        Assert.True(GainOfOneMore() >= FixedMath.Whole);

        Assert.True(campaign.Execute(new AssignWorkers(capital.Id, Brewing, null)).IsDone);
        capital.Guards.Clear();
        campaign.Execute(new EndTurn());
        int room = campaign.RoomAt(capital);
        Assert.Equal((room, 40 - room), (campaign.GuardsComingTo(capital).Count, capital.Followers));
        Assert.Equal((brewing.Workers, idle - room), (campaign.WorkAt(capital)[0].Workers, campaign.IdleAt(capital)));

        long GainOfOneMore() => Trade.GainOf(campaign.TradeRulesOf(0), campaign.YieldsOf(0) - campaign.NeedsOf(0), raw: default, brewing.Yields, share);
    }

    /// <summary>Ten who make one unit each for a player who gets seven of ten bring what seven units are worth.</summary>
    [Theory]
    [InlineData(-20)]
    [InlineData(-3)]
    [InlineData(0)]
    [InlineData(17)]
    public void A_part_of_a_unit_is_worth_its_part(int drink)
    {
        TradeRules rules = Content.Rules.Trade;
        Goods balance = new(Drink: drink, Food: 5);
        long worth = Trade.WorthOf(rules, balance);
        Assert.Equal(Trade.WorthOf(rules, balance with { Drink = drink + 7 }) - worth, Trade.GainOf(rules, balance, raw: default, new Goods(Drink: 10), 7000));
        Assert.Equal(Trade.WorthOf(rules, balance with { Drink = drink + 1 }) - worth, 2 * Trade.GainOf(rules, balance, raw: default, new Goods(Drink: 1), 5000));
        Assert.Equal(0, Trade.GainOf(rules, balance, raw: default, default, 7000));

        // Raw goods are sold after all others, so whoever makes more of the same takes a part of their price away.
        Goods raw = new(Drink: 16);
        long all = Trade.WorthOf(rules, balance with { Drink = drink + 7 }) + Trade.RawWorthOf(rules, balance with { Drink = drink + 7 }, raw);
        Assert.Equal(all - worth - Trade.RawWorthOf(rules, balance, raw), Trade.GainOf(rules, balance, raw, new Goods(Drink: 10), 7000));
    }

    /// <summary>Work comes before the defence, so nobody leaves it at the end of the turn to stand guard.</summary>
    [Fact]
    public void Whoever_works_does_not_go_on_guard_by_themselves()
    {
        (Campaign campaign, Site capital) = WithCapital(["base:counting-house"], followers: 10);
        capital.Guards.Clear();
        CampaignTests.PlayRound(campaign);
        Assert.Empty(capital.Guards);
        Assert.Equal((10, 0), (capital.Followers, campaign.IdleAt(capital)));

        // The player can still send them. They leave their work at once.
        int income = campaign.IncomeOf(0);
        Assert.True(campaign.Execute(new SendFollowers(capital.Id, capital.Id, 3, "base:light-infantry")).IsDone);
        Assert.Equal((7, income - (3 * Content.Buildings["base:counting-house"].IncomePerWorker)), (campaign.WorkAt(capital)[0].Workers, campaign.IncomeOf(0)));
    }

    /// <summary>What the player has decided stays, also when followers come, go or are short. All others go by themselves around it.</summary>
    [Fact]
    public void The_player_can_decide_how_many_work_in_a_district()
    {
        (Campaign campaign, Site capital) = WithCapital(["base:counting-house", "base:brewery"], followers: 10);
        Assert.Equal((10, 0), Working());
        Assert.True(campaign.Execute(new AssignWorkers(capital.Id, Brewing, 4)).IsDone);
        Assert.Equal((6, 4), Working());
        Assert.True(campaign.Execute(new AssignWorkers(capital.Id, Treasury, 1)).IsDone);
        Assert.Equal((1, 4), Working());
        Assert.Equal(5, campaign.IdleAt(capital));

        // A recruit takes somebody with nothing to do.
        Assert.True(campaign.Execute(new RecruitSquad(capital.Id, "base:light-infantry")).IsDone);
        Assert.Equal((1, 4), Working());
        Assert.Equal(4, campaign.IdleAt(capital));

        // When there are too few, the older industry gets its workers first, and not the older order. The order still holds for when there are enough again.
        capital.Followers = 2;
        Assert.Equal((1, 1), Working());
        capital.Followers = 30;
        Assert.Equal((1, 4), Working());
        Assert.True(campaign.Execute(new AssignWorkers(capital.Id, Treasury, null)).IsDone);
        Assert.Equal((25, 4), Working());
        Assert.Equal([new WorkOrder(Brewing, 4)], capital.Work);

        (int, int) Working() => (campaign.WorkAt(capital).Single(industry => industry.District == Treasury).Workers, campaign.WorkAt(capital).Single(industry => industry.District == Brewing).Workers);
    }

    /// <summary>Whoever sends all followers on their own decides about work too, and begins with what everyone does at that moment.</summary>
    [Fact]
    public void Nobody_begins_to_work_while_the_player_sends_all_followers()
    {
        (Campaign campaign, Site capital) = WithCapital(["base:counting-house"], followers: 10);
        int perTurn = campaign.NetIncomeOf(0);
        Assert.True(campaign.Execute(new DirectFollowers(ByHand: true)).IsDone);
        Assert.Equal((perTurn, 0), (campaign.NetIncomeOf(0), campaign.IdleAt(capital)));
        Assert.Equal([new WorkOrder(Treasury, 10)], capital.Work);

        // Nobody moves to a new building, nor do new followers find work, until the player says so.
        capital.Followers = 15;
        capital.Buildings.Add("base:brewery");
        Assert.Equal([(Treasury, 10), (Brewing, 0)], campaign.WorkAt(capital).Select(industry => (industry.District, industry.Workers)));
        Assert.True(campaign.Execute(new AssignWorkers(capital.Id, Brewing, 3)).IsDone);
        Assert.True(campaign.Execute(new DirectFollowers(ByHand: true)).IsDone);
        Assert.Equal([(Treasury, 10), (Brewing, 3)], campaign.WorkAt(capital).Select(industry => (industry.District, industry.Workers)));
        Assert.True(campaign.Execute(new AssignWorkers(capital.Id, Brewing, null)).IsDone);
        Assert.Equal(5, campaign.IdleAt(capital));

        Assert.True(campaign.Execute(new DirectFollowers(ByHand: false)).IsDone);
        Assert.Empty(capital.Work);
        Assert.Equal(0, campaign.IdleAt(capital));
    }

    /// <summary>Those whom the player has sent to live in a town work like all others. The end of the turn only sends on others who have nothing to do.</summary>
    [Theory]
    [InlineData(10, 4, 10, 0)]
    [InlineData(10, 4, 8, 2)]
    [InlineData(10, 9, 8, 1)]
    [InlineData(10, 10, 8, 0)]
    public void Followers_who_were_sent_to_live_in_a_town_work_there(int followers, int settled, int workers, int guards)
    {
        (Campaign campaign, Site capital) = WithCapital(["base:counting-house"], followers);
        capital.Settled = settled;
        capital.Guards.Clear();
        Assert.Equal(followers, campaign.WorkAt(capital)[0].Workers);
        Assert.True(campaign.Execute(new AssignWorkers(capital.Id, Treasury, workers)).IsDone);
        campaign.Execute(new EndTurn());
        Assert.Equal((guards, followers - guards, settled), (campaign.GuardsComingTo(capital).Count, capital.Followers, capital.Settled));
        Assert.Equal(workers, campaign.WorkAt(capital)[0].Workers);
    }

    [Fact]
    public void An_order_that_nobody_can_follow_is_refused()
    {
        (Campaign campaign, Site capital) = WithCapital(["base:counting-house"], followers: 10);
        foreach ((string refusal, AssignWorkers order) in ((string, AssignWorkers)[])
        [
            ("refusal.not-your-place", new AssignWorkers("nowhere", Treasury, 1)),
            ("refusal.no-work", new AssignWorkers(capital.Id, Brewing, 1)),
            ("refusal.no-work", new AssignWorkers(capital.Id, "base:warriors-guild", 1)),
            ("refusal.no-workplace", new AssignWorkers(capital.Id, Treasury, -1)),
            ("refusal.no-workplace", new AssignWorkers(capital.Id, Treasury, 26)),
        ])
        {
            ulong before = campaign.State.Hash();
            Assert.Equal(refusal, campaign.Execute(order).Refusal);
            Assert.Equal(before, campaign.State.Hash());
        }

        capital.Owner = 1;
        Assert.Equal("refusal.not-your-place", campaign.Execute(new AssignWorkers(capital.Id, Treasury, 1)).Refusal);
    }

    /// <summary>The new owner has decided nothing yet, and nobody else learns who works in a town.</summary>
    [Fact]
    public void Orders_end_with_the_owner_and_nobody_else_knows_of_them()
    {
        (Campaign campaign, Site capital) = WithCapital(["base:counting-house"], followers: 10);
        Assert.True(campaign.Execute(new AssignWorkers(capital.Id, Treasury, 3)).IsDone);
        campaign.State.Armies[1].Position = new(8, 18);
        CampaignTests.PlayRound(campaign);
        PlayerView rival = campaign.ViewOf(1);
        Site seen = rival.State.Sites.Single(site => site.Id == capital.Id);
        Assert.Contains("base:counting-house", seen.Buildings);
        Assert.Equal((0, 0), (seen.Work.Count, rival.WorkAt(seen).Sum(industry => industry.Workers)));

        capital.Guards.Clear();
        capital.Home.Clear();
        campaign.State.Armies[0].Position = new(20, 20);
        campaign.Execute(new EndTurn());
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[1].Id, capital.Position)).IsDone);
        Assert.Equal((1, 0), (capital.Owner, capital.Work.Count));
        Assert.Equal(Math.Min(25, capital.Followers), campaign.WorkAt(capital)[0].Workers);
    }

    /// <summary>The level of difficulty counts for what followers make as for everything else.</summary>
    [Fact]
    public void The_difficulty_changes_what_work_brings()
    {
        (Campaign campaign, Site capital) = WithCapital(["base:counting-house", "base:brewery"], followers: 10);
        Assert.True(campaign.Execute(new AssignWorkers(capital.Id, Brewing, 5)).IsDone);
        (int income, Goods yields) = (campaign.IncomeOf(capital), campaign.YieldsOf(capital));
        campaign.State.Players[0].Income = 15_000;
        Assert.Equal(FixedMath.ApplyBasisPoints(income, 15_000), campaign.IncomeOf(0));
        Assert.Equal(yields.Each(amount => FixedMath.ApplyBasisPoints(amount, 15_000)), campaign.YieldsOf(0));
    }

    /// <summary>Even where a follower makes less than half a unit for the player, many of them end a shortage.</summary>
    [Fact]
    public void A_shortage_is_ended_however_little_is_left_of_the_work()
    {
        (Campaign campaign, Site capital) = WithCapital(["base:brewery"], followers: 20);
        campaign.State.Players[0].Income = 2000;
        campaign.State.Armies[0].Squads.AddRange(Enumerable.Range(0, 7).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-infantry", level: 1)));
        Assert.True(campaign.YieldsOf(0).Drink < campaign.NeedsOf(0).Drink);
        Assert.Equal(20, campaign.WorkAt(capital)[0].Workers);
    }

    /// <summary>
    /// Whoever has nothing to do at home goes to work elsewhere before anyone stands guard, and no more go than find work there.
    /// The capital has room for guards all the time.
    /// </summary>
    [Fact]
    public void Followers_with_nothing_to_do_go_to_work_at_the_closest_place_that_has_some()
    {
        (Campaign campaign, Site capital, Site near, Site far) = WithVillages(followers: 16);
        near.Buildings.Add("base:counting-house");
        far.Buildings.Add("base:counting-house");
        capital.Guards.Clear();
        NobodyComes(campaign);
        Assert.True(campaign.Execute(new EndTurn()).IsDone);
        Assert.Equal((10, 6), (campaign.ArrivingAt(near), campaign.ArrivingAt(far)));
        Assert.Equal((0, 0), (capital.Followers, campaign.GuardsComingTo(capital).Count));

        // They stay for as long as there is work, but nobody has sent them, so they go on by themselves afterwards.
        while (campaign.State.Journeys.Count > 0)
        {
            NobodyComes(campaign);
            Assert.True(campaign.Execute(new EndTurn()).IsDone);
        }

        Assert.Equal((10, 6, 0), (near.Followers, far.Followers, near.Settled + far.Settled));
        Assert.Equal((10, 6), (campaign.WorkAt(near)[0].Workers, campaign.WorkAt(far)[0].Workers));
        near.Buildings.Clear();
        NobodyComes(campaign);
        CampaignTests.PlayRound(campaign);
        Assert.Equal((Content.Rules.Followers.VillageKeeps, 4), (near.Followers, campaign.ArrivingAt(far)));
    }

    /// <summary>A shortage comes before anything that lies closer.</summary>
    [Fact]
    public void Followers_go_where_they_end_a_shortage_before_they_go_where_it_is_closest()
    {
        (Campaign campaign, Site capital, Site near, Site far) = WithVillages(followers: 3);
        near.Buildings.Add("base:counting-house");
        far.Buildings.Add("base:smithy");
        campaign.State.Armies[0].Squads.AddRange(Enumerable.Range(0, 7).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-infantry", level: 1)));
        Assert.True(campaign.YieldsOf(0).Armaments + 6 <= campaign.NeedsOf(0).Armaments);
        Assert.True(campaign.Execute(new EndTurn()).IsDone);
        Assert.Equal((0, 3), (campaign.ArrivingAt(near), campaign.ArrivingAt(far)));
    }

    /// <summary>Whoever has been sent somewhere stays, and nobody goes anywhere while the player sends all followers on their own.</summary>
    [Theory]
    [InlineData(4, false, 6)]
    [InlineData(10, false, 0)]
    [InlineData(0, true, 0)]
    public void Nobody_goes_to_work_elsewhere_against_the_will_of_the_player(int settled, bool byHand, int leaving)
    {
        (Campaign campaign, Site capital, Site near, _) = WithVillages(followers: 10);
        near.Buildings.Add("base:counting-house");
        capital.Settled = settled;
        Assert.True(campaign.Execute(new DirectFollowers(byHand)).IsDone);
        Assert.True(campaign.Execute(new EndTurn()).IsDone);
        Assert.Equal((leaving, 10 - leaving), (campaign.ArrivingAt(near), capital.Followers));
    }

    /// <summary>The computer builds in a village as soon as others would come to work there, who find nothing to do in the capital.</summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(10, true)]
    public void The_computer_builds_where_followers_would_come_to_work(int followers, bool builds)
    {
        (Campaign campaign, Site capital, _, _) = WithVillages(followers);
        capital.Buildings.Add("base:counting-house");
        capital.Followers += campaign.PlaceOf(capital).Workplaces;
        CampaignAi.PlayTurn(campaign, building => building.Id == "base:counting-house");
        Assert.Equal(builds, campaign.State.Sites.Exists(site => site != capital && site.UnderWay.Count > 0));
    }

    /// <summary>Work comes before the defence, so the computer sends somebody itself where nobody stands guard and nobody defends their home.</summary>
    [Fact]
    public void The_computer_wants_a_guard_at_each_of_its_places()
    {
        MapFile map = MapWithCapital();
        Campaign campaign = (map with { Sites = [map.Sites[0], new MapSite("village", "base:village", "Village", 14, 16, 0, [])] }).StartCampaign(Content, seed: 1, humanStart: 0);
        (Site capital, Site village) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        (capital.Owner, village.Owner, capital.Followers, village.Followers) = (0, 0, 10, 0);
        campaign.GiveGold(0, 0);
        capital.Buildings.Add("base:counting-house");
        capital.Guards.Add(Squad.Fresh(Content, campaign.State.TakeId(), "base:light-infantry", level: 1));
        capital.Home.Clear();
        CampaignAi.PlayTurn(campaign);
        Assert.Equal((0, 1), (campaign.GuardsComingTo(capital).Count, campaign.GuardsComingTo(village).Count));
        Assert.Equal((9, 9), (capital.Followers, campaign.WorkAt(capital)[0].Workers));

        // One is enough, also while they are on their way.
        capital.Guards.Clear();
        campaign.State.ActivePlayer = 0;
        CampaignAi.PlayTurn(campaign);
        Assert.Equal((1, 1), (campaign.GuardsComingTo(capital).Count, campaign.GuardsComingTo(village).Count));
        Assert.Equal(8, capital.Followers);
    }

    /// <summary>A building without anybody to work in it is worth nothing yet, so the computer does not buy it.</summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(10, true)]
    public void The_computer_builds_where_there_are_followers_to_work(int followers, bool builds)
    {
        (Campaign campaign, _) = WithCapital([], followers);
        Assert.Equal(builds, CampaignAi.PlayTurn(campaign, building => building.Pays).OfType<BuildingBegan>().Any());
    }

    [Fact]
    public void Who_works_where_is_saved()
    {
        MapFile map = MapWithCapital();
        (Campaign campaign, Site capital) = WithCapital(["base:counting-house", "base:town-temple"], followers: 12);
        Assert.True(campaign.Execute(new AssignWorkers(capital.Id, Temple, 7)).IsDone);
        string file = Path.Combine(Path.GetTempPath(), $"covenant-{Guid.NewGuid():N}.json");
        try
        {
            SaveFile.Write(file, map, campaign.State);
            Campaign loaded = SaveFile.Load(file, Content).Campaign;
            Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
            Assert.Equal([new WorkOrder(Temple, 7)], loaded.State.Sites[0].Work);
            Assert.Equal(campaign.NetIncomeOf(0), loaded.NetIncomeOf(0));

            foreach (WorkOrder wrong in (WorkOrder[])[new(Temple, 3), new(Treasury, -1)])
            {
                capital.Work.Add(wrong);
                SaveFile.Write(file, map, campaign.State);
                Assert.Contains("work in a town", Assert.Throws<ContentException>(() => SaveFile.Load(file, Content)).Message, StringComparison.Ordinal);
                capital.Work.Remove(wrong);
            }
        }
        finally
        {
            File.Delete(file);
        }
    }

    /// <summary>What the list of buildings tells the player: what comes of it right away, and how many more could still work there.</summary>
    [Theory]
    [InlineData(0, 0, 25)]
    [InlineData(4, 4, 21)]
    [InlineData(40, 25, 0)]
    public void A_building_tells_what_it_would_bring_now(int followers, int workers, int left)
    {
        (Campaign campaign, Site capital) = WithCapital([], followers);
        Assert.Equal(new BuildingGain(2 * workers, default, left), campaign.GainOf(capital, Content.Buildings["base:counting-house"]));

        // A good is worth what the player would pay for it, or get. More of it than anybody wants brings nobody there.
        BuildingGain market = campaign.GainOf(capital, Content.Buildings["base:market"]);
        Assert.Equal(campaign.NetIncomeOf(capital, Content.Buildings["base:market"]) - campaign.NetIncomeOf(0), market.Net);
        Assert.Equal((followers > 0, default), (market.Yields.Food > 0, market.Yields with { Food = 0 }));
        Assert.Equal(followers > 25 ? 0 : 25 - (market.Yields.Food / 4), market.FreePlaces);

        // Nobody works in barracks, and a tower uses crystal up.
        Assert.Equal(default, campaign.GainOf(capital, Content.Buildings["base:light-armoury"]));
        Assert.True(campaign.GainOf(capital, Content.Buildings["base:mages-tower"]) is { Net: < 0, FreePlaces: 0 });
    }

    /// <summary>A player who looks into a town for the first time sees what is worth the most there now.</summary>
    [Fact]
    public void The_best_district_is_the_one_whose_next_building_brings_the_most()
    {
        (Campaign campaign, Site capital) = WithCapital([], followers: 6);
        int GainIn(string district) => campaign.OffersAt(capital).Where(building => building.District == district).Max(building => campaign.GainOf(capital, building).Net);
        string best = campaign.BestDistrictAt(capital)!;
        Assert.True(GainIn(best) > 0);
        Assert.All(campaign.OffersAt(capital), building => Assert.True(campaign.GainOf(capital, building).Net <= GainIn(best), building.Id));

        // Without anybody to work no building brings anything now, so what the next follower could do decides.
        capital.Followers = 0;
        Assert.True(Content.Buildings.Values.First(building => building.District == campaign.BestDistrictAt(capital)).Pays);

        capital.Buildings.AddRange(Content.Buildings.Keys.Except(capital.Buildings));
        Assert.Null(campaign.BestDistrictAt(capital));
    }

    private static MapFile MapWithCapital() =>
        CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord")], distance: 28) with { Sites = [new MapSite("capital", "base:capital", "Capital", 8, 16, 0, [])] };

    /// <summary>Fame brings nobody new to the first player at the beginning of their next turn.</summary>
    private static void NobodyComes(Campaign campaign) => campaign.State.Players[0].FameLeftOver = -campaign.FameOf(0);

    /// <summary>The first player has a capital and two empty villages, one close to it and one further away.</summary>
    private static (Campaign Campaign, Site Capital, Site Near, Site Far) WithVillages(int followers)
    {
        MapFile map = MapWithCapital();
        MapSite[] villages = [new("near", "base:village", "Near", 14, 16, 0, []), new("far", "base:village", "Far", 8, 28, 0, [])];
        Campaign campaign = (map with { Sites = [map.Sites[0], .. villages] }).StartCampaign(Content, seed: 1, humanStart: 0);
        (Site capital, Site near, Site far) = (campaign.State.Sites[0], campaign.State.Sites[1], campaign.State.Sites[2]);
        (capital.Owner, near.Owner, far.Owner) = (0, 0, 0);
        campaign.GiveGold(0, 100_000);
        (capital.Followers, near.Followers, far.Followers) = (followers, 0, 0);
        return (campaign, capital, near, far);
    }

    /// <summary>The first player has a capital with these buildings on top of its own, and gold for everything. Its guards need nothing here.</summary>
    private static (Campaign Campaign, Site Capital) WithCapital(string[] buildings, int followers)
    {
        Campaign campaign = MapWithCapital().StartCampaign(Content, seed: 1, humanStart: 0);
        Site capital = campaign.State.Sites[0];
        (capital.Owner, capital.Followers) = (0, followers);
        campaign.GiveGold(0, 100_000);
        capital.Buildings.AddRange(buildings);
        return (campaign, capital);
    }
}
