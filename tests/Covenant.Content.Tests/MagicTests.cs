using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Who knows which spells, and what happens to their mana between battles.</summary>
public class MagicTests
{
    private const string Tower = "base:mages-tower";

    private static readonly GameContent Content = TestContent.WithoutSkills;

    /// <summary>One spell needs no library at all. The others come with the libraries that have taught somebody, see <see cref="TownLibraryTests"/> for which those are.</summary>
    [Fact]
    public void Every_library_teaches_those_who_cast_more_spells_of_their_faith()
    {
        Campaign campaign = AtTheGates();
        Squad mage = campaign.State.Armies[0].Squads[0];
        IReadOnlyList<BuildingDef> way = Content.NeededFor(Content.Buildings["base:great-library"], []);
        IReadOnlyList<SpellDef> all = Content.SpellsOf("base:order");
        int known = 0;
        for (int built = 0; built <= way.Count; built++)
        {
            mage.Taught.AddRange(built == 0 ? [] : [way[built - 1].Id]);
            Battle battle = campaign.CreatePendingBattle();
            Assert.Equal(all.Where(spell => spell.Building is not { } library || mage.Taught.Contains(library)), battle.Squads[0].Spells);
            Assert.True(battle.Squads[0].Spells.Count > known || Content.Spells.Values.All(spell => spell.Building != way[built - 1].Id));
            known = battle.Squads[0].Spells.Count;

            // Ordinary troops know nothing, and neither do creatures without a faith.
            Assert.All(battle.Squads.Skip(1), squad => Assert.Empty(squad.Spells));
        }

        Assert.Equal(all.Count, known);
        Assert.All(campaign.SpellsOf(0, mage), spell => Assert.Contains("base:order", spell.Faiths));
    }

    /// <summary>Faiths differ in what their spells do, not in how many they have or when.</summary>
    [Fact]
    public void All_faiths_have_the_same_number_of_spells_from_every_library()
    {
        string?[] libraries = [null, .. Content.Spells.Values.Select(spell => spell.Building).OfType<string>().Distinct()];
        string[] counts = [.. Content.Faiths.Keys.Select(faith => string.Join(
            ' ', libraries.Select(library => Content.SpellsOf(faith).Count(spell => spell.Building == library))))];
        Assert.Single(counts.Distinct());
        Assert.DoesNotContain("0", counts[0].Split(' '));
    }

    /// <summary>A blend is a faith of its own, neither a copy of another one nor only one of its elements.</summary>
    [Fact]
    public void No_two_faiths_know_the_same_spells_and_a_blend_has_some_of_both_elements()
    {
        Assert.Equal(Content.Faiths.Count, Content.Faiths.Keys.Select(faith => string.Join(' ', Content.SpellsOf(faith).Select(spell => spell.Id))).Distinct().Count());
        Assert.All(Content.Faiths.Values, faith => Assert.Equal(
            faith.Elements.Distinct().Order(StringComparer.Ordinal), Content.SpellsOf(faith.Id).Select(spell => spell.Element).Distinct().Order(StringComparer.Ordinal)));
    }

    /// <summary>Only the first and the last spells of Order and Chaos are alike, because nobody has decided yet what they do instead.</summary>
    [Fact]
    public void No_spell_is_another_one_with_a_new_name()
    {
        SpellDef[] spells = [.. Content.Spells.Values.OrderBy(spell => spell.Id, StringComparer.Ordinal)];
        string[] twins = [.. spells.SelectMany((one, index) => spells.Skip(index + 1).Where(other => AreAlike(one, other)).Select(other => $"{one.Id} {other.Id}"))];
        Assert.Equal(["base:judgement base:ruin", "base:smite base:wild-bolt"], twins);
    }

