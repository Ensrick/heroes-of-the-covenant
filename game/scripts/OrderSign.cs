using Covenant.Core.Battles;
using Godot;

namespace Covenant.Game;

/// <summary>The small sign of an order, the same on the card of a squad and beside the mouse.</summary>
internal static class OrderSign
{
    private static readonly Color Dark = new("14151a");

    /// <summary>An arrow, two arrowheads, a sword, a shield, a star, or an arrow back, in the colour of the order.</summary>
    public static void Draw(CanvasItem canvas, OrderKind order, Vector2 middle, float scale)
    {
        canvas.DrawSetTransform(middle, 0, new Vector2(scale, scale));
        canvas.DrawCircle(Vector2.Zero, 8, Dark, antialiased: true);
        foreach (Vector2[] shape in ShapesOf(order))
        {
            canvas.DrawColoredPolygon(shape, BattleOrders.ColorOf(order));
        }

        canvas.DrawSetTransform(Vector2.Zero);
    }

    private static Vector2[][] ShapesOf(OrderKind order) => order switch
    {
        OrderKind.Advance => [Head(-5), Head(0)],
        OrderKind.Attack => [[new(4, -5), new(5, -4), new(-0.5f, 2), new(1, 3.5f), new(0, 4.5f), new(-1.5f, 3), new(-4, 5.5f), new(-5.5f, 4), new(-3, 1.5f), new(-4.5f, 0), new(-3.5f, -1), new(-2, 0.5f)]],
        OrderKind.Hold => [[new(-4, -4.5f), new(0, -3.5f), new(4, -4.5f), new(4, 0), new(2.5f, 3), new(0, 5), new(-2.5f, 3), new(-4, 0)]],
        OrderKind.Cast => [[.. Enumerable.Range(0, 8).Select(corner => Vector2.FromAngle(corner * Mathf.Tau / 8) * (corner % 2 == 0 ? 6 : 2.2f))]],
        OrderKind.Retreat => [[new(-5.5f, 0), new(-0.5f, -4.5f), new(-0.5f, -1.6f), new(5, -1.6f), new(5, 1.6f), new(-0.5f, 1.6f), new(-0.5f, 4.5f)]],
        _ => [[new(5.5f, 0), new(0.5f, 4.5f), new(0.5f, 1.6f), new(-5, 1.6f), new(-5, -1.6f), new(0.5f, -1.6f), new(0.5f, -4.5f)]],
    };

    private static Vector2[] Head(float left) => [new(left, -4.5f), new(left + 2, -4.5f), new(left + 5.5f, 0), new(left + 2, 4.5f), new(left, 4.5f), new(left + 3.5f, 0)];
}
