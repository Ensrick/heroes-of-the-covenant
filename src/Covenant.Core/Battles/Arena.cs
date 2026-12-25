using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Battles;

/// <summary>Position in milli-tiles: 1,000 is one tile.</summary>
public readonly record struct BattlePoint(int X, int Y)
{
    public const int Tile = 1000;

    public GridPoint Cell => new(X / Tile, Y / Tile);

    public static BattlePoint CentreOf(GridPoint cell) => new((cell.X * Tile) + (Tile / 2), (cell.Y * Tile) + (Tile / 2));

    public long SquaredDistanceTo(BattlePoint other)
    {
        long x = other.X - X;
        long y = other.Y - Y;
        return (x * x) + (y * y);
    }
}

/// <summary>
/// A battlefield. Unlike the world it has edges. It alone knows which way each side faces and which edge is whose, so all rules hold
/// for every <see cref="FieldLayout"/>.
/// </summary>
public sealed class Arena
{
    /// <summary>How long a straight and a diagonal step count on the battlefield. The world has steps of its own, see <see cref="Torus"/>.</summary>
    public const int StraightStep = 100;
    public const int DiagonalStep = 141;

    /// <summary>How much of a way along the diagonal goes along each side of a tile, in basis points.</summary>
    private const int DiagonalShare = 7_071;

    private readonly bool[] _blocked;

    /// <summary>For every cell where each of the <see cref="Torus.Directions"/> leads, or -1.</summary>
    private readonly int[] _ways;

