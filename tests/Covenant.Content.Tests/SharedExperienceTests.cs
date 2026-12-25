using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content.Tests;

/// <summary>Everybody who was on the field shares the experience. A few learn faster, but many learn more together.</summary>
public class SharedExperienceTests
{
    private const string Captain = "base:captain";
    private const string Infantry = "base:light-infantry";
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    [Fact]
    public void Few_squads_learn_faster_and_many_learn_more_together_but_less_and_less()
    {
        // So much that rounding every share to a whole number does not hide the small steps of a large army.
        const int Lost = 1_000_000_000;
        int[] each = [.. Enumerable.Range(1, 100).Select(present => Combat.ShareOf(Content.Rules, Lost, present))];
        long[] all = [.. each.Select((share, index) => (long)share * (index + 1))];
        long[] more = [.. all.Skip(1).Zip(all, (larger, smaller) => larger - smaller)];
        Assert.All(each.Skip(1).Zip(each), pair => Assert.True(pair.First < pair.Second));
        Assert.All(more, step => Assert.True(step > 0));
        Assert.All(more.Skip(1).Zip(more), pair => Assert.True(pair.First < pair.Second));

        int usual = Content.Rules.Sharing.Usual;
        Assert.InRange(all[usual - 1], Lost - usual, Lost + usual);
    }

    /// <summary>A lord learns faster than others, and the squads of a people of several races more slowly. That must not undo it.</summary>
    [Fact]
    public void An_army_of_any_people_learns_more_than_its_lord_would_alone()
    {
        const int Lost = 1_000_000_000;
        Assert.All(Content.Rules.ExperienceByRaces, kept =>
        {
            long[] all = [.. Enumerable.Range(1, 100).Select(present =>
            {
                int each = Combat.ShareOf(Content.Rules, Lost, present);
                return each + FixedMath.ApplyBasisPoints(each, Content.Rules.Lord.Experience) + ((present - 1L) * FixedMath.ApplyBasisPoints(each, kept));
            })];
            Assert.All(all.Skip(1).Zip(all), pair => Assert.True(pair.First > pair.Second));
        });
    }

