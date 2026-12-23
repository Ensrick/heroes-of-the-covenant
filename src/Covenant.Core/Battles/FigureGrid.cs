namespace Covenant.Core.Battles;

/// <summary>
/// Who stands on which tile when a tick begins. Everybody looks for others around them all the time, and in a large battle hardly
/// anybody is close. So they look at the tiles in reach only, and not at the whole battlefield.
/// </summary>
internal sealed class FigureGrid(int width, int height)
{
    private const int Sides = 2;
    private const int None = -1;

    /// <summary>For every tile and side somebody who stands there, and for everybody the next one on the same tile.</summary>
    private readonly int[] _first = new int[width * height * Sides];
    private int[] _next = [];
    private int[] _found = [];

    /// <summary>The tiles from the first to the last one on which anybody of a side stands. Two armies on the way see at once that nobody is in reach.</summary>
    private readonly (int Left, int Top, int Right, int Bottom)[] _bounds = new (int, int, int, int)[Sides];

    /// <param name="figures">How many there can be. Their ids are smaller than this.</param>
    public void Clear(int figures)
    {
        Array.Fill(_first, None);
        Array.Fill(_bounds, (width, height, None, None));
        if (_next.Length < figures)
        {
            (_next, _found) = (new int[figures], new int[figures]);
        }
    }

    public void Add(int figure, int side, BattlePoint at)
    {
        (int x, int y) = (at.X / BattlePoint.Tile, at.Y / BattlePoint.Tile);
        ref int first = ref _first[(((y * width) + x) * Sides) + side];
        (_next[figure], first) = (first, figure);
        ref (int Left, int Top, int Right, int Bottom) bounds = ref _bounds[side];
        bounds = (Math.Min(bounds.Left, x), Math.Min(bounds.Top, y), Math.Max(bounds.Right, x), Math.Max(bounds.Bottom, y));
    }

    /// <summary>
    /// Everybody of a side who can be this close to a point, in any order, and a few more who only stand on the same tiles. The list
    /// is reused by the next call.
    /// </summary>
    /// <param name="side">Null for both.</param>
    public Span<int> Near(BattlePoint point, long within, int? side)
    {
        int count = 0;
        for (int of = side ?? 0; of <= (side ?? Sides - 1); of++)
        {
            // Below 0 a division leads to tile 0, too, and nobody stands outside.
            (int left, int top, int right, int bottom) = _bounds[of];
            left = (int)Math.Max(left, (point.X - within) / BattlePoint.Tile);
            top = (int)Math.Max(top, (point.Y - within) / BattlePoint.Tile);
            right = (int)Math.Min(right, (point.X + within) / BattlePoint.Tile);
            bottom = (int)Math.Min(bottom, (point.Y + within) / BattlePoint.Tile);
            for (int y = top; y <= bottom; y++)
            {
                for (int x = left; x <= right; x++)
                {
                    for (int figure = _first[(((y * width) + x) * Sides) + of]; figure != None; figure = _next[figure])
                    {
                        _found[count++] = figure;
                    }
                }
            }
        }

        return _found.AsSpan(0, count);
    }
}
