using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Godot;

namespace Covenant.Game;

/// <content>
/// The keeps and temples that a culture puts together from parts. One painter draws both, and each kind has an outline of its own,
/// because that is what tells one culture from another on the map.
/// </content>
internal sealed partial class Scenery
{
    /// <summary>In tiles for a building of size 1, like everything here.</summary>
    private const float StepHeight = 0.075f;

    /// <summary>What stands on many steps is this much smaller.</summary>
    private const float OnTiers = 0.75f;

    /// <summary>Inside the walls of a capital on the map there is so much room for the keep, among the houses.</summary>
    private const float RoomOfKeep = 0.46f;

    /// <summary>From this steepness on a dome runs to a point.</summary>
    private const float HighDome = 1.2f;

    /// <summary>The wall below a low dome, and how high that one rises above it if it is as steep as usual.</summary>
    private const float LowDrum = 0.05f;
    private const float LowRise = 0.3f;

    /// <param name="style">How its people build otherwise.</param>
    /// <param name="reach">From its middle to its farthest wall there is so much room.</param>
    /// <param name="height">And so much from the ground to its top. The flag may stand higher.</param>
    private void Landmark(LandmarkDef own, BuildStyle style, Vector2 at, float reach, float height, Color owner)
    {
        LandmarkTop top = own.Top ?? LandmarkTop.Roof;
        BuildDef build = style.Build ?? new BuildDef();
        bool isStepped = own.Steps >= LandmarkDef.FewestTiers;
        float steep = Steepness(own.Slope ?? (top == LandmarkTop.Roof ? build.Slope : FixedMath.Whole));
        Color wall = own.Walls is { } walls ? new Color(walls) : PickOf(build.Walls, 0) ?? Stone.Lightened(0.1f);
        Color roof = own.Roof is { } above ? new Color(above) : PickOf(build.Roofs, 0) ?? Slate;
        (Vector2 half, float high) = RoomOf(top, style, steep, isStepped);
        float part = isStepped ? OnTiers : 1;
        float foot = own.Steps * StepHeight;
        float wide = Math.Max(half.X, half.Y);
        float around = own.Steps == 0 ? part * wide : isStepped ? (part * wide) + 0.05f + (0.055f * own.Steps) : wide + 0.03f + (0.05f * own.Steps);

        // Whatever is wider or higher than there is room for is drawn smaller as a whole.
        float size = Math.Min(reach / around, height / (foot + (part * high)));
        Shadow(at, 1.25f * around * size);
        for (int step = 0; step < own.Steps; step++)
        {
            float more = isStepped ? 0.05f + (0.055f * (own.Steps - step)) : 0.03f + (0.05f * (own.Steps - step));
            Vector2 edge = ((part * half) + new Vector2(more, more)) * size;
            Box(at, edge.X, edge.Y, step * StepHeight * size, (step + 1) * StepHeight * size, isStepped ? wall.Darkened(step % 2 == 0 ? 0.1f : 0) : Stone.Lightened(step % 2 == 0 ? 0.05f : 0.16f));
        }

        if (isStepped)
        {
            Stair(at, ((part * half.Y) + 0.05f + (0.055f * own.Steps)) * size, ((part * half.Y) + 0.05f) * size, foot * size, 0.13f * size, roof);
        }

        float low = foot * size;
        size *= part;
        switch (top)
        {
            case LandmarkTop.Teeth when isStepped:
                Block(at, half * size, low, 0.2f * size, wall.Lightened(0.06f), 0.16f * size);
                Box(at, half.X * 1.12f * size, half.Y * 1.12f * size, low + (0.2f * size), low + (0.27f * size), roof);
                break;
            case LandmarkTop.Teeth:
                Castle(at, size, low, wall, roof);
                break;
            case LandmarkTop.Dome:
                Dome(at, size, low, steep, wall, roof);
                break;
            case LandmarkTop.Tiers:
                Tiers(style, build, at, size, low, steep, wall, roof);
                break;
            case LandmarkTop.Tower:
                BentTower(at, size, low, wall, roof);
                break;
            case LandmarkTop.Spire:
                // The tower rises behind the middle of the house, so whoever points at the top of the place finds something there.
                Vector2 nave = at + (new Vector2(0.06f, 0.08f) * size);
                SquareTower(at + (new Vector2(-0.2f, -0.2f) * size), 0.125f * size, low, 0.52f * size, 0.38f * steep * size, wall, roof);
                Covered(new BuildDef(Finish: build.Finish), nave, new Vector2(0.42f, 0.25f) * size, low, 0.28f * size, 0.25f * size, 0.18f * size, roof, wall);
                break;
            case LandmarkTop.Tree:
                HolyTree(at, size, low, wall, roof);
                break;
            default:
                Mansion(style, build, at, size, low, steep, wall, roof);
                break;
        }

        (Vector2 mast, float from) = top == LandmarkTop.Tree ? (at + (new Vector2(0.36f, 0.36f) * size), low) : (at - (top == LandmarkTop.Spire ? new Vector2(0.2f, 0.2f) * size : Vector2.Zero), low + (0.93f * high * size));
        Flag(mast, from, (top == LandmarkTop.Tree ? 0.5f : 0.36f) * Math.Max(size, 0.55f), owner);
    }

