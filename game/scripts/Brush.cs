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

    public IReadOnlyList<Vector2> Points => _points;

    public IReadOnlyList<Color> PointColors => _colors;

    /// <summary>Three for each triangle.</summary>
    public IReadOnlyList<int> Corners => _corners;

    public void Clear()
    {
        _points.Clear();
        _colors.Clear();
        _corners.Clear();
    }

    public void DrawOn(CanvasItem item)
    {
        if (_corners.Count > 0)
        {
            RenderingServer.CanvasItemAddTriangleArray(
                item.GetCanvasItem(), CollectionsMarshal.AsSpan(_corners), CollectionsMarshal.AsSpan(_points), CollectionsMarshal.AsSpan(_colors),
                uvs: default, bones: default, weights: default, texture: default, count: -1);
        }
    }

    /// <summary>What a skin around some balls looks like, with light on one side and shade on the other.</summary>
    /// <param name="wider">How much wider it is than the balls, in points of the view.</param>
    /// <param name="corners">More of them make it rounder.</param>
    public void Hull(ReadOnlySpan<Ball> balls, Color color, float wider = 0, int corners = 12, bool isFlat = false)
    {
        Vector2[] circle = Circles[corners];
        int first = _points.Count;
        Vector2 sum = Vector2.Zero;
        foreach (Vector2 way in circle)
        {
            Vector2 farthest = default;
            float most = float.MinValue;
            foreach (Ball ball in balls)
            {
                Vector2 point = Ground.ToView(ball.At) + (way * ((ball.Radius * Ground.Unit) + wider));
                float far = point.Dot(way);
                if (far > most)
                {
                    (most, farthest) = (far, point);
                }
            }

            _points.Add(farthest);
            float light = isFlat ? 0 : way.Dot(Light);
            _colors.Add(light > 0 ? color.Lightened(0.22f * light) : color.Darkened(-0.42f * light));
            sum += farthest;
        }

        int middle = _points.Count;
        _points.Add(sum / corners);
        _colors.Add(color);
        for (int corner = 0; corner < corners; corner++)
        {
            Triangle(first + corner, first + ((corner + 1) % corners), middle);
        }
    }

    /// <summary>A round patch of the ground.</summary>
    /// <param name="rim">Colour at its edge, for something that fades out.</param>
    public void Disc(Vector2 centre, float radius, Color color, Color? rim = null)
    {
        int middle = Add(Ground.ToView(centre.X, centre.Y), color);
        int corners = MostCorners;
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
        for (int step = 0; step < steps; step++)
        {
            Vector2 from = circle[step];
            Vector2 to = circle[(step + 1) % circle.Length];
            Quad(On(from, inner), On(from, outer), On(to, outer), On(to, inner), color, color);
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

    private int Add(Vector2 point, Color color)
    {
        _points.Add(point);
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
