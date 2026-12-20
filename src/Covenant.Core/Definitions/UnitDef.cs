namespace Covenant.Core.Definitions;

public enum UnitRole
{
    Infantry,
    Cavalry,
    Missile,
    Creature,
    Champion,
}

/// <param name="Attack">Damage of one hit before armour.</param>
/// <param name="IntervalMs">Time between two attacks of one figure.</param>
/// <param name="Reach">Gap in milli-tiles at which a figure can hit, measured edge to edge.</param>
public sealed record MeleeDef(int Attack, int IntervalMs, int Reach);

/// <param name="Shots">Shots each figure carries into a battle.</param>
/// <param name="ProjectileSpeed">Milli-tiles per second.</param>
public sealed record RangedDef(int Attack, int IntervalMs, int Range, int Shots, int ProjectileSpeed);

/// <summary>One kind of unit at level 1. Nothing in the code refers to a particular unit.</summary>
/// <param name="Figures">Squad size at full strength.</param>
/// <param name="Health">Health of one figure.</param>
/// <param name="Armour">Each point adds 1% effective health.</param>
/// <param name="Speed">Battle speed in milli-tiles per second.</param>
/// <param name="Radius">Body radius in milli-tiles.</param>
/// <param name="March">Movement points per turn on the world map.</param>
/// <param name="StrongAgainst">Roles this unit has an advantage over.</param>
/// <param name="Glyph">Placeholder letter, used until the unit has art.</param>
public sealed record UnitDef(
    string Id,
    string Name,
    string Faith,
    UnitRole Role,
    int Figures,
    int Health,
    int Armour,
    MeleeDef Melee,
    RangedDef? Ranged,
    int Speed,
    int Radius,
    int March,
    IReadOnlyList<UnitRole> StrongAgainst,
    string Glyph)
{
    public const int MaximumFigures = 8;

    /// <summary>Faith of units that serve nobody.</summary>
    public const string Neutral = "neutral";
}