    /// <summary>From the middle to the walls of what stands on the steps, and how high it is.</summary>
    private static (Vector2 Half, float High) RoomOf(LandmarkTop top, BuildStyle style, float steep, bool isStepped) => top switch
    {
        LandmarkTop.Teeth => isStepped ? (new Vector2(0.3f, 0.3f), 0.27f) : (new Vector2(0.4f, 0.4f), 0.72f),
        LandmarkTop.Dome => (new Vector2(0.3f, 0.3f), 0.3f + (steep >= HighDome ? 0.34f * steep : LowDrum + (LowRise * steep))),
        LandmarkTop.Tiers => (new Vector2(0.38f, 0.32f), 0.72f + (0.22f * steep)),
        LandmarkTop.Tower => (new Vector2(0.3f, 0.3f), 0.98f),
        LandmarkTop.Spire => (new Vector2(0.52f, 0.38f), 0.52f + (0.38f * steep)),
        LandmarkTop.Tree => (new Vector2(0.45f, 0.45f), 0.95f),
        _ => (new Vector2(0.44f, 0.32f), 0.4f + (style.Houses == HouseShape.Gabled ? 0.33f * steep : 0.3f)),
    };

    /// <summary>A way up in front, in one colour from the ground to the top.</summary>
    /// <param name="near">How far its foot is from the middle, and then its end.</param>
    private void Stair(Vector2 at, float near, float far, float high, float half, Color color)
    {
        (Vector2 left, Vector2 right) = (View(at + new Vector2(-half, near + (0.4f * half)), 0), View(at + new Vector2(half, near + (0.4f * half)), 0));
        (Vector2 upLeft, Vector2 upRight) = (View(at + new Vector2(-half, far), high), View(at + new Vector2(half, far), high));
        Outlined(upLeft, upRight, right, left);
        brush.Quad(upLeft, upRight, right, left, Seen(color).Lightened(0.1f), Seen(color).Darkened(0.1f));
    }

    /// <summary>Four walls and a door.</summary>
    private void Block(Vector2 at, Vector2 half, float low, float high, Color wall, float door)
    {
        Box(at, half.X, half.Y, low, low + high, wall);
        Door(at, half, low, door);
    }

    /// <summary>A block with battlements between four square towers.</summary>
    private void Castle(Vector2 at, float size, float low, Color wall, Color roof)
    {
        Corner(-1, -1);
        Block(at, new Vector2(0.31f, 0.31f) * size, low, 0.44f * size, wall, 0.24f * size);
        float top = low + (0.44f * size);
        for (int tooth = -1; tooth <= 1; tooth++)
        {
            Box(at + (new Vector2(tooth * 0.16f, 0.28f) * size), 0.045f * size, 0.03f * size, top, top + (0.08f * size), wall);
            Box(at + (new Vector2(0.28f, tooth * 0.16f) * size), 0.03f * size, 0.045f * size, top, top + (0.08f * size), wall);
        }

        Corner(1, -1);
        Corner(-1, 1);
        Corner(1, 1);

        void Corner(float x, float y)
        {
            Vector2 foot = at + (new Vector2(x, y) * 0.3f * size);
            Box(foot, 0.1f * size, 0.1f * size, low, low + (0.6f * size), wall.Lightened(0.06f));
            Box(foot, 0.125f * size, 0.125f * size, low + (0.6f * size), low + (0.68f * size), roof);
        }
    }

