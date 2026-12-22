using Covenant.Content;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Shows a map to whoever makes it, all of it and without fog, and tells what the mouse does to it.</summary>
internal sealed partial class EditorView : TileView
{
    private readonly GameContent _content;
    private readonly Dictionary<char, Color> _colors = [];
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
            // Every stroke of the brush makes a new map of the same size.
            (int width, int height) = (value.Rows[0].Length, value.Rows.Count);
            if (_map is null || (_grid.Width, _grid.Height) != (width, height))
            {
                _grid = new Torus(width, height);
            }

            _map = value;
            _colors.Clear();
            _sites.Clear();
            _starts.Clear();
            _events.Clear();
            foreach ((string sign, string terrain) in value.Legend)
            {
                _colors[sign[0]] = new Color(_content.Terrains[terrain].Color);
            }

            foreach (MapSite site in value.Sites)
            {
                _sites[new GridPoint(site.X, site.Y)] = site;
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

    protected override IEnumerable<GridPoint> Pointed => _brush;

    protected override Color ColorOf(GridPoint tile) => _colors[_map.Rows[tile.Y][tile.X]];

    protected override bool IsEmpty(GridPoint tile) => !_sites.ContainsKey(tile) && !_starts.ContainsKey(tile) && !_events.ContainsKey(tile);

    protected override void DrawOn(Layer layer, GridPoint tile, Vector2 centre)
    {
        if (layer == Layer.Places && _sites.TryGetValue(tile, out MapSite? site))
        {
            DrawPlace(centre, _content.Places[site.Place].Kind, site.Name, new Color(Factions.ColorOfNobody), site.Guards.Count > 0 ? Colors.Crimson : Colors.Black);
        }

        if (layer == Layer.Armies && _starts.TryGetValue(tile, out MapStart? start))
        {
            DrawArmy(centre, start.Squads.Count, new Color(start.Faction.Color), Colors.Black, HasLord(start));
            DrawName(centre, start.Faction.Name);
        }

        if (layer == Layer.Armies && _events.TryGetValue(tile, out MapEvent? planned))
        {
            DrawSign(centre, "!", Colors.RebeccaPurple, Colors.White);
            DrawName(centre, planned.Name);
        }
    }

    protected override bool IsCovered(Layer layer, GridPoint tile, Vector2 centre, Vector2 point) => layer switch
    {
        Layer.Places => _sites.TryGetValue(tile, out MapSite? site) && IsOnPlace(centre, _content.Places[site.Place].Kind, site.Name, point),
        Layer.Armies => (_starts.TryGetValue(tile, out MapStart? start) && (IsOnArmy(centre, HasLord(start), point) || IsOnName(centre, start.Faction.Name, point)))
            || (_events.TryGetValue(tile, out MapEvent? planned) && (IsOnArmy(centre, hasLord: false, point) || IsOnName(centre, planned.Name, point))),
        _ => false,
    };

    private bool HasLord(MapStart start) => start.Squads.Any(squad => _content.Units[squad.Unit].Role == UnitRole.Champion);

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
        MoveCursor();
    }
}
