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
        .. CraftOf(kit),
    ];

    /// <summary>What a kit changes in battle because it is better made, one step after the other.</summary>
    public IEnumerable<SquadChange> CraftOf(Kit? kit) => kit is not null && Rules.Equipment.Step is { } step ? Enumerable.Repeat(step, kit.Craft) : [];

    /// <summary>
    /// The families of weapons that a type of troops can fight with hand to hand, without those that it never uses. None for whoever
    /// belongs to no race, or to one of which the pack says nothing: they keep what they have.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<WeaponShape>> FamiliesOf(UnitDef unit) =>
        unit.Race is { } race && Races[race].Weapons is { } own
            ? [.. own.Blows.Select(family => family.Where(weapon => unit.Arms?.Never?.Contains(weapon) != true).ToArray()).Where(family => family.Length > 0)]
            : [];

    /// <summary>
    /// What a set becomes in the hands of a squad. It is always as well made. Whoever chooses between a shield and both hands gets
    /// the weapons and the shields of the set, or what their race and their type can use instead. Everybody else keeps the look
    /// of what they have.
    /// </summary>
    /// <returns>Null for whoever takes no such things, like creatures and champions.</returns>
    public Kit? Fit(Kit set, UnitDef unit)
    {
        return unit.Arms switch
        {
            null => null,
            { Hands: true } arms => set with { Weapon = set.Weapon is { } weapon ? InTheHandsOf(arms, weapon) : null },
            _ => new Kit(set.Craft),
        };

        WeaponShape? InTheHandsOf(ArmsDef arms, WeaponShape weapon) =>
            unit.Race is { } race && Races[race].Weapons is { } own ? own.Nearest(weapon, arms)
            : arms.Never?.Contains(weapon) == true ? null : weapon;
    }
}
