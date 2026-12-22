using Covenant.Core.Campaigns;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Shows the world as the player knows it, and the path that they plan.</summary>
public partial class WorldView : TileView
{
    /// <summary>How much darker land is drawn that nobody watches at the moment.</summary>
    private const float Fog = 0.5f;

    /// <summary>How much of its tile a step of the path fills, and the last one. They have to be seen on small tiles.</summary>
    private const float StepScale = 0.45f;
    private const float GoalScale = 0.95f;

    /// <summary>
    /// Signs of travellers stand side by side from here, right of the towers of a town, so that the army and the place on their
    /// tile stay readable.
    /// </summary>
    private const float TravellersX = 26;
    private const float TravellersY = 6;
    private const float TravellerWidth = 18;
    private const float TravellerHeight = 28;

    /// <summary>The pennant of a band of mercenaries, beside the top of its pole.</summary>
    private static readonly Vector2[] Pennant = [new(1, -28), new(16, -22), new(1, -16)];

    /// <summary>The neck of a merchant's sack above its middle, wider where it is tied.</summary>
    private static readonly Vector2[] SackNeck = [new(-3, -6), new(3, -6), new(6, -14), new(-6, -14)];

    /// <summary>Which tiles are on the path, and whether the army gets there this turn.</summary>
    private readonly Dictionary<GridPoint, bool> _steps = [];

    /// <summary>What every terrain looks like, by the text that says so.</summary>
    private readonly Dictionary<string, Color> _colors = [];
    private Army? _selected;
    private TravelPlan? _plan;
    private bool _showsWays;
    private GridPoint? _hovered;
    private Vector2? _mouse;

    /// <summary>The places whose own followers come to guard them, while the ways of followers show.</summary>
    private HashSet<string> _stays = [];

    /// <summary>What stands on the tiles while the map is drawn. Asking the view for every single tile takes too long.</summary>
    private Dictionary<GridPoint, Site> _sites = [];
    private Dictionary<GridPoint, Army> _armies = [];
    private ILookup<GridPoint, Traveller> _travellers = Enumerable.Empty<Traveller>().ToLookup(traveller => traveller.Position);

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
            _steps.Clear();
            for (int index = 0; index < value?.Path.Steps.Count; index++)
            {
                _steps[value.Path.Steps[index].Point] = index < value.ReachableSteps;
            }

