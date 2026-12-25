using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Godot;

namespace Covenant.Game;

/// <content>
/// Houses that a culture puts together from parts. All of it is large and plain: a house on the map is no wider than sixty points,
/// and only its outline and its colours show there.
/// </content>
internal sealed partial class Scenery
{
    /// <summary>The walls of a house are this high for each tile of its size, and its usual roof rises so much above them.</summary>
    private const float WallsOfHouse = 0.24f;
    private const float RiseOfHouse = 0.2f;
    private static readonly Vector2 HalfOfHouse = new(0.26f, 0.19f);
    private static readonly Color Beam = new("4a3524");

    private static Color? PickOf(IReadOnlyList<string>? colors, int kind) => colors is { Count: > 0 } ? new Color(colors[Mathf.PosMod(kind, colors.Count)]) : null;

    /// <summary>A house of people who have said how they build, or the usual one with gables.</summary>
    private void Dwelling(BuildDef? build, Vector2 at, float size, Color roof, Color? walls = null)
    {
        if (build is null)
        {
            House(at, size, roof, walls);
            return;
        }

        float low = Foundation(build.Stands, at, HalfOfHouse * size, size);
        float high = (build.Stands == Footing.Posts ? 0.85f : 1) * WallsOfHouse * size;
        Covered(build, at, HalfOfHouse * size, low, high, RiseOfHouse * size * Steepness(build.Slope), 0.14f * size, roof, walls ?? Plaster);
    }

    private static float Steepness(int slope) => (float)slope / FixedMath.Whole;

    /// <summary>Walls with a roof on them, in the way of a culture.</summary>
    /// <param name="low">How high the floor lies above the ground.</param>
    /// <param name="high">Of the walls.</param>
    /// <param name="rise">From the top of the walls to the top of the roof.</param>
    /// <param name="door">How high the door is. 0 for none.</param>
    private void Covered(BuildDef build, Vector2 at, Vector2 half, float low, float high, float rise, float door, Color roof, Color wall)
    {
        float top = low + high;
        switch (build.Roof)
        {
            case RoofShape.Gabled:
                Gabled(at, half, high, rise, door, roof, wall, low, build.Finish);
                return;
            case RoofShape.Tent:
                Yurt(at, 1.32f * half.Y, low, 0.62f * high, rise + (0.38f * high), door, roof, wall);
                return;
            default:
                Walls(at, half, low, top, wall, build.Finish);
                Door(at, half, low, door);
                break;
        }

        switch (build.Roof)
        {
            case RoofShape.Hipped:
                Hipped(at, half * new Vector2(1.14f, 1.2f), low + (0.93f * high), rise + (0.07f * high), roof);
                break;
            case RoofShape.Raised:
                Raised(at, half * new Vector2(1.16f, 1.24f), low + (0.93f * high), (1.15f * rise) + (0.07f * high), 0.42f * half.X, roof);
                break;
            case RoofShape.Flat:
                Terrace(at, half * 1.04f, top, 0.22f * half.X, roof);
                break;
            default:
                Barrel(at, half * new Vector2(1.04f, 1.04f), top, 1.25f * rise, roof, wall);
                break;
        }
    }

