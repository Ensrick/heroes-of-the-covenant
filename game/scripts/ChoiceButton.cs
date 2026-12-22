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
/// The button of a <see cref="Choice"/>. Its first line is a name, the second the price or what is missing, and the others are
/// about the price too. Each has a colour of its own, so the text is drawn here. It stands beside the picture if there is one,
/// and in a list, where it begins on the left, beside a check mark.
/// </summary>
internal sealed partial class ChoiceButton : Button
{
    private const int SmallText = 14;

    /// <summary>In a list, the check mark of what is done has a column of its own.</summary>
    private const int RoomForMark = 24;
    private static readonly Color TooDear = new("ff8a70");
    private static readonly Color Clear = new(0, 0, 0, 0);
    private static readonly Dictionary<ChoiceState, StyleBoxFlat> Grounds = new()
    {
        [ChoiceState.Now] = Ground("38445a", "dcbb74", 2),
        [ChoiceState.NotNow] = Ground("282d38", "6a5e48", 1),
        [ChoiceState.Locked] = Ground("1b1c20", "3d3a37", 1),
        [ChoiceState.Done] = Ground("2a3a30", "6d8f66", 1),
    };

    private readonly Choice _choice;
    private bool _isLit;

    public ChoiceButton(Choice choice, Action pressed)
    {
        _choice = choice;
        Text = choice.Text;
        TooltipText = choice.Hint;
        Disabled = choice.Pressed is null;

        // Without focus, Space and Enter always reach the game instead of the last button used.
        FocusMode = FocusModeEnum.None;
        Pressed += pressed;
        foreach (string color in (string[])["font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color", "font_disabled_color"])
        {
            AddThemeColorOverride(color, Clear);
        }

        AddThemeStyleboxOverride(Disabled ? "disabled" : "normal", Grounds[choice.State]);
        if (choice.State == ChoiceState.Done)
        {
            Sign done = new(SignShape.Done);
            AddChild(done);
            done.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterLeft, LayoutPresetMode.Minsize);
            done.OffsetLeft = 8;
            (done.OffsetTop, done.OffsetBottom) = (-done.CustomMinimumSize.Y / 2, done.CustomMinimumSize.Y / 2);
        }
    }

    /// <summary>What a click means now.</summary>
    public ChoiceState State => _choice.State;

    /// <summary>Whether the mouse is on what this button is about, somewhere else on the screen.</summary>
    public bool IsLit
    {
        get => _isLit;
        set
        {
            _isLit = value;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        (Color name, Color second, Color rest) = _choice.State switch
        {
            ChoiceState.Now => (Colors.White, Widgets.Gilt, new Color("c6cbd6")),
            ChoiceState.NotNow => (new Color("dadde3"), new Color("bdb193"), new Color("9ea3ad")),
            ChoiceState.Done => (new Color("e8f0e2"), new Color("a5c896"), new Color("a5c896")),
            _ => (new Color("90949e"), new Color("94896f"), new Color("80838b")),
        };
        if (_choice.IsTooDear)
        {
            second = TooDear;
        }

        Font font = GetThemeFont("font");
        int usual = GetThemeFontSize("font_size");
        string[] lines = Text.Split('\n');
        (string Text, int Size, Color Color)[] written = [.. lines.Select((line, number) => (line, number < 2 ? usual : Math.Min(usual, SmallText), number == 0 ? name : number == 1 ? second : rest))];
        StyleBox ground = GetThemeStylebox("normal");
        float left = ground.GetMargin(Side.Left) + (Icon is not null ? Icon.GetWidth() + GetThemeConstant("h_separation") : Alignment == HorizontalAlignment.Left ? RoomForMark : 0);
        float room = Size.X - left - ground.GetMargin(Side.Right);
        float top = (Size.Y - written.Sum(line => font.GetHeight(line.Size))) / 2;
        HorizontalAlignment side = Icon is null && Alignment == HorizontalAlignment.Center ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        foreach ((string line, int size, Color color) in written)
        {
            // What stands on the left needs no limit, and one that is a hair too small would cost the last letter.
            DrawString(font, new Vector2(left, top + font.GetAscent(size)), line, side, side == HorizontalAlignment.Left ? -1 : room, size, color);
            top += font.GetHeight(size);
        }

        if (IsLit)
        {
            DrawRect(new Rect2(Vector2.One, Size - (2 * Vector2.One)), Colors.White, filled: false, width: 2);
        }
    }

    private static StyleBoxFlat Ground(string fill, string frame, int width)
    {
        StyleBoxFlat ground = new() { BgColor = new Color(fill), BorderColor = new Color(frame) };
        ground.SetBorderWidthAll(width);
        ground.SetCornerRadiusAll(3);

        // As much room around the text as every button has.
        StyleBox usual = ThemeDB.GetDefaultTheme().GetStylebox("normal", nameof(Button));
        foreach (Side side in Enum.GetValues<Side>())
        {
            ground.SetContentMargin(side, usual.GetMargin(side));
        }

        return ground;
    }
}
