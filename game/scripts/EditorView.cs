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
            _map = value;
            _grid = new Torus(value.Rows[0].Length, value.Rows.Count);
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

    protected override Color ColorOf(GridPoint tile) => _colors[_map.Rows[tile.Y][tile.X]];

    protected override void DrawOn(GridPoint tile, Vector2 centre)
    {
        if (_brush.Contains(tile))
        {
            DrawFrame(centre, Colors.White);
        }

        if (_sites.TryGetValue(tile, out MapSite? site))
        {
            DrawPlace(centre, _content.Places[site.Place].Kind, site.Name, new Color(Factions.ColorOfNobody), site.Guards.Count > 0 ? Colors.Crimson : Colors.Black);
        }

        if (_starts.TryGetValue(tile, out MapStart? start))
        {
            DrawArmy(centre, start.Squads.Count, new Color(start.Faction.Color), Colors.Black, hasLord: start.Squads.Any(squad => _content.Units[squad.Unit].Role == UnitRole.Champion));
            DrawLabel(centre + new Vector2(0, 18), start.Faction.Name, 13, Colors.White);
        }

        if (_events.TryGetValue(tile, out MapEvent? planned))
        {
            DrawSign(centre, "!", Colors.RebeccaPurple, Colors.White);
            DrawLabel(centre + new Vector2(0, 18), planned.Name, 13, Colors.White);
        }
    }

    protected override bool IsCovered(GridPoint tile, Vector2 centre, Vector2 point) =>
        ((_starts.ContainsKey(tile) || _events.ContainsKey(tile)) && IsOnArmy(centre, point))
            || (_sites.TryGetValue(tile, out MapSite? site) && IsOnPlace(centre, _content.Places[site.Place].Kind, point));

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