    /// <summary>What a house stands on.</summary>
    /// <returns>How high its floor lies above the ground.</returns>
    private float Foundation(Footing footing, Vector2 at, Vector2 half, float size)
    {
        switch (footing)
        {
            case Footing.Step:
                Box(at, half.X * 1.3f, half.Y * 1.42f, 0, 0.06f * size, Stone.Lightened(0.06f));
                return 0.06f * size;
            case Footing.Posts:
                // One sees through below the floor, where it is dark.
                (float x, float y) = (half.X * 1.14f, half.Y * 1.2f);
                Color shade = new(0, 0, 0, 0.5f);
                brush.Quad(View(at + new Vector2(-x, y), 0.12f * size), View(at + new Vector2(x, y), 0.12f * size), View(at + new Vector2(0.86f * x, 0.7f * y), 0), View(at + new Vector2(-0.86f * x, 0.7f * y), 0), shade, shade);
                brush.Quad(View(at + new Vector2(x, y), 0.12f * size), View(at + new Vector2(x, -y), 0.12f * size), View(at + new Vector2(0.86f * x, -0.7f * y), 0), View(at + new Vector2(0.86f * x, 0.7f * y), 0), shade, shade);
                foreach (Vector2 foot in (ReadOnlySpan<Vector2>)[new(-0.92f, 0.9f), new(0.92f, -0.9f), new(0, 0.9f), new(0.92f, 0), new(0.92f, 0.9f)])
                {
                    Post(at + (foot * new Vector2(x, y)), 0, 0.13f * size, 0.034f * size, Timber);
                }

                Box(at, x, y, 0.115f * size, 0.15f * size, Timber.Lightened(0.08f));
                return 0.15f * size;
            default:
                return 0;
        }
    }

    /// <summary>A round post or column, light on its left side.</summary>
    /// <param name="wide">From its middle to its edge, in tiles.</param>
    private void Post(Vector2 foot, float low, float high, float wide, Color color)
    {
        Vector2 half = new(wide * Ground.Unit, 0);
        Vector2 line = new(Outline, 0);
        Vector2 end = new(0, Outline * 0.7f);
        (Vector2 down, Vector2 up) = (View(foot, low), View(foot, high));
        (Color light, Color dark) = (Seen(color.Lightened(0.08f)), Seen(color).Darkened(0.28f));
        brush.Quad(up - half - line - end, up + half + line - end, down + half + line + end, down - half - line + end, Seen(Line), Seen(Line));
        brush.Quad(up - half, up + (half * 0.3f), down + (half * 0.3f), down - half, light, light);
        brush.Quad(up + (half * 0.3f), up + half, down + half, down + (half * 0.3f), dark, dark);
    }

    /// <summary>The two walls that look at us, with what is on them.</summary>
    private void Walls(Vector2 at, Vector2 half, float low, float high, Color wall, WallFinish finish)
    {
        float tall = high - low;
        switch (finish)
        {
            case WallFinish.Columns:
                Box(at - new Vector2(0.14f * half.X, 0.2f * half.Y), half.X * 0.84f, half.Y * 0.72f, low, high, wall.Darkened(0.32f));
                float thick = 0.09f * half.X;
                foreach (Vector2 foot in (ReadOnlySpan<Vector2>)[new(-0.94f, 0.92f), new(-0.32f, 0.92f), new(0.31f, 0.92f), new(0.94f, -0.92f), new(0.94f, 0), new(0.94f, 0.92f)])
                {
                    Post(at + (foot * half), low, high, thick, wall.Lightened(0.12f));
                }

                break;
            case WallFinish.Beams:
                Box(at, half.X, half.Y, low, high, wall);
                float beam = 0.07f * half.X;
                for (int post = 0; post < 4; post++)
                {
                    float x = half.X * (-1 + (post * 2 / 3f));
                    Left(Math.Max(-half.X, x - beam), Math.Min(half.X, x + beam), low, high, Beam);
                }

                Left(-half.X, half.X, high - (0.2f * tall), high - (0.06f * tall), Beam);
                for (int post = 0; post < 3; post++)
                {
                    float y = half.Y * (-1 + post);
                    Right(Math.Max(-half.Y, y - beam), Math.Min(half.Y, y + beam), low, high, Beam.Darkened(0.35f));
                }

                Right(-half.Y, half.Y, high - (0.2f * tall), high - (0.06f * tall), Beam.Darkened(0.35f));
                break;
            case WallFinish.Logs:
                const int Logs = 3;
                Box(at, half.X, half.Y, low, high, wall);
                for (int log = 1; log < Logs; log++)
                {
                    float gap = low + (tall * log / Logs);
                    Left(-half.X, half.X, gap - (0.05f * tall), gap + (0.05f * tall), wall.Darkened(0.55f));
                    Right(-half.Y, half.Y, gap - (0.05f * tall), gap + (0.05f * tall), wall.Darkened(0.7f));
                }

                // The logs reach past the corners, where one sees their ends.
                for (int log = 0; log < Logs; log++)
                {
                    float middle = low + (tall * (log + 0.5f) / Logs);
                    End(at + new Vector2(-half.X * 1.04f, half.Y * 1.04f), middle);
                    End(at + new Vector2(half.X * 1.05f, half.Y * 1.06f), middle);
                }

                break;
            default:
                Box(at, half.X, half.Y, low, high, wall);
                break;
        }

        void End(Vector2 foot, float middle)
        {
            ReadOnlySpan<Ball> end = [Up(foot, middle, 0.17f * tall)];
            brush.Hull(end, Seen(Line), Outline, 7, isFlat: true);
            brush.Hull(end, Seen(wall).Lightened(0.25f), 0, 7, isFlat: true);
        }

        // On the wall that looks down to the left, and on the one that looks down to the right.
        void Left(float from, float to, float foot, float top, Color color) =>
            brush.Quad(View(at + new Vector2(from, half.Y), top), View(at + new Vector2(to, half.Y), top), View(at + new Vector2(to, half.Y), foot), View(at + new Vector2(from, half.Y), foot), Seen(color), Seen(color));

        void Right(float from, float to, float foot, float top, Color color) =>
            brush.Quad(View(at + new Vector2(half.X, from), top), View(at + new Vector2(half.X, to), top), View(at + new Vector2(half.X, to), foot), View(at + new Vector2(half.X, from), foot), Seen(color), Seen(color));
    }

