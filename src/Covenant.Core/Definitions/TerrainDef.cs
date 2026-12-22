namespace Covenant.Core.Definitions;

/// <param name="MoveCost">Movement points for a straight step onto this tile, 50 on open ground. Zero means nobody can enter.</param>
/// <param name="Color">Placeholder colour as RRGGBB, used until the terrain has art.</param>
public sealed record TerrainDef(string Id, string Name, int MoveCost, string Color)
{
    public bool IsPassable => MoveCost > 0;
}
