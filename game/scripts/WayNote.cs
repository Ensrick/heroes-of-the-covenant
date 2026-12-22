using Godot;

namespace Covenant.Game;

/// <summary>
/// What the player reads about the followers on one way. It lies on a plate right beside the arrow of that way. Where a place, an
/// army, another arrow or another plate is in the way it moves along its arrow first, and only then aside, and a thin line leads back.
/// </summary>
/// <param name="Box">Where the plate is, in points of the view.</param>
/// <param name="Way">The point of its arrow that is closest to it.</param>
internal readonly record struct WayNote(IReadOnlyList<string> Lines, Rect2 Box, Vector2 Way)
{
    private const int TextSize = 14;
    private const float LineHeight = 17;
    private const float TextDescent = 4;

    /// <summary>Between the arrow and its plate.</summary>
    private const float Beside = 5;
    private const float StepAside = 6;
    private const int MostSteps = 40;

    /// <summary>From here on it is no longer clear which arrow a plate belongs to.</summary>
    private const float FarAside = 18;
    private static readonly Vector2 Margin = new(7, 3);
    private static readonly Color Ground = new(0.09f, 0.09f, 0.11f, 0.86f);

    /// <summary>Parts of the way at which it can be, the best one first.</summary>
    private static readonly float[] Along = [0.5f, 0.4f, 0.6f, 0.3f, 0.7f, 0.2f, 0.8f];

    /// <summary>How far it is from its arrow.</summary>
    public float Gap => Way.DistanceTo(Way.Clamp(Box.Position, Box.End));

    /// <summary>Whether it is so far away that a line has to lead back to the arrow.</summary>
    public bool IsAside => Gap > FarAside;

    /// <summary>Finds room for a note on the right of an arrow, because the way back keeps to the other side.</summary>
    /// <param name="taken">What it must not cover.</param>
    /// <param name="others">The other arrows. It only lies on one of them when there is no room elsewhere.</param>
    public static WayNote Beyond((Vector2 From, Vector2 To) arrow, IReadOnlyList<string> lines, IReadOnlyCollection<Rect2> taken, IReadOnlyCollection<(Vector2 From, Vector2 To)> others)
    {
        Vector2 size = SizeOf(lines);
        Vector2 along = (arrow.To - arrow.From).Normalized();
        Vector2 right = new(-along.Y, along.X);
        float reach = Beside + (Math.Abs(right.X) * size.X / 2) + (Math.Abs(right.Y) * size.Y / 2);
        WayNote[] choices =
        [
            .. Enumerable.Range(0, MostSteps).SelectMany(step => Along.Select(part => At(part, step * StepAside)))
                .Where(note => !taken.Any(other => other.Intersects(note.Box))),
            At(Along[0], 0),
        ];
        int best = Array.FindIndex(choices, note => !others.Any(other => Crosses(other, note.Box)));
        return choices[Math.Max(0, best)];

        WayNote At(float part, float aside)
        {
            Vector2 middle = arrow.From.Lerp(arrow.To, part) + (right * (reach + aside));
            Vector2 corner = middle - (new Vector2(Math.Sign(right.X), Math.Sign(right.Y)) * size / 2);
            return new WayNote(lines, new Rect2(middle - (size / 2), size), Geometry2D.GetClosestPointToSegment(corner, arrow.From, arrow.To));
        }
    }

    /// <summary>Whether any part of a line lies in a box.</summary>
    private static bool Crosses((Vector2 From, Vector2 To) line, Rect2 box)
    {
        // What is left of the line once it is cut at each of the four edges.
        (float begin, float end) = (0, 1);
        Vector2 way = line.To - line.From;
        foreach ((float step, float room) in ((float, float)[])
            [(-way.X, line.From.X - box.Position.X), (way.X, box.End.X - line.From.X), (-way.Y, line.From.Y - box.Position.Y), (way.Y, box.End.Y - line.From.Y)])
        {
            if (step == 0)
            {
                end = room < 0 ? -1 : end;
            }
            else if (step < 0)
            {
                begin = Math.Max(begin, room / step);
            }
            else
            {
                end = Math.Min(end, room / step);
            }
        }

        return begin <= end;
    }

    /// <summary>A note about those who stay at a place, right above it.</summary>
    /// <param name="foot">The middle of the lower edge.</param>
    public static WayNote Above(Vector2 foot, IReadOnlyList<string> lines)
    {
        Vector2 size = SizeOf(lines);
        return new WayNote(lines, new Rect2(foot - new Vector2(size.X / 2, size.Y), size), foot);
    }

    /// <param name="color">That of the arrow.</param>
    public void DrawOn(CanvasItem item, Color color)
    {
        if (IsAside)
        {
            Vector2 near = Way.Clamp(Box.Position, Box.End);
            item.DrawLine(Way, near, Colors.Black, 4);
            item.DrawLine(Way, near, color, 2);
            item.DrawCircle(Way, 4, Colors.Black);
            item.DrawCircle(Way, 3, color);
        }

        item.DrawRect(Box, Ground);
        item.DrawRect(Box, color, filled: false, width: 1.5f);
        Font font = ThemeDB.FallbackFont;
        float foot = Box.Position.Y + Margin.Y - TextDescent;
        foreach (string line in Lines)
        {
            foot += LineHeight;
            item.DrawString(font, new Vector2(Box.GetCenter().X - (WidthOf(line) / 2), foot), line, fontSize: TextSize, modulate: Colors.White);
        }
    }

    private static Vector2 SizeOf(IReadOnlyList<string> lines) => new Vector2(lines.Max(WidthOf), lines.Count * LineHeight) + (2 * Margin);

    private static float WidthOf(string line) => ThemeDB.FallbackFont.GetStringSize(line, fontSize: TextSize).X;
}
