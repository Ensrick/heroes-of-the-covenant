using Covenant.Core.Campaigns;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Shows the world as the player knows it, and the path that they plan.</summary>
public partial class WorldView : TileView
{
    /// <summary>How much darker land is drawn that nobody watches at the moment.</summary>
    private const float Fog = 0.5f;

    /// <summary>Signs of travellers stand side by side from here, right of the middle of their tile, so that the army and the place there stay readable.</summary>
    private const float TravellersX = 22;
    private const float TravellersY = 4;
    private const float TravellerWidth = 13;

    /// <summary>The pennant of a band of mercenaries, beside the top of its pole.</summary>
    private static readonly Vector2[] Pennant = [new(1, -19), new(12, -15), new(1, -11)];

    /// <summary>Which tiles are on the path, and whether the army gets there this turn.</summary>
    private readonly Dictionary<GridPoint, bool> _steps = [];
    private Army? _selected;
    private TravelPlan? _plan;
    private bool _showsWays;
    private GridPoint? _hovered;

    /// <summary>The places whose own followers come to guard them, while the ways of followers show.</summary>
    private HashSet<string> _stays = [];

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

    protected override Color ColorOf(GridPoint tile)
    {
        Color color = new(Session.View.Map.TerrainAt(tile).Color);
        return Session.View.IsInSight(tile) ? color : color.Darkened(Fog);
    }

    public override void _Draw()
    {
        PlayerView view = Session.View;
        _stays = ShowsWays ? [.. view.WaysOf(view.Viewer).Where(way => way.From == way.To).Select(way => way.To)] : [];
        base._Draw();
    }

    protected override void DrawOn(GridPoint tile, Vector2 centre)
    {
        PlayerView view = Session.View;
        if (_steps.TryGetValue(tile, out bool isThisTurn))
        {
            bool isLast = tile == Plan!.Path.Destination;
            Color color = isLast && Plan.EndsInBattle ? Colors.Crimson : isThisTurn ? Colors.White : Colors.DimGray;
            DrawDiamond(centre, isLast ? 0.6f : 0.3f, color with { A = 0.85f });
        }

        if (view.SiteAt(tile) is { } site)
        {
            if (_stays.Contains(site.Id))
            {
                DrawStayFrame(centre, Session.ColorOf(view.Viewer));
            }

            // What is out of sight may not look like this any more.
            bool isDangerous = site.Guards.Count > 0 && site.Owner != Session.HumanPlayer;
            DrawPlace(
                centre, view.PlaceOf(site).Kind, site.Name, Session.ColorOf(site.Owner), isDangerous ? Colors.Crimson : Colors.Black,
                view.IsInSight(tile) || site.Owner == view.Viewer ? 0 : Fog);
        }

        DrawTravellers(centre, view.TravellersOn(tile));
        if (view.ArmyAt(tile) is { } army)
        {
            if (army.Id == Selected?.Id)
            {
                DrawFrame(centre, Colors.White);
            }

            bool isWild = army.Owner == Player.Nobody;
            DrawArmy(
                centre, army.Squads.Count, Session.ColorOf(army.Owner), isWild ? Colors.Crimson : Colors.Black,
                hasLord: !isWild && army.Squads.Exists(squad => squad.Id == view.State.Players[army.Owner].Lord));
        }
    }

    /// <summary>The ways of followers if they show, and above all of it who travels on the tile under the mouse.</summary>
    protected override void DrawOnTop()
    {
        if (ShowsWays)
        {
            DrawWays();
        }

        if (_hovered is { } tile && Hint is { Length: > 0 } hint)
        {
            DrawStay(tile, [hint]);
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

    /// <summary>Only a change of who is under the mouse changes the map.</summary>
    protected override void OnMove(Vector2 before, Vector2 now, bool isDown)
    {
        GridPoint tile = TileAt(now);
        if (tile != _hovered)
        {
            string hint = Hint;
            _hovered = tile;
            if (hint.Length > 0 || Hint.Length > 0)
            {
                QueueRedraw();
            }
        }
    }

    protected override bool IsCovered(GridPoint tile, Vector2 centre, Vector2 point) =>
        (Session.View.ArmyAt(tile) is not null && IsOnArmy(centre, point))
            || (Session.View.SiteAt(tile) is { } site && IsOnPlace(centre, Session.View.PlaceOf(site).Kind, point))
            || IsOnTravellers(centre, Session.View.TravellersOn(tile).Count, point);

    /// <summary>The signs of travellers reach a little into the tile behind theirs.</summary>
    private static bool IsOnTravellers(Vector2 centre, int travellers, Vector2 point) => travellers > 0
        && new Rect2(centre + new Vector2(TravellersX - 2, TravellersY - 22), new Vector2((travellers * TravellerWidth) + 2, 24)).HasPoint(point);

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
    private void DrawTravellers(Vector2 centre, IReadOnlyList<Traveller> travellers)
    {
        Vector2 foot = centre + new Vector2(TravellersX, TravellersY);
        foreach (Traveller traveller in travellers)
        {
            if (traveller.Kind == TravellerKind.Merchant)
            {
                Vector2 sack = foot + new Vector2(6, -6);
                DrawCircle(sack, 7.5f, Colors.Black);
                DrawCircle(sack, 6, Colors.Sienna);
                DrawLine(sack + new Vector2(-3.5f, -7), sack + new Vector2(3.5f, -7), Colors.Black, 4);
                DrawLine(sack + new Vector2(-2.5f, -7), sack + new Vector2(2.5f, -7), Colors.Gold, 2);
            }
            else
            {
                Vector2[] pennant = [.. Pennant.Select(point => foot + point)];
                DrawLine(foot, foot + new Vector2(0, -20), Colors.Black, 3);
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
