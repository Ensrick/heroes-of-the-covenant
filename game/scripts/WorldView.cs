using Covenant.Core.Campaigns;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Shows the world as the player knows it, and the path that they plan.</summary>
public partial class WorldView : TileView
{
    /// <summary>How much darker land is drawn that nobody watches at the moment.</summary>
    private const float Fog = 0.5f;

    /// <summary>Which tiles are on the path, and whether the army gets there this turn.</summary>
    private readonly Dictionary<GridPoint, bool> _steps = [];
    private Army? _selected;
    private TravelPlan? _plan;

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

    protected override Torus Grid => Session.View.Map.Grid;

    protected override Color ColorOf(GridPoint tile)
    {
        Color color = new(Session.View.Map.TerrainAt(tile).Color);
        return Session.View.IsInSight(tile) ? color : color.Darkened(Fog);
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
            // What is out of sight may not look like this any more.
            bool isDangerous = site.Guards.Count > 0 && site.Owner != Session.HumanPlayer;
            DrawPlace(
                centre, view.PlaceOf(site).Kind, site.Name, Session.ColorOf(site.Owner), isDangerous ? Colors.Crimson : Colors.Black,
                view.IsInSight(tile) || site.Owner == view.Viewer ? 0 : Fog);
        }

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

    protected override bool IsCovered(GridPoint tile, Vector2 centre, Vector2 point) =>
        (Session.View.ArmyAt(tile) is not null && IsOnArmy(centre, point))
            || (Session.View.SiteAt(tile) is { } site && IsOnPlace(centre, Session.View.PlaceOf(site).Kind, point));

    protected override void OnLeftClick(Vector2 at) => Click(at, isOrder: false);

    protected override void OnRightClick(Vector2 at) => Click(at, isOrder: true);

    private void Click(Vector2 at, bool isOrder)
    {
        GridPoint clicked = TileAt(at);
        EmitSignal(SignalName.TileClicked, new Vector2I(clicked.X, clicked.Y), isOrder);
    }
}