    /// <summary>A block under a round dome, or under a high one that runs to a point, with a slender tower beside it.</summary>
    private void Dome(Vector2 at, float size, float low, float steep, Color wall, Color roof)
    {
        float top = low + (0.3f * size);
        bool isHigh = steep >= HighDome;
        if (isHigh)
        {
            // Behind the block, where nothing hides more than its foot.
            Vector2 slender = at + (new Vector2(0.34f, -0.34f) * size);
            Hull(wall.Lightened(0.1f), 12, Disc(slender, 0.07f * size, low, low + (0.8f * size)));
            Hull(roof, 12, Cone(slender, 0.1f * size, low + (0.78f * size), low + (0.98f * size)));
        }

        Block(at, new Vector2(0.3f, 0.3f) * size, low, 0.3f * size, wall, 0.2f * size);
        if (isHigh)
        {
            Hull(roof, 18, Up(at, top + (0.14f * size), 0.25f * size), Up(at, top + (0.22f * steep * size), 0.17f * size), Up(at, top + (0.42f * steep * size), 0.01f * size));
        }
        else
        {
            // On a low drum, and flatter than half a ball. A whole one would look as if it only lay there.
            const int Sides = 10;
            Hull(wall.Lightened(0.08f), 14, Disc(at, 0.255f * size, top, top + (LowDrum * size)));
            Span<Ball> shell = stackalloc Ball[(3 * Sides) + 1];
            for (int side = 0; side < Sides; side++)
            {
                Vector2 way = Vector2.FromAngle(side * Mathf.Tau / Sides) * 0.27f * size;
                for (int ring = 0; ring < 3; ring++)
                {
                    (float sin, float cos) = MathF.SinCos(ring * Mathf.Pi / 6);
                    shell[(3 * side) + ring] = Up(at + (cos * way), top + ((LowDrum + (LowRise * steep * sin)) * size), 0);
                }
            }

            shell[^1] = Up(at, top + ((LowDrum + (LowRise * steep)) * size), 0);
            Hull(roof, 18, shell);
        }

        Hull(Gold, 8, Up(at, low + ((isHigh ? 0.3f + (0.42f * steep) : 0.32f + LowDrum + (LowRise * steep)) * size), 0.03f * size));
    }

    /// <summary>Three storeys, each smaller than the one below and each with a roof of its own.</summary>
    private void Tiers(BuildStyle style, BuildDef build, Vector2 at, float size, float low, float steep, Color wall, Color roof)
    {
        BuildDef way = build with
        {
            Roof = style.Houses switch
            {
                HouseShape.Longhouse => RoofShape.Gabled,
                HouseShape.Roundhouse => RoofShape.Hipped,
                _ => build.Roof is RoofShape.Tent or RoofShape.Flat or RoofShape.Barrel ? RoofShape.Raised : build.Roof,
            },
            Finish = WallFinish.Plain,
        };
        Covered(way, at, new Vector2(0.36f, 0.3f) * size, low, 0.2f * size, 0.17f * size, 0.15f * size, roof, wall);
        Covered(way, at, new Vector2(0.24f, 0.2f) * size, low + (0.29f * size), 0.15f * size, 0.14f * size, 0, roof, wall);
        Covered(way, at, new Vector2(0.14f, 0.12f) * size, low + (0.53f * size), 0.13f * size, 0.18f * steep * size, 0, roof, wall);
    }

