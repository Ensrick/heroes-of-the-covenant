using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>The hamlets, where people live from the land: fields, beasts, boats, vines and mines.</summary>
internal sealed partial class Scenery
{
    private static readonly Color Wheat = new("d9b552");
    private static readonly Color Soil = new("7d6143");
    private static readonly Color Vine = new("4f7d34");
    private static readonly Color Grape = new("5b3568");
    private static readonly Color Ore = new("c08a4a");

    private void Hamlet(PlaceShape shape, Vector2 at, float size, Color owner)
    {
        switch (shape)
        {
            case PlaceShape.Pasture:
                Pasture(at, size, owner);
                break;
            case PlaceShape.Fishery:
                Fishery(at, size, owner);
                break;
            case PlaceShape.Vineyard:
                Vineyard(at, size, owner);
                break;
            case PlaceShape.Mine:
                Mine(at, size, owner);
                break;
            default:
                Fields(at, size, owner);
                break;
        }
    }

    /// <summary>Wheat in strips around a windmill.</summary>
    private void Fields(Vector2 at, float size, Color owner)
    {
        Strips(at + (new Vector2(0.34f, -0.3f) * size), new Vector2(0.27f, 0.3f) * size, Wheat);
        Strips(at + (new Vector2(-0.34f, 0.3f) * size), new Vector2(0.27f, 0.3f) * size, Wheat.Lightened(0.08f));
        Strips(at + (new Vector2(0.34f, 0.36f) * size), new Vector2(0.27f, 0.24f) * size, new Color("8fa24a"));

        // The mill stands behind the fields, so that nothing covers its sails.
        Vector2 mill = at + (new Vector2(-0.3f, -0.32f) * size);
        Shadow(mill, 0.4f * size);
        Hull(Plaster, 12, [.. Disc(mill, 0.2f * size, 0, 0.02f * size), .. Disc(mill, 0.13f * size, 0.56f * size, 0.58f * size)]);
        Hull(Brick, 12, Cone(mill, 0.17f * size, 0.58f * size, 0.8f * size));
        Vector2 door = mill + (new Vector2(0.02f, 0.2f) * size);
        Color black = Seen(Dark);
        brush.Quad(View(door + new Vector2(-0.05f * size, 0), 0.16f * size), View(door + new Vector2(0.05f * size, 0), 0.16f * size), View(door + new Vector2(0.05f * size, 0), 0), View(door + new Vector2(-0.05f * size, 0), 0), black, black);
        Sails(mill + (new Vector2(0.12f, 0.12f) * size), 0.6f * size, 0.42f * size);
        House(at + (new Vector2(0.02f, 0.02f) * size), 0.7f * size, Thatch);
        Flag(at + (new Vector2(-0.02f, -0.36f) * size), 0, 0.62f * size, owner);
    }

    /// <summary>A meadow behind a fence, with cattle and a barn.</summary>
    private void Pasture(Vector2 at, float size, Color owner)
    {
        float half = 0.56f * size;
        Patch(at, new Vector2(half, half), new Color("86a552"));
        Rail(new Vector2(-half, -half), new Vector2(half, -half));
        Rail(new Vector2(-half, -half), new Vector2(-half, half));
        Shadow(at + (new Vector2(-0.26f, -0.26f) * size), 0.34f * size);
        House(at + (new Vector2(-0.26f, -0.26f) * size), 1.05f * size, Thatch, Timber);
        Flag(at + (new Vector2(0.1f, -0.36f) * size), 0, 0.66f * size, owner);
        Cow(at + (new Vector2(0.34f, -0.16f) * size), size, new Color("8a5a3a"), 1);
        Cow(at + (new Vector2(0.06f, 0.14f) * size), size, new Color("e6dfd2"), -1);
        Cow(at + (new Vector2(-0.3f, 0.32f) * size), size, new Color("6b4630"), 1);
        Cow(at + (new Vector2(0.32f, 0.3f) * size), size, new Color("c79a68"), 1);
        Rail(new Vector2(half, -half), new Vector2(half, half));
        Rail(new Vector2(-half, half), new Vector2(half, half));

        void Rail(Vector2 from, Vector2 to)
        {
            Color wood = Seen(Timber.Lightened(0.15f));
            for (int beam = 0; beam < 2; beam++)
            {
                float high = (0.07f + (0.08f * beam)) * size;
                (Vector2 left, Vector2 right) = (View(at + from, high), View(at + to, high));
                Vector2 thick = new(0, 2);
                brush.Quad(left, right, right + thick, left + thick, wood, wood);
            }

            for (int pole = 0; pole <= 4; pole++)
            {
                Vector2 foot = at + from.Lerp(to, pole / 4f);
                Hull(Timber, 5, Up(foot, 0, 0.016f * size), Up(foot, 0.18f * size, 0.014f * size));
            }
        }
    }

