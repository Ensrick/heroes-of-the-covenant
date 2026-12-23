namespace Covenant.Core.Definitions;

/// <summary>How the infantry of a faction fights. Whoever puts a faction together chooses it, and it never changes during a campaign.</summary>
public enum Grip
{
    /// <summary>A weapon in one hand and a shield in the other.</summary>
    Shield,

    /// <summary>A great weapon in both hands. The numbers in the unit files are those of such a squad.</summary>
    BothHands,
}

/// <summary>What a type of troops can do with weapons.</summary>
/// <param name="Hands">Whether the faction decides between a shield and both hands for it. Everybody else keeps what they have.</param>
public sealed record ArmsDef(bool Hands = false);

/// <summary>What the things that squads carry change in battle.</summary>
/// <param name="Shield">What a shield changes about those who could fight with both hands instead. Null if it changes nothing.</param>
public sealed record EquipmentRules(SquadChange? Shield = null);
