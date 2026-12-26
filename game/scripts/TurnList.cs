using Godot;

namespace Covenant.Game;

internal enum TurnRowKind
{
    /// <summary>Somebody who could attack. It always stays in sight.</summary>
    Danger,

    /// <summary>Something that has happened since the last turn of the player.</summary>
    News,

    /// <summary>A champion can learn something. That never has to be in this turn.</summary>
    Skill,

    /// <summary>Something that can still be done in this turn.</summary>
    Order,

    /// <summary>Something that goes on by itself, and when it is done.</summary>
    UnderWay,

    /// <summary>How the game is won. It always stays in sight.</summary>
    Victory,

    /// <summary>Something that is worth doing in the next turns.</summary>
    Goal,
}

/// <param name="Hint">Why it matters, or the whole text if it is too long for the row.</param>
/// <param name="Pressed">Shows what the row is about. Null if there is nothing to show.</param>
/// <param name="Hide">Takes the row away. Null if only doing it does that.</param>
internal sealed record TurnRow(TurnRowKind Kind, string Text, string Hint, Action? Pressed, Action? Hide = null)
{
    /// <summary>A second line in small letters. Empty without one.</summary>
    public string Detail { get; init; } = string.Empty;

    /// <summary>What the explanation says about <see cref="Hide"/>.</summary>
    public string AboutHide { get; init; } = "A right-click hides this.";

    /// <summary>The same for the question before a turn ends, which has one line for it.</summary>
    public string InOneLine { get; init; } = Text;

    /// <summary>Whether it stays in sight, however long the list is, and also while the list is folded away.</summary>
    public bool IsPinned => Kind is TurnRowKind.Danger or TurnRowKind.Victory;

    /// <summary>Whether it can be done now. The first of them shows while the list is folded away, if there is room for it.</summary>
    public bool IsToDo => Kind is TurnRowKind.Skill or TurnRowKind.Order;

    /// <summary>The same in one line. Its explanation says what the second one did.</summary>
    public TurnRow Shortened => Detail.Length == 0 ? this : this with { Detail = string.Empty, Hint = $"{Text}\n{Detail}\n{Hint}" };
}

/// <summary>
/// What has happened, what is left to do in this turn, and what to do next, one row each. A click shows what a row is about. In a
/// small window, or with large text, it is a single button with only the most important rows below it until the player opens it. Then
/// all rows are there, and those for which there is no room scroll.
/// </summary>
internal sealed partial class TurnList : PanelContainer
{
    /// <summary>More of them at once would be a wall of text.</summary>
    private const int MostRows = 6;
    private const int RowWidth = 276;
    private const int RowHeight = 24;

    /// <summary>How much higher a row is with a second line.</summary>
    private const int DetailHeight = 17;

    /// <summary>Whoever has less room than this beside the other panels sees the list only when they ask for it.</summary>
    private static readonly Vector2 Roomy = new(560, 160);

    private readonly VBoxContainer _lines = new();

    /// <summary>All rows can be more than there is room for.</summary>
    private readonly ScrollContainer _scroll = new() { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };

    /// <summary>What there is to do. In a small window it is only shown when the player asks for it, below what always stays in sight.</summary>
    private readonly Button _title;
    private IReadOnlyList<TurnRow> _rows = [];
    private bool _isOpen;

    /// <summary>Whether there is so little room that the player sees the whole list only after a click on the button above it.</summary>
    private bool _isFolded;
    private bool _showsAll;
    private bool _isAway;
    private Rect2 _area;

