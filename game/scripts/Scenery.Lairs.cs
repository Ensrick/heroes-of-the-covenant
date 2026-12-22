using Godot;

namespace Covenant.Game;

// Lairs that somebody else built once, or nobody at all.
internal sealed partial class Scenery
{
    /// <summary>What is left of a keep: a broken tower, stumps of walls and stones in the grass.</summary>
    private void Ruins(Vector2 at, float size, Color owner)
    {
        Color old = Stone.Lerp(new Color("7f8468"), 0.45f);
        Shadow(at, 0.72f * size);
        Wall(new Vector2(-0.42f, -0.36f), new Vector2(0.3f, -0.36f), 0.34f, 0.12f);
        Wall(new Vector2(-0.42f, -0.36f), new Vector2(-0.42f, 0.34f), 0.3f, 0.06f);

        // The tower has lost its corner, so it steps down towards whoever looks.
        Vector2 tower = at + (new Vector2(-0.2f, -0.16f) * size);
        Box(tower, 0.17f * size, 0.17f * size, 0, 0.42f * size, old);
        Box(tower + (new Vector2(-0.08f, -0.08f) * size), 0.09f * size, 0.09f * size, 0.42f * size, 0.72f * size, old.Lightened(0.04f));
        Box(tower + (new Vector2(0.09f, -0.09f) * size), 0.08f * size, 0.08f * size, 0.42f * size, 0.54f * size, old.Darkened(0.04f));
        Box(tower + (new Vector2(0.04f, 0.172f) * size), 0.05f * size, 0.004f, 0.02f * size, 0.22f * size, Dark);
        Wall(new Vector2(0.38f, -0.3f), new Vector2(0.38f, 0.14f), 0.24f, 0.05f);
        Wall(new Vector2(-0.34f, 0.4f), new Vector2(0.06f, 0.4f), 0.16f, 0.05f);
        foreach ((float x, float y, float wide) in ((float, float, float)[])[(0.12f, 0.12f, 0.06f), (0.26f, 0.3f, 0.075f), (0.02f, 0.3f, 0.045f), (0.44f, 0.36f, 0.05f)])
        {
            Hull(old.Lightened(0.05f), 6, Up(at + (new Vector2(x, y) * size), 0.03f * size, wide * size));
        }

        Flag(tower + (new Vector2(-0.08f, -0.08f) * size), 0.72f * size, 0.34f * size, owner);

        // Every part of it is as high as time has left it.
        void Wall(Vector2 from, Vector2 to, float high, float low)
        {
            const int Parts = 5;
            Vector2 half = (to - from).Abs() / Parts / 2;
            for (int part = 0; part < Parts; part++)
            {
                float left = Mathf.Lerp(high, low, (float)part / (Parts - 1)) * (part % 2 == 0 ? 1 : 0.72f);
                Vector2 middle = from.Lerp(to, (part + 0.5f) / Parts);
                Box(at + (middle * size), Math.Max(half.X, 0.045f) * size, Math.Max(half.Y, 0.045f) * size, 0, left * size, part % 2 == 0 ? old : old.Darkened(0.06f));
            }
        }
    }

    /// <summary>Dense wood with a dark hollow in the middle.</summary>
    private void Thicket(Vector2 at, float size, Color owner)
    {
        Color leaves = new("3f5a2c");
        Shadow(at, 0.75f * size);
        Tree(at + (new Vector2(-0.34f, -0.3f) * size), 0.8f * size, leaves, 1);
        Tree(at + (new Vector2(0.06f, -0.42f) * size), 0.9f * size, leaves, 0);
        Tree(at + (new Vector2(-0.46f, 0.06f) * size), 0.74f * size, leaves, 4);
        Tree(at + (new Vector2(0.42f, -0.22f) * size), 0.76f * size, leaves, 2);
        Bush(new Vector2(-0.18f, -0.06f), 0.24f);
        Bush(new Vector2(0.18f, -0.12f), 0.22f);

        // The way in, trodden by whoever lives here.
        Hull(new Color("5a4630"), 10, Up(at + (new Vector2(0.14f, 0.2f) * size), 0.005f, 0.2f * size), Up(at + (new Vector2(0.4f, 0.42f) * size), 0.005f, 0.1f * size));
        Hull(Dark, 10, Up(at + (new Vector2(0.06f, 0.1f) * size), 0.07f * size, 0.13f * size), Up(at + (new Vector2(0.05f, 0.09f) * size), 0.16f * size, 0.09f * size));
        Bush(new Vector2(-0.24f, 0.3f), 0.19f);
        Bush(new Vector2(0.36f, 0.04f), 0.18f);
        Flag(at + (new Vector2(-0.1f, -0.1f) * size), 0.3f * size, 0.56f * size, owner);

        void Bush(Vector2 where, float wide) =>
            Hull(leaves.Lightened(0.05f), 9, Up(at + (where * size), 0.5f * wide * size, wide * size), Up(at + (where * size), 1.1f * wide * size, 0.7f * wide * size));
    }

    /// <summary>Huge stones in a ring, some with a slab across them.</summary>
    private void Stones(Vector2 at, float size, Color owner)
    {
        const int Count = 7;
        Color rock = new("8d8a80");
        Shadow(at, 0.78f * size);

        // From the far side to the near one.
        foreach (float turn in Enumerable.Range(0, Count).Select(stone => (stone + 0.5f) * Mathf.Tau / Count).OrderBy(turn => MathF.Cos(turn) + MathF.Sin(turn)))
        {
            Vector2 foot = at + (Vector2.FromAngle(turn) * 0.42f * size);
            float high = (0.44f + (0.14f * MathF.Sin(turn * 5))) * size;
            Color own = rock.Lightened(0.06f * MathF.Sin(turn * 3));
            Hull(own, 7, Up(foot, 0.02f, 0.1f * size), Up(foot + (new Vector2(0.02f, -0.01f) * size), high, 0.06f * size));
        }

        Vector2 gate = at + (new Vector2(-0.12f, -0.12f) * size);
        Box(gate + (new Vector2(-0.14f, 0.14f) * size), 0.06f * size, 0.06f * size, 0, 0.6f * size, rock);
        Box(gate + (new Vector2(0.14f, -0.14f) * size), 0.06f * size, 0.06f * size, 0, 0.6f * size, rock);
        Hull(rock.Lightened(0.08f), 8, Up(gate + (new Vector2(-0.2f, 0.2f) * size), 0.66f * size, 0.07f * size), Up(gate + (new Vector2(0.2f, -0.2f) * size), 0.66f * size, 0.07f * size));
        Flag(gate, 0.7f * size, 0.34f * size, owner);
    }
}
