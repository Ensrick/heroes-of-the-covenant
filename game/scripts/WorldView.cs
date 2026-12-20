using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Draws the wrapped world as a 2:1 diamond grid. The camera moves over an endless plane of cells;
/// each visible cell looks up the one map tile it stands for. That makes both seams invisible.
/// </summary>
public partial class WorldView : Node2D
{
    private const int TileWidth = 96;
    private const int TileHeight = 48;
    private const float ScrollSpeed = 900;
    private const float FastestZoom = 2.5f;
    private const float ArmyRadius = 18;

    /// <summary>The camera does not follow roaming creatures that are further away from everything the player owns, in tiles.</summary>
    private const int NoticeDistance = 6;

    /// <summary>A right button that moved less than this before it was released meant a click, not a drag.</summary>
    private const float SmallestDrag = 6;

    private static readonly Vector2[] Crown = [new(-10, 0), new(-12, -13), new(-5, -6), new(0, -15), new(5, -6), new(12, -13), new(10, 0)];

    private Vector2 _camera;
    private float _zoom = 1;
    private float _dragged;
    private Army? _selected;
    private TravelPlan? _plan;

    // What the map still shows while the moves of the others are replayed, one after the other.
    private (List<Army> Armies, List<Site> Sites)? _past;

    /// <param name="isOrder">True for the right button, which never selects.</param>
    [Signal]
    public delegate void TileClickedEventHandler(Vector2I tile, bool isOrder);

    public GameSession Session { get; set; } = null!;

