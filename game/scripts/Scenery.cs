using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Draws placeholder land and buildings from simple shapes, seen from the angle of the <see cref="Ground"/>. Real art will
/// replace it. Everything stands around a point of the ground, and sizes are in tiles.
/// </summary>
internal sealed partial class Scenery(Brush brush)
{
    private static readonly Color Line = new("1c1814");
    private static readonly Color Bark = new("5b452f");
    private static readonly Color Stone = new("a39c90");
    private static readonly Color Plaster = new("d9caa6");
    private static readonly Color Thatch = new("a07f45");
    private static readonly Color Slate = new("5d6773");
    private static readonly Color Marble = new("dfdacd");
    private static readonly Color Dark = new("17120e");

    /// <summary>Width of the dark lines around everything, in points of the view.</summary>
    public float Outline { get; set; } = 1.2f;

    /// <summary>How much darker everything is drawn.</summary>
    public float Fog { get; set; }

    /// <summary>How much paler, see <see cref="Land"/>.</summary>
    public float Haze { get; set; }

    /// <param name="owner">Colour of whoever owns it.</param>
    /// <param name="kind">Any number. It decides what this one looks like.</param>
    /// <param name="style">How its people build.</param>
    public void Place(PlaceShape shape, Vector2 at, Color owner, int kind, BuildStyle style)
    {
        float size = SizeOf(shape);
        switch (shape)
        {
            case PlaceShape.Castle or PlaceShape.Town when style.Houses == HouseShape.Longhouse:
                TownOfLongHouses(style, at, size, owner, isCapital: shape == PlaceShape.Castle);
                break;
            case PlaceShape.Castle or PlaceShape.Town when style.Houses == HouseShape.Roundhouse:
                TownOfRoundHouses(style, at, size, owner, isCapital: shape == PlaceShape.Castle);
                break;
            case PlaceShape.Castle:
            case PlaceShape.Town:
                Town(style, at, size, owner, isCapital: shape == PlaceShape.Castle);
                break;
            case PlaceShape.Village when style.Houses != HouseShape.Gabled:
                OtherVillage(style, at, size, owner, kind);
                break;
            case PlaceShape.Village:
                Village(style.Build, at, size, owner, kind);
                break;
            case PlaceShape.Temple:
                Temple(style, at, size, owner);
                break;
            case PlaceShape.Camp:
                Camp(at, size, owner);
                break;
            case PlaceShape.Mound:
                Mound(at, size, owner);
                break;
            case PlaceShape.Fort:
                Fort(at, size, owner);
                break;
            case PlaceShape.Ruins:
                Ruins(at, size, owner);
                break;
            case PlaceShape.Thicket:
                Thicket(at, size, owner);
                break;
            case PlaceShape.Stones:
                Stones(at, size, owner);
                break;
            case PlaceShape.Fields or PlaceShape.Pasture or PlaceShape.Fishery or PlaceShape.Vineyard or PlaceShape.Mine:
                Hamlet(shape, at, size, owner);
                break;
            default:
                Cave(at, size, owner);
                break;
        }
    }

    /// <summary>How far a place reaches from its middle along the ground, and how high its walls and roofs stand, in tiles. Flags do not count.</summary>
    public static (float Reach, float Height) MeasuresOf(PlaceShape shape)
    {
        (float reach, float height) = shape switch
        {
            PlaceShape.Castle => (0.72f, 0.9f),
            PlaceShape.Town => (0.72f, 0.5f),
            PlaceShape.Village => (0.62f, 0.42f),
            PlaceShape.Temple => (0.58f, 0.85f),
            PlaceShape.Camp => (0.5f, 0.42f),
            PlaceShape.Mound => (0.5f, 0.4f),
            PlaceShape.Fort => (0.55f, 0.6f),
            PlaceShape.Ruins => (0.55f, 0.72f),
            PlaceShape.Thicket => (0.6f, 0.8f),
            PlaceShape.Stones => (0.55f, 0.72f),
            PlaceShape.Fields => (0.6f, 0.7f),
            PlaceShape.Pasture or PlaceShape.Fishery or PlaceShape.Vineyard => (0.6f, 0.42f),
            PlaceShape.Mine => (0.6f, 0.66f),
            _ => (0.5f, 0.6f),
        };
        float size = SizeOf(shape);
        return (reach * size, height * size);
    }

