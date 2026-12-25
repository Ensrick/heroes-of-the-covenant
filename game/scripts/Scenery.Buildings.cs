using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>What stands in the districts of a town, seen from close by.</summary>
internal sealed partial class Scenery
{
    private static readonly Color Brick = new("8c4a36");
    private static readonly Color Timber = new("7a5a3a");
    private static readonly Color Sand = new("b7a071");
    private static readonly Color Gold = new("d8ab3c");
    private static readonly Color Magic = new("7f78d8");
    private static readonly Color Straw = new("cda95a");
    private static readonly Color Ember = new("ff9a2e");

    /// <param name="tier">See <see cref="BuildingDef.Tier"/>. The higher it is, the larger the building.</param>
    /// <param name="use">See <see cref="GameContent.UseOf"/>.</param>
    /// <param name="extends">Whether it extends another building, or looks like it.</param>
    /// <param name="owner">Colour of whoever owns it.</param>
    public void Building(DistrictShape shape, Vector2 at, float size, int tier, BuildingUse use, bool extends, Color owner)
    {
        size *= 0.88f + (0.08f * tier);
        switch (shape)
        {
            case DistrictShape.Barracks:
                Barracks(at, size, use, extends, owner);
                break;
            case DistrictShape.Range:
                Range(at, size, tier, use, extends, owner);
                break;
            case DistrictShape.Tower:
                Magery(at, size, tier, use, extends);
                break;
            case DistrictShape.Vault:
                Vault(at, size, tier);
                break;
            case DistrictShape.Brewery:
                Shadow(at, 0.62f * size);
                Chimney(at + (new Vector2(-0.14f, -0.12f) * size), 0.86f * size, size, isSmoking: true);
                Workplace(at, 1.5f * size, Thatch);
                Barrel(at + (new Vector2(-0.38f, 0.42f) * size), size);
                Barrel(at + (new Vector2(0.1f, 0.46f) * size), size);
                Barrel(at + (new Vector2(0.3f, 0.5f) * size), size);
                break;
            case DistrictShape.Smithy:
                Shadow(at, 0.62f * size);
                Chimney(at + (new Vector2(-0.2f, -0.2f) * size), 0.85f * size, 1.4f * size, isSmoking: true);
                Workplace(at, 1.5f * size, Slate, Stone);
                Glow(at + (new Vector2(0.2f, 0.36f) * size), 0.13f * size);
                Box(at + (new Vector2(0.42f, 0.42f) * size), 0.05f * size, 0.09f * size, 0, 0.1f * size, new Color("4b4f57"));
                break;
            case DistrictShape.Temple:
                Temple(Houses, at, 0.74f * size, owner, tier % 2 == 0 ? owner : Slate);
                break;
            case DistrictShape.Guardhouse:
                Guardhouse(at, size, owner);
                break;
            case DistrictShape.Market:
                Market(at, size, tier, owner);
                break;
            default:
                Shadow(at, 0.6f * size);
                Workplace(at, 1.4f * size, tier % 2 == 0 ? Thatch : Brick);
                break;
        }
    }

    /// <summary>Four pegs where something can be built, and a rope around them where that is possible right now.</summary>
    public void Stakes(Vector2 at, float size, bool hasRope)
    {
        float half = 0.42f * size;
        float high = hasRope ? 0.2f * size : 0.08f * size;
        Vector2[] corners = [new(-half, -half), new(half, -half), new(half, half), new(-half, half)];
        Color line = new("ffe9a8");
        for (int side = 0; side < 4 && hasRope; side++)
        {
            // It hangs a little between them.
            Vector2 from = View(at + corners[side], 0.8f * high);
            Vector2 to = View(at + corners[(side + 1) % 4], 0.8f * high);
            Vector2 middle = ((from + to) / 2) + new Vector2(0, 3);
            Vector2 thick = new(0, 2);
            brush.Quad(from, middle, middle + thick, from + thick, line, line);
            brush.Quad(middle, to, to + thick, middle + thick, line, line);
        }

        foreach (Vector2 corner in corners)
        {
            Hull(Bark.Lightened(0.25f), 5, Up(at + corner, 0, 0.025f * size), Up(at + corner, high, 0.02f * size));
        }
    }

