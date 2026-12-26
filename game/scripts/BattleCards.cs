using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Godot;

namespace Covenant.Game;

/// <summary>
/// The squads of one side of a battle as cards, at one end of the orders or right above them. They say at any time how the
/// battle stands, and whoever is hard to click in a crowd can be selected, attacked or aimed at here.
/// </summary>
internal sealed partial class BattleCards : Control
{
    /// <summary>Room for the bar with which a long list scrolls.</summary>
    private const float BarWidth = 8;
    private readonly bool _isOurs;
    private readonly PanelFrame _frame = new(0);
    private bool _hasFrame;
    private readonly List<Card> _cards = [];
    private readonly VScrollBar _bar = new() { Step = 1, Visible = false };
    private BattleView? _view;

    /// <summary>The order of the cards: that of the squads, but with those who are gone at the end of a list that scrolls.</summary>
    private Card[] _order = [];
    private int _columns = 1;
    private int _selected = -1;

    /// <summary>How many of the squads of the battle have been looked at, those of both sides.</summary>
    private int _seen;

    /// <param name="isOurs">Whether it shows the side of the player, at the left. The others stand at the right.</param>
    public BattleCards(bool isOurs)
    {
        _isOurs = isOurs;
        MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_bar);
        Hide();
    }

    /// <summary>What a card shows for so many of a squad, and what it says while the mouse rests on it.</summary>
    public required Func<SquadLeft, (SquadState State, string Hint)> Describe { get; init; }

    /// <summary>The squad whose card is under the mouse.</summary>
    public BattleSquad? Hovered => IsVisibleInTree() && GetViewport().GuiGetHoveredControl() is Card card && card.GetParent() == this ? card.Squad : null;

    /// <summary>For the test.</summary>
    internal IEnumerable<(BattleSquad Squad, Rect2 Box, bool IsMarked)> Cards => InSight.Select(card => (card.Squad, card.GetGlobalRect(), card.IsMarked));

    /// <summary>For the test: the card itself, which explains the squad.</summary>
    internal Control CardOf(BattleSquad squad) => _cards.Single(card => card.Squad == squad);

    /// <summary>For the test: where the cards have their numbers and signs.</summary>
    internal IEnumerable<Rect2> Signs => InSight.Select(card => card.Signs);

    /// <summary>For the test: the bar with which a long list scrolls.</summary>
    internal VScrollBar Bar => _bar;

    /// <summary>For how many squads the cards get room. Everybody else scrolls.</summary>
    public int Count => Math.Min(_cards.Count, CardLayout.Most);

    /// <summary>What a list that scrolls has less for its cards.</summary>
    public float RoomForBar => _cards.Count > CardLayout.Most ? BarWidth + CardLayout.Gap : 0;

    private IEnumerable<Card> InSight => _order.Where(card => card.Visible);

    /// <summary>Shows how the squads are now.</summary>
    public void Refresh(BattleView view)
    {
        if (_view != view)
        {
            _view = view;
            foreach (Card card in _cards)
            {
                RemoveChild(card);
                card.QueueFree();
            }

            _cards.Clear();
            _order = [];
            (_bar.Value, _selected, _seen) = (0, -1, 0);
            Show();
        }

        // More of them can come while the battle goes on. Each takes the place of somebody who has fallen or left.
        for (; _seen < view.Battle.Squads.Count; _seen++)
        {
            BattleSquad squad = view.Battle.Squads[_seen];
            if ((squad.Side == view.Side) == _isOurs)
            {
                Put(new Card(view, squad, Describe));
            }
        }

        PutInOrder();

        // The card under the mouse lies on top of its neighbours, so that all of it can be seen.
        BattleSquad? hovered = Hovered;
        for (int number = 0; number < _order.Length; number++)
        {
            Card card = _order[number];
            card.Refresh();
            int place = card.Squad == hovered ? _cards.Count : hovered is null ? number + 1 : card.GetIndex();
            if (card.GetIndex() != place)
            {
                MoveChild(card, place);
            }
        }
    }

    /// <summary>
    /// In a list that scrolls, those who can still fight come first. Nobody changes places while the mouse is there, or a click could
    /// mean somebody else. Whoever is selected out on the field comes into sight.
    /// </summary>
    private void PutInOrder()
    {
        bool isLong = _cards.Count > CardLayout.Most;
        bool isMouseHere = GetViewport().GuiGetHoveredControl() is { } under && (under == this || IsAncestorOf(under));
        if (_order.Length != _cards.Count || (isLong && !isMouseHere))
        {
            _order = isLong ? [.. _cards.OrderBy(card => !card.Squad.IsActive)] : [.. _cards];
        }

        int selected = _view!.SelectedSquads.Count > 0 ? _view.SelectedSquads.Min() : -1;
        if (selected != _selected)
        {
            _selected = selected;
            int place = Array.FindIndex(_order, card => card.Squad.Index == selected);
            if (place >= 0 && !_order[place].Visible)
            {
                _bar.Value = place / _columns;
            }
        }
    }

    /// <summary>The wheel moves a list that scrolls by one row, and not the view of the field.</summary>
    public override void _GuiInput(InputEvent @event)
    {
        if (_bar.Visible && @event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel)
        {
            _bar.Value += wheel.ButtonIndex == MouseButton.WheelUp ? -1 : 1;
            AcceptEvent();
        }
    }

    private void Put(Card card)
    {
        if (_cards.FindIndex(other => !other.Squad.IsActive) is >= 0 and int place)
        {
            // In a list that scrolls the others stay where they are, too.
            if (Array.IndexOf(_order, _cards[place]) is >= 0 and int shown)
            {
                _order[shown] = card;
            }

            RemoveChild(_cards[place]);
            _cards[place].QueueFree();
            _cards[place] = card;
        }
        else
        {
            _cards.Add(card);
        }

        AddChild(card);
    }

    /// <summary>Puts the cards at the outer end of the room that they have, one after the other, in one row or several.</summary>
    /// <param name="room">Beside the orders, or above them and beside the actions of the selected squads.</param>
    /// <param name="hasFrame">Whether they stand in a frame that fills the height of the room.</param>
    public void Place(CardLayout layout, Rect2 room, bool hasFrame)
    {
        float margin = hasFrame ? CardLayout.Margin : CardLayout.Gap;
        float step = layout.Columns < 2 ? 0 : Math.Min(layout.Card.X + CardLayout.Gap, (room.Size.X - (2 * margin) - RoomForBar - layout.Card.X) / (layout.Columns - 1));
        float width = layout.Card.X + (step * (layout.Columns - 1)) + RoomForBar;
        Vector2 size = hasFrame ? new Vector2(width + (2 * margin), room.Size.Y) : new Vector2(width, layout.Height);
        float outer = hasFrame ? 0 : margin;
        if (_hasFrame != hasFrame || size != Size)
        {
            _hasFrame = hasFrame;
            QueueRedraw();
        }

        // A click between the cards would otherwise reach the battlefield and select nobody, and the wheel would move the view.
        MouseFilter = hasFrame || _bar.Visible ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        Size = size;
        Position = new Vector2(_isOurs ? room.Position.X + outer : room.End.X - outer - size.X, room.End.Y - outer - size.Y);
        Vector2 first = hasFrame ? new Vector2(margin, size.Y - margin - layout.Height) : Vector2.Zero;
        _columns = layout.Columns;
        int rows = (_order.Length + _columns - 1) / _columns;
        (_bar.MaxValue, _bar.Page, _bar.Visible) = (rows, layout.Rows, rows > layout.Rows);
        _bar.Size = new Vector2(BarWidth, layout.Height);
        _bar.Position = first + new Vector2(_isOurs ? width - BarWidth : 0, 0);
        for (int number = 0; number < _order.Length; number++)
        {
            Card card = _order[number];
            (int column, int row) = (number % _columns, (number / _columns) - (int)_bar.Value);
            card.Visible = row >= 0 && row < layout.Rows;
            card.Size = layout.Card;

            // The next one in the row lies on top of it.
            float covered = column == _columns - 1 || number == _order.Length - 1 ? 0 : Math.Max(0, layout.Card.X - step);
            card.Covered = _isOurs ? (0, covered) : (covered, 0);
            card.Position = first + new Vector2(_isOurs ? column * step : width - layout.Card.X - (column * step), row * (layout.Card.Y + CardLayout.Gap));
        }
    }

    public override void _Draw()
    {
        if (_hasFrame)
        {
            DrawStyleBox(_frame, new Rect2(Vector2.Zero, Size));
        }
    }

    /// <summary>A squad with a sign for its order, and with a frame while it is selected or something is about to happen to it.</summary>
    private sealed partial class Card : Control
    {
        private readonly BattleView _view;
        private readonly Func<SquadLeft, (SquadState State, string Hint)> _describe;
        private readonly SquadCard _card = new(isChoice: false, isLarge: false) { IsGrowing = true, MouseFilter = MouseFilterEnum.Ignore };
        private readonly Control _over = new() { MouseFilter = MouseFilterEnum.Ignore };
        private (SquadLeft Left, bool HasEscaped, bool IsInSight, string Helping, float Height)? _shown;
        private (Color? Frame, OrderKind Order) _marks;

        public Card(BattleView view, BattleSquad squad, Func<SquadLeft, (SquadState State, string Hint)> describe)
        {
            (_view, Squad, _describe) = (view, squad, describe);
            AddChild(_card);
            AddChild(_over);
            _card.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            _over.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            _over.Draw += DrawMarks;
            _over.Resized += _over.QueueRedraw;
        }

        public BattleSquad Squad { get; }

        public bool IsMarked => _marks.Frame is not null;

        /// <summary>Where its numbers and signs are on the screen.</summary>
        public Rect2 Signs => new(GlobalPosition + _card.Clear.Position, _card.Clear.Size);

        /// <summary>How much of its left and of its right side lies under other cards.</summary>
        public (float Left, float Right) Covered
        {
            set
            {
                if (_card.Covered != value)
                {
                    _card.Covered = value;
                    _over.QueueRedraw();
                }
            }
        }

        public void Refresh()
        {
            BattleFigure[] alive = [.. Squad.Figures.Where(figure => figure.IsAlive)];
            SquadLeft left = new(Squad.SquadId, Squad.Level, alive.Length, alive.Sum(figure => figure.Health), Squad.Mana, Squad.IsInjured);
            bool isInSight = _view.IsInSight(Squad);
            string helping = AbilityText.Helping(Squad);

            // How much an explanation says depends on the room for it, and that changes with the size of the text.
            float height = Widgets.ScreenHeight;
            if (_shown != (left, Squad.HasEscaped, isInSight, helping, height))
            {
                _shown = (left, Squad.HasEscaped, isInSight, helping, height);
                (SquadState state, string hint) = _describe(left);
                _card.Show(state with { IsDead = Squad.IsDown && !Squad.IsInjured });
                TooltipText = Squad.HasEscaped ? $"{hint}\nHas left the field."
                    : !isInSight ? $"{hint}\nHidden. Nobody sees where they are."
                    : helping.Length > 0 ? $"{hint}\n{helping}"
                    : hint;
                Modulate = Squad.HasEscaped || !isInSight ? new Color(1, 1, 1, 0.45f) : Colors.White;
            }

            bool isOurs = Squad.Side == _view.Side;
            Color? frame = !Squad.IsActive || _view.Battle.IsOver ? null
                : _view.LightOn(Squad) is { } light ? light
                : _view.Pointed == Squad ? Widgets.Gilt
                : _view.SelectedSquads.Contains(Squad.Index) ? Colors.White
                : null;

            // Nobody knows what the others have been told, and the captains tell nobody what they do.
            OrderKind order = isOurs && Squad.IsActive && !_view.IsAutomatic ? Squad.Order.Kind : OrderKind.Guard;
            if (_marks != (frame, order))
            {
                _marks = (frame, order);
                _over.QueueRedraw();
            }
        }

        /// <summary>The same buttons mean the same as on the squad itself, out on the field.</summary>
        public override void _GuiInput(InputEvent @event)
        {
            if (@event is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } click)
            {
                return;
            }

            AcceptEvent();
            if (_view.Battle.IsOver)
            {
                _view.Leave();
            }
            else if (click.ButtonIndex == MouseButton.Right)
            {
                if (_view.AimedSpell is not null)
                {
                    _view.Aim(null);
                }
                else if (Squad.Side != _view.Side && Squad.IsActive)
                {
                    _view.Attack(Squad);
                }
            }
            else if (_view.AimedSpell is not null)
            {
                _view.CastOn(Squad);
            }
            else if (Squad.Side == _view.Side && Squad.IsActive)
            {
                _view.Select(Squad, isAdding: click.ShiftPressed);
                if (click.DoubleClick)
                {
                    _view.LookAt(Squad);
                }
            }
            else if (click.DoubleClick)
            {
                _view.LookAt(Squad);
            }
        }

        private void DrawMarks()
        {
            if (_marks.Frame is { } frame)
            {
                _over.DrawRect(new Rect2(Vector2.One, Size - (2 * Vector2.One)), Colors.Black, filled: false, width: 4);
                _over.DrawRect(new Rect2(Vector2.One, Size - (2 * Vector2.One)), frame, filled: false, width: 2);
            }

            if (_marks.Order != OrderKind.Guard)
            {
                float scale = _card.Scaling;
                OrderSign.Draw(_over, _marks.Order, Size - new Vector2(_card.Covered.Right, 0) - (new Vector2(11, 19) * scale), scale);
            }
        }
    }
}
