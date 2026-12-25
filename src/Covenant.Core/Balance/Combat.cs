using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Balance;

/// <summary>The combat formulas. Battles, prices and tooltips all use these.</summary>
public static class Combat
{
    /// <summary>Nobody gets this far by fighting. It only keeps damaged files from breaking the numbers.</summary>
    public const int MaximumLevel = 1000;

    /// <summary>Nobody has this much mana either. The strength of an army counts it, so a damaged file would break that number too.</summary>
    public const int MostMana = 1_000_000;

    public static int AtLevel(GameRules rules, UnitDef unit, int value, int level)
    {
        int growth = unit.Role == UnitRole.Champion ? rules.ChampionGrowth : rules.TroopGrowth;
        return FixedMath.ApplyBasisPoints(value, FixedMath.Whole + (growth * (level - 1)));
    }

    /// <summary>Price of a healthy squad of this level.</summary>
    public static int WorthOf(GameRules rules, UnitDef unit, int level) => AtLevel(rules, unit, unit.Price, level);

    /// <summary>What a squad is worth with the wounds it has. Prices are measured in battles, so this tells who should win.</summary>
    /// <param name="health">What is left of all its figures together.</param>
    public static int StrengthOf(GameRules rules, UnitDef unit, int level, int health) =>
        FixedMath.MulDiv(WorthOf(rules, unit, level), health, (long)AtLevel(rules, unit, unit.Health, level) * unit.Figures);

    /// <summary>
    /// What an army is worth where only so many of its squads fight at once, to compare it with another one there. Whoever waits only
    /// takes the place of the fallen, so many weak squads are worth less than a few strong ones. If each side loses strength as
    /// fast as the other one has strength on the field, F (2 S - F) falls by the same on both sides, where S is all of the
    /// strength of a side and F what is on the field. The root of that is a strength again, and S itself if nobody waits.
    /// </summary>
    /// <param name="strength">Of all its squads.</param>
    /// <param name="slots">Null where everybody fights at once.</param>
    public static int StrengthWithSlots(int strength, int squads, int? slots)
    {
        if (slots is not { } room || squads <= room)
        {
            return strength;
        }

        long fighting = (long)strength * room / squads;
        return (int)FixedMath.Sqrt(fighting * ((2L * strength) - fighting));
    }

    /// <summary>What the mana that is left adds to the strength of a caster. Spells grow with the level of whoever casts them, and so does this.</summary>
    public static int MagicOf(GameRules rules, UnitDef unit, int level, int mana) => FixedMath.ApplyBasisPoints(AtLevel(rules, unit, mana, level), rules.Pricing.Mana);

    /// <summary>What abilities add to the strength of a champion. What they do for the army grows with it, so this grows with the level.</summary>
    /// <param name="worth">What all of them together are worth at level 1, in gold.</param>
    public static int AbilitiesOf(GameRules rules, UnitDef unit, int level, int worth) => FixedMath.ApplyBasisPoints(AtLevel(rules, unit, worth, level), rules.Pricing.Abilities);

    /// <summary>
    /// The share of its worth that a squad gains when it fights with a change, in basis points. The worth is the root of damage and
    /// toughness together, as in <see cref="PointValue"/>, so each of them counts half. Faster blows do as much more damage as
    /// harder ones. More armour than <see cref="MostArmour"/> helps nobody.
    /// </summary>
    public static int GainFrom(UnitDef unit, SquadChange change) =>
        (change.Attack - change.Interval + (Math.Min(change.Armour, Math.Max(0, MostArmour - unit.Armour)) * FixedMath.Whole / (100 + unit.Armour))) / 2;

    /// <summary>Mana of a rested squad.</summary>
    /// <param name="lent">What the buildings of its realm give to everyone who has any.</param>
    public static int ManaOf(GameRules rules, UnitDef unit, int level, int lent) => unit.Mana == 0 ? 0 : AtLevel(rules, unit, unit.Mana + lent, level);

    /// <summary>Armour never takes away more than half of the damage. With <see cref="ExpectedDamage"/> that is this many points.</summary>
    public const int MostArmour = 100;

    /// <summary>Defence and offence count up to this many points, so that defence alone never takes away more than half of the damage either.</summary>
    public const int MostDefence = 100;

    /// <summary>Share of blows and shots that would land on the unit and do, in basis points.</summary>
    public static int Landing(GameRules rules, UnitDef unit) => FixedMath.Whole - Math.Min(unit.Avoidance, rules.MostAvoidance);

    /// <summary>Damage that a figure can take before it falls, counting its armour.</summary>
    public static long EffectiveHealth(int health, int armour) => health * (100L + armour) / 100;