    /// <param name="kind">Any number. It decides what this one looks like.</param>
    public void Tree(Vector2 at, float size, Color leaves, int kind)
    {
        Shadow(at, 0.3f * size);
        Hull(Bark, 6, Up(at, 0, 0.06f * size), Up(at, 0.35f * size, 0.045f * size));
        leaves = kind % 3 == 0 ? leaves.Lightened(0.08f) : kind % 3 == 1 ? leaves.Darkened(0.08f) : leaves;
        if (kind % 4 == 0)
        {
            // One with a round crown among the firs.
            Hull(leaves.Lightened(0.06f), 9, Up(at + (new Vector2(0.06f, -0.06f) * size), 0.55f * size, 0.27f * size), Up(at, 0.85f * size, 0.2f * size));
            return;
        }

        for (int layer = 0; layer < 3; layer++)
        {
            float low = (0.28f + (0.27f * layer)) * size;
            Hull(leaves.Lightened(0.05f * layer), 7, Up(at, low, (0.27f - (0.06f * layer)) * size), Up(at, low + (0.42f * size), 0.015f * size));
        }
    }

    /// <summary>A round hill that comes out of the ground without an edge. Only light and shade show it.</summary>
    /// <param name="size">How wide it is.</param>
    public void Hill(Vector2 at, float size, Color color)
    {
        const int Rings = 5;
        const int Sides = 16;
        float wide = 0.5f * size;
        float high = 0.3f * size;
        color = Seen(color);

        // The far side first, because the near one covers it.
        for (int side = 0; side < Sides / 2; side++)
        {
            for (int ring = 0; ring < Rings; ring++)
            {
                Piece(side, ring);
                Piece(-1 - side, ring);
            }
        }

        void Piece(int side, int ring)
        {
            Span<(Vector2 At, Color Color)> piece = [On(side, ring), On(side + 1, ring), On(side + 1, ring + 1), On(side, ring + 1)];
            brush.Fan(piece[0].At, piece[0].Color, piece[1..], isClosed: false);
        }

        // Side 0 lies at the back. Ring 0 is the foot, which nobody can tell from the ground, and the last one the top.
        (Vector2 At, Color Color) On(int side, int ring)
        {
            float far = 1 - ((float)ring / Rings);
            Vector2 way = Vector2.FromAngle((Mathf.Pi * 1.25f) + (side * Mathf.Tau / Sides));
            float rest = 1 - (far * far);
            float slope = 4 * far * rest * high / wide;

            // The light comes from the left and from above. On flat ground it changes nothing.
            Vector3 up = new Vector3(way.X * slope, way.Y * slope, 1).Normalized();
            float light = up.Dot(new Vector3(-0.72f, 0.12f, 0.68f)) - 0.68f;
            Color shade = light > 0 ? color.Lightened(light * 0.7f) : color.Darkened(-light * 0.6f);
            return (View(at + (way * far * wide), rest * rest * high), new Color(shade, ring == 0 ? 0 : 1));
        }
    }

