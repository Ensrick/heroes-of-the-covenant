using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Temples and villages, gold, recruiting, and what a lord means to a player.</summary>
public class RealmTests
{
    private const string Cheapest = "base:archer";
    private const string Knights = "base:heavy-cavalry";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly PlaceDef Temple = Content.Places["base:temple"];
    private static readonly GridPoint PlacePosition = new(8, 4);

    /// <summary>The level changes what the same places pay to computer players, and nothing for a human.</summary>
    [Fact]
    public void Only_computer_players_earn_more_or_less_on_another_level()
    {
        Assert.Contains(Content.Rules.Difficulties, level => level.Income < FixedMath.Whole);
        Assert.Contains(Content.Rules.Difficulties, level => level.Income > FixedMath.Whole);
        foreach (DifficultyDef level in Content.Rules.Difficulties)
        {
            Campaign campaign = CampaignTests.Map(TempleWith(), TempleWith() with { Id = "other", X = 16 }).StartCampaign(Content, seed: 1, humanStart: 0, level);
            campaign.State.Sites[0].Owner = 0;
            campaign.State.Sites[1].Owner = 1;
            Assert.Equal((null, level.RivalOdds), (campaign.State.Players[0].RivalOdds, campaign.State.Players[1].RivalOdds));
            Assert.Equal((Temple.Income, FixedMath.ApplyBasisPoints(Temple.Income, level.Income)), (campaign.IncomeOf(0), campaign.IncomeOf(1)));
            Assert.Equal((Temple.Yields, Temple.Yields.Each(amount => FixedMath.ApplyBasisPoints(amount, level.Income))), (campaign.YieldsOf(0), campaign.YieldsOf(1)));

            int before = campaign.State.Players[1].Gold;
            while (campaign.State.Turn < 3)
            {
                campaign.Execute(new EndTurn());
            }

            Assert.Equal(before + campaign.NetIncomeOf(1), campaign.State.Players[1].Gold);
        }
    }

    /// <summary>Whoever has never chosen gets rivals who have less than they do. After that comes a level on which everybody has the same.</summary>
    [Fact]
    public void Levels_get_harder_one_after_the_other_and_the_usual_one_helps_the_human()
    {
        IReadOnlyList<DifficultyDef> levels = Content.Rules.Difficulties;
        Assert.All(levels.Zip(levels.Skip(1)), pair =>
        {
            Assert.True(pair.First.Income < pair.Second.Income);
            Assert.True((pair.First.Home ?? FixedMath.Whole) <= (pair.Second.Home ?? FixedMath.Whole));
        });
        DifficultyDef usual = levels.Single(level => level.Usual);
        DifficultyDef fair = levels.Single(level => level.IsFair);
        Assert.Equal(levels.Index().Single(level => level.Item == usual).Index + 1, levels.Index().Single(level => level.Item == fair).Index);
    }