    /// <param name="way">Whether its head is at the right end, 1, or at the left one, -1.</param>
    public void Cow(Vector2 at, float size, Color hide, int way)
    {
        Vector2 along = new Vector2(0.06f, -0.06f) * way * size;
        Shadow(at, 0.12f * size);
        foreach (Vector2 leg in (Vector2[])[along * -1.1f, along * 0.9f])
        {
            Hull(hide.Darkened(0.35f), 5, Up(at + leg, 0, 0.018f * size), Up(at + leg, 0.12f * size, 0.022f * size));
        }

        Hull(hide, 9, Up(at - along, 0.17f * size, 0.062f * size), Up(at + along, 0.18f * size, 0.055f * size));
        Hull(hide.Lightened(0.1f), 7, Up(at + (along * 2.1f), 0.24f * size, 0.035f * size), Up(at + (along * 2.6f), 0.19f * size, 0.022f * size));
    }

    /// <summary>Huts with boats on the beach, and fish that dry in the wind.</summary>
    private void Fishery(Vector2 at, float size, Color owner)
    {
        Patch(at, new Vector2(0.6f, 0.58f) * size, new Color("cdb988"));
        Shadow(at + (new Vector2(-0.3f, -0.22f) * size), 0.32f * size);
        House(at + (new Vector2(-0.32f, -0.3f) * size), 0.95f * size, Thatch, Timber.Lightened(0.2f));
        Shadow(at + (new Vector2(0.24f, -0.34f) * size), 0.3f * size);
        House(at + (new Vector2(0.26f, -0.34f) * size), 0.8f * size, Slate, Timber.Lightened(0.1f));
        Flag(at + (new Vector2(-0.02f, -0.12f) * size), 0, 0.68f * size, owner);

        // Fish hang between two poles.
        Vector2 left = at + (new Vector2(-0.44f, 0.16f) * size);
        Vector2 right = at + (new Vector2(-0.12f, 0.16f) * size);
        Color line = Seen(Timber);
        Vector2 thick = new(0, 2);
        foreach (Vector2 pole in (Vector2[])[left, right])
        {
            Hull(Timber, 5, Up(pole, 0, 0.022f * size), Up(pole, 0.3f * size, 0.018f * size));
        }

        brush.Quad(View(left, 0.28f * size), View(right, 0.28f * size), View(right, 0.28f * size) + thick, View(left, 0.28f * size) + thick, line, line);
        for (int fish = 1; fish <= 4; fish++)
        {
            Vector2 hook = left.Lerp(right, fish / 5f);
            Hull(new Color("b9c6cf"), 6, Up(hook, 0.23f * size, 0.022f * size), Up(hook, 0.14f * size, 0.012f * size));
        }

        Boat(new Vector2(0.36f, 0.14f), Brick);
        Boat(new Vector2(0.06f, 0.42f), new Color("4d6f86"));

        void Boat(Vector2 where, Color paint)
        {
            Vector2 middle = at + (where * size);
            Vector2 along = new Vector2(0.17f, -0.05f) * size;
            Shadow(middle, 0.18f * size);
            Hull(paint, 9, Up(middle - (along * 0.55f), 0.06f * size, 0.075f * size), Up(middle + (along * 0.55f), 0.06f * size, 0.075f * size), Up(middle + (along * 1.35f), 0.13f * size, 0.015f * size), Up(middle - (along * 1.2f), 0.12f * size, 0.02f * size));
            Hull(Timber.Darkened(0.35f), 9, Up(middle - (along * 0.5f), 0.115f * size, 0.045f * size), Up(middle + (along * 0.6f), 0.115f * size, 0.04f * size));
        }
    }

