using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>What the map shows of one tile.</summary>
/// <param name="Hash">Any number that stays the same for this tile. It decides where its trees stand.</param>
/// <param name="Fog">How much darker it is, from 0 to 1.</param>
/// <param name="IsBare">Nothing grows here, because something else stands here.</param>
/// <param name="IsUnknown">Nobody has ever seen it, so it lies in the dark.</param>
internal readonly record struct Land(Color Color, LandShape Shape, uint Hash, float Fog = 0, bool IsBare = false, bool IsUnknown = false);

/// <summary>
/// Draws the land of the map: ground whose colours flow into each other, roads, and what grows or rises on it. Neither of them
/// shows where one tile ends and the next begins.
/// </summary>
/// <param name="ground">For the ground itself.</param>
/// <param name="flat">For what lies on it, like roads and darkness. It lies in front of all ground, because a road reaches over the edges of its tile.</param>
/// <param name="growth">For everything that rises above the ground. It lies in front of both.</param>
/// <param name="step">How far apart the middles of two tiles are, in the tiles of <see cref="Ground"/>.</param>
internal sealed class LandPainter(Brush ground, Brush flat, Brush growth, float step)
{
    private static readonly Color Sand = new("cdbd8c");
    private static readonly (int X, int Y)[] Around = [(-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0)];
    private readonly Scenery _scenery = new(growth) { Outline = 0.9f };

