using Godot;

namespace Covenant.Game;

internal enum TurnRowKind
{
    /// <summary>Something that has happened since the last turn of the player.</summary>
    News,

    /// <summary>Something that can still be done in this turn.</summary>
    Order,

    /// <summary>Something that is worth doing in the next turns.</summary>
    Goal,
}

/// <param name="Hint">Why it matters, or the whole text if it is too long for the row.</param>
/// <param name="Pressed">Shows what the row is about. Null if there is nothing to show.</param>
/// <param name="Hide">Takes the row away. Null if only doing it does that.</param>
internal sealed record TurnRow(TurnRowKind Kind, string Text, string Hint, Action? Pressed, Action? Hide = null);

/// <summary>
/// What has happened, what is left to do in this turn, and what to do next, one row each. A click shows what a row is about. In a
/// small window, or with large text, it is a single button until the player opens it.
/// </summary>
internal sealed partial class TurnList : PanelContainer
{
    /// <summary>More of them at once would be a wall of text.</summary>
    private const int MostRows = 5;
    private const int RowWidth = 268;
    private const int RowHeight = 24;

    /// <summary>Whoever has less room than this beside the other panels sees the list only when they ask for it.</summary>
    private static readonly Vector2 Roomy = new(560, 160);

    private readonly VBoxContainer _lines = new();

