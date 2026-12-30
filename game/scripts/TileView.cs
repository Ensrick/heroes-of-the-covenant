using Covenant.Content;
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
    private const int TileWidth = 48;
    private const int TileHeight = 24;
    private const float ScrollSpeed = 900;

    /// <summary>Tall or wide things show although the middle of their tile is this far off the screen.</summary>
    private const float Outside = 140;
    private const float FastestZoom = 2.5f;
    private const float FollowSpeed = 7;

    /// <summary>The distance between two tiles, in the tiles of <see cref="Ground"/>, which places and figures are measured in.</summary>
    internal const float Step = TileWidth / Ground.TileWidth;

    /// <summary>
    /// Figures on the map are smaller than in battle. Nobody would see them as small as they are beside the houses, so they are still larger than
    /// the land. Everything below that belongs to them goes by this size.
    /// </summary>
    private const float FigureSize = 0.3f;
    private const float FigureOutline = 1.2f;
    private const float ArmyHalfWidth = 11;
    private const float LongHalfWidth = 15;

    /// <summary>How high people without an army reach above their feet.</summary>
    protected const float PersonHeight = 28;

    /// <summary>The flag with the number of squads, from the foot of the army to its upper left corner.</summary>
    private static readonly Rect2 Flag = new(-38, -42, 26, 19);

    /// <summary>A right button that moved less than this before it was released meant a click, not a drag.</summary>
    private const float SmallestDrag = 6;

    /// <summary>How far an arrow keeps to its right.</summary>
    private const float WayAside = 5;
    private const float ArrowLength = 14;
    private const float ArrowWidth = 8;
    private const int WayTextSize = 14;

    /// <summary>From far away names shrink more slowly than the land, but only so much larger than usual, or they would cover each other.</summary>
    private const float SmallestName = 0.75f;
    private const float LargestName = 1.5f;

    /// <summary>How much brighter a place is while the mouse points at it.</summary>
    private const float Light = 0.12f;
    private static readonly Vector2[] Crown = [new(-10, 0), new(-12, -13), new(-5, -6), new(0, -15), new(5, -6), new(12, -13), new(10, 0)];

    private readonly LandLayer _land = new(Step);
    private LandWaves? _waves;
    private readonly Brush _places = new();
    private readonly MapScenery _pictures = new();

    /// <summary>The ground of all places, see <see cref="PlaceDef.Ground"/>.</summary>
    private HashSet<GridPoint> _kept = [];

    /// <summary>Tiles on which a road ends at the picture of a place, and where on them, seen from their middle.</summary>
    private readonly Dictionary<GridPoint, Vector2> _roadEnds = [];

    /// <summary>Tiles of a road that the picture of a place shows by itself.</summary>
    private readonly HashSet<GridPoint> _paintedRoads = [];

    private readonly Scenery _scenery;

    /// <summary>The names of places lie in front of everything that stands on the land. Whoever loses a name loses the place.</summary>
    private readonly Brush _cloth = new();
    private readonly List<Banner> _banners = [];

    /// <summary>Figures lie in front of all places, because nobody may lose sight of an army behind a wall.</summary>
    private readonly Brush _front = new();

    /// <summary>Those of them whom a content pack shows in pictures.</summary>
    private readonly MapFigures _pictured = new(FigureSize, FigureOutline);
    private readonly FigureModel _figures;

    /// <summary>What the picture shows, from the back to the front, so that a click finds what the player sees.</summary>
    private readonly List<Thing> _things = [];

    /// <summary>Around names, figures and signs. They are small from far away, so a click close beside them means them too.</summary>
    private readonly List<(Depth Depth, Rect2 Box)> _boxes = [];

    /// <summary>The arrows on show with what they say, and the notes once all arrows are known.</summary>
    private readonly List<(Vector2 From, Vector2 To, IReadOnlyList<string> Lines, Color Color)> _arrows = [];
    private readonly List<(Vector2 Foot, IReadOnlyList<string> Lines, Color Color)> _stays = [];
    private readonly List<(WayNote Note, Color Color)> _wayNotes = [];

    /// <summary>The numbers and crowns of armies, and round signs. They lie in front of all figures, and behind the names of places.</summary>
    private readonly List<Action> _marks = [];

    /// <summary>Where the flags of armies are.</summary>
    private readonly List<Rect2> _flags = [];

    /// <summary>Signs lie in front of everything that stands on the tiles.</summary>
    private readonly List<Action> _signs = [];

    /// <summary>What they are drawn on, with everything else that lies on top.</summary>
    private readonly Node2D _over = new();
    private Vector2 _camera;
    private float _zoom = 1;
    private float _dragged;

    /// <summary>Where the view is going by itself, and how far from the middle of the screen that tile shall show.</summary>
    private (GridPoint Point, Vector2 Aside)? _follows;
    private EdgeScroll _edge = null!;

    protected TileView()
    {
        _scenery = new Scenery(_places);
        Pen = this;
        _figures = new FigureModel(_front) { Outline = FigureOutline };
    }

    /// <summary>What lies in front of what. All of one comes before all of the next.</summary>
    private enum Depth
    {
        Place,
        Figure,
        Sign,
        Name,
    }

    protected internal abstract Torus Grid { get; }

    /// <summary>What everything is drawn on at the moment: first the map itself, and then what lies on top of all figures.</summary>
    protected CanvasItem Pen { get; private set; }

    /// <summary>For the test.</summary>
    internal MapFigures Pictured => _pictured;

    internal MapScenery PlacePictures => _pictures;

    /// <summary>Which place covers a tile, for all tiles that lie under one.</summary>
    protected IReadOnlyDictionary<GridPoint, (GridPoint Tile, PlaceShape Shape)> Covered { get; private set; } = new Dictionary<GridPoint, (GridPoint, PlaceShape)>();

    /// <summary>All tiles where something may stand or be marked. A tile can come more than once.</summary>
    protected abstract IEnumerable<GridPoint> Occupied { get; }

    public override void _Ready()
    {
        if (_pictures.Definitions.Count > 0)
        {
            TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        }

        AddChild(_land);
        AddChild(_pictured);
        _over.Draw += DrawOver;
        AddChild(_over);
        AddChild(_edge = new EdgeScroll());
    }

    public override void _ExitTree() => _pictures.Dispose();

    /// <summary>Shows a tile in the middle, at once.</summary>
    /// <param name="aside">How far from the middle of the screen it shows instead, when something covers a part of the screen.</param>
    public void Focus(GridPoint point, Vector2 aside = default)
    {
        _camera = NearestCentreOf(point) - (aside / _zoom);
        _follows = null;
        QueueRedraw();
    }

    /// <summary>Whether something moves by itself, like the view on its way to a tile.</summary>
    internal virtual bool IsMoving => _follows is not null;

    /// <summary>Moves the view to a tile, quickly but so that the eye can follow. The player can take over at any time.</summary>
    /// <param name="aside">How far from the middle of the screen the tile shows in the end.</param>
    public void Follow(GridPoint point, Vector2 aside = default) => _follows = (point, aside);

    /// <summary>Shows a tile. The view moves there if it is on the screen already. From far away it jumps, so that nobody has to wait.</summary>
    /// <param name="aside">How far from the middle of the screen it shows in the end.</param>
    public void Show(GridPoint point, Vector2 aside = default)
    {
        if (GetViewportRect().HasPoint(ToScreen(point)))
        {
            Follow(point, aside);
        }
        else
        {
            Focus(point, aside);
        }
    }

    /// <summary>What the view looks at while it follows somebody to a tile: the tile, or where they are seen on the way.</summary>
    /// <param name="centre">The middle of the tile.</param>
    protected virtual Vector2 SeenOnTheWay(GridPoint goal, Vector2 centre) => centre;

    /// <summary>Moves the view by so many points of the map.</summary>
    protected void Move(Vector2 by)
    {
        _camera += by;
        QueueRedraw();
    }

    /// <summary>Where a tile is on the screen, or a point this far above its middle and to its right.</summary>
    public Vector2 ToScreen(GridPoint point, float above = 0, float aside = 0) =>
        ((NearestCentreOf(point) + new Vector2(aside, -above) - _camera) * _zoom) + (GetViewportRect().Size / 2);

    public override void _Process(double delta)
    {
        if (IsVisibleInTree())
        {
            _pictures.Move(delta);
        }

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
            Vector2 centre = NearestCentreOf(goal.Point);
            Vector2 seen = SeenOnTheWay(goal.Point, centre);
            Vector2 to = seen - (goal.Aside / _zoom);
            _camera = _camera.Lerp(to, 1 - MathF.Exp(-FollowSpeed * (float)delta));
            if (seen == centre && _camera.DistanceTo(to) < 0.5f / _zoom)
            {
                Focus(goal.Point, goal.Aside);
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
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left, DoubleClick: true } button:
                OnDoubleClick(button.Position);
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

                // The mouse is somewhere else now, although the same tile is still under it.
                OnMove(motion.Position - motion.Relative, motion.Position, isDown: false);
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
        if (_waves?.Fits(Grid) != true)
        {
            _waves = new LandWaves(Grid);
        }

        GroundPaint? paint = Surfaces;
        _land.Show(PatchesIn(seen.Grow(Outside)), LandAt, Version, paint);

        Pen.DrawSetTransform(origin, 0, Vector2.One * _zoom);
        _places.Clear();
        _pictures.Clear();
        _cloth.Clear();
        _banners.Clear();
        _front.Clear();
        _pictured.Clear();
        _marks.Clear();
        _flags.Clear();
        _signs.Clear();
        _things.Clear();
        _boxes.Clear();
        seen = seen.Grow(Outside);
        foreach ((GridPoint tile, Vector2 centre) in Occupied.Distinct().Select(tile => (tile, Centre: NearestCentreOf(tile))).Where(tile => seen.HasPoint(tile.Centre))
            .OrderBy(tile => tile.Centre.Y).ThenBy(tile => tile.Centre.X))
        {
            (int places, int front, int boxes) = (_places.Mark, _front.Mark, _boxes.Count);
            DrawOn(tile, centre);
            _things.Add(new Thing(tile, centre, (places, _places.Mark), (front, _front.Mark), (boxes, _boxes.Count)));
        }

        _pictures.DrawOn(this, _places);
        DrawBetween();
        _front.DrawOn(this);
        (_pictured.Position, _pictured.Scale) = (origin, Vector2.One * _zoom);
        _over.QueueRedraw();

        Land LandAt(int x, int y)
        {
            GridPoint tile = Grid.Wrap(x, y);
            Land land = LandOf(tile) with { Wave = _waves.At(tile) };
            return paint?.Under(land, tile) ?? land;
        }
    }

    /// <summary>Draws again only what lies on top, and not the whole map.</summary>
    protected void RedrawTop() => _over.QueueRedraw();

    private void DrawOver()
    {
        Pen = _over;
        Pen.DrawSetTransform((GetViewportRect().Size / 2) - (_camera * _zoom), 0, Vector2.One * _zoom);
        _marks.ForEach(mark => mark());
        _cloth.DrawOn(Pen);
        _banners.ForEach(banner => banner.WriteOn(Pen));
        foreach (Action sign in _signs)
        {
            sign();
        }

        DrawOnTop();
        Pen = this;
    }

    /// <summary>Another object whenever land may look different than before.</summary>
    protected internal abstract object Version { get; }

    internal virtual GroundPaint? Surfaces => null;

    /// <summary>What the land looks like on a tile.</summary>
    internal abstract Land LandOf(GridPoint tile);

    /// <summary>What a small map shows besides the land.</summary>
    internal virtual IEnumerable<Mark> Marks => [];

    /// <summary>The land within reach of a tile that the player needs to know right now, see <see cref="Torus.Distance"/>. Null if there is none.</summary>
    internal virtual (GridPoint Centre, int Distance)? LandInReach => null;

    /// <summary>The part of the plane that is on the screen.</summary>
    internal Rect2 Seen => new(_camera - (GetViewportRect().Size / 2 / _zoom), GetViewportRect().Size / _zoom);

    /// <summary>Draws all that stands on a tile. Those in front come later.</summary>
    protected abstract void DrawOn(GridPoint tile, Vector2 centre);

    /// <summary>As far as the player knows.</summary>
    private protected abstract TerrainDef TerrainOn(GridPoint tile);

    /// <summary>Draws what lies in front of buildings, and behind figures and names.</summary>
    protected virtual void DrawBetween()
    {
    }

    /// <summary>Draws what lies in front of everything that stands on the tiles.</summary>
    protected virtual void DrawOnTop()
    {
    }

    /// <summary>What place stands on a tile, if one does.</summary>
    protected abstract PlaceShape? PlaceOn(GridPoint tile);

    protected abstract void OnLeftClick(Vector2 at);

    /// <summary>The second of two quick clicks. The first one was a usual click.</summary>
    protected virtual void OnDoubleClick(Vector2 at) => OnLeftClick(at);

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
    /// The tile that a click means. Places and armies are drawn larger than their tile, so a click on any part of them that shows
    /// means them: names first, then armies, because they are drawn in front of all places, and of several
    /// the one closest to it, or in front of the others.
    /// </summary>
    protected GridPoint TileAt(Vector2 screen)
    {
        Vector2 point = ToWorld(screen);
        foreach (Depth depth in (Depth[])[Depth.Name, Depth.Sign, Depth.Figure, Depth.Place])
        {
            Thing[] hits = [.. _things.Where(thing => IsOn(thing, depth, point)).Reverse()];
            if (hits.Length > 0)
            {
                return hits.MinBy(thing => depth == Depth.Figure ? AsideOf(thing) : 0).Tile;
            }
        }

        return Grid.Wrap(CellAt(point));

        // How far to the side of a figure the point is, in steps so large that figures right behind each other are the same.
        int AsideOf(Thing thing) => _boxes[thing.Boxes.From..thing.Boxes.To].Where(box => box.Depth == Depth.Figure)
            .Select(box => (int)(Math.Abs(box.Box.GetCenter().X - point.X) / (ArmyHalfWidth / 3))).DefaultIfEmpty(int.MaxValue).Min();
    }

    private bool IsOn(Thing thing, Depth depth, Vector2 point)
    {
        if (_boxes[thing.Boxes.From..thing.Boxes.To].Exists(box => box.Depth == depth && box.Box.HasPoint(point))
            && (depth != Depth.Place || _pictures.Covers(thing.Centre, point)))
        {
            return true;
        }

        return depth switch
        {
            Depth.Figure => _front.Covers(point, thing.Front),
            Depth.Place => _places.Covers(point, thing.Places) || (PlaceOn(thing.Tile) is { } shape && IsInYard(shape, point - thing.Centre)),
            _ => false,
        };
    }

    /// <summary>The ground inside of a place belongs to it too.</summary>
    private static bool IsInYard(PlaceShape shape, Vector2 aside)
    {
        Vector2 way = Ground.FromView(aside);
        return Math.Max(Math.Abs(way.X), Math.Abs(way.Y)) <= Scenery.MeasuresOf(shape).Reach;
    }

    /// <summary>Says anew where all places stand, and who has built them if anybody knows.</summary>
    protected void Cover(IReadOnlyCollection<(GridPoint Tile, PlaceDef Place, string? Culture)> all)
    {
        (GridPoint Tile, PlaceShape Shape)[] places = [.. all.Select(one => (one.Tile, one.Place.Appearance))];
        Dictionary<GridPoint, (GridPoint, PlaceShape)> covered = [];
        foreach ((GridPoint at, PlaceShape shape) in places)
        {
            foreach (GridPoint tile in Grid.TilesWithin(at, 4 * Torus.DiagonalStep).Where(tile => IsUnder(shape, Grid.Delta(at, tile))))
            {
                covered.TryAdd(tile, (at, shape));
            }
        }

        // A place always counts for its own tile, however close the next one is.
        foreach ((GridPoint at, PlaceShape shape) in places)
        {
            covered[at] = (at, shape);
        }

        Covered = covered;
        _kept = [.. all.SelectMany(one => one.Place.GroundAround.Select(away => Grid.Offset(one.Tile, away)))];
        _roadEnds.Clear();
        _paintedRoads.Clear();
        foreach ((GridPoint at, PlaceDef place, string? culture) in all)
        {
            if (_pictures.RoadTo(place, culture, SceneryFiles.TerrainsAround(Grid, at, TerrainOn)) is { } point)
            {
                EndRoad(at, Ground.FromView(point) / Step);
            }
        }
    }

    /// <summary>A road that comes to the gate of a place ends there. One that comes from elsewhere, as on older maps, goes on under the walls.</summary>
    /// <param name="point">Where the picture wants it to end, in tiles of the map, seen from the middle of the place.</param>
    private void EndRoad(GridPoint at, Vector2 point)
    {
        GridPoint away = new(Mathf.RoundToInt(point.X), Mathf.RoundToInt(point.Y));
        GridPoint end = Grid.Offset(at, away);
        GridPoint[] under = [.. Covered.Where(tile => tile.Value.Tile == at && tile.Key != end && IsRoad(tile.Key)).Select(tile => tile.Key)];
        if (IsRoad(end) && Array.TrueForAll(under, tile => Grid.StepsBetween(at, tile) < Grid.StepsBetween(at, end)))
        {
            _roadEnds[end] = (point - new Vector2(away.X, away.Y)) * Step;
            _paintedRoads.UnionWith(under);
        }

        bool IsRoad(GridPoint tile) => TerrainOn(tile).Shape == LandShape.Road;
    }

    /// <summary>The land of a tile as it looks with everything that stands on the map. Nothing grows under a place, or on ground that belongs to one.</summary>
    private protected Land Built(Land land, GridPoint tile) => land with
    {
        IsBare = Covered.ContainsKey(tile) || _kept.Contains(tile),
        RoadEnd = _roadEnds.TryGetValue(tile, out Vector2 end) ? end : null,
        IsRoadPainted = _paintedRoads.Contains(tile),
    };

    /// <summary>Whether a click on the middle of a tile means this tile, and not something that covers it.</summary>
    internal bool IsOpen(GridPoint tile) => TileAt(ToScreen(tile)) == tile;

    /// <summary>
    /// Where a place can be clicked: this far above the middle of its tile. A picture from a pack may have a gap there, and then it is lower.
    /// </summary>
    internal Vector2 PlaceOnScreen(GridPoint tile, float above)
    {
        bool hasPicture = _things.Exists(thing => thing.Tile == tile && _boxes[thing.Boxes.From..thing.Boxes.To].Exists(box => box.Depth == Depth.Place));
        float[] heights = hasPicture ? [above, above / 2, 0] : [above];
        return heights.Select(height => ToScreen(tile, height)).FirstOrDefault(spot => TileAt(spot) == tile, ToScreen(tile, above));
    }

    /// <summary>Whether an army there stands in the middle of its tile, and not beside the walls of a place that reaches so far.</summary>
    internal bool IsClearOfPlaces(GridPoint tile) => !Covered.ContainsKey(tile);

    /// <summary>Which names of places show, and where on the screen.</summary>
    internal IEnumerable<(string Name, Rect2 Box)> Names => _banners.Select(banner => (banner.Name, OnScreen(banner.Box)));

    /// <summary>Where on the screen the flags of armies are.</summary>
    internal IEnumerable<Rect2> Flags => _flags.Select(OnScreen);

    private Rect2 OnScreen(Rect2 box) => new(((box.Position - _camera) * _zoom) + (GetViewportRect().Size / 2), box.Size * _zoom);

    /// <summary>Whether whatever stands on the tile under a point of the screen is drawn there, and not where another copy of that tile lies.</summary>
    internal bool IsDrawnAt(Vector2 screen) => ToScreen(GroundAt(screen)).DistanceTo(screen) <= TileWidth * _zoom;

    /// <summary>A place with its name, around the middle of its tile.</summary>
    private static Rect2 BoxOfPlace(PlaceShape shape)
    {
        (float reach, float height) = Scenery.MeasuresOf(shape);
        float top = Ground.ToView(-reach, -reach, height).Y;
        return new Rect2(-reach * Ground.TileWidth, top, reach * 2 * Ground.TileWidth, Banner.EndBelow(NameLine(shape)) - top);
    }

    /// <summary>
    /// Where an army stands: in the yard of a place, or in the middle of its tile. If that tile lies under the walls of a place
    /// beside it, it stands outside of them, on the same side.
    /// </summary>
    /// <param name="centre">The middle of its tile.</param>
    protected Vector2 FootOfArmy(GridPoint tile, Vector2 centre)
    {
        if (!Covered.TryGetValue(tile, out (GridPoint Tile, PlaceShape Shape) place))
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

        // Between the walls and the first tile that the place does not cover, all of them have the same room.
        float open = (MathF.Floor((reach + (Step / 2)) / Step) + 1) * Step;
        Vector2 aside = way * Math.Max(0, (Mathf.Lerp(reach + 0.1f, open, far / open) / far) - 1);
        return centre + Ground.ToView(aside.X, aside.Y);
    }

    /// <summary>A ring on the ground with some light inside. It goes under what stands there if it is drawn before that.</summary>
    /// <param name="radius">In the tiles of <see cref="Ground"/>.</param>
    protected void DrawRing(Vector2 centre, float radius, Color color, float width = 2.5f)
    {
        const int Corners = 48;
        Vector2[] circle = [.. Enumerable.Range(0, Corners).Select(corner => Vector2.FromAngle(corner * Mathf.Tau / Corners) * radius).Select(way => centre + Ground.ToView(way.X, way.Y))];
        Pen.DrawColoredPolygon(circle, color with { A = 0.22f });
        DrawLine([.. circle, circle[0]], color, width);
    }

    /// <summary>A line around all tiles that are no further away than this.</summary>
    protected void DrawReach(GridPoint centre, int distance, Color color)
    {
        Vector2 middle = NearestCentreOf(centre);
        Vector2[] corners = [.. CornersOf(distance).Select(corner => middle + PointOf(corner))];
        DrawLine([.. corners, corners[0]], color, width: 2.5f);
    }

    /// <summary>
    /// The corners of the land that is no further away than this, in cells from its middle. Steps to the side cost more than straight ones, so
    /// it has eight of them. The line runs half a tile outside of the middles of the last tiles.
    /// </summary>
    internal static Vector2[] CornersOf(int distance)
    {
        float straight = ((float)distance / Torus.StraightStep) + 0.5f;
        float aside = ((float)distance / Torus.DiagonalStep) + 0.5f;
        return [new(0, -straight), new(aside, -aside), new(straight, 0), new(aside, aside), new(0, straight), new(-aside, aside), new(-straight, 0), new(-aside, -aside)];
    }

    private void DrawLine(Vector2[] line, Color color, float width)
    {
        Pen.DrawPolyline(line, new Color(0, 0, 0, 0.55f), WidthOf(width) + 2.5f, antialiased: true);
        Pen.DrawPolyline(line, color, WidthOf(width), antialiased: true);
    }

    /// <summary>What stands on a tile, or the tile itself, on the screen.</summary>
    protected Rect2 ExtentOf(GridPoint tile)
    {
        Vector2 centre = NearestCentreOf(tile);
        Rect2 extent = new(centre - (new Vector2(TileWidth, TileHeight) / 2), new Vector2(TileWidth, TileHeight));
        if (PlaceOn(tile) is { } shape)
        {
            Rect2 place = BoxOfPlace(shape);
            extent = extent.Merge(place with { Position = centre + place.Position });
        }

        foreach (Thing thing in _things.Where(thing => thing.Tile == tile))
        {
            foreach ((_, Rect2 box) in _boxes[thing.Boxes.From..thing.Boxes.To])
            {
                extent = extent.Merge(box);
            }
        }

        return new Rect2(((extent.Position - _camera) * _zoom) + (GetViewportRect().Size / 2), extent.Size * _zoom);
    }

    /// <param name="scale">How large it is, in tiles.</param>
    protected void DrawFrame(Vector2 centre, Color color, float scale = 0.95f)
    {
        Vector2[] diamond = Diamond(centre, scale);
        Pen.DrawPolyline([.. diamond, diamond[0]], color, WidthOf(3));
    }

    /// <summary>How wide to draw a line. Nothing smooths them, so one that is thinner than a pixel from far away would have gaps.</summary>
    private float WidthOf(float line) => Math.Max(line, 1.5f / _zoom);

    /// <summary>How much larger names and paths are drawn than usual, so that they can still be read from far away.</summary>
    protected float SizeFromAfar => Math.Clamp(SmallestName / _zoom, 1, LargestName);

    /// <summary>How large a frame around a place is, in tiles of the map.</summary>
    protected static float FrameAround(PlaceShape shape) => ((Scenery.MeasuresOf(shape).Reach * 2) + 0.2f) / Step;

    /// <summary>Whether a tile this far from a place lies under it, so that nothing grows there.</summary>
    private static bool IsUnder(PlaceShape shape, GridPoint delta) => Math.Max(Math.Abs(delta.X), Math.Abs(delta.Y)) * Step <= Scenery.MeasuresOf(shape).Reach + (Step / 2);

    /// <param name="houses">How its people build.</param>
    /// <param name="name">Written on a banner below it. Without one there is no banner.</param>
    /// <param name="owner">Colour of its owner, or null if it belongs to nobody.</param>
    /// <param name="kind">Any number. It decides what this one looks like.</param>
    /// <param name="isRemembered">Nobody sees it at the moment, so it is pale.</param>
    /// <param name="isLit">Whether the mouse points at it.</param>
    /// <param name="culture">Whoever has built it, for a pack with pictures of their places.</param>
    /// <param name="tile">Where it stands. The land there can decide about its picture.</param>
    /// <param name="buildings">What stands there, as far as the player knows.</param>
    private protected void DrawPlace(
        Vector2 centre, GridPoint tile, PlaceDef place, BuildStyle houses, string name, Color? owner, Danger danger, int kind, bool isRemembered = false, bool isLit = false,
        string? culture = null, IReadOnlyCollection<string>? buildings = null)
    {
        PlaceShape shape = place.Appearance;
        (_scenery.Fog, _scenery.Haze) = isRemembered ? (Land.RememberedFog, Land.RememberedHaze) : (0, 0);
        _scenery.Fog -= isLit ? Light : 0;
        float below = NameLine(shape);
        if (_pictures.Add(place, culture, SceneryFiles.TerrainsAround(Grid, tile, TerrainOn), buildings, kind, centre, _places.Mark, Land.Dim(Colors.White, _scenery.Fog, _scenery.Haze)) is { } box)
        {
            _boxes.Add((Depth.Place, box));
            below = Math.Max(below, NameUnder(Around(-centre, box)));
            if (owner is { } color)
            {
                float reach = Scenery.MeasuresOf(shape).Reach;

                // It stands at the edge of the picture, however small that is.
                _scenery.Flag(Ground.FromView(centre) + new Vector2(0, -Math.Min(reach, box.Size.X / (2 * Ground.TileWidth))), 0, reach, color);
            }
        }
        else
        {
            _scenery.Place(shape, Ground.FromView(centre), owner ?? new Color(Factions.ColorOfNobody), kind, houses);
        }

        if (name.Length == 0)
        {
            return;
        }

        Vector2 top = centre + new Vector2(0, below);
        Banner banner = new(name, danger, top, SizeFromAfar) { Owner = owner ?? Banner.OfNobody, IsRemembered = isRemembered, IsLit = isLit };
        banner.KeepClearOf(_banners);
        banner.PaintOn(_cloth);
        _banners.Add(banner);
        _boxes.Add((Depth.Name, banner.Box.Grow(2)));
    }

    /// <summary>An army is its leader on a ring in the colour of its side, beside a flag with the number of its squads.</summary>
    /// <param name="foot">See <see cref="FootOfArmy"/>.</param>
    /// <param name="edge">Colour of the edge of its flag.</param>
    /// <param name="hasLord">Gives it a crown.</param>
    /// <param name="isSelected">Gives it a second, white ring.</param>
    /// <param name="walk">Where it looks, and how it moves.</param>
    /// <param name="isLit">Whether the mouse points at it. That gives it a thinner ring.</param>
    /// <param name="goal">Colour of a wide ring that marks it as the goal of somebody.</param>
    /// <param name="pictures">What a content pack shows instead of the leader, and by which number the map knows them again.</param>
    private protected void DrawArmy(
        Vector2 foot, LookDef leader, int squads, Color fill, Color edge, bool hasLord, bool isSelected = false, FigurePose? walk = null, bool isLit = false,
        Color? goal = null, (int Id, UnitPictures Pictures)? pictures = null)
    {
        float height = -Ground.ToView(0, 0, FigureModel.HeightOf(leader)).Y * FigureSize;
        float half = pictures is null || leader is { Mount: null, Body: BodyShape.Person } ? ArmyHalfWidth : LongHalfWidth;
        _boxes.Add((Depth.Figure, new Rect2(foot - new Vector2(half, height + 5), new Vector2(half * 2, height + 15))));
        _front.Move(foot, FigureSize);
        float radius = leader.Mount is null ? 0.48f : 0.62f;
        _front.Disc(Vector2.Zero, radius, new Color(0, 0, 0, 0.35f));
        _front.Ring(Vector2.Zero, radius - 0.02f, radius + 0.1f, fill);
        if (isSelected)
        {
            _front.Ring(Vector2.Zero, radius + 0.1f, radius + 0.22f, Colors.White);
        }
        else if (isLit)
        {
            _front.Ring(Vector2.Zero, radius + 0.1f, radius + 0.17f, new Color(1, 1, 1, 0.8f));
        }

        if (goal is { } color)
        {
            _front.Ring(Vector2.Zero, radius + 0.27f, radius + 0.45f, new Color(0, 0, 0, 0.55f));
            _front.Ring(Vector2.Zero, radius + 0.3f, radius + 0.42f, color);
        }

        _front.Move(foot, 1);

        // A troll is wider than a man, and would stand in front of its own flag.
        Rect2 flag = Flag with { Position = Flag.Position - new Vector2(Math.Max(0, height - 30) * 0.4f, 0) };
        flag = walk?.Pace > 0 ? flag : AboveNames(foot, flag);
        _flags.Add(new Rect2(foot + flag.Position, flag.Size));
        _front.Bar(new Rect2(flag.End.X - 1, flag.Position.Y - 3, 3, -flag.Position.Y + 3), Colors.Black);
        _front.Bar(flag.Grow(1.5f), edge);
        _front.Bar(flag, fill.Darkened(0.15f));
        _front.Move(foot, FigureSize);
        FigurePose pose = walk ?? new FigurePose { Facing = 0.35f };
        if (pictures is { } seen)
        {
            _pictured.Add(seen.Id, seen.Pictures, foot, leader, pose, fill);
        }
        else
        {
            _figures.Draw(leader, pose, Vector2.Zero, fill);
            _pictured.Add(foot, leader, pose, fill);
        }

        _front.Move(Vector2.Zero, 1);
        _marks.Add(() =>
        {
            DrawLabel(foot + flag.GetCenter() + new Vector2(0, 6), squads.ToString(System.Globalization.CultureInfo.InvariantCulture), 16, Colors.White);
            if (hasLord)
            {
                Vector2 brow = foot + (Ground.ToView(0, 0, FigureModel.HeightOf(leader)) * FigureSize) - new Vector2(-2, 1);
                Vector2[] crown = [.. Crown.Select(point => brow + (point * 0.45f))];
                Pen.DrawColoredPolygon(crown, Colors.Gold);
                Pen.DrawPolyline([.. crown, crown[0]], Colors.Black, 1);
            }
        });
    }

    /// <summary>
    /// Raises the flag of an army above every name that would cover it. All of those belong to places further back, so they are
    /// known already. While somebody walks past names, their flag does not jump up and down.
    /// </summary>
    private Rect2 AboveNames(Vector2 foot, Rect2 flag)
    {
        const float Gap = 5;
        for (int tries = 0; tries < 6 && _banners.Find(banner => banner.Box.Grow(Gap - 1).Intersects(new Rect2(foot + flag.Position, flag.Size))) is { } name; tries++)
        {
            flag.Position = new Vector2(flag.Position.X, name.Box.Position.Y - foot.Y - Gap - flag.Size.Y);
        }

        return flag;
    }

    /// <summary>Somebody who stands on the map without being an army.</summary>
    /// <param name="hasSack">Puts a sack beside them.</param>
    private protected void DrawFigure(Vector2 foot, LookDef look, bool hasSack)
    {
        _boxes.Add((Depth.Figure, new Rect2(foot - new Vector2(ArmyHalfWidth, PersonHeight + 2), new Vector2(ArmyHalfWidth * 2, PersonHeight + 10))));
        _front.Move(foot, FigureSize);
        _front.Disc(Vector2.Zero, 0.4f, new Color(0, 0, 0, 0.35f));
        FigurePose pose = new() { Facing = 0.35f };
        _figures.Draw(look, pose, Vector2.Zero, Colors.WhiteSmoke);
        _pictured.Add(foot, look, pose, Colors.WhiteSmoke, hasSack);
        if (hasSack)
        {
            new Scenery(_front).Sack(MapFigures.SackBeside);
        }

        _front.Move(Vector2.Zero, 1);
    }

    /// <summary>Whom an army shows: its lord, or else a champion, or else its most valuable squad.</summary>
    /// <param name="squads">Units and levels.</param>
    /// <param name="lord">Which of them is the lord, if one is.</param>
    protected static UnitDef LeaderOf(IReadOnlyList<(UnitDef Unit, int Level)> squads, int lord = -1) =>
        lord >= 0 ? squads[lord].Unit : squads.MaxBy(squad => (squad.Unit.Role == UnitRole.Champion, (long)squad.Unit.Price * squad.Level)).Unit;

    /// <summary>Something that is drawn in front of all places, armies and names.</summary>
    protected void Sign(Action draw) => _signs.Add(draw);

    /// <summary>A round sign in the middle of a tile. It is higher than a name, so that it shows behind one, too.</summary>
    protected void DrawSign(Vector2 centre, string text, Color fill, Color edge)
    {
        const float Radius = 18;
        Vector2 body = centre - new Vector2(0, 16);
        _boxes.Add((Depth.Sign, new Rect2(body - new Vector2(Radius, Radius), new Vector2(Radius * 2, Radius * 2))));
        _marks.Add(() =>
        {
            Pen.DrawCircle(body, Radius, edge);
            Pen.DrawCircle(body, Radius - 2, fill);
            DrawLabel(body + new Vector2(0, 6), text, 17, Colors.White);
        });
    }

    protected void DrawLabel(Vector2 bottomCentre, string text, int size, Color color)
    {
        Font font = ThemeDB.FallbackFont;
        Vector2 at = bottomCentre - new Vector2(font.GetStringSize(text, fontSize: size).X / 2, 0);
        Pen.DrawStringOutline(font, at, text, fontSize: size, size: 4, modulate: Colors.Black);
        Pen.DrawString(font, at, text, fontSize: size, modulate: color);
    }

    /// <summary>What the arrows on show say, and what these notes must not cover.</summary>
    internal (IReadOnlyList<WayNote> Notes, IReadOnlyList<Rect2> Taken) WayNotes => ([.. _wayNotes.Select(note => note.Note)], TakenByOthers());

    /// <summary>
    /// An arrow from one tile to another, the short way round, with lines of text beside it. Near a seam it is drawn from both
    /// ends, so that each end shows where it belongs. The text shows with <see cref="DrawWayNotes"/>, in front of all arrows.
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
        Pen.DrawPolyline([.. diamond, diamond[0]], Colors.Black, WidthOf(3) + 3);
        Pen.DrawPolyline([.. diamond, diamond[0]], color, WidthOf(3));
    }

    /// <summary>Lines of text about those who stay on a tile, above everything that stands there. They show with <see cref="DrawWayNotes"/>, too.</summary>
    protected void DrawStay(GridPoint tile, IReadOnlyList<string> lines, Color color) =>
        _stays.Add((NearestCentreOf(tile) + new Vector2(0, BoxOf(tile).Position.Y - 12), lines, color));

    /// <summary>Forgets what the ways said in the last picture.</summary>
    protected void ForgetWayNotes()
    {
        _arrows.Clear();
        _stays.Clear();
        _wayNotes.Clear();
    }

    /// <summary>What the ways say, in front of all arrows and beside whatever stands on the land.</summary>
    protected void DrawWayNotes()
    {
        List<Rect2> taken = TakenByOthers();

        // Whoever stays is best told of right above their place. Where something stands in the way, they wait until all arrows have
        // their notes, because those have to be close to an arrow.
        ILookup<bool, (Vector2 Foot, IReadOnlyList<string> Lines, Color Color)> stays =
            _stays.ToLookup(stay => WayNote.Above(stay.Foot, stay.Lines).Box is var box && !taken.Exists(other => other.Intersects(box)));
        foreach ((Vector2 foot, IReadOnlyList<string> lines, Color color) in stays[true])
        {
            Add(WayNote.Above(foot, lines), color);
        }

        for (int arrow = 0; arrow < _arrows.Count; arrow++)
        {
            (Vector2 from, Vector2 to, IReadOnlyList<string> lines, Color color) = _arrows[arrow];
            WayNote note = WayNote.Beyond((from, to), lines, taken, [.. _arrows.Where((_, other) => other != arrow).Select(other => (other.From, other.To))]);
            Add(note, color);
        }

        foreach ((Vector2 foot, IReadOnlyList<string> lines, Color color) in stays[false])
        {
            Add(WayNote.Near(foot, lines, taken, [.. _arrows.Select(arrow => (arrow.From, arrow.To))]), color);
        }

        _wayNotes.ForEach(note => note.Note.DrawOn(Pen, note.Color));

        void Add(WayNote note, Color color)
        {
            _wayNotes.Add((note, color));
            taken.Add(note.Box);
        }
    }

    /// <summary>Everything that stands on the tiles in sight: places with their names, armies, and whoever else travels.</summary>
    private List<Rect2> TakenByOthers() =>
        [.. _boxes.Select(box => box.Box), .. _things.Where(thing => PlaceOn(thing.Tile) is not null).Select(thing => Around(thing.Centre, BoxOf(thing.Tile)))];

    /// <summary>A box that is known from the middle of its tile.</summary>
    private static Rect2 Around(Vector2 centre, Rect2 box) => new(centre + box.Position, box.Size);

    /// <summary>What stands on a tile, with its name, around the middle of the tile. Ways and their text keep clear of it.</summary>
    private Rect2 BoxOf(GridPoint tile)
    {
        if (PlaceOn(tile) is not { } shape)
        {
            return new Rect2(-24, -24, 48, 48);
        }

        // A picture from a pack may be larger, and the name stands below it.
        Rect2 whole = BoxOfPlace(shape);
        foreach (Thing thing in _things.Where(thing => thing.Tile == tile))
        {
            foreach ((Depth depth, Rect2 box) in _boxes[thing.Boxes.From..thing.Boxes.To])
            {
                if (depth == Depth.Place)
                {
                    Rect2 picture = Around(-thing.Centre, box);
                    whole = whole.Merge(picture with { Size = new Vector2(picture.Size.X, Banner.EndBelow(NameUnder(picture)) - picture.Position.Y) });
                }
            }
        }

        return whole;
    }

    /// <summary>A line of text at a point of a tile, in front of everything that stands on the tiles.</summary>
    /// <param name="offset">From the middle of the tile to the middle of the foot of the text.</param>
    protected void DrawNote(GridPoint tile, Vector2 offset, string text) => DrawLabel(NearestCentreOf(tile) + offset, text, WayTextSize, Colors.White);

    /// <summary>
    /// It begins and ends outside the buildings and names of both places, and it keeps to its right, so that the ways there and
    /// back lie side by side. The text lies on the same side, see <see cref="WayNote"/>.
    /// </summary>
    /// <param name="leave">What stands where it begins, around that point.</param>
    /// <param name="arrive">What stands where it ends, around that point.</param>
    private void DrawArrow(Vector2 from, Vector2 to, Rect2 leave, Rect2 arrive, IReadOnlyList<string> lines, Color color)
    {
        Rect2[] places = [Around(from, leave), Around(to, arrive)];
        (from, to) = (places[0].GetCenter(), places[1].GetCenter());
        Vector2 along = (to - from).Normalized();
        Vector2 right = new(-along.Y, along.X);

        // Out of the box at each end, but always with a third of the way left for the arrow.
        Vector2 start = from + (along * GapOf(leave)) + (right * WayAside);
        Vector2 end = to - (along * GapOf(arrive)) + (right * WayAside);
        Vector2 neck = end - (along * ArrowLength);
        Vector2[] head = [end, neck + (right * ArrowWidth), neck - (right * ArrowWidth)];
        Pen.DrawLine(start, neck, Colors.Black, WidthOf(3) + 4);
        Pen.DrawLine(start, neck, color, WidthOf(3));
        Pen.DrawColoredPolygon(head, color);
        Pen.DrawPolyline([.. head, head[0]], Colors.Black, 2);
        _arrows.Add((start, neck, lines, color));

        float GapOf(Rect2 box) => Math.Min(Math.Min(box.Size.X / 2 / Math.Abs(along.X), box.Size.Y / 2 / Math.Abs(along.Y)), from.DistanceTo(to) / 3);
    }

    /// <summary>From one tile to another the short way round, in points of the view.</summary>
    protected Vector2 WayTo(GridPoint from, GridPoint to)
    {
        GridPoint delta = Grid.Delta(from, to);
        return CentreOf(new Vector2I(delta.X, delta.Y));
    }

    private static Vector2 CentreOf(Vector2I cell) => PointOf(cell);

    /// <summary>Where a point between the middles of cells lies in the plane.</summary>
    internal static Vector2 PointOf(Vector2 cell) => new((cell.X - cell.Y) * TileWidth / 2, (cell.X + cell.Y) * TileHeight / 2);

    /// <summary>The other way round.</summary>
    internal static Vector2 CellOf(Vector2 point) => new((point.X / TileWidth) + (point.Y / TileHeight), (point.Y / TileHeight) - (point.X / TileWidth));

    /// <summary>The unwrapped cell under a point, which may lie outside the map.</summary>
    private static GridPoint CellAt(Vector2 point)
    {
        Vector2 cell = CellOf(point);
        return new GridPoint(Mathf.RoundToInt(cell.X), Mathf.RoundToInt(cell.Y));
    }

    /// <summary>Of all copies of a tile, the one nearest to the camera. Nothing jumps when a seam is crossed.</summary>
    protected Vector2 NearestCentreOf(GridPoint point)
    {
        GridPoint current = CellAt(_camera);
        GridPoint delta = Grid.Delta(Grid.Wrap(current), point);
        return CentreOf(new Vector2I(current.X + delta.X, current.Y + delta.Y));
    }

    /// <summary>Where the banner with the name of a place begins, just below its nearest corner.</summary>
    protected static float NameLine(PlaceShape shape) => (Scenery.MeasuresOf(shape).Reach * Ground.TileHeight) + 3;

    /// <summary>The same below a picture of a place.</summary>
    /// <param name="picture">Around the middle of its tile.</param>
    private static float NameUnder(Rect2 picture) => picture.End.Y + 3;

    private static Vector2[] Diamond(Vector2 centre, float scale)
    {
        // Half a pixel of overlap hides hairline gaps between neighbours.
        float x = (TileWidth * scale / 2) + 0.5f;
        float y = (TileHeight * scale / 2) + 0.5f;
        return [centre + new Vector2(0, -y), centre + new Vector2(x, 0), centre + new Vector2(0, y), centre + new Vector2(-x, 0)];
    }

    private Vector2 ToWorld(Vector2 screen) => ((screen - (GetViewportRect().Size / 2)) / _zoom) + _camera;

    /// <summary>A small map on a large screen always shows larger than anybody can zoom in elsewhere.</summary>
    private void ZoomBy(float factor)
    {
        float smallest = SmallestZoom();
        _zoom = Mathf.Clamp(_zoom * factor, smallest, Math.Max(smallest, FastestZoom));
        QueueRedraw();
    }

    /// <summary>
    /// Furthest zoom out at which every tile on the screen is closer to the middle than any of its copies. So no tile shows twice,
    /// and all that stands on the land is where the land shows it. Two tiles are to spare, because the middle of the screen can lie
    /// half a tile away from that of its tile, and so can each corner.
    /// </summary>
    private float SmallestZoom()
    {
        Vector2 size = GetViewportRect().Size;
        return ((size.X / TileWidth) + (size.Y / TileHeight)) / (Math.Min(Grid.Width, Grid.Height) - 2);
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

    /// <summary>All that was drawn for one tile.</summary>
    /// <param name="Places">Which part of the brush for places.</param>
    /// <param name="Front">Which part of the brush for figures.</param>
    private readonly record struct Thing(GridPoint Tile, Vector2 Centre, (int From, int To) Places, (int From, int To) Front, (int From, int To) Boxes);
}
