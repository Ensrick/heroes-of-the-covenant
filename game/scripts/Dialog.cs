using Godot;

namespace Covenant.Game;

/// <param name="Pressed">Null for something that is not possible now.</param>
/// <param name="Hint">Shown while the mouse rests on it.</param>
public readonly record struct Choice(string Text, Action? Pressed, string Hint = "");

/// <summary>
/// A question in front of the game. While it is open it takes every click and every key press except saving
/// and loading, so nothing can happen behind it. Only the arrow keys still move the camera, for a look around.
/// </summary>
public partial class Dialog : Control
{
    private readonly PanelContainer _panel = Widgets.Panel();
    private readonly VBoxContainer _content = new() { CustomMinimumSize = new Vector2(420, 0) };
    private Action? _onEscape;
    private Action? _onEnter;

    /// <summary>The visible part. The dialog itself covers the whole screen.</summary>
    public Control Panel => _panel;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseForcePassScrollEvents = false;
        _panel.GrowHorizontal = GrowDirection.Both;
        _panel.GrowVertical = GrowDirection.Both;
        _panel.AddChild(_content);
        AddChild(_panel);
        Hide();
    }

    /// <summary>Choosing anything closes the dialog. Enter does the same as a single button.</summary>
    /// <param name="onEscape">What Esc does after closing the dialog, or null when the player has to choose.</param>
    public void Ask(string title, string text, Action? onEscape, params (string Text, Action Pressed)[] choices) =>
        Ask(title, text, onEscape, [], choices);

    /// <param name="columns">More choices, side by side above the others.</param>
    public void Ask(string title, string text, Action? onEscape, IReadOnlyList<IReadOnlyList<Choice>> columns, params (string Text, Action Pressed)[] choices)
    {
        GridContainer grid = new() { Columns = Math.Max(1, columns.Count) };
        for (int row = 0; row < columns.Select(column => column.Count).DefaultIfEmpty().Max(); row++)
        {
            foreach (IReadOnlyList<Choice> column in columns)
            {
                if (row >= column.Count)
                {
                    grid.AddChild(new Control());
                    continue;
                }

                (string choice, Action? pressed, string hint) = column[row];
                Button button = Widgets.Button(choice, () => Answer(pressed!));
                button.Disabled = pressed is null;
                button.TooltipText = hint;
                button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                grid.AddChild(button);
            }
        }

        Ask(title, text, onEscape, grid, choices);
    }

    /// <param name="body">Goes between the text and the choices. The dialog frees it when it asks the next question.</param>
    public void Ask(string title, string text, Action? onEscape, Control body, params (string Text, Action Pressed)[] choices)
    {
        foreach (Node child in _content.GetChildren())
        {
            _content.RemoveChild(child);
            child.QueueFree();
        }

        Label heading = new() { Text = title, HorizontalAlignment = HorizontalAlignment.Center };
        heading.AddThemeFontSizeOverride("font_size", 26);
        _content.AddChild(heading);
        _content.AddChild(new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        _content.AddChild(body);
        foreach ((string choice, Action pressed) in choices)
        {
            _content.AddChild(Widgets.Button(choice, () => Answer(pressed)));
        }

        _onEscape = onEscape;
        _onEnter = choices.Length == 1 ? choices[0].Pressed : null;
        Show();

        // A container grows with its content, but shrinks only when told to.
        Callable.From(() => _panel.SetAnchorsAndOffsetsPreset(LayoutPreset.Center)).CallDeferred();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!Visible || @event.IsActionPressed("quick_save") || @event.IsActionPressed("quick_load"))
        {
            return;
        }

        GetViewport().SetInputAsHandled();
        Action? answer = @event.IsActionPressed("ui_cancel") ? _onEscape : @event.IsActionPressed("end_turn", exactMatch: true) ? _onEnter : null;
        if (answer is not null)
        {
            Answer(answer);
        }
    }

    private void Answer(Action chosen)
    {
        Hide();
        chosen();
    }
}
