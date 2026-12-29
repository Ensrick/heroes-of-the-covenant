using Covenant.Content;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>
/// The world behind the first menu, which drifts by. It is another one every time the game starts, and nobody can do anything
/// in it.
/// </summary>
internal sealed partial class StartPicture : TileView
{
    /// <summary>How far the view moves in a second, in points.</summary>
    private static readonly Vector2 Drift = new(16, 5);

    /// <summary>Where the capital stands at first, from the left edge to the right one. The first screen covers the left.</summary>
    private const float Across = 0.7f;

    private readonly MapFile _map;
    private readonly Torus _grid;
    private readonly LandColors _colors;
    private readonly Dictionary<char, TerrainDef> _lands;
    private readonly Dictionary<GridPoint, PlaceDef> _places;
    private readonly Dictionary<GridPoint, BuildStyle> _houses;
    private readonly Dictionary<GridPoint, string?> _builders;
    private readonly Dictionary<GridPoint, Color> _owners;

    public StartPicture(GameContent content, MapFile map)
    {
        Content = content;
        _map = map;
        _grid = new Torus(map.Rows[0].Length, map.Rows.Count);
        _colors = new LandColors(map.HomelandsOf(content), _grid);
        _lands = map.Legend.ToDictionary(land => land.Key[0], land => content.Terrains[land.Value]);
        _places = map.Sites.ToDictionary(site => new GridPoint(site.X, site.Y), site => content.Places[site.Place]);
        _houses = map.Sites.ToDictionary(site => new GridPoint(site.X, site.Y), site => map.HousesOf(content, site));
        _builders = map.Sites.ToDictionary(site => new GridPoint(site.X, site.Y), site => map.BuildersOf(site)?.Culture);
        _owners = map.Starts.ToDictionary(start => new GridPoint(start.X, start.Y), start => new Color(start.Faction.Color));
        Cover([.. _places.Select(place => (place.Key, place.Value.Appearance))]);
    }

    public GameContent Content { get; }

    protected internal override Torus Grid => _grid;

    protected override IEnumerable<GridPoint> Occupied => _places.Keys;

    protected internal override object Version => _map;

    /// <summary>Some world for the players of the open set. Null if the content is broken, which the menu says by itself.</summary>
    public static StartPicture? TryMake()
    {
        try
        {
            GameContent content = GameSession.LoadContent();
            IReadOnlyList<FactionDef> factions = content.ReadyMadeFactions();
            MapFile map = MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(factions.Count), factions), GameSession.NewSeed());
            return new StartPicture(content, map);
        }
        catch (Exception error) when (error is ContentException or InvalidOperationException)
        {
            return null;
        }
    }

    public override void _Ready()
    {
        base._Ready();
        SetProcessUnhandledInput(false);
        Focus(new GridPoint(_map.Starts[0].X, _map.Starts[0].Y), new Vector2((Across - 0.5f) * GetViewportRect().Size.X, 0));
    }

    public override void _Process(double delta)
    {
        PlacePictures.Move(delta);
        Move(Drift * (float)delta);
    }

    internal override Land LandOf(GridPoint tile)
    {
        TerrainDef terrain = TerrainOn(tile);
        (Color color, LandTint? tint) = _colors.Of(terrain, tile);
        return new Land(color, terrain.Shape, LandPainter.HashOf(tile.X, tile.Y), IsBare: Covered.ContainsKey(tile), Tint: tint);
    }

    private protected override TerrainDef TerrainOn(GridPoint tile) => _lands[_map.Rows[tile.Y][tile.X]];

    protected override void DrawOn(GridPoint tile, Vector2 centre) => DrawPlace(
        centre, tile, _places[tile], _houses[tile], name: string.Empty, _owners.TryGetValue(tile, out Color owner) ? owner : null, Danger.None,
        (int)(LandPainter.HashOf(tile.X, tile.Y) % 8), culture: _builders[tile]);

    protected override PlaceShape? PlaceOn(GridPoint tile) => _places.GetValueOrDefault(tile)?.Appearance;

    protected override void OnLeftClick(Vector2 at)
    {
    }
}
