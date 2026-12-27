using Godot;

namespace Covenant.Game;

/// <summary>
/// Keeps explanations from opening under the mouse. Close to the edge of the screen the engine moves them until all of them
/// can be read, even if that is on top of what they explain. The next click would then end in the explanation and be lost. With
/// large text a long one has no other place now and then, so it passes the click on.
/// The explanation of a card opens beside its list or its panel, and that of an entry beside the open list, so that whatever stands
/// there can still be read. This also breaks the lines, because the engine writes every sentence on one line, however wide the
/// screen is.
/// </summary>
public sealed partial class ExplanationMover : Node
{
    /// <summary>Whatever is in this group keeps the explanations of all that is inside of it on its left.</summary>
    /// <remarks>Not a text, because nobody else keeps the name while the group is empty. See <see cref="HandOver"/>.</remarks>
    public static readonly StringName OnTheLeft = "explains on the left";

    /// <summary>The same, but on its right.</summary>
    public static readonly StringName OnTheRight = "explains on the right";

    /// <summary>The same, but above it.</summary>
    public static readonly StringName Above = "explains above";
    private const int Gap = 8;

    /// <summary>A screen that is less wide has large text. Shorter lines leave room for an explanation beside a panel there.</summary>
    private const int WideScreen = 900;
    private const int LettersOfShortLines = 46;
    private const int LettersOfLines = 60;

    /// <summary>Longer lines than these are hard to read, so they are only there for an explanation that would not fit the screen otherwise.</summary>
    private const int LettersOfLongLines = 80;

    private Vector2I _mouse;

    /// <summary>The last one that has opened. The engine closes it and lets it go.</summary>
    private PopupPanel? _explanation;

    public override void _EnterTree() => GetTree().NodeAdded += Watch;

