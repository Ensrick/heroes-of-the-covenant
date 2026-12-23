using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Figures in rows, as large as in a battle or larger, for a picture of the smoke test. So people can judge whether they can tell them apart.</summary>
internal sealed partial class FigureSheet : Control
{
    private const int NameSize = 18;

    private readonly Row[] _rows;
    private readonly float _zoom;
    private readonly Brush _brush = new();

    /// <param name="zoom">1 is the usual size in a battle.</param>
    public FigureSheet(Row[] rows, float zoom)
    {
        (_rows, _zoom) = (rows, zoom);
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public override void _Ready()
    {
        Vector2 size = GetViewportRect().Size;
        FigureModel figures = new(_brush) { Outline = Math.Clamp(1 / _zoom, 0.7f, 1.8f) };
        float high = size.Y / _rows.Length;
        for (int number = 0; number < _rows.Length; number++)
        {
            Row row = _rows[number];
            for (int place = 0; place < row.People.Length; place++)
            {
                (LookDef look, FigurePose pose, Color cloth) = row.People[place];
                _brush.Move(new Vector2((place + 0.5f) * size.X / row.People.Length, (number + 0.88f) * high), _zoom);
                _brush.Disc(Vector2.Zero, look.Mount is null ? 0.35f : 0.5f, new Color(0, 0, 0, 0.32f));
                figures.Draw(look, pose, Vector2.Zero, cloth);
            }

            Label label = new() { Text = row.Name, Position = new Vector2(10, (number * high) + 4) };
            label.AddThemeFontSizeOverride("font_size", NameSize);
            label.AddThemeConstantOverride("outline_size", 6);
            label.AddThemeColorOverride("font_outline_color", Colors.Black);
            AddChild(label);
        }
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("6f8f4a"));
        _brush.DrawOn(this);
    }

    internal readonly record struct Row(string Name, (LookDef Look, FigurePose Pose, Color Cloth)[] People);
}