    /// <summary>Rows of vines, and the house of whoever presses the grapes.</summary>
    private void Vineyard(Vector2 at, float size, Color owner)
    {
        Patch(at, new Vector2(0.6f, 0.58f) * size, Soil.Lightened(0.12f));
        Shadow(at + (new Vector2(-0.32f, -0.32f) * size), 0.36f * size);
        House(at + (new Vector2(-0.32f, -0.3f) * size), 1.05f * size, Brick);
        Flag(at + (new Vector2(-0.02f, -0.42f) * size), 0, 0.62f * size, owner);
        for (int row = 0; row < 4; row++)
        {
            // The rows run down to the right. Those behind the house are shorter.
            float y = -0.36f + (0.26f * row);
            for (int plant = row < 2 ? 3 : 0; plant < 7; plant++)
            {
                Vector2 foot = at + (new Vector2(-0.48f + (0.165f * plant), y) * size);
                Color leaves = (plant + row) % 2 == 0 ? Vine : Vine.Lightened(0.1f);
                Hull(leaves, 8, Up(foot, 0.09f * size, 0.055f * size), Up(foot, 0.17f * size, 0.065f * size));
                foreach (Vector2 grapes in (Vector2[])[new(0.03f, 0.05f), new(-0.03f, 0.055f)])
                {
                    brush.Hull([Up(foot + (grapes * size), 0.11f * size, 0.022f * size)], Seen(Grape), 0, 6);
                }
            }
        }

    }

    /// <summary>A way into the rock between beams, with a heap of ore and a cart in front of it.</summary>
    private void Mine(Vector2 at, float size, Color owner)
    {
        Color rock = new("8b847a");
        Shadow(at + (new Vector2(-0.14f, -0.14f) * size), 0.62f * size);
        Hull(rock.Darkened(0.12f), 9, Up(at + (new Vector2(-0.42f, 0.02f) * size), 0.1f * size, 0.22f * size), Up(at + (new Vector2(-0.34f, -0.16f) * size), 0.44f * size, 0.13f * size));
        Hull(rock.Darkened(0.05f), 9, Up(at + (new Vector2(0.06f, -0.44f) * size), 0.1f * size, 0.23f * size), Up(at + (new Vector2(-0.08f, -0.36f) * size), 0.5f * size, 0.14f * size));
        Hull(rock, 10, Up(at + (new Vector2(-0.16f, -0.16f) * size), 0.12f * size, 0.3f * size), Up(at + (new Vector2(-0.24f, -0.24f) * size), 0.62f * size, 0.15f * size));
        Flag(at + (new Vector2(-0.24f, -0.24f) * size), 0.72f * size, 0.36f * size, owner);

        // The way in looks down to the left.
        Vector2 mouth = at + (new Vector2(-0.1f, 0.17f) * size);
        float half = 0.12f * size;
        Color black = Seen(Dark);
        brush.Quad(View(mouth + new Vector2(-half, 0), 0.32f * size), View(mouth + new Vector2(half, 0), 0.32f * size), View(mouth + new Vector2(half, 0), 0), View(mouth + new Vector2(-half, 0), 0), black, black);
        Box(mouth + new Vector2(-half, 0.02f * size), 0.03f * size, 0.03f * size, 0, 0.32f * size, Timber);
        Box(mouth + new Vector2(half, 0.02f * size), 0.03f * size, 0.03f * size, 0, 0.32f * size, Timber);
        Box(mouth + new Vector2(0, 0.02f * size), half + (0.06f * size), 0.035f * size, 0.32f * size, 0.38f * size, Timber.Lightened(0.08f));

        // Rails run out to the cart.
        Color iron = Seen(new Color("4b4f57"));
        foreach (float side in (float[])[-0.06f, 0.06f])
        {
            Vector2 from = mouth + (new Vector2(side, 0.04f) * size);
            Vector2 to = mouth + (new Vector2(side, 0.42f) * size);
            Vector2 wide = new(0.014f * size, 0);
            brush.Quad(View(from - wide, 0), View(from + wide, 0), View(to + wide, 0), View(to - wide, 0), iron, iron);
        }

        Vector2 cart = mouth + (new Vector2(0, 0.27f) * size);
        Shadow(cart, 0.14f * size);
        Box(cart, 0.085f * size, 0.11f * size, 0.04f * size, 0.16f * size, Timber);
        Heap(cart, 0.16f, 0.075f);
        Vector2 heap = at + (new Vector2(0.36f, 0.16f) * size);
        Shadow(heap, 0.24f * size);
        foreach ((Vector2 lump, float high, float shine) in ((Vector2, float, float)[])
        [
            (new(-0.02f, -0.15f), 0.05f, -0.12f), (new(-0.14f, -0.02f), 0.05f, 0), (new(0.12f, -0.1f), 0.05f, -0.05f), (new(-0.01f, -0.02f), 0.14f, 0.12f),
            (new(-0.08f, 0.11f), 0.04f, 0.08f), (new(0.13f, 0.05f), 0.04f, -0.1f), (new(0.05f, 0.14f), 0.04f, 0.16f),
        ])
        {
            Hull(shine < 0 ? Ore.Darkened(-shine) : Ore.Lightened(shine), 7, Up(heap + (lump * size), high * size, 0.075f * size));
        }

        // Lumps that shine a little.
        void Heap(Vector2 middle, float high, float wide)
        {
            foreach ((Vector2 lump, float shine) in ((Vector2, float)[])[(new(-0.6f, -0.5f), 0), (new(0.6f, -0.5f), 0.12f), (new(-0.5f, 0.5f), 0.1f), (new(0.5f, 0.6f), 0), (new(0, 0), 0.2f)])
            {
                Hull(Ore.Lightened(shine), 6, Up(middle + (lump * wide * size), (high + (lump == Vector2.Zero ? 0.05f : 0.01f)) * size, 0.045f * size));
            }
        }
    }

