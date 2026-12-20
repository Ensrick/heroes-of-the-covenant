using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Who knows which spells, and what happens to their mana between battles.</summary>
public class MagicTests
{
    private const string Tower = "base:mages-tower";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    [Fact]
    public void Every_level_of_a_tower_teaches_the_casters_of_a_realm_more_spells_of_their_faith()
    {
        Campaign campaign = AtTheGates();
        Assert.All(campaign.SpellsOf(0), spell => Assert.Equal("base:order", spell.Faith));
        int known = 0;
        for (int level = 0; level <= Content.Buildings[Tower].Levels.Count; level++)
        {
            campaign.State.Sites[0].Buildings[Tower] = level;
            Battle battle = campaign.CreatePendingBattle();
            Assert.Equal(campaign.SpellsOf(0).Where(spell => spell.Magic <= level), battle.Squads[0].Spells);
            Assert.True(battle.Squads[0].Spells.Count > known);
            known = battle.Squads[0].Spells.Count;

            // Ordinary troops know nothing, and neither do creatures without a faith.
            Assert.All(battle.Squads.Skip(1), squad => Assert.Empty(squad.Spells));
        }

        Assert.Equal(campaign.SpellsOf(0).Count, known);
    }

    /// <summary>Faiths differ in what their spells do, not in how many they have or when.</summary>
    [Fact]
    public void All_playable_faiths_have_the_same_number_of_spells_for_every_level_of_magic()
    {
        int most = Content.Buildings[Tower].Levels.Sum(level => level.Magic);
        string[] counts = [.. Content.ReadyMadeFactions().Select(faction => string.Join(
            ' ', Enumerable.Range(0, most + 1).Select(magic => Content.Spells.Values.Count(spell => spell.Faith == faction.Faith && spell.Magic == magic))))];
        Assert.Single(counts.Distinct());
        Assert.DoesNotContain("0", counts[0].Split(' '));
    }

    [Fact]
    public void Mana_lasts_for_all_battles_of_a_turn_and_comes_back_with_the_next_one()
    {
        Campaign campaign = AtTheGates();
        Squad captain = campaign.State.Armies[0].Squads[0];
        Assert.Equal((Content.Units["base:captain"].Mana, captain.Mana), (captain.Mana, campaign.FullMana(0, captain)));

        Battle battle = campaign.CreatePendingBattle();
        Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.Cast(0, battle.Squads.Count - 1))));
        while (!battle.Step().OfType<SpellCast>().Any())
        {
            Assert.False(battle.IsOver);
        }

        BattleAi.PlayOut(battle);
        campaign.FinishPendingBattle(battle);
        Assert.Equal(battle.Squads[0].Mana, captain.Mana);
        Assert.True(captain.Mana < campaign.FullMana(0, captain));

        CampaignTests.PlayRound(campaign);
        Assert.Equal(campaign.FullMana(0, captain), captain.Mana);

        // A tower does not only teach. It also lends strength to everyone who casts, and to nobody else.
        Squad soldiers = campaign.State.Armies[0].Squads[1];
        campaign.State.Sites[0].Buildings[Tower] = 2;
        CampaignTests.PlayRound(campaign);
        Assert.Equal(Content.Units["base:captain"].Mana + (2 * Content.Rules.ManaPerMagic), captain.Mana);
        Assert.Equal(0, soldiers.Mana);
    }

    /// <summary>The first player owns a temple and stands before the guards of a camp.</summary>
    private static Campaign AtTheGates()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain"), new SquadSpec("base:heavy-infantry")], [new SquadSpec("base:warlord")], distance: 12) with
        {
            Sites =
            [
                new MapSite("temple", "base:temple", "Temple", 8, 6, 0, []),
                new MapSite("camp", "base:bandit-camp", "Camp", 3, 2, 0, [new SquadSpec("base:bandit")]),
            ],
        };
        Campaign campaign = map.StartCampaign(Content, seed: 1, humanStart: 0);
        campaign.State.Sites[0].Owner = 0;
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, new GridPoint(3, 2))).IsDone);
        Assert.NotNull(campaign.State.Pending);
        return campaign;
    }
}
