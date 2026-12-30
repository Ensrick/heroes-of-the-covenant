using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>What lords give for beating the creatures in their land, and how castles become larger. See "Castles" in docs/design/world.md.</summary>
public class RewardTests
{
    private const string Castle = "castle";
    private const string Lair = "lair";

    private static readonly GameContent Content = TestContent.WithoutSkills;
    private static readonly RewardRules Rules = Content.Rules.Rewards!;

    /// <summary>A lord at peace, with a lair and a village in their land.</summary>
    private static readonly MapFile Land = CampaignTests.Map(
        Site("capital", "base:capital", 4, 4), Site(Castle, "base:castle", 10, 4), Site(Lair, "base:bandit-camp", 14, 4, "base:goblin"), Site("village", "base:village", 10, 9));

    [Fact]
    public void A_lord_gives_gold_to_an_army_that_comes_back_from_a_lair()
    {
        Campaign campaign = Start(With(setOdds: 0));
        CommandResult cleared = Clear(campaign);
        Assert.Equal([(Castle, Lair)], campaign.RewardsFor(0).Select(reward => (reward.Castle.Id, reward.Lair.Id)));
        Assert.DoesNotContain(cleared.Events, happened => happened is LordRewarded);
        Assert.Empty(campaign.RewardsFor(1));

        int before = campaign.State.Players[0].Gold;
        LordRewarded reward = Visit(campaign).Events.OfType<LordRewarded>().Single();
        Assert.Equal((0, Castle, Lair), (reward.Player, reward.Castle, reward.Lair));
        Assert.InRange(reward.Gold, Rules.Least, Rules.Most);
        Assert.Equal(before + reward.Gold, campaign.State.Players[0].Gold);

        // They only thank somebody once for it.
        Assert.Empty(campaign.RewardsFor(0));
        Assert.DoesNotContain(campaign.Execute(new MoveArmy(ArmyOf(campaign).Id, new GridPoint(10, 6))).Events, happened => happened is LordRewarded);
    }

