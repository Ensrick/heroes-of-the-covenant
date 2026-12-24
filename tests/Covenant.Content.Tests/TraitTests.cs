using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>What the cards of recruits say about them, before any number. Nobody writes it down, it comes from their numbers.</summary>
public class TraitTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    /// <summary>These only make sense behind another one.</summary>
    private static readonly UnitTrait[] NeverFirst = [UnitTrait.WeakHandToHand, UnitTrait.HardToSee, UnitTrait.Slow, UnitTrait.HeavyArmour, UnitTrait.StopsRiders, UnitTrait.StrongAgainst, UnitTrait.OftenCritical, UnitTrait.BreaksOut];

    [Theory]
    [InlineData("base:archer", UnitTrait.ShootsFar, UnitTrait.WeakHandToHand)]
    [InlineData("base:mounted-archer", UnitTrait.Shoots, UnitTrait.Fast)]
    [InlineData("base:skirmisher", UnitTrait.FewShots)]
    [InlineData("base:light-infantry", UnitTrait.HoldsTheLine, UnitTrait.StopsRiders)]
    [InlineData("base:heavy-infantry", UnitTrait.Tough, UnitTrait.StrongAgainst)]
    [InlineData("base:light-cavalry", UnitTrait.Charges, UnitTrait.StrongAgainst)]
    [InlineData("base:heavy-cavalry", UnitTrait.ChargesHard, UnitTrait.HeavyArmour)]
    [InlineData("base:walking-tree", UnitTrait.HitsSeveral, UnitTrait.BreaksOut, UnitTrait.Slow)]
    [InlineData("base:giant", UnitTrait.HitsSeveral, UnitTrait.BreaksOut)]
    [InlineData("base:warrior", UnitTrait.HitsHard, UnitTrait.HeavyArmour)]
    [InlineData("base:rogue", UnitTrait.ShootsFar, UnitTrait.OftenCritical)]
    [InlineData("base:mage", UnitTrait.Spells, UnitTrait.WeakHandToHand)]
    [InlineData("base:ranger", UnitTrait.ShootsVeryFar, UnitTrait.HardToSee)]
    public void A_unit_says_first_what_it_is_there_for(string unit, params UnitTrait[] expected) => Assert.Equal(expected, Content.TraitsOf(Content.Units[unit]));

    [Fact]
    public void Everybody_has_something_to_say_in_a_few_words() => Assert.All(Content.Units.Values, unit =>
    {
        IReadOnlyList<UnitTrait> traits = Content.TraitsOf(unit);
        Assert.InRange(traits.Count, 1, 3);
        Assert.Equal(traits.Distinct(), traits);
        Assert.DoesNotContain(traits[0], NeverFirst);
        Assert.True(!traits.Contains(UnitTrait.StrongAgainst) || unit.StrongAgainst.Count > 0, unit.Id);
    });

    /// <summary>The words follow the numbers, so they hold for the units of any pack, and for the version of any race.</summary>
    [Fact]
    public void Other_numbers_give_other_words()
    {
        UnitDef archer = Content.Units["base:archer"];
        RangedDef bow = archer.Ranged!;
        Assert.Equal([UnitTrait.Shoots, UnitTrait.WeakHandToHand], Content.TraitsOf(archer with { Ranged = bow with { Range = bow.Range / 2 } }));
        Assert.Equal([UnitTrait.ShootsVeryFar, UnitTrait.WeakHandToHand], Content.TraitsOf(archer with { Ranged = bow with { Range = bow.Range * 2 } }));
        Assert.Equal([UnitTrait.FewShots], Content.TraitsOf(archer with { Ranged = bow with { Shots = 3 } }));
        Assert.Equal([UnitTrait.ShootsFar, UnitTrait.HardToSee], Content.TraitsOf(archer with { Stealthy = true }));
        Assert.Equal([UnitTrait.ShootsFar, UnitTrait.Fast], Content.TraitsOf(archer with { Speed = archer.Speed * 2 }));
        Assert.Equal([UnitTrait.ShootsFar, UnitTrait.StrongHandToHand], Content.TraitsOf(archer with { Melee = archer.Melee with { Attack = archer.Melee.Attack * 2 } }));
        Assert.Equal([UnitTrait.ShootsFar, UnitTrait.StrongAgainst], Content.TraitsOf(archer with { StrongAgainst = [UnitRole.Creature] }));

        UnitDef plain = Content.Units["base:light-infantry"] with { Braces = false, StrongAgainst = [] };
        Assert.Equal([UnitTrait.HandToHand], Content.TraitsOf(plain));
        Assert.Equal([UnitTrait.HandToHand, UnitTrait.Slow], Content.TraitsOf(plain with { Speed = plain.Speed / 2 }));
        Assert.Equal([UnitTrait.Tough], Content.TraitsOf(plain with { Health = plain.Health * 2 }));
        Assert.Equal([UnitTrait.HoldsTheLine, UnitTrait.StrongAgainst], Content.TraitsOf(plain with { Braces = true, StrongAgainst = [UnitRole.Infantry] }));

        UnitDef sweeping = plain with { Melee = plain.Melee with { Sweep = new SweepDef(90, 3, 5000) } };
        Assert.Equal([UnitTrait.HitsSeveral, UnitTrait.HitsHard], Content.TraitsOf(sweeping));
        Assert.Equal([UnitTrait.HitsSeveral, UnitTrait.Tough, UnitTrait.Slow], Content.TraitsOf(sweeping with { Health = plain.Health * 2, Speed = plain.Speed / 2 }));
    }

    /// <summary>A pack without anybody to compare with still has words for everyone.</summary>
    [Fact]
    public void Even_a_unit_without_any_other_has_words()
    {
        UnitDef archer = Content.Units["base:archer"];
        Assert.Equal([UnitTrait.ShootsFar, UnitTrait.StrongHandToHand], new UnitTraits([archer], Content.Rules).Of(archer));
        Assert.NotEmpty(new UnitTraits([], Content.Rules).Of(Content.Units["base:light-cavalry"]));
    }
}
