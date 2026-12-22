using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>
/// A wrapped world as a 2:1 diamond grid, to play on it or to change it. The camera moves over an endless plane of cells;
/// each visible cell looks up the one map tile it stands for. That makes both seams invisible.
/// </summary>
public abstract partial class TileView : Node2D
{
    private const int TileWidth = 96;
    private const int TileHeight = 48;
    private const float ScrollSpeed = 900;
    private const float FastestZoom = 2.5f;
    private const float ArmyRadius = 18;

    /// <summary>A right button that moved less than this before it was released meant a click, not a drag.</summary>
    private const float SmallestDrag = 6;

    /// <summary>
    /// Ways begin and end at the foot of a building, this far above the middle of its tile, and outside a box this wide and high
    /// around that foot, so that the building and its name stay readable.
    /// </summary>
    private const float PlaceLift = 14;
    private const float PlaceHalfWidth = 48;
    private const float PlaceHalfHeight = 40;

    /// <summary>How far an arrow keeps to its right, and how far at a time its text moves further aside to keep clear of places.</summary>
    private const float WayAside = 5;
    private const float WayStep = 4;
    private const float ArrowLength = 14;
    private const float ArrowWidth = 8;
    private const int WayTextSize = 14;
    private const float WayLineHeight = 17;
    private const float WayTextDescent = 4;

    /// <summary>Text about a tile begins this far above its middle, above the highest towers and crowns.</summary>
    private const float StayHeight = 62;

    private static readonly Vector2[] Crown = [new(-10, 0), new(-12, -13), new(-5, -6), new(0, -15), new(5, -6), new(12, -13), new(10, 0)];
    private static readonly Vector2[] Towers =
        [new(-6, 0), new(-6, -16), new(4, -16), new(4, -7), new(11, -7), new(11, -25), new(23, -25), new(23, -7), new(30, -7), new(30, -16), new(40, -16), new(40, 0)];

    private Vector2 _camera;
    private float _zoom = 1;
    private float _dragged;
    private EdgeScroll _edge = null!;

    protected abstract Torus Grid { get; }

    public override void _Ready() => AddChild(_edge = new EdgeScroll());

    public void Focus(GridPoint point)
    {
        _camera = NearestCentreOf(point);
        QueueRedraw();
    }

    /// <summary>Where a tile is on the screen, or a point this far above its middle.</summary>
    public Vector2 ToScreen(GridPoint point, float above = 0) =>
        ((NearestCentreOf(point) - new Vector2(0, above) - _camera) * _zoom) + (GetViewportRect().Size / 2);

