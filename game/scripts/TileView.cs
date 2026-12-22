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

    /// <summary>Tall or wide things show although the middle of their tile is this far off the screen.</summary>
    private const float Outside = 140;
    private const float FastestZoom = 2.5f;
    private const float FollowSpeed = 7;

    /// <summary>The distance between two tiles, in the tiles of <see cref="Ground"/>, which places and figures are measured in.</summary>
    protected const float Step = TileWidth / Ground.TileWidth;

    /// <summary>Figures on the map are smaller than in battle, but much larger than the land.</summary>
    private const float FigureSize = 0.62f;
    private const float ArmyHalfWidth = 18;

    /// <summary>The flag with the number of squads, from the foot of the army to its upper left corner.</summary>
    private static readonly Rect2 Flag = new(-44, -64, 26, 19);

    /// <summary>A right button that moved less than this before it was released meant a click, not a drag.</summary>
    private const float SmallestDrag = 6;

    /// <summary>How far an arrow keeps to its right, and how far at a time its text moves further aside to keep clear of places.</summary>
    private const float WayAside = 5;
    private const float WayStep = 4;
    private const float ArrowLength = 14;
    private const float ArrowWidth = 8;
    private const int WayTextSize = 14;
    private const float WayLineHeight = 17;
    private const float WayTextDescent = 4;

    private static readonly Vector2[] Crown = [new(-10, 0), new(-12, -13), new(-5, -6), new(0, -15), new(5, -6), new(12, -13), new(10, 0)];

    private readonly LandLayer _land = new(Step);
    private readonly Brush _places = new();
    private readonly Scenery _scenery;

    /// <summary>Figures lie in front of all places, because nobody may lose sight of an army behind a wall.</summary>
    private readonly Brush _front = new();
    private readonly FigureModel _figures;

    /// <summary>Names, numbers and signs. They lie in front of everything that stands on the tiles.</summary>
    private readonly List<Action> _signs = [];
    private Vector2 _camera;
    private float _zoom = 1;
    private float _dragged;

    /// <summary>Where the view is going by itself.</summary>
    private GridPoint? _follows;
    private EdgeScroll _edge = null!;

    protected TileView()
    {
        _scenery = new Scenery(_places);
        _figures = new FigureModel(_front) { Outline = 1.9f };
    }

    protected abstract Torus Grid { get; }

    /// <summary>All tiles where something may stand or be marked. A tile can come more than once.</summary>
    protected abstract IEnumerable<GridPoint> Occupied { get; }

    public override void _Ready()
    {
        AddChild(_land);
        AddChild(_edge = new EdgeScroll());
    }

    /// <summary>Shows a tile in the middle, at once.</summary>
    public void Focus(GridPoint point)
    {
        _camera = NearestCentreOf(point);
        _follows = null;
        QueueRedraw();
    }

    /// <summary>Whether something moves by itself, like the view on its way to a tile.</summary>
    internal virtual bool IsMoving => _follows is not null;

    /// <summary>Moves the view to a tile, quickly but so that the eye can follow. The player can take over at any time.</summary>
    public void Follow(GridPoint point) => _follows = point;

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
            _follows = null;
            QueueRedraw();
        }
        else if (_follows is { } goal)
        {
            // Fast at first and slow in the end, whatever the length of a frame.
            Vector2 to = NearestCentreOf(goal);
            _camera = _camera.Lerp(to, 1 - MathF.Exp(-FollowSpeed * (float)delta));
            if (_camera.DistanceTo(to) < 0.5f / _zoom)
            {
                Focus(goal);
            }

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
                _follows = null;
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
        Vector2 origin = (size / 2) - (_camera * _zoom);
        Rect2 seen = new(_camera - (size / 2 / _zoom), size / _zoom);
        (_land.Position, _land.Scale) = (origin, Vector2.One * _zoom);
        _land.Show(PatchesIn(seen.Grow(Outside)), (x, y) => LandOf(Grid.Wrap(x, y)), Version);

        DrawSetTransform(origin, 0, Vector2.One * _zoom);
        _places.Clear();
        _front.Clear();
        _signs.Clear();
        seen = seen.Grow(Outside);
        foreach ((GridPoint tile, Vector2 centre) in Occupied.Distinct().Select(tile => (tile, Centre: NearestCentreOf(tile))).Where(tile => seen.HasPoint(tile.Centre))
            .OrderBy(tile => tile.Centre.Y))
        {
            DrawOn(tile, centre);
        }

        _places.DrawOn(this);
        _front.DrawOn(this);
        foreach (Action sign in _signs)
        {
            sign();
        }

        DrawOnTop();
    }

    /// <summary>Another object whenever land may look different than before.</summary>
    protected abstract object Version { get; }

    /// <summary>What the land looks like on a tile.</summary>
    private protected abstract Land LandOf(GridPoint tile);

    /// <summary>Draws all that stands on a tile. Those in front come later.</summary>
    protected abstract void DrawOn(GridPoint tile, Vector2 centre);

    /// <summary>Draws what lies in front of everything that stands on the tiles.</summary>
    protected virtual void DrawOnTop()
    {
    }

    /// <summary>What place stands on a tile, if one does.</summary>
    protected abstract PlaceShape? PlaceOn(GridPoint tile);

    /// <summary>Whether an army or anybody else who stands on this tile covers the point.</summary>
    protected abstract bool IsOnFigure(GridPoint tile, Vector2 centre, Vector2 point);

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
    /// The tile that a click means. Places and armies are drawn larger than their tile, so a click on any part of them means them:
    /// armies first, because they are drawn in front of all places, and of several the one in front.
    /// </summary>
    protected GridPoint TileAt(Vector2 screen)
    {
        Vector2 point = ToWorld(screen);
        (GridPoint Tile, Vector2 Centre)[] things = [.. Occupied.Distinct().Select(tile => (tile, NearestCentreOf(tile))).OrderByDescending(tile => tile.Item2.Y)];
        int hit = Array.FindIndex(things, thing => IsOnFigure(thing.Tile, thing.Centre, point));
        hit = hit >= 0 ? hit : Array.FindIndex(things, thing => PlaceOn(thing.Tile) is { } shape && IsOnPlace(thing.Centre, shape, point));
        return hit >= 0 ? things[hit].Tile : Grid.Wrap(CellAt(point));
    }

    /// <summary>Whether a click on the middle of a tile means this tile, and not something that covers it.</summary>
    internal bool IsOpen(GridPoint tile) => TileAt(ToScreen(tile)) == tile;

    /// <summary>How far a place reaches from the middle of its tile: to both sides along the ground, and up from its far corner.</summary>
    private static bool IsOnPlace(Vector2 centre, PlaceShape shape, Vector2 point)
    {
        (float reach, float height) = Scenery.MeasuresOf(shape);
        Vector2 up = Ground.ToView(0, 0, height);
        return Geometry2D.IsPointInPolygon(
            point - centre,
            [
                Ground.ToView(-reach, reach), Ground.ToView(reach, reach), Ground.ToView(reach, -reach), Ground.ToView(reach, -reach) + up, Ground.ToView(-reach, -reach) + up,
                Ground.ToView(-reach, reach) + up,
            ]);
    }

    /// <summary>A place with its name, around the middle of its tile.</summary>
    private static Rect2 BoxOfPlace(PlaceShape shape)
    {
        (float reach, float height) = Scenery.MeasuresOf(shape);
        float top = Ground.ToView(-reach, -reach, height).Y;
        return new Rect2(-reach * Ground.TileWidth, top, reach * 2 * Ground.TileWidth, NameLine(shape) + 4 - top);
    }

    /// <summary>
    /// Where an army stands: in the yard of a place, or in the middle of its tile. If that tile lies under the walls of a place
    /// beside it, it stands outside of them, on the same side.
    /// </summary>
    /// <param name="centre">The middle of its tile.</param>
    /// <param name="beside">The place that covers the tile, if one does, and the tile that it stands on.</param>
    protected Vector2 FootOfArmy(GridPoint tile, Vector2 centre, (GridPoint Tile, PlaceShape Shape)? beside)
    {
        if (beside is not { } place)
        {
            return centre;
        }

        float reach = Scenery.MeasuresOf(place.Shape).Reach;
        if (place.Tile == tile)
        {
            return centre + Ground.ToView(reach * 0.45f, reach * 0.45f);
        }

        GridPoint delta = Grid.Delta(place.Tile, tile);
        Vector2 way = new Vector2(delta.X, delta.Y) * Step;
        float far = Math.Max(Math.Abs(way.X), Math.Abs(way.Y));
        Vector2 aside = way * Math.Max(0, ((reach + 0.3f) / far) - 1);
        return centre + Ground.ToView(aside.X, aside.Y);
    }

    protected static bool IsOnArmy(Vector2 foot, Vector2 point) =>
        new Rect2(foot - new Vector2(ArmyHalfWidth, 60), new Vector2(ArmyHalfWidth * 2, 70)).HasPoint(point) || new Rect2(foot + Flag.Position, Flag.Size).HasPoint(point);

    protected void DrawDiamond(Vector2 centre, float scale, Color color) => DrawColoredPolygon(Diamond(centre, scale), color);

    /// <param name="scale">How large it is, in tiles.</param>
    protected void DrawFrame(Vector2 centre, Color color, float scale = 0.95f)
    {
        Vector2[] diamond = Diamond(centre, scale);
        DrawPolyline([.. diamond, diamond[0]], color, 3);
    }

    /// <summary>How large a frame around a place is, in tiles of the map.</summary>
    protected static float FrameAround(PlaceShape shape) => ((Scenery.MeasuresOf(shape).Reach * 2) + 0.2f) / Step;

    /// <summary>Whether a tile this far from a place lies under it, so that nothing grows there.</summary>
    protected static bool IsUnder(PlaceShape shape, GridPoint delta) => Math.Max(Math.Abs(delta.X), Math.Abs(delta.Y)) * Step <= Scenery.MeasuresOf(shape).Reach + (Step / 2);

    /// <param name="isDangerous">Gives it a red frame.</param>
    /// <param name="kind">Any number. It decides what this one looks like.</param>
    /// <param name="fog">How much darker it is drawn.</param>
    protected void DrawPlace(Vector2 centre, PlaceShape shape, string name, Color owner, bool isDangerous, int kind, float fog = 0)
    {
        if (isDangerous)
        {
            DrawFrame(centre, Colors.Crimson.Darkened(fog), FrameAround(shape));
        }

        _scenery.Fog = fog;
        _scenery.Place(shape, Ground.FromView(centre), owner, kind);
        _signs.Add(() => DrawLabel(centre + new Vector2(0, NameLine(shape)), name, 14, Colors.White.Darkened(fog / 2)));
    }

    /// <summary>An army is its leader on a ring in the colour of its side, beside a flag with the number of its squads.</summary>
    /// <param name="foot">See <see cref="FootOfArmy"/>.</param>
    /// <param name="edge">Colour of the edge of its flag.</param>
    /// <param name="hasLord">Gives it a crown.</param>
    /// <param name="isSelected">Gives it a second, white ring.</param>
    /// <param name="walk">Where it looks, and how it moves.</param>
    private protected void DrawArmy(
        Vector2 foot, LookDef leader, int squads, Color fill, Color edge, bool hasLord, bool isSelected = false, FigurePose? walk = null)
    {
        _front.Move(foot, FigureSize);
        float radius = leader.Mount is null ? 0.48f : 0.62f;
        _front.Disc(Vector2.Zero, radius, new Color(0, 0, 0, 0.35f));
        _front.Ring(Vector2.Zero, radius - 0.02f, radius + 0.1f, fill);
        if (isSelected)
        {
            _front.Ring(Vector2.Zero, radius + 0.1f, radius + 0.22f, Colors.White);
        }

        _front.Move(foot, 1);
        Rect2 flag = Flag;
        _front.Bar(new Rect2(flag.End.X - 1, flag.Position.Y - 3, 3, -flag.Position.Y + 3), Colors.Black);
        _front.Bar(flag.Grow(1.5f), edge);
        _front.Bar(flag, fill.Darkened(0.15f));
        _front.Move(foot, FigureSize);
        _figures.Draw(leader, walk ?? new FigurePose { Facing = 0.35f }, Vector2.Zero, fill);
        _front.Move(Vector2.Zero, 1);
        _signs.Add(() =>
        {
            DrawLabel(foot + flag.GetCenter() + new Vector2(0, 6), squads.ToString(System.Globalization.CultureInfo.InvariantCulture), 16, Colors.White);
            if (hasLord)
            {
                Vector2 brow = foot + (Ground.ToView(0, 0, FigureModel.HeightOf(leader)) * FigureSize) - new Vector2(-2, 1);
                Vector2[] crown = [.. Crown.Select(point => brow + (point * 0.8f))];
                DrawColoredPolygon(crown, Colors.Gold);
                DrawPolyline([.. crown, crown[0]], Colors.Black, 1.5f);
            }
        });
    }

    /// <summary>Somebody who stands on the map without being an army.</summary>
    /// <param name="hasSack">Puts a sack beside them.</param>
    private protected void DrawFigure(Vector2 foot, LookDef look, bool hasSack)
    {
        _front.Move(foot, FigureSize);
        _front.Disc(Vector2.Zero, 0.4f, new Color(0, 0, 0, 0.35f));
        _figures.Draw(look, new FigurePose { Facing = 0.35f }, Vector2.Zero, Colors.WhiteSmoke);
        if (hasSack)
        {
            new Scenery(_front).Sack(new Vector2(0.42f, 0.1f));
        }

        _front.Move(Vector2.Zero, 1);
    }

    /// <summary>Whom an army shows: its lord, or else a champion, or else its most valuable squad.</summary>
    /// <param name="squads">Units and levels.</param>
    /// <param name="lord">Which of them is the lord, if one is.</param>
    protected static UnitDef LeaderOf(IReadOnlyList<(UnitDef Unit, int Level)> squads, int lord = -1) =>
        lord >= 0 ? squads[lord].Unit : squads.MaxBy(squad => (squad.Unit.Role == UnitRole.Champion, (long)squad.Unit.Price * squad.Level)).Unit;

    /// <summary>Something that is drawn in front of all places and armies.</summary>
    protected void Sign(Action draw) => _signs.Add(draw);

    /// <summary>A round sign in the middle of a tile.</summary>
    protected void DrawSign(Vector2 centre, string text, Color fill, Color edge) => Sign(() =>
    {
        const float Radius = 18;
        Vector2 body = centre - new Vector2(0, 16);
        DrawCircle(body, Radius, edge);
        DrawCircle(body, Radius - 2, fill);
        DrawLabel(body + new Vector2(0, 6), text, 17, Colors.White);
    });

    protected static bool IsOnSign(Vector2 centre, Vector2 point) => (centre - new Vector2(0, 16)).DistanceTo(point) <= 18;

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
        (Rect2 leave, Rect2 arrive) = (BoxOf(from), BoxOf(to));
        DrawArrow(start, start + way, leave, arrive, lines, color);
        if (end - way != start)
        {
            DrawArrow(end - way, end, leave, arrive, lines, color);
        }
    }

    /// <summary>A frame around a place, for those who stay there. It goes under what stands there, so that the name stays readable.</summary>
    protected void DrawStayFrame(Vector2 centre, PlaceShape shape, Color color)
    {
        Vector2[] diamond = Diamond(centre, FrameAround(shape));
        DrawPolyline([.. diamond, diamond[0]], Colors.Black, 6);
        DrawPolyline([.. diamond, diamond[0]], color, 3);
    }

    /// <summary>Lines of text about those who stay on a tile, above everything that stands there.</summary>
    protected void DrawStay(GridPoint tile, IReadOnlyList<string> lines) =>
        DrawLines(NearestCentreOf(tile) + new Vector2(0, BoxOf(tile).Position.Y - 16 - (lines.Count * WayLineHeight / 2f)), lines);

    /// <summary>What stands on a tile, with its name, around the middle of the tile. Ways and their text keep clear of it.</summary>
    private Rect2 BoxOf(GridPoint tile) => PlaceOn(tile) is { } shape ? BoxOfPlace(shape) : new Rect2(-24, -24, 48, 48);

    /// <summary>A line of text at a point of a tile, in front of everything that stands on the tiles.</summary>
    /// <param name="offset">From the middle of the tile to the middle of the foot of the text.</param>
    protected void DrawNote(GridPoint tile, Vector2 offset, string text) => DrawLabel(NearestCentreOf(tile) + offset, text, WayTextSize, Colors.White);

    /// <summary>
    /// It begins and ends outside the buildings and names of both places, and it keeps to its right, so that the ways there and
    /// back lie side by side. The text lies on the same side, further aside where it would cover one of the two places.
    /// </summary>
    /// <param name="leave">What stands where it begins, around that point.</param>
    /// <param name="arrive">What stands where it ends, around that point.</param>
    private void DrawArrow(Vector2 from, Vector2 to, Rect2 leave, Rect2 arrive, IReadOnlyList<string> lines, Color color)
    {
        Rect2[] places = [new(from + leave.Position, leave.Size), new(to + arrive.Position, arrive.Size)];
        (from, to) = (places[0].GetCenter(), places[1].GetCenter());
        Vector2 along = (to - from).Normalized();
        Vector2 right = new(-along.Y, along.X);

        // Out of the box at each end, but always with a third of the way left for the arrow.
        Vector2 start = from + (along * GapOf(leave)) + (right * WayAside);
        Vector2 end = to - (along * GapOf(arrive)) + (right * WayAside);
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
        float aside = WayAside + (Math.Abs(right.X) * size.X / 2) + (Math.Abs(right.Y) * size.Y / 2);
        for (int step = 0; step < 15 && Array.Exists(places, place => place.Intersects(new Rect2(middle + (right * aside) - (size / 2), size))); step++)
        {
            aside += WayStep;
        }

        DrawLines(middle + (right * aside), lines);

        float GapOf(Rect2 box) => Math.Min(Math.Min(box.Size.X / 2 / Math.Abs(along.X), box.Size.Y / 2 / Math.Abs(along.Y)), from.DistanceTo(to) / 3);
    }

    /// <summary>Lines of text around a point, one below the other.</summary>
    private void DrawLines(Vector2 middle, IReadOnlyList<string> lines)
    {
        float top = middle.Y - (lines.Count * WayLineHeight / 2f);
        for (int line = 0; line < lines.Count; line++)
        {
            DrawLabel(new Vector2(middle.X, top + ((line + 1) * WayLineHeight) - WayTextDescent), lines[line], WayTextSize, Colors.White);
        }
    }

    /// <summary>From one tile to another the short way round, in points of the view.</summary>
    protected Vector2 WayTo(GridPoint from, GridPoint to)
    {
        GridPoint delta = Grid.Delta(from, to);
        return CentreOf(new Vector2I(delta.X, delta.Y));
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

    /// <summary>The foot of the name of a place, below its nearest corner.</summary>
    private static float NameLine(PlaceShape shape) => (Scenery.MeasuresOf(shape).Reach * Ground.TileHeight) + 14;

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

    /// <summary>All patches of land that a part of the plane touches.</summary>
    private static HashSet<Vector2I> PatchesIn(Rect2 part)
    {
        HashSet<Vector2I> patches = [];
        int top = Mathf.FloorToInt(part.Position.Y * 2 / TileHeight);
        int bottom = Mathf.CeilToInt(part.End.Y * 2 / TileHeight);
        int left = Mathf.FloorToInt(part.Position.X * 2 / TileWidth);
        int right = Mathf.CeilToInt(part.End.X * 2 / TileWidth);

        // Steps of a few tiles are enough, because no patch is that small.
        const int Stride = LandLayer.PatchSize / 2;
        for (int sum = top; sum <= bottom + Stride; sum += Stride)
        {
            for (int difference = left; difference <= right + Stride; difference += Stride)
            {
                (int down, int across) = (Math.Min(sum, bottom), Math.Min(difference, right));
                patches.Add(LandLayer.PatchOf(new Vector2I(Mathf.FloorToInt((down + across) / 2f), Mathf.FloorToInt((down - across) / 2f))));
            }
        }

        return patches;
    }
}
