using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Tests;

/// <summary>What enchanted weapons do in a battle. All dice are taken out, so that every number can be followed.</summary>
public class MagicTests
{
    private const string Order = "test:order";
    private const string Life = "test:life";

    private static readonly GameRules Rules = BattleTests.Rules with
    {
        RollMinimum = FixedMath.Whole,
        RollMaximum = FixedMath.Whole,
        CriticalChance = 0,
        Poise = BattleTests.Rules.Poise with { Roll = 0 },
    };

    private static readonly UnitDef Fighters = BattleTests.Unit("fighters", 4, 1000, 0, 1000, 1200);
    private static readonly UnitDef Archers = BattleTests.Archers with { Ranged = new RangedDef(1000, 2000, 8000, 200, 14000, 8000) };

    /// <summary>A target that stands still, hardly ever strikes, and lasts.</summary>
    private static readonly UnitDef Wall = BattleTests.Unit("wall", 1, 100_000, 0, 10, 60_000) with { Speed = 0 };

    /// <summary>It is part of the blow: armour helps against all of it, and resistance to an element against the part of that element.</summary>
    [Theory]
    [InlineData(0, 0, 0, 0, 0, 1000)]
    [InlineData(200, 200, 0, 0, 0, 1040)]
    [InlineData(400, 0, 0, 0, 0, 1040)]
    [InlineData(400, 0, 0, 0, 100, 520)]
    [InlineData(400, 0, -2000, 0, 0, 1048)]
    [InlineData(400, 0, 8000, 0, 0, 1008)]
    [InlineData(200, 200, -2000, 2000, 0, 1040)]
    [InlineData(200, 200, -1000, 0, 0, 1042)]
    [InlineData(200, 200, 0, 8000, 100, 512)]
    public void Weapons_do_damage_of_their_elements_on_top(int order, int life, int resistsOrder, int resistsLife, int armour, int damage)
    {
        Dictionary<string, int> magic = new() { [Order] = order, [Life] = life };
        Dictionary<string, int> resistance = new() { [Order] = resistsOrder, [Life] = resistsLife, ["test:other"] = 8000 };
        UnitDef wall = Wall with { Armour = armour };
        Assert.Equal(damage, FirstHit(HitKind.Blow, Fighters, wall, magic, resistance).Damage);
        Assert.Equal(damage, FirstHit(HitKind.Shot, Archers, wall, magic, resistance).Damage);
    }

