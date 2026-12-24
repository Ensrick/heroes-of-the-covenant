using Godot;

namespace Covenant.Game;

/// <summary>
/// What the player reads about the followers on one way. It lies on a plate right beside the arrow of that way. Where a place, an
/// army, another arrow or another plate is in the way it takes the closest free room, and a thin line leads back if that is far.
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

    /// <summary>How far aside it can move, and how far along the arrow at a time.</summary>
    private const float MostAside = 160;
    private const float Step = 14;

    /// <summary>How much further from the arrow one in the middle of it may be than one at its end, for each point between them.</summary>
    private const float Slant = 0.2f;

    /// <summary>The way back keeps to the left side of an arrow, so the text goes to its right unless that is this much worse.</summary>
    private const float Left = 12;

    /// <summary>From here on it is no longer clear which arrow a plate belongs to.</summary>
    private const float FarAside = 18;
    private static readonly Vector2 Margin = new(7, 3);
    private static readonly Color Ground = new(0.09f, 0.09f, 0.11f, 0.86f);

    /// <summary>How far it is from its arrow.</summary>
    public float Gap => Way.DistanceTo(Way.Clamp(Box.Position, Box.End));

    /// <summary>Whether it is so far away that a line has to lead back to the arrow.</summary>
    public bool IsAside => Gap > FarAside;

    /// <summary>Finds the free room that is closest to an arrow.</summary>
    /// <param name="taken">What it must not cover.</param>
    /// <param name="others">The other arrows. It only lies on one of them when there is no room elsewhere.</param>
    public static WayNote Beyond((Vector2 From, Vector2 To) arrow, IReadOnlyList<string> lines, IReadOnlyCollection<Rect2> taken, IReadOnlyCollection<(Vector2 From, Vector2 To)> others)
    {
        Vector2 size = SizeOf(lines);
        Vector2 along = (arrow.To - arrow.From).Normalized();
        Vector2 right = new(-along.Y, along.X);
        Vector2 middle = (arrow.From + arrow.To) / 2;
        float reach = Beside + (Math.Abs(right.X) * size.X / 2) + (Math.Abs(right.Y) * size.Y / 2);

        // Past both ends of the arrow too, because the places there leave little room between them.
        float past = (arrow.From.DistanceTo(arrow.To) / 2) + size.X;
        (int steps, int asides) = ((int)(past / Step), (int)(MostAside / Step));
        Rect2 around = new Rect2(arrow.From, Vector2.Zero).Expand(arrow.To).Grow(MostAside + past + reach);
        Rect2[] near = [.. taken.Where(other => around.Intersects(other))];
        (WayNote? Note, float Cost) clear = (null, float.MaxValue);
        (WayNote? Note, float Cost) crossed = (null, float.MaxValue);
        (WayNote Note, float Cost) closest = (default, float.MaxValue);

        // From the middle to both ends, and no further than anything could still be better. The map draws this again and again
        // while it moves, and a way can be as long as the world.
        for (int step = 0; step <= steps && step * Step * Slant < clear.Cost; step++)
        {
            foreach ((int ahead, int side) in ((int, int)[])[(-step, 1), (step, 1), (-step, -1), (step, -1)])
            {
                for (int aside = 0; aside <= asides; aside++)
                {
                    WayNote note = At(ahead * Step, side * (reach + (aside * Step)));
                    float cost = note.Gap + (step * Step * Slant) + (side < 0 ? Left : 0);
                    closest = cost < closest.Cost ? (note, cost) : closest;
                    if (cost >= clear.Cost || Array.Exists(near, other => other.Intersects(note.Box)))
                    {
                        continue;
                    }

                    if (!Crosses(arrow, note.Box) && !others.Any(other => Crosses(other, note.Box)))
                    {
                        clear = (note, cost);
                    }
                    else if (cost < crossed.Cost)
                    {
                        crossed = (note, cost);
                    }
                }
            }
        }

        return clear.Note ?? crossed.Note ?? closest.Note;

        WayNote At(float ahead, float aside)
        {
            Vector2 centre = middle + (along * ahead) + (right * aside);
            Rect2 box = new(centre - (size / 2), size);

            // A line and a box that do not cross are closest at an end of the line or at a corner of the box.
            WayNote note = new(lines, box, Closest(centre));
            foreach (Vector2 way in (ReadOnlySpan<Vector2>)
                [arrow.From, arrow.To, Closest(box.Position), Closest(box.End), Closest(new Vector2(box.Position.X, box.End.Y)), Closest(new Vector2(box.End.X, box.Position.Y))])
            {
                note = note with { Way = note.Gap <= new WayNote(lines, box, way).Gap ? note.Way : way };
            }

            return note;
        }

        Vector2 Closest(Vector2 point) => arrow.From + (along * Mathf.Clamp((point - arrow.From).Dot(along), 0, arrow.From.DistanceTo(arrow.To)));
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
    public static WayNote Above(Vector2 foot, IReadOnlyList<string> lines) => Above(foot, lines, Vector2.Zero);

    /// <summary>The same where a long note would cover something: it takes the closest free room higher up or aside.</summary>
    /// <param name="foot">Where the middle of the lower edge would be.</param>
    /// <param name="taken">What it must not cover.</param>
    /// <param name="arrows">It only lies on one of them when there is no room elsewhere.</param>
    public static WayNote Near(Vector2 foot, IReadOnlyList<string> lines, IReadOnlyCollection<Rect2> taken, IReadOnlyCollection<(Vector2 From, Vector2 To)> arrows)
    {
        int steps = (int)(MostAside / Step);
        WayNote[] free =
        [
            .. Enumerable.Range(0, steps + 1).SelectMany(_ => Enumerable.Range(-steps, (2 * steps) + 1), (up, aside) => new Vector2(aside, -up) * Step)
                .OrderBy(move => move.LengthSquared()).Select(move => Above(foot, lines, move)).Where(note => !taken.Any(other => other.Intersects(note.Box))),
        ];
        return free.Where(note => !arrows.Any(arrow => Crosses(arrow, note.Box))).Concat(free).Append(Above(foot, lines)).First();
    }

    private static WayNote Above(Vector2 foot, IReadOnlyList<string> lines, Vector2 move)
    {
        Vector2 size = SizeOf(lines);
        return new WayNote(lines, new Rect2(foot + move - new Vector2(size.X / 2, size.Y), size), foot);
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