    private void Door(Vector2 at, Vector2 half, float low, float high)
    {
        Vector2 left = at + new Vector2(-half.X * 0.15f, half.Y);
        Vector2 right = left + new Vector2(high * 0.57f, 0);
        Color black = Seen(Dark);
        brush.Quad(View(left, low + high), View(right, low + high), View(right, low), View(left, low), black, black);
    }

    /// <summary>The outline of something, and behind its faces the colour of those that look away from the light.</summary>
    /// <param name="color">As it is seen.</param>
    /// <param name="around">How many corners the skin has. More of them follow the shape more closely.</param>
    private void Skin(Color color, ReadOnlySpan<Ball> corners, int around = 16)
    {
        brush.Hull(corners, Seen(Line), Outline, around, isFlat: true);
        brush.Hull(corners, color, 0, around, isFlat: true);
    }

    /// <summary>Four slopes under a ridge that is shorter than the house.</summary>
    /// <param name="half">From the middle to the eaves.</param>
    private void Hipped(Vector2 at, Vector2 half, float low, float rise, Color roof)
    {
        const float Ridge = 0.5f;
        roof = Seen(roof);
        (Vector2 left, Vector2 front, Vector2 right) = (View(at + new Vector2(-half.X, half.Y), low), View(at + half, low), View(at + new Vector2(half.X, -half.Y), low));
        (Vector2 one, Vector2 other) = (View(at - new Vector2(Ridge * half.X, 0), low + rise), View(at + new Vector2(Ridge * half.X, 0), low + rise));
        Skin(roof.Lightened(0.16f), [Up(at - half, low, 0), Up(at + new Vector2(half.X, -half.Y), low, 0), Up(at + half, low, 0), Up(at + new Vector2(-half.X, half.Y), low, 0),
            Up(at - new Vector2(Ridge * half.X, 0), low + rise, 0), Up(at + new Vector2(Ridge * half.X, 0), low + rise, 0)]);
        brush.Quad(one, other, front, left, roof.Lightened(0.1f), roof.Darkened(0.12f));
        brush.Quad(other, other, right, front, roof.Darkened(0.26f), roof.Darkened(0.4f));
    }

