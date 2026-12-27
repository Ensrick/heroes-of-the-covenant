using Covenant.Core.Balance;
using Covenant.Core.Numerics;

namespace Covenant.Core.Definitions;

/// <summary>What a player should know about troops first, before any number.</summary>
public enum UnitTrait
{
    /// <summary>Its shots carry farther than those of almost all others.</summary>
    ShootsVeryFar,

    /// <summary>Its shots carry as far as those of most others, or farther.</summary>
    ShootsFar,
    Shoots,

    /// <summary>It runs out of shots early, and fights hand to hand from then on.</summary>
    FewShots,

    /// <summary>One shot of a figure does several times the damage of that of most others.</summary>
    HeavyShots,

    /// <summary>It misses far less often than most others who shoot.</summary>
    SeldomMisses,

    /// <summary>It has more mana than most others who have any.</summary>
    ManySpells,
    Spells,

    /// <summary>It rides others down with more force than most others who do.</summary>
    ChargesHard,
    Charges,

    /// <summary>It breathes at everybody in front of it, see <see cref="UnitDef.Breath"/>.</summary>
    Breathes,

    /// <summary>One swing hits everybody in front of it.</summary>
    HitsSeveral,

    /// <summary>It crashes through enemies who are much lighter when they hem it in.</summary>
    BreaksOut,

    /// <summary>It stands behind spears.</summary>
    HoldsTheLine,

    /// <summary>A charge ends at its spears.</summary>
    StopsRiders,

    /// <summary>It has an advantage over a role, the first one of <see cref="UnitDef.StrongAgainst"/>.</summary>
    StrongAgainst,
    Fast,
    Slow,

    /// <summary>It takes a lot of damage for its price.</summary>
    Tough,
    HeavyArmour,

    /// <summary>One blow of a figure does much more damage than that of most others.</summary>
    HitsHard,

    /// <summary>It does more damage hand to hand than most others for its price.</summary>
    StrongHandToHand,
    WeakHandToHand,

    /// <summary>Others do not notice it in an army.</summary>
    HardToSee,

    /// <summary>It lands critical hits far more often than is usual.</summary>
    OftenCritical,

    /// <summary>It fights hand to hand, and nothing else about it stands out.</summary>
    HandToHand,
}

/// <summary>
/// Says what troops are good for by comparing them with all others of the same content. So nobody has to write it down for
/// every unit, it stays true when numbers change, and it holds for the units of any content pack. No rule asks for it.
/// </summary>
/// <param name="units">All to compare with, each of them once.</param>
/// <param name="rules">Those that say what a critical hit is, and what a wide swing is worth.</param>
public sealed class UnitTraits(IEnumerable<UnitDef> units, GameRules rules)
{
    /// <summary>In percent of what is usual. Whatever is less far away from it does not stand out.</summary>
    private const int Much = 125;
    private const int Little = 75;
    private const int VeryMuch = 200;
    private const int Enormous = 400;

    /// <summary>How many times as often as usual somebody lands critical hits who lives by them.</summary>
    private const int Often = 4;

    /// <summary>Armour below this is not heavy, even where nobody else has any.</summary>
    private const int Heavy = 30;

    private readonly UnitDef[] _troops = [.. units.Where(unit => unit.Role != UnitRole.Champion)];
    private readonly UnitDef[] _all = [.. units];

    /// <summary>One to three of them, the most important first. A disadvantage never stands alone.</summary>
    public IReadOnlyList<UnitTrait> Of(UnitDef unit)
    {
        IReadOnlyList<UnitTrait> traits = Without(unit);
        if (unit.Breath is not null)
        {
            // Nothing else about it matters as much to those who meet it. That it is slow is worth more than the last of the others,
            // because whoever knows it can walk around it.
            UnitTrait[] others = [.. traits.Where(trait => trait is not (UnitTrait.HandToHand or UnitTrait.Slow))];
            traits = [UnitTrait.Breathes, .. others.Take(1), .. traits.Contains(UnitTrait.Slow) ? [UnitTrait.Slow] : others.Skip(1).Take(1)];
        }

        // Whoever lives by them is known for that before all but the first of the others. A card has no room for one more.
        return rules.CriticalChance > 0 && Combat.CriticalChanceOf(rules, unit) >= Often * rules.CriticalChance ? [traits[0], UnitTrait.OftenCritical] : traits;
    }

