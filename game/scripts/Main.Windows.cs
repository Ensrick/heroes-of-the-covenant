using Godot;

namespace Covenant.Game;

// The way to the menu, and what the map shows around an open window.
public partial class Main
{
    /// <summary>How to play is behind it too, so it says more than what the keys do.</summary>
    private const string HelpButton = "Help and controls (F1)";
    private Button _menuButton = null!;

    /// <summary>
    /// The top line with the button of the menu at its right end, in the town and in a battle too. The button stays in the first
    /// line, also where the message needs one of its own.
    /// </summary>
    private HBoxContainer BesideTheMenu(Control line)
    {
        _menuButton = Widgets.LowButton(string.Empty, OpenMenuByMouse);
        _menuButton.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
        line.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        HBoxContainer row = new();
        row.AddThemeConstantOverride("separation", 16);
        row.AddChild(line);
        row.AddChild(_menuButton);
        return row;
    }

    /// <summary>Esc leaves a town, so there the button does not promise that it opens the menu.</summary>
    private void RefreshMenuButton() => _menuButton.Text = _townScreen.Town is null ? "Menu (Esc)" : "Menu";

    /// <summary>A battle that is over cannot wait behind the menu, so there the button goes on to the result, just as Esc does.</summary>
    private void OpenMenuByMouse()
    {
        if (_battleView is { IsEnding: true } over)
        {
            over.Leave();
        }
        else
        {
            OpenMenu();
        }
    }
}
