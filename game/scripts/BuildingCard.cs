using Godot;

namespace Covenant.Game;

/// <summary>
/// The card of a building in the list of a town. Its name and price stand in one line if there is room, and what it waits for
/// below them. Then a few small words say what it does. On the left is whom it brings, or a sign of what it gives. The second half
/// of a double click does nothing: the first one can have put this card there, and nobody has read yet what it costs.
/// </summary>
internal sealed partial class BuildingCard : Button
{
    private const int StateText = 14;
    private const int SmallText = 13;

    /// <summary>A little apart from what stands above it.</summary>
    private const int BeforeEffects = 1;
    private const float SignScale = 1.7f;
    private const int Between = 6;

    /// <summary>With less room between them, a name and a price would read like one text.</summary>
    private const int BeforePrice = 10;
    private static readonly Vector2 PictureSize = new(42, 50);
    private static readonly Color InTheDark = new(0.75f, 0.75f, 0.8f, 0.65f);

    private readonly ChoiceState _state;
    private readonly bool _isTooDear;
    private readonly string _about;
    private readonly IReadOnlyList<string> _effects;
    private readonly Control? _picture;
    private readonly Sign? _done;
    private bool _isLit;

    /// <summary>How much of the light of <see cref="Flash"/> is left, from 0 to 1.</summary>
    private float _glow;

    /// <param name="choice">The text is only the name.</param>
    /// <param name="state">What it costs, that it stands, or what it waits for.</param>
    /// <param name="effects">What it does, the most important first.</param>
    /// <param name="sign">What it gives, if nobody comes with it.</param>
    public BuildingCard(Choice choice, string state, IReadOnlyList<string> effects, SignShape? sign, Action pressed)
    {
        _state = choice.State!.Value;
        _isTooDear = choice.IsTooDear;
        _about = state;
        _effects = effects;
        Text = choice.Text;
        TooltipText = choice.Hint;
        Disabled = choice.Pressed is null;
        ClipText = true;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;

        // Without focus, Space and Enter always reach the game instead of the last button used.
        FocusMode = FocusModeEnum.None;
        Pressed += pressed;
        ChoiceButton.Dress(this, _state);
        if (IsLink)
        {
            MouseDefaultCursorShape = CursorShape.PointingHand;
        }

        _picture = choice.Person is { } person ? new Portrait(person) : sign is { } shape ? new Sign(shape) { Scale = new Vector2(SignScale, SignScale) } : null;
        if (_picture is not null)
        {
            AddChild(_picture);
            _picture.Modulate = _state == ChoiceState.Locked ? InTheDark : Colors.White;
        }

        if (_state == ChoiceState.Done)
        {
            _done = new Sign(SignShape.Done);
            AddChild(_done);
        }

        Resized += Arrange;
    }

    /// <summary>Whether something else has to be built first. A click leads there, so what it is has a line below it like every link.</summary>
    public bool IsLink => _state == ChoiceState.Locked;

    /// <summary>Everything below the name, one line each.</summary>
    public string Words => string.Join('\n', _effects.Prepend(_about));

    /// <summary>The lines as they are drawn, from top to bottom. A long one goes on in the next.</summary>
    internal IReadOnlyList<string> Written => [.. Lines(GetThemeFont("font")).Select(line => line.Text)];

    /// <summary>Whether the mouse is on the plot of this building in the picture.</summary>
    public bool IsLit
    {
        get => _isLit;
        set
        {
            _isLit = value;
            QueueRedraw();
        }
    }

    /// <summary>Whether it still catches the eye.</summary>
    public bool IsFlashing => _glow > 0;