    /// <summary>A mountain with a light and a dark side, and spurs that run down into the land.</summary>
    /// <param name="kind">Any number. It decides what this one looks like.</param>
    public void Peak(Vector2 at, float size, Color color, int kind, bool hasSnow = false)
    {
        float high = (0.86f + (0.1f * (kind % 4))) * size;
        float wide = 0.56f * size;
        float lean = 0.1f * ((kind % 3) - 1) * size;
        Vector2 top = View(at + new Vector2(lean, -lean), high);
        Vector2 left = View(at + new Vector2(-wide, wide), 0);
        Vector2 right = View(at + new Vector2(wide, -wide), 0);
        Vector2 front = View(at + new Vector2(wide * 0.62f, wide * 0.62f), 0);
        Vector2 frontLeft = View(at + new Vector2(-wide * 0.05f, wide * 0.8f), 0);
        Vector2 frontRight = View(at + new Vector2(wide * 0.8f, -wide * 0.05f), 0);

        // The two shoulders, and the edge between light and dark that runs down in a zigzag.
        Vector2 shoulderLeft = top.Lerp(left, 0.45f) + (new Vector2(-3, -5 - (kind % 5)) * size);
        Vector2 shoulderRight = top.Lerp(right, 0.55f) + (new Vector2(3, -4 - (kind / 5 % 6)) * size);
        Vector2 upper = top.Lerp(front, 0.34f) + new Vector2((kind % 2 == 0 ? 6 : -5) * size, 0);
        Vector2 lower = top.Lerp(front, 0.68f) + new Vector2((kind % 2 == 0 ? -4 : 6) * size, 0);
        color = Seen(color);
        Color light = color.Lightened(0.2f);
        Color dark = color.Darkened(0.36f);
        Color foot = new(color.Darkened(0.06f), 0);
        Color darkFoot = new(color.Darkened(0.25f), 0);
        Color line = Seen(Line);

        // Only the sky line is drawn. Below, the rock goes over into the land.
        Edge(left.Lerp(shoulderLeft, 0.62f), shoulderLeft);
        Edge(shoulderLeft, top);
        Edge(top, shoulderRight);
        Edge(shoulderRight, right.Lerp(shoulderRight, 0.62f));

        brush.Fan(top, light, [(shoulderLeft, light.Darkened(0.05f)), (lower, color), (upper, color.Lightened(0.08f))], isClosed: false);
        brush.Fan(shoulderLeft, light.Darkened(0.05f), [(left, foot), (frontLeft, foot), (lower, color)], isClosed: false);
        brush.Fan(lower, color, [(frontLeft, foot), (front, foot)], isClosed: false);
        brush.Fan(top, dark, [(upper, dark), (lower, dark.Lightened(0.05f)), (shoulderRight, dark.Darkened(0.1f))], isClosed: false);
        brush.Fan(shoulderRight, dark.Darkened(0.1f), [(lower, dark.Lightened(0.05f)), (frontRight, darkFoot), (right, darkFoot)], isClosed: false);
        brush.Fan(lower, dark.Lightened(0.05f), [(front, darkFoot), (frontRight, darkFoot)], isClosed: false);

        // Spurs catch the light on the dark side, and throw shade on the light one.
        brush.Fan(shoulderRight.Lerp(top, 0.35f), color.Darkened(0.16f), [(shoulderRight.Lerp(lower, 0.5f), color.Darkened(0.2f)), (frontRight, darkFoot)], isClosed: false);
        brush.Fan(shoulderLeft.Lerp(top, 0.3f), color.Darkened(0.1f), [(shoulderLeft.Lerp(lower, 0.45f), color.Darkened(0.12f)), (frontLeft, foot)], isClosed: false);
        if (hasSnow)
        {
            Color snow = Seen(new Color("eef1f4"));
            Color shade = snow.Darkened(0.22f);
            Vector2 middle = top.Lerp(upper, 0.95f);
            brush.Fan(top, snow, [(top.Lerp(shoulderLeft, 0.72f), snow), (top.Lerp(shoulderLeft, 0.5f).Lerp(middle, 0.35f), snow), (top.Lerp(shoulderLeft, 0.62f).Lerp(middle, 0.6f), snow), (middle, snow)], isClosed: false);
            brush.Fan(top, shade, [(middle, shade), (top.Lerp(shoulderRight, 0.4f).Lerp(middle, 0.5f), shade), (top.Lerp(shoulderRight, 0.62f), shade)], isClosed: false);
        }

        void Edge(Vector2 from, Vector2 to)
        {
            Vector2 aside = (to - from).Orthogonal().Normalized() * Outline;
            brush.Quad(from - aside, from + aside, to + aside, to - aside, line, line);
        }
    }

    /// <summary>Blades that grow in water.</summary>
    public void Reeds(Vector2 at, float size, Color color)
    {
        color = Seen(color);
        for (int blade = -2; blade <= 2; blade++)
        {
            Vector2 foot = View(at, 0) + new Vector2(blade * 4 * size, Math.Abs(blade));
            Vector2 tip = foot + new Vector2(blade * 3 * size, -(16 - (3 * Math.Abs(blade))) * size);
            brush.Quad(foot - new Vector2(1.2f, 0), foot + new Vector2(1.2f, 0), tip, tip, color.Darkened(0.3f), color.Lightened(0.2f));
        }
    }

    /// <summary>A light line on the water.</summary>
    public void Wave(Vector2 at, float size, Color color)
    {
        Vector2 middle = View(at, 0);
        Color light = new(Seen(color.Lightened(0.35f)), 0.7f);
        Vector2 half = new(9 * size, 0);
        Vector2 rise = new(0, -3 * size);
        Vector2 thick = new(0, 1.6f);
        brush.Quad(middle - half, middle - half + thick, middle + rise + thick, middle + rise, light, light);
        brush.Quad(middle + rise, middle + rise + thick, middle + half + thick, middle + half, light, light);
    }

    /// <summary>A house with a gable, whose ridge runs down to the right.</summary>
    public void House(Vector2 at, float size, Color roof, Color? walls = null) =>
        Gabled(at, new Vector2(0.26f, 0.19f) * size, 0.24f * size, 0.2f * size, 0.14f * size, roof, walls ?? Plaster);

