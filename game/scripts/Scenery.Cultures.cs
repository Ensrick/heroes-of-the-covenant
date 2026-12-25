using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Villages and towns of peoples who build in another way than most.</summary>
internal sealed partial class Scenery
{
    private static readonly Color Turf = new("6f7a42");
    private static readonly Color Shingle = new("6b5138");
    private static readonly Color Tarred = new("5a4531");
    private static readonly Color Daub = new("c3ac80");
    private static readonly Color Rubble = new("8d8878");
    private static readonly Color Dust = new("8d8064");

    /// <summary>How the people build whose districts are drawn.</summary>
    public BuildStyle Houses { get; set; }

    /// <summary>A house of this people.</summary>
    /// <param name="kind">Any number. It decides what this one looks like.</param>
    /// <param name="dull">How much of its colour is that of dust, from 0 to 1.</param>
    public void Home(BuildStyle style, Vector2 at, float size, int kind, float dull = 0)
    {
        (Color? roof, Color? wall) = (PickOf(style.Build?.Roofs, kind), PickOf(style.Build?.Walls, kind));
        switch (style.Houses)
        {
            case HouseShape.Longhouse:
                LongHouse(at, size, Dull(roof ?? (kind % 3 == 1 ? Shingle : kind % 3 == 2 ? Turf.Darkened(0.12f) : Turf)), Dull(wall ?? Tarred));
                break;
            case HouseShape.Roundhouse:
                RoundHouse(at, size, Dull(roof ?? (kind % 3 == 1 ? Thatch.Darkened(0.14f) : kind % 3 == 2 ? new Color("b08d52") : Thatch)), Dull(wall ?? Daub));
                break;
            default:
                Dwelling(style.Build, at, size, Dull(roof ?? (kind % 3 == 0 ? Thatch : kind % 3 == 1 ? Brick : Slate)), Dull(wall ?? Plaster));
                break;
        }

        Color Dull(Color color) => color.Lerp(Dust, dull);
    }

    /// <summary>What goes around their towns and stands beside their battlefields.</summary>
    public static FenceShape FenceOf(BuildStyle style) => style.Build?.Fence ?? (style.Houses == HouseShape.Longhouse ? FenceShape.Stakes : FenceShape.Stone);

    /// <param name="usual">The colour for people who say nothing about it.</param>
    public static Color OfFence(BuildStyle style, Color usual) => style.Build?.FenceColor is { } own ? new Color(own) : usual;

    /// <summary>A house in which people work, in the way of these people. The colour of its roof says what they do there.</summary>
    private void Workplace(Vector2 at, float size, Color roof, Color? walls = null)
    {
        (Color? above, Color? around) = (PickOf(Houses.Build?.Roofs, 0), PickOf(Houses.Build?.Walls, 0));
        switch (Houses.Houses)
        {
            case HouseShape.Longhouse:
                LongHouse(at, 0.88f * size, roof.Lerp(above ?? Turf, 0.3f), around ?? Tarred);
                break;
            case HouseShape.Roundhouse:
                RoundHouse(at, 1.15f * size, roof.Lerp(above ?? Thatch, 0.4f), around ?? (walls is { } wall && wall != Timber ? wall : Daub));
                break;
            default:
                Dwelling(Houses.Build, at, size, above is { } own ? roof.Lerp(own, 0.5f) : roof, around ?? walls);
                break;
        }
    }

    /// <summary>The largest building of a capital: a keep, a hall or a tall round tower.</summary>
    public void Keep(BuildStyle style, Vector2 at, float size, Color owner)
    {
        LandmarkDef? own = style.Build?.Keep;
        if (own is { Top: not null })
        {
            Landmark(own, style, at, 0.6f * size, 1.75f * size, owner);
            return;
        }

        switch (style.Houses)
        {
            case HouseShape.Longhouse:
                Shadow(at, 0.95f * size);
                Hall(own, at, 1.7f * size, owner);
                break;
            case HouseShape.Roundhouse:
                Shadow(at, 0.7f * size);
                RoundTower(own, at, 1.7f * size, owner);
                break;
            default:
                Keep(own, at, size, owner);
                break;
        }
    }

    /// <summary>A long house with a gilded roof on a mound.</summary>
    /// <param name="own">What a culture says about its colours, or null, like below.</param>
    private void Hall(LandmarkDef? own, Vector2 at, float size, Color owner)
    {
        Hull(Turf.Darkened(0.15f), 16, Disc(at + new Vector2(0, 0.03f * size), 0.34f * size, 0, 0.05f * size));
        LongHouse(at, 1.15f * size, new Color(own?.Roof ?? "b8893c"), own?.Walls is { } walls ? new Color(walls) : Tarred);
        Flag(at + new Vector2(0.02f * size, 0), 0.5f * size, 0.5f * size, owner);
    }