    /// <summary>The seat of whoever rules a capital: a great tower between four small ones, on a base of steps.</summary>
    /// <param name="own">What a culture says about its colours, or null.</param>
    private void Keep(LandmarkDef? own, Vector2 at, float size, Color owner)
    {
        Color wall = own?.Walls is { } walls ? new Color(walls) : Stone.Lightened(0.1f);
        Shadow(at, 0.95f * size);
        Box(at, 0.62f * size, 0.62f * size, 0, 0.05f * size, Stone.Darkened(0.12f));
        Corner(-1, -1);
        Box(at, 0.44f * size, 0.44f * size, 0.05f * size, 0.62f * size, wall);
        Teeth(at, 0.44f * size, 0.62f * size, size, wall);
        Corner(1, -1);
        Corner(-1, 1);
        Tower(at, 0.27f * size, 1.12f * size, wall, own?.Roof is { } roof ? new Color(roof) : owner);
        Flag(at, 1.8f * size, 0.3f * size, owner);

        // The door looks down to the left, and a banner hangs on the other side.
        Vector2 door = at + new Vector2(0, 0.44f * size);
        Color black = Seen(Dark);
        brush.Quad(
            View(door + new Vector2(-0.1f * size, 0), 0.34f * size), View(door + new Vector2(0.1f * size, 0), 0.34f * size), View(door + new Vector2(0.1f * size, 0), 0.05f * size),
            View(door + new Vector2(-0.1f * size, 0), 0.05f * size), black, black);
        Vector2 banner = at + new Vector2(0.44f * size, 0);
        brush.Quad(
            View(banner + new Vector2(0, 0.1f * size), 0.54f * size), View(banner + new Vector2(0, -0.1f * size), 0.54f * size), View(banner + new Vector2(0, -0.1f * size), 0.2f * size),
            View(banner + new Vector2(0, 0.1f * size), 0.2f * size), Seen(owner), Seen(owner).Darkened(0.25f));
        Corner(1, 1);

        void Corner(float x, float y) => Tower(at + (new Vector2(x, y) * 0.47f * size), 0.15f * size, 0.8f * size, wall, null);
    }

    /// <summary>Water for everybody, under a small roof.</summary>
    public void Well(Vector2 at, float size)
    {
        Shadow(at, 0.32f * size);
        Hull(Stone, 14, Disc(at, 0.2f * size, 0, 0.16f * size));
        Hull(new Color("35506b"), 14, Disc(at, 0.15f * size, 0.15f * size, 0.17f * size));
        Vector2 aside = new(0.19f * size, 0);
        Hull(Bark, 5, Up(at - aside, 0.1f * size, 0.025f * size), Up(at - aside, 0.5f * size, 0.025f * size));
        Hull(Bark, 5, Up(at + aside, 0.1f * size, 0.025f * size), Up(at + aside, 0.5f * size, 0.025f * size));
        Hull(Thatch, 10, Up(at - aside, 0.5f * size, 0.09f * size), Up(at + aside, 0.5f * size, 0.09f * size), Up(at, 0.68f * size, 0.02f * size));
    }

    /// <summary>What defends the top of a square wall.</summary>
    private void Teeth(Vector2 at, float half, float high, float size, Color wall)
    {
        for (int tooth = 0; tooth < 25; tooth++)
        {
            (int x, int y) = ((tooth % 5) - 2, (tooth / 5) - 2);
            if (Math.Max(Math.Abs(x), Math.Abs(y)) == 2)
            {
                Box(at + (new Vector2(x, y) * half * 0.46f), 0.045f * size, 0.045f * size, high, high + (0.1f * size), wall);
            }
        }
    }

