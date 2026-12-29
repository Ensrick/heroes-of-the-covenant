using Godot;

namespace Covenant.Game;

/// <summary>One squad in the panel of its army.</summary>
/// <param name="Id">Of the squad.</param>
/// <param name="IsMarching">Whether it comes along with the army.</param>
/// <param name="Hint">What the mouse reads there.</param>
internal readonly record struct ArmyCard(int Id, SquadState State, bool IsMarching, string Hint);

/// <summary>
/// The squads of the selected army in their order. A click on a card leaves the squad behind or takes it along, and with Shift
/// everybody up to the last one that was clicked. A double click shows all about the squad. Whoever drags a card to another place changes the order. For everybody who
/// cannot drag, a right-click takes a card up, and a click puts it down again. While a card is on its way, the others stand as
/// they will stand when it is put down. A large army scrolls, see <see cref="CardRows"/>.
/// </summary>
internal sealed partial class ArmyCards : ScrollContainer
{
    /// <summary>So many squads are in sight at once.</summary>
    public const int InSight = InARow * CardRows.InSight;
    private const int InARow = 6;
    private const float Height = 72;

    /// <summary>Beside the bar of a long list, cards are a little narrower, so that the panel hides no more of the map.</summary>
    private const float Width = 52;
    private const float WidthBesideBar = 50;

    /// <summary>This close to its upper or lower edge the list moves on while a card is on its way, by so many points in a second.</summary>
    private const float Edge = 14;
    private const float Pace = 300;
    private readonly GridContainer _grid = new() { Columns = InARow };
    private IReadOnlyList<ArmyCard> _squads = [];
    private int _army = -1;

    /// <summary>The squad that is on its way to another place, and that place.</summary>
    private int? _moved;
    private int _place;
    private bool _isDragged;
    private Vector2 _mouse;

    /// <summary>The squad of the last click, from which the next one with Shift counts.</summary>
    private int _clicked = -1;
    private bool _withShift;

    public ArmyCards()
    {
        HorizontalScrollMode = ScrollMode.Disabled;
        _grid.AddThemeConstantOverride("h_separation", CardRows.Gap);
        _grid.AddThemeConstantOverride("v_separation", CardRows.Gap);
        AddChild(_grid);
        SetProcess(false);
    }

    /// <summary>The player leaves squads behind or takes them along.</summary>
    public required Action<IReadOnlyList<int>, bool> Take { get; init; }

    /// <summary>The player gives a squad another place in the order.</summary>
    public required Action<int, int> Arrange { get; init; }

    /// <summary>The player wants to teach a champion something.</summary>
    public required Action<int> Learn { get; init; }

    /// <summary>The player wants to know all about a squad.</summary>
    public required Action<int> Look { get; init; }

    /// <summary>The player has taken up a card with a right-click, or null once they have put it back where it was.</summary>
    public required Action<int?> TakenUp { get; init; }

    /// <summary>The cards on show, in the order in which they stand now.</summary>
    public IEnumerable<SquadCard> Cards => _grid.GetChildren().OfType<SquadCard>().Where(card => card.Visible);

    /// <summary>Whether a card is on its way to another place.</summary>
    public bool IsArranging => _moved is not null;

    public void Show(int army, IReadOnlyList<ArmyCard> squads)
    {
        if (army != _army)
        {
            (_army, _clicked, ScrollVertical) = (army, -1, 0);
        }

        // Captains may answer while somebody holds a card. Only another order puts it back.
        if (!squads.Select(squad => squad.Id).SequenceEqual(_squads.Select(squad => squad.Id)))
        {
            LetGo();
        }

        _squads = squads;
        while (_grid.GetChildCount() < squads.Count)
        {
            AddCard();
        }

        bool isLong = CardRows.AreLong(squads.Count, InARow);
        CardRows.Fit(this, squads.Count, InARow, Height);
        foreach (SquadCard card in _grid.GetChildren().OfType<SquadCard>())
        {
            card.CustomMinimumSize = new Vector2(isLong ? WidthBesideBar : Width, Height);
        }

        Refresh();
    }

    public override void _Process(double delta)
    {
        // The engine turns this on once more when the list gets into the window, so asking is safer than turning it off before.
        Rect2 box = GetGlobalRect();
        if (IsArranging && box.Grow(Edge).HasPoint(_mouse))
        {
            int way = _mouse.Y < box.Position.Y + Edge ? -1 : _mouse.Y > box.End.Y - Edge ? 1 : 0;
            ScrollVertical += (int)Math.Round(way * Pace * delta);
            MoveTo(_mouse);
        }
    }