    /// <summary>All of them but critical hits.</summary>
    private IReadOnlyList<UnitTrait> Without(UnitDef unit)
    {
        long blows = Percent(MeleeOf(unit), Usual(_troops.Where(other => other.Ranged is null), MeleeOf));
        int speed = Percent(unit.Speed, Usual(_troops, other => other.Speed));
        bool hitsHard = Percent(unit.Melee.Attack, Usual(_troops, other => other.Melee.Attack)) >= VeryMuch;
        UnitTrait[] against = unit.StrongAgainst.Count > 0 ? [UnitTrait.StrongAgainst] : [];
        if (unit.Mana > 0)
        {
            return
            [
                unit.Mana > Usual(_all.Where(other => other.Mana > 0), other => other.Mana) ? UnitTrait.ManySpells : UnitTrait.Spells,
                unit.Ranged is { } also ? ReachOf(also) : hitsHard ? UnitTrait.HitsHard : against.Length > 0 ? against[0] : UnitTrait.WeakHandToHand,
            ];
        }

        // Whoever strikes several with one swing is there for that, however far they throw something before.
        if (unit is { Ranged: { } few, Melee.Sweep: not null })
        {
            return [UnitTrait.HitsSeveral, ReachOf(few), .. speed <= Little ? [UnitTrait.Slow] : Array.Empty<UnitTrait>()];
        }

        if (unit.Ranged is { } ranged)
        {
            UnitTrait first = ReachOf(ranged);
            return first == UnitTrait.FewShots ? [first]
                : against.Length > 0 ? [first, .. against]
                : unit.Stealthy ? [first, UnitTrait.HardToSee]
                : speed >= Much ? [first, UnitTrait.Fast]
                : Percent(ranged.Attack, UsualOf(other => other.Attack)) >= Enormous ? [first, UnitTrait.HeavyShots]
                : Percent(FixedMath.Whole - ranged.Accuracy, UsualOf(other => FixedMath.Whole - other.Accuracy)) <= Little / 2 ? [first, UnitTrait.SeldomMisses]
                : blows >= 100 ? [first, UnitTrait.StrongHandToHand]
                : [first, UnitTrait.WeakHandToHand];
        }

        if (unit.Braces)
        {
            // Spears are there against riders, so an advantage over riders needs no words of its own.
            return [UnitTrait.HoldsTheLine, unit.StrongAgainst.Count > 0 && unit.StrongAgainst[0] != UnitRole.Cavalry ? UnitTrait.StrongAgainst : UnitTrait.StopsRiders];
        }

        bool isTough = Percent(ToughnessOf(unit), Usual(_troops, ToughnessOf)) >= Much;
        UnitTrait main = unit.Charge is { } charge
            ? against.Length == 0 && Percent(charge.Impact, Usual(_troops.Where(other => other.Charge is not null), other => other.Charge!.Impact)) >= Much ? UnitTrait.ChargesHard : UnitTrait.Charges
            : speed >= Much ? UnitTrait.Fast
            : isTough ? UnitTrait.Tough
            : hitsHard ? UnitTrait.HitsHard
            : blows >= Much ? UnitTrait.StrongHandToHand
            : UnitTrait.HandToHand;
        if (unit.Melee.Sweep is not null)
        {
            // That is what they are there for. That somebody hits hard goes without saying then.
            return [UnitTrait.HitsSeveral, unit.Crash is not null ? UnitTrait.BreaksOut : isTough ? UnitTrait.Tough : UnitTrait.HitsHard, .. speed <= Little ? [UnitTrait.Slow] : Array.Empty<UnitTrait>()];
        }

        if (against.Length > 0)
        {
            return [main, .. against];
        }

        // Bare skin is no heavy armour, however hard it is.
        int worn = unit.Armour - unit.NaturalArmour;

        // Of whatever else stands out only the first, where a charge says already that it hits hard. That somebody is slow is
        // worth knowing in any case.
        (bool IsPresent, UnitTrait Trait)[] others =
        [
            (unit.Stealthy, UnitTrait.HardToSee),
            (main != UnitTrait.HitsHard && hitsHard && unit.Charge is null, UnitTrait.HitsHard),
            (main != UnitTrait.Tough && worn >= Heavy && Percent(worn, Usual(_troops, other => other.Armour - other.NaturalArmour)) >= VeryMuch, UnitTrait.HeavyArmour),
            (main is not (UnitTrait.Fast or UnitTrait.Charges or UnitTrait.ChargesHard) && speed >= Much, UnitTrait.Fast),
        ];
        return [main, .. others.Where(other => other.IsPresent).Select(other => other.Trait).Take(1), .. speed <= Little ? [UnitTrait.Slow] : Array.Empty<UnitTrait>()];
    }

    private UnitTrait ReachOf(RangedDef ranged)
    {
        int range = Percent(ranged.Range, UsualOf(other => other.Range));
        return Percent(ranged.Shots, UsualOf(other => other.Shots)) <= Little / 3 ? UnitTrait.FewShots
            : range >= Much ? UnitTrait.ShootsVeryFar
            : range >= 100 ? UnitTrait.ShootsFar
            : UnitTrait.Shoots;
    }

    /// <summary>What is usual among all who shoot.</summary>
    private long UsualOf(Func<RangedDef, long> measure) => Usual(_all.Where(other => other.Ranged is not null), other => measure(other.Ranged!));

    /// <summary>Damage that a squad does hand to hand for its price, to everybody whom a wide swing hits.</summary>
    private long MeleeOf(UnitDef unit) =>
        (long)unit.Figures * FixedMath.ApplyBasisPoints(unit.Melee.Attack, Combat.AverageRoll(rules, Combat.CriticalChanceOf(rules, unit)))
            * PointValue.WhomASwingHits(rules, unit) / FixedMath.Whole * unit.Melee.Accuracy * 100 / Math.Max(1, (long)unit.Melee.IntervalMs * unit.Price);

    /// <summary>Damage that a squad takes for its price before all of it is dead.</summary>
    private static long ToughnessOf(UnitDef unit) =>
        (long)unit.Figures * unit.Health * (100 + unit.Armour + unit.Defence) * 100 / Math.Max(1, (long)(FixedMath.Whole - unit.Avoidance) * unit.Price / 100);

    /// <summary>The one in the middle, which a few extreme ones do not move.</summary>
    private static long Usual(IEnumerable<UnitDef> units, Func<UnitDef, long> measure)
    {
        long[] all = [.. units.Select(measure).Order()];
        return all.Length == 0 ? 0 : all[all.Length / 2];
    }

    private static int Percent(long amount, long usual) => (int)Math.Min(int.MaxValue, amount * 100 / Math.Max(1, usual));
}
