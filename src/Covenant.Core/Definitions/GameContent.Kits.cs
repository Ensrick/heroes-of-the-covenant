using System.Collections.Frozen;
using Covenant.Core.Numerics;

namespace Covenant.Core.Definitions;

/// <content>What squads carry.</content>
public sealed partial record GameContent
{
    /// <summary>
    /// Whether one sees by somebody if their faction fights with shields or with both hands. That counts for the infantry, and
    /// captains follow it, unless they fight with something that is the same for every people.
    /// </summary>
    public static bool HasChoice(UnitDef unit) =>
        unit.Arms is { Hands: true } || (unit is { Role: UnitRole.Champion, Race: null } && (unit.Look ?? LookDef.Of(unit.Role)).Weapon.HasFamily());

    /// <summary>What the things that a squad carries change about it in battle. The unit files have the numbers of both hands.</summary>
    /// <param name="owner">Whom it fights for, or null for nobody.</param>
    /// <param name="kit">What it carries instead of the usual things, or null.</param>
    public IReadOnlyList<SquadChange> KitChangesOf(UnitDef unit, FactionDef? owner, Kit? kit = null) =>
    [
        .. unit.GripFor(owner, kit) == Grip.Shield && Rules.Equipment.Shield is { } shield ? (SquadChange[])[shield] : [],
        .. CraftOf(unit, kit),
    ];

    /// <summary>What a kit changes in battle for somebody who uses all of it because it is better made, one step after the other.</summary>
    public IEnumerable<SquadChange> CraftOf(Kit? kit) => CraftOf(kit, Kit.Kinds);

    /// <summary>The same for a squad, which only gets something out of what it uses.</summary>
    public IEnumerable<SquadChange> CraftOf(UnitDef unit, Kit? kit) => CraftOf(kit, [.. Kit.Kinds.Where(kind => Uses(unit, kind))]);

    /// <summary>Every step is one change, for all kinds together that have it. So there are as many of them as the best of the things has steps.</summary>
    private IEnumerable<SquadChange> CraftOf(Kit? kit, IReadOnlyCollection<GearKind> kinds) => kit is null || Rules.Equipment.Steps is not { } steps ? []
        : Enumerable.Range(1, kinds.Select(kit.StepsOf).DefaultIfEmpty().Max()).Select(step =>
            SquadChange.Sum(kinds.Where(kind => kit.StepsOf(kind) >= step).Select(kind => steps.Of(kind)?.Change).OfType<SquadChange>()));

    /// <summary>The same kit without a word about what a squad has no use for, so that kits are the same if there is no difference for it.</summary>
    public static Kit WornBy(UnitDef unit, Kit kit) => kit with
    {
        Armour = Uses(unit, GearKind.Armour) ? kit.Armour : null,
        Bow = Uses(unit, GearKind.Bow) ? kit.Bow : null,
        Arrows = Uses(unit, GearKind.Arrows) ? kit.Arrows : null,
    };

    /// <summary>
    /// Whether a squad has any use for better things of a kind. Whoever carries weapons has armour as well, but only those who shoot
    /// or throw something need anything for that, and only if it is steel: nobody makes better arrows out of an element.
    /// </summary>
    public static bool Uses(UnitDef unit, GearKind kind) => unit.Arms is not null && (kind is GearKind.Weapon or GearKind.Armour || unit.Ranged is { Element: null });

    /// <summary>How well those things are made that a squad carries and has any use for, kind by kind.</summary>
    /// <param name="kit">What it carries instead of the usual things, or null.</param>
    /// <returns>Nothing for whoever takes no such things.</returns>
    public static IReadOnlyList<(GearKind Kind, int Steps)> NumbersOf(UnitDef unit, Kit? kit) =>
        [.. Kit.Kinds.Where(kind => Uses(unit, kind)).Select(kind => (kind, kit?.StepsOf(kind) ?? 0))];

    /// <summary>How well the best of them are made. That is what one sees of a squad.</summary>
    public static int BestOf(UnitDef unit, Kit? kit) => NumbersOf(unit, kit).Select(number => number.Steps).DefaultIfEmpty().Max();

    /// <summary>
    /// What the consecrated weapons of a squad add to its blows, shots and throws, as a share of their damage in basis points,
    /// element by element. An element that the faith has twice counts twice.
    /// </summary>
    /// <param name="owner">Whom it fights for, or null for nobody.</param>
    /// <returns>Null for nothing.</returns>
    public IReadOnlyDictionary<string, int>? MagicOf(FactionDef? owner, Kit? kit) =>
        owner is not null && kit is { Blessing: > 0 } && Rules.Equipment.Blessing is { } blessing ? OfEachElement(owner, kit.Blessing * blessing.Attack) : null;

    /// <summary>
    /// All that blows, shots and throws of a squad do of an element: what consecrated weapons add, and what its race has by nature.
    /// Both come from the faith of its faction, so the recruits of a captured town strike with that of their new ruler.
    /// </summary>
    /// <param name="owner">Whom it fights for, or null for nobody. Then there is no faith, and so there is nothing to add.</param>
    /// <param name="kit">What it carries instead of the usual things, or null.</param>
    /// <returns>Null for nothing.</returns>
    public IReadOnlyDictionary<string, int>? MagicOf(FactionDef? owner, UnitDef unit, Kit? kit) =>
        owner is null || unit.Gift is not { Attack: > 0 } gift ? MagicOf(owner, kit) : OfEachElement(owner, gift.Attack + ((kit?.Blessing ?? 0) * (Rules.Equipment.Blessing?.Attack ?? 0)));

