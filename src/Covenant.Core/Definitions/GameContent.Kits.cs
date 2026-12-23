namespace Covenant.Core.Definitions;

/// <content>What squads carry.</content>
public sealed partial record GameContent
{
    /// <summary>What the things that a squad carries change about it in battle. The unit files have the numbers of both hands.</summary>
    /// <param name="owner">Whom it fights for, or null for nobody.</param>
    public IReadOnlyList<SquadChange> KitChangesOf(UnitDef unit, FactionDef? owner) =>
        unit.GripFor(owner) == Grip.Shield && Rules.Equipment.Shield is { } shield ? [shield] : [];
}
