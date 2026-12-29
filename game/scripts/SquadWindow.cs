using Godot;

namespace Covenant.Game;

/// <summary>All about one squad that is there already, for a window in front of the map.</summary>
internal sealed partial class SquadWindow : MarginContainer, IFillsWindow
{
    private const float Widest = 1200;
    private const float Highest = 520;

    public SquadWindow(LargeSheet sheets, UnitPage page)
    {
        Panel = new UnitPanel(sheets);
        AddChild(Panel);
        Panel.Show(page);
    }

    internal UnitPanel Panel { get; }

    public Vector2 Least => new(700, 200);

    public void Fill(Vector2 room)
    {
        Vector2 size = new(Math.Min(room.X, Widest), Math.Min(room.Y, Highest));
        Panel.FitTo(size.Y);
        CustomMinimumSize = size;
    }
}
