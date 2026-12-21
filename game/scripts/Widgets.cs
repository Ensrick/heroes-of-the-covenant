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

    /// <param name="margin">Between the edge and what is inside.</param>
    public static StyleBoxFlat Background(int margin = 10)
    {
        StyleBoxFlat background = new() { BgColor = new Color(0.1f, 0.1f, 0.12f) };
        background.SetContentMarginAll(margin);
        return background;
    }

    /// <summary>A short text that can explain itself while the mouse rests on it.</summary>
    public static Label Hinted() => new() { MouseFilter = Control.MouseFilterEnum.Stop };

    public static Button Button(string text, Action pressed)
    {
        // Without focus, Space and Enter always reach the game instead of the last button used.
        Button button = new() { Text = text, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += pressed;
        return button;
    }

    /// <summary>A button that stays down, for a choice between a few that are all in sight.</summary>
    public static Button Toggle(string text, Action pressed)
    {
        Button button = Button(text, pressed);
        button.ToggleMode = true;
        StyleBoxFlat chosen = new() { BgColor = new Color(0.25f, 0.33f, 0.45f), BorderColor = Colors.LightSteelBlue };
        chosen.SetBorderWidthAll(1);
        chosen.SetCornerRadiusAll(3);
        chosen.SetContentMarginAll(4);
        button.AddThemeStyleboxOverride("pressed", chosen);
        button.AddThemeStyleboxOverride("hover_pressed", chosen);
        button.AddThemeColorOverride("font_pressed_color", Colors.White);
        return button;
    }

    /// <summary>One line to write in.</summary>
    public static LineEdit TextField(string text) => new() { Text = text, MaxLength = 40, SelectAllOnFocus = true, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };

    /// <summary>Several lines to write in. It grows with the text.</summary>
    public static TextEdit TextArea(string text) => new()
    {
        Text = text,
        WrapMode = TextEdit.LineWrappingMode.Boundary,
        ScrollFitContentHeight = true,
        CustomMinimumSize = new Vector2(0, 60),
    };

    /// <summary>A text of any length, for the body of a dialog.</summary>
    public static ScrollContainer LongText(string text) => Scroll(new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart });

    /// <summary>A whole number that can be written, or changed with two arrows. Read it with <see cref="NumberIn"/>.</summary>
    public static SpinBox NumberField(int number, int minimum, int maximum, int step = 1) =>
        new() { MinValue = minimum, MaxValue = maximum, CustomArrowStep = step, Rounded = true, Value = number, SelectAllOnFocus = true };

    public static int NumberIn(SpinBox field)
    {
        // What was written counts even when the player has not left the field yet.
        field.Apply();
        return (int)field.Value;
    }

    /// <summary>One of several things, in a list that opens.</summary>
    public static OptionButton Choice(IEnumerable<string> names, int chosen)
    {
        OptionButton choice = new() { FocusMode = Control.FocusModeEnum.None, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FitToLongestItem = false };
        foreach (string name in names)
        {
            choice.AddItem(name);
        }

        choice.Select(chosen);
        return choice;
    }

    /// <summary>Names on the left, and on the right what belongs to them.</summary>
    public static GridContainer Form(params (string Name, Control Field)[] rows)
    {
        GridContainer form = new() { Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        foreach ((string name, Control field) in rows)
        {
            form.AddChild(new Label { Text = name, SizeFlagsVertical = Control.SizeFlags.ShrinkBegin });
            field.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            form.AddChild(field);
        }

        return form;
    }

    /// <summary>Shows a part of something that is too high for the screen.</summary>
    public static ScrollContainer Scroll(Control content)
    {
        ScrollContainer scroll = new() { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        content.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        scroll.AddChild(content);
        return scroll;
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
