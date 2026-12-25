using Covenant.Core.Numerics;

namespace Covenant.Core.Definitions;

/// <summary>What covers a house with gables. The other two kinds of <see cref="HouseShape"/> have a roof of their own.</summary>
public enum RoofShape
{
    /// <summary>Two slopes, and a wall that runs to a point at both ends.</summary>
    Gabled,

    /// <summary>Four slopes under a short ridge.</summary>
    Hipped,

    /// <summary>Four slopes in a hollow line, with the corners turned up.</summary>
    Raised,

    /// <summary>One can walk on it, behind a low wall.</summary>
    Flat,

    /// <summary>Round from one side to the other.</summary>
    Barrel,

    /// <summary>A round house under a round roof of cloth.</summary>
    Tent,
}

public enum WallFinish
{
    Plain,

    /// <summary>Dark beams on the wall.</summary>
    Beams,

    /// <summary>Lying logs that show their round ends at the corners.</summary>
    Logs,

    /// <summary>A row of columns in front of the wall.</summary>
    Columns,
}

/// <summary>What a house stands on.</summary>
public enum Footing
{
    Ground,

    /// <summary>A low base of stone.</summary>
    Step,

    /// <summary>A floor of wood on posts.</summary>
    Posts,
}

/// <summary>What goes around a town.</summary>
public enum FenceShape
{
    Stone,
    Stakes,
}

/// <summary>What makes the outline of a large building.</summary>
public enum LandmarkTop
{
    /// <summary>A large house in the way of the culture.</summary>
    Roof,

    /// <summary>A block with four corner towers and battlements.</summary>
    Teeth,

    /// <summary>A block under a round dome. A steep one is high, and a slender round tower stands beside it.</summary>
    Dome,

    /// <summary>Three roofs above each other, each smaller than the one below.</summary>
    Tiers,

    /// <summary>A square tower whose sides bend inward, with a round stone on its top.</summary>
    Tower,

    /// <summary>A house beside a tall square tower with a pointed roof.</summary>
    Spire,

    /// <summary>A large tree in a ring of low stones.</summary>
    Tree,
}

/// <summary>The keep or the temple of a culture. Colours are RRGGBB.</summary>
/// <param name="Top">Null for the building that everybody has, only in these colours.</param>
/// <param name="Steps">How many steps it stands on. From <see cref="FewestTiers"/> on they are the building, and what stands on them is small.</param>
/// <param name="Slope">How high its roof or its dome rises, in basis points of the usual one. Null for that of the houses under a roof, and the usual one otherwise.</param>
public sealed record LandmarkDef(LandmarkTop? Top = null, int Steps = 0, int? Slope = null, string? Walls = null, string? Roof = null)
{
    public const int MostSteps = 5;
    public const int FewestTiers = 4;
}

/// <summary>
/// The parts that a culture puts its houses together from. No rule ever asks for it. Colours are RRGGBB, and whatever is null is
/// as it is for a culture that says nothing.
/// </summary>
/// <param name="Slope">How high the roof rises, in basis points of the usual one.</param>
/// <param name="Roofs">The number of a house picks one of them.</param>
/// <param name="Walls">In the same way.</param>
/// <param name="Fence">Null for the one that belongs to the <see cref="HouseShape"/>.</param>
/// <param name="Keep">The largest building of a capital.</param>
/// <param name="Temple">In towns and on the map.</param>
public sealed record BuildDef(
    RoofShape Roof = RoofShape.Gabled,
    int Slope = FixedMath.Whole,
    IReadOnlyList<string>? Roofs = null,
    IReadOnlyList<string>? Walls = null,
    WallFinish Finish = WallFinish.Plain,
    Footing Stands = Footing.Ground,
    FenceShape? Fence = null,
    string? FenceColor = null,
    LandmarkDef? Keep = null,
    LandmarkDef? Temple = null)
{
    public const int LeastSlope = 3000;
    public const int MostSlope = 20_000;
    public const int MostColors = 4;
}

/// <summary>How somebody builds: the kind of their houses, and what a culture says about it.</summary>
/// <param name="Build">Null for a culture that says nothing.</param>
public readonly record struct BuildStyle(HouseShape Houses, BuildDef? Build = null)
{
    public static implicit operator BuildStyle(HouseShape houses) => new(houses);
}