    public TurnList()
    {
        this.SetBox("panel", new PanelFrame());
        _title = Widgets.Toggle(string.Empty, () =>
        {
            // Whether there is little room has nothing to do with it. The panels only make some for the open list a moment later.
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

    /// <summary>How much of the height of that part is only free because somebody has made room for the open list.</summary>
    public required Func<float> RoomMade { get; init; }

    /// <summary>
    /// Whether the player has opened the list where it does not fit, so that it needs as much height as it can have. Once somebody has made
    /// room it has to fit by a trace more, or the two could take turns for ever.
    /// </summary>
    public bool NeedsRoom => IsUnfolded && RoomMade() is var made && _rows.Sum(HeightOf) > RoomWithin(_area.Size.Y - made) - (made > 0 ? 2 : 0);

    /// <summary>How wide it is at least.</summary>
    public float LeastWidth => RowWidth + GetThemeStylebox("panel").GetMinimumSize().X;

    /// <summary>Whether it makes room for something else. Afterwards it is as it was, folded or not.</summary>
    public bool IsAway
    {
        get => _isAway;
        set
        {
            _isAway = value;
            if (_rows.Count > 0)
            {
                Measure();
                Fill();
            }
        }
    }

    /// <summary>What there is to read right now, also what does not fit or is folded away.</summary>
    internal IReadOnlyList<TurnRow> Rows => _rows;

    /// <summary>Whether the player has opened the list where there is little room for it.</summary>
    private bool IsUnfolded => _isFolded && _isOpen;

    public override void _Process(double delta)
    {
        if (_rows.Count > 0 && FreeArea() != _area)
        {
            Measure();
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

        Measure();
        Fill();

        static (TurnRowKind Kind, string Text, string Detail, string Hint, bool IsButton) Words(TurnRow row) => (row.Kind, row.Text, row.Detail, row.Hint, row.Pressed is not null);
    }

    private void Measure()
    {
        _area = FreeArea();
        _isFolded = _area.Size.X < Roomy.X || _area.Size.Y - RoomMade() < Roomy.Y;
    }

    private void Fill()
    {
        foreach (Node line in _lines.GetChildren())
        {
            _lines.RemoveChild(line);
            line.QueueFree();
        }

        _title.Visible = _isFolded;
        _title.Text = $"To do: {_rows.Count}";
        _title.SetPressedNoSignal(_isOpen);

        float room = RoomWithin(_area.Size.Y);
        bool isClosed = _isFolded && !_isOpen;

        // An army in sight and how to win can need more room than there is. Then their second lines go first.
        bool isShort = isClosed && _rows.Where(row => row.IsPinned).Sum(HeightOf) > room;
        List<int> shown = [.. isClosed ? FoldedWithin(room, isShort) : RowsWithin(room)];
        foreach (int row in shown)
        {
            _lines.AddChild(new RowButton(isShort ? _rows[row].Shortened : _rows[row], () => _rows[row].Pressed?.Invoke(), () => _rows[row].Hide?.Invoke()));
        }

        float height = shown.Sum(row => HeightOf(isShort ? _rows[row].Shortened : _rows[row]));
        if (shown.Count < _rows.Count && !isClosed)
        {
            TurnRow more = new(TurnRowKind.Goal, $"and {_rows.Count - shown.Count} more", string.Join('\n', _rows.Where((_, row) => !shown.Contains(row)).Select(row => row.Text)), ShowAll);
            _lines.AddChild(new RowButton(more, ShowAll, () => { }));
            height += RowHeight;
        }

        _scroll.Visible = height > 0 && room >= RowHeight;
        _scroll.CustomMinimumSize = new Vector2(0, Math.Min(height, room));

        // It shrinks again when there is less to show, and stays away where it would cover something else.
        ResetSize();
        Position = _area.Position;
        Vector2 size = GetCombinedMinimumSize();
        Visible = !_isAway && size.X <= _area.Size.X && size.Y <= _area.Size.Y;
    }

    /// <summary>
    /// How high the rows can be. Around them are the frame, and the title above them if there is one. With large text the area ends between
    /// two points, and rows that filled it to the last bit could come out a trace too high for it.
    /// </summary>
    private float RoomWithin(float height) => MathF.Floor(height - GetThemeStylebox("panel").GetMinimumSize().Y - (_isFolded ? _title.GetCombinedMinimumSize().Y : 0));

    private static int HeightOf(TurnRow row) => RowHeight + (row.Detail.Length > 0 ? DetailHeight * row.Detail.Split('\n').Length : 0);

    /// <summary>
    /// The numbers of the rows to show, the first ones and what is pinned. The last line then says how many more there are. Where the list
    /// was folded away that line would take the room of another one, and whoever has opened it wants to read all of it.
    /// </summary>
    private IEnumerable<int> RowsWithin(float room)
    {
        if (_showsAll || IsUnfolded || (_rows.Count <= MostRows && _rows.Sum(HeightOf) <= room))
        {
            return Enumerable.Range(0, _rows.Count);
        }

        float left = room - RowHeight - _rows.Where(row => row.IsPinned).Sum(HeightOf);
        int most = MostRows - 1 - _rows.Count(row => row.IsPinned);
        int[] others = [.. Enumerable.Range(0, _rows.Count).Where(row => !_rows[row].IsPinned).Take(Math.Max(0, most)).TakeWhile(row => (left -= HeightOf(_rows[row])) >= 0)];
        return Enumerable.Range(0, _rows.Count).Where(row => _rows[row].IsPinned || others.Contains(row));
    }

    /// <summary>What shows while the list is folded away: what is pinned, and the first thing to do if there is still room for it.</summary>
    /// <param name="isShort">Whether they show without their second lines.</param>
    private IEnumerable<int> FoldedWithin(float room, bool isShort)
    {
        int[] pinned = [.. PinnedWithin(room, isShort)];
        float left = room - pinned.Sum(HeightOfRow);
        IEnumerable<int> next = Enumerable.Range(0, _rows.Count).Where(row => _rows[row].IsToDo).Take(1).Where(row => HeightOfRow(row) <= left);
        return pinned.Concat(next).Order();

        int HeightOfRow(int row) => HeightOf(isShort ? _rows[row].Shortened : _rows[row]);
    }

    /// <summary>What stays in sight while the list is folded away. If there is no room for all of it, how to win is worth the most.</summary>
    /// <param name="isShort">Whether they show without their second lines.</param>
    private IEnumerable<int> PinnedWithin(float room, bool isShort)
    {
        int[] pinned = [.. Enumerable.Range(0, _rows.Count).Where(row => _rows[row].IsPinned)];
        return pinned.Where((_, number) => pinned[number..].Sum(row => HeightOf(isShort ? _rows[row].Shortened : _rows[row])) <= room);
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
        private static readonly Color Pale = new("b4b9c4");
        private static readonly Color Alarm = new("d9573f");
        private readonly TurnRowKind _kind;

        /// <param name="press">What the row does by now, because the same button can stand for a newer one.</param>
        public RowButton(TurnRow row, Action press, Action hide)
        {
            _kind = row.Kind;
            Text = row.Text;

            // The row may be too narrow for the names of people and places.
            string[] all = [.. ((string[])[row.Hint.Length == 0 || row.Detail.Length > 0 ? row.Text : string.Empty, row.Detail, row.Hint, row.Hide is null ? string.Empty : row.AboutHide]).Where(part => part.Length > 0)];
            TooltipText = string.Join('\n', all);
            FocusMode = FocusModeEnum.None;
            Alignment = HorizontalAlignment.Left;
            ClipText = true;
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            CustomMinimumSize = new Vector2(RowWidth, HeightOf(row));
            foreach ((string state, Color fill) in ((string, Color)[])[("normal", Colors.Transparent), ("hover", new Color("4b5a73")), ("pressed", new Color("2f6299")), ("disabled", Colors.Transparent)])
            {
                StyleBoxFlat box = new() { BgColor = fill, ContentMarginLeft = RowHeight, ContentMarginRight = 4, ContentMarginBottom = HeightOf(row) - RowHeight };
                box.SetCornerRadiusAll(3);
                this.SetBox(state, box);
            }

            AddThemeFontSizeOverride("font_size", 15);
            AddThemeColorOverride("font_color", _kind switch { TurnRowKind.Danger => new Color("ff9d85"), TurnRowKind.News or TurnRowKind.Victory => Widgets.Gilt, TurnRowKind.Order or TurnRowKind.Skill => Colors.White, _ => Pale });
            if (row.Detail.Length > 0)
            {
                AddDetail(row.Detail);
            }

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

        /// <summary>The second line, below the text of the button, or a few of them.</summary>
        private void AddDetail(string text)
        {
            Label detail = new() { Text = text, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
            detail.AddThemeFontSizeOverride("font_size", 13);
            detail.AddThemeColorOverride("font_color", Pale);
            detail.AddThemeConstantOverride("line_spacing", -1);
            AddChild(detail);
            detail.SetAnchorsPreset(LayoutPreset.FullRect);
            (detail.OffsetLeft, detail.OffsetTop, detail.OffsetRight, detail.OffsetBottom) = (RowHeight, RowHeight - 3, -4, -2);
        }

        public override void _Draw()
        {
            Vector2 at = new(RowHeight / 2f, RowHeight / 2f);
            switch (_kind)
            {
                case TurnRowKind.Danger:
                    DrawColoredPolygon([at + new Vector2(0, -6), at + new Vector2(7, 6), at + new Vector2(-7, 6)], Alarm);
                    DrawLine(at + new Vector2(0, -2), at + new Vector2(0, 2), Colors.White, 1.8f);
                    DrawCircle(at + new Vector2(0, 4.2f), 1, Colors.White, antialiased: true);
                    break;
                case TurnRowKind.Victory:
                    // A small flag, like the ones above armies.
                    DrawLine(at + new Vector2(-4, -7), at + new Vector2(-4, 7), Widgets.Gilt, 1.6f, antialiased: true);
                    DrawColoredPolygon([at + new Vector2(-3, -6.5f), at + new Vector2(7, -3), at + new Vector2(-3, 0.5f)], Alarm);
                    break;
                case TurnRowKind.News:
                    // A horn would be too small to see, so it is a seal.
                    DrawCircle(at, 5.5f, Dark, antialiased: true);
                    DrawCircle(at, 4.5f, new Color("b8432f"), antialiased: true);
                    DrawCircle(at, 1.6f, new Color("f0b9a0"), antialiased: true);
                    break;
                case TurnRowKind.Skill:
                    // The same as on the card of the champion.
                    SquadCard.DrawPlus(this, at, 1);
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
