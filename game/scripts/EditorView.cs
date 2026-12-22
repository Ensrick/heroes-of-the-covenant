using Covenant.Content;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Shows a map to whoever makes it, all of it and without fog, and tells what the mouse does to it.</summary>
internal sealed partial class EditorView : TileView
{
    private readonly GameContent _content;
    private readonly Dictionary<char, (Color Color, LandShape Shape)> _lands = [];

    /// <summary>Tiles that lie under a place.</summary>
    private readonly HashSet<GridPoint> _bare = [];
    private readonly Dictionary<GridPoint, MapSite> _sites = [];
    private readonly Dictionary<GridPoint, MapStart> _starts = [];
    private readonly Dictionary<GridPoint, MapEvent> _events = [];
    private readonly HashSet<GridPoint> _brush = [];
    private MapFile _map = null!;
    private Torus _grid = null!;
    private GridPoint _mouse;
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
            _map = value;
            _grid = new Torus(value.Rows[0].Length, value.Rows.Count);
            _lands.Clear();
            _bare.Clear();
            _sites.Clear();
            _starts.Clear();
            _events.Clear();
            foreach ((string sign, string terrain) in value.Legend)
            {
                TerrainDef land = _content.Terrains[terrain];
                _lands[sign[0]] = (new Color(land.Color), land.Shape);
            }

            foreach (MapSite site in value.Sites)
            {
                GridPoint at = new(site.X, site.Y);
                PlaceShape shape = _content.Places[site.Place].Look;
                _sites[at] = site;
                _bare.UnionWith(_grid.TilesWithin(at, 4 * Torus.DiagonalStep).Where(tile => IsUnder(shape, _grid.Delta(at, tile))));
            }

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

    protected override Torus Grid => _grid;

    protected override IEnumerable<GridPoint> Occupied => _brush.Concat(_sites.Keys).Concat(_starts.Keys).Concat(_events.Keys);

    private protected override Land LandOf(GridPoint tile)
    {
        (Color color, LandShape shape) = _lands[_map.Rows[tile.Y][tile.X]];
        return new Land(color, shape, LandPainter.HashOf(tile.X, tile.Y), IsBare: _bare.Contains(tile));
    }

    protected override void DrawOn(GridPoint tile, Vector2 centre)
    {
        if (_brush.Contains(tile))
        {
            DrawFrame(centre, Colors.White);
        }

        PlaceShape? place = PlaceOn(tile);
        if (place is { } shape)
        {
            MapSite site = _sites[tile];
            DrawPlace(centre, shape, site.Name, new Color(Factions.ColorOfNobody), isDangerous: site.Guards.Count > 0, (int)(LandPainter.HashOf(tile.X, tile.Y) % 8));
        }

        if (_starts.TryGetValue(tile, out MapStart? start))
        {
            (UnitDef Unit, int Level)[] squads = [.. start.Squads.Select(squad => (_content.Units[squad.Unit], squad.Level))];
            bool hasLord = squads.Any(squad => squad.Unit.Role == UnitRole.Champion);
            Vector2 foot = FootOfArmy(centre, place);
            UnitDef? leader = squads.Length > 0 ? LeaderOf(squads) : null;
            DrawArmy(foot, leader?.Look ?? LookDef.Of(leader?.Role ?? UnitRole.Infantry), squads.Length, new Color(start.Faction.Color), Colors.Black, hasLord);
            Sign(() => DrawLabel(foot + new Vector2(0, 26), start.Faction.Name, 14, Colors.White));
        }

        if (_events.TryGetValue(tile, out MapEvent? planned))
        {
            DrawSign(centre, "!", Colors.RebeccaPurple, Colors.White);
            Sign(() => DrawLabel(centre + new Vector2(0, 18), planned.Name, 14, Colors.White));
        }
    }

    protected override Rect2 BoxOf(GridPoint tile) => PlaceOn(tile) is { } shape ? BoxOfPlace(shape) : base.BoxOf(tile);

    protected override bool IsCovered(GridPoint tile, Vector2 centre, Vector2 point) =>
        (_events.ContainsKey(tile) && IsOnSign(centre, point)) || (_starts.ContainsKey(tile) && IsOnArmy(FootOfArmy(centre, PlaceOn(tile)), point))
            || (PlaceOn(tile) is { } shape && IsOnPlace(centre, shape, point));

    private PlaceShape? PlaceOn(GridPoint tile) => _sites.TryGetValue(tile, out MapSite? site) ? _content.Places[site.Place].Look : null;

    protected override void OnLeftClick(Vector2 at) => Touched?.Invoke(GroundAt(at), true);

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

        MoveBrush(GroundAt(now));
    }

    private void MoveBrush(GridPoint tile)
    {
        _mouse = tile;
        _brush.Clear();
        _brush.UnionWith(_grid.TilesWithin(tile, _reach));
        QueueRedraw();
    }
}
