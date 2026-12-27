using Godot;

namespace Covenant.Game;

/// <summary>
/// Where everything in the picture of a town lies, in points of the view. The districts with the most plots get the large lots
/// of the front row. The others lie behind them, left and right of the main street, which goes from the gate at the front to
/// the square and on to the keep. Zero is the middle of the lot in the middle of the front row.
/// </summary>
internal sealed class TownPlan
{
    /// <summary>Of the square, along the ground from its middle, in tiles.</summary>
    public const float SquareReach = 0.95f;

    /// <summary>How far the ground of a plot reaches from its middle, for every tile that its building is large.</summary>
    public const float PlotReach = 0.42f;

    /// <summary>From one lot to the next, in tiles like all other distances along the ground.</summary>
    private const float Street = 0.5f;
    private const float SmallReach = 1.5f;
    private const float LargeReach = 1.4f * SmallReach;
    private const float KeepReach = 0.95f;

    /// <summary>
    /// With more rows than this behind the front one, the sides of a wide screen would stay empty. With fewer, a town with ten or eleven
    /// districts would become a strip of small lots, whose names lie on top of each other at the largest text.
    /// </summary>
    private const int MostRowsBehind = 4;

    private readonly (Vector2 Centre, float Reach, int Plots)[] _lots;

    /// <summary>The corners of the main street, on the ground.</summary>
    private readonly Vector2[] _street;

    /// <param name="plots">How many plots each lot has.</param>
    /// <param name="spare">How much farther apart the rows are than they have to be, where the picture has the room.</param>
    public TownPlan(IReadOnlyList<int> plots, float spare = 0)
    {
        int aside = 1;
        while (plots.Count > (2 * aside) + 1 + (2 * aside * MostRowsBehind))
        {
            aside++;
        }

        int[] most = [.. Enumerable.Range(0, plots.Count).OrderByDescending(lot => plots[lot])];
        int inFront = Math.Min(plots.Count, (2 * aside) + 1);
        float reach = plots.Count > inFront && plots[most[inFront - 1]] > plots[most[inFront]] ? LargeReach : SmallReach;
        float apart = Ground.TileWidth * ((2 * reach) + Street);
        _lots = new (Vector2, float, int)[plots.Count];

        // Within a row they stand in the order of their numbers, so that a district is in the same place in every town.
        int[] columns = [.. Enumerable.Range(-aside, (2 * aside) + 1).OrderBy(Math.Abs).Take(inFront).Order()];
        foreach ((int lot, int column) in most.Take(inFront).Order().Zip(columns))
        {
            _lots[lot] = (new Vector2(column * apart, 0), reach, plots[lot]);
        }

        List<(Vector2 Centre, float Reach)> placed = [.. columns.Select(column => (new Vector2(column * apart, 0), reach))];
        int[] behind = [.. most.Skip(inFront).Order()];
        Rows = (behind.Length + (2 * aside) - 1) / (2 * aside);
        for (int row = 0; row < Rows; row++)
        {
            // Every second row stands in the gaps of the one before, and no row stands on the main street.
            float[] across = [.. Enumerable.Range(0, aside).Select(column => (column + (row % 2 == 0 ? 0.5f : 1)) * apart).SelectMany(x => (float[])[-x, x]).Order()];
            float y = across.Min(x => Behind(placed, x, SmallReach)) - spare;
            foreach ((int lot, float x) in behind.Skip(row * 2 * aside).Zip(across))
            {
                _lots[lot] = (new Vector2(x, y), SmallReach, plots[lot]);
            }

            placed.AddRange(across.Select(x => (new Vector2(x, y), SmallReach)));
        }

        Square = new Vector2(0, -(Ground.TileHeight * (reach + Street + SquareReach)) - (spare / 2));
        placed.Add((Square, SquareReach));
        Keep = new Vector2(0, Behind(placed, 0, KeepReach) + (Ground.TileHeight * (Street - 0.1f)));
        WallFoot = placed.Append((Keep, KeepReach)).Min(place => place.Item1.Y - (place.Item2 * Ground.TileHeight)) - 12;
        FrontWallFoot = (reach * Ground.TileHeight) + 76;
        Gate = -apart / 2;
        Width = 2 * ((aside * apart) + (reach * Ground.TileWidth));
        Vector2[] corners = [new(Gate, FrontWallFoot + 40), new(Gate, 0), new(0, -Ground.TileHeight * (reach + (Street / 2))), new(0, WallFoot)];
        _street = [.. corners.Select(Ground.FromView)];
    }