    /// <summary>Four sails that look down at whoever looks at the mill, a little turned.</summary>
    private void Sails(Vector2 at, float high, float length)
    {
        Vector2 hub = View(at, high);
        Color beam = Seen(Timber);
        Color cloth = Seen(new Color("ece4d0"));
        float reach = length * Ground.Unit;
        for (int sail = 0; sail < 4; sail++)
        {
            Vector2 way = Vector2.FromAngle((sail * Mathf.Pi / 2) + 0.42f);
            Vector2 aside = way.Orthogonal();
            Outlined(hub + (way * reach * 0.22f), hub + (way * reach), hub + (way * reach) + (aside * reach * 0.24f), hub + (way * reach * 0.22f) + (aside * reach * 0.24f));
            brush.Quad(hub + (way * reach * 0.22f), hub + (way * reach), hub + (way * reach) + (aside * reach * 0.24f), hub + (way * reach * 0.22f) + (aside * reach * 0.24f), cloth, cloth.Darkened(0.12f));
            brush.Quad(hub - (aside * 1.3f), hub + (way * reach) - (aside * 1.3f), hub + (way * reach) + (aside * 1.3f), hub + (aside * 1.3f), beam, beam);
        }

        Hull(Timber.Darkened(0.2f), 8, Up(at, high, 0.035f));
    }

    /// <summary>A piece of land that somebody works on. It has no edge that stands out.</summary>
    /// <param name="half">From its middle to its sides.</param>
    private void Patch(Vector2 at, Vector2 half, Color color)
    {
        Color inside = new(Seen(color), 0.85f);
        Color rim = new(inside, 0);
        Vector2[] corners = [new(-half.X, -half.Y), new(half.X, -half.Y), half, new(-half.X, half.Y)];
        brush.Quad(View(at + corners[0], 0), View(at + corners[1], 0), View(at + corners[2], 0), View(at + corners[3], 0), inside, inside);
        for (int side = 0; side < 4; side++)
        {
            (Vector2 from, Vector2 to) = (corners[side], corners[(side + 1) % 4]);
            brush.Quad(View(at + from, 0), View(at + to, 0), View(at + (to * 1.14f), 0), View(at + (from * 1.14f), 0), inside, rim);
        }
    }

    /// <summary>A field in strips that run down to the left, each a little higher than the furrow beside it.</summary>
    private void Strips(Vector2 at, Vector2 half, Color crop)
    {
        const int Rows = 5;
        Patch(at, half, Soil);
        float width = 2 * half.X / Rows;
        for (int row = 0; row < Rows; row++)
        {
            Vector2 middle = at + new Vector2(-half.X + ((row + 0.5f) * width), 0);
            Box(middle, width * 0.32f, half.Y * 0.94f, 0, 0.05f, row % 2 == 0 ? crop : crop.Darkened(0.06f));
        }
    }
}
