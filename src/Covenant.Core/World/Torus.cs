using System.Collections.Immutable;

namespace Covenant.Core.World;

/// <summary>
/// The only place that knows the world wraps. A map that leaves the east edge returns on the west,
/// and one that leaves the north returns on the south. Never subtract two map coordinates directly:
/// use <see cref="Delta"/>.
/// </summary>
public sealed class Torus
{
    /// <summary>
    /// How many movement points a straight step over open ground takes. Whatever is as long as a march, or as far as somebody
    /// sees, is counted in movement points, so it stays the same in a grid with other tiles. What each terrain costs does not, nor
    /// does the little that is counted in tiles. "The grid" in docs/design/world.md lists all of it.
    /// </summary>
    public const int StraightStep = 50;
    public const int DiagonalStep = 71;

    /// <summary>The straight ones of the <see cref="Directions"/> come first. After them follow, in the same order, the diagonals between each of them and the next.</summary>
    public const int StraightDirections = 4;

    /// <summary>Neighbour offsets in a fixed order, which breaks ties the same way everywhere.</summary>
    public static readonly ImmutableArray<GridPoint> Directions =
    [
        new(0, -1), new(1, 0), new(0, 1), new(-1, 0), new(1, -1), new(1, 1), new(-1, 1), new(-1, -1),
    ];

    private readonly int[] _neighbours;

    public Torus(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 3);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 3);
        Width = width;
        Height = height;
        _neighbours = new int[Count * Directions.Length];
        for (int index = 0; index < _neighbours.Length; index++)
        {
            _neighbours[index] = IndexOf(Offset(PointAt(index / Directions.Length), Directions[index % Directions.Length]));
        }
    }

    public int Width { get; }

    public int Height { get; }

    public int Count => Width * Height;

    public GridPoint Wrap(int x, int y) => new(Modulo(x, Width), Modulo(y, Height));

    public GridPoint Wrap(GridPoint point) => Wrap(point.X, point.Y);

    public GridPoint Offset(GridPoint from, GridPoint by) => Wrap(from.X + by.X, from.Y + by.Y);

    public int IndexOf(GridPoint point)
    {
        GridPoint wrapped = Wrap(point);
        return (wrapped.Y * Width) + wrapped.X;
    }

    public GridPoint PointAt(int index) => new(index % Width, index / Width);

    /// <summary>The indices of all tiles around one, in the order of the <see cref="Directions"/>.</summary>
    public ReadOnlySpan<int> NeighboursOf(int index) => _neighbours.AsSpan(index * Directions.Length, Directions.Length);

    /// <summary>Shortest signed offset. Points exactly half a map apart resolve to the positive direction.</summary>
    public GridPoint Delta(GridPoint from, GridPoint to) =>
        new(ShortestOffset(to.X - from.X, Width), ShortestOffset(to.Y - from.Y, Height));

    /// <summary>Steps needed when diagonals count as one step.</summary>
    public int StepsBetween(GridPoint a, GridPoint b)
    {
        GridPoint delta = Delta(a, b);
        return Math.Max(Math.Abs(delta.X), Math.Abs(delta.Y));
    }

    /// <summary>Travel distance over open ground, in movement points.</summary>
    public int Distance(GridPoint a, GridPoint b)
    {
        GridPoint delta = Delta(a, b);
        int x = Math.Abs(delta.X);
        int y = Math.Abs(delta.Y);
        int diagonal = Math.Min(x, y);
        return (diagonal * DiagonalStep) + ((Math.Max(x, y) - diagonal) * StraightStep);
    }

    /// <summary>Which of these points is the closest one, by its number. The first of several, or -1 if there are none. This is how the game finds out who has built a place, and whose land a tile is.</summary>
    public int ClosestTo(GridPoint point, IEnumerable<GridPoint> others)
    {
        (int closest, int least, int number) = (-1, int.MaxValue, 0);
        foreach (GridPoint other in others)
        {
            int distance = Distance(other, point);
            (closest, least) = distance < least ? (number, distance) : (closest, least);
            number++;
        }

        return closest;
    }

    public bool AreAdjacent(GridPoint a, GridPoint b) => StepsBetween(a, b) == 1;

    /// <summary>Every tile that is no further away than this, as <see cref="Distance"/> measures it.</summary>
    public IEnumerable<GridPoint> TilesWithin(GridPoint centre, int distance)
    {
        int reach = distance / StraightStep;
        for (int y = -reach; y <= reach; y++)
        {
            for (int x = -reach; x <= reach; x++)
            {
                GridPoint tile = Offset(centre, new GridPoint(x, y));
                if (Distance(centre, tile) <= distance)
                {
                    yield return tile;
                }
            }
        }
    }

    private static int Modulo(int value, int size)
    {
        // Nearly always true, and much faster than a division. The path searches do little else.
        if (value >= 0 && value < size)
        {
            return value;
        }

        int remainder = value % size;
        return remainder < 0 ? remainder + size : remainder;
    }

    private static int ShortestOffset(int difference, int size)
    {
        int forward = Modulo(difference, size);
        return forward > size / 2 ? forward - size : forward;
    }
}