    /// <summary>
    /// A click anywhere else, or any key, puts a card back that the player has taken up. Keys open windows and end the turn, and
    /// nobody should come back from there with a card in the hand. Esc does nothing else then.
    /// </summary>
    public override void _Input(InputEvent @event)
    {
        _mouse = @event is InputEventMouse mouse ? mouse.Position : _mouse;
        if (_moved is null || _isDragged)
        {
            return;
        }

        if (@event is InputEventKey { Pressed: true } key)
        {
            if (key.Keycode == Key.Escape)
            {
                GetViewport().SetInputAsHandled();
            }

            PutBack();
        }
        else if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } && !GetGlobalRect().HasPoint(_mouse))
        {
            PutBack();
        }
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data) => _isDragged;

    public override void _DropData(Vector2 atPosition, Variant data) => PutDown();

    public override void _Notification(int what)
    {
        // Whoever still drags it then has not put it down in this list.
        if (_moved is not null && ((what == NotificationDragEnd && _isDragged) || (what == NotificationVisibilityChanged && !IsVisibleInTree())))
        {
            PutBack();
        }
    }

    private void AddCard()
    {
        int number = _grid.GetChildCount();
        SquadCard card = new(isChoice: true, isLarge: true) { Learn = () => Choose(number, Learn) };
        card.Toggled += isMarching => Choose(number, squad => TakeAll(squad, isMarching));
        card.GuiInput += input =>
        {
            if (input is not InputEventMouseButton { Pressed: true } click)
            {
                return;
            }

            if (click is { ButtonIndex: MouseButton.Left, DoubleClick: true } && _moved is null)
            {
                // The first click has left the squad behind or taken it along, and nobody meant that.
                card.AcceptEvent();
                int squad = _squads[number].Id;
                Take([squad], !_squads[number].IsMarching);
                Look(squad);
                return;
            }

            _withShift = click.ShiftPressed;
            if (click.ButtonIndex == MouseButton.Right && _squads.Count > 1)
            {
                card.AcceptEvent();
                if (_moved is null)
                {
                    TakeUp(number);
                    TakenUp(_moved);
                }
                else
                {
                    PutBack();
                }
            }
        };
        card.SetDragForwarding(
            Callable.From((Vector2 at) => Drag(number, at)),
            Callable.From((Vector2 _, Variant _) => _isDragged),
            Callable.From((Vector2 _, Variant _) => PutDown()));
        _grid.AddChild(card);
    }

    /// <summary>A click puts down whatever the player has taken up. Only without that it means the squad on the card.</summary>
    private void Choose(int number, Action<int> choice)
    {
        if (_moved is null)
        {
            choice(_squads[number].Id);
        }
        else
        {
            PutDown();
        }
    }

    private void TakeAll(int squad, bool isMarching)
    {
        int[] order = [.. _squads.Select(other => other.Id)];
        int here = Array.IndexOf(order, squad);
        int last = _withShift ? Array.IndexOf(order, _clicked) : -1;
        (int from, int to) = last < 0 ? (here, here) : (Math.Min(here, last), Math.Max(here, last));
        _clicked = squad;
        Take(order[from..(to + 1)], isMarching);
    }

    private Variant Drag(int number, Vector2 at)
    {
        if (_squads.Count < 2)
        {
            return default;
        }

        // Whoever has taken up a card with a right-click goes on with that one, and not with whoever stood there before.
        int held = _moved is { } taken ? _squads.Index().First(squad => squad.Item.Id == taken).Index : number;
        PutBack();
        _isDragged = true;
        TakeUp(held);

        // The card itself hangs on the mouse, where the player has taken hold of it.
        SquadCard card = new(isChoice: false, isLarge: true) { Position = -at, Size = new Vector2(Width, Height), MouseFilter = MouseFilterEnum.Ignore };
        card.Show(_squads[held].State);
        Control preview = new() { MouseFilter = MouseFilterEnum.Ignore };
        preview.AddChild(card);
        SetDragPreview(preview);
        return _squads[held].Id;
    }

    private void TakeUp(int number)
    {
        (_moved, _place) = (_squads[number].Id, number);
        SetProcess(true);
        Refresh();
    }

    private void LetGo()
    {
        (_moved, _isDragged) = (null, false);
        SetProcess(false);
    }

    private void PutBack()
    {
        // Nothing has been said about a card that is dragged.
        bool isTold = _moved is not null && !_isDragged;
        LetGo();
        Refresh();
        if (isTold)
        {
            TakenUp(null);
        }
    }

    private void PutDown()
    {
        MoveTo(_mouse);
        if (_moved is { } moved && _squads[_place].Id != moved)
        {
            LetGo();
            Arrange(moved, _place);
        }
        else
        {
            PutBack();
        }
    }

    /// <summary>The squad on its way stands where the mouse is, and the others make room.</summary>
    private void MoveTo(Vector2 mouse)
    {
        SquadCard[] cards = [.. Cards];
        int place = Enumerable.Range(0, cards.Length).MinBy(number => cards[number].GetGlobalRect().GetCenter().DistanceSquaredTo(mouse));
        if (place != _place && _moved is not null)
        {
            _place = place;
            Refresh();
        }
    }

    private void Refresh()
    {
        List<ArmyCard> order = [.. _squads];
        if (_moved is { } moved)
        {
            ArmyCard squad = order.Find(squad => squad.Id == moved);
            order.Remove(squad);
            order.Insert(Math.Min(_place, order.Count), squad);
        }

        foreach ((int number, SquadCard card) in _grid.GetChildren().OfType<SquadCard>().Index())
        {
            card.Visible = number < order.Count;
            if (card.Visible)
            {
                ArmyCard squad = order[number];
                card.SetPressedNoSignal(squad.IsMarching);
                card.Show(squad.State);
                card.TooltipText = squad.Hint;
                card.Modulate = squad.Id == _moved ? new Color(1, 1, 1, 0.5f) : Colors.White;
            }
        }
    }
}