    /// <summary>Whoever moves second has a first turn that begins, the first player does not.</summary>
    [Fact]
    public void Nobody_pays_in_the_first_turn()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map());
        campaign.Execute(new EndTurn());
        Assert.Equal((1, 1), (campaign.State.Turn, campaign.State.ActivePlayer));
        Assert.All(campaign.State.Players, player => Assert.Equal(Content.Rules.StartingGold, player.Gold));
    }

    [Fact]
    public void Nobody_heals_while_the_gold_does_not_cover_what_is_missing()
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Map());
        List<int> health = campaign.State.Armies[0].Squads[0].FigureHealth;
        health[0] = 1;
        campaign.GiveGold(0, 1);
        Assert.Contains(new TurnBegan(2, 0, IsPaid: false), CampaignTests.PlayRound(campaign));
        Assert.Equal((0, 1), (campaign.State.Players[0].Gold, health[0]));

        campaign.GiveGold(0, 1000);
        Assert.Contains(new TurnBegan(3, 0, IsPaid: true), CampaignTests.PlayRound(campaign));
        Assert.True(health[0] > 1);
    }

    [Fact]
    public void Squads_heal_faster_at_a_place_of_their_own()
    {
        Campaign campaign = WithTemple("base:ogre");
        Squad inside = campaign.State.Armies[0].Squads[0];
        Squad outside = CampaignTests.Reinforcement(campaign, new GridPoint(16, 16), squads: 1).Squads[0];
        Assert.Equal(Content.Rules.HealingPerTurn, HealingOf(outside));
        Assert.Equal(Content.Rules.HealingPerTurn + Temple.Healing, HealingOf(inside));

        // What one night brings back, as a share of full health.
        int HealingOf(Squad squad)
        {
            int full = squad.FigureHealth.Sum();
            squad.FigureHealth.RemoveRange(1, squad.FigureHealth.Count - 1);
            int before = squad.FigureHealth[0] = 1;
            CampaignTests.PlayRound(campaign);
            return FixedMath.MulDiv(squad.FigureHealth.Sum() - before, FixedMath.Whole, full);
        }
    }

    [Fact]
    public void A_recruit_joins_the_army_at_the_place_or_forms_a_new_one()
    {
        Campaign campaign = WithVillage("base:captain");
        Army army = campaign.State.Armies[0];
        SquadRecruited first = Recruit(campaign);
        Assert.Equal((army.Id, 2), (first.Army, army.Squads.Count));
        Assert.Equal(Content.Rules.StartingGold - Content.Units[Cheapest].Price, campaign.State.Players[0].Gold);

        CampaignTests.PlayRound(campaign);
        campaign.Execute(new MoveArmy(army.Id, new GridPoint(12, 4)));
        Army second = campaign.FindArmy(Recruit(campaign).Army)!;
        Assert.NotSame(army, second);
        Assert.Equal((0, PlacePosition), (second.Owner, second.Position));

        // It can march at once, here to the others.
        Assert.True(campaign.Execute(new MoveArmy(second.Id, army.Position)).IsDone);
        Assert.Equal(3, army.Squads.Count);
    }

    [Fact]
    public void Recruiting_is_refused_with_a_reason()
    {
        Campaign campaign = WithVillage("base:captain");
        Player player = campaign.State.Players[0];
        Refuse("refusal.not-for-hire", "base:ogre");
        Refuse("refusal.not-for-hire", "base:nobody");
        Refuse("refusal.no-building", Knights);
        Assert.Equal("refusal.not-your-place", campaign.Execute(new RecruitSquad("nowhere", Cheapest)).Refusal);

        campaign.GiveGold(0, Content.Units[Cheapest].Price - 1);
        Refuse("refusal.no-gold");
        campaign.GiveGold(0, 10_000);
        Recruit(campaign);
        Refuse("refusal.no-recruits");
        campaign.Execute(new EndTurn());
        Refuse("refusal.not-your-place");

        void Refuse(string reason, string unit = Cheapest)
        {
            ulong before = campaign.State.Hash();
            Assert.Equal(reason, campaign.Execute(new RecruitSquad("village", unit)).Refusal);
            Assert.Equal(before, campaign.State.Hash());
        }
    }

    /// <summary>Soldiers and heroes join in towns and villages. Creatures come as soon as a town of the owner has the building for them.</summary>
    [Fact]
    public void Only_creatures_join_at_a_temple()
    {
        Campaign campaign = WithTemple("base:captain");
        (Site temple, Site capital) = (campaign.State.Sites[0], campaign.State.Sites[1]);
        campaign.GiveGold(0, 10_000);
        UnitDef[] people = [.. campaign.RecruitsAt(capital).Where(unit => unit.TakesFollower)];
        Assert.Contains(people, unit => unit.Conventional);
        Assert.Contains(people, unit => unit.Role == UnitRole.Champion);
        Assert.All(people, unit => Assert.Equal("refusal.not-for-hire", campaign.Execute(new RecruitSquad(temple.Id, unit.Id)).Refusal));

        const string Lion = "base:lion";
        capital.Buildings.Add("base:mages-tower");
        Assert.Empty(campaign.RecruitableTroops(temple));
        Assert.Equal("refusal.no-building", campaign.Execute(new RecruitSquad(temple.Id, Lion)).Refusal);

        capital.Buildings.Add("base:summoning-circle");
        Assert.Equal([Lion], campaign.RecruitableTroops(temple).Select(unit => unit.Id));
        int followers = temple.Followers;
        Assert.True(campaign.Execute(new RecruitSquad(temple.Id, Lion)).IsDone);
        Assert.Equal(["base:captain", Lion], campaign.State.Armies[0].Squads.Select(squad => squad.Unit));
        Assert.Equal(followers, temple.Followers);

        // Soldiers still come to guard it.
        Assert.Contains(campaign.GuardsOffered(capital, temple), unit => unit.Id == Cheapest);
    }

    /// <summary>What limits an army is what it eats and costs.</summary>
    [Fact]
    public void Recruits_join_an_army_of_any_size_at_the_end_of_its_order()
    {
        Campaign campaign = WithVillage("base:captain");
        campaign.GiveGold(0, 10_000);
        Army army = campaign.State.Armies[0];
        army.Squads.AddRange(Enumerable.Range(0, 100).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), Cheapest, level: 1)));
        army.Squads.ForEach(squad => squad.Movement = 0);
        SquadRecruited recruited = Recruit(campaign);
        Assert.Equal((army.Id, 102, recruited.Squad), (recruited.Army, army.Squads.Count, army.Squads[^1].Id));
    }

    /// <summary>So an army never stands at a place of somebody else, not even while a battle waits.</summary>
    [Fact]
    public void An_army_takes_every_undefended_place_on_its_way()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord")], distance: 5);
        Campaign campaign = CampaignTests.Start(map with { Sites = [TempleWith()] });
        Site temple = campaign.State.Sites[0];
        temple.Owner = 1;
        campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, campaign.State.Armies[1].Position));
        Assert.NotNull(campaign.State.Pending);
        Assert.Equal((temple.Position, 0), (campaign.State.Armies[0].Position, temple.Owner));
    }

    /// <summary>Guards have nowhere to go, so the result must not show them as if they were still there.</summary>
    [Fact]
    public void An_army_that_retreats_is_left_but_the_guards_beside_it_are_lost()
    {
        MapFile map = CampaignTests.Duel([.. Enumerable.Repeat(new SquadSpec("base:heavy-cavalry", 5), 6)], [new SquadSpec("base:warlord")], distance: 24);
        Campaign campaign = CampaignTests.Start(map with { Sites = [TempleWith(new SquadSpec("base:light-infantry"))] });
        Site temple = campaign.State.Sites[0];
        temple.Owner = 1;
        Army lord = campaign.State.Armies[1];
        lord.Position = temple.Position;
        int guard = temple.Guards[0].Id;
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, temple.Position)).IsDone);

        IReadOnlyList<SquadLeft> left = Assert.Single(CampaignTests.FightWithRetreat(campaign, Battle.Defender).Events.OfType<BattleResolved>()).Left;
        Assert.Empty(temple.Guards);
        Assert.Contains(lord, campaign.State.Armies);
        Assert.Contains(SquadLeft.Of(lord.Squads[0]), left);
        Assert.Contains(left, squad => squad.Squad == guard && (squad.Figures, squad.Health) == (0, 0));
    }

    /// <summary>Afterwards everyone is back where they belong, in the army or among the guards.</summary>
    [Theory]
    [InlineData(1, BattleOutcome.DefenderWins)]
    [InlineData(6, BattleOutcome.AttackerWins)]
    public void An_army_at_its_own_place_fights_side_by_side_with_the_garrison(int attackers, BattleOutcome outcome)
    {
        MapFile map = CampaignTests.Duel([.. Enumerable.Repeat(new SquadSpec("base:heavy-cavalry", attackers == 1 ? 1 : 5), attackers)], [new SquadSpec("base:warlord")], distance: 24);
        Campaign campaign = CampaignTests.Start(map with { Sites = [TempleWith(new SquadSpec("base:light-infantry"), new SquadSpec("base:archer"))] });
        Site temple = campaign.State.Sites[0];
        temple.Owner = 1;
        Army lord = campaign.State.Armies[1];
        lord.Position = temple.Position;
        int[] guards = [.. temple.Guards.Select(squad => squad.Id)];
        int[] squads = [.. lord.Squads.Select(squad => squad.Id)];

        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, temple.Position)).IsDone);
        Assert.Equal(squads.Concat(guards), campaign.CreatePendingBattle().Squads.Where(squad => squad.Side == Battle.Defender).Select(squad => squad.SquadId));
        Assert.Equal(outcome, Assert.Single(campaign.Execute(new FightAutomatically()).Events.OfType<BattleResolved>()).Outcome);
        Assert.All(temple.Guards, squad => Assert.Contains(squad.Id, guards));
        Assert.All(lord.Squads, squad => Assert.Contains(squad.Id, squads));
        Assert.Equal(outcome == BattleOutcome.DefenderWins ? 1 : 0, temple.Owner);
        Assert.Equal(outcome == BattleOutcome.DefenderWins, campaign.State.Armies.Contains(lord) && temple.Guards.Count > 0);
    }

    /// <summary>Nobody is carried off any more: whoever goes down is dead, unless they were only injured and their side wins.</summary>
    [Theory]
    [InlineData(BattleOutcome.AttackerWins, 10_000, true)]
    [InlineData(BattleOutcome.AttackerWins, 0, false)]
    [InlineData(BattleOutcome.Stalemate, 10_000, false)]
    public void A_champion_who_falls_only_lives_if_they_are_injured_and_their_side_wins(BattleOutcome outcome, int chance, bool lives)
    {
        GameContent content = Content with { Rules = Content.Rules with { Injuries = new InjuryRules { Champions = new(chance, 0, chance) } } };
        Campaign campaign = CampaignTests.Duel(
            [new SquadSpec("base:captain"), .. Enumerable.Repeat(new SquadSpec("base:heavy-cavalry", 5), 4)], [.. Enumerable.Repeat(new SquadSpec("base:ogre"), 2)], distance: 6)
            .StartCampaign(content, seed: 1, humanStart: 0);
        Army army = campaign.State.Armies[0];
        Squad lord = army.Squads[0];
        lord.FigureHealth[0] = 1;
        campaign.Execute(new MoveArmy(army.Id, campaign.State.Armies[1].Position));

        // He goes ahead alone, until it is too late.
        Battle battle = campaign.CreatePendingBattle();
        BattleSquad leading = battle.Squads[0];
        foreach (BattleSquad squad in battle.Squads.Where(squad => squad.Side == Battle.Attacker))
        {
            battle.Give(new BattleCommand(Battle.Attacker, squad.Index, squad == leading ? SquadOrder.AttackSquad(battle.Squads[^1].Index) : SquadOrder.Hold));
        }

        while (leading.IsActive && !battle.IsOver)
        {
            battle.Step();
        }

        if (outcome == BattleOutcome.Stalemate)
        {
            // Nobody goes near the others any more.
            foreach (BattleSquad squad in battle.Squads)
            {
                battle.Give(new BattleCommand(squad.Side, squad.Index, SquadOrder.Hold));
            }

            while (!battle.IsOver)
            {
                battle.Step();
            }
        }

        BattleAi.PlayOut(battle);
        Assert.Equal(outcome, battle.Outcome);
        Assert.DoesNotContain(leading.Figures, figure => figure.IsAlive);
        CommandResult result = campaign.FinishPendingBattle(battle);
        Assert.Equal(lives, army.Squads.Contains(lord));
        Assert.Equal(lives ? [1] : [], lord.FigureHealth);
        Assert.Equal(lives ? [] : [lord.Id], campaign.State.Players[0].Fallen.Select(fallen => fallen.Hero.Id));
        Assert.Equal(!lives, result.Events.Contains(new LordFell(0)));
        Assert.Equal(lives, result.Events.OfType<BattleResolved>().Single().Left.Single(left => left.Squad == lord.Id).IsInjured);
    }

    /// <summary>The same rule holds for whoever holds a place: guards, the people who live there, and the creatures of the wild.</summary>
    [Theory]
    [InlineData(10_000)]
    [InlineData(0)]
    public void Whoever_holds_a_place_gets_the_injured_back(int chance)
    {
        GameContent content = Content with { Rules = Content.Rules with { Injuries = new InjuryRules { Squads = new(chance, 0, chance) } } };
        Campaign campaign = CampaignTests.Map(new MapSite("camp", "base:bandit-camp", "Camp", 6, 4, 0, [new SquadSpec("base:goblin"), .. Enumerable.Repeat(new SquadSpec("base:ogre", 5), 3)]))
            .StartCampaign(content, seed: 1, humanStart: 0);
        (Army army, Site camp) = (campaign.State.Armies[0], campaign.State.Sites[0]);
        Squad weak = camp.Guards[0];
        weak.FigureHealth.RemoveRange(1, weak.FigureHealth.Count - 1);
        weak.FigureHealth[0] = 1;
        army.Squads.Clear();
        army.Squads.AddRange(Enumerable.Range(0, 2).Select(_ => Squad.Fresh(content, campaign.State.TakeId(), "base:light-infantry", level: 1)));
        Assert.True(campaign.Execute(new MoveArmy(army.Id, camp.Position)).IsDone);
        Battle battle = campaign.CreatePendingBattle();
        BattleSquad goblin = battle.Squads.Single(squad => squad.SquadId == weak.Id);
        while (goblin.IsActive && !battle.IsOver)
        {
            foreach (BattleSquad squad in battle.Squads)
            {
                battle.Give(new BattleCommand(squad.Side, squad.Index, squad == goblin ? SquadOrder.AttackSquad(0) : squad.Side == Battle.Attacker ? SquadOrder.AttackSquad(goblin.Index) : SquadOrder.Hold));
            }

            battle.Step();
        }

        BattleAi.PlayOut(battle);
        Assert.Equal((BattleOutcome.DefenderWins, chance > 0), (battle.Outcome, goblin.IsInjured));
        CommandResult result = campaign.FinishPendingBattle(battle);
        Assert.Equal(chance > 0, camp.Guards.Contains(weak));
        Assert.Equal(chance > 0 ? [1] : [], weak.FigureHealth);
        Assert.Equal(chance > 0, result.Events.OfType<BattleResolved>().Single().Left.Single(left => left.Squad == weak.Id).IsInjured);
    }

    [Fact]
    public void The_computer_frees_a_temple_before_it_robs_a_lair()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain")], [.. Enumerable.Repeat(new SquadSpec("base:ogre"), 4)], distance: 28) with
        {
            Sites =
            [
                new MapSite("den", "base:wolf-den", "Den", 36, 4, 500, [new SquadSpec("base:wolf")]),
                new MapSite("temple", "base:temple", "Temple", 24, 4, 0, [new SquadSpec("base:wolf")]),
            ],
        };
        Campaign campaign = CampaignTests.Start(map);
        campaign.Execute(new EndTurn());
        BattleResolved first = CampaignTests.PlayOthers(campaign).OfType<BattleResolved>().First();
        Assert.Equal(new GridPoint(24, 4), first.Target);
    }

    [Fact]
    public void The_computer_recruits_only_what_it_can_pay_for_a_while()
    {
        // Nobody would dare to attack the human, so all the turns are played.
        SquadSpec[] strong = [new SquadSpec("base:captain"), .. Enumerable.Repeat(new SquadSpec("base:heavy-cavalry", 5), 11)];
        MapFile map = CampaignTests.Duel(strong, [new SquadSpec("base:warlord")], distance: 28) with
        {
            Sites = [new MapSite("temple", "base:temple", "Temple", 36, 4, 0, [])],
        };
        Campaign campaign = CampaignTests.Start(map with { Sites = [.. map.Sites, Capital(20, 20)] });

        // Followers to spare, also for guards, so that only the gold counts.
        campaign.State.Sites.ForEach(site =>
        {
            site.Owner = 1;
            site.Followers = 100;
        });
        campaign.GiveGold(1, 3000);
        int recruited = 0;
        for (int turn = 0; turn < 20; turn++)
        {
            campaign.Execute(new EndTurn());
            // Mercenaries who stay at its places come for the same gold.
            if (CampaignAi.PlayTurn(campaign, _ => false).Any(happened => happened is SquadRecruited or MercenaryHired))
            {
                recruited++;
                int perTurn = campaign.NetIncomeOf(1);
                Assert.True(campaign.State.Players[1].Gold + (Content.Rules.Opponent.PlannedTurns * perTurn) >= 0);
            }

            CampaignTests.PlayOthers(campaign);
        }

        Assert.InRange(recruited, 5, 19);
    }

    /// <summary>The temple is much closer to its army than the capital, and a creature waits there too.</summary>
    [Fact]
    public void The_computer_recruits_at_a_temple_only_after_its_towns()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord")], distance: 14) with
        {
            Sites = [new MapSite("temple", "base:temple", "Temple", 17, 2, 0, []), Capital(20, 20)],
        };
        Campaign campaign = CampaignTests.Start(map);
        campaign.State.Sites.ForEach(site =>
        {
            site.Owner = 1;
            site.Followers = 100;
        });
        campaign.State.Sites[1].Buildings.AddRange(["base:mages-tower", "base:summoning-circle"]);
        campaign.GiveGold(1, 100_000);

        List<UnitDef> recruits = [];
        for (int turn = 0; turn < 3; turn++)
        {
            campaign.Execute(new EndTurn());
            SquadRecruited[] recruited = [.. CampaignAi.PlayTurn(campaign, _ => false).OfType<SquadRecruited>()];
            Assert.Equal(["capital", "temple"], recruited.Select(recruit => recruit.Site));
            recruits.AddRange(recruited.Select(recruit => Content.Units[recruit.Unit]));
            CampaignTests.PlayOthers(campaign);
        }

        Assert.Contains(recruits, unit => unit.TakesFollower);
        Assert.Contains(recruits, unit => !unit.TakesFollower);
    }

    /// <summary>
    /// The army of the first player is far too strong for it, but also too far away to disturb anyone. It has enough gold to
    /// eat, or it would soon be weak enough to be attacked.
    /// </summary>
    [Fact]
    public void The_computer_recruits_and_brings_its_troops_to_the_lord()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain")], [new SquadSpec("base:warlord"), new SquadSpec("base:wolf-rider")], distance: 28) with
        {
            Sites =
            [
                new MapSite("capital", "base:capital", "Capital", 28, 4, 0, []),
                new MapSite("temple", "base:temple", "Temple", 34, 10, 0, []),
                new MapSite("village", "base:village", "Village", 28, 16, 0, []),
            ],
        };
        Campaign campaign = map.StartCampaign(TestContent.WithoutHomes, seed: 1, humanStart: 0);
        campaign.State.Armies[0].Squads.AddRange(Enumerable.Range(0, 11).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), "base:heavy-cavalry", 5)));
        campaign.GiveGold(0, 100_000);
        for (int turn = 0; turn < 20; turn++)
        {
            campaign.Execute(new EndTurn());
            CampaignTests.PlayOthers(campaign);
        }

        Assert.All(campaign.State.Sites, site => Assert.Equal(1, site.Owner));
        Assert.InRange(campaign.ArmyOfLord(1)!.Squads.Count, 5, 2 * Content.Rules.Opponent.FullArmy);

        // Its followers guard its places too, the way they guard those of a human.
        Assert.All(campaign.State.Sites, site => Assert.NotEmpty(site.Guards));

        // All others are single squads on their way to the lord.
        Assert.All(campaign.State.Armies.Where(army => army.Owner == 1 && army != campaign.ArmyOfLord(1)), army => Assert.Single(army.Squads));
        Assert.InRange(campaign.State.Armies.Count(army => army.Owner == 1), 1, 3);
    }

    private static MapSite TempleWith(params SquadSpec[] guards) => new("temple", "base:temple", "Temple", PlacePosition.X, PlacePosition.Y, 0, guards);

    /// <summary>A town with the guilds that every capital begins with.</summary>
    private static MapSite Capital(int x, int y) => new("capital", "base:capital", "Capital", x, y, 0, []);

    private static Campaign WithTemple(params string[] squads) => With(TempleWith(), squads);

    private static Campaign WithVillage(params string[] squads) => With(new MapSite("village", "base:village", "Village", PlacePosition.X, PlacePosition.Y, 0, []), squads);

    /// <summary>A game in which the first player already stands at a place of their own, and owns a capital far away.</summary>
    private static Campaign With(MapSite place, string[] squads)
    {
        MapFile map = CampaignTests.Duel([.. squads.Select(unit => new SquadSpec(unit))], [new SquadSpec("base:warlord")], distance: 28);
        Campaign campaign = CampaignTests.Start(map with { Sites = [place, Capital(4, 20)] });
        campaign.State.Sites[1].Owner = 0;
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, PlacePosition)).IsDone);
        Assert.Equal(0, campaign.State.Sites[0].Owner);
        return campaign;
    }

    private static SquadRecruited Recruit(Campaign campaign) =>
        Assert.IsType<SquadRecruited>(Assert.Single(campaign.Execute(new RecruitSquad("village", Cheapest)).Events));
}
