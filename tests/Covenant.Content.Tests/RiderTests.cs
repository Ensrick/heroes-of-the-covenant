using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Those who ride out of a castle to protect its land, see "Castles" in docs/design/world.md.</summary>
public class RiderTests
{
    private const string Castle = "castle";
    private const string Village = "village";

    private static readonly GameContent Content = TestContent.WithoutSkills;

    private static readonly MapFile Land = CampaignTests.Map(
        Site("capital", "base:capital", 4, 4), Site("other", "base:capital", 28, 28), Site(Castle, "base:castle", 12, 4), Site(Village, "base:village", 12, 10), Site("mine", "base:mine", 16, 4));

    [Fact]
    public void Riders_come_with_the_castle_and_defend_it_on_top_of_its_people()
    {
        Campaign campaign = Start();
        Site castle = Find(campaign, Castle);
        Assert.Equal(6, castle.Riders.Count);
        Assert.Equal(18, castle.Defenders().Count);
        Assert.Empty(campaign.MissingRiders(castle));
        Assert.Null(campaign.RidersOutside(castle));
    }

    /// <summary>Nobody at the castle has to say anything, and the garrison stays.</summary>
    [Fact]
    public void They_ride_against_an_enemy_in_their_land_and_come_home()
    {
        Campaign campaign = Start();
        Site castle = Find(campaign, Castle);
        int[] garrison = [.. castle.Home.Select(squad => squad.Id)];
        Army raiders = Put(campaign, new GridPoint(18, 4), "base:goblin");
        List<CampaignEvent> events = Night(campaign);
        Assert.Contains(events, happened => happened is BattleResolved { Attacker: 0, Outcome: Core.Battles.BattleOutcome.AttackerWins });
        Assert.Null(campaign.FindArmy(raiders.Id));
        Assert.Equal(garrison, castle.Home.Select(squad => squad.Id));
        Until(campaign, () => castle.Riders.Count > 0);
        Assert.Null(campaign.RidersOutside(castle));
    }

    [Fact]
    public void They_leave_alone_who_is_too_strong_or_too_far_away()
    {
        Campaign strong = Start();
        Put(strong, new GridPoint(18, 4), Player.Nobody, level: 9, [.. Enumerable.Repeat("base:cave-troll", 12)]);
        Night(strong);
        Assert.Equal(6, Find(strong, Castle).Riders.Count);

        Campaign far = Start();
        Put(far, new GridPoint(12, 24), 1, level: 1, "base:goblin");
        Night(far);
        Assert.Equal(6, Find(far, Castle).Riders.Count);
    }

    /// <summary>A place that belonged to the owner of the castle does so again. They never take one that did not.</summary>
    [Fact]
    public void They_win_back_what_was_lost_in_their_land()
    {
        Campaign campaign = Start();
        Site village = Find(campaign, Village);
        Lose(campaign, village);
        Lose(campaign, Find(campaign, "mine"));
        Find(campaign, "mine").TakenFrom = null;
        Until(campaign, () => village.Owner == 0);
        Until(campaign, () => Find(campaign, Castle).Riders.Count > 0);
        Assert.Equal(1, Find(campaign, "mine").Owner);
    }

    [Fact]
    public void Nobody_commands_feeds_or_joins_them()
    {
        Campaign campaign = Start();
        Goods needs = campaign.NeedsOf(0);
        Army riders = SendOut(campaign);
        Assert.Equal(needs, campaign.NeedsOf(0));
        Assert.DoesNotContain(campaign.EatersOf(0), riders.Squads.Contains);
        Assert.Equal("refusal.riders", campaign.Execute(new MoveArmy(riders.Id, new GridPoint(12, 6))).Refusal);
        Army army = campaign.State.Armies.Single(army => army.Obeys(0));
        Assert.Null(campaign.PlanTravel(army, riders.Position));
        Assert.Equal("refusal.riders", campaign.Execute(new MoveArmy(army.Id, riders.Position)).Refusal);
        Assert.Equal("refusal.riders", campaign.Execute(new RideOut(Castle, new GridPoint(12, 6))).Refusal);
    }

    /// <summary>Riders alone keep nobody in the game, because nobody could do anything with them.</summary>
    [Fact]
    public void A_player_with_nobody_but_riders_is_out_of_the_game()
    {
        Campaign campaign = Start();
        SendOut(campaign);
        Assert.True(campaign.CanGoOn(0));
        campaign.State.Armies.RemoveAll(army => army.Obeys(0));
        Find(campaign, "capital").Owner = 1;
        Assert.False(campaign.CanGoOn(0));
    }

    [Fact]
    public void The_fallen_come_back_one_after_the_other()
    {
        Campaign campaign = Start();
        Site castle = Find(campaign, Castle);
        castle.Riders.RemoveRange(0, 2);
        Assert.Equal(2, campaign.MissingRiders(castle).Count);
        int turns = campaign.Content.Rules.Garrisons.HomeTurns;
        List<int> there = [];
        for (int turn = 0; turn < (2 * turns) + 1; turn++)
        {
            Night(campaign);
            there.Add(castle.Riders.Count);
        }

        Assert.Equal(6, there[^1]);
        Assert.Contains(5, there);
        Assert.Empty(campaign.MissingRiders(castle));
    }

