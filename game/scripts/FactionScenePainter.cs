using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Draws the land behind the people of a faction, and knows where everybody stands. Real art will replace it.</summary>
internal sealed class FactionScenePainter(Brush brush)
{
    public const float LeastWidth = 660;
    public const float Height = 172;

    /// <summary>A grown human who is not the lord.</summary>
    public const float UsualSize = 0.72f;
    private const float Edge = 8;
    private const float LordWidth = 96;
    private const float LordHeight = 122;
    private const float SquadHeight = 98;
    private const float CreatureHeight = 128;

    /// <summary>Share of the width that belongs to the army.</summary>
    private const float ArmyShare = 0.56f;

    public static float CreaturesFrom(float width) => (width * ArmyShare) + Edge;

    /// <summary>First the lord, then the rest of the army and then the creatures, from left to right.</summary>
    public static IEnumerable<Rect2> Boxes(float width, int squads, int creatures)
    {
        float ground = Height - Edge;
        float from = Edge;
        for (int squad = 0; squad < squads; squad++)
        {
            float wide = squad == 0 ? LordWidth : Math.Min(LordWidth * 0.75f, ((width * ArmyShare) - Edge - LordWidth) / (squads - 1));
            float high = squad == 0 ? LordHeight : SquadHeight;

            // Every other squad stands a step behind.
            yield return new Rect2(from, ground - high - (squad > 0 && squad % 2 == 0 ? 10 : 0), wide, high);
            from += wide;
        }

        float room = (width - CreaturesFrom(width) - Edge) / Math.Max(1, creatures);
        for (int creature = 0; creature < creatures; creature++)
        {
            yield return new Rect2(CreaturesFrom(width) + (creature * room), ground - CreatureHeight, room, CreatureHeight);
        }
    }

    /// <param name="tint">How the land around their home differs, or null.</param>
    public void Paint(Vector2 size, Color cloth, BuildStyle houses, LandTint? tint)
    {
        // Open land in front of the castle, and the wilds where the creatures are.
        float border = size.X * ArmyShare;
        (Color far, Color near) = (LandColors.Fit(new Color("7f9c56"), tint, LandShape.Meadow), LandColors.Fit(new Color("41602e"), tint, LandShape.Meadow));
        (Color farWild, Color nearWild) = (new Color("4c5a4a"), new Color("222c25"));
        brush.Move(Vector2.Zero, 1);
        brush.Quad(Vector2.Zero, new Vector2(border, 0), new Vector2(border - 40, size.Y), new Vector2(0, size.Y), far, near);
        brush.Quad(new Vector2(border, 0), new Vector2(size.X, 0), size, new Vector2(border - 40, size.Y), farWild, nearWild);
        Scenery scenery = new(brush) { Outline = 1, Fog = 0 };
        brush.Move(new Vector2(size.X * ArmyShare * 0.56f, 92), 0.98f);
        scenery.Place(PlaceShape.Castle, Vector2.Zero, cloth, kind: 0, houses);
    }
}
