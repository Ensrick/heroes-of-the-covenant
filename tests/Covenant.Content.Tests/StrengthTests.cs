using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>What the number counts by which players and computers compare two armies.</summary>
public class StrengthTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    /// <summary>All mana of a mage counts for about as much as a squad of the cheapest troops, and for more the higher their level is.</summary>
    [Fact]
    public void Mana_counts_as_long_as_it_is_there()
    {
        Campaign campaign = Start([new SquadSpec("base:mage"), new SquadSpec("base:light-infantry")]);
        Army army = campaign.State.Armies[0];
        Squad mage = army.Squads[0];
        UnitDef champion = Content.Units[mage.Unit];
        mage.Specialization = null;
        int worth = campaign.WorthLeftOf(army.Squads);
        Assert.Equal(champion.Price + Content.Units["base:light-infantry"].Price, worth);
        worth += Combat.AbilitiesOf(Content.Rules, champion, 1, campaign.AbilitiesOf(mage).Sum(ability => ability.Worth));
        int rested = campaign.StrengthOf(army.Squads);
        Assert.InRange(rested - worth, Content.Units["base:light-infantry"].Price * 3 / 4, Content.Units["base:light-infantry"].Price * 5 / 4);
        Assert.Equal(FixedMath.ApplyBasisPoints(mage.Mana, Content.Rules.Pricing.Mana), rested - worth);

        mage.Mana /= 2;
        Assert.Equal(FixedMath.ApplyBasisPoints(mage.Mana, Content.Rules.Pricing.Mana), campaign.StrengthOf(army.Squads) - worth);
        mage.Mana = 0;
        Assert.Equal((worth, rested), (campaign.StrengthOf(army.Squads), campaign.StrengthWhenRested(army)));

        Assert.True(Combat.MagicOf(Content.Rules, champion, 5, 100) > Combat.MagicOf(Content.Rules, champion, 1, 100));
    }

    /// <summary>Only what helps in a battle makes an army stronger, and it leaves with its bearer.</summary>
    [Fact]
    public void Artifacts_count_for_what_they_do_in_battle()
    {
        Campaign campaign = Start([new SquadSpec("base:captain"), .. Enumerable.Repeat(new SquadSpec("base:heavy-infantry"), 5)]);
        Army army = campaign.State.Armies[0];
        int strength = campaign.StrengthOf(army.Squads);
        int captain = campaign.WorthLeftOf([army.Squads[0]]);
        Squad[] others = [.. army.Squads.Skip(1)];
        int without = campaign.StrengthOf(others);
        foreach (ArtifactDef artifact in Content.Artifacts.Values)
        {
            campaign.State.Artifacts.Clear();
            campaign.State.Artifacts.Add(new Artifact { Id = artifact.Id, Bearer = army.Squads[0].Id });
            int gain = campaign.StrengthOf(army.Squads) - strength;
            Assert.Equal(artifact.Army is not null || artifact.Bearer is not null, gain > 0);
            Assert.InRange(gain, 0, artifact.Army is null ? captain / 2 : strength / 10);
            Assert.Equal(without, campaign.StrengthOf(others));
        }
    }

    /// <summary>Of each skill the best in the army counts in part, for those whom it helps. What only helps on the way does not count.</summary>
    [Fact]
    public void Skills_count_for_what_they_do_in_battle()
    {
        Campaign campaign = Start([new SquadSpec("base:captain"), new SquadSpec("base:captain"), new SquadSpec("base:heavy-infantry"), new SquadSpec("base:archer")]);
        Army army = campaign.State.Armies[0];
        army.Squads.ForEach(squad => squad.Specialization = null);
        (Squad first, Squad second) = (army.Squads[0], army.Squads[1]);
        int without = campaign.StrengthOf(army.Squads);
        Assert.Equal(campaign.WorthLeftOf(army.Squads) + (2 * Combat.AbilitiesOf(Content.Rules, Content.Units[first.Unit], 1, campaign.AbilitiesOf(first).Sum(ability => ability.Worth))), without);
        foreach (SkillDef skill in Content.Skills.Values)
        {
            Teach([skill.Id], []);
            int gain = campaign.StrengthOf(army.Squads) - without;
            int expected = army.Squads.Where(squad => skill.Shoots is null || skill.Shoots == Content.Units[squad.Unit].Ranged is not null).Sum(squad => GainOf(squad, skill.Army))
                + GainOf(first, skill.Bearer);
            Assert.Equal(expected, gain);
            Assert.Equal(skill.Army is not null || skill.Bearer is not null, gain > 0);
            Assert.InRange(gain, 0, without / 5);

            // Somebody else with the same skill adds only what it does for them alone.
            Teach([skill.Id], [skill.Id]);
            Assert.Equal(skill.Bearer is null ? gain : 2 * gain, campaign.StrengthOf(army.Squads) - without);
            Teach([skill.Id, skill.Id], []);
            Assert.InRange(campaign.StrengthOf(army.Squads) - without, (2 * gain) - army.Squads.Count, (2 * gain) + army.Squads.Count);
        }

        int GainOf(Squad squad, SquadChange? change) =>
            change is null ? 0 : FixedMath.ApplyBasisPoints(
                campaign.WorthLeftOf([squad]), FixedMath.ApplyBasisPoints(Combat.GainFrom(Content.Units[squad.Unit], change), Content.Rules.Pricing.Skills));

        void Teach(string[] one, string[] other)
        {
            first.Skills.Clear();
            first.Skills.AddRange(one);
            second.Skills.Clear();
            second.Skills.AddRange(other);
        }
    }

    /// <summary>
    /// Better weapons and armour, a blessing and what a champion can do add up, each of them once, whoever else is in the army. When the
    /// champion leaves, only what he can do leaves with him.
    /// </summary>
    [Fact]
    public void Gear_and_abilities_count_once_each()
    {
        Campaign campaign = Start([new SquadSpec("base:captain", 3), new SquadSpec("base:heavy-infantry"), new SquadSpec("base:archer", 2)]);
        Army army = campaign.State.Armies[0];
        Squad captain = army.Squads[0];
        Squad[] others = [.. army.Squads.Skip(1)];
        captain.Specialization = null;
        captain.Skills.Clear();
        int abilities = Combat.AbilitiesOf(Content.Rules, Content.Units[captain.Unit], captain.Level, campaign.AbilitiesOf(captain).Sum(ability => ability.Worth));
        Assert.True(abilities > 0);
        Assert.Equal(campaign.WorthLeftOf(army.Squads) + abilities, campaign.StrengthOf(army.Squads));

        Kit kit = new(2, Blessing: 1);
        int gear = 0;
        foreach (Squad squad in others)
        {
            UnitDef unit = Content.Units[squad.Unit];
            squad.Kit = kit;
            gear += FixedMath.ApplyBasisPoints(
                campaign.WorthLeftOf([squad]), GearWorth.GainFrom(Content.Rules, unit, SquadChange.Sum(Content.CraftOf(unit, kit))) + Content.Rules.Equipment.Blessing!.Worth);
        }

        Assert.True(gear > 0);
        Assert.Equal(campaign.WorthLeftOf(army.Squads) + abilities + gear, campaign.StrengthOf(army.Squads));
        Assert.Equal(campaign.StrengthOf(army.Squads), campaign.StrengthWhenRested(army));
        Assert.Equal(campaign.WorthLeftOf(others) + gear, campaign.StrengthOf(others));
    }

    /// <summary>More armour than counts in battle does not count here either.</summary>
    [Fact]
    public void Armour_counts_only_as_far_as_it_helps()
    {
        UnitDef unit = Content.Units.Values.MaxBy(unit => unit.Armour)!;
        int most = Combat.GainFrom(unit, new SquadChange(Armour: Combat.MostArmour - unit.Armour));
        Assert.True(most > 0);
        Assert.Equal(most, Combat.GainFrom(unit, new SquadChange(Armour: Combat.MostArmour)));
        Assert.True(Combat.GainFrom(unit, new SquadChange(Armour: -10)) < 0);
    }

    /// <summary>No artifact of the game makes blows faster, but one of another pack can.</summary>
    [Fact]
    public void Faster_blows_count_like_harder_ones()
    {
        UnitDef unit = Content.Units["base:heavy-infantry"];
        Assert.Equal(500, Combat.GainFrom(unit, new SquadChange(Attack: 1000)));
        Assert.Equal(500, Combat.GainFrom(unit, new SquadChange(Interval: -1000)));
    }

    /// <summary>A lord who casts all spells has lost nothing, so nobody learns from that.</summary>
    [Fact]
    public void Spent_mana_brings_no_experience()
    {
        Campaign campaign = Start([new SquadSpec("base:mage", 3), .. Enumerable.Repeat(new SquadSpec("base:heavy-infantry", 3), 6)]);
        (Army attacker, Army defender) = (campaign.State.Armies[0], campaign.State.Armies[1]);
        Assert.True(campaign.Execute(new MoveArmy(attacker.Id, defender.Position)).IsDone);
        int before = campaign.WorthLeftOf(attacker.Squads);
        int mana = attacker.Squads[0].Mana;
        attacker.Squads.ForEach(squad => squad.Experience = 0);
        Battle battle = campaign.CreatePendingBattle();
        BattleAi.PlayOut(battle);
        BattleResolved resolved = campaign.FinishPendingBattle(battle).Events.OfType<BattleResolved>().Single();
        Assert.Equal(BattleOutcome.AttackerWins, resolved.Outcome);
        Assert.True(attacker.Squads[0].Mana < mana);
        Assert.InRange(before - campaign.WorthLeftOf(attacker.Squads), 0, before / 3);
        Assert.InRange(resolved.DefenderExperience, 0, before - campaign.WorthLeftOf(attacker.Squads));
    }

    /// <summary>Whoever sees an army sees what its champions carry and what they can still cast. Out of sight, nobody knows.</summary>
    [Fact]
    public void A_player_knows_the_strength_of_an_army_only_while_it_is_in_sight()
    {
        Campaign campaign = Start([new SquadSpec("base:captain")]);
        Army rival = campaign.State.Armies[1];
        campaign.State.Artifacts.Clear();
        campaign.State.Artifacts.Add(new Artifact { Id = "base:enchanted-armour", Bearer = rival.Squads[0].Id });
        PlayerView view = campaign.ViewOf(0);
        Assert.Equal(campaign.StrengthOf(rival.Squads), view.StrengthOf(view.FindArmy(rival.Id)!.Squads));

        rival.Position = new GridPoint(28, 28);
        view = campaign.ViewOf(0);
        Assert.Null(view.FindArmy(rival.Id));
        Assert.Empty(view.State.Artifacts);
    }

    private static Campaign Start(IReadOnlyList<SquadSpec> squads) =>
        CampaignTests.Start(CampaignTests.Duel(squads, [new SquadSpec("base:warlord")], distance: 6));
}