    /// <param name="half">From its middle to its walls.</param>
    /// <param name="high">Of the walls.</param>
    /// <param name="rise">From the top of the walls to the ridge.</param>
    /// <param name="door">How high the door is.</param>
    /// <param name="low">How high the floor lies above the ground.</param>
    private void Gabled(Vector2 at, Vector2 half, float high, float rise, float door, Color roof, Color wall, float low = 0, WallFinish finish = WallFinish.Plain)
    {
        (float length, float width) = (half.X, half.Y);
        float top = low + high + rise;
        Walls(at, half, low, low + high, wall, finish);
        const float Eaves = 1.18f;
        float edge = low + (high * 0.92f);
        Vector2 nearLeft = View(at + new Vector2(-length * 1.1f, width * Eaves), edge);
        Vector2 nearRight = View(at + new Vector2(length * 1.1f, width * Eaves), edge);
        Vector2 farRight = View(at + new Vector2(length * 1.1f, -width * Eaves), edge);
        Vector2 ridgeLeft = View(at + new Vector2(-length * 1.1f, 0), top);
        Vector2 ridgeRight = View(at + new Vector2(length * 1.1f, 0), top);
        Vector2 gableNear = View(at + new Vector2(length, width), low + high);
        Vector2 gableFar = View(at + new Vector2(length, -width), low + high);
        Vector2 gableTop = View(at + new Vector2(length, 0), low + ((high + rise) * 0.98f));
        roof = Seen(roof);
        wall = Seen(wall).Darkened(0.3f);
        if ((ridgeRight - ridgeLeft).Cross(farRight - ridgeRight) < 0)
        {
            // Of a roof as flat as this one sees the far side as well.
            Vector2 farLeft = View(at + new Vector2(-length * 1.1f, -width * Eaves), edge);
            Outlined(farLeft, farRight, ridgeRight, ridgeLeft);
            brush.Quad(farLeft, farRight, ridgeRight, ridgeLeft, roof.Lightened(0.12f), roof.Lightened(0.2f));
        }

        Outlined(ridgeRight, farRight, gableNear, nearRight);
        brush.Quad(gableTop, gableFar, gableNear, gableTop, wall, wall);
        Outlined(ridgeLeft, ridgeRight, nearRight, nearLeft);
        brush.Quad(ridgeLeft, ridgeRight, nearRight, nearLeft, roof.Lightened(0.1f), roof.Darkened(0.12f));
        brush.Quad(ridgeRight, farRight, farRight + new Vector2(-1, 2.5f), ridgeRight + new Vector2(-1, 2.5f), roof.Darkened(0.4f), roof.Darkened(0.4f));

        // A door on the side that looks at us.
        Vector2 left = at + new Vector2(-length * 0.15f, width);
        Vector2 right = left + new Vector2(door * 0.57f, 0);
        Color black = Seen(Dark);
        brush.Quad(View(left, low + door), View(right, low + door), View(right, low), View(left, low), black, black);
    }

    /// <summary>A round tower, with a pointed roof or with battlements.</summary>
    public void Tower(Vector2 at, float radius, float high, Color wall, Color? roof)
    {
        Hull(wall, 14, Disc(at, radius, 0, high));
        if (roof is { } color)
        {
            Hull(color, 14, Cone(at, radius * 1.25f, high, high + (radius * 2.6f)));
            return;
        }

        Hull(wall.Lightened(0.08f), 14, Disc(at, radius * 1.15f, high, high + (radius * 0.5f)));
        Hull(Dark, 14, Disc(at, radius * 0.85f, high + (radius * 0.48f), high + (radius * 0.5f)));
        for (int tooth = 0; tooth < 6; tooth++)
        {
            Vector2 foot = at + (Vector2.FromAngle((tooth + 0.5f) * Mathf.Tau / 6) * radius);
            Box(foot, radius * 0.2f, radius * 0.2f, high + (radius * 0.5f), high + (radius * 0.9f), wall.Lightened(0.08f));
        }
    }

    /// <summary>What a merchant carries.</summary>
    public void Sack(Vector2 at)
    {
        Color cloth = new("b98d55");
        Hull(cloth, 12, Up(at, 0.2f, 0.2f), Up(at, 0.36f, 0.1f));
        Hull(cloth.Lightened(0.1f), 8, Up(at, 0.5f, 0.04f), Up(at, 0.58f, 0.08f));
    }