    /// <summary>An army that waits beside the castle is thanked as soon as another one has won, also when the player has led that battle.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void It_does_not_matter_who_leads_the_battle(bool isLed)
    {
        Campaign campaign = Start(With(setOdds: 0));
        campaign.State.Armies.Add(new Army
        {
            Id = campaign.State.TakeId(),
            Owner = 0,
            Position = new GridPoint(10, 5),
            Squads = [Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-infantry", level: 1)],
        });
        Assert.Single(Clear(campaign, isLed).Events.OfType<LordRewarded>());
        Assert.Empty(campaign.RewardsFor(0));
    }

    [Fact]
    public void Or_weapons_and_armour_for_a_squad()
    {
        Campaign campaign = Start(With(setOdds: 10_000));
        Clear(campaign);
        int before = campaign.State.Players[0].Gold;
        CommandResult visit = Visit(campaign);
        Assert.Equal(new LordRewarded(0, Castle, Lair, 0), visit.Events.OfType<LordRewarded>().Single());
        SetFound found = visit.Events.OfType<SetFound>().Single();
        Assert.Equal((0, Castle), (found.Player, found.Site));
        Assert.Contains(campaign.NewSetsOf(0), set => set.Squad == found.Squad);
        Assert.Equal(before, campaign.State.Players[0].Gold);
    }

    /// <summary>Creatures come back to lairs, and a lord who serves the player is as glad as before when they are beaten again.</summary>
    [Fact]
    public void They_do_so_again_when_somebody_else_has_moved_in()
    {
        Campaign campaign = Start(With(setOdds: 0));
        Clear(campaign);
        Visit(campaign);
        Site lair = Find(campaign, Lair);
        Find(campaign, Castle).Owner = 0;
        lair.Guards.Add(Squad.Fresh(Content, campaign.State.TakeId(), "base:goblin", level: 1));
        (lair.EmptyUntil, lair.Owner) = (null, Player.Nobody);
        Clear(campaign);
        Assert.Single(campaign.RewardsFor(0));
        Assert.Single(Visit(campaign).Events.OfType<LordRewarded>());
    }

    [Fact]
    public void Marauders_and_the_lords_of_others_owe_nobody_anything()
    {
        Campaign campaign = Start(With(setOdds: 0));
        Site castle = Find(campaign, Castle);
        castle.Owner = 1;
        Clear(campaign);
        Assert.Empty(campaign.State.Players[0].Debts);

        Campaign held = Start(With(setOdds: 0));
        Find(held, Castle).Guards.Add(Squad.Fresh(Content, held.State.TakeId(), "base:goblin", level: 1));
        Clear(held);
        Assert.Empty(held.State.Players[0].Debts);
    }

    [Fact]
    public void Computers_fetch_what_a_lord_owes_them()
    {
        Campaign campaign = Start(With(setOdds: 0));
        Clear(campaign);
        List<CampaignEvent> events = [];
        for (int turn = 0; turn < 4 && !events.Exists(happened => happened is LordRewarded { Player: 0 }); turn++)
        {
            events.AddRange(CampaignAi.PlayTurn(campaign));
            while (campaign.State.ActivePlayer != 0)
            {
                campaign.Execute(campaign.State.Pending is null ? new EndTurn() : new FightAutomatically());
            }
        }

        Assert.Contains(events, happened => happened is LordRewarded { Player: 0, Castle: Castle });
    }

    [Fact]
    public void What_a_lord_owes_is_still_known_in_a_saved_game()
    {
        GameContent content = With(setOdds: 0);
        Campaign campaign = Land.StartCampaign(content, 1, humanStart: 0);
        Clear(campaign);
        string file = Path.Combine(Directory.CreateTempSubdirectory("covenant-reward-").FullName, "reward.json");
        SaveFile.Write(file, Land, campaign.State);
        Campaign loaded = SaveFile.Load(file, content).Campaign;
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        Assert.Equal(Visit(campaign).Events.OfType<LordRewarded>().Single(), Visit(loaded).Events.OfType<LordRewarded>().Single());
        campaign.State.Players[0].Debts.Add(new Debt("nowhere", 1));
        SaveFile.Write(file, Land, campaign.State);
        Assert.Contains("is not there", Assert.Throws<ContentException>(() => SaveFile.Load(file, content)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_castle_becomes_larger_for_gold_and_more_people_come_to_defend_it()
    {
        Campaign campaign = Start(Content);
        Site castle = Find(campaign, Castle);
        GrowthDef growth = campaign.GrowthOf(castle)!;
        Assert.Equal("refusal.not-your-place", campaign.Execute(new GrowSettlement(Castle)).Refusal);
        castle.Owner = 0;
        campaign.GiveGold(0, growth.Price - 1);
        Assert.Equal("refusal.no-gold", campaign.Execute(new GrowSettlement(Castle)).Refusal);
        campaign.GiveGold(0, growth.Price);
        Assert.True(campaign.Execute(new GrowSettlement(Castle)).IsDone);
        Assert.Equal((0, "refusal.cannot-grow"), (campaign.State.Players[0].Gold, campaign.Execute(new GrowSettlement(Castle)).Refusal));
        Assert.Equal(growth.Price, campaign.RefundFor(castle.UnderWay.Single()));

        (FactionDef? people, int before) = (castle.People, castle.Home.Count);
        for (int turn = 0; turn < growth.Turns; turn++)
        {
            Assert.Equal("base:castle", castle.Place);
            CampaignTests.PlayRound(campaign);
        }

        PlaceDef larger = Content.Places[growth.Into];
        Assert.Equal((larger.Id, people), (castle.Place, castle.People));
        Assert.True(larger.Home!.Count > before);
        while (campaign.State.Turn < 60)
        {
            CampaignTests.PlayRound(campaign);
        }

        Assert.Equal((larger.Home.Count, larger.Riders!.Count), (castle.Home.Count, castle.Riders.Count + (campaign.RidersOutside(castle)?.Squads.Count ?? 0)));
    }

    [Fact]
    public void Computers_improve_their_castles_when_they_have_gold_to_spare()
    {
        Campaign campaign = Start(Content);
        Site castle = Find(campaign, Castle);
        castle.Owner = 0;
        Army army = ArmyOf(campaign);
        army.Squads.AddRange(Enumerable.Range(0, Content.Rules.Opponent.SquadsFirst).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-infantry", level: 1)));
        campaign.GiveGold(0, 100_000);
        CampaignAi.PlayTurn(campaign);
        Assert.Contains(castle.UnderWay, work => work.Building is null);
    }

    private static GameContent With(int setOdds) => Content with { Rules = Content.Rules with { Rewards = Rules with { SetOdds = setOdds } } };

    private static Campaign Start(GameContent content) => Land.StartCampaign(content, 1, humanStart: null);

    /// <summary>A strong army beats whoever lives in the lair.</summary>
    private static CommandResult Clear(Campaign campaign, bool isLed = false)
    {
        Army army = ArmyOf(campaign);
        army.Squads.AddRange(Enumerable.Range(0, 5).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-infantry", level: 9)));
        army.Position = new GridPoint(15, 4);
        army.Squads.ForEach(squad => squad.Movement = campaign.FullMovement(army.Squads));
        Assert.True(campaign.Execute(new MoveArmy(army.Id, new GridPoint(14, 4))).IsDone);
        CommandResult fought = isLed ? Lead(campaign) : campaign.Execute(new FightAutomatically());
        Assert.True(fought.IsDone);
        Assert.Empty(Find(campaign, Lair).Guards);
        return fought;
    }

    private static CommandResult Lead(Campaign campaign)
    {
        Battle battle = campaign.CreatePendingBattle();
        BattleAi.PlayOut(battle);
        return campaign.FinishPendingBattle(battle);
    }

    private static CommandResult Visit(Campaign campaign)
    {
        Army army = ArmyOf(campaign);
        army.Squads.ForEach(squad => squad.Movement = campaign.FullMovement(army.Squads));
        CommandResult visit = campaign.Execute(new MoveArmy(army.Id, new GridPoint(10, 4)));
        Assert.True(visit.IsDone);
        return visit;
    }

    private static Army ArmyOf(Campaign campaign) => campaign.State.Armies.First(army => army.Obeys(0));

    private static MapSite Site(string id, string place, int x, int y, params string[] guards) => new(id, place, id, x, y, 0, [.. guards.Select(unit => new SquadSpec(unit))]);

    private static Site Find(Campaign campaign, string id) => campaign.State.Sites.Single(site => site.Id == id);
}
