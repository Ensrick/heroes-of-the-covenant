using Godot;

namespace Covenant.Game;

/// <summary>The building blocks that all parts of the interface share.</summary>
internal static class Widgets
{
    /// <summary>Explanations open on top of other text. In Godot's own look it shines through.</summary>
    public static void MakeExplanationsReadable()
    {
        StyleBoxFlat background = Background();
        background.SetBorderWidthAll(1);
        background.BorderColor = Colors.DarkGray;
        ThemeDB.GetDefaultTheme().SetStylebox("panel", "TooltipPanel", background);
    }

    public static PanelContainer Panel()
    {
        PanelContainer panel = new();
        panel.AddThemeStyleboxOverride("panel", Background());
        return panel;
    }

    private static StyleBoxFlat Background()
    {
        StyleBoxFlat background = new() { BgColor = new Color(0.1f, 0.1f, 0.12f) };
        background.SetContentMarginAll(10);
        return background;
    }

    public static Button Button(string text, Action pressed)
    {
        // Without focus, Space and Enter always reach the game instead of the last button used.
        Button button = new() { Text = text, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += pressed;
        return button;
    }

    /// <summary>One line with a box to tick. It has no border, so that many of them fit below each other.</summary>
    public static CheckBox CheckBox(Action<bool> toggled)
    {
        CheckBox box = new() { FocusMode = Control.FocusModeEnum.None };
        foreach (string state in (string[])["normal", "hover", "pressed", "hover_pressed"])
        {
            box.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        }

        // Godot's own empty box is almost black, which does not show on our panels.
        Image frame = Image.CreateEmpty(16, 16, useMipmaps: false, Image.Format.Rgba8);
        frame.FillRect(new Rect2I(1, 1, 14, 14), Colors.DarkGray);
        frame.FillRect(new Rect2I(2, 2, 12, 12), Colors.Black);
        box.AddThemeIconOverride("unchecked", ImageTexture.CreateFromImage(frame));
        box.AddThemeColorOverride("font_color", Colors.DarkGray);
        box.Toggled += isOn => toggled(isOn);
        return box;
    }
}
