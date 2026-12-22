using Godot;

namespace Covenant.Game;

/// <summary>A line of bronze below the heading of a window. It fades out on both sides, and has a stud in the middle like the frame at its corners.</summary>
internal sealed partial class HeadingLine : Control
{
    private const float Stud = 4;
    private static readonly Color Bronze = new("a5854c");
    private static readonly Color Shine = new("d9b974");
    private static readonly Color Shadow = new("0b0a0c");

    /// <summary>How much of the width it takes.</summary>
    private const float Part = 0.7f;

    public HeadingLine()
    {
        CustomMinimumSize = new Vector2(0, (Stud * 2) + 3);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        Vector2 middle = Size / 2;
        float reach = middle.X * Part;
        foreach (float side in (float[])[-1, 1])
        {
            Vector2 end = middle + new Vector2(side * reach, 0);
            Vector2 up = new(0, 1);
            DrawPolygon([middle - up, end - up, end + up, middle + up], [Bronze, new Color(Bronze, 0), new Color(Bronze, 0), Bronze]);
        }

        Diamond(Stud + 1.5f, Shadow);
        Diamond(Stud, Shine);

        void Diamond(float reach, Color color) => DrawColoredPolygon(
            [middle - new Vector2(0, reach), middle + new Vector2(reach, 0), middle + new Vector2(0, reach), middle - new Vector2(reach, 0)], color);
    }
}
