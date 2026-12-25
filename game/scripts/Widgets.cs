using Godot;

namespace Covenant.Game;

/// <summary>The building blocks that all parts of the interface share.</summary>
internal static class Widgets
{
    private static readonly StringName HeadingType = "Heading";

    /// <summary>The kind of button that the Enter key presses. It has a thicker frame.</summary>
    public const string UsualButton = "UsualButton";

    /// <summary>All buttons with a look of their own.</summary>
    private static IEnumerable<string> KindsOfButtons => Enum.GetValues<ChoiceState>().Select(ChoiceButton.KindOf).Prepend(UsualButton);

    /// <summary>Explanations open on top of other text. In Godot's own look it shines through.</summary>
    public static void MakeExplanationsReadable()
    {
        StyleBoxFlat background = new() { BgColor = new Color(0.1f, 0.1f, 0.12f), BorderColor = new Color("a5854c") };
        background.SetContentMarginAll(10);
        background.SetBorderWidthAll(1);
        ThemeDB.GetDefaultTheme().SetBox("panel", "TooltipPanel", background);
    }

    /// <summary>Headings, and names on the map, are in a typeface of their own. Everything longer stays in the usual one, which is easier to read.</summary>
    public static void MakeHeadings()
    {
        Theme theme = ThemeDB.GetDefaultTheme();
        theme.SetTypeVariation(HeadingType, nameof(Label));
        Font font = GD.Load<Font>("res://fonts/Almendra-Bold.ttf");

        // It has fewer letters, and players name their own places.
        Godot.Collections.Array<Font> others = [ThemeDB.FallbackFont];
        font.Fallbacks = others;
        theme.SetFont("font", HeadingType, font);

        // See HandOver: nobody else keeps them.
        GC.KeepAlive(others);
        GC.KeepAlive(font);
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
        StyleBox usual = theme.GetStylebox("normal", nameof(Godot.Button));
        foreach (string type in (string[])[nameof(Godot.Button), nameof(OptionButton), nameof(CheckButton)])
        {
            FrameButtons(theme, type, theme.GetStylebox("normal", type), Vector2.Zero);
            theme.SetColor("font_pressed_color", type, Colors.White);
            theme.SetColor("font_hover_pressed_color", type, Colors.White);
            theme.SetColor("font_disabled_color", type, new Color("8b8f99"));
        }

        foreach (string kind in KindsOfButtons)
        {
            using StringName name = kind;
            theme.SetTypeVariation(name, nameof(Godot.Button));
            FrameButtons(theme, kind, usual, Vector2.Zero);
        }

        // The same for a line or a number to write, and for the bar of whatever takes a while.
        theme.SetBox("normal", nameof(LineEdit), Framed(theme.GetStylebox("normal", nameof(LineEdit)), "0c0d10", "6b7484"));
        theme.SetBox("background", nameof(ProgressBar), Framed(theme.GetStylebox("background", nameof(ProgressBar)), "0c0d10", "6b7484"));
        StyleBoxFlat fill = Framed(theme.GetStylebox("fill", nameof(ProgressBar)), Gilt.ToHtml(false), "00000000");
        fill.SetBorderWidthAll(3);
        theme.SetBox("fill", nameof(ProgressBar), fill);
    }

    /// <summary>The same buttons with more room around their text, for windows. Lists that open and switches stay as they are.</summary>
    public static Theme WideButtons()
    {
        Theme usual = ThemeDB.GetDefaultTheme();
        Theme theme = new();
        Vector2 wide = new(10, 3);
        foreach ((string type, Vector2 more) in ((string, Vector2)[])
            [(nameof(Godot.Button), wide), .. KindsOfButtons.Select(kind => (kind, wide)), (nameof(OptionButton), Vector2.Zero), (nameof(CheckButton), Vector2.Zero)])
        {
            FrameButtons(theme, type, usual.GetStylebox("normal", type), more);
        }

        return theme;
    }

