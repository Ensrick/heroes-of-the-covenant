using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Numerics;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Shows one battle and turns clicks into squad orders. Figures are drawn between their last two
/// simulated positions, so movement is smooth at any speed.
/// </summary>
public partial class BattleView : Node2D
{
    private const float Tile = 40;
    private const int MostTicksPerFrame = 40;
    private const float DragThreshold = 8;

    private readonly HashSet<int> _selected = [];
    private readonly List<(Vector2 From, Vector2 To, double Age, double Life)> _shots = [];
    private readonly BattleAi _enemy = new(Battle.Defender);
    private readonly BattleAi _ally = new(Battle.Attacker);
    private BattleAi _opponent = null!;
    private BattleAi _autopilot = null!;
    private BattlePoint[] _previous = [];
    private double _pendingTicks;
    private Vector2? _dragStart;
    private Vector2 _dragEnd;
    private bool _hasMetEnemy;

    [Signal]
    public delegate void FinishedEventHandler();

    [Signal]
    public delegate void PauseChangedEventHandler();

    public Battle Battle { get; private set; } = null!;

    /// <summary>The side the player commands.</summary>
    public int Side { get; private set; }

    public bool IsPaused { get; private set; } = true;

    /// <summary>Lets the computer command the player's side as well.</summary>
    public bool IsAutomatic { get; set; }

    public IReadOnlyCollection<int> SelectedSquads => _selected;

    public GameSession Session { get; set; } = null!;

    public (int Attacker, int Defender) Owners { get; set; }

    /// <summary>The part of the screen that no bar covers.</summary>
    public Func<Rect2> FreeArea { get; set; } = null!;

    /// <summary>Where a point of the battlefield is on the screen.</summary>
    public Vector2 ToScreen(BattlePoint point)
    {
        (float scale, Vector2 offset) = Layout();
        return (ToField(point) * scale) + offset;
    }

    public void Begin(Battle battle, int side)
    {
        Battle = battle;
        Side = side;
        _opponent = side == Battle.Attacker ? _enemy : _ally;
        _autopilot = side == Battle.Attacker ? _ally : _enemy;
        _previous = [.. battle.Figures.Select(figure => figure.Position)];
        SelectAll();
    }

    public void SetPaused(bool isPaused)
    {
        IsPaused = isPaused;
        EmitSignal(SignalName.PauseChanged);
    }

    public void SelectAll()
    {
        _selected.Clear();
        _selected.UnionWith(Battle.Squads.Where(squad => squad.Side == Side && squad.IsActive).Select(squad => squad.Index));
    }

    public void Order(SquadOrder order)
    {
        foreach (int squad in _selected)
        {
            Battle.Give(new BattleCommand(Side, squad, order));
        }
    }