    /// <summary>Catches the eye for a few seconds, for somebody who was led here from somewhere else on the screen.</summary>
    public void Flash()
    {
        const double Stays = 2.5;
        const double Fades = 1;
        Glow(1);
        Tween light = CreateTween();
        light.TweenInterval(Stays);
        light.TweenMethod(Callable.From<float>(Glow), 1f, 0f, Fades);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { DoubleClick: true })
        {
            AcceptEvent();
        }
    }

    private void Glow(float glow)
    {
        _glow = glow;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (IsFlashing)
        {
            Rect2 card = new(Vector2.Zero, Size);
            DrawRect(card, Widgets.Gilt with { A = 0.22f * _glow });
            DrawRect(card.Grow(-1.5f), Widgets.Gilt with { A = _glow }, filled: false, width: 3);
        }

        Font font = GetThemeFont("font");
        (Color name, Color second, Color rest) = ChoiceButton.ColorsOf(_state);
        foreach ((string text, int size, Vector2 at, int part) in Lines(font))
        {
            Color color = part switch { 0 => name, 1 => _isTooDear ? ChoiceButton.TooDear : second, _ => rest };
            DrawString(font, at + new Vector2(0, font.GetAscent(size)), text, HorizontalAlignment.Left, -1, size, color);
            if (IsLink && part == 1)
            {
                Vector2 begin = (at + new Vector2(0, font.GetAscent(size) + 2.5f)).Round();
                DrawLine(begin, begin + new Vector2(WidthOf(font, text, size), 0), color with { A = 0.6f }, 1);
            }
        }

        if (IsLit)
        {
            DrawRect(new Rect2(Vector2.One, Size - (2 * Vector2.One)), Colors.White, filled: false, width: 2);
        }
    }

    /// <summary>How much room the words need depends on how wide the card is, because long ones go on in the next line.</summary>
    private void Arrange()
    {
        if (Size.X <= 0)
        {
            return;
        }

        Font font = GetThemeFont("font");
        StyleBox ground = GetThemeStylebox("normal");
        float around = ground.GetMargin(Side.Top) + ground.GetMargin(Side.Bottom);
        CustomMinimumSize = new Vector2(0, MathF.Ceiling(Math.Max(PictureSize.Y, around + HeightOf(font))));
        if (_picture is Portrait)
        {
            (_picture.Position, _picture.Size) = (new Vector2(3, (Size.Y - PictureSize.Y) / 2), PictureSize);
        }
        else if (_picture is not null)
        {
            _picture.Position = new Vector2(3, Size.Y / 2) + ((new Vector2(PictureSize.X, 0) - (SignScale * _picture.CustomMinimumSize)) / 2);
        }

        if (_done is not null)
        {
            // At the end of the line of the name, before the word if that stands there too.
            float word = IsBesideName(font) ? WidthOf(font, _about, StateText) + 3 : 0;
            _done.Position = new Vector2(
                Size.X - ground.GetMargin(Side.Right) - word - _done.CustomMinimumSize.X,
                TopOf(font) + ((font.GetHeight(GetThemeFontSize("font_size")) - _done.CustomMinimumSize.Y) / 2));
        }

        QueueRedraw();
    }

    /// <summary>Everything that is written, with its size and its upper left corner. The parts are the name, the state, and the rest.</summary>
    private IEnumerable<(string Text, int Size, Vector2 At, int Part)> Lines(Font font)
    {
        int usual = GetThemeFontSize("font_size");
        (float left, float right, float top) = (LeftOf(), Size.X - GetThemeStylebox("normal").GetMargin(Side.Right), TopOf(font));
        yield return (Text, usual, new Vector2(left, top), 0);
        if (IsBesideName(font))
        {
            // Both stand on the same line, although one is written smaller.
            yield return (_about, StateText, new Vector2(right - WidthOf(font, _about, StateText), top + font.GetAscent(usual) - font.GetAscent(StateText)), 1);
            top += font.GetHeight(usual);
        }
        else
        {
            top += font.GetHeight(usual);
            foreach (string line in Broken(font, _about, StateText, RoomForWords()))
            {
                yield return (line, StateText, new Vector2(left, top), 1);
                top += font.GetHeight(StateText);
            }
        }

        top += BeforeEffects;
        foreach (string line in _effects.SelectMany(effect => Broken(font, effect, SmallText, RoomForWords())))
        {
            yield return (line, SmallText, new Vector2(left, top), 2);
            top += font.GetHeight(SmallText);
        }
    }

    private static float LeftOf() => PictureSize.X + Between;

    /// <summary>The words stand in the middle of the card.</summary>
    private float TopOf(Font font) => MathF.Round((Size.Y - HeightOf(font)) / 2);

    private float HeightOf(Font font)
    {
        float room = RoomForWords();
        return font.GetHeight(GetThemeFontSize("font_size")) + (IsBesideName(font) ? 0 : Broken(font, _about, StateText, room).Count() * font.GetHeight(StateText))
            + BeforeEffects + (_effects.Sum(effect => Broken(font, effect, SmallText, room).Count()) * font.GetHeight(SmallText));
    }

    private float RoomForWords() => Size.X - GetThemeStylebox("normal").GetMargin(Side.Right) - LeftOf();

    /// <summary>Whether the price has room beside the name. What something waits for is a name too, and always stands below.</summary>
    private bool IsBesideName(Font font)
    {
        float mark = _done is null ? 0 : _done.CustomMinimumSize.X + 3;
        return _state != ChoiceState.Locked
            && WidthOf(font, Text, GetThemeFontSize("font_size")) + BeforePrice + mark + WidthOf(font, _about, StateText) <= RoomForWords();
    }

    /// <summary>A line goes on in the next one where its last word does not fit any more.</summary>
    private static IEnumerable<string> Broken(Font font, string text, int size, float room)
    {
        string line = string.Empty;
        foreach (string word in text.Split(' '))
        {
            string longer = line.Length == 0 ? word : $"{line} {word}";
            if (line.Length > 0 && WidthOf(font, longer, size) > room)
            {
                yield return line;
                line = word;
            }
            else
            {
                line = longer;
            }
        }

        yield return line;
    }

    private static float WidthOf(Font font, string line, int size) => font.GetStringSize(line, fontSize: size).X;
}
