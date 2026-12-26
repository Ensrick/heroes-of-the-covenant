using Covenant.Core.Battles;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>
/// How a battlefield lies on the screen. A battle knows nothing of who watches it. So this turns it until the player who does
/// starts at the lower end: at the lowest corner, or along one of the two lower sides. All that is seen of a battle is in tiles as
/// they are shown, see <see cref="Ground"/>, and nothing but this class turns the tiles of the battle into them and back.
/// </summary>
internal sealed class FieldTurn
{
    private readonly Vector2 _size;

    /// <summary>By how many quarters the field is turned, clockwise as one sees it.</summary>
    private readonly int _quarters;
    private readonly FieldLayout _layout;

    /// <param name="side">That of the player who watches.</param>
    /// <param name="isEnemyAtTheRight">
    /// Whether the enemy came from the right, as the map shows it, or is there. Where both stand at opposite sides, they are at the
    /// upper right then, and otherwise at the upper left. Opposite corners are always one above the other.
    /// </param>
    public FieldTurn(Arena arena, int side, bool isEnemyAtTheRight)
    {
        _layout = arena.Layout;
        _size = new Vector2(arena.Width, arena.Height);
        _quarters = (side == Battle.Attacker ? 2 : 0) + (_layout == FieldLayout.Sides && isEnemyAtTheRight ? 1 : 0);
        Size = _quarters % 2 == 0 ? _size : new Vector2(_size.Y, _size.X);
    }

    /// <summary>Of the field as it is shown, in tiles.</summary>
    public Vector2 Size { get; }

    /// <summary>Whether somebody lies to the right of somebody else on the map, by how many tiles they are away from there.</summary>
    public static bool IsAtTheRight(GridPoint way) => way.X > way.Y;

    /// <summary>Where a point of the battle is shown, in tiles.</summary>
    public Vector2 TileOf(BattlePoint point)
    {
        Vector2 at = new Vector2(point.X, point.Y) / BattlePoint.Tile;
        return _quarters switch
        {
            0 => at,
            1 => new Vector2(_size.Y - at.Y, at.X),
            2 => _size - at,
            _ => new Vector2(at.Y, _size.X - at.X),
        };
    }

    /// <summary>Which way somebody goes or looks on the screen, in tiles. A battle knows it as a pair of numbers of any length.</summary>
    public Vector2 WayOf((int X, int Y) heading) => _quarters switch
    {
        0 => new Vector2(heading.X, heading.Y),
        1 => new Vector2(-heading.Y, heading.X),
        2 => new Vector2(-heading.X, -heading.Y),
        _ => new Vector2(heading.Y, -heading.X),
    };

    /// <summary>The point of the battle that is shown there.</summary>
    public BattlePoint PointAt(Vector2 tile)
    {
        Vector2 at = BattlePoint.Tile * (_quarters switch
        {
            0 => tile,
            1 => new Vector2(tile.Y, _size.Y - tile.X),
            2 => _size - tile,
            _ => new Vector2(_size.X - tile.Y, tile.X),
        });
        return new BattlePoint(Mathf.RoundToInt(at.X), Mathf.RoundToInt(at.Y));
    }

    /// <summary>From the middle of the field straight to the end where a side comes from. Each part is -1, 0 or 1, as it is shown.</summary>
    public Vector2I EndOf(int side)
    {
        Vector2I end = _layout == FieldLayout.Sides ? new Vector2I(1, 0) : new Vector2I(1, 1);
        for (int quarter = _quarters + (side == Battle.Attacker ? 2 : 0); quarter > 0; quarter--)
        {
            end = new Vector2I(-end.Y, end.X);
        }

        return end;
    }

    /// <summary>The way that a side looks before the battle.</summary>
    public float FacingOf(int side) => ((Vector2)(-EndOf(side))).Angle();
}
