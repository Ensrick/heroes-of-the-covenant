using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>What a card shows of a squad.</summary>
/// <param name="Figures">How many are left, or 0 for somebody who is always alone.</param>
/// <param name="Health">From 0 to 1. Whoever has none left has fallen.</param>
/// <param name="Mana">From 0 to 1, or null for whoever has none.</param>
/// <param name="CanLearn">Whether it is a champion whom the player can teach something now.</param>
/// <param name="IsInjured">Whether all of it has gone down in a battle, and it lives if its side wins.</param>
/// <param name="IsDead">Whether nobody of it comes back. Whoever is lost can also have left the field, so the card only says it of those of whom it is known.</param>
internal readonly record struct SquadState(
    Person Person, int Level, int Figures, float Health, float? Mana, bool IsLord, bool CanLearn = false, bool IsInjured = false, bool IsDead = false);

/// <summary>
/// A squad: what it looks like, how many figures it has left and how well they are. In an army it stays down while the squad
/// marches with the others, and a click leaves it behind or takes it along.
/// </summary>
/// <param name="isChoice">Whether a click changes anything.</param>
/// <param name="isLarge">Whether there is room for the larger size.</param>
internal sealed partial class SquadCard : Button
{
    private const int FontSize = 13;
    private const float Inset = 4;

    /// <summary>So much of a bar can be seen at a glance.</summary>
    private const float LeastFilled = 3;
    private static readonly Color Gold = new("f2c94c");
    private static readonly Color Silver = new("dfe6ee");
    private static readonly Color ManaColor = new("5b8def");

    /// <summary>The same blue, but light enough for small digits on a dark card.</summary>
    private static readonly Color Consecrated = ManaColor.Lightened(0.45f);
    private static readonly Vector2[] Crown = [new(-7, 0), new(-8.5f, -8), new(-3.5f, -4), new(0, -10), new(3.5f, -4), new(8.5f, -8), new(7, 0)];
    private readonly PortraitPainter _painter = new();
    private SquadState _squad;
    private (float Left, float Right) _covered;

    private readonly bool _isChoice;
    private readonly bool _isLarge;

