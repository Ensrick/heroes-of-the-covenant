using Godot;

namespace Covenant.Game;

/// <summary>
/// The camera of the world map and of battles: 30 degrees above the ground, turned by 45 degrees, without perspective. So tiles
/// are diamonds twice as wide as high. Distances are in tiles, x goes down to the right, y goes down to the left, and z goes up.
/// </summary>
internal static class Ground
{
    public const float TileWidth = 96;
    public const float TileHeight = 48;

    /// <summary>How long one tile looks across the view, where nothing makes it shorter. Round things look this large.</summary>
    public const float Unit = TileWidth * 0.70711f;

    /// <summary>From 30 degrees above the ground, upright things look a little shorter: by the cosine of that angle.</summary>
    private const float Rise = Unit * 0.86603f;

    public static Vector2 ToView(Vector3 point) => ToView(point.X, point.Y, point.Z);

    public static Vector2 ToView(float x, float y, float z = 0) => new((x - y) * TileWidth / 2, ((x + y) * TileHeight / 2) - (z * Rise));

    /// <summary>The point of the ground that is seen there.</summary>
    public static Vector2 FromView(Vector2 point)
    {
        float x = point.X / TileWidth;
        float y = point.Y / TileHeight;
        return new Vector2(y + x, y - x);
    }

    /// <summary>How near a point is to whoever looks. Nearer things cover those behind them.</summary>
    public static float Nearness(Vector3 point) => (0.61237f * (point.X + point.Y)) + (0.5f * point.Z);
}
