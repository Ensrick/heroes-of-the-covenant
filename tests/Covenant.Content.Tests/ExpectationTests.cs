using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>What captains can say beforehand about the battles of a campaign, and what becomes of that.</summary>
public class ExpectationTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    /// <summary>A forecast is only worth something if it counts the living and the dead like the world does.</summary>
    [Theory]
    [InlineData(5, false)]
    [InlineData(3, false)]
    [InlineData(1, false)]
    [InlineData(3, true)]
    public void Captains_count_who_is_left_like_the_world_does(int attackers, bool isRetreat)
    {
        SquadSpec[] ours = [new("base:captain", 3), .. Enumerable.Repeat(new SquadSpec("base:light-cavalry", 2), attackers)];
        SquadSpec[] theirs = [new("base:warlord", 3), .. Enumerable.Repeat(new SquadSpec("base:goblin", 4), 4)];
        Campaign campaign = CampaignTests.Start(CampaignTests.Duel(ours, theirs, distance: 6));
        (Army attacker, Army defender) = (campaign.State.Armies[0], campaign.State.Armies[1]);
        int[] lords = [.. campaign.State.Players.Select(player => player.Lord!.Value)];
        Army[] sides = [attacker, defender];
        Assert.True(campaign.Execute(new MoveArmy(attacker.Id, defender.Position)).IsDone);
        Encounter encounter = campaign.EncounterAt(defender.Position, attacker.Squads, attacker.Owner);
        int[] before = [.. sides.Select(army => campaign.WorthLeftOf(army.Squads))];
        Battle battle = campaign.CreatePendingBattle();
        if (isRetreat)
        {
            foreach (BattleSquad squad in battle.Squads.Where(squad => squad.Side == Battle.Defender))
            {
                battle.Give(new BattleCommand(Battle.Defender, squad.Index, SquadOrder.Retreat));
            }
        }

        BattleAi.PlayOut(battle);
        Ending[] endings = [.. Enumerable.Range(0, 2).Select(side => encounter.EndingOf(battle, side, lords[side]))];
        CampaignEvent[] events = [.. campaign.FinishPendingBattle(battle).Events];
        Assert.Equal(0, endings.Sum(ending => ending.Result));
        for (int side = 0; side < 2; side++)
        {
            Squad[] left = [.. campaign.State.Armies.Where(army => army == sides[side]).SelectMany(army => army.Squads)];
            Assert.Equal(left.Length, endings[side].Left);

            // Those who gain a level are stronger afterwards. The captains do not count on that.
            long more = (campaign.WorthLeftOf(left) * 10000L / before[side]) - endings[side].Strength;
            Assert.InRange(more, -100, events.OfType<SquadLevelled>().Any() ? 10000 : 100);
            Assert.Equal(events.OfType<LordFell>().Any(fell => fell.Player == side), endings[side].HasLordFallen);
        }
    }

    /// <summary>An automatic battle used to cost the whole army and the lord, although the player could have ordered a retreat.</summary>
    [Theory]
    [InlineData(Battle.Attacker)]
    [InlineData(Battle.Defender)]
    public void Captains_save_an_army_from_a_battle_that_it_cannot_win(int weaker)
    {
        SquadSpec[] few = [new("base:captain", 3), .. Enumerable.Repeat(new SquadSpec("base:light-cavalry"), 3)];
        SquadSpec[] many = [new("base:warlord", 3), .. Enumerable.Repeat(new SquadSpec("base:goblin", 4), 8)];
        Campaign campaign = CampaignTests.Start(weaker == Battle.Attacker ? CampaignTests.Duel(few, many, distance: 6) : CampaignTests.Duel(many, few, distance: 6));
        (Army attacker, Army defender) = (campaign.State.Armies[0], campaign.State.Armies[1]);
        Army fled = weaker == Battle.Attacker ? attacker : defender;
        Assert.True(campaign.Execute(new MoveArmy(attacker.Id, defender.Position)).IsDone);
        BattleResolved battle = campaign.Execute(new FightAutomatically()).Events.OfType<BattleResolved>().Single();
        Assert.Equal(weaker == Battle.Attacker ? BattleOutcome.DefenderWins : BattleOutcome.AttackerWins, battle.Outcome);
        Assert.Contains(fled, campaign.State.Armies);
        Assert.NotNull(campaign.State.Players[fled.Owner].Lord);
    }

    /// <summary>Guards belong to their place, creatures to their lair, and nobody gets away twice.</summary>
    [Fact]
    public void Only_armies_with_somewhere_to_go_can_flee()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(new MapSite("camp", "base:bandit-camp", "Camp", 8, 4, 150, [new SquadSpec("base:bandit")])));
        Army army = campaign.State.Armies[0];
        Encounter raid = campaign.EncounterAt(campaign.State.Sites[0].Position, army.Squads, army.Owner);
        Assert.All(raid.Attackers, squad => Assert.True(squad.CanFlee));
        Assert.All(raid.Defenders, squad => Assert.False(squad.CanFlee));
        Assert.All(campaign.EncounterAt(army.Position, army.Squads, Player.Nobody).Attackers, squad => Assert.False(squad.CanFlee));
        Assert.All(campaign.EncounterAt(army.Position, army.Squads, Player.Nobody).Defenders, squad => Assert.True(squad.CanFlee));
        army.HasFled = true;
        Assert.All(campaign.EncounterAt(army.Position, army.Squads, Player.Nobody).Defenders, squad => Assert.False(squad.CanFlee));
    }

    /// <summary>Everybody knows the dice of the captains, and nobody those of the battle.</summary>
    [Fact]
    public void Captains_play_with_other_dice_than_the_battle()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Duel([new("base:captain", 3), new("base:light-infantry")], [new("base:warlord", 3), new("base:goblin")], distance: 6));
        (Army ours, Army theirs) = (campaign.State.Armies[0], campaign.State.Armies[1]);
        Assert.True(campaign.Execute(new MoveArmy(ours.Id, theirs.Position)).IsDone);
        PlayerView view = campaign.ViewOf(0);
        Encounter known = view.EncounterAt(theirs.Position, ours.Squads, ours.Owner);
        Assert.Equal(campaign.EncounterAt(theirs.Position, ours.Squads, ours.Owner).Hash(), known.Hash());
        ulong real = campaign.CreatePendingBattle().Hash();
        Assert.DoesNotContain(real, Enumerable.Range(0, Encounter.UsualForecast).Select(number => known.Begin(view.State.Seed, number).Hash()));
    }

    /// <summary>Two armies that the map shows straight above each other fight from corner to corner, and the others from side to side.</summary>
    [Fact]
    public void A_battle_looks_like_the_map_did_before_it()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Duel([new("base:captain", 3), new("base:light-infantry")], [new("base:warlord", 3), new("base:goblin")], distance: 6));
        (Army ours, Army theirs) = (campaign.State.Armies[0], campaign.State.Armies[1]);
        foreach (GridPoint way in Torus.Directions)
        {
            ours.Position = campaign.Map.Grid.Wrap(new GridPoint(theirs.Position.X - way.X, theirs.Position.Y - way.Y));
            FieldLayout expected = way.X == way.Y ? FieldLayout.Corners : FieldLayout.Sides;
            Assert.Equal(expected, campaign.EncounterAt(theirs.Position, ours.Squads, ours.Owner).Layout);
            Assert.Equal(expected, campaign.EncounterAt(theirs.Position, ours.Squads[1..], ours.Owner).Layout);
            Assert.Equal(expected, campaign.EncounterAt(ours.Position, theirs.Squads, theirs.Owner).Layout);
        }

        // From farther away it does not matter yet from where they will come.
        ours.Position = campaign.Map.Grid.Wrap(new GridPoint(theirs.Position.X - 2, theirs.Position.Y - 2));
        Assert.Equal(FieldLayout.Sides, campaign.EncounterAt(theirs.Position, ours.Squads, ours.Owner).Layout);
    }

    /// <summary>The guards may have changed since somebody was there. A sign that knew that would betray a secret.</summary>
    [Fact]
    public void Captains_only_know_what_the_player_knows()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map(new MapSite("camp", "base:bandit-camp", "Camp", 8, 4, 150, [new SquadSpec("base:bandit")])));
        Army army = campaign.State.Armies[0];
        GridPoint camp = campaign.State.Sites[0].Position;
        ulong known = Known();
        army.Position = new GridPoint(24, 24);
        campaign.Execute(new EndTurn());
        CampaignTests.PlayOthers(campaign);
        campaign.State.Sites[0].Guards.Add(Squad.Fresh(Content, campaign.State.TakeId(), "base:cave-troll", 5));
        Assert.Equal(known, Known());
        Assert.NotEqual(known, campaign.EncounterAt(camp, army.Squads, army.Owner).Hash());

        ulong Known() => campaign.ViewOf(0).EncounterAt(camp, army.Squads, army.Owner).Hash();
    }
}
