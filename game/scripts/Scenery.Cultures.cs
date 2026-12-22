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

    /// <summary>A house of this people.</summary>
    /// <param name="kind">Any number. It decides what this one looks like.</param>
    public void Home(HouseShape shape, Vector2 at, float size, int kind)
    {
        switch (shape)
        {
            case HouseShape.Longhouse:
                LongHouse(at, size, kind % 3 == 1 ? Shingle : kind % 3 == 2 ? Turf.Darkened(0.12f) : Turf);
                break;
            case HouseShape.Roundhouse:
                RoundHouse(at, size, kind % 3 == 1 ? Thatch.Darkened(0.14f) : kind % 3 == 2 ? new Color("b08d52") : Thatch);
                break;
            default:
                House(at, size, kind % 3 == 0 ? Thatch : kind % 3 == 1 ? Brick : Slate);
                break;
        }
    }

    /// <summary>Low walls of dark wood under a long roof of turf or shingles. The boards of its gables cross above the ridge.</summary>
    private void LongHouse(Vector2 at, float size, Color roof)
    {
        Vector2 half = new Vector2(0.36f, 0.17f) * size;
        const float Rise = 0.28f;
        float high = 0.13f * size;
        Gabled(at, half, high, Rise * size, 0.11f * size, roof, Tarred);
        Color board = Seen(Tarred.Lightened(0.25f));
        for (int end = -1; end <= 1; end += 2)
        {
            Vector2 ridge = at + new Vector2(end * half.X * 1.1f, 0);
            float top = high + (Rise * size);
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
    private void RoundHouse(Vector2 at, float size, Color roof)
    {
        Hull(Daub, 12, Disc(at, 0.21f * size, 0, 0.17f * size));
        Vector2 door = at + new Vector2(0.02f * size, 0.21f * size);
        Color black = Seen(Dark);
        Vector2 wide = new(0.05f * size, 0);
        brush.Quad(View(door - wide, 0.14f * size), View(door + wide, 0.14f * size), View(door + wide, 0), View(door - wide, 0), black, black);
        Hull(roof, 14, Cone(at, 0.29f * size, 0.15f * size, 0.5f * size));
        Hull(roof.Darkened(0.25f), 8, Up(at, 0.47f * size, 0.022f * size), Up(at, 0.53f * size, 0.012f * size));
    }

    /// <summary>A few houses around a tall stone.</summary>
    private void OtherVillage(HouseShape houses, Vector2 at, float size, Color owner, int kind)
    {
        Shadow(at, 0.7f * size);
        bool isLong = houses == HouseShape.Longhouse;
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

            Home(houses, at + (homes[home].Spot * size), size * homes[home].Size, kind + home);
        }
    }

    private void StandingStone(Vector2 at, float size) =>
        Hull(Stone.Darkened(0.05f), 8, Up(at, 0.02f * size, 0.06f * size), Up(at, 0.24f * size, 0.04f * size));

    /// <summary>Long houses behind a wall of stakes. The largest of them is the hall of a capital.</summary>
    private void TownOfLongHouses(Vector2 at, float size, Color owner, bool isCapital)
    {
        float half = 0.62f * size;
        Shadow(at, 0.95f * size);
        Stakes(-half, -half, half, -half);
        Stakes(-half, -half, -half, half);
        WatchTower(-half, -half, isCapital ? Shingle : owner);
        Home(HouseShape.Longhouse, at + (new Vector2(-0.06f, -0.4f) * size), 0.78f * size, 0);
        if (isCapital)
        {
            Hull(Turf.Darkened(0.15f), 16, Disc(at + (new Vector2(0, 0.01f) * size), 0.34f * size, 0, 0.05f * size));
            LongHouse(at + (new Vector2(0, -0.02f) * size), 1.15f * size, new Color("b8893c"));
            Flag(at + (new Vector2(0.02f, -0.02f) * size), 0.5f * size, 0.5f * size, owner);
        }
        else
        {
            Home(HouseShape.Longhouse, at + (new Vector2(0.14f, -0.03f) * size), 0.8f * size, 1);
        }

        WatchTower(half, -half, owner);
        WatchTower(-half, half, owner);
        Home(HouseShape.Longhouse, at + (new Vector2(-0.08f, 0.36f) * size), 0.78f * size, isCapital ? 1 : 2);
        Stakes(half, -half, half, half);
        Stakes(-half, half, -0.09f * size, half);
        Stakes(0.09f * size, half, half, half);
        WatchTower(half, half, isCapital ? owner : Shingle);
        if (!isCapital)
        {
            Flag(at + new Vector2(half, half), 0.55f * size, 0.36f * size, owner);
        }

        void Stakes(float fromX, float fromY, float toX, float toY)
        {
            Vector2 from = at + new Vector2(fromX, fromY);
            Vector2 way = at + new Vector2(toX, toY) - from;
            int stakes = Mathf.CeilToInt(way.Length() / (0.085f * size));
            Color wood = Seen(Bark.Lightened(0.12f));
            Color line = Seen(Line);
            Vector2 foot = View(from, 0);
            Vector2 step = (View(from + way, 0) - foot) / stakes;
            Vector2 up = View(Vector2.Zero, 0.25f * size);
            Vector2 tip = View(Vector2.Zero, 0.32f * size) + (step / 2);
            Vector2 edge = new(0, Outline);
            brush.Quad(foot + up - edge, foot + (step * stakes) + up - edge, foot + (step * stakes) + edge, foot + edge, line, line);
            for (int stake = 0; stake < stakes; stake++)
            {
                Vector2 left = foot + (step * stake);
                Vector2 right = left + step;
                Color color = stake % 2 == 0 ? wood : wood.Darkened(0.14f);
                brush.Quad(left + up - (edge / 2), left + tip - edge, right + up - (edge / 2), right + up, line, line);
                brush.Quad(left + up, left + tip, right + up, right + up, color, color);
                brush.Quad(left + up, right + up, right, left, color, color.Darkened(0.2f));
            }
        }

        void WatchTower(float x, float y, Color roof)
        {
            Vector2 foot = at + new Vector2(x, y);
            (float wide, float high) = (0.095f * size, 0.4f * size);
            Box(foot, wide, wide, 0, high, Tarred.Lightened(0.1f));
            wide *= 1.35f;
            (Vector2 left, Vector2 front, Vector2 right) = (View(foot + new Vector2(-wide, wide), high), View(foot + new Vector2(wide, wide), high), View(foot + new Vector2(wide, -wide), high));
            Vector2 top = View(foot, high + (0.22f * size));
            Color seen = Seen(roof);
            Outlined(top, right, front, left);
            brush.Quad(top, top, front, left, seen.Lightened(0.08f), seen.Darkened(0.08f));
            brush.Quad(top, top, right, front, seen.Darkened(0.22f), seen.Darkened(0.32f));
        }
    }

    /// <summary>Round houses behind a round wall of rubble. A capital has a tower that grows narrower toward its top.</summary>
    private void TownOfRoundHouses(Vector2 at, float size, Color owner, bool isCapital)
    {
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
                Hull(Rubble.Lightened(0.1f), 16, [.. Disc(middle, 0.21f * size, 0, 0), .. Disc(middle, 0.135f * size, 0.8f * size, 0.82f * size)]);
                Hull(Dark, 12, Disc(middle, 0.1f * size, 0.82f * size, 0.825f * size));
                Flag(middle, 0.82f * size, 0.42f * size, owner);
            }

            Home(HouseShape.Roundhouse, at + (homes[home] * size), (isCapital ? 0.72f : 0.8f) * size, home);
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
        Tower(at + new Vector2(-0.15f * size, 0.67f * size), 0.075f * size, 0.27f * size, Rubble, owner);
        Tower(at + new Vector2(0.15f * size, 0.67f * size), 0.075f * size, 0.27f * size, Rubble, owner);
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

            float face = isBehind ? inside : radius;
            float light = Mathf.InverseLerp(-2, 2, isBehind ? middle.X - middle.Y : middle.Y - middle.X);
            Color wall = Seen(part % 2 == 0 ? Rubble : Rubble.Darkened(0.07f)).Darkened(0.3f * (1 - light));
            Outlined(View(at + (from * face), high), View(at + (to * face), high), View(at + (to * face), 0), View(at + (from * face), 0));
            Outlined(View(at + (from * radius), high), View(at + (to * radius), high), View(at + (to * inside), high), View(at + (from * inside), high));
            brush.Quad(View(at + (from * face), high), View(at + (to * face), high), View(at + (to * face), 0), View(at + (from * face), 0), wall, wall.Darkened(0.14f));
            Color top = Seen(Rubble).Lightened(0.16f);
            brush.Quad(View(at + (from * radius), high), View(at + (to * radius), high), View(at + (to * inside), high), View(at + (from * inside), high), top, top);
        }
    }
}
