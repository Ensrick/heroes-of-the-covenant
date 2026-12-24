using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content.Tests;

/// <summary>What better things are worth to whom. The page about equipment has the same numbers, in percent of the price of a squad.</summary>
public sealed class GearWorthTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    private static readonly IReadOnlyDictionary<GearKind, SquadChange> Steps = new Dictionary<GearKind, SquadChange>
    {
        [GearKind.Weapon] = new(Blows: 1500),
        [GearKind.Armour] = new(Armour: 10),
        [GearKind.Bow] = new(Range: 1000, Aim: 800),
        [GearKind.Arrows] = new(Shots: 1500, Supply: 2500),
    };

    /// <summary>For +1, +2 and +3 of one kind alone, in basis points.</summary>
    [Theory]
    [InlineData("base:light-infantry", GearKind.Weapon, 720, 1400, 2040)]
    [InlineData("base:light-infantry", GearKind.Armour, 470, 910, 1340)]
    [InlineData("base:skirmisher", GearKind.Weapon, 690, 1340, 1950)]
    [InlineData("base:skirmisher", GearKind.Bow, 50, 100, 150)]
    [InlineData("base:skirmisher", GearKind.Arrows, 90, 180, 280)]
    [InlineData("base:heavy-infantry", GearKind.Weapon, 720, 1400, 2040)]
    [InlineData("base:heavy-infantry", GearKind.Armour, 310, 610, 900)]
    [InlineData("base:light-cavalry", GearKind.Weapon, 620, 1210, 1770)]
    [InlineData("base:mounted-archer", GearKind.Weapon, 80, 150, 230)]
    [InlineData("base:mounted-archer", GearKind.Bow, 450, 890, 1300)]
    [InlineData("base:mounted-archer", GearKind.Arrows, 550, 1070, 1570)]
    [InlineData("base:heavy-cavalry", GearKind.Weapon, 550, 1080, 1580)]
    [InlineData("base:heavy-cavalry", GearKind.Armour, 320, 630, 920)]
    [InlineData("base:archer", GearKind.Weapon, 190, 370, 550)]
    [InlineData("base:archer", GearKind.Armour, 490, 950, 1400)]
    [InlineData("base:archer", GearKind.Bow, 430, 850, 1250)]
    [InlineData("base:archer", GearKind.Arrows, 550, 1070, 1570)]
    [InlineData("base:armoured-archer", GearKind.Weapon, 370, 720, 1070)]
    [InlineData("base:armoured-archer", GearKind.Bow, 290, 570, 850)]
    [InlineData("base:armoured-archer", GearKind.Arrows, 370, 720, 1070)]
    [InlineData("base:ranger", GearKind.Bow, 380, 510, 550)]
    [InlineData("base:ranger", GearKind.Arrows, 550, 1070, 1570)]
    public void Every_kind_is_worth_as_much_as_it_helps(string unit, GearKind kind, params int[] expected)
    {
        for (int steps = 1; steps <= expected.Length; steps++)
        {
            int gain = GearWorth.GainFrom(Content.Rules, Content.Units[unit], SquadChange.Sum(Enumerable.Repeat(Steps[kind], steps)));
            Assert.InRange(gain, expected[steps - 1] - 10, expected[steps - 1] + 10);
        }
    }

    /// <summary>Nobody who only fights hand to hand has any use for bows and arrows, and better things never make anybody worse.</summary>
    [Fact]
    public void Only_whoever_shoots_gets_anything_out_of_bows_and_arrows()
    {
        foreach (UnitDef unit in Content.Units.Values.Where(unit => unit.Arms is not null))
        {
            Assert.All(Steps, step =>
            {
                int gain = GearWorth.GainFrom(Content.Rules, unit, step.Value);
                Assert.True(GameContent.Uses(unit, step.Key) ? gain > 0 : gain == 0, $"{unit.Id}: {step.Key} is worth {gain}.");
            });
        }
    }

    /// <summary>The nearer an army comes to the limit of armour or of aim, the less there is to gain.</summary>
    [Fact]
    public void What_goes_beyond_a_limit_is_worth_nothing()
    {
        UnitDef heavy = Content.Units["base:heavy-infantry"];
        UnitDef ranger = Content.Units["base:ranger"];
        Assert.Equal(GainFrom(heavy, new(Armour: Combat.MostArmour - heavy.Armour)), GainFrom(heavy, new(Armour: 1000)));
        Assert.Equal(GainFrom(ranger, new(Aim: FixedMath.Whole - ranger.Ranged!.Accuracy)), GainFrom(ranger, new(Aim: 9000)));

        // With arrows until the end of a battle nobody needs any more of them.
        Assert.Equal(0, GainFrom(ranger, new(Supply: 5000)));
        Assert.True(GainFrom(Content.Units["base:skirmisher"], new(Supply: 5000)) > 0);
    }

    /// <summary>For whatever betters everything alike, the older and simpler estimate says nearly the same.</summary>
    [Theory]
    [InlineData(1, 5)]
    [InlineData(3, 40)]
    public void It_agrees_with_what_everything_together_is_worth(int steps, int most)
    {
        SquadChange change = SquadChange.Sum(Enumerable.Repeat(new SquadChange(Attack: 500, Armour: 5), steps));
        foreach (UnitDef unit in Content.Units.Values.Where(unit => unit.Arms is not null))
        {
            Assert.InRange(GainFrom(unit, change), Combat.GainFrom(unit, change) - most, Combat.GainFrom(unit, change));
        }
    }

    private static int GainFrom(UnitDef unit, SquadChange change) => GearWorth.GainFrom(Content.Rules, unit, change);
}