    /// <summary>How many rows lie behind the front one.</summary>
    public int Rows { get; }

    /// <summary>Of all lots together.</summary>
    public float Width { get; }

    /// <summary>The middle of the square in front of the keep.</summary>
    public Vector2 Square { get; }

    /// <summary>The middle of the keep, behind the square.</summary>
    public Vector2 Keep { get; }

    /// <summary>How far down the wall behind the town stands, straight across the view.</summary>
    public float WallFoot { get; }

    /// <summary>The same for the wall at the front.</summary>
    public float FrontWallFoot { get; }

    /// <summary>How far to the right the gate in that wall is.</summary>
    public float Gate { get; }

    /// <summary>What has to be seen from the towers of the wall behind the town down to the gate at the front.</summary>
    public (float Top, float Bottom) Heights => (WallFoot - 104, FrontWallFoot - 8);

    public Vector2 CentreOf(int lot) => _lots[lot].Centre;

    /// <summary>How far a lot reaches from its middle along the ground, in tiles.</summary>
    public float ReachOf(int lot) => _lots[lot].Reach;

    /// <summary>The corners of a lot: at the back, on the right, in front and on the left.</summary>
    public Vector2[] CornersOf(int lot) => CornersAround(_lots[lot].Centre, _lots[lot].Reach);

    /// <summary>The middle of each plot of a lot.</summary>
    public Vector2[] PlotsOf(int lot)
    {
        (Vector2 centre, float reach, int plots) = _lots[lot];
        return [.. PlacesFor(plots).Places.Select(place => centre + Ground.ToView(place.X * reach, place.Y * reach))];
    }

    /// <summary>How large the buildings of a lot are, in tiles. A few of them on a large lot do not fill it.</summary>
    public float SizeOn(int lot) => Math.Min(1.35f, PlacesFor(_lots[lot].Plots).Size * _lots[lot].Reach);

    /// <summary>The corners of the ground of one plot.</summary>
    public Vector2[] CornersOf(int lot, int plot) => CornersAround(PlotsOf(lot)[plot], PlotReach * SizeOn(lot));

    /// <summary>Whether a point of the ground is on the main street or the square.</summary>
    /// <param name="beside">How far from their edge it may be, in tiles.</param>
    public bool IsPaved(Vector2 at, float beside = 0)
    {
        Vector2 fromSquare = (at - Ground.FromView(Square)).Abs();
        return Math.Max(fromSquare.X, fromSquare.Y) < SquareReach + beside
            || Enumerable.Range(0, _street.Length - 1).Any(corner => DistanceTo(_street[corner], _street[corner + 1]) < 0.25f + beside);

        float DistanceTo(Vector2 from, Vector2 to)
        {
            Vector2 way = to - from;
            return at.DistanceTo(from + (way * Math.Clamp((at - from).Dot(way) / way.LengthSquared(), 0, 1)));
        }
    }

