using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>What it takes to attack a castle that somebody defends, see "Castles" in docs/design/world.md.</summary>
public class SiegeTests
{
    private const string Castle = "castle";

    private static readonly GameContent Content = TestContent.WithoutSkills;
    private static readonly SiegeRules Rules = Content.Rules.Sieges!;

    private static readonly MapFile Land = CampaignTests.Map(
        Site("capital", "base:capital", 4, 4), Site("other", "base:capital", 28, 28), Site(Castle, "base:castle", 14, 4, "base:goblin"));

    [Fact]
    public void Nobody_can_attack_a_castle_without_siege_equipment()
    {
        Campaign campaign = Start(Land);
        Site castle = Find(campaign, Castle);
        Army army = Beside(campaign, castle, 0);
        army.Position = campaign.Map.Grid.Offset(castle.Position, new GridPoint(-3, 0));
        Look(campaign);
        TravelPlan plan = campaign.PlanTravel(army, castle.Position)!;
        Assert.Equal((3, 2, 2, false, true), (plan.Path.Steps.Count, plan.Steps, plan.ReachableSteps, plan.EndsInBattle, plan.EndsAtGate));
        Assert.Equal([2], campaign.StagesOf(plan, army.Squads));

        // It marches there and stops beside it.
        Assert.True(campaign.Execute(new MoveArmy(army.Id, castle.Position)).IsDone);
        Assert.Null(campaign.State.Pending);
        Assert.True(campaign.Map.Grid.AreAdjacent(army.Position, castle.Position));
        Assert.Equal("refusal.siege", campaign.Execute(new MoveArmy(army.Id, castle.Position)).Refusal);
    }

    [Fact]
    public void Equipment_costs_gold_and_is_ready_some_turns_later()
    {
        Campaign campaign = Start(Land);
        Site castle = Find(campaign, Castle);
        Army army = Beside(campaign, castle, 0);
        campaign.GiveGold(0, Rules.Price - 1);
        Assert.Equal("refusal.no-gold", campaign.Execute(new Besiege(army.Id, Castle)).Refusal);
        campaign.GiveGold(0, Rules.Price);
        CommandResult begun = campaign.Execute(new Besiege(army.Id, Castle));
        int ready = campaign.State.Turn + Rules.Turns;
        Assert.Equal(new SiegeBegan(Castle, 0, ready), begun.Events.OfType<SiegeBegan>().Single());
        Assert.Equal((0, castle), (campaign.State.Players[0].Gold, campaign.BesiegedBy(army)));
        Assert.Equal("refusal.siege", campaign.Execute(new Besiege(army.Id, Castle)).Refusal);
        while (campaign.State.Turn < ready)
        {
            Assert.Equal("refusal.siege", campaign.Execute(new MoveArmy(army.Id, castle.Position)).Refusal);
            CampaignTests.PlayRound(campaign);
        }

        Assert.True(campaign.PlanTravel(army, castle.Position)!.EndsInBattle);
        Assert.True(campaign.Execute(new MoveArmy(army.Id, castle.Position)).IsDone);
        Assert.NotNull(campaign.State.Pending);
        Assert.True(campaign.Execute(new FightAutomatically()).IsDone);
        Assert.Equal(0, castle.Owner);
        Assert.Null(castle.Siege);
    }

    /// <summary>It does not matter which army stays, as long as one of the player does.</summary>
    [Fact]
    public void Whoever_marches_off_loses_the_equipment()
    {
        Campaign campaign = Start(Land);
        Site castle = Find(campaign, Castle);
        Army army = Beside(campaign, castle, 0);
        campaign.GiveGold(0, Rules.Price);
        Assert.True(campaign.Execute(new Besiege(army.Id, Castle)).IsDone);
        int[] some = [army.Squads[^1].Id];
        CommandResult parted = campaign.Execute(new MoveArmy(army.Id, campaign.Map.Grid.Offset(army.Position, new GridPoint(3, 0)), some));
        Assert.True(parted.IsDone);
        Assert.NotNull(castle.Siege);
        Army rest = campaign.FindArmy(army.Id)!;
        CommandResult gone = campaign.Execute(new MoveArmy(rest.Id, campaign.Map.Grid.Offset(rest.Position, new GridPoint(0, 3))));
        Assert.Contains(new SiegeEnded(Castle, 0), gone.Events);
        Assert.Null(castle.Siege);
    }

    [Fact]
    public void Nobody_comes_back_or_sets_out_while_somebody_besieges_a_castle()
    {
        Campaign campaign = Start(Land, Eager);
        Site castle = Find(campaign, Castle);
        BelongTo(campaign, castle, 1);
        (castle.HomeBack, castle.RidersBack) = (campaign.State.Turn, campaign.State.Turn);
        castle.Home.RemoveRange(1, castle.Home.Count - 1);
        castle.Riders.Clear();
        Beside(campaign, castle, 0);
        castle.Siege = new Siege(0, 100);
        CampaignTests.PlayRound(campaign);
        Assert.Equal((1, 0), (castle.Home.Count, castle.Riders.Count));

        Campaign marauders = Start(Land, Eager);
        Site theirs = Find(marauders, Castle);
        Beside(marauders, theirs, 0);
        for (int turn = 0; turn < 5; turn++)
        {
            theirs.Siege = new Siege(0, 100);
            CampaignTests.PlayRound(marauders);
            Assert.Null(marauders.RidersOutside(theirs));
        }
    }

