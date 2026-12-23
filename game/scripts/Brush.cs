using System.Runtime.InteropServices;
using Godot;

namespace Covenant.Game;

/// <param name="At">In tiles, see <see cref="Ground"/>.</param>
internal readonly record struct Ball(Vector3 At, float Radius);

/// <summary>
/// Collects many small shapes and draws all of them at once, which is far faster than one by one. Whatever is added later lies
/// on top.
/// </summary>
internal sealed class Brush
{
    private const int MostCorners = 24;

    /// <summary>The light comes from the upper left.</summary>
    private static readonly Vector2 Light = new Vector2(-0.5f, -0.85f).Normalized();
    private static readonly Vector2[][] Circles = [.. Enumerable.Range(0, MostCorners + 1).Select(CircleOf)];

    private readonly List<Vector2> _points = [];
    private readonly List<Color> _colors = [];
    private readonly List<int> _corners = [];
    private Vector2 _origin;
    private float _size = 1;

    /// <summary>
    /// From now on everything is drawn this large around the point of the view where the middle of the ground was before. It is
    /// for figures that are larger or smaller than the land they stand on.
    /// </summary>
    public void Move(Vector2 origin, float size) => (_origin, _size) = (origin, size);

    public void Clear()
    {
        _points.Clear();
        _colors.Clear();
        _corners.Clear();
    }

    /// <summary>How much has been painted so far.</summary>
    public int Mark => _corners.Count;

