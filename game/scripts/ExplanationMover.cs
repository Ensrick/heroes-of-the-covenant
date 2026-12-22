using Godot;

namespace Covenant.Game;

/// <summary>
/// Keeps explanations from opening under the mouse. Close to the edge of the screen the engine moves them until all of them
/// can be read, even if that is on top of what they explain. The next click would then end in the explanation and be lost.
/// It also breaks their lines, because the engine writes every sentence on one line, however wide the screen is.
/// </summary>
public sealed partial class ExplanationMover : Node
{
    private const int Gap = 8;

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
            explanation.AboutToPopup += () => Callable.From(() => MoveOffTheMouse(explanation)).CallDeferred();
            foreach (Label words in explanation.GetChildren().OfType<Label>())
            {
                words.Text = Widgets.Wrapped(words.Text);
            }
        }
    }

    private void MoveOffTheMouse(PopupPanel explanation)
    {
        if (!IsInstanceValid(explanation) || !new Rect2I(explanation.Position, explanation.Size).HasPoint(_mouse))
        {
            return;
        }

        // It only lies there because there is no room below, so it goes above.
        int above = _mouse.Y - Gap - explanation.Size.Y;
        if (above >= 0)
        {
            explanation.Position = new Vector2I(explanation.Position.X, above);
        }
    }
}