    /// <summary>Four slopes that are steep above and flat below, with corners that are turned up.</summary>
    /// <param name="tip">How far the corners stand above the rest of the eaves.</param>
    private void Raised(Vector2 at, Vector2 half, float low, float rise, float tip, Color roof)
    {
        roof = Seen(roof);
        float bend = low + (0.34f * rise);
        float top = low + rise;
        Vector2 inner = half * new Vector2(0.8f, 0.52f);
        float ridge = 0.62f * half.X;
        Vector2 corner = half * 1.12f;

        // The lower part first: it is wide and flat, so all of it is seen, also behind the upper one.
        Skin(roof.Lightened(0.12f), [Up(at + new Vector2(-corner.X, corner.Y), low + tip, 0), Up(at + corner, low + tip, 0), Up(at + new Vector2(corner.X, -corner.Y), low + tip, 0), Up(at - corner, low + tip, 0),
            Up(at + new Vector2(-0.5f * half.X, half.Y), low, 0), Up(at + new Vector2(0.5f * half.X, half.Y), low, 0), Up(at + new Vector2(half.X, 0.5f * half.Y), low, 0), Up(at + new Vector2(half.X, -0.5f * half.Y), low, 0),
            Up(at + new Vector2(-inner.X, inner.Y), bend, 0), Up(at + inner, bend, 0), Up(at + new Vector2(inner.X, -inner.Y), bend, 0), Up(at - inner, bend, 0)], 14);
        (Vector2 left, Vector2 front, Vector2 right) = (View(at + new Vector2(-inner.X, inner.Y), bend), View(at + inner, bend), View(at + new Vector2(inner.X, -inner.Y), bend));
        (Color lit, Color edge) = (roof.Lightened(0.14f), roof.Darkened(0.06f));
        brush.Fan(View(at + new Vector2(0, 0.76f * half.Y), low + (0.12f * rise)), roof.Lightened(0.04f),
            [(left, lit), (front, lit), (View(at + corner, low + tip), lit), (View(at + new Vector2(0.5f * half.X, half.Y), low), edge), (View(at + new Vector2(-0.5f * half.X, half.Y), low), edge), (View(at + new Vector2(-corner.X, corner.Y), low + tip), lit)]);
        (lit, edge) = (roof.Darkened(0.2f), roof.Darkened(0.36f));
        brush.Fan(View(at + new Vector2(0.88f * half.X, 0), low + (0.12f * rise)), roof.Darkened(0.28f),
            [(front, lit), (right, lit), (View(at + new Vector2(corner.X, -corner.Y), low + tip), lit), (View(at + new Vector2(half.X, -0.5f * half.Y), low), edge), (View(at + new Vector2(half.X, 0.5f * half.Y), low), edge), (View(at + corner, low + tip), lit)]);

        (Vector2 one, Vector2 other) = (View(at - new Vector2(ridge, 0), top), View(at + new Vector2(ridge, 0), top));
        Skin(roof, [Up(at + new Vector2(-inner.X, inner.Y), bend, 0), Up(at + inner, bend, 0), Up(at + new Vector2(inner.X, -inner.Y), bend, 0), Up(at - new Vector2(ridge, 0), top, 0), Up(at + new Vector2(ridge, 0), top, 0)], 12);
        brush.Quad(one, other, front, left, roof.Lightened(0.02f), roof.Darkened(0.18f));
        brush.Quad(other, other, right, front, roof.Darkened(0.34f), roof.Darkened(0.46f));
    }

    /// <summary>A roof on which one can walk, behind a low wall.</summary>
    private void Terrace(Vector2 at, Vector2 half, float low, float high, Color roof)
    {
        Box(at, half.X, half.Y, low, low + high, roof);
        Vector2 inner = half * new Vector2(0.84f, 0.78f);
        Color floor = Seen(roof).Darkened(0.42f);
        float top = low + high;
        brush.Quad(View(at - inner, top), View(at + new Vector2(inner.X, -inner.Y), top), View(at + inner, top), View(at + new Vector2(-inner.X, inner.Y), top), floor.Darkened(0.2f), floor);
    }