    /// <summary>Of rubble, without a roof, and narrower toward its top.</summary>
    private void RoundTower(LandmarkDef? own, Vector2 at, float size, Color owner)
    {
        Hull(own?.Walls is { } walls ? new Color(walls) : Rubble.Lightened(0.1f), 16, [.. Disc(at, 0.21f * size, 0, 0), .. Disc(at, 0.135f * size, 0.8f * size, 0.82f * size)]);
        Hull(Dark, 12, Disc(at, 0.1f * size, 0.82f * size, 0.825f * size));
        Flag(at, 0.82f * size, 0.42f * size, owner);
        Vector2 door = at + new Vector2(0, 0.205f * size);
        Vector2 wide = new(0.035f * size, 0);
        Color black = Seen(Dark);
        brush.Quad(View(door - wide, 0.13f * size), View(door + wide, 0.13f * size), View(door + wide, 0), View(door - wide, 0), black, black);
    }

    /// <summary>Low walls of dark wood under a long roof of turf or shingles. The boards of its gables cross above the ridge.</summary>
    /// <param name="low">How high its floor lies above the ground, like below.</param>
    private void LongHouse(Vector2 at, float size, Color roof, Color wall, float low = 0)
    {
        Vector2 half = new Vector2(0.36f, 0.17f) * size;
        const float Rise = 0.28f;
        float high = 0.13f * size;
        Gabled(at, half, high, Rise * size, 0.11f * size, roof, wall, low);
        Color board = Seen(wall.Lightened(0.25f));
        for (int end = -1; end <= 1; end += 2)
        {
            Vector2 ridge = at + new Vector2(end * half.X * 1.1f, 0);
            float top = low + high + (Rise * size);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 from = View(ridge + new Vector2(0, side * 0.05f * size), top - (0.06f * size));
                Vector2 to = View(ridge - new Vector2(0, side * 0.07f * size), top + (0.1f * size));
                Vector2 wide = (to - from).Orthogonal().Normalized() * Math.Max(0.6f, 1.1f * size);
                brush.Quad(from - wide, from + wide, to + wide, to - wide, board, board);
            }
        }
    }

    /// <summary>A round wall of daub under a pointed roof of thatch that reaches far down.</summary>
    private void RoundHouse(Vector2 at, float size, Color roof, Color wall, float low = 0)
    {
        Hull(wall, 12, Disc(at, 0.21f * size, low, low + (0.17f * size)));
        Vector2 door = at + new Vector2(0.02f * size, 0.21f * size);
        Color black = Seen(Dark);
        Vector2 wide = new(0.05f * size, 0);
        brush.Quad(View(door - wide, low + (0.14f * size)), View(door + wide, low + (0.14f * size)), View(door + wide, low), View(door - wide, low), black, black);
        Hull(roof, 14, Cone(at, 0.29f * size, low + (0.15f * size), low + (0.5f * size)));
        Hull(roof.Darkened(0.25f), 8, Up(at, low + (0.47f * size), 0.022f * size), Up(at, low + (0.53f * size), 0.012f * size));
    }

    /// <summary>A few houses around a tall stone.</summary>
    private void OtherVillage(BuildStyle style, Vector2 at, float size, Color owner, int kind)
    {
        Shadow(at, 0.7f * size);
        bool isLong = style.Houses == HouseShape.Longhouse;
        (Vector2 Spot, float Size)[] homes = isLong
            ? [(new(-0.08f, -0.36f), 1), (new(0.14f, 0.38f), 1.06f)]
            : [(new(-0.32f, -0.3f), 0.95f), (new(0.3f, -0.28f), 0.85f), (new(-0.3f, 0.32f), 0.85f), (new(0.32f, 0.34f), 1)];
        for (int home = 0; home < homes.Length; home++)
        {
            if (home == homes.Length / 2)
            {
                StandingStone(at + (new Vector2(isLong ? -0.36f : 0.02f, 0.02f) * size), size);
                Flag(at + (new Vector2(isLong ? 0.3f : -0.02f, -0.02f) * size), 0, 0.72f * size, owner);
            }

            Home(style, at + (homes[home].Spot * size), size * homes[home].Size, kind + home);
        }
    }

    private void StandingStone(Vector2 at, float size) =>
        Hull(Stone.Darkened(0.05f), 8, Up(at, 0.02f * size, 0.06f * size), Up(at, 0.24f * size, 0.04f * size));

    /// <summary>Long houses behind a wall of stakes. The largest of them is the hall of a capital.</summary>
    private void TownOfLongHouses(BuildStyle style, Vector2 at, float size, Color owner, bool isCapital)
    {
        float half = 0.62f * size;
        bool hasStone = FenceOf(style) == FenceShape.Stone;
        Shadow(at, 0.95f * size);
        Stakes(-half, -half, half, -half);
        Stakes(-half, -half, -half, half);
        CornerTower(-half, -half, isCapital ? Shingle : owner);
        Home(style, at + (new Vector2(-0.06f, -0.4f) * size), 0.78f * size, 0);
        if (isCapital && style.Build?.Keep is { Top: not null } keep)
        {
            Landmark(keep, style, at, RoomOfKeep * size, 0.9f * size, owner);
        }
        else if (isCapital)
        {
            Hall(style.Build?.Keep, at + new Vector2(0, -0.02f * size), size, owner);
        }
        else
        {
            Home(style, at + (new Vector2(0.14f, -0.03f) * size), 0.8f * size, 1);
        }

        CornerTower(half, -half, owner);
        CornerTower(-half, half, owner);
        Home(style, at + (new Vector2(-0.08f, 0.36f) * size), 0.78f * size, isCapital ? 1 : 2);
        Stakes(half, -half, half, half);
        Stakes(-half, half, -0.09f * size, half);
        Stakes(0.09f * size, half, half, half);
        CornerTower(half, half, isCapital ? owner : Shingle);
        if (!isCapital)
        {
            Flag(at + new Vector2(half, half), 0.55f * size, 0.36f * size, owner);
        }

        void Stakes(float fromX, float fromY, float toX, float toY)
        {
            (Vector2 from, Vector2 to) = (new(fromX, fromY), new(toX, toY));
            if (hasStone)
            {
                Vector2 reach = (to - from).Abs() / 2;
                Box(at + ((from + to) / 2), Math.Max(reach.X, 0.045f * size), Math.Max(reach.Y, 0.045f * size), 0, 0.26f * size, OfFence(style, Stone));
                return;
            }

            Palisade(View(at + from, 0), View(at + to, 0), 0.25f * size, (to - from).Length() / (0.085f * size), OfFence(style, Bark.Lightened(0.12f)));
        }

        void CornerTower(float x, float y, Color roof)
        {
            if (hasStone)
            {
                Tower(at + new Vector2(x, y), 0.1f * size, 0.42f * size, OfFence(style, Stone), roof);
            }
            else
            {
                WoodenTower(at + new Vector2(x, y), 0.095f * size, 0.4f * size, roof, OfFence(style, Tarred));
            }
        }
    }

    /// <summary>Pointed stakes side by side.</summary>
    /// <param name="from">In points of the view, like the other end.</param>
    /// <param name="high">Without the points, in tiles.</param>
    /// <param name="stakes">About how many of them.</param>
    /// <param name="color">Null for ordinary wood.</param>
    public void Palisade(Vector2 from, Vector2 to, float high, float stakes, Color? color = null)
    {
        int count = Math.Max(1, Mathf.RoundToInt(stakes));
        Color wood = Seen(color ?? Bark.Lightened(0.12f));
        Color line = Seen(Line);
        Vector2 step = (to - from) / count;
        Vector2 up = View(Vector2.Zero, high);
        Vector2 tip = View(Vector2.Zero, 1.28f * high) + (step / 2);
        Vector2 edge = new(0, Outline);
        brush.Quad(from + up - edge, to + up - edge, to + edge, from + edge, line, line);
        for (int stake = 0; stake < count; stake++)
        {
            Vector2 left = from + (step * stake);
            Vector2 right = left + step;
            Color seen = stake % 2 == 0 ? wood : wood.Darkened(0.14f);
            brush.Quad(left + up - (edge / 2), left + tip - edge, right + up - (edge / 2), right + up, line, line);
            brush.Quad(left + up, left + tip, right + up, right + up, seen, seen);
            brush.Quad(left + up, right + up, right, left, seen, seen.Darkened(0.2f));
        }
    }

    /// <summary>A square tower of dark wood with a pointed roof.</summary>
    /// <param name="wall">Null for the usual wood.</param>
    public void WoodenTower(Vector2 at, float half, float high, Color roof, Color? wall = null)
    {
        Box(at, half, half, 0, high, (wall ?? Tarred).Lightened(0.1f));
        float wide = half * 1.35f;
        (Vector2 left, Vector2 front, Vector2 right) = (View(at + new Vector2(-wide, wide), high), View(at + new Vector2(wide, wide), high), View(at + new Vector2(wide, -wide), high));
        Vector2 top = View(at, high + (2.3f * half));
        Color seen = Seen(roof);
        Outlined(top, right, front, left);
        brush.Quad(top, top, front, left, seen.Lightened(0.08f), seen.Darkened(0.08f));
        brush.Quad(top, top, right, front, seen.Darkened(0.22f), seen.Darkened(0.32f));
    }

    /// <summary>Round houses behind a round wall of rubble. A capital has a tower that grows narrower toward its top.</summary>
    private void TownOfRoundHouses(BuildStyle style, Vector2 at, float size, Color owner, bool isCapital)
    {
        bool hasStakes = FenceOf(style) == FenceShape.Stakes;
        Color fence = OfFence(style, hasStakes ? Bark.Lightened(0.12f) : Rubble);
        const int Parts = 20;
        float radius = 0.7f * size;
        float inside = 0.62f * size;
        float high = 0.21f * size;
        Shadow(at, 0.95f * size);
        for (int part = 0; part < Parts; part++)
        {
            Wall(part, isBehind: true);
        }

        Vector2[] homes = [new(-0.32f, -0.3f), new(0.12f, -0.42f), new(-0.42f, 0.12f), new(0.4f, -0.12f), new(-0.14f, 0.38f), new(0.3f, 0.3f)];
        for (int home = 0; home < homes.Length; home++)
        {
            if (home == 3 && isCapital)
            {
                Vector2 middle = at + (new Vector2(-0.02f, -0.02f) * size);
                if (style.Build?.Keep is { Top: not null } keep)
                {
                    Landmark(keep, style, middle, RoomOfKeep * size, 0.9f * size, owner);
                }
                else
                {
                    RoundTower(style.Build?.Keep, middle, size, owner);
                }
            }

            Home(style, at + (homes[home] * size), (isCapital ? 0.72f : 0.8f) * size, home);
        }

        for (int part = 0; part < Parts; part++)
        {
            Wall(part, isBehind: false);
        }

        // The gate in the part that looks down to the left, between two huts for the guards.
        Color black = Seen(Dark);
        Vector2 gate = at + new Vector2(0, radius + 0.01f);
        Vector2 wide = new(0.08f * size, 0);
        brush.Quad(View(gate - wide, 0.17f * size), View(gate + wide, 0.17f * size), View(gate + wide, 0), View(gate - wide, 0), black, black);
        Tower(at + new Vector2(-0.15f * size, 0.67f * size), 0.075f * size, 0.27f * size, fence, owner);
        Tower(at + new Vector2(0.15f * size, 0.67f * size), 0.075f * size, 0.27f * size, fence, owner);
        if (!isCapital)
        {
            Flag(at + (new Vector2(0.52f, 0.45f) * size), 0.2f * size, 0.42f * size, owner);
        }

        // Of the parts behind, the side toward the houses is seen, and of those in front the one away from them.
        void Wall(int part, bool isBehind)
        {
            Vector2 from = Vector2.FromAngle((part - 0.5f) * Mathf.Tau / Parts);
            Vector2 to = Vector2.FromAngle((part + 0.5f) * Mathf.Tau / Parts);
            Vector2 middle = from + to;
            if (isBehind != middle.X + middle.Y < 0.01f)
            {
                return;
            }

            if (hasStakes)
            {
                // From the left to the right, so that the same side of every stake is dark.
                (Vector2 one, Vector2 other) = (View(at + (from * radius), 0), View(at + (to * radius), 0));
                Palisade(one.X < other.X ? one : other, one.X < other.X ? other : one, high, 3, fence);
                return;
            }

            float face = isBehind ? inside : radius;
            float light = Mathf.InverseLerp(-2, 2, isBehind ? middle.X - middle.Y : middle.Y - middle.X);
            Color wall = Seen(part % 2 == 0 ? fence : fence.Darkened(0.07f)).Darkened(0.3f * (1 - light));
            Outlined(View(at + (from * face), high), View(at + (to * face), high), View(at + (to * face), 0), View(at + (from * face), 0));
            Outlined(View(at + (from * radius), high), View(at + (to * radius), high), View(at + (to * inside), high), View(at + (from * inside), high));
            brush.Quad(View(at + (from * face), high), View(at + (to * face), high), View(at + (to * face), 0), View(at + (from * face), 0), wall, wall.Darkened(0.14f));
            Color top = Seen(fence).Lightened(0.16f);
            brush.Quad(View(at + (from * radius), high), View(at + (to * radius), high), View(at + (to * inside), high), View(at + (from * inside), high), top, top);
        }
    }
}
