namespace Covenant.Core.Battles;

/// <summary>How two armies stand on a battlefield before they set out. It treats both of them the same.</summary>
public enum FieldLayout
{
    /// <summary>At opposite sides. The attacker comes from where x is 0.</summary>
    Sides,

    /// <summary>At opposite corners, each across the diagonal between them. The attacker comes from the corner where x and y are 0.</summary>
    Corners,
}