    public override void _Process(double delta)
    {
        // The arrow keys belong to a text while somebody writes it.
        Vector2 direction = GetViewport().GuiGetFocusOwner() is null ? Input.GetVector("camera_left", "camera_right", "camera_up", "camera_down") : Vector2.Zero;
        direction = (direction + _edge.Direction).LimitLength();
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
                OnLeftClick(button.Position);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }:
                _dragged = 0;
                break;
            case InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Right } button when _dragged < SmallestDrag:
                OnRightClick(button.Position);
                break;
            case InputEventMouseMotion motion when (motion.ButtonMask & (MouseButtonMask.Middle | MouseButtonMask.Right)) != 0:
                _dragged += motion.Relative.Length();
                _camera -= motion.Relative / _zoom;
                QueueRedraw();
                break;
            case InputEventMouseMotion motion:
                OnMove(motion.Position - motion.Relative, motion.Position, isDown: (motion.ButtonMask & MouseButtonMask.Left) != 0);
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
            // A slight checker pattern makes single tiles readable without grid lines.
            Color color = ColorOf(Grid.Wrap(cell.X, cell.Y));
            DrawDiamond(CentreOf(cell), 1, ((cell.X + cell.Y) & 1) == 0 ? color : color.Darkened(0.05f));
        }

        foreach (Vector2I cell in cells)
        {
            DrawOn(Grid.Wrap(cell.X, cell.Y), CentreOf(cell));
        }

        DrawOnTop();
    }

    protected abstract Color ColorOf(GridPoint tile);

    /// <summary>Draws all that stands on a tile. Those in front come later.</summary>
    protected abstract void DrawOn(GridPoint tile, Vector2 centre);

    /// <summary>Draws what lies in front of everything that stands on the tiles.</summary>
    protected virtual void DrawOnTop()
    {
    }

    /// <summary>Whether something that stands on this tile covers the point.</summary>
    protected abstract bool IsCovered(GridPoint tile, Vector2 centre, Vector2 point);

    protected abstract void OnLeftClick(Vector2 at);

    protected virtual void OnRightClick(Vector2 at)
    {
    }

    /// <param name="isDown">Whether the left button is held.</param>
    protected virtual void OnMove(Vector2 before, Vector2 now, bool isDown)
    {
    }

    /// <summary>The ground under a point of the screen.</summary>
    protected GridPoint GroundAt(Vector2 screen) => Grid.Wrap(CellAt(ToWorld(screen)));

    /// <summary>All ground that a quick move of the mouse went over.</summary>
    protected IEnumerable<GridPoint> GroundBetween(Vector2 from, Vector2 to)
    {
        int steps = Mathf.CeilToInt(from.DistanceTo(to) / (TileHeight / 4f * _zoom));
        return Enumerable.Range(0, steps + 1).Select(step => GroundAt(from.Lerp(to, steps == 0 ? 1 : (float)step / steps))).Distinct();
    }

    /// <summary>
    /// The tile that a click means. Armies and sites are drawn taller than their tile, so they cover a part
    /// of the three tiles behind them. What stands beside the middle of its tile can also reach into the two tiles to the right
    /// of it.
    /// </summary>
    protected GridPoint TileAt(Vector2 screen)
    {
        Vector2 point = ToWorld(screen);
        GridPoint ground = CellAt(point);
        foreach ((int x, int y) in ((int, int)[])[(1, 1), (1, 0), (0, 1), (0, 0), (-1, 1), (-1, 0)])
        {
            GridPoint near = new(ground.X + x, ground.Y + y);
            if (IsCovered(Grid.Wrap(near), CentreOf(new Vector2I(near.X, near.Y)), point))
            {
                return Grid.Wrap(near);
            }
        }

        return Grid.Wrap(ground);
    }

    protected static bool IsOnArmy(Vector2 tile, Vector2 point) => ArmyCentre(tile).DistanceTo(point) <= ArmyRadius;

    protected static bool IsOnPlace(Vector2 tile, PlaceKind kind, Vector2 point) =>
        SiteBox(tile).HasPoint(point) || Geometry2D.IsPointInPolygon(point, Roof(tile, kind));

    protected void DrawDiamond(Vector2 centre, float scale, Color color) => DrawColoredPolygon(Diamond(centre, scale), color);

    protected void DrawFrame(Vector2 centre, Color color)
    {
        Vector2[] diamond = Diamond(centre, 0.95f);
        DrawPolyline([.. diamond, diamond[0]], color, 3);
    }

    /// <param name="fog">How much darker it is drawn.</param>
    protected void DrawPlace(Vector2 centre, PlaceKind kind, string name, Color fill, Color edge, float fog = 0)
    {
        Rect2 box = SiteBox(centre);
        fill = fill.Darkened(fog);
        edge = edge.Darkened(fog);
        if (Roof(centre, kind) is { Length: > 0 } roof)
        {
            DrawColoredPolygon(roof, fill.Darkened(0.35f));
            DrawPolyline([.. roof, roof[0]], edge, 2);
        }

        DrawRect(box, fill);
        DrawRect(box, edge, filled: false, width: 2);
        DrawLabel(centre + new Vector2(0, 18), name, 13, Colors.White.Darkened(fog / 2));
    }

    /// <param name="hasLord">Gives it a crown.</param>
    protected void DrawArmy(Vector2 centre, int squads, Color fill, Color edge, bool hasLord)
    {
        DrawSign(centre, squads.ToString(System.Globalization.CultureInfo.InvariantCulture), fill, edge);
        if (hasLord)
        {
            Vector2 brow = ArmyCentre(centre) - new Vector2(0, ArmyRadius - 3);
            Vector2[] crown = [.. Crown.Select(point => brow + point)];
            DrawColoredPolygon(crown, Colors.Gold);
            DrawPolyline([.. crown, crown[0]], Colors.Black, 1.5f);
        }
    }

    /// <summary>A round sign, where an army would stand.</summary>
    protected void DrawSign(Vector2 centre, string text, Color fill, Color edge)
    {
        Vector2 body = ArmyCentre(centre);
        DrawCircle(body, ArmyRadius, edge);
        DrawCircle(body, ArmyRadius - 2, fill);
        DrawLabel(body + new Vector2(0, 6), text, 17, Colors.White);
    }

    protected void DrawLabel(Vector2 bottomCentre, string text, int size, Color color)
    {
        Font font = ThemeDB.FallbackFont;
        Vector2 at = bottomCentre - new Vector2(font.GetStringSize(text, fontSize: size).X / 2, 0);
        DrawStringOutline(font, at, text, fontSize: size, size: 4, modulate: Colors.Black);
        DrawString(font, at, text, fontSize: size, modulate: color);
    }

    /// <summary>
    /// An arrow from one tile to another, the short way round, with lines of text beside its middle. Near a seam it is drawn
    /// from both ends, so that each end shows where it belongs.
    /// </summary>
    protected void DrawWay(GridPoint from, GridPoint to, IReadOnlyList<string> lines, Color color)
    {
        GridPoint delta = Grid.Delta(from, to);
        Vector2 way = CentreOf(new Vector2I(delta.X, delta.Y));
        Vector2 start = NearestCentreOf(from);
        Vector2 end = NearestCentreOf(to);
        DrawArrow(start, start + way, lines, color);
        if (end - way != start)
        {
            DrawArrow(end - way, end, lines, color);
        }
    }

    /// <summary>A frame around a tile, for those who stay on it. It goes under what stands there, so that the name stays readable.</summary>
    protected void DrawStayFrame(Vector2 centre, Color color)
    {
        Vector2[] diamond = Diamond(centre, 0.8f);
        DrawPolyline([.. diamond, diamond[0]], Colors.Black, 6);
        DrawPolyline([.. diamond, diamond[0]], color, 3);
    }

    /// <summary>Lines of text about those who stay on a tile, above everything that stands there.</summary>
    protected void DrawStay(GridPoint tile, IReadOnlyList<string> lines) =>
        DrawLines(NearestCentreOf(tile) - new Vector2(0, StayHeight + (lines.Count * WayLineHeight / 2f)), lines);

    /// <summary>A line of text at a point of a tile, in front of everything that stands on the tiles.</summary>
    /// <param name="offset">From the middle of the tile to the middle of the foot of the text.</param>
    protected void DrawNote(GridPoint tile, Vector2 offset, string text) => DrawLabel(NearestCentreOf(tile) + offset, text, WayTextSize, Colors.White);

    /// <summary>
    /// It begins and ends outside the buildings and names of both places, and it keeps to its right, so that the ways there and
    /// back lie side by side. The text lies on the same side, further aside where it would cover one of the two places.
    /// </summary>
    private void DrawArrow(Vector2 from, Vector2 to, IReadOnlyList<string> lines, Color color)
    {
        Vector2 lift = new(0, PlaceLift);
        Vector2 along = (to - from).Normalized();
        Vector2 right = new(-along.Y, along.X);

        // Out of the box around each foot, but always with a third of the way left for the arrow.
        float gap = Math.Min(Math.Min(PlaceHalfWidth / Math.Abs(along.X), PlaceHalfHeight / Math.Abs(along.Y)), from.DistanceTo(to) / 3);
        Vector2 start = from - lift + (along * gap) + (right * WayAside);
        Vector2 end = to - lift - (along * gap) + (right * WayAside);
        Vector2 neck = end - (along * ArrowLength);
        Vector2[] head = [end, neck + (right * ArrowWidth), neck - (right * ArrowWidth)];
        DrawLine(start, neck, Colors.Black, 7);
        DrawLine(start, neck, color, 3);
        DrawColoredPolygon(head, color);
        DrawPolyline([.. head, head[0]], Colors.Black, 2);
        if (lines.Count == 0)
        {
            return;
        }

        Font font = ThemeDB.FallbackFont;
        Vector2 size = new(lines.Max(line => font.GetStringSize(line, fontSize: WayTextSize).X), lines.Count * WayLineHeight);
        Vector2 middle = start.Lerp(neck, 0.5f);
        Rect2[] places = [PlaceBox(from - lift), PlaceBox(to - lift)];
        float aside = WayAside + (Math.Abs(right.X) * size.X / 2) + (Math.Abs(right.Y) * size.Y / 2);
        for (int step = 0; step < 15 && Array.Exists(places, place => place.Intersects(new Rect2(middle + (right * aside) - (size / 2), size))); step++)
        {
            aside += WayStep;
        }

        DrawLines(middle + (right * aside), lines);
    }

    /// <summary>What ways keep clear of around the foot of a building: the building and its name.</summary>
    private static Rect2 PlaceBox(Vector2 foot) =>
        new(foot - new Vector2(PlaceHalfWidth, PlaceHalfHeight), new Vector2(PlaceHalfWidth * 2, PlaceHalfHeight * 2));

    /// <summary>Lines of text around a point, one below the other.</summary>
    private void DrawLines(Vector2 middle, IReadOnlyList<string> lines)
    {
        float top = middle.Y - (lines.Count * WayLineHeight / 2f);
        for (int line = 0; line < lines.Count; line++)
        {
            DrawLabel(new Vector2(middle.X, top + ((line + 1) * WayLineHeight) - WayTextDescent), lines[line], WayTextSize, Colors.White);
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

    /// <summary>Of all copies of a tile, the one nearest to the camera. Nothing jumps when a seam is crossed.</summary>
    private Vector2 NearestCentreOf(GridPoint point)
    {
        GridPoint current = CellAt(_camera);
        GridPoint delta = Grid.Delta(Grid.Wrap(current), point);
        return CentreOf(new Vector2I(current.X + delta.X, current.Y + delta.Y));
    }

    private static Vector2 ArmyCentre(Vector2 tile) => tile - new Vector2(0, 16);

    private static Rect2 SiteBox(Vector2 tile) => new(tile - new Vector2(17, 30), new Vector2(34, 32));

    /// <summary>A roof tells places that are worth owning from lairs, which have none. That of a temple is higher than that of a village, and a town has towers.</summary>
    private static Vector2[] Roof(Vector2 tile, PlaceKind kind)
    {
        Vector2[] outline = kind switch
        {
            PlaceKind.Village => [new(-4, 0), new(17, -12), new(38, 0)],
            PlaceKind.Temple => [new(-4, 0), new(17, -24), new(38, 0)],
            PlaceKind.Town => Towers,
            _ => [],
        };
        return [.. outline.Select(point => SiteBox(tile).Position + point)];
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
}
