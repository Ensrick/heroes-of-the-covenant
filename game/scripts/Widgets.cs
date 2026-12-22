using Godot;

namespace Covenant.Game;

/// <summary>The building blocks that all parts of the interface share.</summary>
internal static class Widgets
{
    private const string HeadingType = "Heading";

    /// <summary>Explanations open on top of other text. In Godot's own look it shines through.</summary>
    public static void MakeExplanationsReadable()
    {
        StyleBoxFlat background = new() { BgColor = new Color(0.1f, 0.1f, 0.12f), BorderColor = new Color("a5854c") };
        background.SetContentMarginAll(10);
        background.SetBorderWidthAll(1);
        ThemeDB.GetDefaultTheme().SetStylebox("panel", "TooltipPanel", background);
    }

    /// <summary>Headings, and names on the map, are in a typeface of their own. Everything longer stays in the usual one, which is easier to read.</summary>
    public static void MakeHeadings()
    {
        Theme theme = ThemeDB.GetDefaultTheme();
        theme.SetTypeVariation(HeadingType, nameof(Label));
        Font font = GD.Load<Font>("res://fonts/Almendra-Bold.ttf");

        // It has fewer letters, and players name their own places.
        font.Fallbacks = [ThemeDB.FallbackFont];
        theme.SetFont("font", HeadingType, font);
        theme.SetColor("font_color", HeadingType, Gilt);
    }

    /// <summary>The colour of headings, and of whatever else should catch the eye in a text.</summary>
    public static Color Gilt { get; } = new("eed79c");

    public static Font HeadingFont => ThemeDB.GetDefaultTheme().GetFont("font", HeadingType);

    public static Label Heading(int size, string text = "")
    {
        Label heading = new() { Text = text, ThemeTypeVariation = HeadingType };
        heading.AddThemeFontSizeOverride("font_size", size);
        return heading;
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
                [("normal", "343c4b", "a5854c"), ("hover", "4b5a73", "f3dfa8"), ("pressed", "2f6299", "ffffff"), ("hover_pressed", "3b78b8", "ffffff"), ("disabled", "1b1c20", "45403a")])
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
        panel.AddThemeStyleboxOverride("panel", new PanelFrame());
        return panel;
    }

    public static Button Button(string text, Action pressed)
    {
        // Without focus, Space and Enter always reach the game instead of the last button used.
        Button button = new() { Text = text, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += pressed;
        return button;
    }

    /// <summary>Something that the player can do. Its colours say whether that is possible now.</summary>
    /// <param name="choose">Gets what the button does when it is pressed.</param>
    public static ChoiceButton Button(Choice choice, Action<Action> choose)
    {
        ChoiceButton button = new(choice, () => choose(choice.Pressed!));
        if (choice.Person is { } person)
        {
            AddPortrait(button, person, isDark: choice.State == ChoiceState.Locked);
        }

        return button;
    }

    /// <summary>A text whose lines break after about so many letters, for explanations. The engine never breaks them.</summary>
    public static string Wrapped(string text, int letters = 60) => string.Join('\n', text.Split('\n').SelectMany(line => Lines(line, letters)));

    private static IEnumerable<string> Lines(string line, int letters)
    {
        string rest = line;
        while (rest.Length > letters && rest.LastIndexOf(' ', letters) is > 0 and int space)
        {
            yield return rest[..space];
            rest = rest[(space + 1)..];
        }

        yield return rest;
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
    /// <param name="isDark">For somebody who waits for something else.</param>
    private static void AddPortrait(Button button, Person person, bool isDark)
    {
        Vector2I size = new(40, 48);
        button.Icon = ImageTexture.CreateFromImage(Image.CreateEmpty(size.X, size.Y, useMipmaps: false, Image.Format.Rgba8));
        Portrait portrait = new(person);
        button.AddChild(portrait);
        portrait.SetAnchorsPreset(Control.LayoutPreset.CenterLeft);
        const float Around = 4;
        (portrait.OffsetTop, portrait.OffsetBottom) = ((-size.Y / 2f) - Around, (size.Y / 2f) + Around);
        portrait.OffsetRight = size.X + button.GetThemeStylebox("normal").GetMargin(Side.Left);
        portrait.Modulate = isDark ? new Color(0.62f, 0.62f, 0.66f, 0.55f) : Colors.White;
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
    public static SpinBox NumberField(int number, int minimum, int maximum, int step = 1)
    {
        SpinBox field = new() { MinValue = minimum, MaxValue = maximum, CustomArrowStep = step, Rounded = true, Value = number, SelectAllOnFocus = true };

        // The wheel moves what is around the field. While somebody writes in it, it would change the number instead.
        field.GuiInput += input =>
        {
            if (input is InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown })
            {
                field.GetLineEdit().ReleaseFocus();
            }
        };
        return field;
    }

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
}