    public override void _ExitTree() => GetTree().NodeAdded -= Watch;

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouse mouse)
        {
            _mouse = (Vector2I)mouse.GlobalPosition;
            MakeWayFor(mouse);
        }
    }

    /// <summary>
    /// The engine lets a click through an explanation, but it has told the button below that the mouse is gone, and then a button does
    /// nothing. So the explanation closes, the mouse comes back, and the click is made once more.
    /// </summary>
    private void MakeWayFor(InputEventMouse mouse)
    {
        if (mouse is InputEventMouseButton { Pressed: true } && IsInstanceValid(_explanation) && _explanation.Visible
            && new Rect2I(_explanation.Position, _explanation.Size).HasPoint(_mouse))
        {
            _explanation.Hide();
            using InputEventMouseMotion back = new() { Position = mouse.Position, GlobalPosition = mouse.GlobalPosition };
            GetViewport().Push(back, inLocalCoords: true);
            GetViewport().Push(mouse, inLocalCoords: true);
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>The engine only knows where an explanation goes after it has announced it.</summary>
    private void Watch(Node node)
    {
        if (node is PopupPanel { ThemeTypeVariation: { } type } explanation && type == "TooltipPanel")
        {
            explanation.AboutToPopup += () => Callable.From(() => Place(explanation)).CallDeferred();
            _explanation = explanation;
            Vector2 screen = GetViewport().GetVisibleRect().Size;
            float frame = explanation.GetThemeStylebox("panel").GetMinimumSize().Y;
            float besideTheMouse = Math.Max(_mouse.Y - Gap, screen.Y - _mouse.Y - (2 * Gap));
            foreach (Label words in explanation.GetChildren().OfType<Label>())
            {
                float line = words.GetThemeFont("font").GetHeight(words.GetThemeFontSize("font_size")) + words.GetThemeConstant("line_spacing");
                int room = (int)((screen.Y - frame) / line);
                bool isNarrow = screen.X < WideScreen;
                string broken = Broken(words.Text, isNarrow, room);

                // One that is too high for the room above the mouse and below it goes to its left or to its right, and there is more room
                // for shorter lines.
                bool goesAside = !isNarrow && !HasItsPlace(explanation) && (broken.Split('\n').Length * line) + frame > besideTheMouse;
                words.Text = goesAside ? Broken(words.Text, isNarrow: true, room) : broken;
            }
        }
    }

    /// <summary>
    /// An explanation in lines that are easy to read. One with more of them than the screen has room for gets longer ones, because its
    /// beginning would lie above the edge of the screen, and that says whom it is about.
    /// </summary>
    /// <param name="room">For how many lines there is room.</param>
    internal static string Broken(string text, bool isNarrow, int room)
    {
        int letters = isNarrow ? LettersOfShortLines : LettersOfLines;
        string broken = isNarrow ? InLines(letters) : Widgets.Wrapped(text, letters);
        while (letters < LettersOfLongLines && broken.Split('\n').Length > room)
        {
            letters++;
            broken = InLines(letters);
        }

        return broken;

        string InLines(int most) => string.Join('\n', text.Split('\n').Select(line => Shortened(line, most)));
    }

    /// <summary>A line of an explanation in shorter lines. Many are only a little too long, and no single word should be left over.</summary>
    private static string Shortened(string line, int most)
    {
        int letters = most;
        string broken = Widgets.Wrapped(line, letters);
        while (letters > most / 2 && broken.Contains('\n') && broken.LastIndexOf(' ') < broken.LastIndexOf('\n'))
        {
            letters--;
            broken = Widgets.Wrapped(line, letters);
        }

        return broken;
    }

    private void Place(PopupPanel explanation)
    {
        if (!IsInstanceValid(explanation))
        {
            return;
        }

        if (PlaceBeside(explanation) is { } beside)
        {
            explanation.Position = beside;
            return;
        }

        // If not even longer lines were enough, the end of it is missing and not the beginning.
        explanation.Position = explanation.Position.Max(Vector2I.Zero);
        if (!new Rect2I(explanation.Position, explanation.Size).HasPoint(_mouse))
        {
            return;
        }

        // It only lies on the mouse because there is no room below, so it goes above. One that is about as high as the screen has no
        // room there either, and goes to the side of the screen that is farther away.
        int above = _mouse.Y - Gap - explanation.Size.Y;
        int right = (int)GetViewport().GetVisibleRect().Size.X - explanation.Size.X;
        if (above >= 0)
        {
            explanation.Position = explanation.Position with { Y = above };
        }
        else if (explanation.Size.X <= _mouse.X || right > _mouse.X)
        {
            explanation.Position = explanation.Position with { X = right > _mouse.X ? right : 0 };
        }
    }

    /// <summary>Whether it explains something in one of the groups or an entry of an open list, and so goes beside that and not beside the mouse.</summary>
    private static bool HasItsPlace(PopupPanel explanation) => explanation.GetParent() is Control card && (OpenListOf(card) is not null || GroupOf(card) is not null);

    private static PopupMenu? OpenListOf(Control? card) => card?.GetWindow() as PopupMenu;

    /// <summary>Whatever is in one of the groups and has a control inside of it. Null if nothing has.</summary>
    private static Control? GroupOf(Control card)
    {
        Control? list = card;
        while (list is not null && !list.IsInGroup(OnTheLeft) && !list.IsInGroup(OnTheRight) && !list.IsInGroup(Above))
        {
            list = list.GetParent() as Control;
        }

        return list;
    }

    /// <summary>Where the explanation of something in one of the groups goes. Null for everything else, and when there is no room.</summary>
    private static Vector2I? PlaceBeside(PopupPanel explanation)
    {
        Control? card = explanation.GetParent() as Control;
        if (OpenListOf(card) is { } open)
        {
            // The entries of an open list explain themselves. There it goes beside the list, or it would cover the next entries.
            int right = open.Position.X + open.Size.X + Gap;
            int left = open.Position.X - Gap - explanation.Size.X;
            return right + explanation.Size.X <= open.GetTree().Root.GetVisibleRect().Size.X ? explanation.Position with { X = right }
                : left >= 0 ? explanation.Position with { X = left } : null;
        }

        if (card is null || GroupOf(card) is not { } list)
        {
            return null;
        }

        (Vector2 at, Rect2 around) = (card.GetGlobalRect().Position, list.GetGlobalRect());
        Vector2 last = (card.GetViewportRect().Size - explanation.Size).Max(Vector2.Zero);
        Vector2 place = list.IsInGroup(OnTheLeft)
            ? new Vector2(around.Position.X - Gap - explanation.Size.X, Math.Min(at.Y, last.Y))
            : list.IsInGroup(OnTheRight) ? new Vector2(around.End.X + Gap, Math.Min(at.Y, last.Y))
            : new Vector2(Math.Min(at.X, last.X), around.Position.Y - Gap - explanation.Size.Y);
        return place.X < 0 || place.Y < 0 || place.X > last.X ? null : (Vector2I)place;
    }
}
