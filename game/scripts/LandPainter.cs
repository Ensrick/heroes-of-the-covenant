using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>What the map shows of one tile.</summary>
/// <param name="Hash">Any number that stays the same for this tile. It decides where its trees stand.</param>
/// <param name="Fog">How much darker it is, from 0 to 1.</param>
/// <param name="IsBare">Nothing grows here, because something else stands here.</param>
/// <param name="IsUnknown">Nobody has ever seen it, so it lies under the mist.</param>
/// <param name="Haze">How pale it is, from 0 to 1, because nobody watches it.</param>
/// <param name="Wave">From -1 to 1. Neighbours have almost the same, so that wide meadows are not all of one green.</param>
/// <param name="Tint">How the land differs here, which <paramref name="Color"/> already contains. Null where it is as usual.</param>
/// <param name="RoadEnd">Where its road ends at the gate of a place, seen from the middle of the tile. Null if it goes on.</param>
/// <param name="IsRoadPainted">The picture of a place shows the road that is here.</param>
internal readonly record struct Land(
    Color Color, LandShape Shape, uint Hash, float Fog = 0, bool IsBare = false, bool IsUnknown = false, float Haze = 0, float Wave = 0, LandTint? Tint = null,
    bool IsDeep = false, int Surface = -1, float Shade = 1, Vector2? RoadEnd = null, bool IsRoadPainted = false)
{
    /// <summary>Land that somebody has seen, but does not see now.</summary>
    public const float RememberedHaze = 0.42f;
    public const float RememberedFog = 0.16f;

    /// <summary>What has never been seen, on the map and on the small map.</summary>
    public static readonly Color Unknown = new("2b303a");
    private static readonly Color HazeColor = new("5a6272");

    /// <summary>
    /// How dark and how pale land is that somebody has seen, but does not see now. Where the open ground is darker than any land of the
    /// open set, like black sand, there is more mist and less night on all of it. Otherwise it would look nearly the same as before, and
    /// nobody would see where their sight ends.
    /// </summary>
    /// <param name="tint">How the land differs there, or null.</param>
    public static (float Fog, float Haze) Remembered(LandTint? tint)
    {
        const float Dark = 87 / 255f;
        const float Darkest = 72 / 255f;
        Color ground = LandColors.Fit(LandPainter.Grass, tint, LandShape.Meadow);
        float share = tint is null ? 0 : Math.Clamp((Dark - (0.299f * ground.R) - (0.587f * ground.G) - (0.114f * ground.B)) / (Dark - Darkest), 0, 1);
        return (RememberedFog * (1 - share), RememberedHaze + (0.25f * share));
    }

    /// <summary>What something of this colour looks like from afar, in the dark or in the haze.</summary>
    public static Color Dim(Color color, float fog, float haze) => haze > 0 ? color.Lerp(new Color(HazeColor, color.A), haze).Darkened(fog) : color.Darkened(fog);

    public Color Dim(Color color) => Dim(color, Fog, Haze);

    /// <summary>What something that belongs to a kind of land looks like here, like the grass on a hill, which belongs to a meadow.</summary>
    /// <param name="usual">Its colour where the land is as usual.</param>
    public Color Fit(Color usual, LandShape kind) => LandColors.Fit(usual, Tint, kind);
}

/// <summary>
/// Draws the land of the map: ground whose colours flow into each other, roads, and what grows or rises on it. Neither of them
/// shows where one tile ends and the next begins.
/// </summary>
/// <param name="ground">For the ground itself.</param>
/// <param name="flat">For what lies on it, like roads. It lies in front of all ground, because a road reaches over the edges of its tile.</param>
/// <param name="growth">For everything that rises above the ground. It lies in front of both.</param>
/// <param name="veil">For what hides the land that nobody has seen. It lies in front of everything that grows.</param>
/// <param name="mist">For the banks of mist on top of that.</param>
/// <param name="step">How far apart the middles of two tiles are, in the tiles of <see cref="Ground"/>.</param>
internal sealed class LandPainter(Brush ground, Brush flat, Brush growth, Brush veil, Brush mist, float step)
{
    /// <summary>How many tiles beyond a square decide what it looks like. The colour of a corner comes from two tiles on each side, and theirs from those beside them.</summary>
    public const int Beyond = 3;
    private static readonly Color Sand = new("cdbd8c");
    private static readonly Color Rock = new("6a5850");
    internal Brush? Dry { get; set; }

