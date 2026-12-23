using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content.Tests;

/// <summary>What docs/design/battles.md says about the critical hits of the units of the base game.</summary>
public class CriticalHitContentTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    /// <summary>Whoever lives by them lands many of them, soldiers in rows few, and giants hardly any, because each of their blows is one already.</summary>
    [Fact]
    public void Units_differ_in_how_often_they_land_critical_hits()
    {
        Assert.Equal(30_000, Content.Rules.CriticalDamage);
        Assert.All(Content.Units.Values, unit => Assert.NotNull(unit.CriticalChance));
        Assert.All(["base:light-infantry", "base:heavy-infantry", "base:archer", "base:heavy-cavalry"], unit => Assert.Equal(500, ChanceOf(unit)));
        Assert.Equal(2500, ChanceOf("base:rogue"));
        Assert.All(Content.Units.Values.Where(unit => unit.Id != "base:rogue"), unit => Assert.InRange(ChanceOf(unit.Id), 200, 1500));
        Assert.All(["base:ogre", "base:cave-troll", "base:giant"], unit => Assert.Equal(200, ChanceOf(unit)));
    }

    /// <summary>No battle may end because of one hit that nobody could do anything about. So one hit never takes more than two thirds of the health of a champion, not even that of a giant on a mage.</summary>
    [Fact]
    public void No_critical_hit_fells_a_fresh_champion()
    {
        Assert.All(Content.Units.Values.Where(unit => unit.Role == UnitRole.Champion), champion => Assert.All(Content.Units.Values, unit =>
        {
            int attack = Math.Max(unit.Melee.Attack, unit.Ranged?.Attack ?? 0);
            int offence = Math.Max(unit.Melee.Offence, unit.Ranged?.Offence ?? 0);
            int damage = Combat.ExpectedDamage(Content.Rules, attack, offence, unit, champion, champion.Armour);
            Assert.InRange(FixedMath.ApplyBasisPoints(damage, Content.Rules.CriticalDamage), 0, champion.Health * 2 / 3);
        }));
    }

    private static int ChanceOf(string unit) => Combat.CriticalChanceOf(Content.Rules, Content.Units[unit]);
}
