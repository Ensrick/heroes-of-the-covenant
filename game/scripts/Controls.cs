using Godot;

namespace Covenant.Game;

/// <summary>What every key and mouse button does, to look up in the game.</summary>
internal static class Controls
{
    private static readonly (string How, string What)[] Everywhere =
    [
        ("Mouse at an edge, arrow keys", "Move the view"),
        ("Wheel", "Zoom, or scroll a list"),
        ("F1", "Show this help"),
        ("F11 or Alt+Enter", "Switch between full screen and window"),
    ];

    private static readonly (string How, string What)[] InTheWorld =
    [
        ("Left click", "Select an army or a place"),
        ("Double click", "Enter a town or a village of your own"),
        ("Right-click", "Show the path of the selected army. On the same tile again: go, or attack"),
        ("S, or right-click on the selected army", "It stays where it is, even if it was on its way"),
        ("Click on a squad below", "Leave it behind when the army marches, or take it along. With Shift: all squads up to the last one you clicked"),
        ("Drag a squad below", "Give it another place in the order of the army. Or right-click on it, and click on the place"),
        ("Right-drag or middle-drag", "Move the view"),
        ("Click on the small map", "Show that part of the world"),
        ("Tab", "Next army"),
        ("P", "Next place, or the next town while you are in one"),
        ("W", "Show where your followers are going"),
        ("Space or Enter", "End the turn"),
        ("F5 and F9", "Save and load"),
        ("Esc", "Leave a town, or open the menu"),
        .. Everywhere,
    ];

    private static readonly (string How, string What)[] InBattle =
    [
        ("Left click, or drag a box", "Select squads. With Shift: more of them"),
        ("Right-click on an enemy", "The selected squads attack them, but first whoever strikes them on the way"),
        ("Right-click on the ground", "Towards an enemy they advance and fight whoever is closest, away from them they walk"),
        ("Ctrl and right-click", "They only walk there, and fight nobody on the way"),
        ("A", "Select all"),
        ("H", "The selected squads hold their place"),
        ("F", "Shooters fight hand to hand, or shoot again"),
        ("C", "Champions act alone, or only when you tell them to"),
        ("1 to 9", "Use an ability or take a spell of the selected champion. A left click casts the spell, a right-click puts it away"),
        ("Space", "Pause, or go on"),
        ("Home", "Show everybody"),
        ("Middle-drag", "Move the view"),
        ("Esc", "Put a spell away, or open the menu"),
        .. Everywhere,
    ];

    /// <summary>All of them in two columns, which can be scrolled if the screen is too small.</summary>
    public static Control Show(bool isBattle)
    {
        GridContainer grid = new() { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 16);
        foreach ((string how, string what) in isBattle ? InBattle : InTheWorld)
        {
            Label key = Cell(how, 210);
            key.AddThemeColorOverride("font_color", Widgets.Gilt);
            grid.AddChild(key);
            grid.AddChild(Cell(what, 330));
        }

        return Widgets.Scroll(grid);
    }

    private static Label Cell(string text, int width) => new()
    {
        Text = text,
        AutowrapMode = TextServer.AutowrapMode.WordSmart,
        CustomMinimumSize = new Vector2(width, 0),
        SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        VerticalAlignment = VerticalAlignment.Top,
        SizeFlagsVertical = Control.SizeFlags.ShrinkBegin,
    };
}