    /// <summary>A long hall for soldiers, a barn for their horses, or a yard where they practise.</summary>
    private void Barracks(Vector2 at, float size, BuildingUse use, bool extends, Color owner)
    {
        switch (use)
        {
            default:
                Shadow(at, 0.7f * size);
                Workplace(at, 1.75f * size, Brick, Stone);
                Rack(at + (new Vector2(0.12f, 0.52f) * size), size);
                Flag(at + (new Vector2(0.52f, 0.1f) * size), 0, 0.95f * size, owner);
                break;
            case BuildingUse.Horses:
                Shadow(at, 0.66f * size);
                Workplace(at + (new Vector2(-0.08f, -0.12f) * size), 1.6f * size, Thatch, Timber);
                Fence(at + (new Vector2(-0.45f, 0.5f) * size), at + (new Vector2(0.5f, 0.5f) * size), size);
                Fence(at + (new Vector2(0.5f, 0.5f) * size), at + (new Vector2(0.5f, -0.1f) * size), size);
                break;
            case BuildingUse.Practice:
                Yard(at, size);
                if (extends)
                {
                    Flag(at + (new Vector2(-0.42f, -0.42f) * size), 0, 0.95f * size, owner);
                }

                Dummy(at + (new Vector2(-0.22f, -0.2f) * size), size);
                Dummy(at + (new Vector2(0.26f, -0.12f) * size), size);
                Dummy(at + (new Vector2(-0.05f, 0.3f) * size), size);
                break;
        }
    }

    /// <summary>A lodge in the woods beside a target, or a yard full of them.</summary>
    private void Range(Vector2 at, float size, int tier, BuildingUse use, bool extends, Color owner)
    {
        if (use != BuildingUse.Practice)
        {
            Shadow(at, 0.62f * size);
            Tree(at + (new Vector2(-0.42f, -0.36f) * size), 0.95f * size, new Color("3e6b3a"), 1);
            Workplace(at, 1.45f * size, tier % 2 == 0 ? Thatch : new Color("5c6b3c"), Timber);
            Target(at + (new Vector2(0.44f, 0.4f) * size), size);
            return;
        }

        Yard(at, size);
        Target(at + (new Vector2(-0.3f, -0.26f) * size), size);
        Target(at + (new Vector2(0.02f, -0.34f) * size), size);
        Target(at + (new Vector2(0.34f, -0.4f) * size), size);
        if (extends)
        {
            Flag(at + (new Vector2(-0.42f, 0.1f) * size), 0, 0.9f * size, owner);
        }
    }

    /// <summary>A tower, a library under a dome, or a circle of stones.</summary>
    private void Magery(Vector2 at, float size, int tier, BuildingUse use, bool extends)
    {
        Shadow(at, 0.5f * size);
        if (!extends)
        {
            Hull(Stone.Darkened(0.1f), 14, Disc(at, 0.3f * size, 0, 0.08f * size));
            Tower(at, 0.21f * size, 1.15f * size, new Color("b9b2c4"), new Color("4d4a8f"));
            Glow(at + (new Vector2(0.15f, 0.15f) * size), 0.05f * size, 0.8f * size, Magic.Lightened(0.4f));
        }
        else if (use == BuildingUse.Spells)
        {
            Hull(Marble.Darkened(0.12f), 16, Disc(at, 0.44f * size, 0, 0.08f * size));
            Hull(Marble, 16, Disc(at, 0.36f * size, 0.08f * size, 0.42f * size));
            Hull(new Color("5a6fa0"), 16, Up(at, 0.44f * size, 0.33f * size));
            Hull(Gold, 8, Up(at, 0.78f * size, 0.04f * size));
        }
        else
        {
            Hull(Stone.Darkened(0.2f), 18, Disc(at, 0.46f * size, 0, 0.04f * size));
            brush.Disc(at + new Vector2(-0.04f * size, -0.04f * size), 0.32f * size, new Color(Magic, 0.9f), new Color(Magic, 0.15f), corners: 16);
            int stones = 4 + tier;
            foreach (Vector2 way in Enumerable.Range(0, stones).Select(stone => Vector2.FromAngle((stone + 0.5f) * Mathf.Tau / stones)).OrderBy(way => way.X + way.Y))
            {
                Hull(Stone, 6, Up(at + (way * 0.4f * size), 0.04f, 0.055f * size), Up(at + (way * 0.4f * size), 0.4f * size, 0.035f * size));
            }
        }
    }

