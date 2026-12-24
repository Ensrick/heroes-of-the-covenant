using Godot;

namespace Covenant.Game;

/// <summary>
/// Keeps explanations from opening under the mouse. Close to the edge of the screen the engine moves them until all of them
/// can be read, even if that is on top of what they explain. The next click would then end in the explanation and be lost.
/// The explanation of a card opens beside its list or its panel, and that of an entry beside the open list, so that whatever stands
/// there can still be read. This also breaks the lines, because the engine writes every sentence on one line, however wide the
/// screen is.
/// </summary>
public sealed partial class ExplanationMover : Node
{
    /// <summary>Whatever is in this group keeps the explanations of all that is inside of it on its left.</summary>
    public const string OnTheLeft = "explains on the left";

    /// <summary>The same, but on its right.</summary>
    public const string OnTheRight = "explains on the right";

    /// <summary>The same, but above it.</summary>
    public const string Above = "explains above";
    private const int Gap = 8;

    /// <summary>A screen that is less wide has large text. Shorter lines leave room for an explanation beside a panel there.</summary>
    private const int WideScreen = 900;
    private const int LettersOfShortLines = 46;

    private Vector2I _mouse;

    public override void _EnterTree() => GetTree().NodeAdded += Watch;

    public override void _ExitTree() => GetTree().NodeAdded -= Watch;

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouse mouse)
        {
            _mouse = (Vector2I)mouse.GlobalPosition;
        }
    }

    /// <summary>The engine only knows where an explanation goes after it has announced it.</summary>
    private void Watch(Node node)
    {
        if (node is PopupPanel { ThemeTypeVariation: { } type } explanation && type == "TooltipPanel")
        {
            explanation.AboutToPopup += () => Callable.From(() => Place(explanation)).CallDeferred();
            bool isNarrow = GetViewport().GetVisibleRect().Size.X < WideScreen;
            foreach (Label words in explanation.GetChildren().OfType<Label>())
            {
                words.Text = isNarrow ? string.Join('\n', words.Text.Split('\n').Select(Shortened)) : Widgets.Wrapped(words.Text);
            }
        }
    }

    /// <summary>A line of an explanation in short lines. Many are only a little too long, and no single word should be left over.</summary>
    private static string Shortened(string line)
    {
        int letters = LettersOfShortLines;
        string broken = Widgets.Wrapped(line, letters);
        while (letters > LettersOfShortLines / 2 && broken.Contains('\n') && broken.LastIndexOf(' ') < broken.LastIndexOf('\n'))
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

        // It only lies on the mouse because there is no room below, so it goes above.
        int above = _mouse.Y - Gap - explanation.Size.Y;
        if (above >= 0 && new Rect2I(explanation.Position, explanation.Size).HasPoint(_mouse))
        {
            explanation.Position = new Vector2I(explanation.Position.X, above);
        }
    }

    /// <summary>Where the explanation of something in one of the groups goes. Null for everything else, and when there is no room.</summary>
    private static Vector2I? PlaceBeside(PopupPanel explanation)
    {
        Control? card = explanation.GetParent() as Control;
        if (card?.GetWindow() is PopupMenu open)
        {
            // The entries of an open list explain themselves. There it goes beside the list, or it would cover the next entries.
            int right = open.Position.X + open.Size.X + Gap;
            int left = open.Position.X - Gap - explanation.Size.X;
            return right + explanation.Size.X <= open.GetTree().Root.GetVisibleRect().Size.X ? explanation.Position with { X = right }
                : left >= 0 ? explanation.Position with { X = left } : null;
        }

        Control? list = card;
        while (list is not null && !list.IsInGroup(OnTheLeft) && !list.IsInGroup(OnTheRight) && !list.IsInGroup(Above))
        {
            list = list.GetParent() as Control;
        }

        if (card is null || list is null)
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