            QueueRedraw();
        }
    }

    /// <summary>
    /// Whether the map shows where the followers of the player are going. The map does not show small groups otherwise, so that
    /// it stays easy to read.
    /// </summary>
    public bool ShowsWays
    {
        get => _showsWays;
        set
        {
            _showsWays = value;
            QueueRedraw();
        }
    }

    /// <summary>
    /// What the map says about the tile under the mouse: who travels there, like "Mercenaries and a merchant". Empty where the
    /// player sees nobody travel.
    /// </summary>
    public string Hint => _hovered is { } tile ? EffectText.Passers(Session.View.TravellersOn(tile)) : string.Empty;

    protected override Torus Grid => Session.View.Map.Grid;

    protected override IEnumerable<GridPoint> Pointed => _hovered is { } tile ? [tile] : [];

    protected override Color ColorOf(GridPoint tile)
    {
        string name = Session.View.Map.TerrainAt(tile).Color;
        if (!_colors.TryGetValue(name, out Color color))
        {
            _colors[name] = color = new Color(name);
        }

        return Session.View.IsInSight(tile) ? color : color.Darkened(Fog);
    }

    public override void _Draw()
    {
        PlayerView view = Session.View;
        _stays = ShowsWays ? [.. view.WaysOf(view.Viewer).Where(way => way.From == way.To).Select(way => way.To)] : [];
        _sites = view.State.Sites.ToDictionary(site => site.Position);

        // Those who march off to attack are on the tile of the others until that battle is over. One sign stands for all of them.
        _armies = view.State.Armies.DistinctBy(army => army.Position).ToDictionary(army => army.Position);
        _travellers = view.State.Travellers.ToLookup(traveller => traveller.Position);
        base._Draw();
    }

    protected override bool IsEmpty(GridPoint tile) =>
        !_sites.ContainsKey(tile) && !_armies.ContainsKey(tile) && !_steps.ContainsKey(tile) && !_travellers.Contains(tile);

    protected override void DrawOn(Layer layer, GridPoint tile, Vector2 centre)
    {
        switch (layer)
        {
            case Layer.Ground:
                DrawOnGround(tile, centre);
                break;
            case Layer.Places when _sites.TryGetValue(tile, out Site? site):
                // What is out of sight may not look like this any more.
                bool isDangerous = site.Guards.Count > 0 && site.Owner != Session.HumanPlayer;
                DrawPlace(
                    centre, Session.View.PlaceOf(site).Kind, site.Name, Session.ColorOf(site.Owner), isDangerous ? Colors.Crimson : Colors.Black,
                    Session.View.IsInSight(tile) || site.Owner == Session.View.Viewer ? 0 : Fog);
                break;
            case Layer.Armies:
                if (_armies.TryGetValue(tile, out Army? army))
                {
                    DrawArmy(centre, army.Squads.Count, Session.ColorOf(army.Owner), army.Owner == Player.Nobody ? Colors.Crimson : Colors.Black, HasLord(army));
                }

                DrawTravellers(centre, _travellers[tile]);
                break;
        }
    }

    /// <summary>The path, and frames around the selected army and around places whose followers come to guard them.</summary>
    private void DrawOnGround(GridPoint tile, Vector2 centre)
    {
        if (_steps.TryGetValue(tile, out bool isThisTurn))
        {
            bool isLast = tile == Plan!.Path.Destination;
            Color color = isLast && Plan.EndsInBattle ? Colors.Crimson : isThisTurn ? Colors.White : Colors.DimGray;
            DrawDiamond(centre, isLast ? GoalScale : StepScale, color with { A = 0.85f });
        }

        if (_sites.TryGetValue(tile, out Site? site) && _stays.Contains(site.Id))
        {
            DrawStayFrame(centre, Session.ColorOf(Session.View.Viewer));
        }

        if (_armies.TryGetValue(tile, out Army? army) && army.Id == Selected?.Id)
        {
            DrawFrame(centre, Colors.White);
        }
    }

    /// <summary>The ways of followers if they show, and above all of it who travels on the tile under the mouse.</summary>
    protected override void DrawOnTop()
    {
        if (ShowsWays)
        {
            DrawWays();
        }

        // The map may have moved under a mouse that rests.
        _hovered = _mouse is { } at ? TileAt(at) : null;
        if (_hovered is { } tile && Session.View.TravellersOn(tile) is { Count: > 0 } travellers)
        {
            // Just above their signs.
            DrawNote(tile, new Vector2(TravellersX + (travellers.Count * TravellerWidth / 2), TravellersY - TravellerHeight - 4), EffectText.Passers(travellers));
        }
    }

    /// <summary>
    /// The ways of the player's own followers: an arrow from where they set out to where they go, with how many they are, as whom
    /// they come to stand guard and when they arrive. Followers who come to guard the place that they live in get a frame around
    /// it. Nobody knows of the followers of others, and those whom a player sends away belong to nobody on the way.
    /// </summary>
    private void DrawWays()
    {
        PlayerView view = Session.View;
        Color color = Session.ColorOf(view.Viewer);
        foreach (IGrouping<(string From, string To), FollowerWay> way in view.WaysOf(view.Viewer).GroupBy(way => (way.From, way.To)))
        {
            if (view.State.Sites.Find(site => site.Id == way.Key.From) is not { } from || view.State.Sites.Find(site => site.Id == way.Key.To) is not { } to)
            {
                continue;
            }

            string[] lines = [.. way.Select(Describe)];
            if (from.Id == to.Id)
            {
                DrawStay(to.Position, lines);
            }
            else
            {
                DrawWay(from.Position, to.Position, lines, color);
            }
        }
    }

    /// <summary>Only a change of who is under the mouse changes the map. The frame around the tile lies above it.</summary>
    protected override void OnMove(Vector2 before, Vector2 now, bool isDown)
    {
        _mouse = now;
        GridPoint tile = TileAt(now);
        if (tile != _hovered)
        {
            string hint = Hint;
            _hovered = tile;
            MoveCursor();
            if (hint.Length > 0 || Hint.Length > 0)
            {
                QueueRedraw();
            }
        }
    }

    protected override bool IsCovered(Layer layer, GridPoint tile, Vector2 centre, Vector2 point) => layer switch
    {
        Layer.Places => Session.View.SiteAt(tile) is { } site && IsOnPlace(centre, Session.View.PlaceOf(site).Kind, site.Name, point),
        Layer.Armies => (Session.View.ArmyAt(tile) is { } army && IsOnArmy(centre, HasLord(army), point))
            || IsOnTravellers(centre, Session.View.TravellersOn(tile).Count, point),
        _ => false,
    };

    private bool HasLord(Army army) =>
        army.Owner != Player.Nobody && army.Squads.Exists(squad => squad.Id == Session.View.State.Players[army.Owner].Lord);

    /// <summary>The signs of travellers reach into the tiles around theirs.</summary>
    private static bool IsOnTravellers(Vector2 centre, int travellers, Vector2 point) => travellers > 0
        && new Rect2(centre + new Vector2(TravellersX - 3, TravellersY - TravellerHeight - 2), new Vector2((travellers * TravellerWidth) + 3, TravellerHeight + 4)).HasPoint(point);

    protected override void OnLeftClick(Vector2 at) => Click(at, isOrder: false);

    protected override void OnRightClick(Vector2 at) => Click(at, isOrder: true);

    private void Click(Vector2 at, bool isOrder)
    {
        GridPoint clicked = TileAt(at);
        EmitSignal(SignalName.TileClicked, new Vector2I(clicked.X, clicked.Y), isOrder);
    }

    /// <summary>
    /// Placeholder signs, side by side: a pennant on a pole for a band of mercenaries, and a sack for a merchant. Whoever sees the
    /// tile sees them, on the way and where they stay.
    /// </summary>
    private void DrawTravellers(Vector2 centre, IEnumerable<Traveller> travellers)
    {
        Vector2 foot = centre + new Vector2(TravellersX, TravellersY);
        foreach (Traveller traveller in travellers)
        {
            if (traveller.Kind == TravellerKind.Merchant)
            {
                Vector2 body = foot + new Vector2(8, -9);
                Vector2[] neck = [.. SackNeck.Select(point => body + point)];
                DrawColoredPolygon(neck, Colors.Peru);
                DrawPolyline([.. neck, neck[0]], Colors.Black, 1.5f);
                DrawCircle(body, 10, Colors.Black);
                DrawCircle(body, 8.5f, Colors.Peru);
                DrawLine(body + new Vector2(-4, -9), body + new Vector2(4, -9), Colors.Gold, 3);
            }
            else
            {
                Vector2[] pennant = [.. Pennant.Select(point => foot + point)];
                DrawLine(foot, foot + new Vector2(0, -TravellerHeight), Colors.Black, 3);
                DrawColoredPolygon(pennant, Colors.WhiteSmoke);
                DrawPolyline([.. pennant, pennant[0]], Colors.Black, 1.5f);
            }

            foot.X += TravellerWidth;
        }
    }

    /// <summary>Like "Turn 5: 3 followers, Archer (2) to guard".</summary>
    private string Describe(FollowerWay way)
    {
        List<string> who = [];
        if (way.Followers > 0)
        {
            who.Add(way.Followers == 1 ? "1 follower" : $"{way.Followers} followers");
        }

        if (way.Guards.Count > 0)
        {
            who.Add($"{EffectText.Squads(Session.Content, way.Guards)} to guard");
        }

        return $"Turn {way.Arrives}: {string.Join(", ", who)}";
    }
}
