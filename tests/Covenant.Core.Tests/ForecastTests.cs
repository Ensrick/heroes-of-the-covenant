using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Tests;

/// <summary>What captains expect of a battle that they play ahead.</summary>
public class ForecastTests
{
    private const int Battles = 9;

    private static readonly UnitDef Troops = BattleTests.Unit("troops", 4, 1100, 25, 200, 1250);
    private static readonly SpellDef Fire = new("test:fire", "Fire", [], "test:element", 10, 1000, 6000, SpellTarget.Foe, Damage: 100);

    [Fact]
    public void Whoever_is_far_stronger_expects_to_win_without_losses()
    {
        Encounter encounter = Between(6, 1);
        Forecast ours = encounter.Foresee(Battle.Attacker, lord: 0, seed: 1, Battles);
        Assert.Equal((Outlook.Victory, Battles, 0), (ours.Outlook, ours.Won, ours.Lost));
        Assert.Equal((6, 600, 0), (ours.Squads, ours.Left, ours.LordFalls));
        Assert.InRange(ours.Strength, 8000, FixedMath.Whole);

        Forecast theirs = encounter.Foresee(Battle.Defender, lord: 100, seed: 1, Battles);
        Assert.Equal(new Forecast(Battles, 0, Battles, Squads: 1, Left: 0, Strength: 0, LordFalls: Battles, default, default), theirs);
        Assert.Equal(Outlook.Defeat, theirs.Outlook);
    }

    [Fact]
    public void Nobody_is_sure_of_a_battle_between_equals()
    {
        Forecast forecast = Between(4, 4).Foresee(Battle.Attacker, lord: null, seed: 1, 90);
        Assert.Equal(Outlook.Open, forecast.Outlook);
        Assert.Equal(0, forecast.LordFalls);
    }

    /// <summary>Otherwise the signs on the map would change although nothing has happened.</summary>
    [Fact]
    public void Captains_who_think_again_say_the_same()
    {
        Encounter encounter = Between(3, 3);
        Assert.Equal(encounter.Foresee(Battle.Attacker, null, seed: 5, Battles), encounter.Foresee(Battle.Attacker, null, seed: 5, Battles));
        Assert.NotEqual(Played(seed: 5), Played(seed: 6));

        ulong Played(ulong seed)
        {
            Battle battle = encounter.Begin(seed, 0);
            BattleAi.PlayOut(battle);
            return battle.Hash();
        }
    }

    /// <summary>One battle in three has to be reckoned with, and only what happens every time counts as certain.</summary>
    [Theory]
    [InlineData(9, 0, Outlook.Victory)]
    [InlineData(8, 1, Outlook.LikelyVictory)]
    [InlineData(7, 2, Outlook.LikelyVictory)]
    [InlineData(6, 3, Outlook.Open)]
    [InlineData(3, 6, Outlook.Open)]
    [InlineData(2, 7, Outlook.LikelyDefeat)]
    [InlineData(0, 9, Outlook.Defeat)]
    [InlineData(0, 0, Outlook.Open)]
    public void An_outlook_is_as_sure_as_the_battles_were(int won, int lost, Outlook outlook) =>
        Assert.Equal(outlook, new Forecast(9, won, lost, 1, 0, 0, 0, default, default).Outlook);

    /// <summary>Nobody waits for seconds until the captains have weighed up a battle of two hundred squads.</summary>
    [Theory]
    [InlineData(2, 9)]
    [InlineData(60, 9)]
    [InlineData(61, 5)]
    [InlineData(200, 3)]
    [InlineData(5000, 3)]
    public void Large_battles_are_played_ahead_less_often(int squads, int battles) => Assert.Equal(battles, Forecast.BattlesFor(squads));

    /// <summary>An average of victories and defeats would be true of neither. The worst and the best of these ends are there as well, because nobody can be sure of the average.</summary>
    [Fact]
    public void What_is_left_is_that_of_the_most_common_end()
    {
        Ending victory = new(1, Squads: 5, Left: 4, Strength: 6000, HasLordFallen: false);
        Ending defeat = new(-1, Squads: 5, Left: 0, Strength: 0, HasLordFallen: true);
        Assert.Equal(new Forecast(3, 2, 1, 5, Left: 350, Strength: 5500, LordFalls: 1, new Span(3, 4), new Span(5000, 6000)), Forecast.Of([victory, victory with { Left = 3, Strength = 5000 }, defeat]));
        Assert.Equal(new Forecast(3, 1, 2, 5, Left: 0, Strength: 0, LordFalls: 2, default, default), Forecast.Of([victory, defeat, defeat]));
    }

