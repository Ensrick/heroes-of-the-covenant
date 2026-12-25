using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>What mana is left when the next turn begins heals the wounded of the army.</summary>
public sealed class TendingTests
{
    private const string Healer = "base:mage";
    private const string Troops = "base:light-infantry";

    /// <summary>Nobody heals by themselves here, so that only the mana counts.</summary>
    private static readonly GameContent Content = Restless(TestContent.WithoutSkills);

    private static int PerMana => Content.Abilities.Values.Single(ability => ability.Tends > 0).Tends;

    [Fact]
    public void Mana_that_is_left_heals_whoever_has_the_smallest_part_of_their_health()
    {
        (Campaign campaign, Army army) = Start(Healer, Troops, "base:heavy-infantry");
        Squad mage = army.Squads[0];
        (List<int> first, List<int> second) = (army.Squads[1].FigureHealth, army.Squads[2].FigureHealth);
        (int light, int heavy) = (first[0], second[0]);
        first[3] = light / 2;
        second[2] = heavy / 10;
        second[3] = heavy * 9 / 10;

        // Enough for the one who has a tenth left, and for some of the one who has half. Fallen ones do not come back.
        first.RemoveAt(first.Count - 1);
        int left = first.Count;
        mage.Mana = ((heavy - (heavy / 10)) / PerMana) + 4;
        int health = campaign.TendingOf(mage);
        Assert.Equal(mage.Mana * PerMana, health);
        CampaignTests.PlayRound(campaign);
        Assert.Equal(heavy, second[2]);
        Assert.Equal((light / 2) + health - (heavy - (heavy / 10)), first[3]);
        Assert.Equal((heavy * 9 / 10, left), (second[3], first.Count));
        Assert.Equal(Content.Units[Healer].Mana, mage.Mana);
    }

    [Fact]
    public void Nobody_gets_more_than_full_health_and_nobody_else_heals_like_that()
    {
        (Campaign campaign, Army army) = Start(Healer, Troops);
        int full = army.Squads[1].FigureHealth[0];
        army.Squads[1].FigureHealth[0] = full - 1;
        army.Squads[1].FigureHealth[1] = 1;
        CampaignTests.PlayRound(campaign);
        Assert.All(army.Squads[1].FigureHealth, health => Assert.Equal(full, health));

        (campaign, army) = Start("base:warrior", Troops);
        army.Squads[1].FigureHealth[1] = 1;
        CampaignTests.PlayRound(campaign);
        Assert.Equal((0, 1), (campaign.TendingOf(army.Squads[0]), army.Squads[1].FigureHealth[1]));
    }

    /// <summary>It is like a spell that heals: whoever knows more gets more out of the same mana.</summary>
    [Fact]
    public void It_grows_with_the_level_and_every_healer_gives_their_own_mana()
    {
        (Campaign campaign, Army army) = Start(Healer, Healer, Troops);
        (Squad first, Squad second) = (army.Squads[0], army.Squads[1]);
        first.Level = 5;
        first.Mana = second.Mana = 8;
        UnitDef mage = Content.Units[Healer];
        int grown = Combat.AtLevel(Content.Rules, mage, 8 * PerMana, 5);
        Assert.True(grown > 8 * PerMana);
        Assert.Equal((grown, 8 * PerMana), (campaign.TendingOf(first), campaign.TendingOf(second)));
        army.Squads[2].FigureHealth[1] = 1;
        CampaignTests.PlayRound(campaign);
        Assert.Equal(1 + grown + (8 * PerMana), army.Squads[2].FigureHealth[1]);
    }

    /// <summary>
    /// Whoever was only injured in a battle has a single point of health left, so the mages begin with them. That raises nobody: not the
    /// others of their squad, and no champion who is dead.
    /// </summary>
    [Fact]
    public void Whoever_was_injured_is_tended_first_and_nobody_is_raised()
    {
        (Campaign campaign, Army army) = Start(Healer, "base:warrior", Troops);
        (Squad mage, Squad warrior, Squad injured) = (army.Squads[0], army.Squads[1], army.Squads[2]);
        (int full, int light) = (warrior.FigureHealth[0], injured.FigureHealth[0]);
        warrior.FigureHealth[0] = full / 2;
        injured.FigureHealth.Clear();
        injured.FigureHealth.Add(1);
        Squad dead = Squad.Fresh(Content, campaign.State.TakeId(), "base:warrior", level: 1);
        dead.FigureHealth.Clear();
        campaign.State.Players[0].Fallen.Add(new FallenHero(1, dead));

        // Enough for the injured, and four points more.
        mage.Mana = ((light - 1 + PerMana - 1) / PerMana) + 4;
        int left = campaign.TendingOf(mage) - (light - 1);
        CampaignTests.PlayRound(campaign);
        Assert.Equal([light], injured.FigureHealth);
        Assert.Equal([(full / 2) + left], warrior.FigureHealth);
        Assert.Empty(dead.FigureHealth);
        Assert.Equal([dead], campaign.State.Players[0].Fallen.Select(fallen => fallen.Hero));
    }

    /// <summary>Like all other healing. In the first turn everybody is rested anyway.</summary>
    [Fact]
    public void Nobody_is_tended_without_pay()
    {
        (Campaign campaign, Army army) = Start(Healer, Troops);
        campaign.State.Players[0].Gold = 0;
        army.Squads[1].FigureHealth[0] = 1;
        CampaignTests.PlayRound(campaign);
        Assert.Equal(1, army.Squads[1].FigureHealth[0]);
        campaign.State.Players[0].Gold = 10_000;
        CampaignTests.PlayRound(campaign);
        Assert.True(army.Squads[1].FigureHealth[0] > 1);
    }

    private static GameContent Restless(GameContent content) => content with { Rules = content.Rules with { HealingPerTurn = 0 } };

    private static (Campaign Campaign, Army Army) Start(params string[] units)
    {
        Campaign campaign = CampaignTests.Duel([.. units.Select(unit => new SquadSpec(unit))], [new SquadSpec("base:goblin")], distance: 24).StartCampaign(Content, seed: 1, humanStart: 0);
        campaign.State.Players[0].Gold = 10_000;
        return (campaign, campaign.State.Armies[0]);
    }
}