    /// <summary>A square tower whose sides bend inward the higher they are, with a round stone on its top.</summary>
    private void BentTower(Vector2 at, float size, float low, Color wall, Color roof)
    {
        ReadOnlySpan<(float Half, float High)> rings = [(0.3f, 0), (0.292f, 0.2f), (0.268f, 0.4f), (0.215f, 0.6f), (0.14f, 0.75f), (0.08f, 0.82f)];
        Span<Ball> all = stackalloc Ball[rings.Length * 3];
        for (int ring = 0; ring < rings.Length; ring++)
        {
            (float half, float high) = (rings[ring].Half * size, low + (rings[ring].High * size));
            (all[3 * ring], all[(3 * ring) + 1], all[(3 * ring) + 2]) = (Up(at + new Vector2(-half, half), high, 0), Up(at + new Vector2(half, half), high, 0), Up(at + new Vector2(half, -half), high, 0));
        }

        Skin(Seen(wall), all);
        for (int ring = 1; ring < rings.Length; ring++)
        {
            // Every other part is a little darker, so that one sees how the sides bend.
            Color light = Seen(wall).Darkened(ring % 2 == 0 ? 0.12f : 0);
            Color dark = light.Darkened(0.32f);
            (Vector2 left, Vector2 front, Vector2 right) = Corners(ring, all);
            (Vector2 lowLeft, Vector2 lowFront, Vector2 lowRight) = Corners(ring - 1, all);
            brush.Quad(left, front, lowFront, lowLeft, light, light);
            brush.Quad(front, right, lowRight, lowFront, dark, dark);
        }

        Door(at, new Vector2(0.3f, 0.3f) * size, low, 0.2f * size);
        Hull(roof, 14, Disc(at, 0.13f * size, low + (0.85f * size), low + (0.88f * size)));
        Hull(roof.Lightened(0.1f), 8, Up(at, low + (0.95f * size), 0.035f * size));

        static (Vector2 Left, Vector2 Front, Vector2 Right) Corners(int ring, ReadOnlySpan<Ball> all) =>
            (Ground.ToView(all[3 * ring].At), Ground.ToView(all[(3 * ring) + 1].At), Ground.ToView(all[(3 * ring) + 2].At));
    }

    /// <param name="rise">From the top of its walls to the point of its roof.</param>
    private void SquareTower(Vector2 at, float half, float low, float high, float rise, Color wall, Color roof)
    {
        Box(at, half, half, low, low + high, wall);
        float wide = 1.18f * half;
        float edge = low + high;
        (Vector2 left, Vector2 front, Vector2 right) = (View(at + new Vector2(-wide, wide), edge), View(at + new Vector2(wide, wide), edge), View(at + new Vector2(wide, -wide), edge));
        Vector2 top = View(at, edge + rise);
        Color seen = Seen(roof);
        Outlined(top, right, front, left);
        brush.Quad(top, top, front, left, seen.Lightened(0.08f), seen.Darkened(0.08f));
        brush.Quad(top, top, right, front, seen.Darkened(0.22f), seen.Darkened(0.32f));
    }

    /// <summary>A large tree in a ring of low stones.</summary>
    private void HolyTree(Vector2 at, float size, float low, Color stones, Color leaves)
    {
        const int Stones = 8;
        for (int stone = 0; stone < Stones / 2; stone++)
        {
            Set(stone);
        }

        Hull(Bark, 7, Up(at, low + (0.02f * size), 0.075f * size), Up(at, low + (0.42f * size), 0.055f * size));
        Hull(leaves.Darkened(0.14f), 12, Up(at + (new Vector2(0.12f, -0.16f) * size), low + (0.56f * size), 0.2f * size), Up(at + (new Vector2(-0.16f, 0.1f) * size), low + (0.54f * size), 0.19f * size));
        Hull(leaves, 12, Up(at + (new Vector2(0.06f, 0.06f) * size), low + (0.52f * size), 0.21f * size), Up(at, low + (0.74f * size), 0.19f * size));
        for (int stone = Stones / 2; stone < Stones; stone++)
        {
            Set(stone);
        }

        // From the one at the back to the one in front.
        void Set(int number)
        {
            int turn = (number + 1) / 2 * (number % 2 == 0 ? 1 : -1);
            Vector2 foot = at + (Vector2.FromAngle((Mathf.Pi * 1.25f) + (turn * Mathf.Tau / Stones)) * 0.43f * size);
            Hull(stones.Darkened(0.05f * (number % 3)), 7, Up(foot, low + (0.02f * size), 0.075f * size), Up(foot, low + (0.15f * size), 0.055f * size));
        }
    }

    /// <summary>One large house, in the way in which all others are built.</summary>
    private void Mansion(BuildStyle style, BuildDef build, Vector2 at, float size, float low, float steep, Color wall, Color roof)
    {
        switch (style.Houses)
        {
            case HouseShape.Longhouse:
                LongHouse(at, 1.2f * size, roof, wall, low);
                break;
            case HouseShape.Roundhouse:
                RoundHouse(at, 1.3f * size, roof, wall, low);
                break;
            default:
                Covered(build, at, new Vector2(0.4f, 0.28f) * size, low, 0.4f * size, 0.3f * steep * size, 0.24f * size, roof, wall);
                break;
        }
    }
}