    /// <summary>Grows on the hills.</summary>
    internal static readonly Color Grass = new("6f9a4d");
    private static readonly (int X, int Y)[] Around = [(-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0)];
    private readonly Scenery _scenery = new(growth) { Outline = 0.9f };

    /// <summary>Paints a square of tiles, the farthest first.</summary>
    /// <param name="first">Its farthest tile, which the numbers of the tiles count on from.</param>
    /// <param name="landAt">What is where. It is also asked about the tiles next to the square.</param>
    public Land[] Paint(Vector2I first, int size, Func<int, int, Land> landAt)
    {
        int side = size + (2 * Beyond);
        Land[] lands = new Land[side * side];
        for (int index = 0; index < lands.Length; index++)
        {
            Land land = landAt(first.X + (index % side) - Beyond, first.Y + (index / side) - Beyond);
            lands[index] = land.IsUnknown ? new Land(Land.Unknown, LandShape.Plain, land.Hash, IsUnknown: true) : land;
        }

        // Twice, because the mist is not thick before the third tile.
        GuessUnknown(lands, side);
        GuessUnknown(lands, side);
        Color[] dry = new Color[lands.Length];
        Color[] wet = new Color[lands.Length];
        for (int y = 1; y < side - 1; y++)
        {
            for (int x = 1; x < side - 1; x++)
            {
                int index = (y * side) + x;
                dry[index] = ColorOf(lands, side, index, isWater: false);
                wet[index] = ColorOf(lands, side, index, isWater: true);
            }
        }

        ForEach((index, middle) =>
        {
            PaintGround(lands, dry, wet, side, index, middle);
            PaintFlat(lands, side, index, middle);
            if (lands[index] is { IsBare: false, IsUnknown: false })
            {
                PaintGrowth(lands, side, index, middle);
            }

            PaintMist(lands, side, index, middle);
        });

        return lands;

        void ForEach(Action<int, Vector2> paint)
        {
            for (int sum = 0; sum <= 2 * (size - 1); sum++)
            {
                for (int x = Math.Max(0, sum - size + 1); x <= Math.Min(sum, size - 1); x++)
                {
                    paint(((sum - x + Beyond) * side) + x + Beyond, new Vector2(first.X + x, first.Y + sum - x) * step);
                }
            }
        }
    }

    /// <summary>The same for a tile wherever and whenever it is asked for.</summary>
    public static uint HashOf(int x, int y)
    {
        uint hash = ((uint)x * 73856093) ^ ((uint)y * 19349663);
        hash = (hash ^ (hash >> 13)) * 0x5bd1e995;
        return hash ^ (hash >> 15);
    }

    /// <summary>More or less grass grows on a hill.</summary>
    /// <param name="chance">From 0 to a half.</param>
    public static Color HillColor(Land land, float chance) => land.Color.Lerp(land.Fit(Grass, LandShape.Meadow), 0.2f + (0.3f * chance));

    /// <summary>
    /// Under the edge of the mist the land goes on like that beside it. Otherwise every lake would seem to end where nobody has
    /// seen more of it.
    /// </summary>
    private static void GuessUnknown(Land[] lands, int side)
    {
        Land[] seen = [.. lands];
        for (int y = 1; y < side - 1; y++)
        {
            for (int x = 1; x < side - 1; x++)
            {
                int index = (y * side) + x;
                if (!IsClear(seen[index]))
                {
                    int known = Array.FindIndex(Around, way => IsClear(seen[index + way.X + (way.Y * side)]));
                    if (known >= 0)
                    {
                        Land beside = seen[index + Around[known].X + (Around[known].Y * side)];
                        lands[index] = beside with { Shape = beside.Shape == LandShape.Water ? LandShape.Water : LandShape.Plain, Hash = seen[index].Hash, IsUnknown = true, IsBare = true };
                    }
                }
            }
        }

        // What has been guessed is bare, and nothing else that is unknown.
        static bool IsClear(Land land) => !land.IsUnknown || land.IsBare;
    }