    /// <summary>A flag in the colour of whoever owns the place.</summary>
    public void Flag(Vector2 at, float from, float high, Color color)
    {
        Vector2 foot = View(at, from);
        Vector2 top = View(at, from + high);
        Color pole = Seen(Bark);
        color = Seen(color);
        brush.Quad(foot - new Vector2(1.2f, 0), foot + new Vector2(1.2f, 0), top + new Vector2(1.2f, 0), top - new Vector2(1.2f, 0), pole, pole);
        Vector2 tail = top + new Vector2(22, 7);
        Outlined(top + new Vector2(1, 0), tail, top + new Vector2(1, 14), top + new Vector2(1, 14));
        brush.Quad(top + new Vector2(1, 0), top + new Vector2(1, 14), tail, tail, color, color.Darkened(0.2f));
    }

    /// <summary>A walled town. A capital is larger and has a keep.</summary>
    private void Town(BuildStyle style, Vector2 at, float size, Color owner, bool isCapital)
    {
        float half = 0.62f * size;
        Shadow(at, 0.95f * size);
        bool hasStakes = FenceOf(style) == FenceShape.Stakes;
        Color wall = OfFence(style, Stone);
        Wall(new Vector2(-half, -half), new Vector2(half, -half));
        Wall(new Vector2(-half, -half), new Vector2(-half, half));
        CornerTower(-half, -half, 0.1f, 0.42f, null);

        // Behind the walls one sees roofs and hardly anything below them.
        BuildDef? inside = style.Build is { } way ? way with { Finish = WallFinish.Plain, Stands = Footing.Ground } : null;
        Vector2[] houses = [new(-0.3f, -0.34f), new(0.18f, -0.36f), new(-0.36f, 0.08f), new(0.3f, 0.02f), new(-0.12f, 0.34f), new(0.33f, 0.36f)];
        for (int house = 0; house < houses.Length; house++)
        {
            if (house == 3 && isCapital)
            {
                Vector2 middle = at + (new Vector2(-0.02f, -0.02f) * size);
                if (style.Build?.Keep is { Top: not null } keep)
                {
                    Landmark(keep, style, middle, RoomOfKeep * size, 0.9f * size, owner);
                }
                else
                {
                    Color tower = style.Build?.Keep?.Walls is { } own ? new Color(own) : wall.Lightened(0.08f);
                    Tower(middle, 0.17f * size, 0.85f * size, tower, style.Build?.Keep?.Roof is { } above ? new Color(above) : null);
                    Flag(middle, 0.9f * size, 0.42f * size, owner);
                }
            }

            Color roof = house % 3 == 0 ? Thatch : house % 3 == 1 ? new Color("8c4a36") : Slate;
            Dwelling(inside, at + (houses[house] * size), 0.8f * size, PickOf(style.Build?.Roofs, house) ?? roof, PickOf(style.Build?.Walls, house));
        }

        CornerTower(half, -half, 0.1f, 0.42f, owner);
        CornerTower(-half, half, 0.1f, 0.42f, owner);
        Wall(new Vector2(half, -half), new Vector2(half, half));
        Wall(new Vector2(-half, half), new Vector2(half, half));

        // The gate in the wall that looks down to the left.
        Vector2 gate = at + new Vector2(0, half + 0.05f);
        Color black = Seen(Dark);
        brush.Quad(
            View(gate + new Vector2(-0.08f * size, 0), 0.17f * size), View(gate + new Vector2(0.08f * size, 0), 0.17f * size), View(gate + new Vector2(0.08f * size, 0), 0),
            View(gate + new Vector2(-0.08f * size, 0), 0), black, black);
        CornerTower(half, half, 0.12f, 0.46f, isCapital ? owner : null);
        if (!isCapital)
        {
            Flag(at + new Vector2(half, half), 0.5f * size, 0.38f * size, owner);
        }

        void CornerTower(float x, float y, float radius, float high, Color? roof)
        {
            if (hasStakes)
            {
                WoodenTower(at + new Vector2(x, y), 0.95f * radius * size, 0.95f * high * size, roof ?? Shingle, OfFence(style, Tarred));
            }
            else
            {
                Tower(at + new Vector2(x, y), radius * size, high * size, wall, roof);
            }
        }

        void Wall(Vector2 from, Vector2 to)
        {
            if (hasStakes)
            {
                Palisade(View(at + from, 0), View(at + to, 0), 0.25f * size, (to - from).Length() / (0.085f * size), wall);
                return;
            }

            Vector2 middle = at + ((from + to) / 2);
            Vector2 reach = (to - from).Abs() / 2;
            Box(middle, Math.Max(reach.X, 0.045f * size), Math.Max(reach.Y, 0.045f * size), 0, 0.26f * size, wall);
        }
    }

