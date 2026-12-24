namespace Covenant.Core.Definitions;

/// <summary>What squads carry comes in four kinds, and each of them can be better made than the others.</summary>
public enum GearKind
{
    /// <summary>Whatever somebody fights with hand to hand, also what archers have at their side.</summary>
    Weapon,

    /// <summary>What protects somebody, and their shield.</summary>
    Armour,

    /// <summary>What somebody shoots or throws with. It decides how far and how well they hit.</summary>
    Bow,

    /// <summary>What they shoot or throw: how much of it there is, and how hard it hits.</summary>
    Arrows,
}

/// <summary>What every step of better made things changes in battle, for each kind of them.</summary>
/// <param name="Weapon">Null if better ones change nothing. The same goes for all others.</param>
public sealed record GearSteps(GearDef? Weapon = null, GearDef? Armour = null, GearDef? Bow = null, GearDef? Arrows = null)
{
    public GearDef? Of(GearKind kind) => kind switch
    {
        GearKind.Weapon => Weapon,
        GearKind.Armour => Armour,
        GearKind.Bow => Bow,
        _ => Arrows,
    };
}

/// <summary>What one step of one kind of better made things changes.</summary>
public sealed record GearDef(SquadChange Change);