    public SquadCard(bool isChoice, bool isLarge)
    {
        (_isChoice, _isLarge) = (isChoice, isLarge);
        ToggleMode = isChoice;
        Disabled = !isChoice;
        FocusMode = FocusModeEnum.None;

        // Spears are longer than whoever holds them.
        ClipContents = true;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        CustomMinimumSize = isLarge ? new Vector2(52, 72) : new Vector2(40, 54);
        foreach ((string state, string fill, string frame) in ((string, string, string)[])
            [("normal", "17181c", "45403a"), ("hover", "2a2f39", "a5854c"), ("pressed", "343c4b", "a5854c"), ("hover_pressed", "4b5a73", "f3dfa8"), ("disabled", "262b35", "5f5138")])
        {
            StyleBoxFlat box = new() { BgColor = new Color(fill), BorderColor = new Color(frame) };
            box.SetBorderWidthAll(1);
            box.SetCornerRadiusAll(3);
            this.SetBox(state, box);
        }

        GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click && Learn is { } learn && _squad.CanLearn && Plus.HasPoint(click.Position))
            {
                AcceptEvent();
                learn();
            }
        };
    }

    /// <summary>What a click on the plus does, which shows while <see cref="SquadState.CanLearn"/>. Everywhere else the card stays what it is.</summary>
    public Action? Learn { get; init; }

    /// <summary>Where the plus is, with a little around it, so that nobody has to aim.</summary>
    public Rect2 Plus => new Rect2(PlusAt, Vector2.Zero).Grow(13);

    /// <summary>Whether letters and signs become larger together with the card.</summary>
    public bool IsGrowing { get; init; }

    /// <summary>Whether it stays bright when it is not chosen, because nobody is left out by that.</summary>
    public bool StaysLit { get; init; }

    /// <summary>How much larger everything on it is than on a card of the usual size.</summary>
    public float Scaling => IsGrowing ? Math.Max(0.8f, Math.Min(Size.X / CustomMinimumSize.X, Size.Y / CustomMinimumSize.Y)) : 1;

    /// <summary>How much of its left and of its right side lies under other cards. The figure, numbers and signs stay clear of that.</summary>
    public (float Left, float Right) Covered
    {
        get => _covered;
        set
        {
            if (_covered != value)
            {
                _covered = value;
                QueueRedraw();
            }
        }
    }

    /// <summary>The part of it that can be seen, without its frame.</summary>
    public Rect2 Clear => new Rect2(Vector2.Zero, Size).Grow(-Inset).GrowIndividual(-_covered.Left, 0, -_covered.Right, 0);

    /// <summary>Whether it has a picture that a content pack brought.</summary>
    public bool HasStill => Still is not null;

    /// <summary>That picture, or null if the game draws the figure.</summary>
    internal Still? Still => _squad.Person.Still;

    public void Show(SquadState squad)
    {
        Show();
        if (squad != _squad)
        {
            _squad = squad;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        Rect2 inside = new Rect2(Vector2.Zero, Size).Grow(-Inset);
        Rect2 clear = Clear;
        float scale = Scaling;
        float bars = (_squad.Mana is null ? 5 : 9) * scale;

        // Whoever has a shield stands farther to the left, where a lord has the crown. It may lie on the helmet, but not on the face.
        float crown = _squad.IsLord && _squad.Person.Look.Shield != ShieldShape.None ? 6 * scale : 0;
        _painter.Paint(_squad.Person, new Rect2(clear.Position + new Vector2(0, crown), clear.Size - new Vector2(0, bars + 1 + crown)), (_isLarge ? 0.54f : 0.4f) * scale);
        _painter.DrawOn(this);
        if (_isChoice && !ButtonPressed && !StaysLit)
        {
            // Whoever stays behind stands in the dark.
            DrawRect(new Rect2(Vector2.One, Size - new Vector2(2, 2)), new Color(0.09f, 0.095f, 0.11f, 0.6f));
        }

        if (_squad.Health <= 0)
        {
            DrawRect(new Rect2(Vector2.One, Size - new Vector2(2, 2)), new Color(0.09f, 0.095f, 0.11f, 0.45f));
            Vector2 middle = clear.GetCenter() - new Vector2(0, bars / 2);
            foreach ((Color color, float width) in _squad.IsInjured ? [] : ((Color, float)[])[(Colors.Black, 6 * scale), (new Color("d8523f"), 3 * scale)])
            {
                DrawLine(middle - (new Vector2(10, 10) * scale), middle + (new Vector2(10, 10) * scale), color, width, antialiased: true);
                DrawLine(middle - (new Vector2(10, -10) * scale), middle + (new Vector2(10, -10) * scale), color, width, antialiased: true);
            }
        }

        DrawBar(new Rect2(inside.Position.X, inside.End.Y - bars, inside.Size.X, 5 * scale), _squad.Health, ColorOf(_squad.Health));
        if (_squad.Mana is { } mana)
        {
            DrawBar(new Rect2(inside.Position.X, inside.End.Y - (3 * scale), inside.Size.X, 3 * scale), mana, ManaColor);
        }

        if (_squad.Figures > 0)
        {
            Write($"{_squad.Figures}", new Vector2(clear.Position.X, clear.End.Y - bars - (4 * scale)), HorizontalAlignment.Left, Colors.White, scale);
        }

        if (_squad.CanLearn)
        {
            DrawPlus(this, PlusAt, 1.1f);
        }

        if (_squad.IsInjured || _squad.IsDead)
        {
            WriteFate(clear.End.Y - bars - ((_squad.Figures > 0 ? 18 : 4) * scale), scale);
        }

        if (_squad.Level > 1)
        {
            Write($"{_squad.Level}", new Vector2(clear.Position.X, clear.Position.Y + (10 * scale)), HorizontalAlignment.Right, Gold, scale);
        }

        // Better weapons and armour than usual. Only champions can be lords, and those never carry any, so nothing lies under the crown.
        if (_squad.Person.Look.Craft > 0)
        {
            Write($"+{_squad.Person.Look.Craft}", new Vector2(clear.Position.X, clear.Position.Y + (10 * scale)), HorizontalAlignment.Left, Silver, scale);
        }

        // Consecrated ones have a number of their own below it. It stays there without the other one, so that nobody has to go by the colour.
        if (_squad.Person.Look.Blessing > 0)
        {
            Write($"+{_squad.Person.Look.Blessing}", new Vector2(clear.Position.X, clear.Position.Y + (22 * scale)), HorizontalAlignment.Left, Consecrated, scale);
        }

        if (_squad.IsLord)
        {
            // On a narrow card a crown of the usual size would hide the face.
            scale *= _isLarge ? 1 : 0.74f;
            Vector2 foot = clear.Position + (new Vector2(9, 11) * scale);
            DrawColoredPolygon([.. Crown.Select(point => foot + (point * 1.22f * scale))], Colors.Black);
            DrawColoredPolygon([.. Crown.Select(point => foot + ((new Vector2(0, -1) + point) * scale))], Gold);
        }
    }

    /// <summary>In the lower left corner, where others have the number of their figures. Champions are always alone.</summary>
    private Vector2 PlusAt => new(Inset + 8, Size.Y - Inset - (_squad.Mana is null ? 5 : 9) - 10);

    /// <summary>The sign for somebody who can learn something.</summary>
    public static void DrawPlus(CanvasItem on, Vector2 at, float scale)
    {
        on.DrawCircle(at, 7.5f * scale, Colors.Black, antialiased: true);
        on.DrawCircle(at, 6.5f * scale, Gold, antialiased: true);
        on.DrawLine(at - new Vector2(4 * scale, 0), at + new Vector2(4 * scale, 0), Colors.Black, 2.2f * scale);
        on.DrawLine(at - new Vector2(0, 4 * scale), at + new Vector2(0, 4 * scale), Colors.Black, 2.2f * scale);
    }

    /// <summary>The colour of a bar for so much health, from 0 to 1.</summary>
    public static Color ColorOf(float health) => new(health > 0.66f ? "6cc24a" : health > 0.33f ? "e0b13a" : "d8523f");

    /// <summary>How much of a bar is filled. Whoever still has something left has a bar that shows it.</summary>
    /// <param name="part">From 0 to 1.</param>
    public static float FilledOf(float width, float part) => part <= 0 ? 0 : Math.Clamp(width * part, Math.Min(LeastFilled, width), width);

    private void DrawBar(Rect2 box, float part, Color color)
    {
        DrawRect(box, Colors.Black);
        DrawRect(new Rect2(box.Position + new Vector2(0, 1), new Vector2(FilledOf(box.Size.X, part), box.Size.Y - 1)), color);
    }

    /// <summary>
    /// Whether they are dead or only injured, as a word across the card. It uses the frame as well, and gets smaller letters where it
    /// would not fit. Where other cards leave no room to read it, only the cross tells the dead from the injured.
    /// </summary>
    private void WriteFate(float line, float scale)
    {
        const int Least = 7;
        string word = _squad.IsInjured ? FallenText.Injured : FallenText.Dead;
        Font font = GetThemeDefaultFont();
        Rect2 room = new Rect2(Vector2.Zero, Size).GrowIndividual(-1 - _covered.Left, 0, -1 - _covered.Right, 0);
        int usual = Mathf.RoundToInt(FontSize * scale);
        int size = Math.Min(usual, Mathf.FloorToInt(usual * room.Size.X / font.GetStringSize(word, fontSize: usual).X));
        if (size >= Least)
        {
            Vector2 at = new(room.Position.X, line);
            DrawStringOutline(font, at, word, HorizontalAlignment.Center, room.Size.X, size, 5, Colors.Black);
            DrawString(font, at, word, HorizontalAlignment.Center, room.Size.X, size, ColorOf(_squad.IsInjured ? 0.5f : 0).Lightened(0.35f));
        }
    }

    private void Write(string text, Vector2 at, HorizontalAlignment side, Color color, float scale)
    {
        Font font = GetThemeDefaultFont();
        float width = Clear.Size.X;
        int size = Mathf.RoundToInt(FontSize * scale);
        DrawStringOutline(font, at, text, side, width, size, 5, Colors.Black);
        DrawString(font, at, text, side, width, size, color);
    }
}
