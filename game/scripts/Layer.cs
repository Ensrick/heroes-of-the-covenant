namespace Covenant.Game;

/// <summary>
/// The order in which a map is drawn, from the ground up. Armies come after all places, because a tile is so small that a town
/// would hide an army right behind it.
/// </summary>
public enum Layer
{
    Ground,
    Places,
    Armies,
}