    /// <summary>Some speed and some damage is always left. A spell that takes more of it than that would do less than the player reads.</summary>
    [Fact]
    public void A_spell_by_itself_changes_speed_and_damage_as_much_as_it_says()
    {
        // Neither a culture nor a race changes a mage, so nothing adds to what the spell does.
        BattleSquad mage = AtTheGates().CreatePendingBattle().Squads[0];
        Assert.All(Content.Spells.Values.Select(spell => spell.Change).OfType<SquadChange>(), change =>
        {
            SquadChange effect = mage.EffectOf(change);
            Assert.Equal((change.Speed, change.Attack), (effect.Speed, effect.Attack));
        });
    }

    /// <summary>What the computer never casts would be worth nothing in its hands, and in an automatic battle.</summary>
    [Fact]
    public void The_computer_casts_every_spell()
    {
        UnitDef[] troops = [.. Content.Units.Values.Where(unit => unit.Conventional && unit.Race == "base:human").OrderBy(unit => unit.Id, StringComparer.Ordinal)];
        Assert.All(Content.Spells.Values, spell => Assert.NotEmpty(
            Appraiser.WorthOfMana(Content.Rules, Content.Units["base:captain"] with { Mana = spell.Mana }, [spell], troops, battles: 4, edge: 1000, seed: 1).Casts));
    }

    [Fact]
    public void Mana_lasts_for_all_battles_of_a_turn_and_comes_back_with_the_next_one()
    {
        Campaign campaign = AtTheGates();
        Squad mage = campaign.State.Armies[0].Squads[0];
        Assert.Equal((Content.Units["base:mage"].Mana, mage.Mana), (mage.Mana, campaign.FullMana(0, mage)));

        Battle battle = campaign.CreatePendingBattle();
        Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.Cast(0, battle.Squads.Count - 1))));
        while (!battle.Step().OfType<SpellCast>().Any())
        {
            Assert.False(battle.IsOver);
        }

        BattleAi.PlayOut(battle);
        campaign.FinishPendingBattle(battle);
        Assert.Equal(battle.Squads[0].Mana, mage.Mana);
        Assert.True(mage.Mana < campaign.FullMana(0, mage));

        CampaignTests.PlayRound(campaign);
        Assert.Equal(campaign.FullMana(0, mage), mage.Mana);

        // A tower lends strength to everyone who casts and comes from its town, and to nobody else. That of another town adds nothing.
        Squad soldiers = campaign.State.Armies[0].Squads[1];
        campaign.State.Sites[2].Buildings.Add(Tower);
        campaign.State.Sites[3].Buildings.Add(Tower);
        CampaignTests.PlayRound(campaign);
        Assert.Equal(Content.Units["base:mage"].Mana, mage.Mana);
        mage.HomeTown = campaign.State.Sites[2].Id;
        CampaignTests.PlayRound(campaign);
        Assert.Equal(Content.Units["base:mage"].Mana + Content.Buildings[Tower].Mana, mage.Mana);
        Assert.Equal(0, soldiers.Mana);
    }

    /// <summary>Whether two spells do the same things to the same side, and differ by more than a quarter in one number at most.</summary>
    private static bool AreAlike(SpellDef one, SpellDef other)
    {
        (int First, int Second)[] pairs = [.. Numbers(one).Zip(Numbers(other))];
        return one.Target == other.Target && pairs.All(pair => pair.First == 0 == (pair.Second == 0))
            && pairs.Count(pair => Math.Abs(pair.First - pair.Second) * 4 > Math.Max(Math.Abs(pair.First), Math.Abs(pair.Second))) <= 1;
    }

    private static int[] Numbers(SpellDef spell) =>
    [
        spell.CastMs, spell.Range, spell.Radius, spell.Damage, spell.Healing, spell.DurationMs, spell.Change?.Speed ?? 0, spell.Change?.Attack ?? 0, spell.Change?.Armour ?? 0,
    ];

    /// <summary>The first player owns a temple and two towns, and stands before the guards of a camp.</summary>
    private static Campaign AtTheGates()
    {
        MapFile map = CampaignTests.Duel([new SquadSpec("base:mage"), new SquadSpec("base:heavy-infantry")], [new SquadSpec("base:warlord")], distance: 24) with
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