    private Dictionary<string, int> OfEachElement(FactionDef owner, int share) =>
        Faiths[owner.Faith].Elements.GroupBy(element => element).ToDictionary(element => element.Key, element => element.Count() * share, StringComparer.Ordinal);

    /// <summary>How much of the experience that others would keep a squad keeps because of its race, in basis points.</summary>
    public int LearningOf(UnitDef unit) => unit.Race is { } race ? Races[race].Learning : FixedMath.Whole;

    /// <summary>
    /// What a squad resists, element by element, in basis points: what the faith of its faction gives, what its race has by nature,
    /// and with consecrated armour more of every element. All of it is added up before it ends at the most that anybody can have.
    /// </summary>
    /// <param name="owner">Whom it fights for, or null for nobody. Then there is no faith, and nothing consecrated helps either.</param>
    /// <param name="kit">What it carries instead of the usual things, or null.</param>
    /// <returns>Null for whoever fights for nobody and has nothing by nature.</returns>
    public IReadOnlyDictionary<string, int>? ResistanceOf(FactionDef? owner, UnitDef unit, Kit? kit)
    {
        IReadOnlyDictionary<string, int> faith = owner is null ? FrozenDictionary<string, int>.Empty : ResistanceOf(owner);
        IReadOnlyDictionary<string, int> nature = unit.Resistance ?? FrozenDictionary<string, int>.Empty;
        BlessingDef? blessing = owner is not null && kit is { Blessing: > 0 } ? Rules.Equipment.Blessing : null;
        if (blessing is null && nature.Count == 0)
        {
            return owner is null ? null : faith;
        }

        int armour = blessing is null ? 0 : kit!.Blessing * blessing.Resistance;
        return (blessing is null ? faith.Keys.Union(nature.Keys) : Elements.Keys).ToDictionary(
            element => element, element => Math.Min(faith.GetValueOrDefault(element) + nature.GetValueOrDefault(element) + armour, Rules.Resistance.Most), StringComparer.Ordinal);
    }

    /// <summary>Consecrated weapons shine in the colour of the first element of the faith.</summary>
    private string? GlowOf(FactionDef? owner, Kit kit) => owner is not null && kit.Blessing > 0 ? Elements[Faiths[owner.Faith].Elements[0]].Color : null;

    /// <summary>
    /// The families of weapons that a type of troops can fight with hand to hand, without those that it never uses. None for whoever
    /// belongs to no race, or to one of which the pack says nothing: they keep what they have.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<WeaponShape>> FamiliesOf(UnitDef unit) =>
        unit.Race is { } race && Races[race].Weapons is { } own
            ? [.. own.Blows.Select(family => family.Where(weapon => unit.Arms?.Never?.Contains(weapon) != true).ToArray()).Where(family => family.Length > 0)]
            : [];

    /// <summary>
    /// What a squad carries once it has put on a set. The better of both counts, for every kind of things and for consecration alike.
    /// Its weapons and its way to fight only change if the weapons of the set are better made than its own.
    /// </summary>
    /// <param name="now">What it carries until then instead of the usual things, or null.</param>
    /// <returns>Null for whoever takes no such things.</returns>
    public Kit? PutOn(Kit? now, Kit set, UnitDef unit)
    {
        if (Fit(set, unit) is not { } fitting)
        {
            return null;
        }

        now ??= new Kit(0);
        Kit worn = fitting.StepsOf(GearKind.Weapon) > now.StepsOf(GearKind.Weapon) ? now with { Weapon = fitting.Weapon, Grip = fitting.Grip } : now;
        return worn.AtLeast(fitting) with { Blessing = Math.Max(now.Blessing, set.Blessing) };
    }

    /// <summary>
    /// What a set becomes in the hands of a squad. It is always as well made. Whoever chooses between a shield and both hands gets
    /// the weapons and the shields of the set, or what their race and their type can use instead. Whoever belongs to no race, like a
    /// creature, only changes between a shield and both hands and keeps its kind of weapon, as in a workshop. Everybody else keeps the
    /// look of what they have.
    /// </summary>
    /// <returns>Null for whoever takes no such things, like creatures and champions.</returns>
    public Kit? Fit(Kit set, UnitDef unit)
    {
        return unit.Arms switch
        {
            null => null,
            { Hands: true } arms => set with { Weapon = set.Weapon is { } weapon ? InTheHandsOf(arms, weapon) : null },
            _ => set with { Weapon = null, Grip = null },
        };

        WeaponShape? InTheHandsOf(ArmsDef arms, WeaponShape weapon) =>
            unit.Race is not { } race ? null
            : Races[race].Weapons is { } own ? own.Nearest(weapon, arms)
            : arms.Never?.Contains(weapon) == true ? null : weapon;
    }
}
