using Godot;

namespace Covenant.Game;

/// <summary>
/// All about one squad: how it looks, large and alive, and beside that what it is called, what there is to tell of it, its numbers, and what it
/// costs. Only the words can be scrolled. The numbers and the button below them are always in sight.
/// </summary>
internal sealed partial class UnitPanel : HBoxContainer
{
    /// <summary>With less room than this, everything is smaller and the lines stand closer.</summary>
    private const float Low = 380;
    private const float ShareOfFigure = 0.3f;
    private const float LeastFigure = 130;
    private const float MostFigure = 420;
    private const int UsualText = 16;
    private const int SmallText = 14;

    /// <summary>The lines of a text stand closer than elsewhere, with half a line between two paragraphs, so that a usual one is in sight as a whole.</summary>
    private const int CloserLines = -1;
    private const int CloserSmallLines = -2;
    private const int BetweenParagraphs = 11;

    /// <summary>Between the price and what there is to tell of the people.</summary>
    private const float AbovePeople = 6;
    private const string Paragraph = "\n\n";
    private static readonly Color Quiet = new("aeb3bd");
    private static readonly Color Words = new("c6cbd6");

    private readonly LargeFigure _figure;
    private readonly HFlowContainer _head = new();
    private readonly Label _title = Widgets.Heading(28);
    private readonly Label _about = new();
    private readonly Label _goodFor = LongLabel(Words);
    private readonly Label _story = LongLabel(Colors.White);
    private readonly Label _people = LongLabel(Quiet);
    private readonly Label _rest = LongLabel(Words);
    private readonly VBoxContainer _words = new();
    private readonly ScrollContainer _scroll;
    private readonly GridContainer _numbers = new() { Columns = 4 };
    private readonly GridContainer _price = new() { Columns = 2 };
    private readonly VBoxContainer _facts = new();
    private readonly Control _spare = new() { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };
    private readonly HBoxContainer _actions = new();
    private UnitPage? _sheet;
    private bool _isLow;

    public UnitPanel(LargeSheet sheets)
    {
        _figure = new LargeFigure(sheets);
        AddThemeConstantOverride("separation", 12);
        AddChild(_figure);
        _about.AddThemeColorOverride("font_color", Quiet);
        _about.VerticalAlignment = VerticalAlignment.Bottom;
        foreach (Label words in (Label[])[_goodFor, _people, _rest])
        {
            words.AddThemeFontSizeOverride("font_size", SmallText);
        }

        foreach ((Label words, int spacing) in ((Label, int)[])[(_story, CloserLines), (_people, CloserSmallLines)])
        {
            words.ParagraphSeparator = Paragraph;
            words.AddThemeConstantOverride("line_spacing", spacing);
            words.AddThemeConstantOverride("paragraph_spacing", BetweenParagraphs);
        }

        _head.AddThemeConstantOverride("h_separation", 14);
        _head.AddThemeConstantOverride("v_separation", 0);
        _head.AddChild(_title);
        _head.AddChild(_about);
        _words.AddThemeConstantOverride("separation", 10);
        foreach (Label words in (Label[])[_story, _people, _goodFor, _rest])
        {
            _words.AddChild(words);
        }

        _scroll = Widgets.Scroll(_words);
        (_scroll.SizeFlagsHorizontal, _scroll.SizeFlagsVertical) = (SizeFlags.ExpandFill, SizeFlags.ExpandFill);
        foreach (GridContainer grid in (GridContainer[])[_numbers, _price])
        {
            grid.AddThemeConstantOverride("h_separation", 10);
        }

        _facts.AddChild(_numbers);
        _facts.AddChild(new HSeparator());
        _facts.AddChild(_price);
        _facts.AddChild(_spare);
        _facts.AddChild(_actions);
        HBoxContainer below = new() { SizeFlagsVertical = SizeFlags.ExpandFill };
        below.AddThemeConstantOverride("separation", 16);
        below.AddChild(_scroll);
        below.AddChild(_facts);
        VBoxContainer right = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        right.AddChild(_head);
        right.AddChild(below);
        AddChild(right);
        Resized += FitFigure;
        _spare.Resized += PlacePeopleLater;
    }

    /// <summary>Closes the panel. Then a button for it stands beside the other one. A window has its own.</summary>
    public Action? Back { get; init; }

    /// <summary>Whom it shows, or null before anybody has been chosen.</summary>
    internal UnitPage? Sheet => _sheet;

    internal LargeFigure Figure => _figure;

    /// <summary>What the player can do with the squad, or null if there is nothing.</summary>
    internal ChoiceButton? Action { get; private set; }

    /// <summary>What can be scrolled.</summary>
    internal ScrollContainer Scrolled => _scroll;

