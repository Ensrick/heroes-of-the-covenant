using Godot;

namespace Covenant.Game;

/// <summary>What windows and bars are made of: a dark ground, a little lighter at the top, in a frame of bronze with a stud at each corner.</summary>
internal sealed partial class PanelFrame : StyleBox
{
    /// <summary>What the frame takes away from the margin.</summary>
    private const float Thickness = 4;
    private const float Stud = 5;
    private static readonly Color Top = new("302d33");
    private static readonly Color Bottom = new("18171b");
    private static readonly Color Bronze = new("8a6b3c");
    private static readonly Color Shine = new("d9b974");
    private static readonly Color Shadow = new("0b0a0c");

    public PanelFrame()
        : this(margin: 10)
    {
    }

    /// <param name="margin">Between the edge and what is inside.</param>
    public PanelFrame(int margin) => SetContentMarginAll(margin);

    public override void _Draw(Rid toCanvasItem, Rect2 rect)
    {
        RenderingServer.CanvasItemAddPolygon(toCanvasItem, CornersOf(rect), [Top, Top, Bottom, Bottom]);
        Line(rect, 1, Shadow);
        Line(rect.Grow(-1), 2, Bronze);
        Line(rect.Grow(-Thickness + 1), 1, Shadow);

        // Light falls on it from above.
        RenderingServer.CanvasItemAddRect(toCanvasItem, new Rect2(rect.Position + Vector2.One, rect.Size.X - 2, 1), Shine);
        foreach (Vector2 corner in CornersOf(rect.Grow(-Thickness)))
        {
            Diamond(corner, Stud + 1.5f, Shadow);
            Diamond(corner, Stud, Shine);
        }

        void Line(Rect2 around, float width, Color color)
        {
            foreach (Rect2 side in (Rect2[])
                [
                    new(around.Position, around.Size.X, width),
                    new(around.Position.X, around.End.Y - width, around.Size.X, width),
                    new(around.Position.X, around.Position.Y + width, width, around.Size.Y - (2 * width)),
                    new(around.End.X - width, around.Position.Y + width, width, around.Size.Y - (2 * width)),
                ])
            {
                RenderingServer.CanvasItemAddRect(toCanvasItem, side, color);
            }
        }

        void Diamond(Vector2 middle, float reach, Color color) => RenderingServer.CanvasItemAddPolygon(
            toCanvasItem, [middle - new Vector2(0, reach), middle + new Vector2(reach, 0), middle + new Vector2(0, reach), middle - new Vector2(reach, 0)], [color]);
    }

    private static Vector2[] CornersOf(Rect2 box) => [box.Position, new(box.End.X, box.Position.Y), box.End, new(box.Position.X, box.End.Y)];
}
