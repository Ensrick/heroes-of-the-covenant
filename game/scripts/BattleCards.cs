using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Godot;

namespace Covenant.Game;

/// <summary>
/// The squads of one side of a battle as small cards, in the row right above the orders. They say at any time how the battle
/// stands, and whoever is hard to click in a crowd can be selected, attacked or aimed at here.
/// </summary>
internal sealed partial class BattleCards : Control
{
    /// <summary>Between two cards, and around all of them. With little room the cards lie on each other like those in a hand.</summary>
    private const float Gap = 3;

    /// <summary>What a side needs at least, however many buttons stand between the two.</summary>
    public const float LeastWidth = 110;

    private static readonly Vector2 CardSize = new(40, 54);
    private readonly bool _isOurs;
    private readonly List<Card> _cards = [];
    private BattleView? _view;

    /// <param name="isOurs">Whether it shows the side of the player, at the left. The others stand at the right.</param>
    public BattleCards(bool isOurs)
    {
        _isOurs = isOurs;
        MouseFilter = MouseFilterEnum.Ignore;
        Hide();
    }

    /// <summary>What a card shows for so many of a squad, and what it says while the mouse rests on it.</summary>
    public required Func<SquadLeft, (SquadState State, string Hint)> Describe { get; init; }

    /// <summary>The squad whose card is under the mouse.</summary>
    public BattleSquad? Hovered => IsVisibleInTree() && GetViewport().GuiGetHoveredControl() is Card card && card.GetParent() == this ? card.Squad : null;

    /// <summary>For the test.</summary>
    internal IEnumerable<(BattleSquad Squad, Rect2 Box, bool IsMarked)> Cards => _cards.Select(card => (card.Squad, card.GetGlobalRect(), card.IsMarked));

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
            foreach (BattleSquad squad in view.Battle.Squads.Where(squad => (squad.Side == view.Side) == _isOurs))
            {
                Card card = new(view, squad, Describe) { Size = CardSize };
                _cards.Add(card);
                AddChild(card);
            }

            Show();
        }

        // The card under the mouse lies on top of its neighbours, so that all of it can be seen.
        BattleSquad? hovered = Hovered;
        for (int number = 0; number < _cards.Count; number++)
        {
            Card card = _cards[number];
            card.Refresh();
            int place = card.Squad == hovered ? _cards.Count - 1 : hovered is null ? number : card.GetIndex();
            if (card.GetIndex() != place)
            {
                MoveChild(card, place);
            }
        }
    }

    /// <summary>Puts the cards at the outer end of the room that they have, one after the other.</summary>
    /// <param name="room">Above the orders, and beside the actions of the selected squads.</param>
    public void Place(Rect2 room)
    {
        float step = _cards.Count < 2 ? 0 : Math.Min(CardSize.X + Gap, (room.Size.X - (2 * Gap) - CardSize.X) / (_cards.Count - 1));
        float width = CardSize.X + (step * Math.Max(0, _cards.Count - 1));
        Size = new Vector2(width, CardSize.Y);
        Position = new Vector2(_isOurs ? room.Position.X + Gap : room.End.X - Gap - width, room.End.Y - Gap - CardSize.Y);
        for (int number = 0; number < _cards.Count; number++)
        {
            _cards[number].Position = new Vector2(_isOurs ? number * step : width - CardSize.X - (number * step), 0);
        }
    }

    /// <summary>A squad with a sign for its order, and with a frame while it is selected or something is about to happen to it.</summary>
    private sealed partial class Card : Control
    {
        private static readonly Color Dark = new("14151a");
        private readonly BattleView _view;
        private readonly Func<SquadLeft, (SquadState State, string Hint)> _describe;
        private readonly SquadCard _card = new(isChoice: false, isLarge: false) { MouseFilter = MouseFilterEnum.Ignore };
        private readonly Control _over = new() { MouseFilter = MouseFilterEnum.Ignore };
        private (SquadLeft Left, bool HasEscaped)? _shown;
        private (Color? Frame, OrderKind Order) _marks;

        public Card(BattleView view, BattleSquad squad, Func<SquadLeft, (SquadState State, string Hint)> describe)
        {
            (_view, Squad, _describe) = (view, squad, describe);
            AddChild(_card);
            AddChild(_over);
            _card.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            _over.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            _over.Draw += DrawMarks;
        }

        public BattleSquad Squad { get; }

        public bool IsMarked => _marks.Frame is not null;

        public void Refresh()
        {
            BattleFigure[] alive = [.. Squad.Figures.Where(figure => figure.IsAlive)];
            SquadLeft left = new(Squad.SquadId, Squad.Level, alive.Length, alive.Sum(figure => figure.Health), Squad.Mana);
            if (_shown != (left, Squad.HasEscaped))
            {
                _shown = (left, Squad.HasEscaped);
                (SquadState state, string hint) = _describe(left);
                _card.Show(state);
                TooltipText = Squad.HasEscaped ? $"{hint}\nHas left the field." : hint;
                Modulate = Squad.HasEscaped ? new Color(1, 1, 1, 0.45f) : Colors.White;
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
                Vector2 middle = Size - new Vector2(11, 19);
                _over.DrawCircle(middle, 8, Dark, antialiased: true);
                DrawOrder(middle, BattleOrders.ColorOf(_marks.Order));
            }
        }

        /// <summary>An arrow, a sword, a shield, a star, or an arrow back.</summary>
        private void DrawOrder(Vector2 middle, Color color)
        {
            Vector2[] shape = _marks.Order switch
            {
                OrderKind.Attack => [new(4, -5), new(5, -4), new(-0.5f, 2), new(1, 3.5f), new(0, 4.5f), new(-1.5f, 3), new(-4, 5.5f), new(-5.5f, 4), new(-3, 1.5f), new(-4.5f, 0), new(-3.5f, -1), new(-2, 0.5f)],
                OrderKind.Hold => [new(-4, -4.5f), new(0, -3.5f), new(4, -4.5f), new(4, 0), new(2.5f, 3), new(0, 5), new(-2.5f, 3), new(-4, 0)],
                OrderKind.Cast => [.. Enumerable.Range(0, 8).Select(corner => Vector2.FromAngle(corner * Mathf.Tau / 8) * (corner % 2 == 0 ? 6 : 2.2f))],
                OrderKind.Retreat => [new(-5.5f, 0), new(-0.5f, -4.5f), new(-0.5f, -1.6f), new(5, -1.6f), new(5, 1.6f), new(-0.5f, 1.6f), new(-0.5f, 4.5f)],
                _ => [new(5.5f, 0), new(0.5f, 4.5f), new(0.5f, 1.6f), new(-5, 1.6f), new(-5, -1.6f), new(0.5f, -1.6f), new(0.5f, -4.5f)],
            };
            _over.DrawColoredPolygon([.. shape.Select(corner => middle + corner)], color);
        }
    }
}