    /// <summary>Whoever leaves the field is only there afterwards if their side has won, or if they have somewhere to go.</summary>
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Whoever_retreats_is_only_left_if_they_can_flee(bool canFlee, int left)
    {
        SquadSetup[] fleeing = [.. Setups(1, 0).Select(squad => squad with { CanFlee = canFlee })];
        Encounter encounter = new(BattleTests.Rules, fleeing, Setups(1, 100));
        Battle battle = encounter.Begin(seed: 1, number: 0);
        battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.Retreat));
        BattleAi.PlayOut(battle);
        Assert.Equal(new Ending(-1, 1, left, left * FixedMath.Whole, HasLordFallen: !canFlee), encounter.EndingOf(battle, Battle.Attacker, lord: 0));
        Assert.Equal(new Ending(1, 1, 1, FixedMath.Whole, HasLordFallen: false), encounter.EndingOf(battle, Battle.Defender, lord: 0));
    }

    /// <summary>Whoever remembers a forecast under this number would tell something wrong if two different battles shared it.</summary>
    [Fact]
    public void Everything_that_can_change_a_battle_changes_its_number()
    {
        SquadSetup squad = Setups(1, 0)[0];
        SquadSetup[] others =
        [
            squad,
            squad with { SquadId = 7 },
            squad with { Unit = Troops with { Id = "test:other" } },
            squad with { Level = 2 },
            squad with { FigureHealth = [1100, 1100, 1100] },
            squad with { FigureHealth = [1100, 1100, 1100, 1099] },
            squad with { Mana = 5 },
            squad with { Spells = [Fire] },
            squad with { Changes = [new SquadChange(Armour: 1)] },
            squad with { Changes = [new SquadChange(Attack: 1)] },
            squad with { Changes = [new SquadChange(Blows: 1)] },
            squad with { Changes = [new SquadChange(Shots: 1)] },
            squad with { Changes = [new SquadChange(Aim: 1)] },
            squad with { Changes = [new SquadChange(Supply: 1)] },
            squad with { Resistance = new Dictionary<string, int> { ["test:element"] = 1 } },
            squad with { Magic = new StrikingMagic(new Dictionary<string, int> { ["test:element"] = 1 }, new Dictionary<string, int>()) },
            squad with { Magic = new StrikingMagic(new Dictionary<string, int>(), new Dictionary<string, int> { ["test:element"] = 1 }) },
            squad with { CanFlee = true },
            squad with { Abilities = [new AbilityDef("test:cheer", "Cheer", [], AbilityKind.Battle)] },
        ];
        SquadSetup[] enemy = Setups(1, 100);
        ulong[] hashes =
        [
            .. others.Select(other => new Encounter(BattleTests.Rules, [other], enemy).Hash()),
            new Encounter(BattleTests.Rules, enemy, [squad]).Hash(),
            new Encounter(BattleTests.Rules, [squad, .. enemy], []).Hash(),
            new Encounter(BattleTests.Rules, [squad], enemy, FieldLayout.Corners).Hash(),
            new Encounter(BattleTests.Rules, [squad], enemy, slots: 4).Hash(),
            new Encounter(BattleTests.Rules, [squad], enemy, slots: 6).Hash(),
        ];
        Assert.Equal(hashes.Length, hashes.Distinct().Count());
        Assert.Equal(new Encounter(BattleTests.Rules, Setups(2, 0), enemy).Hash(), new Encounter(BattleTests.Rules, Setups(2, 0), Setups(1, 100)).Hash());

        // Whoever adds something to a squad has to add it to the number as well.
        Assert.Equal(11, typeof(SquadSetup).GetProperties().Length);
        Assert.Equal(9, typeof(SquadChange).GetProperties().Length);
    }

    private static Encounter Between(int attackers, int defenders) => new(BattleTests.Rules, Setups(attackers, 0), Setups(defenders, 100));

    private static SquadSetup[] Setups(int squads, int firstId) =>
        [.. BattleTests.Setups([.. Enumerable.Repeat(Troops, squads)]).Select(squad => squad with { SquadId = firstId + squad.SquadId })];
}