    /// <param name="layout">Only a square has corners that are alike for both sides.</param>
    /// <param name="gap">See <see cref="Gap"/>.</param>
    public Arena(int width, int height, IEnumerable<GridPoint>? blocked = null, FieldLayout layout = FieldLayout.Sides, int gap = Formation.UsualGap)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 16);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, layout == FieldLayout.Corners ? width : 8);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, layout == FieldLayout.Corners ? width : int.MaxValue);
        Width = width;
        Height = height;
        Layout = layout;
        Gap = gap;
        _blocked = new bool[width * height];
        foreach (GridPoint cell in blocked ?? [])
        {
            _blocked[IndexOf(cell)] = true;
        }

        _ways = [.. Enumerable.Range(0, _blocked.Length).SelectMany(_ => Torus.Directions, (index, direction) => WayFrom(CellAt(index), direction))];

        int WayFrom(GridPoint cell, GridPoint direction) =>
            CanStep(cell, direction) ? IndexOf(new GridPoint(cell.X + direction.X, cell.Y + direction.Y)) : -1;
    }

    public int Width { get; }

    public int Height { get; }

    public FieldLayout Layout { get; }

    /// <summary>From the first line of one side to that of the other when the battle begins, if there is room.</summary>
    public int Gap { get; }

    public BattlePoint Middle => new(Width * BattlePoint.Tile / 2, Height * BattlePoint.Tile / 2);

    /// <summary>From the middle straight back to the end of the field where a side comes from.</summary>
    public int HalfLength => Layout == FieldLayout.Sides ? Width * BattlePoint.Tile / 2 : Slant(Width * BattlePoint.Tile);

    /// <summary>How wide the field is for those who stand so far from the middle, on their own side of it.</summary>
    public int WidthAt(int way) => Layout == FieldLayout.Sides ? Height * BattlePoint.Tile : 2 * (HalfLength - way);

    /// <summary>
    /// The point that is so far ahead of another one, towards the end of the enemy, and so far to one side of it. That is always the
    /// same side, for both armies.
    /// </summary>
    public BattlePoint Beside(BattlePoint from, int side, int ahead, int aside)
    {
        int onwards = side == Battle.Attacker ? ahead : -ahead;
        return Layout == FieldLayout.Sides
            ? new BattlePoint(from.X + onwards, from.Y + aside)
            : new BattlePoint(from.X + Slant(onwards - aside), from.Y + Slant(onwards + aside));
    }

    /// <summary>How far a point is from the middle, seen like in <see cref="Beside"/> by the attacker.</summary>
    public (int Ahead, int Aside) FromMiddle(BattlePoint point)
    {
        (int x, int y) = (point.X - Middle.X, point.Y - Middle.Y);
        return Layout == FieldLayout.Sides ? (x, y) : (Slant(x + y), Slant(y - x));
    }

    /// <summary>The tiles where a side comes from, and where it leaves the field. In a corner those are both edges that meet there.</summary>
    public IEnumerable<GridPoint> EdgeOf(int side)
    {
        int column = side == Battle.Attacker ? 0 : Width - 1;
        int row = side == Battle.Attacker ? 0 : Height - 1;
        IEnumerable<GridPoint> edge = Enumerable.Range(0, Height).Select(y => new GridPoint(column, y));
        return Layout == FieldLayout.Sides ? edge : edge.Union(Enumerable.Range(0, Width).Select(x => new GridPoint(x, row)));
    }

    /// <summary>How far somebody comes along each side of a tile who goes so far along its diagonal.</summary>
    internal static int Slant(int length) => FixedMath.ApplyBasisPoints(length, DiagonalShare);

    public bool Contains(GridPoint cell) => cell.X >= 0 && cell.Y >= 0 && cell.X < Width && cell.Y < Height;

    public bool IsOpen(GridPoint cell) => Contains(cell) && !_blocked[IndexOf(cell)];

    public bool IsOpen(BattlePoint point) => point.X >= 0 && point.Y >= 0 && IsOpen(point.Cell);

    public int IndexOf(GridPoint cell) => (cell.Y * Width) + cell.X;

    public GridPoint CellAt(int index) => new(index % Width, index / Width);

    public BattlePoint Clamp(BattlePoint point) =>
        new(Math.Clamp(point.X, 0, (Width * BattlePoint.Tile) - 1), Math.Clamp(point.Y, 0, (Height * BattlePoint.Tile) - 1));

    /// <summary>
    /// Walking distance from every cell to the nearest goal. Figures walk downhill on it, so a route
    /// is found whenever one exists and no figure can be trapped behind its own squad.
    /// </summary>
    public int[] DistancesTo(IEnumerable<GridPoint> goals)
    {
        int[] distance = new int[_blocked.Length];
        Array.Fill(distance, int.MaxValue);

        // Steps of the same kind are all equally long, so the cells that they reach come up in the right order by themselves.
        Queue<(int Index, int Distance)> straight = new();
        Queue<(int Index, int Distance)> diagonal = new();
        foreach (GridPoint goal in goals)
        {
            if (IsOpen(goal) && distance[IndexOf(goal)] != 0)
            {
                distance[IndexOf(goal)] = 0;
                straight.Enqueue((IndexOf(goal), 0));
            }
        }

        while (straight.Count + diagonal.Count > 0)
        {
            bool isStraightCloser = diagonal.Count == 0 || (straight.Count > 0 && straight.Peek().Distance <= diagonal.Peek().Distance);
            (int index, int walked) = (isStraightCloser ? straight : diagonal).Dequeue();
            if (walked > distance[index])
            {
                continue;
            }

            for (int direction = 0; direction < Torus.Directions.Length; direction++)
            {
                bool isStraight = direction < Torus.StraightDirections;
                int next = _ways[(index * Torus.Directions.Length) + direction];
                int total = walked + (isStraight ? StraightStep : DiagonalStep);
                if (next >= 0 && total < distance[next])
                {
                    distance[next] = total;
                    (isStraight ? straight : diagonal).Enqueue((next, total));
                }
            }
        }

        return distance;
    }

    /// <summary>The neighbouring cell closest to the goal, or null when the goal is reached or unreachable.</summary>
    public GridPoint? Downhill(int[] distances, GridPoint from)
    {
        int start = IndexOf(from);
        int best = distances[start];
        if (best == int.MaxValue)
        {
            return null;
        }

        int found = -1;
        for (int direction = 0; direction < Torus.Directions.Length; direction++)
        {
            int next = _ways[(start * Torus.Directions.Length) + direction];
            if (next >= 0 && distances[next] < best)
            {
                best = distances[next];
                found = next;
            }
        }

        return found < 0 ? null : CellAt(found);
    }

    /// <summary>The open cell nearest to a wish that can actually be walked to from a start.</summary>
    public GridPoint NearestReachable(GridPoint from, GridPoint wish)
    {
        int[] reachable = DistancesTo([from]);
        return NearestCell(wish, index => reachable[index] != int.MaxValue) ?? from;
    }

    public GridPoint NearestOpen(GridPoint wish) =>
        NearestCell(wish, index => !_blocked[index]) ?? throw new InvalidOperationException("The arena has no open cell.");

    /// <summary>Whether everybody can walk from every open cell to every other one.</summary>
    public bool IsWhole()
    {
        int[] reachable = DistancesTo([NearestOpen(new GridPoint(0, 0))]);
        return !_blocked.Index().Any(cell => !cell.Item && reachable[cell.Index] == int.MaxValue);
    }

    /// <summary>
    /// Whether a straight walk stays on open cells and cuts no corner. This is exact, so a figure that
    /// sets out on a clear line also finds the rest of it clear.
    /// </summary>
    public bool IsClearLine(BattlePoint from, BattlePoint to)
    {
        GridPoint cell = from.Cell;
        GridPoint last = to.Cell;
        int stepX = Math.Sign(to.X - from.X);
        int stepY = Math.Sign(to.Y - from.Y);
        long lengthX = Math.Abs(to.X - from.X);
        long lengthY = Math.Abs(to.Y - from.Y);
        long toColumn = stepX > 0 ? BattlePoint.Tile - (from.X % BattlePoint.Tile) : from.X % BattlePoint.Tile;
        long toRow = stepY > 0 ? BattlePoint.Tile - (from.Y % BattlePoint.Tile) : from.Y % BattlePoint.Tile;
        while (cell != last)
        {
            // Which border comes first? Comparing shares of the line this way needs no division. Zero is a corner.
            int order = cell.X == last.X ? 1 : cell.Y == last.Y ? -1 : (toColumn * lengthY).CompareTo(toRow * lengthX);
            if (order == 0 && !CanStep(cell, new GridPoint(stepX, stepY)))
            {
                return false;
            }

            if (order <= 0)
            {
                cell = cell with { X = cell.X + stepX };
                toColumn += BattlePoint.Tile;
            }

            if (order >= 0)
            {
                cell = cell with { Y = cell.Y + stepY };
                toRow += BattlePoint.Tile;
            }

            if (!IsOpen(cell))
            {
                return false;
            }
        }

        return true;
    }

    private GridPoint? NearestCell(GridPoint wish, Func<int, bool> isAllowed)
    {
        GridPoint? best = null;
        int bestDistance = int.MaxValue;
        for (int index = 0; index < _blocked.Length; index++)
        {
            GridPoint cell = CellAt(index);
            int x = cell.X - wish.X;
            int y = cell.Y - wish.Y;
            int distance = (x * x) + (y * y);
            if (distance < bestDistance && isAllowed(index))
            {
                bestDistance = distance;
                best = cell;
            }
        }

        return best;
    }

    private bool CanStep(GridPoint start, GridPoint direction) =>
        IsOpen(new GridPoint(start.X + direction.X, start.Y + direction.Y))
        && IsOpen(start with { X = start.X + direction.X })
        && IsOpen(start with { Y = start.Y + direction.Y });
}
