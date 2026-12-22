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

    /// <summary>What nobody buys any more is not worth the work. Those who are left over have nothing to do, and go on guard.</summary>
    [Fact]
    public void Nobody_works_for_less_than_a_gold_piece()
    {
        (Campaign campaign, Site capital) = WithCapital(["base:brewery"], followers: 40);
        Industry brewing = Assert.Single(campaign.WorkAt(capital));
        Assert.InRange(brewing.Workers, 1, brewing.Places - 1);
        int idle = campaign.IdleAt(capital);
        Assert.Equal(40 - brewing.Workers, idle);

        // Five less of them would lose at least five gold, and five more bring less than that.
        int perTurn = campaign.NetIncomeOf(0);
        Assert.True(campaign.Execute(new AssignWorkers(capital.Id, Brewing, brewing.Workers - 5)).IsDone);
        Assert.True(campaign.NetIncomeOf(0) <= perTurn - 5);
        Assert.True(campaign.Execute(new AssignWorkers(capital.Id, Brewing, brewing.Workers + 5)).IsDone);
        Assert.True(campaign.NetIncomeOf(0) < perTurn + 5);

        Assert.True(campaign.Execute(new AssignWorkers(capital.Id, Brewing, null)).IsDone);
        capital.Guards.Clear();
        campaign.Execute(new EndTurn());
        int room = campaign.RoomAt(capital);
        Assert.Equal((room, 40 - room), (campaign.GuardsComingTo(capital).Count, capital.Followers));
        Assert.Equal((brewing.Workers, idle - room), (campaign.WorkAt(capital)[0].Workers, campaign.IdleAt(capital)));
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

        // When there are too few, the order still holds for when there are enough again.
        capital.Followers = 2;
        Assert.Equal(2, campaign.WorkAt(capital).Sum(industry => industry.Workers));
        capital.Followers = 30;
        Assert.Equal((1, 4), Working());
        Assert.True(campaign.Execute(new AssignWorkers(capital.Id, Treasury, null)).IsDone);
        Assert.Equal((25, 4), Working());
        Assert.Equal([new WorkOrder(Brewing, 4)], capital.Work);

        (int, int) Working() => (campaign.WorkAt(capital).Single(industry => industry.District == Treasury).Workers, campaign.WorkAt(capital).Single(industry => industry.District == Brewing).Workers);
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

    /// <summary>A building without anybody to work in it is worth nothing yet, so the computer does not buy it.</summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(10, true)]
    public void The_computer_builds_where_there_are_followers_to_work(int followers, bool builds)
    {
        (Campaign campaign, _) = WithCapital([], followers);
        Assert.Equal(builds, CampaignAi.PlayTurn(campaign, building => building.Pays).OfType<BuildingFinished>().Any());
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

    private static MapFile MapWithCapital() =>
        CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord")], distance: 28) with { Sites = [new MapSite("capital", "base:capital", "Capital", 8, 16, 0, [])] };

    /// <summary>The first player has a capital with these buildings on top of its own, and gold for everything. Its guards need nothing here.</summary>
    private static (Campaign Campaign, Site Capital) WithCapital(string[] buildings, int followers)
    {
        Campaign campaign = MapWithCapital().StartCampaign(Content, seed: 1, humanStart: 0);
        Site capital = campaign.State.Sites[0];
        (capital.Owner, capital.Followers, campaign.State.Players[0].Gold) = (0, followers, 100_000);
        capital.Buildings.AddRange(buildings);
        return (campaign, capital);
    }
}
