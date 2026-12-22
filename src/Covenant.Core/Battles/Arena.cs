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

/// <summary>A battlefield. Unlike the world it has edges.</summary>
public sealed class Arena
{
    /// <summary>How long a straight and a diagonal step count on the battlefield. The world has steps of its own, see <see cref="Torus"/>.</summary>
    public const int StraightStep = 100;
    public const int DiagonalStep = 141;

    private readonly bool[] _blocked;

    public Arena(int width, int height, IEnumerable<GridPoint>? blocked = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 16);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 8);
        Width = width;
        Height = height;
        _blocked = new bool[width * height];
        foreach (GridPoint cell in blocked ?? [])
        {
            _blocked[IndexOf(cell)] = true;
        }
    }

    public int Width { get; }

    public int Height { get; }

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
        PriorityQueue<int, (int Distance, int Index)> open = new();
        foreach (GridPoint goal in goals)
        {
            if (IsOpen(goal) && distance[IndexOf(goal)] != 0)
            {
                distance[IndexOf(goal)] = 0;
                open.Enqueue(IndexOf(goal), (0, IndexOf(goal)));
            }
        }

        while (open.TryDequeue(out int index, out (int Distance, int Index) entry))
        {
            if (entry.Distance > distance[index])
            {
                continue;
            }

            GridPoint cell = CellAt(index);
            foreach (GridPoint direction in Torus.Directions)
            {
                if (!CanStep(cell, direction))
                {
                    continue;
                }

                int next = IndexOf(new GridPoint(cell.X + direction.X, cell.Y + direction.Y));
                bool isDiagonal = direction.X != 0 && direction.Y != 0;
                int total = entry.Distance + (isDiagonal ? DiagonalStep : StraightStep);
                if (total < distance[next])
                {
                    distance[next] = total;
                    open.Enqueue(next, (total, next));
                }
            }
        }

        return distance;
    }

    /// <summary>The neighbouring cell closest to the goal, or null when the goal is reached or unreachable.</summary>
    public GridPoint? Downhill(int[] distances, GridPoint from)
    {
        int best = distances[IndexOf(from)];
        if (best == int.MaxValue)
        {
            return null;
        }

        GridPoint? found = null;
        foreach (GridPoint direction in Torus.Directions)
        {
            if (CanStep(from, direction))
            {
                GridPoint next = new(from.X + direction.X, from.Y + direction.Y);
                if (distances[IndexOf(next)] < best)
                {
                    best = distances[IndexOf(next)];
                    found = next;
                }
            }
        }

        return found;
    }

    /// <summary>The open cell nearest to a wish that can actually be walked to from a start.</summary>
    public GridPoint NearestReachable(GridPoint from, GridPoint wish)
    {
        int[] reachable = DistancesTo([from]);
        return NearestCell(wish, index => reachable[index] != int.MaxValue) ?? from;
    }

    public GridPoint NearestOpen(GridPoint wish) =>
        NearestCell(wish, index => !_blocked[index]) ?? throw new InvalidOperationException("The arena has no open cell.");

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