    /// <summary>A few houses around a well.</summary>
    private void Village(BuildDef? build, Vector2 at, float size, Color owner, int kind)
    {
        Shadow(at, 0.7f * size);
        Home(new Vector2(-0.3f, -0.3f), 0, Thatch);
        Home(new Vector2(0.32f, -0.2f), 1, kind % 2 == 0 ? Slate : Thatch);
        Hull(Stone, 10, Disc(at + (new Vector2(0.02f, 0.08f) * size), 0.06f * size, 0, 0.09f * size));
        Flag(at + (new Vector2(-0.02f, -0.02f) * size), 0, 0.72f * size, owner);
        Home(new Vector2(-0.12f, 0.42f), 2, new Color("8c4a36"));

        void Home(Vector2 spot, int number, Color roof) =>
            Dwelling(build, at + (spot * size), size, PickOf(build?.Roofs, kind + number) ?? roof, PickOf(build?.Walls, kind + number));
    }

    /// <summary>A temple with columns on a base of steps, or what a culture has instead.</summary>
    /// <param name="roof">In colours of its own where that is not the colour of whoever owns it.</param>
    private void Temple(BuildStyle style, Vector2 at, float size, Color owner, Color? roof = null)
    {
        LandmarkDef? own = style.Build?.Temple;
        if (own is { Top: not null })
        {
            Landmark(own, style, at, 0.57f * size, 0.85f * size, owner);
            return;
        }

        Temple(at, size, own?.Roof is { } above ? new Color(above) : roof ?? owner, own?.Walls is { } walls ? new Color(walls) : Marble);
        if (own?.Roof is not null)
        {
            Flag(at, 0.9f * size, 0.36f * size, owner);
        }
    }

    private void Temple(Vector2 at, float size, Color above, Color stone)
    {
        float length = 0.56f * size;
        float width = 0.4f * size;
        Shadow(at, 0.85f * size);
        Box(at, length * 1.2f, width * 1.24f, 0, 0.07f * size, stone.Darkened(0.12f));
        Box(at, length * 1.1f, width * 1.12f, 0.07f * size, 0.14f * size, stone.Darkened(0.06f));
        Box(at, length * 0.72f, width * 0.66f, 0.14f * size, 0.6f * size, stone.Darkened(0.35f));
        for (int column = 0; column < 4; column++)
        {
            Column(new Vector2(length * 0.92f, width * (-0.9f + (0.6f * column))));
        }

        for (int column = 0; column < 5; column++)
        {
            Column(new Vector2(length * (-0.92f + (0.46f * column)), width * 0.92f));
        }

        float low = 0.62f * size;
        float high = 0.9f * size;
        Box(at, length * 1.06f, width * 1.06f, low - (0.06f * size), low, stone);
        Vector2 nearLeft = View(at + new Vector2(-length * 1.1f, width * 1.12f), low);
        Vector2 nearRight = View(at + new Vector2(length * 1.1f, width * 1.12f), low);
        Vector2 farRight = View(at + new Vector2(length * 1.1f, -width * 1.12f), low);
        Vector2 ridgeLeft = View(at + new Vector2(-length * 1.1f, 0), high);
        Vector2 ridgeRight = View(at + new Vector2(length * 1.1f, 0), high);
        Color roof = Seen(above);
        Color gable = Seen(stone).Darkened(0.18f);
        Outlined(ridgeRight, farRight, nearRight, nearRight);
        brush.Quad(ridgeRight, farRight, nearRight, nearRight, gable, gable);
        Outlined(ridgeLeft, ridgeRight, nearRight, nearLeft);
        brush.Quad(ridgeLeft, ridgeRight, nearRight, nearLeft, roof.Lightened(0.12f), roof.Darkened(0.12f));

        void Column(Vector2 foot) => Hull(stone, 8, Disc(at + foot, 0.045f * size, 0.14f * size, 0.58f * size));
    }