    /// <summary>All rows can be more than there is room for.</summary>
    private readonly ScrollContainer _scroll = new() { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
    private readonly Button _title;
    private IReadOnlyList<TurnRow> _rows = [];
    private bool _isOpen;
    private bool _showsAll;
    private Rect2 _area;

    public TurnList()
    {
        AddThemeStyleboxOverride("panel", new PanelFrame());
        _title = Widgets.Toggle(string.Empty, () =>
        {
            _isOpen = !_isOpen;
            Fill();
        });
        _lines.AddThemeConstantOverride("separation", 0);
        VBoxContainer column = new();
        column.AddThemeConstantOverride("separation", 0);
        column.AddChild(_title);
        _scroll.AddChild(_lines);
        column.AddChild(_scroll);
        AddChild(column);
        Hide();
    }

    /// <summary>The part of the screen that no other panel needs.</summary>
    public required Func<Rect2> FreeArea { get; init; }

    /// <summary>What there is to read right now, also what does not fit or is folded away.</summary>
    internal IReadOnlyList<TurnRow> Rows => _rows;

    public override void _Process(double delta)
    {
        if (_rows.Count > 0 && FreeArea() is var area && area != _area)
        {
            _area = area;
            Fill();
        }
    }

    /// <summary>Shows these rows instead of those before, or nothing at all without any.</summary>
    public void Show(IReadOnlyList<TurnRow> rows)
    {
        // A button that the player is just pressing stays the same as long as it says the same.
        bool isSame = _rows.Select(Words).SequenceEqual(rows.Select(Words));
        _rows = rows;
        if (isSame)
        {
            return;
        }

        if (rows.Count == 0)
        {
            (_isOpen, _showsAll) = (false, false);
            Hide();
            return;
        }

        _area = FreeArea();
        Fill();

        static (TurnRowKind Kind, string Text, string Hint, bool IsButton) Words(TurnRow row) => (row.Kind, row.Text, row.Hint, row.Pressed is not null);
    }

    private void Fill()
    {
        foreach (Node line in _lines.GetChildren())
        {
            _lines.RemoveChild(line);
            line.QueueFree();
        }

        bool isFolded = _area.Size.X < Roomy.X || _area.Size.Y < Roomy.Y;
        _title.Visible = isFolded;
        _title.Text = $"To do: {_rows.Count}";
        _title.SetPressedNoSignal(_isOpen);

        // Around the rows are the frame, and the title above them if there is one.
        float room = _area.Size.Y - GetThemeStylebox("panel").GetMinimumSize().Y - (isFolded ? _title.GetCombinedMinimumSize().Y : 0);
        int most = (int)(room / RowHeight);
        _scroll.Visible = (!isFolded || _isOpen) && most > 0;
        if (_scroll.Visible)
        {
            int shown = _showsAll || _rows.Count <= Math.Min(most, MostRows) ? _rows.Count : Math.Min(most, MostRows) - 1;
            for (int number = 0; number < shown; number++)
            {
                int row = number;
                _lines.AddChild(new RowButton(_rows[row], () => _rows[row].Pressed?.Invoke(), () => _rows[row].Hide?.Invoke()));
            }

            if (shown < _rows.Count)
            {
                TurnRow more = new(TurnRowKind.Goal, $"and {_rows.Count - shown} more", string.Join('\n', _rows.Skip(shown).Select(row => row.Text)), ShowAll);
                _lines.AddChild(new RowButton(more, ShowAll, () => { }));
            }

            _scroll.CustomMinimumSize = new Vector2(0, Math.Min(_lines.GetChildCount(), most) * RowHeight);
        }

        // It shrinks again when there is less to show, and stays away where it would cover something else.
        ResetSize();
        Position = _area.Position;
        Vector2 size = GetCombinedMinimumSize();
        Visible = size.X <= _area.Size.X && size.Y <= _area.Size.Y;
    }

    private void ShowAll()
    {
        _showsAll = true;
        Fill();
    }

    /// <summary>One row with a sign for its kind.</summary>
    private sealed partial class RowButton : Button
    {
        private static readonly Color Dark = new("14151a");
        private readonly TurnRowKind _kind;

        /// <param name="press">What the row does by now, because the same button can stand for a newer one.</param>
        public RowButton(TurnRow row, Action press, Action hide)
        {
            _kind = row.Kind;
            Text = row.Text;
            TooltipText = (row.Hint.Length > 0 ? row.Hint : row.Text) + (row.Hide is null ? string.Empty : "\nA right-click hides this.");
            FocusMode = FocusModeEnum.None;
            Alignment = HorizontalAlignment.Left;
            ClipText = true;
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            CustomMinimumSize = new Vector2(RowWidth, RowHeight);
            foreach ((string state, Color fill) in ((string, Color)[])[("normal", Colors.Transparent), ("hover", new Color("4b5a73")), ("pressed", new Color("2f6299")), ("disabled", Colors.Transparent)])
            {
                StyleBoxFlat box = new() { BgColor = fill, ContentMarginLeft = RowHeight, ContentMarginRight = 4 };
                box.SetCornerRadiusAll(3);
                AddThemeStyleboxOverride(state, box);
            }

            AddThemeFontSizeOverride("font_size", 15);
            AddThemeColorOverride("font_color", _kind switch { TurnRowKind.News => Widgets.Gilt, TurnRowKind.Order => Colors.White, _ => new Color("b4b9c4") });
            if (row.Pressed is not null)
            {
                Pressed += press;
            }

            if (row.Hide is not null)
            {
                GuiInput += input =>
                {
                    if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right })
                    {
                        AcceptEvent();
                        hide();
                    }
                };
            }
        }

        public override void _Draw()
        {
            Vector2 at = new(RowHeight / 2f, Size.Y / 2);
            switch (_kind)
            {
                case TurnRowKind.News:
                    // A horn would be too small to see, so it is a seal.
                    DrawCircle(at, 5.5f, Dark, antialiased: true);
                    DrawCircle(at, 4.5f, new Color("b8432f"), antialiased: true);
                    DrawCircle(at, 1.6f, new Color("f0b9a0"), antialiased: true);
                    break;
                case TurnRowKind.Order:
                    DrawColoredPolygon([at + new Vector2(-4, -5.5f), at + new Vector2(5.5f, 0), at + new Vector2(-4, 5.5f)], Widgets.Gilt);
                    break;
                default:
                    DrawArc(at, 4, 0, Mathf.Tau, 16, new Color("8b8f99"), 1.5f, antialiased: true);
                    break;
            }
        }
    }
}