    /// <summary>Those outside have nobody to ride for any more, and others come to the new owner after some turns.</summary>
    [Fact]
    public void Whoever_takes_the_castle_gets_riders_of_their_own_later()
    {
        Campaign campaign = Start();
        Site castle = Find(campaign, Castle);
        Army riders = SendOut(campaign);
        castle.Home.Clear();
        Army enemy = Put(campaign, new GridPoint(13, 4), 1, level: 1, "base:cave-troll");
        campaign.State.ActivePlayer = 1;
        Assert.True(campaign.Execute(new MoveArmy(enemy.Id, castle.Position)).IsDone);
        Assert.Equal((1, 0), (castle.Owner, castle.TakenFrom));
        Assert.Null(campaign.FindArmy(riders.Id));
        Assert.Empty(castle.Riders);
        for (int turn = 0; turn <= campaign.Content.Rules.Garrisons.HomeNewOwner + 1; turn++)
        {
            CampaignTests.PlayRound(campaign);
        }

        Assert.NotEmpty(castle.Riders);
    }

    [Fact]
    public void A_saved_game_knows_who_is_outside()
    {
        Campaign campaign = Start(humanStart: 0);
        Army riders = SendOut(campaign);
        string file = Path.Combine(Path.GetTempPath(), $"covenant-riders-{Guid.NewGuid()}.json");
        try
        {
            SaveFile.Write(file, Land, campaign.State);
            Campaign loaded = SaveFile.Load(file, Content).Campaign;
            Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
            Assert.Equal(riders.Id, loaded.RidersOutside(Find(loaded, Castle))!.Id);
            loaded.State.Sites.Single(site => site.Id == Castle).Owner = 1;
            SaveFile.Write(file, Land, loaded.State);
            Assert.Throws<ContentException>(() => SaveFile.Load(file, Content));
        }
        finally
        {
            File.Delete(file);
        }
    }

    /// <summary>The first player holds the castle, the village and the mine, and everybody of the castle is there.</summary>
    private static Campaign Start(int? humanStart = null)
    {
        Campaign campaign = Land.StartCampaign(Content, 1, humanStart);
        foreach (string id in (string[])[Village, "mine", Castle])
        {
            Site site = Find(campaign, id);
            site.Guards.Clear();
            site.Owner = 0;
        }

        Site castle = Find(campaign, Castle);
        castle.RidersBack = null;
        campaign.CallUpHomes();
        return campaign;
    }

    private static MapSite Site(string id, string place, int x, int y) => new(id, place, id, x, y, 0, []);

    private static Site Find(CampaignView campaign, string id) => campaign.State.Sites.Single(site => site.Id == id);

    private static Army Put(Campaign campaign, GridPoint tile, params string[] units) => Put(campaign, tile, Player.Nobody, level: 1, units);

    private static Army Put(Campaign campaign, GridPoint tile, int owner, int level, params string[] units)
    {
        Army army = new() { Id = campaign.State.TakeId(), Owner = owner, Position = tile, Squads = [.. units.Select(unit => Squad.Fresh(Content, campaign.State.TakeId(), unit, level))] };
        campaign.State.Armies.Add(army);
        return army;
    }

    /// <summary>The other player has taken a place, and nobody defends it.</summary>
    private static void Lose(Campaign campaign, Site site)
    {
        site.Home.Clear();
        site.Guards.Clear();
        (site.Owner, site.TakenFrom, site.HomeBack) = (1, 0, campaign.State.Turn + 50);
    }

    /// <summary>Somebody whom they can beat is so far away that they are still outside in the next turn.</summary>
    private static Army SendOut(Campaign campaign)
    {
        Site castle = Find(campaign, Castle);
        Army riders = new() { Id = campaign.State.TakeId(), Owner = 0, Position = new GridPoint(12, 7), Castle = Castle, Squads = [.. castle.Riders] };
        castle.Riders.Clear();
        campaign.State.Armies.Add(riders);
        return riders;
    }

    /// <summary>Both players end their turn, and then those move whom nobody commands.</summary>
    private static List<CampaignEvent> Night(Campaign campaign)
    {
        List<CampaignEvent> events = [];
        int turn = campaign.State.Turn;
        while (campaign.State.Turn == turn)
        {
            events.AddRange(campaign.State.ActivePlayer == Player.Nobody ? CampaignAi.Step(campaign) : campaign.Execute(new EndTurn()).Events);
        }

        return events;
    }

    private static void Until(Campaign campaign, Func<bool> isDone)
    {
        for (int turn = 0; turn < 6 && !isDone(); turn++)
        {
            Night(campaign);
        }

        Assert.True(isDone());
    }
}
