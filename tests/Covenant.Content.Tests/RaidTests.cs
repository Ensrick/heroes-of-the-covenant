using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Raids from the castles of marauders, see "Castles" in docs/design/world.md.</summary>
public class RaidTests
{
    private const string Castle = "castle";
    private const string Mine = "mine";

    private static readonly GameContent Content = Eager();
    private static readonly RaidRules Rules = Content.Rules.Raids!;

    private static readonly MapFile Land = CampaignTests.Map(
        Site("capital", "base:capital", 4, 4), Site("other", "base:capital", 28, 28), Site(Castle, "base:castle", 20, 10, "base:goblin", "base:goblin", "base:goblin"), Site(Mine, "base:mine", 14, 10));

    [Fact]
    public void Raiders_pillage_a_place_and_carry_the_gold_home()
    {
        Campaign campaign = Start();
        (Site castle, Site mine) = (Find(campaign, Castle), Find(campaign, Mine));
        int[] garrison = [.. castle.Guards.Select(squad => squad.Id)];
        (int gold, int loot) = (campaign.State.Players[0].Gold, castle.Loot);
        PlaceRaided raided = Until(campaign, events => events.OfType<PlaceRaided>().FirstOrDefault());
        Assert.Equal((Mine, 0, false, Rules.PillagedTurns), (raided.Site, raided.Victim, raided.IsRazed, raided.Turns));
        Assert.True(raided.Gold > 0);
        Assert.Equal(0, mine.Owner);
        Assert.Equal(default, (campaign.IncomeOf(mine), campaign.YieldsOf(mine)));
        Assert.True(campaign.State.Players[0].Gold < gold + (20 * campaign.NetIncomeOf(0)));
        Army raiders = campaign.RidersOutside(castle)!;
        Assert.Equal((raided.Gold, true), (raiders.Booty, raiders.IsGoingHome));
        Assert.Null(campaign.SiteAt(raiders.Position));

        Until(campaign, _ => campaign.RidersOutside(castle) is null ? "home" : null);
        Assert.True(castle.Loot >= loot + raided.Gold);
        Assert.Equal(garrison, castle.Guards.Take(garrison.Length).Select(squad => squad.Id));
    }

    /// <summary>What has been pillaged brings nothing for some turns, and then as much as before.</summary>
    [Fact]
    public void A_place_recovers_by_itself()
    {
        Campaign campaign = Start();
        Site mine = Find(campaign, Mine);
        int before = campaign.IncomeOf(mine);
        mine.Ruins = 2;
        Find(campaign, Castle).Guards.Clear();
        Assert.Equal(0, campaign.IncomeOf(mine));
        CampaignTests.PlayRound(campaign);
        Assert.Equal((1, 0), (mine.Ruins, campaign.IncomeOf(mine)));
        CampaignTests.PlayRound(campaign);
        Assert.Equal((0, before), (mine.Ruins, campaign.IncomeOf(mine)));
    }

    /// <summary>Where there is nothing left to take, chance decides whether they raze it.</summary>
    [Fact]
    public void Raiders_raze_only_what_has_been_pillaged_already()
    {
        HashSet<bool> razed = [];
        for (ulong seed = 1; seed <= 12; seed++)
        {
            Campaign campaign = Start(seed);
            Find(campaign, Mine).Ruins = Rules.PillagedTurns;
            PlaceRaided raided = Until(campaign, events => events.OfType<PlaceRaided>().FirstOrDefault());
            Assert.Equal(0, raided.Gold);
            razed.Add(raided.IsRazed);
        }

        Assert.Equal(2, razed.Count);
    }