    /// <summary>A strong house of stone with gold on its roof.</summary>
    private void Vault(Vector2 at, float size, int tier)
    {
        Shadow(at, 0.62f * size);
        Box(at, 0.5f * size, 0.4f * size, 0, 0.07f * size, Stone.Darkened(0.1f));
        Box(at, 0.42f * size, 0.32f * size, 0.07f * size, 0.42f * size, Stone.Lightened(0.12f));
        Box(at, 0.46f * size, 0.36f * size, 0.42f * size, 0.48f * size, Stone.Lightened(0.25f));
        Vector2 door = at + (new Vector2(0, 0.33f) * size);
        Color black = Seen(Dark);
        brush.Quad(
            View(door + new Vector2(-0.07f * size, 0), 0.28f * size), View(door + new Vector2(0.07f * size, 0), 0.28f * size), View(door + new Vector2(0.07f * size, 0), 0.07f * size),
            View(door + new Vector2(-0.07f * size, 0), 0.07f * size), black, black);
        Hull(Gold, 14, Up(at, 0.48f * size, (0.17f + (0.02f * tier)) * size));
        Hull(Gold.Lightened(0.2f), 6, Up(at, (0.7f + (0.02f * tier)) * size, 0.03f * size));
        foreach (Vector2 heap in (Vector2[])[new(0.52f, 0.2f), new(0.5f, 0.42f)])
        {
            Hull(Gold, 8, Up(at + (heap * size), 0.03f * size, 0.06f * size));
        }
    }

    /// <summary>A square tower with battlements.</summary>
    private void Guardhouse(Vector2 at, float size, Color owner)
    {
        Shadow(at, 0.5f * size);
        float half = 0.27f * size;
        float high = 0.72f * size;
        Box(at, half, half, 0, high, Stone);
        Box(at, half * 1.14f, half * 1.14f, high, high + (0.09f * size), Stone.Lightened(0.06f));
        for (int tooth = 0; tooth < 9; tooth++)
        {
            Vector2 place = new((tooth % 3) - 1, (tooth / 3) - 1);
            if (place != Vector2.Zero)
            {
                Box(at + (place * half * 0.98f), 0.05f * size, 0.05f * size, high + (0.09f * size), high + (0.2f * size), Stone.Lightened(0.06f));
            }

            if (tooth == 4)
            {
                Flag(at, high + (0.09f * size), 0.5f * size, owner);
            }
        }

        Vector2 door = at + new Vector2(0, half);
        Color black = Seen(Dark);
        brush.Quad(
            View(door + new Vector2(-0.07f * size, 0), 0.24f * size), View(door + new Vector2(0.07f * size, 0), 0.24f * size), View(door + new Vector2(0.07f * size, 0), 0),
            View(door + new Vector2(-0.07f * size, 0), 0), black, black);
    }