    /// <summary>
    /// What the ground looks like there if it is dry, or if it is under water. Where it is the other of the two it looks like the
    /// land around it, so that a coast has the right colours on both sides. A road lies on the land beside it and does not colour it.
    /// </summary>
    private static Color ColorOf(Land[] lands, int side, int index, bool isWater)
    {
        Land land = lands[index];
        Color color = land.Color;
        if (!IsPlain(land))
        {
            Color sum = new(0, 0, 0, 0);
            int count = 0;
            foreach ((int dx, int dy) in Around)
            {
                Land beside = lands[index + dx + (dy * side)];
                if (IsPlain(beside))
                {
                    sum += beside.Color;
                    count++;
                }
            }

            color = count > 0 ? sum / count : color;
        }

        // Large quiet surfaces look like paint. A little unrest and wide waves of lighter and darker land make them land.
        float wave = land.Wave * (isWater ? 0.03f : 0.09f);
        color = wave > 0 ? color.Lightened(wave) : color.Darkened(-wave);
        return land.Dim(color.Darkened(land.Hash % 16 / 15f * (isWater ? 0.02f : 0.05f)));

        bool IsPlain(Land other) => isWater ? other.Shape == LandShape.Water : other.Shape is not (LandShape.Road or LandShape.Water);
    }