    /// <summary>Paints a square of tiles, the farthest first.</summary>
    /// <param name="first">Its farthest tile, which the numbers of the tiles count on from.</param>
    /// <param name="landAt">What is where. It is also asked about the tiles next to the square.</param>
    public void Paint(Vector2I first, int size, Func<int, int, Land> landAt)
    {
        // Two more on each side: the corners of the outermost tiles belong to four tiles, and a road has the colour of its neighbours.
        int side = size + 4;
        Land[] lands = new Land[side * side];
        for (int index = 0; index < lands.Length; index++)
        {
            lands[index] = landAt(first.X + (index % side) - 2, first.Y + (index / side) - 2);
        }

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
            PaintDark(lands, side, index, middle);
            if (lands[index] is { IsBare: false, IsUnknown: false })
            {
                PaintGrowth(lands, side, index, middle);
            }
        });

        void ForEach(Action<int, Vector2> paint)
        {
            for (int sum = 0; sum <= 2 * (size - 1); sum++)
            {
                for (int x = Math.Max(0, sum - size + 1); x <= Math.Min(sum, size - 1); x++)
                {
                    paint(((sum - x + 2) * side) + x + 2, new Vector2(first.X + x, first.Y + sum - x) * step);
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

    /// <summary>
    /// Under the edge of the darkness the land goes on like that beside it. Otherwise every lake would seem to end where nobody
    /// has seen more of it.
    /// </summary>
    private static void GuessUnknown(Land[] lands, int side)
    {
        Land[] seen = [.. lands];
        for (int y = 1; y < side - 1; y++)
        {
            for (int x = 1; x < side - 1; x++)
            {
                int index = (y * side) + x;
                if (seen[index].IsUnknown)
                {
                    int known = Array.FindIndex(Around, way => !seen[index + way.X + (way.Y * side)].IsUnknown);
                    if (known >= 0)
                    {
                        Land beside = seen[index + Around[known].X + (Around[known].Y * side)];
                        lands[index] = beside with { Shape = beside.Shape == LandShape.Water ? LandShape.Water : LandShape.Plain, IsUnknown = true };
                    }
                }
            }
        }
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

        // Large quiet surfaces look like paint. A little unrest makes them land.
        return color.Darkened(land.Hash % 16 / 15f * (isWater ? 0.02f : 0.05f)).Darkened(land.Fog);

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
            corners[corner] = new Point(
                Ground.ToView(middle.X + (dx * step / 2), middle.Y + (dy * step / 2)),
                (dry[index] + dry[second] + dry[third] + dry[fourth]) / 4,
                (wet[index] + wet[second] + wet[third] + wet[fourth]) / 4,
                (Wetness(index) + Wetness(second) + Wetness(third) + Wetness(fourth)) / 4);
        }

        // Halfway between its own and what is around it. A sharp middle would look like a star.
        Point centre = new(
            Ground.ToView(middle.X, middle.Y),
            (dry[index] / 2) + ((corners[0].Dry + corners[1].Dry + corners[2].Dry + corners[3].Dry) / 8),
            (wet[index] / 2) + ((corners[0].Wet + corners[1].Wet + corners[2].Wet + corners[3].Wet) / 8),
            (Wetness(index) / 2) + ((corners[0].Wetness + corners[1].Wetness + corners[2].Wetness + corners[3].Wetness) / 8));
        for (int corner = 0; corner < 4; corner++)
        {
            Point from = corners[corner];
            Point to = corners[(corner + 1) % 4];
            ground.Fan(centre.At, centre.Dry, [(from.At, from.Dry), (to.At, to.Dry)], isClosed: false);
            Flood(centre, from, to, 0.4f, point => point.Dry.Lerp(Sand.Darkened(lands[index].Fog), 0.75f));
            Flood(centre, from, to, 0.5f, point => point.Wet);
        }

        float Wetness(int tile) => lands[tile].Shape == LandShape.Water ? 1 : 0;
    }

    /// <summary>The darkness begins softly.</summary>
    private void PaintDark(Land[] lands, int side, int index, Vector2 middle)
    {
        Span<(Vector2 At, Color Color)> corners = stackalloc (Vector2, Color)[4];
        ReadOnlySpan<(int X, int Y)> ways = [(-1, -1), (1, -1), (1, 1), (-1, 1)];
        float sum = 0;
        for (int corner = 0; corner < 4; corner++)
        {
            (int dx, int dy) = ways[corner];
            float dark = (Dark(index) + Dark(index + dx) + Dark(index + (dy * side)) + Dark(index + dx + (dy * side))) / 4;
            corners[corner] = (Ground.ToView(middle.X + (dx * step / 2), middle.Y + (dy * step / 2)), new Color(0, 0, 0, dark));
            sum += dark;
        }

        if (sum > 0)
        {
            flat.Fan(Ground.ToView(middle.X, middle.Y), new Color(0, 0, 0, (Dark(index) / 2) + (sum / 8)), corners);
        }

        float Dark(int tile) => lands[tile].IsUnknown ? 1 : 0;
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
            new Scenery(flat) { Fog = land.Fog }.Wave(middle, 0.55f, land.Color);
        }

        if (land.Shape != LandShape.Road)
        {
            return;
        }

        const float Half = 0.085f;
        Color color = land.Color.Darkened(land.Fog);
        Color edge = color.Darkened(0.22f);
        flat.Disc(middle, Half * 1.25f, edge, corners: 10);
        Lines(Half * 1.25f, edge);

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

        Lines(Half, color);
        flat.Disc(middle, Half, color, corners: 10);

        void Lines(float half, Color paint)
        {
            foreach ((int dx, int dy) in Around)
            {
                // Where two roads meet at a corner, the short way across would only make them wide.
                if (IsRoad(dx, dy) && (dx == 0 || dy == 0 || (!IsRoad(dx, 0) && !IsRoad(0, dy))))
                {
                    Vector2 to = middle + (new Vector2(dx, dy) * step / 2);
                    Vector2 aside = new Vector2(-dy, dx).Normalized() * half;
                    flat.Quad(View(middle - aside), View(middle + aside), View(to + aside), View(to - aside), paint, paint);
                }
            }
        }

        bool IsRoad(int dx, int dy) => lands[index + dx + (dy * side)].Shape == LandShape.Road;

        static Vector2 View(Vector2 at) => Ground.ToView(at.X, at.Y);
    }

    private void PaintGrowth(Land[] lands, int side, int index, Vector2 middle)
    {
        Land land = lands[index];
        uint hash = land.Hash;
        _scenery.Fog = land.Fog;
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
            case LandShape.Hills when hash % 3 != 0:
                _scenery.Hill(middle + (new Vector2(Part(0) - 0.25f, Part(4) - 0.25f) * step), 0.8f + (0.5f * Part(8)), land.Color.Lightened(0.08f * Part(12)));
                break;
            case LandShape.Peaks:
                // Higher in the middle of a range than at its edge.
                int beside = Around.Count(way => lands[index + way.X + (way.Y * side)].Shape == LandShape.Peaks);
                _scenery.Peak(middle + (new Vector2(Part(0) - 0.25f, Part(4) - 0.25f) * step), 0.42f + (0.045f * beside) + (0.12f * Part(8)), land.Color, (int)(hash % 101));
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
    }

    /// <param name="Wetness">0 on dry land, 1 on the water.</param>
    private readonly record struct Point(Vector2 At, Color Dry, Color Wet, float Wetness);
}
