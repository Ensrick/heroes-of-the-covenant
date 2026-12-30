using Covenant.Content;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Shows a map to whoever makes it, all of it and without fog, and tells what the mouse does to it.</summary>
internal sealed partial class EditorView : TileView
{
    private readonly GameContent _content;
    private readonly Dictionary<char, TerrainDef> _lands = [];
    private LandColors _colors = null!;

    private readonly Dictionary<GridPoint, MapSite> _sites = [];
    private readonly Dictionary<GridPoint, MapStart> _starts = [];
    private readonly Dictionary<GridPoint, MapEvent> _events = [];
    private readonly HashSet<GridPoint> _brush = [];
    private MapFile _map = null!;
    private Torus _grid = null!;
    private GridPoint _mouse;

    /// <summary>What the mouse points at, which can be the sign or the roof above the tile where it is.</summary>
    private GridPoint? _pointed;
    private int _reach;

    public EditorView(GameContent content, MapFile map)
    {
        _content = content;
        Map = map;
    }

    /// <summary>The left button went down on a tile, or was dragged onto it. Only the first tile begins something new.</summary>
    public event Action<GridPoint, bool>? Touched;

    /// <summary>The right button was clicked on a tile, or on what stands there.</summary>
    public event Action<GridPoint>? Opened;

    public MapFile Map
    {
        get => _map;
        set
        {
            // Only another start changes whose land something is, and nobody waits for that with every stroke of the brush.
            bool isSame = _map is { } before && ReferenceEquals(before.Starts, value.Starts) && (before.Rows[0].Length, before.Rows.Count) == (value.Rows[0].Length, value.Rows.Count);
            _map = value;
            _grid = new Torus(value.Rows[0].Length, value.Rows.Count);
            _colors = isSame ? _colors : new LandColors(value.HomelandsOf(_content), _grid);
            _lands.Clear();
            _sites.Clear();
            _starts.Clear();
            _events.Clear();
            foreach ((string sign, string terrain) in value.Legend)
            {
                _lands[sign[0]] = _content.Terrains[terrain];
            }

            foreach (MapSite site in value.Sites)
            {
                GridPoint at = new(site.X, site.Y);
                _sites[at] = site;
            }

            Cover([.. _sites.Select(site => (site.Key, _content.Places[site.Value.Place], value.BuildersOf(site.Value)?.Culture))]);

            foreach (MapStart start in value.Starts)
            {
                _starts[new GridPoint(start.X, start.Y)] = start;
            }

            foreach (MapEvent planned in value.Events)
            {
                _events[planned.Position] = planned;
            }

            QueueRedraw();
        }
    }

    /// <summary>How far the brush goes around the mouse, as <see cref="Torus.Distance"/> measures it.</summary>
    public int Reach
    {
        get => _reach;
        set
        {
            _reach = value;
            MoveBrush(_mouse);
        }
    }

    /// <summary>Whether a click changes the ground, and not what stands on it.</summary>
    public bool PaintsLand { get; set; } = true;

    protected internal override Torus Grid => _grid;

    protected override IEnumerable<GridPoint> Occupied => _brush.Concat(_sites.Keys).Concat(_starts.Keys).Concat(_events.Keys);

    protected internal override object Version => _map;

    internal override Land LandOf(GridPoint tile)
    {
        TerrainDef terrain = TerrainOn(tile);
        (Color color, LandTint? tint) = _colors.Of(terrain, tile);
        return Built(new Land(color, terrain.Shape, LandPainter.HashOf(tile.X, tile.Y), Tint: tint), tile);
    }

    private protected override TerrainDef TerrainOn(GridPoint tile) => _lands[_map.Rows[tile.Y][tile.X]];