    public Army? Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            Plan = null;
        }
    }

    /// <summary>The path on show, waiting for a second click.</summary>
    public TravelPlan? Plan
    {
        get => _plan;
        set
        {
            _plan = value;
            QueueRedraw();
        }
    }

    private Torus Grid => Session.Campaign.Map.Grid;

    public void Focus(GridPoint point)
    {
        _camera = NearestCentreOf(point);
        QueueRedraw();
    }

    /// <summary>The rules play a whole turn at once. From here on the map shows what has been replayed of it.</summary>
    public void BeginReplay()
    {
        CampaignState state = Session.Campaign.State;
        _past = (
            [.. state.Armies.Select(army => new Army { Id = army.Id, Owner = army.Owner, Position = army.Position, Squads = [.. army.Squads] })],
            [.. state.Sites.Select(site => new Site
            {
                Id = site.Id, Place = site.Place, Name = site.Name, Position = site.Position, Owner = site.Owner, Guards = [.. site.Guards],
            })]);
    }

    /// <summary>Brings the map one event further and follows it with the camera.</summary>
    /// <returns>Whether there was something to see.</returns>
    public bool Replay(CampaignEvent happened)
    {
        (List<Army> armies, List<Site> sites) = _past ?? ([], []);
        switch (happened)
        {
            case ArmyMoved moved:
                Army? mover = armies.Find(army => army.Id == moved.Army);
                mover?.Position = moved.To;
                return (mover?.Owner != Player.Nobody || IsNearHuman(moved.To)) && Follow(moved.To);
            case BattleResolved battle:
                return (battle.Attacker != Player.Nobody || battle.Defender == Session.HumanPlayer || IsNearHuman(battle.Target)) && Follow(battle.Target);
            case SiteTaken taken:
                sites.RemoveAll(site => site.Id == taken.Site);
                return false;
            case LairFilled filled:
                sites.RemoveAll(site => site.Id == filled.Site);
                return false;
            case BandSetOut band:
                List<Squad> squads = [.. band.Units.Select(unit => Squad.Fresh(Session.Content, id: 0, unit, level: 1))];
                armies.Add(new Army { Id = band.Army, Owner = Player.Nobody, Position = band.Position, Squads = squads });
                return false;
            case ArmyDestroyed destroyed:
                armies.RemoveAll(army => army.Id == destroyed.Army);
                return false;
            case ArmiesMerged merged:
                if (armies.Find(army => army.Id == merged.Army) is { } joining)
                {
                    armies.Remove(joining);
                    armies.Find(army => army.Id == merged.Into)?.Squads.AddRange(joining.Squads);
                }

                return false;
            case SquadRecruited recruited:
                if (armies.Find(army => army.Id == recruited.Army) is not { } host)
                {
                    host = new Army { Id = recruited.Army, Owner = recruited.Player, Position = recruited.Position, Squads = [] };
                    armies.Add(host);
                }

                host.Squads.Add(Squad.Fresh(Session.Content, recruited.Squad, recruited.Unit, level: 1));
                return false;
            default:
                return false;
        }
    }

    private bool Follow(GridPoint point)
    {
        Focus(point);
        return true;
    }

    private bool IsNearHuman(GridPoint point) =>
        Session.HumanArmies.Select(army => army.Position).Concat(Session.HumanPlaces.Select(place => place.Position))
            .Any(ours => Grid.StepsBetween(ours, point) <= NoticeDistance);

    public void EndReplay()
    {
        _past = null;
        QueueRedraw();
    }

    /// <summary>The army that the map shows on a tile.</summary>
    public Army? ArmyOnShow(GridPoint point) =>
        _past is { } past ? past.Armies.Find(army => army.Position == point) : Session.Campaign.ArmyAt(point);

    /// <summary>Where a tile is on the screen, or a point this far above its middle.</summary>
    public Vector2 ToScreen(GridPoint point, float above = 0) =>
        ((NearestCentreOf(point) - new Vector2(0, above) - _camera) * _zoom) + (GetViewportRect().Size / 2);

    public override void _Process(double delta)
    {
        Vector2 direction = Input.GetVector("camera_left", "camera_right", "camera_up", "camera_down");
        if (direction != Vector2.Zero)
        {
            _camera += direction * ScrollSpeed * (float)delta / _zoom;
            QueueRedraw();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp }:
                ZoomBy(1.1f);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown }:
                ZoomBy(1 / 1.1f);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } button:
                Click(button.Position, isOrder: false);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }:
                _dragged = 0;
                break;
            case InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Right } button when _dragged < SmallestDrag:
                Click(button.Position, isOrder: true);
                break;
            case InputEventMouseMotion motion when (motion.ButtonMask & (MouseButtonMask.Middle | MouseButtonMask.Right)) != 0:
                _dragged += motion.Relative.Length();
                _camera -= motion.Relative / _zoom;
                QueueRedraw();
                break;
            default:
                return;
        }

        GetViewport().SetInputAsHandled();
    }

    public override void _Draw()
    {
        _zoom = Math.Max(_zoom, SmallestZoom());
        Vector2 size = GetViewportRect().Size;
        DrawSetTransform((size / 2) - (_camera * _zoom), 0, Vector2.One * _zoom);
        List<Vector2I> cells = VisibleCells(size);
        foreach (Vector2I cell in cells)
        {
            TerrainDef terrain = Session.Campaign.Map.TerrainAt(Grid.Wrap(cell.X, cell.Y));
            Color color = new(terrain.Color);

            // A slight checker pattern makes single tiles readable without grid lines.
            DrawColoredPolygon(Diamond(CentreOf(cell), 1), ((cell.X + cell.Y) & 1) == 0 ? color : color.Darkened(0.05f));
        }

        Dictionary<GridPoint, bool> steps = [];
        if (Plan is { } plan)
        {
            for (int index = 0; index < plan.Path.Steps.Count; index++)
            {
                steps[plan.Path.Steps[index].Point] = index < plan.ReachableSteps;
            }
        }

        foreach (Vector2I cell in cells)
        {
            GridPoint point = Grid.Wrap(cell.X, cell.Y);
            if (steps.TryGetValue(point, out bool isThisTurn))
            {
                DrawStep(cell, point, isThisTurn);
            }

            if ((_past?.Sites.Find(site => site.Position == point) ?? Session.Campaign.SiteAt(point)) is { } site)
            {
                DrawSite(CentreOf(cell), site);
            }

            if (ArmyOnShow(point) is { } army)
            {
                DrawArmy(CentreOf(cell), army);
            }
        }
    }

    private void Click(Vector2 at, bool isOrder)
    {
        GridPoint clicked = Grid.Wrap(CellUnder(ToWorld(at)));
        EmitSignal(SignalName.TileClicked, new Vector2I(clicked.X, clicked.Y), isOrder);
    }

    private static Vector2 CentreOf(Vector2I cell) => new((cell.X - cell.Y) * TileWidth / 2f, (cell.X + cell.Y) * TileHeight / 2f);

    /// <summary>The unwrapped cell under a point, which may lie outside the map.</summary>
    private static GridPoint CellAt(Vector2 point)
    {
        float x = point.X / TileWidth;
        float y = point.Y / TileHeight;
        return new GridPoint(Mathf.RoundToInt(x + y), Mathf.RoundToInt(y - x));
    }

    /// <summary>Of all copies of a tile, the one nearest to the camera. Nothing jumps when a seam is crossed.</summary>
    private Vector2 NearestCentreOf(GridPoint point)
    {
        GridPoint current = CellAt(_camera);
        GridPoint delta = Grid.Delta(Grid.Wrap(current), point);
        return CentreOf(new Vector2I(current.X + delta.X, current.Y + delta.Y));
    }

    /// <summary>
    /// The cell that a click means. Armies and sites are drawn taller than their tile, so they cover a part
    /// of the three tiles behind them.
    /// </summary>
    private GridPoint CellUnder(Vector2 point)
    {
        GridPoint ground = CellAt(point);
        foreach ((int x, int y) in ((int, int)[])[(1, 1), (1, 0), (0, 1)])
        {
            GridPoint front = new(ground.X + x, ground.Y + y);
            Vector2 centre = CentreOf(new Vector2I(front.X, front.Y));
            if ((Session.Campaign.ArmyAt(Grid.Wrap(front)) is not null && ArmyCentre(centre).DistanceTo(point) <= ArmyRadius)
                || (Session.Campaign.SiteAt(Grid.Wrap(front)) is { } site && (SiteBox(centre).HasPoint(point) || Geometry2D.IsPointInPolygon(point, Roof(centre, site)))))
            {
                return front;
            }
        }

        return ground;
    }

    private static Vector2 ArmyCentre(Vector2 tile) => tile - new Vector2(0, 16);

    private static Rect2 SiteBox(Vector2 tile) => new(tile - new Vector2(17, 30), new Vector2(34, 32));

    /// <summary>A roof tells places that are worth owning from lairs, which have none. That of a temple is the higher one.</summary>
    private Vector2[] Roof(Vector2 tile, Site site)
    {
        PlaceKind kind = Session.Campaign.PlaceOf(site).Kind;
        Rect2 box = SiteBox(tile);
        float height = kind == PlaceKind.Temple ? 24 : 12;
        return kind is PlaceKind.Village or PlaceKind.Temple
            ? [box.Position + new Vector2(-4, 0), box.Position + new Vector2(box.Size.X / 2, -height), box.Position + new Vector2(box.Size.X + 4, 0)]
            : [];
    }

    private static Vector2[] Diamond(Vector2 centre, float scale)
    {
        // Half a pixel of overlap hides hairline gaps between neighbours.
        float x = (TileWidth * scale / 2) + 0.5f;
        float y = (TileHeight * scale / 2) + 0.5f;
        return [centre + new Vector2(0, -y), centre + new Vector2(x, 0), centre + new Vector2(0, y), centre + new Vector2(-x, 0)];
    }

    private Vector2 ToWorld(Vector2 screen) => ((screen - (GetViewportRect().Size / 2)) / _zoom) + _camera;

    private void ZoomBy(float factor)
    {
        _zoom = Mathf.Clamp(_zoom * factor, SmallestZoom(), FastestZoom);
        QueueRedraw();
    }

    /// <summary>
    /// Furthest zoom out at which no tile can be on screen twice. Copies of a tile are one map width or
    /// height apart along the diagonals, so the screen must be narrower or lower than those offsets.
    /// </summary>
    private float SmallestZoom()
    {
        Vector2 size = GetViewportRect().Size;
        int shortSide = Math.Min(Grid.Width, Grid.Height);
        float copyX = shortSide * TileWidth / 2f;
        float copyY = shortSide * TileHeight / 2f;

        // The diagonal copies need one axis clear. Copies straight across are twice as far away.
        float diagonal = Math.Min(size.X / copyX, size.Y / copyY);
        float straight = Math.Max(size.X / (2 * copyX), size.Y / (2 * copyY));
        return Math.Max(diagonal, straight) * 1.05f;
    }

    private List<Vector2I> VisibleCells(Vector2 size)
    {
        // One extra ring, so that tall things just off screen still show.
        Vector2 half = (size / 2 / _zoom) + new Vector2(TileWidth, TileHeight * 2);
        int top = Mathf.FloorToInt((_camera.Y - half.Y) * 2 / TileHeight);
        int bottom = Mathf.CeilToInt((_camera.Y + half.Y) * 2 / TileHeight);
        int left = Mathf.FloorToInt((_camera.X - half.X) * 2 / TileWidth);
        int right = Mathf.CeilToInt((_camera.X + half.X) * 2 / TileWidth);
        List<Vector2I> cells = [];
        for (int sum = top; sum <= bottom; sum++)
        {
            for (int difference = left; difference <= right; difference++)
            {
                if (((sum + difference) & 1) == 0)
                {
                    cells.Add(new Vector2I((sum + difference) / 2, (sum - difference) / 2));
                }
            }
        }

        return cells;
    }

    private void DrawStep(Vector2I cell, GridPoint point, bool isThisTurn)
    {
        bool isLast = point == Plan!.Path.Destination;
        Color color = isLast && Plan.EndsInBattle ? Colors.Crimson : isThisTurn ? Colors.White : Colors.DimGray;
        DrawColoredPolygon(Diamond(CentreOf(cell), isLast ? 0.6f : 0.3f), color with { A = 0.85f });
    }

    private void DrawSite(Vector2 centre, Site site)
    {
        Rect2 box = SiteBox(centre);
        Color fill = Session.ColorOf(site.Owner);
        bool isDangerous = site.Guards.Count > 0 && site.Owner != Session.HumanPlayer;
        Color edge = isDangerous ? Colors.Crimson : Colors.Black;
        if (Roof(centre, site) is { Length: > 0 } roof)
        {
            DrawColoredPolygon(roof, fill.Darkened(0.35f));
            DrawPolyline([.. roof, roof[0]], edge, 2);
        }

        DrawRect(box, fill);
        DrawRect(box, edge, filled: false, width: 2);
        Label(centre + new Vector2(0, 18), site.Name, 13);
    }

    private void DrawArmy(Vector2 centre, Army army)
    {
        if (army.Id == Selected?.Id)
        {
            DrawPolyline([.. Diamond(centre, 0.95f), Diamond(centre, 0.95f)[0]], Colors.White, 3);
        }

        Vector2 body = ArmyCentre(centre);
        DrawCircle(body, ArmyRadius, army.Owner == Player.Nobody ? Colors.Crimson : Colors.Black);
        DrawCircle(body, ArmyRadius - 2, Session.ColorOf(army.Owner));
        if (army.Owner != Player.Nobody && army.Squads.Exists(squad => squad.Id == Session.Campaign.State.Players[army.Owner].Lord))
        {
            // A crown for the one who must not fall.
            Vector2 brow = body - new Vector2(0, ArmyRadius - 3);
            Vector2[] crown = [.. Crown.Select(point => brow + point)];
            DrawColoredPolygon(crown, Colors.Gold);
            DrawPolyline([.. crown, crown[0]], Colors.Black, 1.5f);
        }

        Label(body + new Vector2(0, 6), army.Squads.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), 17);
    }

    private void Label(Vector2 bottomCentre, string text, int size)
    {
        Font font = ThemeDB.FallbackFont;
        Vector2 at = bottomCentre - new Vector2(font.GetStringSize(text, fontSize: size).X / 2, 0);
        DrawStringOutline(font, at, text, fontSize: size, size: 4, modulate: Colors.Black);
        DrawString(font, at, text, fontSize: size);
    }
}