    /// <summary>Whether something that was painted between two marks covers a point of the view. Shadows and other thin colours do not count.</summary>
    public bool Covers(Vector2 point, (int From, int To) part)
    {
        for (int corner = part.From; corner < part.To; corner += 3)
        {
            if (_colors[_corners[corner]].A < 0.5f)
            {
                continue;
            }

            (Vector2 first, Vector2 second, Vector2 third) = (_points[_corners[corner]], _points[_corners[corner + 1]], _points[_corners[corner + 2]]);
            if (Math.Abs((second - first).Cross(third - first)) < 0.01f)
            {
                // It has collapsed to a line, and no pixel shows of it.
                continue;
            }

            float one = (second - first).Cross(point - first);
            float two = (third - second).Cross(point - second);
            float three = (first - third).Cross(point - third);
            if ((one >= 0 && two >= 0 && three >= 0) || (one <= 0 && two <= 0 && three <= 0))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>What shows of something that was painted between two marks, without shadows and other thin colours.</summary>
    public Rect2 BoundsOf((int From, int To) part)
    {
        (Vector2 least, Vector2 most) = (Vector2.Inf, -Vector2.Inf);
        for (int corner = part.From; corner < part.To; corner++)
        {
            if (_colors[_corners[corner]].A >= 0.5f)
            {
                (least, most) = (least.Min(_points[_corners[corner]]), most.Max(_points[_corners[corner]]));
            }
        }

        return least.X <= most.X ? new Rect2(least, most - least) : default;
    }

    public void DrawOn(CanvasItem item) => DrawOn(item.GetCanvasItem());

    public void DrawOn(Rid item) => DrawOn(item, (0, _corners.Count));

    /// <summary>Only what was added between two marks.</summary>
    public void DrawOn(Rid item, (int From, int To) part)
    {
        if (part.To > part.From)
        {
            RenderingServer.CanvasItemAddTriangleArray(
                item, CollectionsMarshal.AsSpan(_corners)[part.From..part.To], CollectionsMarshal.AsSpan(_points), CollectionsMarshal.AsSpan(_colors),
                uvs: default, bones: default, weights: default, texture: default, count: -1);
        }
    }

    /// <summary>What a skin around some balls looks like, with light on one side and shade on the other.</summary>
    /// <param name="wider">How much wider it is than the balls, in points of the view.</param>
    /// <param name="corners">More of them make it rounder.</param>
    public void Hull(ReadOnlySpan<Ball> balls, Color color, float wider = 0, int corners = 12, bool isFlat = false)
    {
        // A large battle paints ten thousand skins for each picture. So nothing here is worked out twice, and the lists grow once.
        Span<(Vector2 At, float Radius)> discs = stackalloc (Vector2, float)[balls.Length];
        for (int ball = 0; ball < balls.Length; ball++)
        {
            discs[ball] = (Ground.ToView(balls[ball].At), (balls[ball].Radius * Ground.Unit) + wider);
        }

        ReadOnlySpan<Vector2> circle = Circles[corners];
        (int first, int start) = (_points.Count, _corners.Count);
        CollectionsMarshal.SetCount(_points, first + corners + 1);
        CollectionsMarshal.SetCount(_colors, first + corners + 1);
        CollectionsMarshal.SetCount(_corners, start + (3 * corners));
        Span<Vector2> points = CollectionsMarshal.AsSpan(_points)[first..];
        Span<Color> colors = CollectionsMarshal.AsSpan(_colors)[first..];
        Span<int> triangles = CollectionsMarshal.AsSpan(_corners)[start..];
        Vector2 sum = Vector2.Zero;
        for (int corner = 0; corner < circle.Length; corner++)
        {
            Vector2 way = circle[corner];
            int farthest = 0;
            float most = float.MinValue;
            for (int disc = 0; disc < discs.Length; disc++)
            {
                float far = (discs[disc].At.X * way.X) + (discs[disc].At.Y * way.Y) + discs[disc].Radius;
                if (far > most)
                {
                    (most, farthest) = (far, disc);
                }
            }

            Vector2 point = discs[farthest].At + (way * discs[farthest].Radius);
            float light = isFlat ? 0 : way.Dot(Light);
            points[corner] = _origin + (point * _size);
            colors[corner] = light > 0 ? color.Lightened(0.22f * light) : light < 0 ? color.Darkened(-0.42f * light) : color;
            sum += point;
            triangles[3 * corner] = first + corner;
            triangles[(3 * corner) + 1] = corner + 1 < corners ? first + corner + 1 : first;
            triangles[(3 * corner) + 2] = first + corners;
        }

        points[corners] = _origin + (sum / corners * _size);
        colors[corners] = color;
    }

    /// <summary>A shape around a point, whose colours flow into each other. All in points of the view, in order around it.</summary>
    /// <param name="isClosed">Whether it goes all the way round. Otherwise the point is a corner of the shape.</param>
    public void Fan(Vector2 middle, Color color, ReadOnlySpan<(Vector2 At, Color Color)> edge, bool isClosed = true)
    {
        int first = Add(middle, color);
        foreach ((Vector2 at, Color paint) in edge)
        {
            Add(at, paint);
        }

        for (int corner = 0; corner < edge.Length - (isClosed ? 0 : 1); corner++)
        {
            Triangle(first, first + 1 + corner, first + 1 + ((corner + 1) % edge.Length));
        }
    }

    /// <summary>A round patch of the ground.</summary>
    /// <param name="rim">Colour at its edge, for something that fades out.</param>
    /// <param name="corners">More of them make it rounder.</param>
    public void Disc(Vector2 centre, float radius, Color color, Color? rim = null, int corners = MostCorners)
    {
        int middle = Add(Ground.ToView(centre.X, centre.Y), color);
        foreach (Vector2 way in Circles[corners])
        {
            Vector2 edge = centre + (way * radius);
            Add(Ground.ToView(edge.X, edge.Y), rim ?? color);
        }

        for (int corner = 0; corner < corners; corner++)
        {
            Triangle(middle, middle + 1 + corner, middle + 1 + ((corner + 1) % corners));
        }
    }

    /// <summary>A ring on the ground, or the first part of it.</summary>
    /// <param name="part">From 0 to 1.</param>
    public void Ring(Vector2 centre, float inner, float outer, Color color, float part = 1)
    {
        Vector2[] circle = Circles[MostCorners];
        int steps = Mathf.CeilToInt(Math.Clamp(part, 0, 1) * circle.Length);
        int last = 0;
        for (int step = 0; step <= steps && steps > 0; step++)
        {
            // Two pieces beside each other share two corners, because everybody in a battle has such rings.
            Vector2 way = circle[step % circle.Length];
            int next = Add(On(way, inner), color);
            Add(On(way, outer), color);
            if (step > 0)
            {
                Triangle(last, last + 1, next + 1);
                Triangle(last, next + 1, next);
            }

            last = next;
        }

        Vector2 On(Vector2 way, float radius)
        {
            Vector2 at = centre + (way * radius);
            return Ground.ToView(at.X, at.Y);
        }
    }

    /// <summary>Four corners in points of the view, in order around it.</summary>
    /// <param name="color">Of the first two corners.</param>
    /// <param name="end">Of the last two.</param>
    public void Quad(Vector2 first, Vector2 second, Vector2 third, Vector2 fourth, Color color, Color end)
    {
        int start = Add(first, color);
        Add(second, color);
        Add(third, end);
        Add(fourth, end);
        Triangle(start, start + 1, start + 2);
        Triangle(start, start + 2, start + 3);
    }

    /// <summary>A bar that stands upright on the screen, whatever the ground does.</summary>
    public void Bar(Rect2 box, Color color) =>
        Quad(box.Position, box.Position + new Vector2(box.Size.X, 0), box.End, box.Position + new Vector2(0, box.Size.Y), color, color);

    /// <summary>Four long points.</summary>
    public void Star(Vector2 at, float size, float turn, Color color)
    {
        for (int point = 0; point < 4; point++)
        {
            Vector2 way = Vector2.FromAngle(turn + (point * Mathf.Pi / 2));
            Vector2 aside = way.Orthogonal() * size * 0.16f;
            Quad(at - aside, at + aside, at + (way * size), at + (way * size), color, color);
        }
    }

    /// <summary>A round spot that fades out, upright on the screen.</summary>
    public void Puff(Vector2 at, float radius, Color color)
    {
        const int Corners = 10;
        Span<(Vector2 At, Color Color)> rim = stackalloc (Vector2, Color)[Corners];
        for (int corner = 0; corner < Corners; corner++)
        {
            Vector2 way = Vector2.FromAngle(corner * Mathf.Tau / Corners);
            rim[corner] = (at + new Vector2(way.X * radius, way.Y * radius * 0.75f), new Color(color, 0));
        }

        Fan(at, color, rim);
    }

    /// <summary>A straight line that can grow narrower.</summary>
    public void Ray(Vector2 from, Vector2 to, float half, float end, Color color, Color last)
    {
        Vector2 aside = (to - from).Normalized().Orthogonal();
        Quad(from - (aside * half), from + (aside * half), to + (aside * end), to - (aside * end), color, last);
    }

    /// <summary>Everything that another brush has painted, on top of what is here.</summary>
    public void Append(Brush other)
    {
        int first = _points.Count;
        _points.AddRange(other._points);
        _colors.AddRange(other._colors);
        foreach (int corner in other._corners)
        {
            _corners.Add(first + corner);
        }
    }

    private int Add(Vector2 point, Color color)
    {
        _points.Add(_origin + (point * _size));
        _colors.Add(color);
        return _points.Count - 1;
    }

    private void Triangle(int first, int second, int third)
    {
        _corners.Add(first);
        _corners.Add(second);
        _corners.Add(third);
    }

    private static Vector2[] CircleOf(int corners) =>
        [.. Enumerable.Range(0, corners).Select(corner => Vector2.FromAngle(((corner + 0.5f) * Mathf.Tau / corners) - Mathf.Pi))];
}