    /// <summary>What is in the bow says nothing about the sword at the side of an archer, and the other way round.</summary>
    [Theory]
    [InlineData(HitKind.Blow, 400, 0, 1040)]
    [InlineData(HitKind.Blow, 0, 400, 1000)]
    [InlineData(HitKind.Shot, 400, 0, 1000)]
    [InlineData(HitKind.Shot, 0, 400, 1040)]
    public void Blows_and_shots_have_their_own(HitKind kind, int blows, int shots, int damage)
    {
        SquadSetup squad = Assert.Single(BattleTests.Setups([kind == HitKind.Blow ? Fighters : Archers])) with
        {
            Magic = new StrikingMagic(new Dictionary<string, int> { [Order] = blows }, new Dictionary<string, int> { [Order] = shots }),
        };
        Battle battle = new(Rules, BattleTests.Open(), [squad], [.. BattleTests.Setups([Wall]).Select(setup => setup with { SquadId = 1 })], new Rng(1));
        Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1))));
        Assert.Equal((blows, shots), (battle.Squads[0].MagicAgainst(battle.Squads[1], shoots: false), battle.Squads[0].MagicAgainst(battle.Squads[1], shoots: true)));
        Assert.Equal(damage, FirstHit(battle, kind).Damage);
    }

    /// <summary>The horse is not enchanted, but the spear is that waits for it.</summary>
    [Fact]
    public void A_charge_gains_nothing_and_whoever_stops_it_does()
    {
        Dictionary<string, int> magic = new() { [Order] = 1200 };
        Assert.Equal(Hit(HitKind.Impact, null, null), Hit(HitKind.Impact, magic, null));
        (int plain, int enchanted) = (Hit(HitKind.Spear, null, null), Hit(HitKind.Spear, null, magic));
        Assert.InRange(enchanted, (plain * 112 / 100) - 1, (plain * 112 / 100) + 1);

        static int Hit(HitKind kind, IReadOnlyDictionary<string, int>? ofRiders, IReadOnlyDictionary<string, int>? ofSpears)
        {
            for (ulong seed = 1; seed < 50; seed++)
            {
                Battle battle = new(Rules, BattleTests.Open(), With(BattleTests.Riders, ofRiders), With(BattleTests.Spears, ofSpears), new Rng(seed));
                Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1))));
                while (!battle.IsOver)
                {
                    if (battle.Step().OfType<FigureHit>().FirstOrDefault(hit => hit.Kind == kind) is { } hit)
                    {
                        return hit.Damage;
                    }
                }
            }

            throw new InvalidOperationException($"Nobody was hit by {kind}.");
        }
    }

    /// <summary>Captains choose by it whom to strike and whom a spell helps most.</summary>
    [Fact]
    public void The_damage_per_second_counts_the_magic()
    {
        Assert.Equal(DamagePerSecond(null) * 104 / 100, DamagePerSecond(new Dictionary<string, int> { [Order] = 400 }));

        static long DamagePerSecond(IReadOnlyDictionary<string, int>? magic)
        {
            Battle battle = Start(Fighters, Wall, magic);
            while (!battle.Step().OfType<FigureHit>().Any())
            {
            }

            return battle.DamagePerSecond(battle.Squads[0].Figures[0]);
        }
    }

    /// <summary>Between plain weapons everything goes on as if there were no magic, to the last roll of the dice.</summary>
    [Fact]
    public void Plain_weapons_fight_the_same_battle_as_ever()
    {
        ulong plain = Fight(null);
        Assert.Equal(plain, Fight(new Dictionary<string, int>()));
        Assert.Equal(plain, Fight(new Dictionary<string, int> { [Order] = 0 }));
        Assert.NotEqual(plain, Fight(new Dictionary<string, int> { [Order] = 400 }));

        static ulong Fight(IReadOnlyDictionary<string, int>? magic)
        {
            Battle battle = new(BattleTests.Rules, BattleTests.Open(), With(BattleTests.Riders, magic), With(BattleTests.Spears, magic), new Rng(3));
            BattleAi.PlayOut(battle);
            return battle.Hash();
        }
    }

    private static FigureHit FirstHit(HitKind kind, UnitDef unit, UnitDef target, IReadOnlyDictionary<string, int> magic, IReadOnlyDictionary<string, int> resistance)
    {
        return FirstHit(Start(unit, target, magic, resistance), kind);
    }

    private static FigureHit FirstHit(Battle battle, HitKind kind)
    {
        while (true)
        {
            if (battle.Step().OfType<FigureHit>().FirstOrDefault(hit => hit.Kind == kind && hit.Figure == battle.Squads[1].Figures[0].Id) is { } hit)
            {
                return hit;
            }
        }
    }

    private static Battle Start(UnitDef unit, UnitDef target, IReadOnlyDictionary<string, int>? magic, IReadOnlyDictionary<string, int>? resistance = null)
    {
        Battle battle = new(Rules, BattleTests.Open(), With(unit, magic), [.. BattleTests.Setups([target]).Select(setup => setup with { SquadId = 1, Resistance = resistance })], new Rng(1));
        Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1))));
        return battle;
    }

    private static List<SquadSetup> With(UnitDef unit, IReadOnlyDictionary<string, int>? magic) => [.. BattleTests.Setups([unit]).Select(setup => setup with { Magic = magic is null ? null : new StrikingMagic(magic, magic) })];
}