    /// <summary>Stalls under awnings, a house with an oven, or a granary that stands on stones to keep the mice out.</summary>
    private void Market(Vector2 at, float size, int tier, Color owner)
    {
        if (tier < 2)
        {
            Yard(at, size);
            Stall(at + (new Vector2(-0.24f, -0.2f) * size), size, owner);
            Stall(at + (new Vector2(0.3f, -0.12f) * size), size, new Color("e9e2cf"));
            Stall(at + (new Vector2(-0.02f, 0.3f) * size), size, new Color("b5382c"));
            return;
        }

        Shadow(at, 0.62f * size);
        if (tier < 4)
        {
            Chimney(at + (new Vector2(-0.16f, -0.16f) * size), 0.86f * size, 1.2f * size, isSmoking: true);
            Workplace(at, 1.5f * size, Brick, Sand);
            Glow(at + (new Vector2(0.2f, 0.36f) * size), 0.08f * size);
        }
        else
        {
            foreach (Vector2 foot in (Vector2[])[new(-0.3f, -0.26f), new(0.3f, -0.26f), new(-0.3f, 0.26f), new(0.3f, 0.26f)])
            {
                Box(at + (foot * size), 0.06f * size, 0.06f * size, 0, 0.12f * size, Stone);
            }

            Box(at, 0.4f * size, 0.34f * size, 0.12f * size, 0.5f * size, Timber.Lightened(0.12f));
            Hull(Straw, 12, [.. Disc(at, 0.62f * size, 0.48f * size, 0.5f * size), Up(at, 0.94f * size, 0.03f * size)]);
        }

        foreach (Vector2 sack in (Vector2[])[new(-0.36f, 0.46f), new(-0.2f, 0.5f), new(0.44f, 0.42f)])
        {
            Hull(Straw.Lightened(0.15f), 8, Up(at + (sack * size), 0.05f * size, 0.07f * size), Up(at + (sack * size), 0.15f * size, 0.045f * size));
        }
    }

    /// <summary>A table with goods on it, under a cloth on four poles.</summary>
    private void Stall(Vector2 at, float size, Color cloth)
    {
        (float half, float high) = (0.16f * size, 0.36f * size);
        Pole(new Vector2(-1, -1));
        Pole(new Vector2(1, -1));
        Pole(new Vector2(-1, 1));
        Box(at, half * 0.9f, half * 0.6f, 0.1f * size, 0.15f * size, Timber);
        Hull(new Color("c0502e"), 7, Up(at + (new Vector2(-0.07f, 0.02f) * size), 0.18f * size, 0.035f * size));
        Hull(new Color("d9b04c"), 7, Up(at + (new Vector2(0.06f, 0.02f) * size), 0.18f * size, 0.035f * size));
        Pole(new Vector2(1, 1));
        Box(at, half * 1.15f, half * 1.15f, high, high + (0.04f * size), cloth);

        void Pole(Vector2 corner) => Hull(Timber, 5, Up(at + (corner * half), 0, 0.016f * size), Up(at + (corner * half), high, 0.016f * size));
    }

    private void Yard(Vector2 at, float size)
    {
        brush.Disc(at, 0.55f * size, Seen(Sand), Seen(Sand.Darkened(0.12f)), corners: 18);
    }

    /// <summary>A post with straw around it, to strike at.</summary>
    private void Dummy(Vector2 at, float size)
    {
        Hull(Bark, 6, Up(at, 0, 0.025f * size), Up(at, 0.36f * size, 0.025f * size));
        Hull(Bark, 6, Up(at + (new Vector2(-0.12f, 0.12f) * size), 0.27f * size, 0.02f * size), Up(at + (new Vector2(0.12f, -0.12f) * size), 0.27f * size, 0.02f * size));
        Hull(Straw, 9, Up(at, 0.2f * size, 0.065f * size), Up(at, 0.3f * size, 0.06f * size));
        Hull(Straw.Darkened(0.1f), 8, Up(at, 0.42f * size, 0.05f * size));
    }

