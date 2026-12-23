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
    public IReadOnlyList<SquadChange> KitChangesOf(UnitDef unit, FactionDef? owner) =>
        unit.GripFor(owner) == Grip.Shield && Rules.Equipment.Shield is { } shield ? [shield] : [];
}
