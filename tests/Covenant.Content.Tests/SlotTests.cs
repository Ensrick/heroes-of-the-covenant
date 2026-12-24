using System.Collections.Frozen;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Places where only so many squads fight at once, as the campaign knows them.</summary>
public class SlotTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    /// <summary>The smallest lairs have the fewest slots of all, and capitals the most.</summary>
    [Fact]
    public void Larger_places_have_more_slots()
    {
        PlaceDef[] places = [.. Content.Places.Values];
        PlaceDef[] lairs = [.. places.Where(place => place.Kind == PlaceKind.Lair)];
        Assert.All(lairs.Where(lair => lair.Tier == 1), lair => Assert.Equal(PlaceDef.FewestSlots, lair.Slots));
        Assert.All(lairs, lair => Assert.All(lairs.Where(other => other.Tier > lair.Tier), other => Assert.True(other.Slots > lair.Slots, $"{other.Id} and {lair.Id}")));
        Assert.Equal(PlaceKind.Town, places.MaxBy(place => place.Slots)!.Kind);
    }

    [Fact]
    public void A_battle_for_a_place_has_its_slots_and_one_in_the_open_has_none()
    {
        (Campaign campaign, MapFile map) = BesideDen(squads: 7, guards: 5);
        Army army = campaign.State.Armies[0];
        GridPoint den = campaign.State.Sites[0].Position;
        Assert.Equal((4, null), (campaign.SlotsAt(den), campaign.SlotsAt(army.Position)));
        Assert.Null(campaign.EncounterAt(campaign.State.Armies[1].Position, army.Squads, attacker: 0).Slots);

        Assert.True(campaign.Execute(new MoveArmy(army.Id, den)).IsDone);
        Battle battle = campaign.CreatePendingBattle();
        Assert.Equal((4, 8, 3, 1), (battle.Slots, battle.Squads.Count, battle.Waiting(Battle.Attacker).Count, battle.Waiting(Battle.Defender).Count));
        Assert.Equal(
            army.Squads.Select(squad => squad.Id),
            battle.Squads.Where(squad => squad.Side == Battle.Attacker).Select(squad => squad.SquadId).Concat(battle.Waiting(Battle.Attacker).Select(squad => squad.SquadId)));

        // Nothing about it is saved, because it follows from the place.
        string file = Path.GetTempFileName();
        SaveFile.Write(file, map, campaign.State);
        Assert.Equal(battle.Hash(), SaveFile.Load(file, Content).Campaign.CreatePendingBattle().Hash());
        File.Delete(file);
    }

    /// <summary>Only whoever was on the field has part in what the others lost, and not whoever waited outside until it was over.</summary>
    [Fact]
    public void Whoever_never_came_in_learns_nothing()
    {
        (Campaign campaign, _) = BesideDen(squads: 7, guards: 1);
        Army army = campaign.State.Armies[0];
        Assert.True(campaign.Execute(new MoveArmy(army.Id, campaign.State.Sites[0].Position)).IsDone);
        Battle battle = campaign.CreatePendingBattle();
        BattleAi.PlayOut(battle);
        int[] waiting = [.. battle.Waiting(Battle.Attacker).Select(squad => squad.SquadId)];
        Assert.NotEmpty(waiting);
        Dictionary<int, int> before = army.Squads.ToDictionary(squad => squad.Id, squad => squad.Experience);
        BattleResolved resolved = Assert.Single(campaign.FinishPendingBattle(battle).Events.OfType<BattleResolved>());
        Assert.Equal(BattleOutcome.AttackerWins, resolved.Outcome);
        Assert.All(army.Squads, squad => Assert.Equal(waiting.Contains(squad.Id), squad.Experience == before[squad.Id]));
        Assert.DoesNotContain(resolved.Learned.Keys, waiting.Contains);
    }

    /// <summary>They have not lost a blow, so nothing is different for them.</summary>
    [Fact]
    public void Whoever_never_came_in_stays_with_an_army_that_gives_up()
    {
        (Campaign campaign, _) = BesideDen(squads: 7, guards: 3);
        Army army = campaign.State.Armies[0];
        (int Id, int Health)[] waiting = [.. army.Squads.Skip(4).Select(squad => (squad.Id, squad.FigureHealth.Sum()))];
        Assert.True(campaign.Execute(new MoveArmy(army.Id, campaign.State.Sites[0].Position)).IsDone);
        BattleResolved result = Assert.Single(CampaignTests.FightWithRetreat(campaign, Battle.Attacker).Events.OfType<BattleResolved>());
        Assert.Equal(BattleOutcome.DefenderWins, result.Outcome);
        Assert.Equal(waiting, army.Squads.TakeLast(3).Select(squad => (squad.Id, squad.FigureHealth.Sum())));
        Assert.Equal(new GridPoint(4, 4), army.Position);
    }

    /// <summary>An army comes before the guards of a place where it stands. If it gives up it takes all of its own with it, and the guards are lost.</summary>
    [Fact]
    public void An_army_that_gives_up_a_place_leaves_only_the_guards_behind()
    {
        (Campaign campaign, _) = BesideDen(squads: 4, guards: 2);
        (Army army, Army enemy) = (campaign.State.Armies[0], campaign.State.Armies[1]);
        Site den = campaign.State.Sites[0];
        (den.Owner, enemy.Position) = (enemy.Owner, den.Position);
        while (enemy.Squads.Count < 6)
        {
            enemy.Squads.Add(Squad.Fresh(Content, campaign.State.TakeId(), "base:goblin", 1));
        }

        int[] waiting = [.. enemy.Squads.Skip(4).Select(squad => squad.Id)];
        Assert.True(campaign.Execute(new MoveArmy(army.Id, den.Position)).IsDone);
        Assert.Equal([.. waiting, .. den.Guards.Select(guard => guard.Id)], campaign.CreatePendingBattle().Waiting(Battle.Defender).Select(squad => squad.SquadId));
        CampaignTests.FightWithRetreat(campaign, Battle.Defender);
        Assert.Equal(waiting, enemy.Squads.TakeLast(2).Select(squad => squad.Id));
        Assert.True(enemy.HasFled && enemy.Position != den.Position);
        Assert.Equal((0, 0), (den.Owner, den.Guards.Count));
    }

    /// <summary>
    /// The army of a capital stands first, then its guards, and the people who defend their homes come last. They can be more than
    /// there is room for. Whoever has to wait comes in like everybody else, and nobody has the capital before all of them are beaten.
    /// </summary>
    [Fact]
    public void People_who_defend_a_capital_come_in_after_its_army_and_its_guards()
    {
        Campaign campaign = CampaignTests.Map(new MapSite("capital", "base:capital", "Capital", 4, 4, 0, [])).StartCampaign(Content, 1, humanStart: 0);
        (Army army, Army enemy) = (campaign.State.Armies[0], campaign.State.Armies[1]);
        Site capital = campaign.State.Sites[0];
        int slots = campaign.PlaceOf(capital).Slots;
        Assert.Equal(capital.Position, army.Position);
        Assert.InRange(capital.Guards.Count, 1, slots / 2);
        Assert.InRange(capital.Home.Count, 4, slots / 2 + 5);
        Gather(army, slots + 3 - capital.Guards.Count - capital.Home.Count, "base:light-infantry", level: 1);
        Gather(enemy, slots + 5, "base:heavy-cavalry", level: 20);
        enemy.Position = new GridPoint(5, 4);
        campaign.State.Pending = new PendingBattle(enemy.Id, capital.Position);

        Battle battle = campaign.CreatePendingBattle();
        int[] order = [.. army.Squads.Concat(capital.Guards).Concat(capital.Home).Select(squad => squad.Id)];
        Assert.Equal(order[..slots], battle.Squads.Where(squad => squad.Side == Battle.Defender).Select(squad => squad.SquadId));
        Assert.Equal(capital.Home.TakeLast(3).Select(squad => squad.Id), battle.Waiting(Battle.Defender).Select(squad => squad.SquadId));

        BattleAi.PlayOut(battle);
        Assert.Equal(order, battle.Squads.Where(squad => squad.Side == Battle.Defender).Select(squad => squad.SquadId));
        IReadOnlyList<CampaignEvent> events = campaign.FinishPendingBattle(battle).Events;
        Assert.Contains(new SiteTaken(capital.Id, 0, 1), events);
        Assert.Equal(order.Length, Assert.Single(events.OfType<BattleResolved>()).Defending.Squads);
        Assert.Empty(capital.Home);

        void Gather(Army into, int wanted, string unit, int level)
        {
            while (into.Squads.Count < wanted)
            {
                into.Squads.Add(Squad.Fresh(Content, campaign.State.TakeId(), unit, level));
            }
        }
    }

    /// <summary>
    /// Those who defend their homes and have to wait for a slot are no secret. A computer that could beat the first of them does not
    /// go to a village where many more would come in after them.
    /// </summary>
    [Theory]
    [InlineData(4, true)]
    [InlineData(12, false)]
    public void A_computer_counts_everybody_who_defends_a_place_and_not_only_who_begins(int home, bool attacks)
    {
        const string Village = "base:village";
        PlaceDef village = Content.Places[Village] with { Slots = 4, Home = [.. Enumerable.Repeat("base:heavy-infantry", home)] };
        GameContent content = Content with { Places = Content.Places.ToFrozenDictionary(place => place.Key, place => place.Key == Village ? village : place.Value) };
        SquadSpec[] squads = [.. Enumerable.Repeat(new SquadSpec("base:heavy-infantry", 2), 6)];
        Campaign campaign = (CampaignTests.Duel(squads, [new SquadSpec("base:goblin")], distance: 24) with
        {
            Sites = [new MapSite("village", Village, "Village", 5, 4, 0, [])],
        }).StartCampaign(content, 1, humanStart: 1);
        Site site = campaign.State.Sites[0];
        site.Owner = 1;
        site.Home.Clear();
        site.HomeBack = null;
        campaign.CallUpHomes();

        // The computer has seen the village of nobody that this was. Its next look tells who lives there now.
        CampaignTests.PlayRound(campaign);
        Assert.Equal((home, 4), (site.Home.Count, campaign.SlotsAt(site.Position)));

        // Each of them makes the village stronger, whoever asks, and nobody has to see them on the field before.
        int[] strengths = [.. Enumerable.Range(1, home).Select(count => campaign.StrengthAt(site.Position, [.. site.Home.Take(count)]))];
        Assert.All(strengths.Zip(strengths.Skip(1)), next => Assert.True(next.Second > next.First, string.Join(", ", strengths)));
        Assert.Equal(attacks, Equals(new MoveArmy(campaign.State.Armies[0].Id, site.Position), CampaignAi.Decide(campaign.ViewOf(0))));
    }

    /// <summary>What captains expect is what comes of it, also where most of an army waits.</summary>
    [Fact]
    public void A_forecast_plays_the_same_battle_as_the_campaign()
    {
        (Campaign campaign, _) = BesideDen(squads: 9, guards: 6);
        Army army = campaign.State.Armies[0];
        GridPoint den = campaign.State.Sites[0].Position;
        Encounter expected = campaign.EncounterAt(den, army.Squads, army.Owner);
        Assert.True(campaign.Execute(new MoveArmy(army.Id, den)).IsDone);
        Battle battle = campaign.CreatePendingBattle();
        Assert.Equal(expected.Begin(campaign.State.Seed, campaign.State.BattleCount).Hash(), battle.Hash());
        BattleAi.PlayOut(battle);
        campaign.Execute(new FightAutomatically());
        Assert.Equal(expected.EndingOf(battle, Battle.Attacker, lord: null).Left, army.Squads.Count);
    }

    [Fact]
    public void A_computer_lets_its_strongest_squads_stand_first()
    {
        (Campaign campaign, _) = BesideDen(squads: 9, guards: 6);
        Army army = campaign.State.Armies[0];
        army.Squads[0].FigureHealth.RemoveRange(1, army.Squads[0].FigureHealth.Count - 1);
        int commands = 0;
        while (CampaignAi.Decide(campaign.ViewOf(0)) is ArrangeArmy order)
        {
            Assert.True(campaign.Execute(order).IsDone);
            commands++;
        }

        int[] strengths = [.. army.Squads.Select(squad => campaign.StrengthOf([squad]))];
        Assert.InRange(commands, 1, army.Squads.Count - 1);
        Assert.Equal(strengths.OrderDescending(), strengths);
        Assert.Single(army.Squads[^1].FigureHealth);

        // A single wounded squad goes to the end at once, and nobody else has to move.
        army.Squads[0].FigureHealth.RemoveRange(1, army.Squads[0].FigureHealth.Count - 1);
        Assert.True(campaign.Execute(Assert.IsType<ArrangeArmy>(CampaignAi.Decide(campaign.ViewOf(0)))).IsDone);
        Assert.IsNotType<ArrangeArmy>(CampaignAi.Decide(campaign.ViewOf(0)));
        Assert.Equal(2, army.Squads.TakeLast(2).Count(squad => squad.FigureHealth.Count == 1));

        // Where everybody fights at once in any case, nobody has to move.
        army.Squads.RemoveRange(4, army.Squads.Count - 4);
        army.Squads.Reverse();
        Assert.IsNotType<ArrangeArmy>(CampaignAi.Decide(campaign.ViewOf(0)));
    }

    /// <summary>All of them together could take the den, but only four of them fight at once.</summary>
    [Theory]
    [InlineData(4, false)]
    [InlineData(12, true)]
    public void A_computer_knows_how_many_of_its_squads_fight_at_once(int slots, bool attacks)
    {
        const int Full = 12;
        GameContent content = Content with
        {
            Places = Content.Places.ToFrozenDictionary(place => place.Key, place => place.Value with { Slots = slots }),
            Rules = Content.Rules with { Opponent = Content.Rules.Opponent with { FullArmy = Full } },
        };

        // One squad less than a full army, which looks for its rival first.
        SquadSpec[] army = [.. Enumerable.Repeat(new SquadSpec("base:heavy-infantry", 2), Full - 1)];

        // Guards who are just weak enough for all of them.
        Campaign campaign = Enumerable.Range(1, 50).Select(Meet).First(met =>
            met.StrengthOf(met.State.Sites[0].Guards) * (long)content.Rules.Opponent.SiteOdds >= met.StrengthOf(met.State.Armies[0].Squads) * 9000L);
        MoveArmy attack = new(campaign.State.Armies[0].Id, campaign.State.Sites[0].Position);
        Assert.Equal(attacks, Equals(attack, CampaignAi.Decide(campaign.ViewOf(0))));

        Campaign Meet(int level) => (CampaignTests.Duel(army, [new SquadSpec("base:goblin")], distance: 24) with
        {
            Sites = [new MapSite("den", "base:wolf-den", "Den", 5, 4, 0, [.. Enumerable.Repeat(new SquadSpec("base:wolf", level), 4)])],
        }).StartCampaign(content, 1, humanStart: 1);
    }

    /// <summary>The army of the first player stands beside a den with four slots, and that of the other one far away.</summary>
    private static (Campaign Campaign, MapFile Map) BesideDen(int squads, int guards)
    {
        SquadSpec[] army = [.. Enumerable.Range(0, squads).Select(number => new SquadSpec(number % 3 == 2 ? "base:archer" : "base:heavy-infantry", 2))];
        MapFile map = CampaignTests.Duel(army, [new SquadSpec("base:goblin")], distance: 24) with
        {
            Sites = [new MapSite("den", "base:wolf-den", "Den", 5, 4, 0, [.. Enumerable.Repeat(new SquadSpec("base:wolf"), guards)])],
        };
        return (CampaignTests.Start(map), map);
    }
}