    /// <summary>
    /// What keeps a figure on its feet, in kilograms times basis points. Most of it comes from mass. Health and defence give
    /// shares of the poise of an ordinary human, and less the more there is of them, so that no level makes up for a much
    /// greater mass.
    /// </summary>
    /// <param name="health">Full health at the level of the figure. Wounds do not count, so nobody falls from one stagger into the next.</param>
    public static long Poise(GameRules rules, UnitDef unit, int health)
    {
        PoiseRules poise = rules.Poise;
        int fromHealth = FixedMath.ApplyBasisPoints(poise.Health, Counted(health, poise.UsualHealth));

        // An ordinary human has no defence, so a figure without any gets exactly the share of one. Defence counts like health,
        // with 100 + defence against 100, as it multiplies what a figure takes from weapons.
        int fromDefence = FixedMath.ApplyBasisPoints(poise.Defence, Counted(100 + unit.Defence, 100));
        return Math.Max(1, ((long)unit.Mass * poise.Mass) + ((long)poise.UsualMass * (fromHealth + fromDefence)));
    }

    /// <summary>Damage after armour and defence, before the random roll. Neither ever blocks a hit completely.</summary>
    /// <param name="offence">That of the weapon. Only the defence above it counts.</param>
    /// <param name="armour">That of the defender, with all that spells do to it.</param>
    /// <param name="magic">What consecrated weapons add against this defender, as a share of the attack in basis points, see <see cref="BlessingDef"/>.</param>
    public static int ExpectedDamage(GameRules rules, int attack, int offence, UnitDef attacker, UnitDef defender, int armour, int magic = 0)
    {
        // The magic is a share of the same blow, and all of it is rounded once at the end. A small share of a small blow would be lost otherwise.
        int advantage = FixedMath.ApplyBasisPoints(attacker.StrongAgainst.Contains(defender.Role) ? rules.AdvantageDamage : FixedMath.Whole, FixedMath.Whole + magic);
        long defence = 100L + Math.Max(0, defender.Defence - offence);
        return Math.Max(1, FixedMath.MulDiv(attack, 100L * 100 * advantage, (100L + armour) * defence * FixedMath.Whole));
    }

    /// <summary>What a hit really does.</summary>
    /// <param name="criticalChance">In basis points. Nobody rolls for it who never lands a critical hit.</param>
    public static (int Damage, bool IsCritical) RollDamage(GameRules rules, int expected, int criticalChance, Rng rng)
    {
        bool isCritical = criticalChance > 0 && rng.Chance(criticalChance);
        int roll = isCritical ? rules.CriticalDamage : rng.Between(rules.RollMinimum, rules.RollMaximum);
        return (Math.Max(1, FixedMath.ApplyBasisPoints(expected, roll)), isCritical);
    }

    /// <summary>Chance that a blow or a shot of the unit that lands is a critical hit, in basis points.</summary>
    public static int CriticalChanceOf(GameRules rules, UnitDef unit) => unit.CriticalChance ?? rules.CriticalChance;

    /// <summary>What blows and shots do on average, critical hits and all others together, in basis points of <see cref="ExpectedDamage"/>.</summary>
    public static int AverageRoll(GameRules rules, int criticalChance) => FixedMath.MulDiv(criticalChance, rules.CriticalDamage, FixedMath.Whole)
        + FixedMath.MulDiv(FixedMath.Whole - criticalChance, (rules.RollMinimum + rules.RollMaximum) / 2, FixedMath.Whole);

    /// <summary>The experience that a battle gives each squad that was on the field, whatever it did there.</summary>
    /// <param name="lost">What the other side has lost, in gold.</param>
    /// <param name="present">How many squads of the own side were on the field, whatever became of them.</param>
    public static int ShareOf(GameRules rules, int lost, int present)
    {
        (int absent, int usual) = rules.Sharing;
        return FixedMath.MulDiv(lost, usual + absent, (long)usual * (present + absent));
    }

    /// <summary>All the experience that a squad needs to get from level 1 to another one.</summary>
    public static int ExperienceFor(GameRules rules, int level)
    {
        int steps = level - 1;
        return (steps * rules.Levels.First) + (steps * (steps - 1) / 2 * rules.Levels.Step);
    }

    public static int LevelFor(GameRules rules, int experience)
    {
        int level = 1;
        while (level < MaximumLevel && experience >= ExperienceFor(rules, level + 1))
        {
            level++;
        }

        return level;
    }

    /// <summary>
    /// The share in basis points that an amount gives of what the usual amount gives: all of it for the usual amount, half as
    /// much again for three times as much, and never twice as much.
    /// </summary>
    private static int Counted(long amount, long usual) => FixedMath.MulDiv(2L * FixedMath.Whole, amount, amount + usual);
}
