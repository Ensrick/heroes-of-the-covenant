using Covenant.Content;
using Godot;

namespace Covenant.Game;

/// <param name="Pressed">Null for something that is not possible now.</param>
/// <param name="Hint">Shown while the mouse rests on it.</param>
/// <param name="Person">Whose picture stands beside the text, if it is about somebody.</param>
/// <param name="Look">For something that is not possible now: whether it waits for something else, or is done.</param>
/// <param name="IsTooDear">Whether there is too little gold for the price in the second line.</param>
public readonly record struct Choice(string Text, Action? Pressed, string Hint = "", Person? Person = null, ChoiceState Look = ChoiceState.NotNow, bool IsTooDear = false)
{
    public ChoiceState State => Pressed is null ? Look : ChoiceState.Now;
}

/// <summary>
/// A question in front of the game. While it is open it takes every click and every key press except saving
/// and loading, so nothing can happen behind it. Only the arrow keys still move the camera, for a look around.
/// </summary>
public partial class Dialog : Control
{
    private const int MostProblemsShown = 6;

    private readonly PanelContainer _panel = Widgets.Panel();
    private readonly VBoxContainer _content = new() { CustomMinimumSize = new Vector2(420, 0) };
    private Action? _onEscape;
    private Action? _onEnter;
    private Action? _onRepeat;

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

    /// <param name="columns">More choices, side by side above the others. They can be scrolled when there are too many for the screen.</param>
    public void Ask(string title, string text, Action? onEscape, IReadOnlyList<IReadOnlyList<Choice>> columns, params (string Text, Action Pressed)[] choices) =>
        Ask(title, text, onEscape, columns, [], choices);

    /// <param name="columns">More choices, side by side above the others. They can be scrolled when there are too many for the screen.</param>
    /// <param name="row">Even more, in one row below the columns.</param>
    public void Ask(string title, string text, Action? onEscape, IReadOnlyList<IReadOnlyList<Choice>> columns, IReadOnlyList<Choice> row, params (string Text, Action Pressed)[] choices) =>
        Ask(title, text, onEscape, above: null, columns, row, choices);

    /// <param name="above">Goes above the columns, for something that the choices read when one of them is made, such as a number.</param>
    /// <param name="columns">More choices, side by side above the others. They can be scrolled when there are too many for the screen.</param>
    /// <param name="row">Even more, in one row below the columns.</param>
    public void Ask(string title, string text, Action? onEscape, Control? above, IReadOnlyList<IReadOnlyList<Choice>> columns, IReadOnlyList<Choice> row, params (string Text, Action Pressed)[] choices)
    {
        GridContainer grid = new() { Columns = Math.Max(1, columns.Count) };
        for (int line = 0; line < columns.Select(column => column.Count).DefaultIfEmpty().Max(); line++)
        {
            foreach (IReadOnlyList<Choice> column in columns)
            {
                grid.AddChild(line < column.Count ? ButtonFor(column[line]) : new Control());
            }
        }

        VBoxContainer both = new();
        if (above is not null)
        {
            both.AddChild(above);
        }

        both.AddChild(grid);
        if (row.Count > 0)
        {
            GridContainer below = new() { Columns = row.Count };
            foreach (Choice choice in row)
            {
                below.AddChild(ButtonFor(choice));
            }

            both.AddChild(below);
        }

        Ask(title, text, onEscape, Widgets.Scroll(both), choices);

        Button ButtonFor(Choice choice)
        {
            Button button = Widgets.Button(choice, Answer);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            return button;
        }
    }

    /// <summary>For the open question: the key that ends a turn, pressed once more, means this answer. Otherwise no key answers when there are several.</summary>
    public void AgreeByRepeating(Action pressed) => _onRepeat = pressed;

    /// <param name="body">
    /// Goes between the text and the choices. The dialog frees it when it asks the next question. When it can be scrolled, it
    /// gets as much room as there is.
    /// </param>
    public void Ask(string title, string text, Action? onEscape, Control body, params (string Text, Action Pressed)[] choices)
    {
        foreach (Node child in _content.GetChildren())
        {
            _content.RemoveChild(child);
            child.QueueFree();
        }

        Label heading = Widgets.Heading(32, title);
        heading.HorizontalAlignment = HorizontalAlignment.Center;
        _content.AddChild(heading);
        if (text.Length > 0)
        {
            Label words = new() { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            _content.AddChild(words);

            // After a wider question the text needs more lines once the panel has shrunk, and so leaves less room for the rest.
            words.MinimumSizeChanged += () => Callable.From(FitToScreen).CallDeferred();
        }

        _content.AddChild(body);
        foreach ((string choice, Action pressed) in choices)
        {
            _content.AddChild(Widgets.Button(choice, () => Answer(pressed)));
        }

        _onEscape = onEscape;
        _onEnter = choices.Length == 1 ? choices[0].Pressed : null;
        _onRepeat = null;
        Show();

        // Whoever wrote something behind the dialog has stopped now. Otherwise the keys would still go there.
        GetViewport().GuiReleaseFocus();

        Callable.From(FitToScreen).CallDeferred();
        if (body is ScrollContainer)
        {
            body.GetChild<Control>(0).MinimumSizeChanged += () => Callable.From(FitToScreen).CallDeferred();
        }

        void FitToScreen()
        {
            if (!IsInstanceValid(body) || !body.IsInsideTree())
            {
                return;
            }

            // With the largest text there is only room for the words.
            if (_panel.GetCombinedMinimumSize().X > Size.X)
            {
                Widgets.RemovePortraits(body);
            }

            if (body is ScrollContainer)
            {
                float others = _panel.GetCombinedMinimumSize().Y - body.GetCombinedMinimumSize().Y;
                body.CustomMinimumSize = new Vector2(0, Math.Min(body.GetChild<Control>(0).GetCombinedMinimumSize().Y, Size.Y - others));
            }

            // A container grows with its content, but shrinks only when told to.
            _panel.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        }
    }

    /// <summary>Content, maps and saves can be broken. That is told on the screen, and can be tried again once the file is repaired.</summary>
    /// <param name="back">Null on the start screen, which has nothing behind it.</param>
    public void Try<T>(string failure, Func<T> create, Action<T> goOn, Action? back)
    {
        T created;
        try
        {
            created = create();
        }
        catch (Exception error) when (error is ContentException or InvalidOperationException)
        {
            GD.PushWarning(error.ToString());
            Ask(
                failure,
                FirstOf(error.Message.Split(System.Environment.NewLine)),
                back,
                ("Try again", () => Try(failure, create, goOn, back)),
                back is null ? ("Quit", () => GetTree().Quit()) : ("Back", back));
            return;
        }

        goOn(created);
    }

    /// <summary>As many problems as fit on the screen. Whoever shows them writes all of them into the log.</summary>
    public static string FirstOf(IReadOnlyCollection<string> problems) => string.Join('\n', problems.Take(MostProblemsShown))
        + (problems.Count > MostProblemsShown ? $"\nand {problems.Count - MostProblemsShown} more, all listed in the log." : string.Empty);

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!Visible || @event.IsActionPressed("quick_save") || @event.IsActionPressed("quick_load"))
        {
            return;
        }

        GetViewport().SetInputAsHandled();
        Action? answer = @event.IsActionPressed("ui_cancel") ? _onEscape
            : !@event.IsActionPressed("end_turn", exactMatch: true) ? null

            // Space also starts and pauses a battle, so it could close the message at the end of one before anybody has read it.
            : _onRepeat ?? (@event is InputEventKey { PhysicalKeycode: Key.Space } ? null : _onEnter);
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
