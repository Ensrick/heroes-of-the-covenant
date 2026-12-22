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

    /// <summary>One spell needs no library at all. The others come with the libraries, wherever they stand in the realm.</summary>
    [Fact]
    public void Every_library_teaches_the_casters_of_a_realm_more_spells_of_their_faith()
    {
        Campaign campaign = AtTheGates();
        Site town = campaign.State.Sites[2];
        IReadOnlyList<BuildingDef> way = Content.WayTo(Content.Buildings["base:great-library"]);
        IReadOnlyList<SpellDef> all = Content.SpellsOf("base:order");
        int known = 0;
        for (int built = 0; built <= way.Count; built++)
        {
            town.Buildings.AddRange(built == 0 ? [] : [way[built - 1].Id]);
            Battle battle = campaign.CreatePendingBattle();
            Assert.Equal(all.Where(spell => spell.Building is not { } library || town.Buildings.Contains(library)), battle.Squads[0].Spells);
            Assert.True(battle.Squads[0].Spells.Count > known || Content.Spells.Values.All(spell => spell.Building != way[built - 1].Id));
            known = battle.Squads[0].Spells.Count;

            // Ordinary troops know nothing, and neither do creatures without a faith.
            Assert.All(battle.Squads.Skip(1), squad => Assert.Empty(squad.Spells));
        }

        Assert.Equal(all.Count, known);
        Assert.All(campaign.SpellsOf(0), spell => Assert.Equal("base:order", spell.Faith));
    }

    /// <summary>Faiths differ in what their spells do, not in how many they have or when.</summary>
    [Fact]
    public void All_playable_faiths_have_the_same_number_of_spells_from_every_library()
    {
        string?[] libraries = [null, .. Content.Spells.Values.Select(spell => spell.Building).OfType<string>().Distinct()];
        string[] counts = [.. Content.ReadyMadeFactions().Select(faction => string.Join(
            ' ', libraries.Select(library => Content.Spells.Values.Count(spell => spell.Faith == faction.Faith && spell.Building == library))))];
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

        // A tower lends strength to everyone who casts, and to nobody else. What helps the whole realm counts once, however many towns have it.
        Squad soldiers = campaign.State.Armies[0].Squads[1];
        campaign.State.Sites[2].Buildings.Add(Tower);
        campaign.State.Sites[3].Buildings.Add(Tower);
        CampaignTests.PlayRound(campaign);
        Assert.Equal(Content.Units["base:captain"].Mana + Content.Buildings[Tower].Mana, captain.Mana);
        Assert.Equal(0, soldiers.Mana);
    }

    /// <summary>The first player owns a temple and two towns, and stands before the guards of a camp.</summary>
    private static Campaign AtTheGates()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:captain"), new SquadSpec("base:heavy-infantry")], [new SquadSpec("base:warlord")], distance: 24) with
        {
            Sites =
            [
                new MapSite("temple", "base:temple", "Temple", 16, 12, 0, []),
                new MapSite("camp", "base:bandit-camp", "Camp", 6, 4, 0, [new SquadSpec("base:bandit")]),
                new MapSite("first", "base:capital", "First town", 4, 40, 0, []),
                new MapSite("second", "base:town", "Second town", 16, 40, 0, []),
            ],
        };
        Campaign campaign = map.StartCampaign(Content, seed: 1, humanStart: 0);
        foreach (Site site in (Site[])[campaign.State.Sites[0], campaign.State.Sites[2], campaign.State.Sites[3]])
        {
            site.Owner = 0;
        }
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, new GridPoint(6, 4))).IsDone);
        Assert.NotNull(campaign.State.Pending);
        return campaign;
    }
}
