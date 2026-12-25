using Godot;

namespace Covenant.Game;

/// <summary>Anything that a brush can paint, in rows with names, for a picture of the smoke test. So people can judge whether they can tell it apart.</summary>
internal sealed partial class LookSheet : Control
{
    private const int NameSize = 15;

    private readonly Row[] _rows;
    private readonly int _columns;
    private readonly Brush _brush = new();

    /// <param name="columns">How many rows stand beside each other.</param>
    public LookSheet(Row[] rows, int columns = 1)
    {
        (_rows, _columns) = (rows, columns);
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public override void _Ready()
    {
        Vector2 size = GetViewportRect().Size;
        int lines = (_rows.Length + _columns - 1) / _columns;
        Vector2 room = new(size.X / _columns, size.Y / lines);
        for (int number = 0; number < _rows.Length; number++)
        {
            Row row = _rows[number];
            Vector2 corner = room * new Vector2(number / lines, number % lines);
            float share = room.X / row.Cells.Sum(cell => cell.Width);
            float from = corner.X;
            foreach (Cell cell in row.Cells)
            {
                _brush.Move(new Vector2(from + (cell.Width * share / 2), corner.Y + (row.Foot * room.Y)), cell.Zoom);
                cell.Paint(_brush);
                from += cell.Width * share;
            }

            Label label = new() { Text = row.Name, Position = corner + new Vector2(8, 2) };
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

    /// <param name="Foot">Where the ground is, from 0 at the top of the row to 1.</param>
    internal readonly record struct Row(string Name, Cell[] Cells, float Foot = 0.88f);

    /// <param name="Zoom">1 is the usual size on the map and in a battle.</param>
    /// <param name="Paint">Whatever stands at zero.</param>
    /// <param name="Width">A cell of 2 is twice as wide as one of 1.</param>
    internal readonly record struct Cell(float Zoom, Action<Brush> Paint, float Width = 1);
}
