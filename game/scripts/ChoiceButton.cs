using Godot;

namespace Covenant.Game;

/// <summary>What a choice means for the player right now, which shows in its colours.</summary>
public enum ChoiceState
{
    /// <summary>A click does it.</summary>
    Now,

    /// <summary>Not in this turn, or not with so little gold.</summary>
    NotNow,

    /// <summary>Something else has to be built first.</summary>
    Locked,

    /// <summary>It is done already.</summary>
    Done,
}

/// <summary>
/// The button of a <see cref="Choice"/>. Its first line is a name, the second the price or what is missing, and the others say
/// more in small words. Each has a colour of its own, so the text is drawn here. It stands beside the picture if there is one,
/// and in a list, where it begins on the left, beside a check mark.
/// </summary>
internal sealed partial class ChoiceButton : Button
{
    private const int SmallText = 14;

    /// <summary>For lines that need more room than there is.</summary>
    private const int SmallestText = 12;

    /// <summary>In a list, the check mark of what is done has a column of its own.</summary>
    private const int RoomForMark = 24;
    private static readonly Color Clear = new(0, 0, 0, 0);

    private readonly Choice _choice;
    private bool _isLit;
    private bool _isSqueezed;

    public ChoiceButton(Choice choice, Action pressed)
    {
        _choice = choice;
        Text = choice.Text;
        TooltipText = choice.Hint;
        Disabled = choice.Pressed is null;

        // Without focus, Space and Enter always reach the game instead of the last button used.
        FocusMode = FocusModeEnum.None;
        Pressed += pressed;
        if (choice.State is not { } state)
        {
            return;
        }

        Dress(this, state);
        if (IsLink)
        {
            MouseDefaultCursorShape = CursorShape.PointingHand;
        }

        if (state == ChoiceState.Done)
        {
            Sign done = new(SignShape.Done);
            AddChild(done);
            done.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterLeft, LayoutPresetMode.Minsize);
            done.OffsetLeft = 8;
            (done.OffsetTop, done.OffsetBottom) = (-done.CustomMinimumSize.Y / 2, done.CustomMinimumSize.Y / 2);
        }
    }

    /// <summary>What a click means now, or null for a step in a menu.</summary>
    public ChoiceState? State => _choice.State;

    /// <summary>Whether a click leads to what is missing. The second line says what that is, and has a line below it like every link.</summary>
    private bool IsLink => _choice is { State: ChoiceState.Locked, Pressed: not null, IsOnlyChosen: false };

    /// <summary>Whether the mouse is on what this button is about, somewhere else on the screen, or whether that is on show there.</summary>
    public bool IsLit
    {
        get => _isLit;
        set
        {
            _isLit = value;
            QueueRedraw();
        }
    }

    /// <summary>How wide it has to be at least, so that every line fits. A button that clips its text does not know that by itself.</summary>
    public float LeastWidth
    {
        get
        {
            Font font = GetThemeFont("font");
            StyleBox ground = GetThemeStylebox("normal");
            return MathF.Ceiling(LeftOf(ground) + ground.GetMargin(Side.Right) + Text.Split('\n').Select((line, number) => WidthOf(font, line, SizesOf(number).Least)).Max());
        }
    }

    /// <summary>Lets the name and the price get as small as the other lines, for where not even the words have enough room. It only takes the width that they need then.</summary>
    public void Squeeze()
    {
        if (State is null)
        {
            // The engine writes this one, and would cut the text off.
            return;
        }

        (_isSqueezed, ClipText) = (true, true);
        CustomMinimumSize = new Vector2(LeastWidth, 0);
        QueueRedraw();
    }

    /// <summary>Of a price that is higher than what the player has.</summary>
    public static Color TooDear { get; } = new("ff8a70");

    /// <summary>Gives a button the box of a state. The engine no longer shows its text, because every line has a colour of its own.</summary>
    public static void Dress(Button button, ChoiceState state)
    {
        button.ThemeTypeVariation = KindOf(state);
        foreach (string color in (string[])["font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color", "font_disabled_color"])
        {
            button.AddThemeColorOverride(color, Clear);
        }
    }

    /// <summary>The colours of the name, of the price or whatever is missing, and of everything else. What has to wait can still be read well.</summary>
    public static (Color Name, Color Second, Color Others) ColorsOf(ChoiceState state) => state switch
    {
        ChoiceState.Now => (Colors.White, Widgets.Gilt, new Color("c6cbd6")),
        ChoiceState.NotNow => (new Color("dadde3"), new Color("bdb193"), new Color("aeb3bd")),
        ChoiceState.Done => (new Color("e8f0e2"), new Color("a5c896"), new Color("a5c896")),
        _ => (new Color("a9adb7"), new Color("aba07f"), new Color("979ba5")),
    };

    /// <summary>The kind of button that a theme knows for each state. See <see cref="Paint"/>.</summary>
    public static string KindOf(ChoiceState state) => $"Choice{state}";

    /// <summary>Gives a box around a button the colours of a state, and leaves the room inside of it as it is.</summary>
    public static void Paint(StyleBoxFlat box, ChoiceState state)
    {
        (string fill, string frame, int width) = state switch
        {
            ChoiceState.Now => ("38445a", "dcbb74", 2),
            ChoiceState.NotNow => ("282d38", "6a5e48", 1),
            ChoiceState.Done => ("2a3a30", "6d8f66", 1),
            _ => ("1b1c20", "3d3a37", 1),
        };
        (box.BgColor, box.BorderColor) = (new Color(fill), new Color(frame));
        box.SetBorderWidthAll(width);
    }

    public override void _Draw()
    {
        if (_choice.State is not { } state)
        {
            // The engine writes the text, like that of every other button.
            return;
        }

        (Color name, Color second, Color rest) = ColorsOf(state);
        if (_choice.IsTooDear)
        {
            second = TooDear;
        }

        Font font = GetThemeFont("font");
        StyleBox ground = GetThemeStylebox("normal");
        float left = LeftOf(ground);
        float room = Size.X - left - ground.GetMargin(Side.Right);
        (string Text, int Size, Color Color)[] written = [.. Text.Split('\n').Select((line, number) => (line, SizeOf(line, number), number == 0 ? name : number == 1 ? second : rest))];
        float top = (Size.Y - written.Sum(line => font.GetHeight(line.Size))) / 2;
        HorizontalAlignment side = Icon is null && Alignment == HorizontalAlignment.Center ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        foreach ((int number, (string line, int size, Color color)) in written.Index())
        {
            // What stands on the left needs no limit, and one that is a hair too small would cost the last letter.
            DrawString(font, new Vector2(left, top + font.GetAscent(size)), line, side, side == HorizontalAlignment.Left ? -1 : room, size, color);
            if (IsLink && number == 1)
            {
                float width = WidthOf(font, line, size);
                Vector2 begin = new Vector2(side == HorizontalAlignment.Left ? left : left + ((room - width) / 2), top + font.GetAscent(size) + 2.5f).Round();
                DrawLine(begin, begin + new Vector2(width, 0), color with { A = 0.6f }, 1);
            }

            top += font.GetHeight(size);
        }

        if (IsLit)
        {
            DrawRect(new Rect2(Vector2.One, Size - (2 * Vector2.One)), Colors.White, filled: false, width: 2);
        }

        // The largest that fits.
        int SizeOf(string line, int number)
        {
            (int least, int size) = SizesOf(number);
            while (size > least && WidthOf(font, line, size) > room)
            {
                size--;
            }

            return size;
        }
    }

    private static float WidthOf(Font font, string line, int size) => font.GetStringSize(line, fontSize: size).X;

    /// <summary>Where the text begins: beside the picture or the check mark, if there is room for one.</summary>
    private float LeftOf(StyleBox ground) =>
        ground.GetMargin(Side.Left) + (Icon is not null ? Icon.GetWidth() + GetThemeConstant("h_separation") : Alignment == HorizontalAlignment.Left ? RoomForMark : 0);

    /// <summary>How small and how large a line can be written.</summary>
    private (int Least, int Most) SizesOf(int line)
    {
        int usual = GetThemeFontSize("font_size");
        return line >= 2 ? (Math.Min(usual, SmallestText), Math.Min(usual, SmallText)) : (_isSqueezed ? Math.Min(usual, SmallText) : usual, usual);
    }

}
