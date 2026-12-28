using Godot;

namespace Covenant.Game;

/// <summary>
/// All about one squad: how it looks, large and alive, and beside that what it is called, what there is to tell of it, its numbers, and what it
/// costs. Only the words can be scrolled. The numbers and the button below them are always in sight.
/// </summary>
internal sealed partial class UnitPanel : HBoxContainer
{
    /// <summary>With less room than this, the lines stand closer and the name of the type beside the title.</summary>
    private const float Low = 330;
    private const float ShareOfFigure = 0.3f;
    private const float LeastFigure = 130;
    private const float MostFigure = 420;
    private const int SmallText = 14;
    private static readonly Color Quiet = new("aeb3bd");
    private static readonly Color Words = new("c6cbd6");

    private readonly LargeFigure _figure;
    private readonly BoxContainer _head = new() { Vertical = true };
    private readonly Label _title = Widgets.Heading(28);
    private readonly Label _about = new();
    private readonly Label _goodFor = LongLabel(Words);
    private readonly Label _story = LongLabel(Colors.White);
    private readonly Label _rest = LongLabel(Words);
    private readonly VBoxContainer _words = new();
    private readonly ScrollContainer _scroll;
    private readonly GridContainer _numbers = new() { Columns = 4 };
    private readonly GridContainer _price = new() { Columns = 2 };
    private readonly VBoxContainer _facts = new();
    private readonly MarginContainer _action = new();
    private UnitPage? _sheet;
    private bool _isLow;

    public UnitPanel(LargeSheet sheets)
    {
        _figure = new LargeFigure(sheets);
        AddThemeConstantOverride("separation", 12);
        AddChild(_figure);
        _about.AddThemeColorOverride("font_color", Quiet);
        _about.VerticalAlignment = VerticalAlignment.Bottom;
        foreach (Label words in (Label[])[_goodFor, _rest])
        {
            words.AddThemeFontSizeOverride("font_size", SmallText);
        }

        _head.AddThemeConstantOverride("separation", 0);
        _head.AddChild(_title);
        _head.AddChild(_about);
        _words.AddThemeConstantOverride("separation", 10);
        foreach (Label words in (Label[])[_story, _goodFor, _rest])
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
        _facts.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        _facts.AddChild(_action);
        HBoxContainer below = new() { SizeFlagsVertical = SizeFlags.ExpandFill };
        below.AddThemeConstantOverride("separation", 16);
        below.AddChild(_scroll);
        below.AddChild(_facts);
        VBoxContainer right = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        right.AddChild(_head);
        right.AddChild(below);
        AddChild(right);
        Resized += Fit;
    }

    /// <summary>Whom it shows, or null before anybody has been chosen.</summary>
    internal UnitPage? Sheet => _sheet;

    internal LargeFigure Figure => _figure;

    /// <summary>What the player can do with the squad, or null if there is nothing.</summary>
    internal ChoiceButton? Action { get; private set; }

    /// <summary>What can be scrolled.</summary>
    internal ScrollContainer Scrolled => _scroll;

    /// <summary>Whatever has to be in sight, however long the text is.</summary>
    internal IEnumerable<Control> Fixed => [_figure, _title, _about, _numbers, _price, _action];

    public void Show(UnitPage sheet)
    {
        if (_sheet is null || _sheet.Title != sheet.Title || _sheet.About != sheet.About)
        {
            _scroll.ScrollVertical = 0;
        }

        _sheet = sheet;
        _figure.Show(sheet.Person, sheet.Pictures);
        (_title.Text, _about.Text, _goodFor.Text, _story.Text, _rest.Text) = (sheet.Title, sheet.About, sheet.GoodFor, sheet.Story, sheet.Rest);
        _story.Visible = sheet.Story.Length > 0;
        Action = null;
        Clear(_action);
        if (sheet.Action is { } action)
        {
            Action = Widgets.Button(action, pressed => pressed());
            _action.AddChild(Action);
        }

        Fill();
        Fit();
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
            grid.AddThemeConstantOverride("v_separation", _isLow ? -1 : 2);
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
        label.AddThemeFontSizeOverride("font_size", _isLow ? SmallText : 16);
        return label;
    }

    private void Fit()
    {
        if (Size.Y < Low != _isLow)
        {
            _isLow = Size.Y < Low;
            _head.Vertical = !_isLow;
            _head.AddThemeConstantOverride("separation", _isLow ? 14 : 0);
            _title.AddThemeFontSizeOverride("font_size", _isLow ? 22 : 28);
            _about.AddThemeFontSizeOverride("font_size", _isLow ? SmallText : 16);
            _facts.AddThemeConstantOverride("separation", _isLow ? 1 : 6);
            if (_sheet is not null)
            {
                Fill();
            }
        }

        _figure.CustomMinimumSize = new Vector2(MathF.Round(Mathf.Clamp(Size.X * ShareOfFigure, LeastFigure, Math.Max(LeastFigure, Math.Min(MostFigure, Size.Y)))), 0);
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