    [Fact]
    public void Whoever_beats_the_raiders_gets_what_they_carry()
    {
        Campaign campaign = Start();
        Army raiders = new()
        {
            Id = campaign.State.TakeId(),
            Owner = Player.Nobody,
            Position = new GridPoint(6, 4),
            Castle = Castle,
            Booty = 70,
            IsGoingHome = true,
            HasFled = true,
            Squads = [Squad.Fresh(Content, campaign.State.TakeId(), "base:goblin", level: 1)],
        };
        campaign.State.Armies.Add(raiders);
        Army army = campaign.State.Armies.Single(army => army.Owner == 0);
        army.Squads.AddRange(Enumerable.Range(0, 4).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:cave-troll", level: 9)));
        int gold = campaign.State.Players[0].Gold;
        Assert.True(campaign.Execute(new MoveArmy(army.Id, raiders.Position)).IsDone);
        BattleResolved battle = campaign.Execute(new FightAutomatically()).Events.OfType<BattleResolved>().Single();
        Assert.Equal((70, gold + 70), (battle.Loot, campaign.State.Players[0].Gold));
        Assert.Null(campaign.FindArmy(raiders.Id));
    }

    /// <summary>The way home leads through the place. Whoever has what they came for goes on, and never stops there.</summary>
    [Theory]
    [InlineData(12)]
    [InlineData(13)]
    public void Raiders_pass_by_on_their_way_home(int from)
    {
        Campaign campaign = Start();
        Army raiders = new()
        {
            Id = campaign.State.TakeId(),
            Owner = Player.Nobody,
            Position = new GridPoint(from, 10),
            Castle = Castle,
            Booty = 70,
            IsGoingHome = true,
            Squads = [Squad.Fresh(Content, campaign.State.TakeId(), "base:goblin", level: 1)],
        };
        campaign.State.Armies.Add(raiders);
        (Site castle, Site mine) = (Find(campaign, Castle), Find(campaign, Mine));
        int loot = castle.Loot;
        for (int turn = 0; campaign.FindArmy(raiders.Id) is not null; turn++)
        {
            Assert.InRange(turn, 0, 3);
            Assert.DoesNotContain(Night(campaign), happened => happened is PlaceRaided);
            Assert.NotEqual(mine.Position, raiders.Position);
        }

        Assert.Equal((loot + 70, 0), (castle.Loot, mine.Ruins));
    }

    [Fact]
    public void Nobody_sets_out_from_a_castle_of_a_player_or_of_a_lord_at_peace()
    {
        Campaign campaign = Start();
        Site castle = Find(campaign, Castle);
        castle.Guards.Clear();
        for (int turn = 0; turn < 10; turn++)
        {
            Assert.DoesNotContain(Night(campaign), happened => happened is BandSetOut);
        }

        castle.Owner = 1;
        Assert.DoesNotContain(Night(campaign), happened => happened is BandSetOut);
    }

    [Fact]
    public void Raiders_without_a_castle_are_gone()
    {
        Campaign campaign = Start();
        Site castle = Find(campaign, Castle);
        Army raiders = Until(campaign, _ => campaign.RidersOutside(castle));
        castle.Guards.RemoveRange(1, castle.Guards.Count - 1);
        Army army = campaign.State.Armies.Single(army => army.Owner == 0);
        army.Position = campaign.Map.Grid.Offset(castle.Position, new GridPoint(1, 1));
        army.Squads.AddRange(Enumerable.Range(0, 8).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:cave-troll", level: 9)));
        castle.Siege = new Siege(0, campaign.State.Turn);

        // Everybody looks around after every command.
        Assert.True(campaign.Execute(new ArrangeArmy(army.Id, army.Squads[0].Id, Place: 0)).IsDone);
        Assert.True(campaign.Execute(new MoveArmy(army.Id, castle.Position)).IsDone);
        Assert.True(campaign.Execute(new FightAutomatically()).IsDone);
        Assert.Equal(0, castle.Owner);
        Assert.Null(campaign.FindArmy(raiders.Id));
    }

    /// <summary>In these rules somebody sets out from the first turn on, whenever nobody else is outside.</summary>
    private static GameContent Eager()
    {
        GameContent content = TestContent.WithoutSkills;
        return content with { Rules = content.Rules with { Raids = content.Rules.Raids! with { From = 1, Odds = 10_000 } } };
    }

    private static Campaign Start(ulong seed = 1)
    {
        Campaign campaign = Land.StartCampaign(Content, seed, humanStart: null);
        Site mine = Find(campaign, Mine);
        mine.Guards.Clear();
        mine.Owner = 0;
        return campaign;
    }

    private static MapSite Site(string id, string place, int x, int y, params string[] guards) => new(id, place, id, x, y, 0, [.. guards.Select(unit => new SquadSpec(unit))]);

    private static Site Find(CampaignView campaign, string id) => campaign.State.Sites.Single(site => site.Id == id);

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

    private static T Until<T>(Campaign campaign, Func<List<CampaignEvent>, T?> look) where T : class
    {
        for (int turn = 0; turn < 15; turn++)
        {
            if (look(Night(campaign)) is { } found)
            {
                return found;
            }
        }

        throw new InvalidOperationException("It has not happened in 15 turns.");
    }
}
