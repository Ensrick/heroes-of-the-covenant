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

    private Vector2 _camera;
    private float _zoom = 1;
    private bool _isDragging;
    private GridPoint _hovered;
    private Army? _selected;
    private TravelPlan? _plan;

    [Signal]
    public delegate void TileClickedEventHandler(Vector2I tile);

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

    public GridPoint Hovered => _hovered;

    private Torus Grid => Session.Campaign.Map.Grid;

    /// <summary>Moves the camera the short way round, so nothing jumps when it crosses a seam.</summary>
    public void Focus(GridPoint point)
    {
        GridPoint current = CellAt(_camera);
        GridPoint delta = Grid.Delta(Grid.Wrap(current), point);
        _camera = CentreOf(new Vector2I(current.X + delta.X, current.Y + delta.Y));
        QueueRedraw();
    }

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
            case InputEventMouseButton { ButtonIndex: MouseButton.Middle or MouseButton.Right } button:
                _isDragging = button.Pressed;
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } button:
                GridPoint clicked = Grid.Wrap(CellAt(ToWorld(button.Position)));
                EmitSignal(SignalName.TileClicked, new Vector2I(clicked.X, clicked.Y));
                break;
            case InputEventMouseMotion motion:
                if (_isDragging)
                {
                    _camera -= motion.Relative / _zoom;
                    QueueRedraw();
                }

                _hovered = Grid.Wrap(CellAt(ToWorld(motion.Position)));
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

            if (Session.Campaign.SiteAt(point) is { } site)
            {
                DrawSite(CentreOf(cell), site);
            }

            if (Session.Campaign.ArmyAt(point) is { } army)
            {
                DrawArmy(CentreOf(cell), army);
            }
        }
    }

    private static Vector2 CentreOf(Vector2I cell) => new((cell.X - cell.Y) * TileWidth / 2f, (cell.X + cell.Y) * TileHeight / 2f);

    /// <summary>The unwrapped cell under a point, which may lie outside the map.</summary>
    private static GridPoint CellAt(Vector2 point)
    {
        float x = point.X / TileWidth;
        float y = point.Y / TileHeight;
        return new GridPoint(Mathf.RoundToInt(x + y), Mathf.RoundToInt(y - x));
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
        Rect2 box = new(centre - new Vector2(17, 30), new Vector2(34, 32));
        DrawRect(box, Session.ColorOf(site.Owner));
        DrawRect(box, site.Guards.Count > 0 ? Colors.Crimson : Colors.Black, filled: false, width: 2);
        Label(centre + new Vector2(0, 18), site.Name, 13);
    }

    private void DrawArmy(Vector2 centre, Army army)
    {
        if (army == Selected)
        {
            DrawPolyline([.. Diamond(centre, 0.95f), Diamond(centre, 0.95f)[0]], Colors.White, 3);
        }

        Vector2 body = centre - new Vector2(0, 16);
        DrawCircle(body, 18, Colors.Black);
        DrawCircle(body, 16, Session.ColorOf(army.Owner));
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
