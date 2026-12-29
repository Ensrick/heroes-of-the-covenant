using Covenant.Content;
using Godot;

namespace Covenant.Game;

/// <param name="Pressed">Null for something that is not possible now.</param>
/// <param name="Hint">Shown while the mouse rests on it.</param>
/// <param name="Person">Whose picture stands beside the text, if it is about somebody.</param>
/// <param name="Look">
/// What it looks like while it is not possible: whether it waits for something else, or is done. Without this and without a
/// person, it looks like every other button. That is for menus, where no colours have to say what the player can have.
/// </param>
/// <param name="IsTooDear">Whether the second line is a warning: mostly, that there is too little gold for the price in it.</param>
/// <param name="KeepsLook">Whether it looks like that even though a click does something, because the click is not what the player wants in the end.</param>
/// <param name="IsOnlyChosen">Whether a click does nothing but show more about it. Then it is no link to what is missing.</param>
public readonly record struct Choice(
    string Text, Action? Pressed, string Hint = "", Person? Person = null, ChoiceState? Look = null, bool IsTooDear = false, bool KeepsLook = false, bool IsOnlyChosen = false)
{
    /// <summary>Null for a step in a menu.</summary>
    public ChoiceState? State => Look is null && Person is null ? null : Pressed is null || KeepsLook ? Look ?? ChoiceState.NotNow : ChoiceState.Now;
}

/// <summary>The body of a question that takes all the room that the window has for it.</summary>
internal interface IFillsWindow
{
    /// <summary>With less than this it is of no use.</summary>
    public Vector2 Least { get; }

    /// <param name="room">As much as there can be.</param>
    public void Fill(Vector2 room);
}

/// <summary>
/// A question in front of the game. While it is open it takes every click and every key press except saving
/// and loading, and F1 on the first screen, so nothing can happen behind it. Only the arrow keys still move the camera, for a look around.
/// While the game loads something, it takes those keys, too.
/// </summary>
public partial class Dialog : Control
{
    /// <summary>The answers that leave the game.</summary>
    internal const string Quit = "Quit";
    internal const string SaveAndQuit = "Save and quit";

    /// <summary>The answer that ends all explanations. It is as small as the one that goes on.</summary>
    internal const string NoMoreLessons = "No more explanations";
    private const int MostProblemsShown = 6;

    /// <summary>With less height than this, large text needs the room that windows have around it otherwise.</summary>
    private const float LeastHeight = 500;

    /// <summary>How dark it gets behind a question, and behind one that stands aside to show what it is about.</summary>
    private const float Dark = 0.45f;
    private const float Dusk = 0.2f;

    /// <summary>How long it takes to get dark, in seconds.</summary>
    private const float Nightfall = 0.12f;

    /// <summary>Between the edge of the screen and a question that stands aside.</summary>
    private const float Aside = 24;

    /// <summary>How much of something that can be scrolled has to show at least.</summary>
    private const float LeastScrolled = 200;

    /// <summary>How wide a text is at least, and in the middle of a screen with enough room, where one more word often saves a line.</summary>
    private const float UsualText = 420;
    private const float WideText = 480;

    /// <summary>A short text stands in the middle, below its heading. Longer ones are easier to read from the left.</summary>
    private const int ShortText = 90;

    private readonly PanelContainer _panel = Widgets.Panel();
    private readonly VBoxContainer _content = new();
    private readonly PanelFrame _narrow = new();
    private readonly PanelFrame _wide = new(margin: 22);
    private readonly TitlePage _title = new();

    /// <summary>What the buttons look like where there is enough room.</summary>
    private Theme _wideButtons = null!;

    /// <summary>Everything about the open question.</summary>
    private Control? _body;
    private Label? _heading;

    /// <summary>Stands in the place of the heading on the first screen, if a pack brings one.</summary>
    private TextureRect? _picture;
    private Control? _line;

    /// <summary>A little more room between the text and what follows it, if anything does.</summary>
    private Control? _gap;
    private MarginContainer? _answers;
    private readonly List<(Button Button, Action Pressed)> _choices = [];

    /// <summary>See <see cref="SpareFirst"/>.</summary>
    private Control? _spare;
    private Action? _onEscape;
    private Action? _onEnter;
    private Action? _onRepeat;

    /// <summary>What runs beside the game, and what comes after it. Null while nobody has to wait.</summary>
    private (Task Work, Action Then)? _load;

