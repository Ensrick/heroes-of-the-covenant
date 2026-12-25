using Godot;

namespace Covenant.Game;

/// <summary>What stands in rows behind the far edge of a battlefield, as large as the people who fight in front of it.</summary>
internal sealed partial class Scenery
{
    /// <summary>A round bush.</summary>
    /// <param name="kind">Any number. It decides what this one looks like.</param>
    public void Bush(Vector2 at, float size, Color leaves, int kind)
    {
        Shadow(at, 0.5f * size);
        float turn = 0.16f * ((kind % 3) - 1) * size;
        Hull(leaves.Darkened(0.12f), 8, Up(at + new Vector2(-0.24f * size, 0.1f * size), 0.16f * size, 0.2f * size), Up(at + new Vector2(turn, 0), 0.42f * size, 0.2f * size));
        Hull(leaves, 9, Up(at + new Vector2(0.18f * size, 0.02f * size), 0.2f * size, 0.23f * size), Up(at + new Vector2(0.1f * size, 0), 0.4f * size, 0.17f * size));
    }

    /// <summary>A slender tree like those that people plant at holy places.</summary>
    public void Cypress(Vector2 at, float size, Color leaves)
    {
        Shadow(at, 0.18f * size);
        Hull(Bark, 6, Up(at, 0, 0.03f * size), Up(at, 0.16f * size, 0.025f * size));
        Hull(leaves, 9, Up(at, 0.24f * size, 0.1f * size), Up(at, 0.5f * size, 0.11f * size), Up(at, 1.05f * size, 0.012f * size));
    }

    /// <summary>A bare trunk with a few branches.</summary>
    public void DeadTree(Vector2 at, float size, int kind)
    {
        Color wood = Bark.Lerp(new Color("857b6c"), 0.5f);
        int way = kind % 2 == 0 ? 1 : -1;
        Vector2 aside = new Vector2(0.16f, -0.16f) * way * size;
        Shadow(at, 0.2f * size);
        Hull(wood, 6, Up(at, 0, 0.07f * size), Up(at + (aside * 0.25f), 0.55f * size, 0.045f * size));
        Hull(wood, 5, Up(at + (aside * 0.25f), 0.5f * size, 0.035f * size), Up(at + (aside * 1.4f), 0.92f * size, 0.008f * size));
        Hull(wood, 5, Up(at + (aside * 0.22f), 0.46f * size, 0.03f * size), Up(at - aside, 0.8f * size, 0.008f * size));
        Hull(wood, 5, Up(at + (aside * 0.7f), 0.66f * size, 0.022f * size), Up(at + (aside * 0.6f), 1.05f * size, 0.006f * size));
    }

    /// <summary>A few rocks beside each other.</summary>
    public void Boulders(Vector2 at, float size, Color rock, int kind)
    {
        Shadow(at, 0.55f * size);
        Vector2 small = new Vector2(0.34f, kind % 2 == 0 ? 0.18f : -0.24f) * size;
        Hull(rock.Darkened(0.08f), 8, Up(at + new Vector2(-0.1f * size, -0.08f * size), 0.14f * size, 0.26f * size), Up(at + new Vector2(-0.04f * size, -0.08f * size), (0.36f + (0.06f * (kind % 4))) * size, 0.14f * size));
        Hull(rock.Lightened(0.05f), 7, Up(at + small, 0.08f * size, 0.15f * size), Up(at + small, 0.2f * size, 0.09f * size));
    }

    /// <summary>A large stone that somebody has set up long ago.</summary>
    public void OldStone(Vector2 at, float size, int kind)
    {
        Shadow(at, 0.26f * size);
        Vector2 lean = new Vector2(0.05f, -0.05f) * ((kind % 3) - 1) * size;
        Hull(Rubble.Darkened(0.06f * (kind % 3)), 7, Up(at, 0.02f, 0.17f * size), Up(at + lean, (0.62f + (0.1f * (kind % 4))) * size, 0.11f * size));
    }

    /// <summary>A column that still stands, or what is left of it.</summary>
    /// <param name="part">How much of it stands, from 0 to 1.</param>
    public void Pillar(Vector2 at, float size, float part)
    {
        Color stone = Marble.Darkened(0.1f);
        Shadow(at, 0.24f * size);
        Box(at, 0.15f * size, 0.15f * size, 0, 0.09f * size, stone.Darkened(0.08f));
        float high = (0.12f + (1.02f * part)) * size;
        Hull(stone, 10, [.. Disc(at, 0.105f * size, 0.09f * size, 0.09f * size), .. Disc(at, 0.09f * size, high, high + (part < 1 ? 0.05f * size : 0))]);
        if (part >= 1)
        {
            Box(at, 0.14f * size, 0.14f * size, high, high + (0.08f * size), stone);
        }
    }