    /// <summary>Four triangles around the middle of a tile. Their corners belong to all tiles that meet there, so no edge shows.</summary>
    private void PaintGround(Land[] lands, Color[] dry, Color[] wet, int side, int index, Vector2 middle)
    {
        // Each corner, and the other three tiles that meet there.
        Span<Point> corners = stackalloc Point[4];
        ReadOnlySpan<(int X, int Y)> ways = [(-1, -1), (1, -1), (1, 1), (-1, 1)];
        for (int corner = 0; corner < 4; corner++)
        {
            (int dx, int dy) = ways[corner];
            int second = index + dx;
            int third = index + (dy * side);
            int fourth = third + dx;

            // A coast that only follows the tiles would be as straight as a ruler. All four tiles find the same number here.
            float wetness = (Wetness(index) + Wetness(second) + Wetness(third) + Wetness(fourth)) / 4;
            uint chance = lands[Math.Max(Math.Max(index, second), Math.Max(third, fourth))].Hash;
            corners[corner] = new Point(
                Ground.ToView(middle.X + (dx * step / 2), middle.Y + (dy * step / 2)),
                Around16(dry, index, dx, dy * side),
                Around16(wet, index, dx, dy * side),
                wetness is > 0 and < 1 ? wetness + (((chance >> 9 & 15) / 15f) - 0.5f) * 0.3f : wetness,
                (Depth(index) + Depth(second) + Depth(third) + Depth(fourth)) / Math.Max(1, wetness * 4));
        }

        // Halfway between its own and what is around it. A sharp middle would look like a star.
        Point centre = new(
            Ground.ToView(middle.X, middle.Y),
            Around9(dry, index, side),
            Around9(wet, index, side),
            (Wetness(index) / 2) + ((corners[0].Wetness + corners[1].Wetness + corners[2].Wetness + corners[3].Wetness) / 8),
            Wetness(index) > 0 ? Depth(index) : Math.Max(Math.Max(corners[0].Cliff, corners[1].Cliff), Math.Max(corners[2].Cliff, corners[3].Cliff)));
        for (int corner = 0; corner < 4; corner++)
        {
            Point from = corners[corner];
            Point to = corners[(corner + 1) % 4];
            (Dry ?? ground).Fan(centre.At, centre.Dry, [(from.At, from.Dry), (to.At, to.Dry)], isClosed: false);
            if (Dry is null)
            {
                Flood(centre, from, to, 0.4f, point => point.Dry.Lerp(lands[index].Dim(Sand), 0.75f));
            }
            else if (Math.Max(centre.Wetness, Math.Max(from.Wetness, to.Wetness)) > 0.34f
                && Math.Min(centre.Wetness, Math.Min(from.Wetness, to.Wetness)) < 0.58f)
            {
                // The land's colour shows through the strand or ledge. Depth comes from the same water the pathfinder sees.
                Flood(centre, from, to, 0.34f, point => Bank(point, 1.28f));
                Flood(centre, from, to, 0.39f, point => Bank(point, 0.86f));
                Flood(centre, from, to, 0.46f, point => Bank(point, 0.49f));
            }

            Flood(centre, from, to, 0.5f, point => point.Wet.Lightened(0.3f));
            Flood(centre, from, to, 0.58f, point => point.Wet);
        }

        float Wetness(int tile) => lands[tile].Shape == LandShape.Water ? 1 : 0;
        float Depth(int tile) => lands[tile].IsDeep ? 1 : 0;

        Color Bank(Point point, float light)
        {
            Color beach = point.Dry.Lerp(lands[index].Dim(Sand), light > 1 ? 0.42f : 0.72f);
            Color ledge = point.Dry.Lerp(lands[index].Dim(Rock), 0.52f);
            return beach.Lerp(new Color(ledge.R * light, ledge.G * light, ledge.B * light), point.Cliff);
        }

        // The colour of a corner of a tile, from the four tiles that meet there and a little of the twelve around them. Only the
        // four would leave streaks where one kind of land goes over into another.
        static Color Around16(Color[] colors, int tile, int aside, int along)
        {
            Color sum = new(0, 0, 0, 0);
            for (int x = -1; x <= 2; x++)
            {
                for (int y = -1; y <= 2; y++)
                {
                    sum += colors[tile + (x * aside) + (y * along)] * (x is 0 or 1 ? 3 : 1) * (y is 0 or 1 ? 3 : 1);
                }
            }

            return sum / 64;
        }

        static Color Around9(Color[] colors, int tile, int side)
        {
            Color sum = new(0, 0, 0, 0);
            for (int x = -1; x <= 1; x++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    sum += colors[tile + x + (y * side)] * (x == 0 ? 2 : 1) * (y == 0 ? 2 : 1);
                }
            }

            return sum / 16;
        }
    }

    /// <summary>What nobody has seen lies under mist, which begins softly and has lighter and darker banks.</summary>
    private void PaintMist(Land[] lands, int side, int index, Vector2 middle)
    {
        Span<(Vector2 At, Color Color)> corners = stackalloc (Vector2, Color)[4];
        ReadOnlySpan<(int X, int Y)> ways = [(-1, -1), (1, -1), (1, 1), (-1, 1)];
        float sum = 0;
        for (int corner = 0; corner < 4; corner++)
        {
            (int dx, int dy) = ways[corner];
            float thick = 0;
            for (int x = -1; x <= 2; x++)
            {
                for (int y = -1; y <= 2; y++)
                {
                    thick += Hidden(index + (x * dx) + (y * dy * side)) * (x is 0 or 1 ? 3 : 1) * (y is 0 or 1 ? 3 : 1) / 64f;
                }
            }

            corners[corner] = (Ground.ToView(middle.X + (dx * step / 2), middle.Y + (dy * step / 2)), new Color(Land.Unknown, thick));
            sum += thick;
        }

        if (sum > 0)
        {
            veil.Fan(Ground.ToView(middle.X, middle.Y), new Color(Land.Unknown, Math.Min(1, (Hidden(index) / 2) + (sum / 8))), corners);
        }

        uint hash = lands[index].Hash;
        if (!lands[index].IsUnknown)
        {
            return;
        }

        // At the edge it drifts over the land beside it a little. Farther inside a few large banks are enough.
        Vector2 known = Vector2.Zero;
        foreach ((int dx, int dy) in Around)
        {
            known += new Vector2(dx, dy) * (1 - Hidden(index + dx + (dy * side)));
        }

        bool isEdge = known != Vector2.Zero;
        if (hash % (isEdge ? 2 : 5) != 0)
        {
            return;
        }

        Vector2 at = middle + (((new Vector2(hash >> 5 & 15, hash >> 9 & 15) / 15) - (Vector2.One / 2) + (known.Normalized() * 0.35f)) * step);
        float radius = step * (isEdge ? 1.1f + (0.5f * (hash >> 13 & 15) / 15) : 1.9f + (1.3f * (hash >> 13 & 15) / 15));
        Bank(at, radius, new Color("3a414e"), isEdge ? 0.5f : 0.6f);

        // Its upper left side catches the light.
        Bank(at - new Vector2(radius * 0.3f, 0), radius * 0.6f, new Color("4d5666"), 0.45f);

        void Bank(Vector2 where, float wide, Color color, float thick) => mist.Disc(where, wide, new Color(color, thick), new Color(color, 0), corners: 14);

        float Hidden(int tile) => lands[tile].IsUnknown ? 1 : 0;
    }

    /// <summary>Paints the part of a triangle that is wetter than this, with a straight shore.</summary>
    private void Flood(Point first, Point second, Point third, float from, Func<Point, Color> colorOf)
    {
        ReadOnlySpan<Point> corners = [first, second, third];
        Span<(Vector2 At, Color Color)> shape = stackalloc (Vector2, Color)[4];
        int count = 0;
        for (int corner = 0; corner < 3; corner++)
        {
            Point here = corners[corner];
            Point next = corners[(corner + 1) % 3];
            if (here.Wetness > from)
            {
                shape[count++] = (here.At, colorOf(here));
            }

            if (here.Wetness > from != next.Wetness > from)
            {
                float part = (from - here.Wetness) / (next.Wetness - here.Wetness);
                shape[count++] = (here.At.Lerp(next.At, part), colorOf(here).Lerp(colorOf(next), part));
            }
        }

        if (count >= 3)
        {
            ground.Fan(shape[0].At, shape[0].Color, shape[1..count], isClosed: false);
        }
    }

    /// <summary>Roads lead to every road beside them, and light lines lie on the water.</summary>
    private void PaintFlat(Land[] lands, int side, int index, Vector2 middle)
    {
        Land land = lands[index];
        if (land.Shape == LandShape.Water && land.Hash % 5 == 0)
        {
            new Scenery(flat) { Fog = land.Fog, Haze = land.Haze }.Wave(middle, 0.55f, land.Color);
        }

        if (land.Shape != LandShape.Road || land.IsRoadPainted)
        {
            return;
        }

        PaintRoad(lands, side, index, middle);
    }

    /// <summary>
    /// The part of a road that lies on one tile. It bends from one edge to the next instead of turning in the middle, and never
    /// crosses an edge exactly in its middle, so nobody sees the tiles under it. Both tiles find the same point on their edge, and
    /// the road crosses it straight there, so the parts fit together.
    /// </summary>
    private void PaintRoad(Land[] lands, int side, int index, Vector2 middle)
    {
        const float Half = 0.085f;
        const int Parts = 7;
        Land land = lands[index];
        Color color = land.Dim(land.Color);
        Color edge = color.Darkened(0.22f);

        // Where two roads meet at a corner, the short way across would only make them wide.
        (Vector2 At, Vector2 In, Color Color)[] ends = [.. Around.Where(way => IsRoad(way.X, way.Y) && (way.X == 0 || way.Y == 0 || (!IsRoad(way.X, 0) && !IsRoad(0, way.Y)))).Select(EndAt)];

        // A road that leads nowhere is lost in the grass. One that leads to a place goes on under its walls, or ends at its gate.
        bool isThrough = ends.Length == 2 && land.RoadEnd is null;
        Vector2 goal = middle + (land.RoadEnd ?? Vector2.Zero);
        bool isLost = ends.Length == 1 && !land.IsBare;
        (Vector2 At, Vector2 Along, Color Color)[][] lines = isThrough ? [CurveBetween(ends[0], ends[1])] : [.. ends.Select(end => CurveBetween(end, (goal, Vector2.Zero, color)))];
        if (!isThrough && !isLost)
        {
            flat.Disc(goal, Half * 1.7f, edge, new Color(edge, 0), corners: 12);
        }

        foreach ((Vector2, Vector2, Color)[] line in lines)
        {
            Strip(line, Half * 0.9f, Half * 1.7f, darker: 0.22f, thick: 1, thin: 0);
            Strip(line, -Half * 0.9f, -Half * 1.7f, darker: 0.22f, thick: 1, thin: 0);
        }

        // Where four of them meet, they are a square and not a net. Each paints its own quarter of it, because what lies beside
        // it is painted later.
        ReadOnlySpan<(int X, int Y)> ways = [(-1, -1), (1, -1), (1, 1), (-1, 1)];
        foreach ((int dx, int dy) in ways)
        {
            if (IsRoad(dx, 0) && IsRoad(0, dy) && IsRoad(dx, dy))
            {
                Vector2 corner = new Vector2(dx, dy) * step / 2;
                flat.Quad(View(middle), View(middle + new Vector2(corner.X, 0)), View(middle + corner), View(middle + new Vector2(0, corner.Y)), color, color);
            }
        }

        foreach ((Vector2, Vector2, Color)[] line in lines)
        {
            Strip(line, -Half, Half, darker: 0, thick: 1, thin: 1);
        }

        if (!isThrough && !isLost)
        {
            flat.Disc(goal, Half, color, corners: 12);
        }

        // Carts have left their mark, but not where they turn in all directions.
        foreach ((Vector2, Vector2, Color)[] line in isThrough || ends.Length == 1 ? lines : [])
        {
            Strip(line, -Half * 0.55f, -Half * 0.3f, darker: 0.2f, thick: 0.55f, thin: 0.55f);
            Strip(line, Half * 0.3f, Half * 0.55f, darker: 0.2f, thick: 0.55f, thin: 0.55f);
        }

        // Where the road crosses the edge of the tile, the way from there into the tile, and a colour that both tiles agree on.
        (Vector2 At, Vector2 In, Color Color) EndAt((int X, int Y) way)
        {
            Vector2 to = new(way.X, way.Y);
            Land other = lands[index + way.X + (way.Y * side)];
            Vector2 aside = way.Y > 0 || (way.Y == 0 && way.X > 0) ? new Vector2(-way.Y, way.X) : new Vector2(way.Y, -way.X);
            float wander = (((land.Hash ^ other.Hash) >> 7 & 15) / 15f) - 0.5f;
            return (middle + (((to / 2) + (aside.Normalized() * wander * 0.34f)) * step), -to * step * 0.3f, color.Lerp(other.Dim(other.Color), 0.5f));
        }

        void Strip((Vector2 At, Vector2 Along, Color Color)[] line, float from, float to, float darker, float thick, float thin)
        {
            for (int part = 0; part < Parts; part++)
            {
                (Vector2 firstFrom, Vector2 firstTo, Color first, float here) = Across(part);
                (Vector2 lastFrom, Vector2 lastTo, Color last, float there) = Across(part + 1);

                // The colours change along the road, and how thick they are across it.
                flat.Fan(firstFrom, new Color(first, thick * here), [
                    (lastFrom, new Color(last, thick * there)), (lastTo, new Color(last, thin * there)), (firstTo, new Color(first, thin * here))], isClosed: false);
            }

            (Vector2 From, Vector2 To, Color Color, float Thick) Across(int point)
            {
                (Vector2 at, Vector2 along, Color paint) = line[point];
                Vector2 aside = new Vector2(-along.Y, along.X).Normalized();
                float lost = isLost ? (float)point / Parts : 0;
                float narrow = 1 - (0.5f * lost);
                return (View(at + (aside * from * narrow)), View(at + (aside * to * narrow)), paint.Darkened(darker), 1 - (lost * lost));
            }
        }

        bool IsRoad(int dx, int dy) => lands[index + dx + (dy * side)] is { Shape: LandShape.Road, IsRoadPainted: false };

        (Vector2 At, Vector2 Along, Color Color)[] CurveBetween((Vector2 At, Vector2 In, Color Color) from, (Vector2 At, Vector2 In, Color Color) to)
        {
            (Vector2 first, Vector2 second) = (from.At + from.In, to.At + to.In);
            return [.. Enumerable.Range(0, Parts + 1).Select(point =>
            {
                float part = (float)point / Parts;
                Vector2 along = from.At.BezierDerivative(first, second, to.At, part);
                return (
                    from.At.BezierInterpolate(first, second, to.At, part), along.IsZeroApprox() ? to.At - first : along,
                    part < 0.5f ? from.Color.Lerp(color, part * 2) : color.Lerp(to.Color, (part * 2) - 1));
            })];
        }

        static Vector2 View(Vector2 at) => Ground.ToView(at.X, at.Y);
    }

    private void PaintGrowth(Land[] lands, int side, int index, Vector2 middle)
    {
        Land land = lands[index];
        uint hash = land.Hash;
        (_scenery.Fog, _scenery.Haze) = (land.Fog, land.Haze);
        switch (land.Shape)
        {
            case LandShape.Trees:
                // The farther one first.
                _scenery.Tree(middle + (new Vector2(-0.3f + Part(0), -0.3f + Part(4)) * step), 0.44f + (0.1f * Part(8)), land.Color, (int)(hash % 97));
                if (hash % 4 != 0)
                {
                    _scenery.Tree(middle + (new Vector2(0.15f + (Part(12) * 0.6f), 0.15f + (Part(16) * 0.6f)) * step), 0.4f + (0.14f * Part(20)), land.Color, (int)(hash % 89));
                }

                break;
            case LandShape.Hills:
                // A few large ones, with many smaller ones between them.
                bool isLarge = IsHighest(lands, side, index) && IsFree();
                if (isLarge || hash % 4 != 0)
                {
                    float wide = isLarge ? 2 + Part(8) : 1.05f + (0.7f * Part(8));
                    _scenery.Hill(middle + (new Vector2(Part(0) - 0.25f, Part(4) - 0.25f) * step), wide, HillColor(land, Part(12)));
                }

                break;
            case LandShape.Peaks:
                // Few high mountains and many low ones make a range. All alike they would be a carpet of spikes.
                int beside = Around.Count(way => lands[index + way.X + (way.Y * side)].Shape == LandShape.Peaks);
                bool isHigh = beside >= 4 && IsHighest(lands, side, index) && IsFree();
                float high = isHigh ? 1.25f + (0.5f * Part(8)) : 0.42f + (0.03f * beside) + (0.2f * Part(8));
                _scenery.Peak(middle + (new Vector2(Part(0) - 0.25f, Part(4) - 0.25f) * step), high, land.Color, (int)(hash % 101), hasSnow: isHigh);
                break;
            case LandShape.Reeds:
                _scenery.Reeds(middle + (new Vector2(Part(0) - 0.5f, Part(4) - 0.5f) * step), 0.6f + (0.3f * Part(8)), land.Color);
                break;
            case LandShape.Meadow when hash % 7 == 0:
                _scenery.Reeds(middle + (new Vector2(Part(0) - 0.25f, Part(4) - 0.25f) * step), 0.35f, land.Color.Darkened(0.08f));
                break;
            default:
                break;
        }

        // From 0 to almost a half.
        float Part(int shift) => ((hash >> shift) & 15) / 32f;

        // Something large would cover a road or stand in a place beside it.
        bool IsFree() => Around.All(way => lands[index + way.X + (way.Y * side)] is { IsBare: false, Shape: not LandShape.Road });
    }

    /// <summary>Whether this tile has the largest number among all tiles beside it that look alike. About one in nine has.</summary>
    private static bool IsHighest(Land[] lands, int side, int index)
    {
        Land land = lands[index];
        return Around.All(way => lands[index + way.X + (way.Y * side)] is var other && (other.Shape != land.Shape || other.Hash < land.Hash));
    }

    /// <param name="Wetness">0 on dry land, 1 on the water.</param>
    private readonly record struct Point(Vector2 At, Color Dry, Color Wet, float Wetness, float Cliff);
}