    /// <summary>How many pictures have been drawn since it began.</summary>
    private int _waited;

    /// <summary>Whether there is enough room for all the air that a window should have.</summary>
    private bool _isWide;

    /// <summary>Which side the question stands on, if it does not stand in the middle, and who wants to know what stays free beside it.</summary>
    private (bool IsOnTheLeft, Func<float> Top, Action<Rect2> Placed)? _aside;
    private Rect2 _beside;

    /// <summary>How much at the upper edge of the screen it leaves free, for the line that shows there.</summary>
    private float _top;

    /// <summary>Brings back what has made room for the open question.</summary>
    private Action? _putBack;

    /// <summary>Whether it is the first screen, which has no window.</summary>
    private bool _isTitle;
    private float _darkness;

    /// <summary>The visible part. The dialog itself covers the whole screen.</summary>
    public Control Panel => _panel;

    /// <summary>Whether something is being made or read. The player can only wait for it.</summary>
    internal bool IsLoading => _load is not null;

    /// <summary>Whether it is still getting dark behind it.</summary>
    internal bool IsOpening => Visible && _darkness != Darkest;

    /// <summary>Whether large text leaves no room for anything beside a window.</summary>
    internal bool IsCrowded => Size.Y < LeastHeight;

    private float Darkest => _isTitle ? 0 : _aside is null ? Dark : Dusk;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseForcePassScrollEvents = false;
        _wideButtons = Widgets.WideButtons();
        _panel.GrowVertical = GrowDirection.Both;
        _panel.AddChild(_content);
        AddChild(_title);
        AddChild(_panel);
        Resized += Reconsider;
        VisibilityChanged += () =>
        {
            if (!Visible)
            {
                PutBack();
            }
        };
        Hide();
    }

    /// <summary>It gets dark at once when one question follows another, because no frame shows the game between them.</summary>
    public override void _Process(double delta)
    {
        float darkness = Visible ? Mathf.MoveToward(_darkness, Darkest, Dark / Nightfall * (float)delta) : 0;
        if (darkness != _darkness)
        {
            _darkness = darkness;
            QueueRedraw();
        }

        // What comes next can take a moment too, and nothing is drawn meanwhile. So the player has to see the sign before that.
        if (_load is { Work.IsCompleted: true } load && ++_waited > 2)
        {
            _load = null;
            Hide();
            load.Then();
        }
    }

    public override void _Draw() => DrawRect(new Rect2(Vector2.Zero, Size), new Color(0, 0, 0, _darkness));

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
    public void AgreeByRepeating(Action pressed)
    {
        _onRepeat = pressed;
        MarkWhatEnterDoes();
    }

    /// <summary>For the open question: Enter means this answer, although there is another one.</summary>
    public void AnswerByEnter(Action pressed)
    {
        _onEnter = pressed;
        MarkWhatEnterDoes();
    }

    /// <summary>For the open question: its answers stand in one row, because what is above them needs the height.</summary>
    /// <param name="areAlike">Whether all of them are as wide as each other. Otherwise they are as wide as their text, and the last one stands apart.</param>
    public void AnswerSideBySide(bool areAlike = false)
    {
        HBoxContainer row = new() { Alignment = BoxContainer.AlignmentMode.Center };
        foreach ((Button button, _) in _choices)
        {
            if (button == _choices[^1].Button && !areAlike)
            {
                row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
            }

            button.CustomMinimumSize = Vector2.Zero;
            button.SizeFlagsHorizontal = areAlike ? SizeFlags.ExpandFill : button.SizeFlagsHorizontal;
            button.Reparent(row, keepGlobalTransform: false);
        }

        Node column = _answers!.GetChild(0);
        _answers.RemoveChild(column);
        column.QueueFree();
        _answers.AddChild(row);
        FitLater();
    }

    /// <summary>For the open question: this part of its body leaves for good where the window would not fit below the bar at the top otherwise.</summary>
    /// <param name="explanations">What the buttons say about themselves, in their order. That is how the player still learns what was in it.</param>
    public void SpareFirst(Control part, params string[] explanations)
    {
        _spare = part;
        foreach (((Button button, _), string explanation) in _choices.Zip(explanations))
        {
            button.TooltipText = explanation;
        }
    }

    /// <summary>For the open question: something else has made room for it, and comes back when it is answered or another one takes its place.</summary>
    public void PutBackAfterwards(Action putBack) => _putBack = putBack;

    private void PutBack()
    {
        Action? putBack = _putBack;
        _putBack = null;
        putBack?.Invoke();
    }

    /// <summary>For the open question: it stands at a side of the screen, so that what it is about can be seen beside it.</summary>
    /// <param name="top">How high the bar at the upper edge of the screen is. The window begins below it if there is enough room.</param>
    /// <param name="placed">Gets the part of the screen that stays free, once the size of the window is known and whenever it changes.</param>
    public void StandAside(bool isOnTheLeft, Func<float> top, Action<Rect2> placed)
    {
        _aside = (isOnTheLeft, top, placed);
        _beside = default;

        // A heading with the name of a place in it can be longer than the window should be wide.
        _heading!.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _heading.MinimumSizeChanged += Reconsider;
        FitLater();
    }

    /// <summary>
    /// The first screen: a name and one column of choices on the picture behind them, of which only the left gets dark. Enter does
    /// nothing there, so that nobody starts anything by accident, unless there is something to go on with.
    /// </summary>
    /// <param name="usual">What the first choice does if Enter shall do it too, or null.</param>
    public void AskOnThePicture(IReadOnlyList<Choice> choices, Action? usual)
    {
        VBoxContainer column = new();
        foreach (Choice choice in choices)
        {
            column.AddChild(Widgets.Button(choice, Answer));
        }

        if (usual is not null)
        {
            column.GetChild<Button>(0).ThemeTypeVariation = Widgets.UsualButton;
        }

        Control body = Widgets.Scroll(column);
        body.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        Ask(TitlePage.NameOfTheGame, string.Empty, onEscape: null, body);
        _onEnter = usual;
        _isTitle = true;
        _title.Show();
        if (TitlePage.Picture() is { } picture)
        {
            _picture = picture;
            _content.AddChild(picture);
            _content.MoveChild(picture, _heading!.GetIndex());
            _heading.Hide();
        }
    }

    /// <param name="body">
    /// Goes between the text and the choices. The dialog frees it when it asks the next question. When it can be scrolled, it
    /// gets as much room as there is.
    /// </param>
    public void Ask(string title, string text, Action? onEscape, Control body, params (string Text, Action Pressed)[] choices)
    {
        PutBack();
        foreach (Node child in _content.GetChildren())
        {
            _content.RemoveChild(child);
            child.QueueFree();
        }

        _picture = null;
        _heading = Widgets.Heading(32, title);
        _heading.HorizontalAlignment = HorizontalAlignment.Center;
        _content.AddChild(_heading);
        _content.AddChild(_line = new HeadingLine());
        if (text.Length > 0)
        {
            Label words = new()
            {
                Text = text,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                HorizontalAlignment = text.Length <= ShortText && text.Count(letter => letter == '\n') < 2 ? HorizontalAlignment.Center : HorizontalAlignment.Left,
            };
            _content.AddChild(words);

            // After a wider question the text needs more lines once the panel has shrunk, and so leaves less room for the rest.
            words.MinimumSizeChanged += Reconsider;
        }

        _content.AddChild(_gap = new Control { MouseFilter = MouseFilterEnum.Ignore });
        _body = body;
        _spare = null;
        _content.AddChild(body);
        _content.AddChild(_answers = new MarginContainer());
        AddAnswers(_answers, onEscape, choices);
        _onEscape = onEscape;
        _onEnter = choices.Length == 1 ? choices[0].Pressed : null;
        _onRepeat = null;
        MarkWhatEnterDoes();
        _aside = null;
        _isTitle = false;
        _title.Hide();
        Show();

        // Whoever wrote something behind the dialog has stopped now. Otherwise the keys would still go there.
        GetViewport().GuiReleaseFocus();

        Reconsider();
        if (body is ScrollContainer)
        {
            body.GetChild<Control>(0).MinimumSizeChanged += FitLater;
        }
    }

    /// <summary>
    /// One answer below the other. Those that lead back or out of the game are less important, so they stand side by side in the
    /// last row, and only as wide as their text.
    /// </summary>
    private void AddAnswers(MarginContainer into, Action? onEscape, (string Text, Action Pressed)[] choices)
    {
        VBoxContainer column = new();
        HBoxContainer last = new() { Alignment = BoxContainer.AlignmentMode.Center };
        _choices.Clear();
        foreach ((string text, Action pressed) in choices)
        {
            Button button = Widgets.Button(text, () => Answer(pressed));
            _choices.Add((button, pressed));
            if (pressed != onEscape && text is not (Quit or SaveAndQuit or NoMoreLessons))
            {
                column.AddChild(button);
                continue;
            }

            if (last.GetChildCount() > 0)
            {
                // Far enough from each other that nobody quits by accident.
                last.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
            }

            button.CustomMinimumSize = new Vector2(130, 0);
            last.AddChild(button);
        }

        if (last.GetChildCount() > 0)
        {
            column.AddChild(last);
        }
        else
        {
            last.Free();
        }

        into.AddChild(column);
    }

    /// <summary>Whoever looks at a question sees which answer the Enter key gives.</summary>
    private void MarkWhatEnterDoes()
    {
        foreach ((Button button, Action pressed) in _choices)
        {
            button.ThemeTypeVariation = pressed == (_onRepeat ?? _onEnter) ? Widgets.UsualButton : string.Empty;
        }
    }

    /// <summary>Tries again if there is room for all the air.</summary>
    internal void Reconsider()
    {
        _isWide = !IsCrowded;
        FitLater();
    }

    /// <summary>The sizes of what is inside are only known once all of it is in place.</summary>
    private void FitLater() => Callable.From(Fit).CallDeferred();

    private void Fit()
    {
        if (!Visible || _body is not { } body || !IsInstanceValid(body) || !body.IsInsideTree())
        {
            return;
        }

        if (body is IFillsWindow least)
        {
            least.Fill(least.Least);
        }

        GiveAir();
        _top = _aside?.Top() ?? 0;
        if (_isWide && (Needed().X > Size.X || Needed().Y > Size.Y - _top))
        {
            _isWide = false;
            GiveAir();
        }

        // The longest titles need a second line with the largest text.
        if (Needed().X > Size.X && _heading!.AutowrapMode == TextServer.AutowrapMode.Off)
        {
            _heading.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _heading.MinimumSizeChanged += FitLater;
        }

        // With the largest text there is only room for the words.
        if (Needed().X > Size.X)
        {
            Widgets.RemovePortraits(body);
        }

        // With the longest names of troops not even for those, unless they are smaller.
        if (Needed().X > Size.X)
        {
            foreach (ChoiceButton button in body.FindChildren("*", nameof(Button), recursive: true, owned: false).OfType<ChoiceButton>())
            {
                button.Squeeze();
            }
        }

        float others = _panel.GetCombinedMinimumSize().Y - body.GetCombinedMinimumSize().Y;
        float inside = Inside();
        if (_spare is { Visible: true } spare && others + inside > Size.Y - _top)
        {
            spare.Hide();
            inside = Inside();
        }

        // It only covers the bar at the top where nobody has to scroll then, or where too little of it would show otherwise.
        if (others + inside > Size.Y - _top && (others + inside <= Size.Y || Needed().Y > Size.Y - _top))
        {
            _top = 0;
        }

        if (body is IFillsWindow filling)
        {
            Vector2 around = _panel.GetCombinedMinimumSize() - body.GetCombinedMinimumSize();
            filling.Fill((Size - new Vector2(_panel.GetThemeStylebox("panel").GetMinimumSize().X, _top + around.Y)).Floor());
        }

        if (body is ScrollContainer)
        {
            // Sizes are whole numbers in the end, and one that is rounded up would reach beyond the screen.
            body.CustomMinimumSize = new Vector2(0, Math.Min(inside, MathF.Floor(Size.Y - _top - others)));
        }

        Place();

        float Inside() => (body is ScrollContainer ? body.GetChild<Control>(0) : body).GetCombinedMinimumSize().Y;

        // Whatever can be scrolled needs no more than a few lines. All of the first screen should show, though.
        Vector2 Needed()
        {
            Vector2 all = _panel.GetCombinedMinimumSize();
            return body is ScrollContainer && !_isTitle
                ? all - new Vector2(0, body.GetCombinedMinimumSize().Y - Math.Min(LeastScrolled, body.GetChild<Control>(0).GetCombinedMinimumSize().Y))
                : all;
        }
    }

    private void GiveAir()
    {
        _panel.Theme = _isWide ? _wideButtons : null;
        int between = _isWide ? 8 : 4;
        if (_isTitle)
        {
            _panel.SetBox("panel", TitlePage.Around(Size));
            _line!.Hide();
            _answers!.Hide();
            TitlePage.Write(_heading!, Size, _isWide);
            if (_picture is not null)
            {
                TitlePage.Fit(_picture, _heading!, Size);
            }

            TitlePage.Arrange(_body!.GetChild<Control>(0), _isWide);
            _content.AddThemeConstantOverride("separation", between);
            return;
        }

        _panel.SetBox("panel", _isWide ? _wide : _narrow);
        _line!.Visible = _isWide;
        _gap!.Visible = _isWide && (_body is not ScrollContainer || _body.GetChild<Control>(0).GetCombinedMinimumSize().Y > 0);
        _content.CustomMinimumSize = new Vector2(_isWide && _aside is null ? WideText : UsualText, 0);
        _content.AddThemeConstantOverride("separation", between);
        _answers!.AddThemeConstantOverride("margin_top", _isWide ? 14 : 0);
        foreach (BoxContainer row in _answers.FindChildren("*", nameof(BoxContainer), recursive: true, owned: false).OfType<BoxContainer>())
        {
            row.AddThemeConstantOverride("separation", between);
        }
    }

    /// <summary>In the middle, or in the middle of the third of the screen on one side. The first screen begins in the upper left.</summary>
    private void Place()
    {
        if (_isTitle)
        {
            _panel.GrowHorizontal = GrowDirection.End;
            _panel.SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft);
            return;
        }

        // A container grows with its content, but shrinks only when told to.
        if (_aside is not { } aside)
        {
            _panel.GrowHorizontal = GrowDirection.Both;
            _panel.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
            return;
        }

        float width = _panel.GetCombinedMinimumSize().X;
        float edge = Math.Max((Size.X / 6) - (width / 2), Math.Min(_isWide ? Aside : Aside / 3, (Size.X - width) / 2));
        _panel.GrowHorizontal = aside.IsOnTheLeft ? GrowDirection.End : GrowDirection.Begin;
        _panel.SetAnchorsAndOffsetsPreset(aside.IsOnTheLeft ? LayoutPreset.CenterLeft : LayoutPreset.CenterRight, LayoutPresetMode.Minsize, (int)edge);
        _panel.OffsetTop += _top / 2;
        _panel.OffsetBottom += _top / 2;
        Rect2 beside = new(aside.IsOnTheLeft ? edge + width : 0, 0, Size.X - edge - width, Size.Y);
        if (beside != _beside)
        {
            _beside = beside;
            aside.Placed(beside);
        }
    }

    /// <summary>Content, maps and saves can be broken. That is told on the screen, and can be tried again once the file is repaired.</summary>
    /// <param name="back">Null on the start screen, which has nothing behind it.</param>
    public void Try<T>(string failure, Func<T> create, Action<T> goOn, Action? back) => Finish(failure, create, goOn, () => Try(failure, create, goOn, back), back);

    /// <summary>The same for what takes a while. A sign says so meanwhile, and nobody can do anything else.</summary>
    /// <param name="what">What the player is waiting for.</param>
    /// <param name="prepare">Gives back what runs beside the game. That must not touch anything on the screen.</param>
    public void Load<T>(string what, string failure, Func<Func<T>> prepare, Action<T> goOn, Action? back)
    {
        Task<T> work = Task.Run(prepare());
        ProgressBar bar = new() { Indeterminate = true, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 14) };
        Ask(what, string.Empty, onEscape: null, bar);
        _waited = 0;
        _load = (work, () => Finish(failure, () => work.GetAwaiter().GetResult(), goOn, () => Load(what, failure, prepare, goOn, back), back));
    }

    private void Finish<T>(string failure, Func<T> create, Action<T> goOn, Action again, Action? back)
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
                ("Try again", again),
                back is null ? (Quit, () => GetTree().Quit()) : ("Back", back));
            return;
        }

        goOn(created);
    }

    /// <summary>As many problems as fit on the screen. Whoever shows them writes all of them into the log.</summary>
    public static string FirstOf(IReadOnlyCollection<string> problems) => string.Join('\n', problems.Take(MostProblemsShown))
        + (problems.Count > MostProblemsShown ? $"\nand {problems.Count - MostProblemsShown} more, all listed in the log." : string.Empty);

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!Visible || (!IsLoading && (@event.IsActionPressed("quick_save") || @event.IsActionPressed("quick_load") || (_isTitle && @event is InputEventKey { PhysicalKeycode: Key.F1 }))))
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
