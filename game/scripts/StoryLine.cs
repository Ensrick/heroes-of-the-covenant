using Godot;

namespace Covenant.Game;

/// <summary>One thing that has happened: a sign, and a sentence that takes as many lines as it needs. A click can show where it was.</summary>
internal sealed partial class StoryLine : HBoxContainer
{
    /// <summary>Where the text begins, right of the sign.</summary>
    internal const int TextBegins = (int)Sign.Side + Gap;

    private const int Gap = 8;
    private static readonly Color Lit = new("4b5a73");
    private readonly Action? _pressed;
    private bool _isLit;

    /// <param name="pressed">Null if there is nothing to show.</param>
    public StoryLine(SignShape sign, string text, Color color, Action? pressed = null)
    {
        _pressed = pressed;
        AddThemeConstantOverride("separation", Gap);

        // The wheel still scrolls whatever is around it.
        MouseFilter = pressed is null ? MouseFilterEnum.Ignore : MouseFilterEnum.Pass;

        // Beside the first line of the text, which is a little higher than the sign.
        MarginContainer beside = new() { SizeFlagsVertical = SizeFlags.ShrinkBegin, MouseFilter = MouseFilterEnum.Ignore };
        beside.AddThemeConstantOverride("margin_top", 3);
        beside.AddChild(new Sign(sign));
        AddChild(beside);
        Label words = new() { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        words.AddThemeColorOverride("font_color", color);
        AddChild(words);
        if (pressed is null)
        {
            return;
        }

        MouseDefaultCursorShape = CursorShape.PointingHand;
        TooltipText = "A click shows on the map where it was.";
        MouseEntered += () => Light(true);
        MouseExited += () => Light(false);
    }

    /// <summary>Whether a click shows something.</summary>
    public bool CanShow => _pressed is not null;

    public override void _GuiInput(InputEvent @event)
    {
        // On the way up, like every button. Otherwise the map behind would get the rest of the click.
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } click && new Rect2(Vector2.Zero, Size).HasPoint(click.Position) && _pressed is not null)
        {
            AcceptEvent();
            _pressed();
        }
    }

    public override void _Draw()
    {
        if (_isLit)
        {
            DrawRect(new Rect2(Vector2.Zero, Size).Grow(2), Lit);
        }
    }

    private void Light(bool isLit)
    {
        _isLit = isLit;
        QueueRedraw();
    }
}
