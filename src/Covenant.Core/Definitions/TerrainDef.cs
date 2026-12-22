namespace Covenant.Core.Definitions;

/// <summary>What stands on a kind of land when the game draws it. No rule reads this.</summary>
public enum LandShape
{
    Plain,

    /// <summary>A few tufts of grass.</summary>
    Meadow,
    Trees,
    Hills,
    Peaks,
    Reeds,

    /// <summary>A line to the same kind of land beside it, over the colours of the others.</summary>
    Road,
    Water,
}

/// <param name="MoveCost">Movement points for a straight step onto this tile, 50 on open ground. Zero means nobody can enter.</param>
/// <param name="Color">Placeholder colour as RRGGBB, used until the terrain has art.</param>
/// <param name="Shape">What stands on it.</param>
public sealed record TerrainDef(string Id, string Name, int MoveCost, string Color, LandShape Shape = LandShape.Plain)
{
    public bool IsPassable => MoveCost > 0;
}
