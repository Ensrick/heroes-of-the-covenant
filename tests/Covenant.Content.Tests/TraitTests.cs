using System.Collections.Frozen;
using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>What the cards of recruits say about them, before any number. Nobody writes it down, it comes from their numbers.</summary>
public class TraitTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    /// <summary>These only make sense behind another one.</summary>
    private static readonly UnitTrait[] NeverFirst = [UnitTrait.WeakHandToHand, UnitTrait.HardToSee, UnitTrait.Slow, UnitTrait.HeavyArmour, UnitTrait.StopsRiders, UnitTrait.StrongAgainst, UnitTrait.OftenCritical, UnitTrait.BreaksOut, UnitTrait.HeavyShots, UnitTrait.SeldomMisses];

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
    [InlineData("base:elite-archer", UnitTrait.ShootsVeryFar, UnitTrait.SeldomMisses)]
    [InlineData("base:elite-hunter", UnitTrait.ShootsFar, UnitTrait.HardToSee)]
    [InlineData("base:elite-marksman", UnitTrait.ShootsVeryFar, UnitTrait.HeavyShots)]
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
        Assert.Equal([UnitTrait.ShootsFar, UnitTrait.HeavyShots], Content.TraitsOf(archer with { Ranged = bow with { Attack = bow.Attack * 8 } }));
        Assert.Equal([UnitTrait.ShootsFar, UnitTrait.SeldomMisses], Content.TraitsOf(archer with { Ranged = bow with { Accuracy = 9700 } }));

        // Light infantry does a little more damage hand to hand for its price than most others, so this one does less.
        UnitDef light = Content.Units["base:light-infantry"];
        UnitDef plain = light with { Braces = false, StrongAgainst = [], Melee = light.Melee with { Attack = light.Melee.Attack * 9 / 10 } };
        Assert.Equal([UnitTrait.HandToHand], Content.TraitsOf(plain));
        Assert.Equal([UnitTrait.HandToHand, UnitTrait.Slow], Content.TraitsOf(plain with { Speed = plain.Speed / 2 }));
        Assert.Equal([UnitTrait.Tough], Content.TraitsOf(plain with { Health = plain.Health * 2 }));
        Assert.Equal([UnitTrait.HoldsTheLine, UnitTrait.StrongAgainst], Content.TraitsOf(plain with { Braces = true, StrongAgainst = [UnitRole.Infantry] }));

        UnitDef sweeping = plain with { Melee = plain.Melee with { Sweep = new SweepDef(90, 3, 5000) } };
        Assert.Equal([UnitTrait.HitsSeveral, UnitTrait.HitsHard], Content.TraitsOf(sweeping));
        Assert.Equal([UnitTrait.HitsSeveral, UnitTrait.Tough, UnitTrait.Slow], Content.TraitsOf(sweeping with { Health = plain.Health * 2, Speed = plain.Speed / 2 }));
    }

    /// <summary>Nothing about a creature matters as much as its breath. Three are the most that a card has room for.</summary>
    [Fact]
    public void A_breath_comes_before_everything_else()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent, Folders.Throwers);
        UnitDef toad = content.Units["marsh:steam-toad"];
        Assert.Equal([UnitTrait.Breathes, UnitTrait.HitsSeveral, UnitTrait.BreaksOut], content.TraitsOf(toad));
        Assert.Equal([UnitTrait.Breathes, UnitTrait.HitsSeveral, UnitTrait.Slow], content.TraitsOf(toad with { Speed = toad.Speed / 4 }));
        Assert.Equal([UnitTrait.Breathes, UnitTrait.OftenCritical], content.TraitsOf(toad with { CriticalChance = 9000 }));

        // One that strikes only one at a time says what else it is good for, and nothing if that is nothing.
        UnitDef light = content.Units["base:light-infantry"];
        UnitDef plain = light with { Braces = false, StrongAgainst = [], Melee = light.Melee with { Attack = light.Melee.Attack * 9 / 10 }, Breath = toad.Breath };
        Assert.Equal([UnitTrait.Breathes], content.TraitsOf(plain));
        Assert.Equal([UnitTrait.Breathes, UnitTrait.Slow], content.TraitsOf(plain with { Speed = plain.Speed / 2 }));
        Assert.Equal([UnitTrait.Breathes, UnitTrait.Tough], content.TraitsOf(plain with { Health = plain.Health * 2 }));
    }

    /// <summary>However strange they are and however many: what the cards of troops say does not depend on who lives in lairs.</summary>
    [Fact]
    public void Creatures_that_nobody_can_have_change_no_word_about_others()
    {
        UnitDef wolf = Content.Units["base:wolf"] with { Follows = null, Building = null, StrongAgainst = [] };
        UnitDef[] strange =
        [
            .. Enumerable.Range(0, 30).Select(number => wolf with { Id = $"mod:snail-{number}", Speed = 100, Health = 90_000, Armour = 90 }),
            .. Enumerable.Range(0, 30).Select(number => wolf with { Id = $"mod:spark-{number}", Mana = 900, Ranged = new RangedDef(900, 500, 20_000, 90, 9000, 9000) }),
        ];
        Assert.All(Content.Units.Values, unit => Assert.Equal(Content.TraitsOf(unit), With(strange).TraitsOf(unit)));

        // They have words of their own, and count as soon as somebody can recruit or hire them.
        Assert.Equal([UnitTrait.Tough, UnitTrait.Slow], With(strange).TraitsOf(strange[0]));
        Assert.Contains(Content.Units.Values, unit => !Content.TraitsOf(unit).SequenceEqual(With([.. strange.Select(one => one with { Mercenary = true })]).TraitsOf(unit)));

        static GameContent With(UnitDef[] others) => Content with { Units = Content.Units.Values.Concat(others).ToFrozenDictionary(unit => unit.Id) };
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