    /// <summary>Where small houses can stand, between everything else and the walls. Those closest to the wall behind the town come first.</summary>
    /// <param name="view">What the picture shows.</param>
    /// <param name="hasKeep">Whether they have to leave room for one.</param>
    public IEnumerable<Vector2> HousesIn(Rect2 view, bool hasKeep)
    {
        const float House = 0.46f;
        const float Apart = 0.98f;
        for (float y = WallFoot + 20; y < FrontWallFoot - 60; y += Apart * Ground.TileHeight / 2)
        {
            int line = Mathf.RoundToInt((y - WallFoot) / (Apart * Ground.TileHeight / 2));
            float first = Mathf.Ceil((view.Position.X + 30) / (Apart * Ground.TileWidth)) * Apart * Ground.TileWidth;
            for (float x = first + (line % 2 * Apart * Ground.TileWidth / 2); x < view.End.X - 30; x += Apart * Ground.TileWidth)
            {
                Vector2 at = new(x, y);
                bool isFree = Enumerable.Range(0, _lots.Length).All(lot => Between(at, _lots[lot].Centre) > _lots[lot].Reach + House && !IsUnderName(at, lot))
                    && (!hasKeep || Between(at, Keep) > KeepReach + House) && !IsPaved(Ground.FromView(at), House);
                if (isFree)
                {
                    yield return at;
                }
            }
        }
    }

    /// <summary>Whether a point lies on one of the lots.</summary>
    public bool IsOnLot(Vector2 at) => Array.Exists(_lots, lot => Between(at, lot.Centre) < lot.Reach);

    /// <summary>The names of the front row stand at its front corners or below them.</summary>
    private bool IsUnderName(Vector2 at, int lot)
    {
        Vector2 corner = _lots[lot].Centre + new Vector2(0, _lots[lot].Reach * Ground.TileHeight);
        return Math.Abs(at.X - corner.X) < 110 && at.Y > corner.Y - 30 && at.Y < corner.Y + 50;
    }

    /// <summary>How far down the middle of something can be at most that stands behind everything else.</summary>
    private static float Behind(List<(Vector2 Centre, float Reach)> placed, float x, float reach) => placed.Min(other =>
        other.Centre.Y - (Ground.TileHeight * Math.Max(0, other.Reach + reach + Street - (Math.Abs(x - other.Centre.X) / Ground.TileWidth))));

    /// <summary>How far one point of the view is from another along the axes of the ground, in tiles.</summary>
    private static float Between(Vector2 one, Vector2 other)
    {
        Vector2 way = Ground.FromView(one - other).Abs();
        return Math.Max(way.X, way.Y);
    }

    private static Vector2[] CornersAround(Vector2 centre, float reach)
    {
        Vector2 half = new(reach * Ground.TileWidth, reach * Ground.TileHeight);
        return [centre - new Vector2(0, half.Y), centre + new Vector2(half.X, 0), centre + new Vector2(0, half.Y), centre - new Vector2(half.X, 0)];
    }

    /// <summary>Where the buildings of a lot stand, and how large they are, as shares of how far it reaches. The front corner is for its name.</summary>
    private static (Vector2[] Places, float Size) PlacesFor(int count)
    {
        // As many rows as columns, so that they stay on the lot however many there are.
        int side = Mathf.CeilToInt(Mathf.Sqrt(count));
        const float Across = 1.3f;
        return count switch
        {
            <= 1 => ([new(-0.2f, -0.2f)], 1.1f),
            2 => ([new(-0.45f, 0.4f), new(0.4f, -0.45f)], 0.95f),
            3 => ([new(-0.48f, -0.48f), new(0.5f, -0.46f), new(-0.46f, 0.5f)], 0.88f),
            4 => ([new(-0.47f, -0.47f), new(0.47f, -0.47f), new(-0.47f, 0.47f), new(0.47f, 0.47f)], 0.85f),
            5 => ([new(-0.6f, -0.6f), new(0.6f, -0.6f), Vector2.Zero, new(-0.6f, 0.6f), new(0.6f, 0.6f)], 0.66f),
            _ => ([.. Enumerable.Range(0, count).Select(plot => (new Vector2(plot % side, plot / side) * Across / (side - 1)) - (Vector2.One * Across / 2))], 0.9f * Across / (side - 1)),
        };
    }
}