    /// <summary>The drums of a column that has fallen over. They lie one behind the other.</summary>
    /// <param name="way">Where its top lies, seen from its foot.</param>
    public void FallenPillar(Vector2 at, float size, Vector2 way)
    {
        Color stone = Marble.Darkened(0.14f);
        for (int drum = 0; drum < 3; drum++)
        {
            Vector2 from = at + (way * (0.1f + (0.44f * drum)) * size);
            Vector2 to = from + (way * 0.32f * size);
            Shadow((from + to) / 2, 0.22f * size);
            Hull(stone.Darkened(0.05f * drum), 9, Up(from, 0.1f * size, 0.1f * size), Up(to, 0.1f * size, 0.1f * size));
        }
    }

    /// <summary>A round stack of hay around a pole.</summary>
    public void Haystack(Vector2 at, float size)
    {
        Shadow(at, 0.42f * size);
        Hull(Straw.Darkened(0.06f), 12, [.. Disc(at, 0.3f * size, 0, 0.18f * size), Up(at, 0.62f * size, 0.06f * size)]);
        Hull(Timber, 5, Up(at, 0.6f * size, 0.018f * size), Up(at, 0.78f * size, 0.012f * size));
    }

    /// <summary>A tent of cloth, whose entrance looks at the field.</summary>
    public void Tent(Vector2 at, float size, Color cloth)
    {
        Shadow(at, 0.5f * size);
        Hull(cloth, 9, Cone(at, 0.42f * size, 0, 0.8f * size));
        Hull(Dark, 5, Up(at + (new Vector2(0.24f, 0.24f) * size), 0.05f * size, 0.05f * size), Up(at + (new Vector2(0.13f, 0.13f) * size), 0.34f * size, 0.015f));
    }

    /// <summary>A vine on its stake.</summary>
    public void VinePlant(Vector2 at, float size, int kind)
    {
        Shadow(at, 0.26f * size);
        Hull(Timber, 5, Up(at, 0, 0.025f * size), Up(at, 0.8f * size, 0.02f * size));
        Hull(kind % 2 == 0 ? Vine : Vine.Lightened(0.1f), 8, Up(at, 0.3f * size, 0.17f * size), Up(at, 0.56f * size, 0.2f * size));
        foreach (Vector2 grapes in (Vector2[])[new(0.13f, 0.12f), new(-0.06f, 0.2f)])
        {
            brush.Hull([Up(at + (grapes * size), 0.36f * size, 0.06f * size)], Seen(Grape), 0, 6);
        }
    }

    /// <summary>What has been thrown out of a mine.</summary>
    public void Spoil(Vector2 at, float size, int kind)
    {
        Shadow(at, 0.7f * size);
        Color heap = new Color("8b847a").Lerp(Ore, 0.15f);
        Hull(heap, 12, [.. Disc(at, 0.55f * size, 0, 0.02f), Up(at, (0.36f + (0.05f * (kind % 3))) * size, 0.08f * size)]);
        Hull(Ore, 6, Up(at + (new Vector2(0.36f, 0.3f) * size), 0.06f * size, 0.07f * size));
        Hull(Ore.Lightened(0.15f), 6, Up(at + (new Vector2(0.14f, 0.4f) * size), 0.06f * size, 0.06f * size));
    }

    /// <summary>A boat that has been drawn up on the land.</summary>
    public void Boat(Vector2 at, float size, int kind)
    {
        Color paint = kind % 3 == 0 ? Brick : kind % 3 == 1 ? new Color("4d6f86") : Timber.Lightened(0.12f);
        Vector2 along = new Vector2(0.55f, -0.2f) * size;
        Shadow(at, 0.6f * size);
        Hull(paint, 10, Up(at - along, 0.18f * size, 0.05f * size), Up(at - (along * 0.4f), 0.1f * size, 0.17f * size), Up(at + (along * 0.4f), 0.1f * size, 0.17f * size), Up(at + along, 0.18f * size, 0.05f * size));
        Hull(paint.Darkened(0.45f), 10, Up(at - (along * 0.62f), 0.24f * size, 0.03f * size), Up(at, 0.2f * size, 0.11f * size), Up(at + (along * 0.62f), 0.24f * size, 0.03f * size));
    }

    /// <summary>A piece of a wall with battlements.</summary>
    /// <param name="isAlongX">Whether it runs from the upper left to the lower right, and not from the upper right to the lower left.</param>
    /// <param name="wall">Null for ordinary stone.</param>
    public void Rampart(Vector2 at, float half, float high, bool isAlongX, Color? wall = null)
    {
        Color stone = wall ?? Stone;
        Box(at, isAlongX ? half : 0.3f, isAlongX ? 0.3f : half, 0, high, stone);
        int teeth = Math.Max(2, Mathf.RoundToInt(half / 0.4f));
        for (int tooth = 0; tooth < teeth; tooth++)
        {
            (float along, float wide) = ((((tooth + 0.5f) / teeth * 2) - 1) * half, half / teeth * 0.5f);
            Box(at + (isAlongX ? new Vector2(along, 0.18f) : new Vector2(0.18f, along)), isAlongX ? wide : 0.1f, isAlongX ? 0.1f : wide, high, high + 0.24f, stone.Lightened(0.06f));
        }
    }
}