    /// <summary>Whatever has to be in sight, however long the text is.</summary>
    internal IEnumerable<Control> Fixed => [_figure, _title, _about, _numbers, _price, _actions];

    /// <summary>For the test: what there is to tell of the squad and of its people.</summary>
    internal IEnumerable<Label> Texts => [_story, _people];

    public void Show(UnitPage sheet)
    {
        if (_sheet is null || _sheet.Title != sheet.Title || _sheet.About != sheet.About)
        {
            _scroll.ScrollVertical = 0;
        }

        _sheet = sheet;
        _figure.Show(sheet.Person, sheet.Pictures);
        (_title.Text, _about.Text, _goodFor.Text, _story.Text, _people.Text, _rest.Text) = (sheet.Title, sheet.About, sheet.GoodFor, sheet.Story, sheet.People, sheet.Rest);
        (_story.Visible, _people.Visible) = (sheet.Story.Length > 0, sheet.People.Length > 0);
        Action = null;
        Clear(_actions);
        if (sheet.Action is { } action)
        {
            Action = Widgets.Button(action, pressed => pressed());
            Action.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _actions.AddChild(Action);
        }

        if (Back is { } back)
        {
            _actions.AddChild(Widgets.Button("Back", back));
        }

        Fill();
        FitFigure();
        PlacePeopleLater();
    }

    /// <summary>
    /// Has to come before the panel gets its size. It cannot find out by itself, because what stands in it on a high screen would keep it high.
    /// </summary>
    /// <param name="height">How much room there is for it.</param>
    public void FitTo(float height)
    {
        if (height < Low == _isLow)
        {
            return;
        }

        _isLow = height < Low;
        _title.AddThemeFontSizeOverride("font_size", _isLow ? 22 : 28);
        _about.AddThemeFontSizeOverride("font_size", _isLow ? SmallText : UsualText);
        _facts.AddThemeConstantOverride("separation", _isLow ? 1 : 6);
        if (_sheet is not null)
        {
            Fill();
        }
    }

    /// <summary>Does what the button does, if it can be pressed.</summary>
    public void Act()
    {
        if (Action is { Disabled: false })
        {
            _sheet?.Action?.Pressed?.Invoke();
        }
    }

    private void Fill()
    {
        Clear(_numbers);
        Clear(_price);
        foreach ((GridContainer grid, IReadOnlyList<(string Name, string Value)> entries) in ((GridContainer, IReadOnlyList<(string Name, string Value)>)[])[(_numbers, _sheet!.Numbers), (_price, _sheet.Price)])
        {
            grid.AddThemeConstantOverride("v_separation", _isLow ? -3 : 2);
            foreach ((string name, string value) in entries)
            {
                grid.AddChild(Entry(name, Quiet));
                Label number = Entry(value, Colors.White);
                number.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                grid.AddChild(number);
            }
        }
    }

    private Label Entry(string text, Color color)
    {
        Label label = new() { Text = text };
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeFontSizeOverride("font_size", _isLow ? SmallText : UsualText);
        return label;
    }

    private void FitFigure() =>
        _figure.CustomMinimumSize = new Vector2(MathF.Round(Mathf.Clamp(Size.X * ShareOfFigure, LeastFigure, Math.Max(LeastFigure, Math.Min(MostFigure, Size.Y)))), 0);

    /// <summary>Only after everything else has its place, it shows how much room is left.</summary>
    private void PlacePeopleLater() => Callable.From(() =>
    {
        if (IsInstanceValid(this))
        {
            PlacePeople();
        }
    }).CallDeferred();

    /// <summary>What there is to tell of the people stands above the button if there is room for all of it, and otherwise below what there is to tell of the squad.</summary>
    private void PlacePeople()
    {
        Font font = _people.GetThemeFont("font");
        (float width, float line) = (_spare.Size.X, font.GetHeight(SmallText));
        float lines = MathF.Ceiling(font.GetMultilineStringSize(_people.Text, HorizontalAlignment.Left, width, SmallText).Y / line);
        float height = lines * (line + CloserSmallLines);
        Control into = AbovePeople + height <= _spare.Size.Y ? _spare : _words;
        if (_people.GetParent() != into)
        {
            _people.GetParent().RemoveChild(_people);
            into.AddChild(_people);
            if (into == _words)
            {
                _words.MoveChild(_people, _story.GetIndex() + 1);
            }
        }

        if (into == _spare)
        {
            (_people.Position, _people.Size) = (new Vector2(0, AbovePeople), new Vector2(width, height));
        }
    }

    private static Label LongLabel(Color color)
    {
        Label label = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    private static void Clear(Node parent)
    {
        foreach (Node child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }
}