    /// <summary>A dark hole in a heap of rocks.</summary>
    public void Cave(Vector2 at, float size, Color owner)
    {
        Color rock = new("7d766d");
        Shadow(at, 0.65f * size);
        Hull(rock.Darkened(0.12f), 9, Up(at + (new Vector2(-0.28f, -0.1f) * size), 0.14f * size, 0.26f * size), Up(at + (new Vector2(-0.18f, -0.18f) * size), 0.5f * size, 0.14f * size));
        Hull(rock, 10, Up(at + (new Vector2(0.16f, -0.24f) * size), 0.14f * size, 0.27f * size), Up(at + (new Vector2(0.02f, -0.2f) * size), 0.56f * size, 0.16f * size));
        Hull(rock.Lightened(0.05f), 9, Up(at, 0.12f * size, 0.3f * size), Up(at, 0.36f * size, 0.2f * size));
        Hull(Dark, 10, Up(at + (new Vector2(0.24f, 0.24f) * size), 0.06f * size, 0.12f * size), Up(at + (new Vector2(0.22f, 0.22f) * size), 0.2f * size, 0.1f * size));
        Hull(rock.Darkened(0.05f), 7, Up(at + (new Vector2(-0.02f, 0.44f) * size), 0.06f * size, 0.1f * size));
        Hull(rock.Darkened(0.05f), 7, Up(at + (new Vector2(0.46f, 0.02f) * size), 0.06f * size, 0.12f * size));
        Flag(at + (new Vector2(-0.1f, -0.2f) * size), 0.6f * size, 0.36f * size, owner);
    }

    /// <summary>Tents around a fire.</summary>
    public void Camp(Vector2 at, float size, Color owner)
    {
        Shadow(at, 0.65f * size);
        Tent(new Vector2(-0.28f, -0.28f), new Color("a58d66"));
        Tent(new Vector2(0.34f, -0.16f), new Color("8f7a5a"));
        Hull(Bark, 6, Up(at + (new Vector2(0.02f, 0.02f) * size), 0.02f, 0.07f * size), Up(at + (new Vector2(0.12f, 0.12f) * size), 0.02f, 0.05f * size));
        Hull(new Color("ff9a2e"), 7, Up(at + (new Vector2(0.07f, 0.07f) * size), 0.06f * size, 0.06f * size), Up(at + (new Vector2(0.07f, 0.07f) * size), 0.24f * size, 0.01f));
        Tent(new Vector2(-0.16f, 0.36f), new Color("b39a70"));
        Flag(at + (new Vector2(0.02f, -0.3f) * size), 0, 0.72f * size, owner);

        void Tent(Vector2 where, Color cloth)
        {
            Vector2 foot = at + (where * size);
            Hull(cloth, 9, Cone(foot, 0.23f * size, 0, 0.42f * size));
            Hull(Dark, 5, Up(foot + (new Vector2(0.13f, 0.13f) * size), 0.03f * size, 0.035f * size), Up(foot + (new Vector2(0.07f, 0.07f) * size), 0.19f * size, 0.01f));
        }
    }

    /// <summary>A grave under a mound, with a door of stone.</summary>
    public void Mound(Vector2 at, float size, Color owner)
    {
        Shadow(at, 0.7f * size);
        Hill(at, 1.5f * size, new Color("6d7a4a"));
        Vector2 door = at + (new Vector2(0.3f, 0.3f) * size);
        Box(door + (new Vector2(-0.13f, 0.13f) * size), 0.05f * size, 0.05f * size, 0, 0.28f * size, Stone);
        Hull(Dark, 8, Up(door + (new Vector2(-0.04f, -0.04f) * size), 0.08f * size, 0.09f * size), Up(door + (new Vector2(-0.04f, -0.04f) * size), 0.18f * size, 0.08f * size));
        Box(door + (new Vector2(0.13f, -0.13f) * size), 0.05f * size, 0.05f * size, 0, 0.28f * size, Stone);
        Hull(Stone.Lightened(0.05f), 8, Up(door + (new Vector2(-0.18f, 0.18f) * size), 0.32f * size, 0.05f * size), Up(door + (new Vector2(0.18f, -0.18f) * size), 0.32f * size, 0.05f * size));
        Flag(at, 0.3f * size, 0.4f * size, owner);
    }

    /// <summary>A palisade with a wooden tower.</summary>
    public void Fort(Vector2 at, float size, Color owner)
    {
        float half = 0.48f * size;
        Shadow(at, 0.75f * size);
        Fence(new Vector2(-half, -half), new Vector2(half, -half));
        Fence(new Vector2(-half, -half), new Vector2(-half, half));
        House(at + (new Vector2(-0.12f, -0.1f) * size), size, new Color("5b4a35"), new Color("7a6040"));
        Box(at + (new Vector2(0.26f, 0.2f) * size), 0.1f * size, 0.1f * size, 0, 0.62f * size, new Color("7a6040"));
        Box(at + (new Vector2(0.26f, 0.2f) * size), 0.14f * size, 0.14f * size, 0.62f * size, 0.74f * size, new Color("6a5236"));
        Flag(at + (new Vector2(0.26f, 0.2f) * size), 0.74f * size, 0.36f * size, owner);
        Fence(new Vector2(half, -half), new Vector2(half, half));
        Fence(new Vector2(-half, half), new Vector2(half, half));

        void Fence(Vector2 from, Vector2 to)
        {
            for (int pole = 0; pole <= 7; pole++)
            {
                Vector2 foot = at + from.Lerp(to, pole / 7f);
                Hull(Bark.Lightened(0.15f), 6, Up(foot, 0, 0.045f * size), Up(foot, 0.24f * size, 0.045f * size), Up(foot, 0.33f * size, 0.005f));
            }
        }
    }