    /// <param name="before">Says how much room there is around the text.</param>
    /// <param name="more">How much is added on each side, and above and below.</param>
    private static void FrameButtons(Theme theme, string type, StyleBox before, Vector2 more)
    {
        foreach ((string state, string fill, string frame) in ((string, string, string)[])
            [("normal", "343c4b", "a5854c"), ("hover", "4b5a73", "f3dfa8"), ("pressed", "2f6299", "ffffff"), ("hover_pressed", "3b78b8", "ffffff"), ("disabled", "1b1c20", "45403a")])
        {
            StyleBoxFlat box = Framed(before, fill, frame);
            foreach (Side side in Enum.GetValues<Side>())
            {
                box.SetContentMargin(side, before.GetMargin(side) + (side is Side.Left or Side.Right ? more.X : more.Y));
            }

            if (type == UsualButton)
            {
                box.SetBorderWidthAll(2);
                box.BorderColor = state == "normal" ? Gilt : box.BorderColor;
            }

            if (state is "normal" or "disabled")
            {
                foreach (ChoiceState choice in Enum.GetValues<ChoiceState>().Where(choice => type == ChoiceButton.KindOf(choice)))
                {
                    ChoiceButton.Paint(box, choice);
                }
            }

            theme.SetBox(state, type, box);
        }
    }

    /// <summary>A box with a fill and a frame, and as much room inside as another one has.</summary>
    private static StyleBoxFlat Framed(StyleBox before, string fill, string frame)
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

    public static PanelContainer Panel()
    {
        PanelContainer panel = new();
        panel.SetBox("panel", new PanelFrame());
        return panel;
    }

    public static Button Button(string text, Action pressed)
    {
        // Without focus, Space and Enter always reach the game instead of the last button used.
        Button button = new() { Text = text, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += pressed;
        return button;
    }

    /// <summary>A button that is only as high as a line of text, for a bar that shall not grow with it.</summary>
    public static Button LowButton(string text, Action pressed)
    {
        Button button = Button(text, pressed);
        foreach (string state in (string[])["normal", "hover", "pressed", "hover_pressed", "disabled"])
        {
            StyleBox box = (StyleBox)ThemeDB.GetDefaultTheme().GetStylebox(state, nameof(Godot.Button)).Duplicate();
            (box.ContentMarginTop, box.ContentMarginBottom) = (0, 0);
            button.SetBox(state, box);
        }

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

    /// <summary>How high the screen is, in the points in which text and buttons are measured. The larger they are, the fewer there are.</summary>
    public static float ScreenHeight => ((SceneTree)Engine.GetMainLoop()).Root.GetVisibleRect().Size.Y;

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

    /// <summary>Takes the pictures of people away from a part of the screen where there is not enough room for them.</summary>
    public static void RemovePortraits(Node within)
    {
        foreach (Portrait portrait in within.FindChildren("*", nameof(Control), recursive: true, owned: false).OfType<Portrait>())
        {
            portrait.Hide();
            if (portrait.GetParent() is Button button)
            {
                button.Icon = null;
            }
        }
    }

    /// <summary>Puts the picture of somebody at the left end of a button. An empty icon keeps the text away from it.</summary>
    /// <param name="isDark">For somebody who waits for something else.</param>
    private static void AddPortrait(Button button, Person person, bool isDark)
    {
        Vector2I size = person.IsLeader ? new(56, 64) : new(40, 48);
        button.SetIcon(Image.CreateEmpty(size.X, size.Y, useMipmaps: false, Image.Format.Rgba8));
        Portrait portrait = person.IsLeader ? new(person, largest: 0.7f) : new(person);
        button.AddChild(portrait);
        portrait.SetAnchorsPreset(Control.LayoutPreset.CenterLeft);
        const float Around = 4;
        (portrait.OffsetTop, portrait.OffsetBottom) = ((-size.Y / 2f) - Around, (size.Y / 2f) + Around);

        // Windows have more room around it. The button only knows that once it stands in one.
        button.Resized += () => portrait.OffsetRight = size.X + button.GetThemeStylebox("normal").GetMargin(Side.Left);
        portrait.Modulate = isDark ? new Color(0.62f, 0.62f, 0.66f, 0.55f) : Colors.White;
    }

    /// <summary>A button that stays down, for a choice between a few that are all in sight.</summary>
    public static Button Toggle(string text, Action pressed)
    {
        Button button = Button(text, pressed);
        button.ToggleMode = true;
        return button;
    }

    /// <summary>Something that is on or off, and shows which of them.</summary>
    /// <param name="about">Its explanation.</param>
    /// <param name="flip">The player has turned it on or off.</param>
    public static CheckButton Switch(string text, string about, Action flip)
    {
        CheckButton button = new() { Text = text, TooltipText = about, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += flip;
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