    /// <summary>The example that the design gives: a champion with twelve squads of light infantry, and one who does it alone.</summary>
    [Fact]
    public void A_champion_alone_learns_more_than_with_an_army_but_less_than_all_of_them()
    {
        (int alone, int onlyThat) = Learned(company: 0);
        (int leading, int all) = Learned(company: 12);
        Assert.Equal(alone, onlyThat);
        Assert.InRange(alone, leading + 1, all - 1);

        static (int Champion, int All) Learned(int company)
        {
            Campaign campaign = Before([Captain], ["base:goblin", "base:goblin"]);
            List<Squad> squads = campaign.State.Armies[0].Squads;
            squads[0] = Squad.Fresh(Content, squads[0].Id, Captain, level: 10);
            squads.AddRange(Enumerable.Range(0, company).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), Infantry, level: 1)));
            BattleResolved battle = campaign.Execute(new FightAutomatically()).Events.OfType<BattleResolved>().Single();
            Assert.Equal((BattleOutcome.AttackerWins, company + 1), (battle.Outcome, squads.Count));
            return (battle.Learned[squads[0].Id], squads.Sum(squad => battle.Learned[squad.Id]));
        }
    }

    [Fact]
    public void Whoever_stood_still_learns_as_much_as_whoever_fought()
    {
        Campaign campaign = Before(["base:ogre", "base:ogre", "base:ogre"], ["base:goblin"]);
        Battle battle = campaign.CreatePendingBattle();
        while (!battle.IsOver)
        {
            battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.Hold));
            battle.Give(new BattleCommand(Battle.Attacker, 1, SquadOrder.AttackSquad(3)));
            battle.Give(new BattleCommand(Battle.Attacker, 2, SquadOrder.AttackSquad(3)));
            battle.Step();
        }

        BattleResolved resolved = campaign.FinishPendingBattle(battle).Events.OfType<BattleResolved>().Single();
        Assert.Equal(battle.Squads[0].StrengthAtStart, battle.Squads[0].Strength);
        Assert.True(resolved.AttackerExperience > 0);
        Assert.All(campaign.State.Armies.Single().Squads, squad => Assert.Equal(resolved.AttackerExperience, squad.Experience));
    }

    /// <summary>Otherwise a champion would learn faster by sending everybody else away before the end.</summary>
    [Fact]
    public void Whoever_is_sent_away_keeps_their_share_and_leaves_no_more_for_the_champion()
    {
        Campaign campaign = Before([Captain, Infantry, Infantry], ["base:goblin"]);
        List<Squad> squads = campaign.State.Armies[0].Squads;
        squads[0] = Squad.Fresh(Content, squads[0].Id, Captain, level: 10);
        int worth = campaign.WorthLeftOf(campaign.State.Armies[1].Squads);
        Battle battle = campaign.CreatePendingBattle();
        Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 1, SquadOrder.Retreat)));
        Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 2, SquadOrder.Retreat)));
        BattleAi.PlayOut(battle);
        BattleResolved resolved = campaign.FinishPendingBattle(battle).Events.OfType<BattleResolved>().Single();
        Assert.Equal([false, true, true], battle.Squads.Take(3).Select(squad => squad.HasEscaped));
        int each = Combat.ShareOf(Content.Rules, worth, present: 3);
        Assert.Equal([each + FixedMath.ApplyBasisPoints(each, Content.Rules.Lord.Experience), each, each], squads.Select(squad => resolved.Learned[squad.Id]));
    }

    /// <summary>A place on the field is what counts, not a place in the army.</summary>
    [Fact]
    public void Whoever_was_not_on_the_field_learns_nothing_and_takes_no_share()
    {
        Campaign campaign = Before(["base:ogre", "base:ogre", Infantry], ["base:goblin"]);
        Army army = campaign.State.Armies[0];
        Army prey = campaign.State.Armies[1];
        int worth = campaign.WorthLeftOf(prey.Squads);
        Battle battle = campaign.EncounterAt(prey.Position, [.. army.Squads.Take(2)], army.Owner).Begin(seed: 1, number: 0);
        BattleAi.PlayOut(battle);
        BattleResolved resolved = campaign.FinishPendingBattle(battle).Events.OfType<BattleResolved>().Single();
        int each = Combat.ShareOf(Content.Rules, worth, present: 2);
        Assert.Equal([each, each, 0], army.Squads.Select(squad => squad.Experience));
        Assert.DoesNotContain(army.Squads[2].Id, resolved.Learned.Keys);
    }

    /// <summary>Otherwise it would pay to lose people. Whoever was only injured is alive and has seen everything.</summary>
    [Fact]
    public void The_fallen_take_their_share_with_them_but_whoever_was_injured_learns()
    {
        GameContent content = Content with
        {
            Rules = Content.Rules with { Injuries = new InjuryRules { Champions = new(FixedMath.Whole, 0, FixedMath.Whole), Squads = new(0, 0, 0) } },
        };

        // Captains would keep the champion out of the fight.
        BattlePlan careless = new("careless", Care: 0);
        for (int seed = 0; seed < 50; seed++)
        {
            Campaign campaign = Before(["base:ogre", "base:ogre", "base:ogre", Captain, Infantry], ["base:ogre", "base:ogre"], content);
            Army army = campaign.State.Armies[0];
            (Squad champion, Squad infantry) = (army.Squads[3], army.Squads[4]);
            champion.FigureHealth[0] = 1;
            infantry.FigureHealth.Clear();
            infantry.FigureHealth.Add(1);
            int worth = campaign.WorthLeftOf(campaign.State.Armies[1].Squads);
            Battle battle = campaign.EncounterAt(campaign.State.Armies[1].Position, army.Squads, army.Owner).Begin((ulong)seed, number: 0);
            BattleAi[] captains = [new(Battle.Attacker, plan: careless), new(Battle.Defender)];
            while (!battle.IsOver)
            {
                Array.ForEach(captains, captain => captain.Act(battle));
                battle.Step();
            }

            BattleSquad[] fallen = [.. battle.Squads.Where(squad => squad.Side == Battle.Attacker && squad.Figures.All(figure => !figure.IsAlive))];
            if (battle.Outcome != BattleOutcome.AttackerWins || !fallen.Select(squad => squad.SquadId).SequenceEqual([champion.Id, infantry.Id]))
            {
                continue;
            }

            BattleResolved resolved = campaign.FinishPendingBattle(battle).Events.OfType<BattleResolved>().Single();
            int each = Combat.ShareOf(Content.Rules, worth, present: 5);
            Assert.Equal(each, resolved.AttackerExperience);
            Assert.DoesNotContain(infantry, army.Squads);
            Assert.Equal([each, each, each, each + FixedMath.ApplyBasisPoints(each, Content.Rules.Lord.Experience)], army.Squads.Select(squad => squad.Experience));
            Assert.Equal(0, resolved.Learned[infantry.Id]);

            // Whatever they have learned, they lie there with the last of their strength.
            Assert.Equal([1], champion.FigureHealth);
            Assert.Equal([champion.Id], resolved.Left.Where(left => left.IsInjured).Select(left => left.Squad));
            return;
        }

        Assert.Fail("In none of these battles only the two fell who were nearly dead.");
    }

    /// <summary>An army right before its battle with another one that cannot get away.</summary>
    private static Campaign Before(string[] ours, string[] theirs, GameContent? content = null)
    {
        Campaign campaign = CampaignTests.Duel([.. ours.Select(unit => new SquadSpec(unit))], [.. theirs.Select(unit => new SquadSpec(unit))], distance: 6).StartCampaign(content ?? Content, seed: 1, humanStart: 0);
        campaign.State.Armies[1].HasFled = true;
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, campaign.State.Armies[1].Position)).IsDone);
        Assert.NotNull(campaign.State.Pending);
        return campaign;
    }
}