    protected override void DrawOn(GridPoint tile, Vector2 centre)
    {
        if (_sites.TryGetValue(tile, out MapSite? site))
        {
            PlaceDef place = _content.Places[site.Place];
            DrawPlace(centre, tile, place, _map.HousesOf(_content, site), site.Name, owner: null, site.Guards.Count > 0 || place.Home is { Count: > 0 } ? Danger.Unknown : Danger.None, (int)(LandPainter.HashOf(tile.X, tile.Y) % 8),
                culture: _map.BuildersOf(site)?.Culture);
        }

        if (_starts.TryGetValue(tile, out MapStart? start))
        {
            (UnitDef Unit, int Level)[] squads = [.. start.Squads.Select(squad => (_content.Units[squad.Unit], squad.Level))];
            bool hasLord = squads.Any(squad => squad.Unit.Role == UnitRole.Champion);
            Vector2 foot = FootOfArmy(tile, centre);
            UnitDef? leader = squads.Length > 0 ? LeaderOf(squads) : null;
            DrawArmy(foot, leader is null ? LookDef.Of(UnitRole.Infantry) : _content.LookOf(leader, _content.AsPlayed(start.Faction)), squads.Length, new Color(start.Faction.Color), Colors.Black, hasLord);

            // Below the name of the place, if there is one.
            Vector2 name = PlaceOn(tile) is { } under ? centre + new Vector2(0, Banner.EndBelow(NameLine(under)) + 14) : foot + new Vector2(0, 26);
            Sign(() => DrawLabel(name, start.Faction.Name, 14, Colors.White));
        }

        if (_events.ContainsKey(tile))
        {
            DrawSign(centre, "!", Colors.RebeccaPurple, Colors.White);
        }
    }

    protected override PlaceShape? PlaceOn(GridPoint tile) => _sites.TryGetValue(tile, out MapSite? site) ? _content.Places[site.Place].Appearance : null;

    /// <summary>The part of the screen that no bar covers.</summary>
    public required Func<Rect2> FreeArea { get; init; }

    /// <summary>
    /// The name of the event that the mouse points at, and where it is on the screen. If the names of all of them showed at once,
    /// they would cover places, armies and each other.
    /// </summary>
    internal (MapNote Note, Rect2 Box, Rect2 About)? EventUnderMouse
    {
        get
        {
            if (_pointed is not { } tile || !_events.TryGetValue(tile, out MapEvent? planned))
            {
                return null;
            }

            // Above the event, or below it where the bar at the top is too close.
            const float Gap = 8;
            MapNote note = new(planned.Name, Colors.White);
            Rect2 about = ExtentOf(tile);
            Rect2 free = FreeArea().Grow(-Gap);
            float left = Math.Clamp(about.GetCenter().X - (note.Size.X / 2), free.Position.X, Math.Max(free.Position.X, free.End.X - note.Size.X));
            float above = about.Position.Y - Gap - note.Size.Y;
            return (note, new Rect2(new Vector2(left, above >= free.Position.Y ? above : about.End.Y + Gap), note.Size), about);
        }
    }

    /// <summary>What a click would change, in front of everything.</summary>
    protected override void DrawOnTop()
    {
        foreach (GridPoint tile in _brush)
        {
            Vector2 centre = NearestCentreOf(tile);
            if (!PaintsLand && PlaceOn(tile) is { } shape)
            {
                DrawFrame(centre, Colors.White, FrameAround(shape));
            }
            else
            {
                DrawFrame(centre, Colors.White);
            }
        }

        if (EventUnderMouse is { } planned)
        {
            Pen.DrawSetTransform(Vector2.Zero);
            planned.Note.DrawOn(Pen, planned.Box, planned.About);
        }
    }

    protected override void OnLeftClick(Vector2 at) => Touched?.Invoke(PointedAt(at), true);

    protected override void OnRightClick(Vector2 at) => Opened?.Invoke(TileAt(at));

    protected override void OnMove(Vector2 before, Vector2 now, bool isDown)
    {
        if (isDown)
        {
            foreach (GridPoint tile in GroundBetween(before, now))
            {
                Touched?.Invoke(tile, false);
            }
        }

        _pointed = TileAt(now);
        MoveBrush(PointedAt(now));
    }

    /// <summary>Land lies under everything. Whatever else is put on the map is put where the mouse points, also at the roof of a place.</summary>
    private GridPoint PointedAt(Vector2 at) => PaintsLand ? GroundAt(at) : TileAt(at);

    private void MoveBrush(GridPoint tile)
    {
        _mouse = tile;
        _brush.Clear();
        _brush.UnionWith(_grid.TilesWithin(tile, _reach));
        QueueRedraw();
    }
}
