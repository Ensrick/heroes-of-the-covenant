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

/// <summary>Some of these kinds, for whoever only wants to pay for them.</summary>
[Flags]
public enum GearKinds
{
    None = 0,
    Weapon = 1,
    Armour = 2,
    Bow = 4,
    Arrows = 8,
    All = Weapon | Armour | Bow | Arrows,
}

public static class GearKindsExtensions
{
    public static bool Include(this GearKinds kinds, GearKind kind) => ((int)kinds & (1 << (int)kind)) != 0;

    public static GearKinds Together(this IEnumerable<GearKind> kinds) => kinds.Aggregate(GearKinds.None, (all, kind) => all | (GearKinds)(1 << (int)kind));
}

/// <summary>
/// One number of steps for every kind of things: how well they are made, or how often they are enchanted. That of the weapons goes for
/// every other kind of which nothing else is said, so most squads need only one number.
/// </summary>
/// <param name="Weapon">Nobody but <see cref="With"/> may change it, because every kind of which nothing is said would change with it.</param>
/// <param name="Armour">Null if it is the same as for weapons. The same goes for the others.</param>
public readonly record struct GearLevels(int Weapon, int? Armour = null, int? Bow = null, int? Arrows = null)
{
    public int Of(GearKind kind) => kind switch
    {
        GearKind.Weapon => Weapon,
        GearKind.Armour => Armour ?? Weapon,
        GearKind.Bow => Bow ?? Weapon,
        _ => Arrows ?? Weapon,
    };

    /// <summary>The same numbers but for one kind. One that says nothing new is left out, so that numbers that are the same look the same.</summary>
    public GearLevels With(GearKind kind, int steps)
    {
        GearLevels before = this;
        int weapon = After(GearKind.Weapon);
        return new GearLevels(weapon, Own(GearKind.Armour), Own(GearKind.Bow), Own(GearKind.Arrows));

        int After(GearKind other) => other == kind ? steps : before.Of(other);

        int? Own(GearKind other) => After(other) is var own && own == weapon ? null : own;
    }

    /// <summary>The higher number of both, kind by kind.</summary>
    public GearLevels AtLeast(GearLevels other) => Kit.Kinds.Aggregate(this, (levels, kind) => levels.With(kind, Math.Max(levels.Of(kind), other.Of(kind))));

    /// <summary>The same without a word about what a squad has no use for, so that numbers are the same if there is no difference for it.</summary>
    public GearLevels For(UnitDef unit) => this with
    {
        Armour = GameContent.Uses(unit, GearKind.Armour) ? Armour : null,
        Bow = GameContent.Uses(unit, GearKind.Bow) ? Bow : null,
        Arrows = GameContent.Uses(unit, GearKind.Arrows) ? Arrows : null,
    };
}

/// <summary>
/// How many steps better a building makes things of each kind for squads that stand at this very place, on top of what the other
/// buildings there add.
/// </summary>
public sealed record CraftDef(int Weapon = 0, int Armour = 0, int Bow = 0, int Arrows = 0)
{
    public int Of(GearKind kind) => kind switch
    {
        GearKind.Weapon => Weapon,
        GearKind.Armour => Armour,
        GearKind.Bow => Bow,
        _ => Arrows,
    };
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

/// <summary>What one step of one kind of better made things changes, and what it costs.</summary>
/// <param name="Price">What a squad pays for it, as a share of its worth in basis points. Better troops need more of everything.</param>
public sealed record GearDef(SquadChange Change, int Price);