    [Fact]
    public void A_castle_that_nobody_defends_is_open_to_everybody()
    {
        Campaign campaign = Start(Land);
        Site castle = Find(campaign, Castle);
        BelongTo(campaign, castle, 1);
        Army army = Beside(campaign, castle, 0);
        Assert.True(campaign.IsShutTo(0, castle));
        Assert.True(campaign.IsShutTo(Player.Nobody, castle));
        castle.Home.Clear();
        castle.Riders.Clear();
        castle.HomeBack = 100;
        Look(campaign);
        Assert.False(campaign.IsShutTo(0, castle));
        Assert.True(campaign.Execute(new MoveArmy(army.Id, castle.Position)).IsDone);
        Assert.Equal(0, castle.Owner);
    }

    [Fact]
    public void Computers_besiege_castles_too()
    {
        Campaign campaign = Start(Land);
        Site castle = Find(campaign, Castle);
        Beside(campaign, castle, 0);
        campaign.GiveGold(0, 5000);
        List<CampaignEvent> events = [];
        for (int turn = 0; turn < 12 && castle.Owner != 0; turn++)
        {
            events.AddRange(CampaignAi.PlayTurn(campaign));
            while (campaign.State.ActivePlayer != 0)
            {
                campaign.Execute(campaign.State.Pending is null ? new EndTurn() : new FightAutomatically());
            }
        }

        Assert.Contains(events, happened => happened is SiegeBegan { Site: Castle, Player: 0 });
        Assert.Equal(0, castle.Owner);
    }

    [Fact]
    public void A_saved_siege_goes_on()
    {
        Campaign campaign = Land.StartCampaign(Content, 1, humanStart: 0);
        Site castle = Find(campaign, Castle);
        Beside(campaign, castle, 0);
        castle.Siege = new Siege(0, 7);
        string file = Path.Combine(Directory.CreateTempSubdirectory("covenant-siege-").FullName, "siege.json");
        SaveFile.Write(file, Land, campaign.State);
        Campaign loaded = SaveFile.Load(file, Content).Campaign;
        Assert.Equal(castle.Siege, Find(loaded, Castle).Siege);
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        castle.Siege = new Siege(5, 7);
        SaveFile.Write(file, Land, campaign.State);
        Assert.Contains("besieges a castle", Assert.Throws<ContentException>(() => SaveFile.Load(file, Content)).Message, StringComparison.Ordinal);
    }

    /// <summary>In these rules somebody sets out from the first turn on, whenever nobody else is outside.</summary>
    private static GameContent Eager => Content with { Rules = Content.Rules with { Raids = Content.Rules.Raids! with { From = 1, Odds = 10_000 } } };

    private static Campaign Start(MapFile map, GameContent? content = null) => map.StartCampaign(content ?? Content, 1, humanStart: null);

    /// <summary>A strong army of a player stands beside the castle, and everybody knows.</summary>
    private static Army Beside(Campaign campaign, Site castle, int player)
    {
        Army army = campaign.State.Armies.Single(army => army.Owner == player);
        army.Position = campaign.Map.Grid.Offset(castle.Position, new GridPoint(1, 0));
        army.Squads.AddRange(Enumerable.Range(0, 6).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:cave-troll", level: 9)));
        Look(campaign);
        return army;
    }

    /// <summary>Everybody looks around after every command.</summary>
    private static void Look(Campaign campaign)
    {
        Army army = campaign.State.Armies.First(army => army.Obeys(campaign.State.ActivePlayer));
        Assert.True(campaign.Execute(new ArrangeArmy(army.Id, army.Squads[0].Id, Place: 0)).IsDone);
    }

    private static void BelongTo(Campaign campaign, Site castle, int player)
    {
        castle.Guards.Clear();
        castle.Owner = player;
        castle.Home.AddRange(campaign.PlaceOf(castle).Home!.Select(unit => Squad.Fresh(Content, campaign.State.TakeId(), unit, level: 1)));
        castle.Riders.AddRange(campaign.PlaceOf(castle).Riders!.Select(unit => Squad.Fresh(Content, campaign.State.TakeId(), unit, level: 1)));
        (castle.HomeBack, castle.HomeFor, castle.RidersBack) = (0, player, 0);
    }

    private static MapSite Site(string id, string place, int x, int y, params string[] guards) => new(id, place, id, x, y, 0, [.. guards.Select(unit => new SquadSpec(unit))]);

    private static Site Find(Campaign campaign, string id) => campaign.State.Sites.Single(site => site.Id == id);
}