    public override void _Process(double delta)
    {
        if (!IsPaused && !Battle.IsOver)
        {
            _pendingTicks = Math.Min(_pendingTicks + (delta * Settings.BattleSpeed * Battle.TicksPerSecond), MostTicksPerFrame);
            while (_pendingTicks >= 1 && !Battle.IsOver && !IsPaused)
            {
                _pendingTicks--;
                Advance();
            }

            for (int index = 0; index < _shots.Count; index++)
            {
                _shots[index] = _shots[index] with { Age = _shots[index].Age + (delta * Settings.BattleSpeed) };
            }

            _shots.RemoveAll(shot => shot.Age >= shot.Life);
        }

        _selected.RemoveWhere(index => !Battle.Squads[index].IsActive);
        QueueRedraw();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button when button.Pressed:
                _dragStart = _dragEnd = button.Position;
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button when _dragStart is { } start:
                Select(start, button.Position, Input.IsKeyPressed(Key.Shift));
                _dragStart = null;
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } button:
                OrderAt(button.Position);
                break;
            case InputEventMouseMotion motion when _dragStart is not null:
                _dragEnd = motion.Position;
                break;
            default:
                return;
        }

        GetViewport().SetInputAsHandled();
    }

    public override void _Draw()
    {
        (float scale, Vector2 offset) = Layout();
        DrawSetTransform(offset, 0, Vector2.One * scale);
        DrawRect(new Rect2(0, 0, Battle.Arena.Width * Tile, Battle.Arena.Height * Tile), new Color("6b8f4e"));
        for (int index = 0; index < Battle.Arena.Width * Battle.Arena.Height; index++)
        {
            GridPoint cell = Battle.Arena.CellAt(index);
            if (!Battle.Arena.IsOpen(cell))
            {
                DrawRect(new Rect2(cell.X * Tile, cell.Y * Tile, Tile, Tile), new Color("6d665f"));
            }
        }

        foreach (BattleSquad squad in Battle.Squads)
        {
            DrawSquad(squad);
        }

        foreach ((Vector2 from, Vector2 to, double age, double life) in _shots)
        {
            Vector2 at = from.Lerp(to, (float)(age / life));
            DrawLine(at, at - ((to - from).Normalized() * 14), Colors.Black, 2);
        }

        if (_dragStart is { } start)
        {
            DrawSetTransform(Vector2.Zero);
            DrawRect(new Rect2(start, _dragEnd - start).Abs(), Colors.White, filled: false, width: 2);
        }
    }

    private static Vector2 ToField(BattlePoint point) => new Vector2(point.X, point.Y) * Tile / BattlePoint.Tile;

    private void Advance()
    {
        for (int id = 0; id < _previous.Length; id++)
        {
            _previous[id] = Battle.Figures[id].Position;
        }

        _opponent.Act(Battle);
        if (IsAutomatic)
        {
            _autopilot.Act(Battle);
        }

        foreach (BattleEvent happened in Battle.Step())
        {
            switch (happened)
            {
                case ShotFired shot:
                    Vector2 from = ToField(Battle.Figures[shot.ByFigure].Position);
                    Vector2 to = ToField(Battle.Figures[shot.AtFigure].Position);
                    Vector2 aside = (to - from).Normalized().Orthogonal() * Tile * (shot.ByFigure % 2 == 0 ? 1 : -1);
                    _shots.Add((from, shot.WillHit ? to : to + aside, 0, (double)shot.FlightTicks / Battle.TicksPerSecond));
                    break;
                case FigureHit when !_hasMetEnemy:
                    // Fast speeds would otherwise skip the moment where orders matter most.
                    _hasMetEnemy = true;
                    if (!IsAutomatic && Settings.BattleSpeed > 2)
                    {
                        SetPaused(true);
                    }

                    break;
                case BattleEnded:
                    EmitSignal(SignalName.Finished);
                    break;
                default:
                    break;
            }
        }
    }

    private (float Scale, Vector2 Offset) Layout()
    {
        Rect2 area = FreeArea();
        Vector2 field = new(Battle.Arena.Width * Tile, Battle.Arena.Height * Tile);
        float scale = Math.Min(area.Size.X / field.X, area.Size.Y / field.Y);
        return (scale, area.GetCenter() - (field * scale / 2));
    }

    private void Select(Vector2 from, Vector2 to, bool isAdding)
    {
        (float scale, Vector2 offset) = Layout();
        if (!isAdding)
        {
            _selected.Clear();
        }

        if (from.DistanceTo(to) < DragThreshold)
        {
            if (SquadNear((to - offset) / scale, isOurs: true) is { } clicked)
            {
                _selected.Add(clicked);
            }

            return;
        }

        Rect2 box = new Rect2((from - offset) / scale, (to - from) / scale).Abs();
        _selected.UnionWith(Battle.Squads
            .Where(squad => squad.Side == Side && squad.IsActive)
            .Where(squad => squad.Figures.Any(figure => figure.IsAlive && box.HasPoint(ToField(figure.Position))))
            .Select(squad => squad.Index));
    }

    /// <summary>The squad of the nearest living figure within one tile, or null.</summary>
    private int? SquadNear(Vector2 at, bool isOurs) => Battle.Squads
        .Where(squad => (squad.Side == Side) == isOurs && squad.IsActive)
        .SelectMany(squad => squad.Figures.Where(figure => figure.IsAlive).Select(figure => (squad.Index, Distance: at.DistanceTo(ToField(figure.Position)))))
        .Where(candidate => candidate.Distance < Tile)
        .OrderBy(candidate => candidate.Distance)
        .Select(candidate => (int?)candidate.Index)
        .FirstOrDefault();

    private void OrderAt(Vector2 screen)
    {
        (float scale, Vector2 offset) = Layout();
        Vector2 at = (screen - offset) / scale;
        if (SquadNear(at, isOurs: false) is { } target)
        {
            Order(SquadOrder.AttackSquad(target));
            return;
        }

        // Several squads keep their places relative to each other instead of piling onto one spot.
        BattlePoint goal = new((int)(at.X * BattlePoint.Tile / Tile), (int)(at.Y * BattlePoint.Tile / Tile));
        List<BattleSquad> squads = [.. _selected.Select(index => Battle.Squads[index]).Where(squad => squad.IsActive)];
        if (squads.Count == 0)
        {
            return;
        }

        int middleX = (int)squads.Average(squad => squad.Centre.X);
        int middleY = (int)squads.Average(squad => squad.Centre.Y);
        foreach (BattleSquad squad in squads)
        {
            BattlePoint place = new(goal.X + squad.Centre.X - middleX, goal.Y + squad.Centre.Y - middleY);
            Battle.Give(new BattleCommand(Side, squad.Index, SquadOrder.MoveTo(place)));
        }
    }

    private void DrawSquad(BattleSquad squad)
    {
        if (!squad.IsActive)
        {
            return;
        }

        Color color = Session.ColorOf(squad.Side == Battle.Attacker ? Owners.Attacker : Owners.Defender);
        float radius = squad.Unit.Radius * Tile / BattlePoint.Tile;
        foreach (BattleFigure figure in squad.Figures)
        {
            if (!figure.IsAlive)
            {
                continue;
            }

            float part = IsPaused ? 1 : (float)Math.Clamp(_pendingTicks, 0, 1);
            Vector2 step = ToField(figure.Position) - ToField(_previous[figure.Id]);
            Vector2 at = ToField(_previous[figure.Id]) + (step * part);
            if (Battle.IsCharging(figure))
            {
                DrawLine(at, at - (step.Normalized() * Tile * 2 * Battle.MomentumShare(figure) / FixedMath.Whole), color, radius);
            }
            else if (figure.IsBraced)
            {
                float spear = radius + (squad.Unit.Melee.Reach * Tile / BattlePoint.Tile);
                DrawLine(at, at + new Vector2(squad.Side == Battle.Attacker ? spear : -spear, 0), Colors.Black, 3);
            }

            // Whoever lies on the ground looks darker.
            DrawCircle(at, radius + 2, _selected.Contains(squad.Index) ? Colors.White : Colors.Black);
            DrawCircle(at, radius, figure.DownMs > 0 ? color.Darkened(0.5f) : color);
            Font font = ThemeDB.FallbackFont;
            Vector2 size = font.GetStringSize(squad.Unit.Glyph, fontSize: 14);
            DrawString(font, at + new Vector2(-size.X / 2, 5), squad.Unit.Glyph, fontSize: 14, modulate: Colors.Black);

            float health = (float)figure.Health / squad.MaximumHealth;
            Vector2 bar = at - new Vector2(radius, radius + 7);
            DrawRect(new Rect2(bar, new Vector2(radius * 2, 3)), Colors.Black);
            DrawRect(new Rect2(bar, new Vector2(radius * 2 * health, 3)), health > 0.5f ? Colors.LimeGreen : health > 0.25f ? Colors.Orange : Colors.Red);
        }
    }
}
