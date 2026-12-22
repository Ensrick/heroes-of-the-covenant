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

    /// <summary>
    /// Buttons have a fill and a frame that show on our panels and on any ground, brighter under the mouse, blue while they are
    /// down, and dark when they cannot be used. Godot's own ones hardly show. The room around their text stays the same.
    /// </summary>
    public static void MakeButtonsStandOut()
    {
        Theme theme = ThemeDB.GetDefaultTheme();
        foreach (string type in (string[])[nameof(Godot.Button), nameof(OptionButton), nameof(CheckButton)])
        {
            StyleBox before = theme.GetStylebox("normal", type);
            foreach ((string state, string fill, string frame) in ((string, string, string)[])
                [("normal", "343c4b", "8793a8"), ("hover", "4b5a73", "dfe7f3"), ("pressed", "2f6299", "ffffff"), ("hover_pressed", "3b78b8", "ffffff"), ("disabled", "1b1c20", "3f434c")])
            {
                theme.SetStylebox(state, type, Framed(before, fill, frame));
            }

            theme.SetColor("font_pressed_color", type, Colors.White);
            theme.SetColor("font_hover_pressed_color", type, Colors.White);
            theme.SetColor("font_disabled_color", type, new Color("8b8f99"));
        }

        // The same for a line or a number to write.
        theme.SetStylebox("normal", nameof(LineEdit), Framed(theme.GetStylebox("normal", nameof(LineEdit)), "0c0d10", "6b7484"));

        static StyleBoxFlat Framed(StyleBox before, string fill, string frame)
        {
            StyleBoxFlat box = new() { BgColor = new Color(fill), BorderColor = new Color(frame) };
            box.SetBorderWidthAll(1);
            box.SetCornerRadiusAll(3);
            foreach (Side side in Enum.GetValues<Side>())
            {
                box.SetContentMargin(side, before.GetMargin(side));
            }

            return box;
        }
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

    /// <summary>Something that the player can do. It is dimmed when that is not possible now.</summary>
    /// <param name="choose">Gets what the button does when it is pressed.</param>
    public static Button Button(Choice choice, Action<Action> choose)
    {
        Button button = Button(choice.Text, () => choose(choice.Pressed!));
        button.Disabled = choice.Pressed is null;
        button.TooltipText = choice.Hint;
        if (choice.Person is { } person)
        {
            AddPortrait(button, person);
        }

        return button;
    }

    /// <summary>Takes the pictures from all buttons in a part of the screen, where there is not enough room for them.</summary>
    public static void RemovePortraits(Node within)
    {
        foreach (Button button in within.FindChildren("*", nameof(Godot.Button), recursive: true, owned: false).OfType<Button>())
        {
            foreach (Portrait portrait in button.GetChildren().OfType<Portrait>())
            {
                button.Icon = null;
                portrait.Hide();
            }
        }
    }

    /// <summary>Puts the picture of somebody at the left end of a button. An empty icon keeps the text away from it.</summary>
    private static void AddPortrait(Button button, Person person)
    {
        Vector2I size = new(40, 48);
        button.Icon = ImageTexture.CreateFromImage(Image.CreateEmpty(size.X, size.Y, useMipmaps: false, Image.Format.Rgba8));
        Portrait portrait = new(person);
        button.AddChild(portrait);
        portrait.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.LeftWide);
        portrait.OffsetRight = size.X + button.GetThemeStylebox("normal").GetMargin(Side.Left);
        portrait.Modulate = button.Disabled ? new Color(0.62f, 0.62f, 0.66f, 0.55f) : Colors.White;
    }

    /// <summary>A button that stays down, for a choice between a few that are all in sight.</summary>
    public static Button Toggle(string text, Action pressed)
    {
        Button button = Button(text, pressed);
        button.ToggleMode = true;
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