    private static float SizeOf(PlaceShape shape) => shape switch
    {
        PlaceShape.Castle => 1.15f,
        PlaceShape.Town => 0.95f,
        PlaceShape.Temple => 0.9f,
        _ => 0.85f,
    };

    private static Vector2 View(Vector2 at, float high) => Ground.ToView(at.X, at.Y, high);

    private static Ball Up(Vector2 at, float high, float radius) => new(new Vector3(at.X, at.Y, high), radius);

    private Color Seen(Color color) => Land.Dim(color, Fog, Haze);

    /// <summary>The light comes from the upper left, so the shadow falls to the lower right.</summary>
    private void Shadow(Vector2 at, float radius) => brush.Disc(at + (new Vector2(0.3f, 0.06f) * radius), radius * 1.08f, new Color(0, 0, 0, 0.36f), new Color(0, 0, 0, 0), corners: 12);

    private void Hull(Color color, int corners, params ReadOnlySpan<Ball> balls)
    {
        brush.Hull(balls, Seen(Line), Outline, corners, isFlat: true);
        brush.Hull(balls, Seen(color), 0, corners);
    }

    /// <summary>Four corners of a dark shape a little larger than what will cover it.</summary>
    private void Outlined(Vector2 first, Vector2 second, Vector2 third, Vector2 fourth)
    {
        Vector2 middle = (first + second + third + fourth) / 4;
        Color line = Seen(Line);
        brush.Quad(Wider(first), Wider(second), Wider(third), Wider(fourth), line, line);

        Vector2 Wider(Vector2 corner) => corner + ((corner - middle).Normalized() * Outline * 1.4f);
    }

    /// <summary>A box along the axes of the ground. Its top and the two sides that look at us can be seen.</summary>
    private void Box(Vector2 at, float halfX, float halfY, float low, float high, Color color)
    {
        Vector2 back = at + new Vector2(-halfX, -halfY);
        Vector2 right = at + new Vector2(halfX, -halfY);
        Vector2 front = at + new Vector2(halfX, halfY);
        Vector2 left = at + new Vector2(-halfX, halfY);
        color = Seen(color);
        Color line = Seen(Line);
        Color dark = color.Darkened(0.3f);
        Color light = color.Lightened(0.14f);

        // The outline is the same box, a little larger.
        Vector2 out1 = new(Outline, Outline / 2);
        brush.Quad(View(back, high) - new Vector2(0, Outline), View(right, high) + new Vector2(Outline, -Outline / 2), View(right, low) + out1, View(front, low) + new Vector2(0, Outline), line, line);
        brush.Quad(View(back, high) - new Vector2(0, Outline), View(left, high) - out1, View(left, low) + new Vector2(-Outline, Outline / 2), View(front, low) + new Vector2(0, Outline), line, line);
        brush.Quad(View(left, high), View(front, high), View(front, low), View(left, low), color, color.Darkened(0.12f));
        brush.Quad(View(front, high), View(right, high), View(right, low), View(front, low), dark, dark.Darkened(0.12f));
        brush.Quad(View(back, high), View(right, high), View(front, high), View(left, high), light, light);
    }

    private static Ball[] Disc(Vector2 at, float radius, float low, float high)
    {
        Ball[] balls = new Ball[20];
        for (int side = 0; side < 10; side++)
        {
            Vector2 edge = at + (Vector2.FromAngle(side * Mathf.Tau / 10) * radius);
            balls[side] = Up(edge, low, 0);
            balls[side + 10] = Up(edge, high, 0);
        }

        return balls;
    }

    private static Ball[] Cone(Vector2 at, float radius, float low, float high)
    {
        Ball[] balls = new Ball[11];
        for (int side = 0; side < 10; side++)
        {
            balls[side] = Up(at + (Vector2.FromAngle(side * Mathf.Tau / 10) * radius), low, 0);
        }

        balls[10] = Up(at, high, 0);
        return balls;
    }
}