    /// <summary>A round target on legs. It looks down to the left.</summary>
    private void Target(Vector2 at, float size)
    {
        Hull(Bark, 5, Up(at + (new Vector2(-0.09f, -0.02f) * size), 0, 0.02f * size), Up(at, 0.3f * size, 0.02f * size));
        Hull(Bark, 5, Up(at + (new Vector2(0.09f, -0.02f) * size), 0, 0.02f * size), Up(at, 0.3f * size, 0.02f * size));
        Span<Ball> edge = stackalloc Ball[12];
        foreach ((float radius, Color color, float nearer) in ((float, Color, float)[])[(0.14f, Straw, 0), (0.095f, new Color("e9e2cf"), 0.012f), (0.045f, new Color("b5382c"), 0.024f)])
        {
            for (int side = 0; side < edge.Length; side++)
            {
                Vector2 way = Vector2.FromAngle(side * Mathf.Tau / edge.Length) * radius * size;
                edge[side] = Up(at + new Vector2(way.X, nearer), (0.24f * size) + way.Y, 0);
            }

            Hull(color, 12, edge);
        }
    }

    /// <summary>Spears that lean against a rail.</summary>
    private void Rack(Vector2 at, float size)
    {
        Hull(Bark, 5, Up(at + (new Vector2(-0.16f, 0) * size), 0.2f * size, 0.018f * size), Up(at + (new Vector2(0.2f, 0) * size), 0.2f * size, 0.018f * size));
        for (int spear = 0; spear < 4; spear++)
        {
            Vector2 foot = at + (new Vector2(-0.12f + (0.09f * spear), 0.04f) * size);
            Hull(Timber, 5, Up(foot, 0, 0.012f * size), Up(foot + (new Vector2(0, -0.08f) * size), 0.4f * size, 0.012f * size));
            Hull(new Color("c4cad2"), 5, Up(foot + (new Vector2(0, -0.08f) * size), 0.4f * size, 0.02f * size), Up(foot + (new Vector2(0, -0.09f) * size), 0.48f * size, 0.002f));
        }
    }

    public void Fence(Vector2 from, Vector2 to, float size)
    {
        const int Posts = 5;
        foreach (float high in (float[])[0.09f, 0.17f])
        {
            Vector2 first = View(from, high * size);
            Vector2 last = View(to, high * size);
            Color rail = Seen(Timber);
            brush.Quad(first, last, last + new Vector2(0, 2.4f), first + new Vector2(0, 2.4f), rail, rail.Darkened(0.3f));
        }

        for (int post = 0; post <= Posts; post++)
        {
            Vector2 foot = from.Lerp(to, post / (float)Posts);
            Hull(Timber, 5, Up(foot, 0, 0.022f * size), Up(foot, 0.21f * size, 0.02f * size));
        }
    }

    private void Barrel(Vector2 at, float size)
    {
        Hull(Timber.Lightened(0.08f), 10, Up(at, 0.06f * size, 0.065f * size), Up(at, 0.15f * size, 0.085f * size), Up(at, 0.24f * size, 0.065f * size));
        Hull(Timber.Darkened(0.3f), 9, Disc(at, 0.055f * size, 0.285f * size, 0.29f * size));
    }

    private void Chimney(Vector2 at, float high, float size, bool isSmoking)
    {
        Box(at, 0.06f * size, 0.06f * size, 0, high, Brick.Darkened(0.1f));
        if (!isSmoking)
        {
            return;
        }

        for (int puff = 0; puff < 4; puff++)
        {
            Ball cloud = Up(at + (new Vector2(0.05f, -0.05f) * puff * size), high + ((0.1f + (0.13f * puff)) * size), (0.05f + (0.025f * puff)) * size);
            brush.Hull([cloud], new Color(Seen(new Color("d8d6d2")), 0.5f - (0.1f * puff)), 0, 10, isFlat: true);
        }
    }

    /// <summary>Light that comes out of an opening.</summary>
    private void Glow(Vector2 at, float radius, float high = 0.1f, Color? color = null)
    {
        Color light = color ?? Ember;
        brush.Hull([Up(at, high, radius)], new Color(light, 0.35f), 0, 10, isFlat: true);
        brush.Hull([Up(at, high, radius * 0.6f)], light, 0, 10, isFlat: true);
    }
}