    /// <summary>A roof that is round from one side to the other, with a dark arch where it ends.</summary>
    private void Barrel(Vector2 at, Vector2 half, float low, float rise, Color roof, Color wall)
    {
        const int Parts = 7;
        roof = Seen(roof);
        Span<Ball> all = stackalloc Ball[2 * (Parts + 1)];
        Span<(Vector2 At, Color Color)> gable = stackalloc (Vector2, Color)[Parts + 1];
        Span<(Vector2 At, Color Color)> arch = stackalloc (Vector2, Color)[Parts + 1];
        Color end = Seen(wall).Darkened(0.3f);
        Color black = Seen(Dark);
        for (int part = 0; part <= Parts; part++)
        {
            Vector2 across = At(part);
            all[part] = Up(at + new Vector2(-half.X, across.X), low + across.Y, 0);
            all[part + Parts + 1] = Up(at + new Vector2(half.X, across.X), low + across.Y, 0);
            gable[part] = (View(at + new Vector2(half.X, across.X), low + across.Y), end);
            arch[part] = (View(at + new Vector2(half.X, 0.62f * across.X), low + (0.62f * across.Y)), black);
        }

        Skin(roof, all);
        for (int part = Parts - 2; part >= 0; part--)
        {
            // Lightest a little to the left of its top.
            float light = 1 - Math.Abs(((part + 0.5f) / Parts) - 0.4f);
            Color above = roof.Darkened(0.3f).Lerp(roof.Lightened(0.22f), Math.Clamp((light - 0.55f) / 0.45f, 0, 1));
            (Vector2 near, Vector2 far) = (At(part), At(part + 1));
            brush.Quad(
                View(at + new Vector2(-half.X, far.X), low + far.Y), View(at + new Vector2(half.X, far.X), low + far.Y), View(at + new Vector2(half.X, near.X), low + near.Y), View(at + new Vector2(-half.X, near.X), low + near.Y), above, above);
        }

        brush.Fan(gable[0].At, end, gable[1..], isClosed: false);
        brush.Fan(arch[0].At, black, arch[1..], isClosed: false);

        // Across the house and up, from the side that looks at us.
        Vector2 At(int part)
        {
            (float sin, float cos) = MathF.SinCos(part * Mathf.Pi / Parts);
            return new Vector2(half.Y * cos, rise * sin);
        }
    }

    /// <summary>A round house under a round roof of cloth.</summary>
    /// <param name="rise">From the top of its wall to the top of the roof.</param>
    private void Yurt(Vector2 at, float radius, float low, float high, float rise, float door, Color roof, Color wall)
    {
        float top = low + high;
        Hull(wall, 12, Disc(at, radius, low, top));
        Vector2 foot = at + new Vector2(0.1f * radius, 0.99f * radius);
        Vector2 wide = new(0.28f * door, 0);
        Color cloth = Seen(Brick);
        float over = Math.Min(door, 1.05f * high);
        brush.Quad(View(foot - wide, low + over), View(foot + wide, low + over), View(foot + wide, low), View(foot - wide, low), cloth, cloth.Darkened(0.25f));
        Span<Ball> rings = stackalloc Ball[30];
        for (int side = 0; side < 10; side++)
        {
            Vector2 way = Vector2.FromAngle(side * Mathf.Tau / 10) * radius;
            (rings[3 * side], rings[(3 * side) + 1], rings[(3 * side) + 2]) = (Up(at + (1.14f * way), top - (0.05f * radius), 0), Up(at + (0.8f * way), top + (0.42f * rise), 0), Up(at + (0.26f * way), top + rise, 0));
        }

        Hull(roof, 14, rings);
        Hull(roof.Darkened(0.35f), 6, Up(at, top + (0.96f * rise), 0.16f * radius));
    }
}
