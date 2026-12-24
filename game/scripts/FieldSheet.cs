using Godot;

namespace Covenant.Game;

/// <summary>Battlefields side by side, each with its name, for a picture of the smoke test. So people can judge whether one sees where it is.</summary>
internal sealed partial class FieldSheet : Control
{
    /// <summary>How many one sheet shows.</summary>
    public const int OnOne = 6;
    private const int Columns = 3;
    private const int NameSize = 18;

    private readonly (string Name, Vector2 Size, Brush Ground)[] _fields;

    /// <param name="fields">Their sizes are those of the fields as they are shown, in tiles.</param>
    public FieldSheet((string Name, Vector2 Size, Brush Ground)[] fields)
    {
        _fields = fields;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public override void _Ready()
    {
        Vector2 cell = GetViewportRect().Size / new Vector2(Columns, OnOne / Columns);
        for (int number = 0; number < _fields.Length; number++)
        {
            (string name, Vector2 size, Brush ground) = _fields[number];
            Control frame = new() { ClipContents = true, Position = cell * new Vector2(number % Columns, number / Columns), Size = cell - new Vector2(3, 3), MouseFilter = MouseFilterEnum.Ignore };
            Vector2 middle = Ground.ToView((size.X / 2) - 1, (size.Y / 2) - 1);
            float zoom = cell.X / ((size.X + size.Y) * Ground.TileWidth / 2);
            Node2D picture = new() { Scale = new Vector2(zoom, zoom), Position = (cell / 2) - (middle * zoom) };
            picture.Draw += () => ground.DrawOn(picture);
            frame.AddChild(picture);
            Label label = new() { Text = name, Position = new Vector2(8, 4) };
            label.AddThemeFontSizeOverride("font_size", NameSize);
            label.AddThemeConstantOverride("outline_size", 6);
            label.AddThemeColorOverride("font_outline_color", Colors.Black);
            frame.AddChild(label);
            AddChild(frame);
        }
    }
}
