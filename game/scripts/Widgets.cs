using Godot;

namespace Covenant.Game;

/// <summary>The building blocks that all parts of the interface share.</summary>
internal static class Widgets
{
    public static PanelContainer Panel()
    {
        PanelContainer panel = new();
        StyleBoxFlat background = new() { BgColor = new Color(0.1f, 0.1f, 0.12f, 0.93f) };
        background.SetContentMarginAll(10);
        panel.AddThemeStyleboxOverride("panel", background);
        return panel;
    }

    public static Button Button(string text, Action pressed)
    {
        // Without focus, Space and Enter always reach the game instead of the last button used.
        Button button = new() { Text = text, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += pressed;
        return button;
    }
}
