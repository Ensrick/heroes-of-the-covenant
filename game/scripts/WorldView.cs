using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Shows the world as the player knows it, and the path that they plan.</summary>
public partial class WorldView : TileView
{
    private const float TravellerHeight = 58;

    /// <summary>From the feet of travellers to the upper edge of the words above them.</summary>
    private const float HintHeight = TravellerHeight + 20;

    /// <summary>Up to which part of the strength of an army guards count as weaker, and up to which as about as strong.</summary>
    private const float WeakerUpTo = 0.66f;
    private const float EvenUpTo = 1.1f;

    /// <summary>How far apart travellers stand on the same tile.</summary>
    private const float TravellerWidth = 34;

    /// <summary>Whoever is on the way in peace looks the same, whichever people they come from.</summary>
    private static readonly LookDef Mercenary = new(Weapon: WeaponShape.Sword, Shield: ShieldShape.Round, Helmet: true, Cloth: "d8d3c4");
    private static readonly LookDef Merchant = new(Weapon: WeaponShape.Staff, Cape: true, Mane: true, Cloth: "8a5a2b", Hair: "b8b0a0");

    private PlayerView? _drawn;

    /// <summary>How many tiles an army walks in a second when the map shows its march, and how many seconds the longest march takes, about.</summary>
    private const float MarchSpeed = 8;
    private const float LongestMarch = 2;

    /// <summary>Over so many tiles an army gets going, and comes to a halt. It never walks slower than this part of its speed.</summary>
    private const float EaseTiles = 1.5f;
    private const float SlowestPart = 0.35f;

    /// <summary>Whoever goes on after less than this never stood still.</summary>
    private const float ShortestRest = 0.1f;

    /// <summary>Armies that are still seen on the way to where they are already.</summary>
    private readonly Dictionary<int, March> _marches = [];

    /// <summary>Where the map showed each army last. Nobody sees one come out of the dark.</summary>
    private readonly Dictionary<int, GridPoint> _shown = [];

    /// <summary>Which way each army went last. It goes on looking there.</summary>
    private readonly Dictionary<int, float> _facings = [];

    private Army? _selected;
    private bool _showsWays;

    /// <summary>The places whose own followers come to guard them, while the ways of followers show.</summary>
    private HashSet<string> _stays = [];
    private readonly Dictionary<string, Color> _colors = [];

    /// <param name="isOrder">True for the right button, which never selects.</param>
    [Signal]
    public delegate void TileClickedEventHandler(Vector2I tile, bool isOrder);

    /// <summary>After the first click, which has selected what is there.</summary>
    [Signal]
    public delegate void TileDoubleClickedEventHandler(Vector2I tile);

    public GameSession Session { get; set; } = null!;

    /// <summary>Those of the selected army who follow the next order.</summary>
    public required Func<IReadOnlyCollection<Squad>> Marching { get; init; }

    public Army? Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            Plan = null;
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

    /// <summary>Also while an army is still seen on the way.</summary>
    internal override bool IsMoving => base.IsMoving || IsMarching;

    internal bool IsMarching => _marches.Count > 0;

    /// <summary>Shows armies walk to where they have just gone. It is only a picture: in the game they are there already.</summary>
    /// <param name="pace">How many seconds each tile takes. Without it, the map picks a pace that is easy to follow and soon over.</param>
    public void ShowMarch(IEnumerable<CampaignEvent> events, double pace = 0)
    {
        foreach (CampaignEvent happened in events)
        {
            if (happened is ArmySplit split && _shown.TryGetValue(split.Army, out GridPoint shared))
            {
                _shown[split.Part] = shared;
            }
            else if (happened is ArmyMoved step)
            {
                Extend(step, (float)pace);
            }
        }
    }

    /// <summary>Shows every army where it is already.</summary>
    public void FinishMarches()
    {
        foreach ((int army, March march) in _marches)
        {
            _facings[army] = Ground.FromView(WayTo(march.Way[^2], march.Way[^1])).Angle();
        }

        if (IsMarching)
        {
            _marches.Clear();
            QueueRedraw();
        }
    }

    protected override Vector2 SeenOnTheWay(GridPoint goal, Vector2 centre)
    {
        if (_marches.Values.FirstOrDefault(march => march.Way[^1] == goal) is not { } march)
        {
            return centre;
        }

        int last = Math.Min((int)march.Walked, march.Way.Count - 2);
        return (centre - WayTo(march.Way[last], goal)).Lerp(centre - WayTo(march.Way[last + 1], goal), march.Walked - last);
    }

    private void Extend(ArmyMoved step, float pace)
    {
        // Nobody sees an army come out of the dark, also if it was seen on that tile before.
        if (Session.View.FindArmy(step.Army) is not { } army || !Session.View.Sees(Session.View.Viewer, army, step.From))
        {
            _marches.Remove(step.Army);
            return;
        }

        if (!_marches.TryGetValue(step.Army, out March? march) || march.Way[^1] != step.From)
        {
            if (!_shown.TryGetValue(step.Army, out GridPoint seen) || seen != step.From)
            {
                return;
            }

            _marches[step.Army] = march = new March([step.From]);
        }

        march.Way.Add(step.To);
        march.Pace = pace;
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        WatchTheMouse((float)delta);
        if (_marches.Count == 0)
        {
            return;
        }

        foreach ((int army, March march) in _marches.ToList())
        {
            int end = march.Way.Count - 1;
            float speed = march.Pace > 0 ? 1 / march.Pace
                : Math.Max(MarchSpeed, end / LongestMarch) * Math.Clamp(Math.Min(march.Walked, end - march.Walked) / EaseTiles, SlowestPart, 1);
            march.Rested = march.Walked >= end ? march.Rested + (float)delta : 0;
            march.Walked = Math.Min(end, march.Walked + (speed * (float)delta));
            if (march.Rested > ShortestRest || Session.View.FindArmy(army)?.Position != march.Way[^1])
            {
                _marches.Remove(army);
            }
        }

        QueueRedraw();
    }

    protected internal override Torus Grid => Session.View.Map.Grid;

    protected override IEnumerable<GridPoint> Occupied => Session.View.State.Sites.Select(site => site.Position)
        .Concat(Session.View.State.Armies.Select(army => army.Position)).Concat(Session.View.State.Travellers.Select(traveller => traveller.Position));

    protected internal override object Version => Session.View;

    internal override Land LandOf(GridPoint tile)
    {
        PlayerView view = Session.View;
        TerrainDef terrain = view.Map.TerrainAt(tile);
        return new Land(
            _colors.TryGetValue(terrain.Color, out Color color) ? color : _colors[terrain.Color] = new Color(terrain.Color), terrain.Shape, LandPainter.HashOf(tile.X, tile.Y),
            view.IsInSight(tile) ? 0 : Land.RememberedFog, Covered.ContainsKey(tile), IsUnknown: terrain == PlayerView.Unexplored, view.IsInSight(tile) ? 0 : Land.RememberedHaze);
    }

    internal override IEnumerable<Mark> Marks =>
        Session.View.State.Sites.Select(site => new Mark(site.Position, Session.ColorOf(site.Owner), KindOf(site.Owner)))
            .Concat(Session.View.State.Armies.Select(army => new Mark(army.Position, Session.ColorOf(army.Owner), KindOf(army.Owner), IsArmy: true)));

    private MarkKind KindOf(int owner) => owner == Player.Nobody ? MarkKind.Nobody : owner == Session.HumanPlayer ? MarkKind.Own : MarkKind.Other;

    /// <summary>Where the figure of an army on this tile can be clicked, beside the name of a place in front of it.</summary>
    internal Vector2 ArmyOnScreen(GridPoint tile)
    {
        Vector2 foot = FootOfArmy(tile, Vector2.Zero);
        Vector2[] parts = [.. ((float[])[30, 46, 4]).Select(height => ToScreen(tile, above: height - foot.Y, aside: foot.X))];
        int free = Array.FindIndex(parts, part => !Names.Any(name => name.Box.Grow(3).HasPoint(part)));
        return parts[Math.Max(0, free)];
    }

    /// <summary>The middle of the sign of the first traveller on a tile, or of another one, on the screen.</summary>
    internal Vector2 TravellerOnScreen(GridPoint tile, int number = 0)
    {
        Vector2 foot = FootOfTraveller(tile, Vector2.Zero, number);
        return ToScreen(tile, above: 24 - foot.Y, aside: foot.X);
    }

    public override void _Draw()
    {
        PlayerView view = Session.View;
        if (_drawn != view)
        {
            _drawn = view;
            Cover([.. view.State.Sites.Select(site => (site.Position, view.PlaceOf(site).Appearance))]);
        }

        _stays = ShowsWays ? [.. view.WaysOf(view.Viewer).Where(way => way.From == way.To).Select(way => way.To)] : [];
        base._Draw();
    }

    protected override void DrawOn(GridPoint tile, Vector2 centre)
    {
        PlayerView view = Session.View;
        DrawGround(tile, centre);
        if (view.SiteAt(tile) is { } site)
        {
            PlaceShape shape = view.PlaceOf(site).Appearance;
            if (_stays.Contains(site.Id))
            {
                DrawStayFrame(centre, shape, Session.ColorOf(view.Viewer));
            }

            // What is out of sight may not look like this any more.
            DrawPlace(
                centre, shape, site.Houses, site.Name, site.Owner == Player.Nobody ? null : Session.ColorOf(site.Owner), DangerAt(tile),
                (int)(LandPainter.HashOf(tile.X, tile.Y) % 8), isRemembered: !view.IsInSight(tile) && site.Owner != view.Viewer, isLit: tile == _hovered);
        }

        if (view.ArmyAt(tile) is { } army)
        {
            FigurePose? stand = _facings.TryGetValue(army.Id, out float facing) ? new FigurePose { Facing = facing } : null;
            (Vector2 foot, FigurePose? pose) = _marches.TryGetValue(army.Id, out March? march) ? OnTheMarch(army.Id, march, centre) : (FootOfArmy(tile, centre), stand);
            _shown[army.Id] = tile;
            bool isWild = army.Owner == Player.Nobody;
            int lord = isWild ? -1 : army.Squads.FindIndex(squad => squad.Id == view.State.Players[army.Owner].Lord);
            UnitDef leader = LeaderOf([.. army.Squads.Select(squad => (Session.Content.Units[squad.Unit], squad.Level))], lord);
            DrawArmy(
                foot, Session.Content.LookOf(leader, Session.FactionOf(army.Owner)), army.Squads.Count, Session.ColorOf(army.Owner), isWild ? Colors.Crimson : Colors.Black, hasLord: lord >= 0,
                isSelected: army.Id == Selected?.Id, pose, isLit: tile == _hovered, GoalColorOf(tile),
                Session.Content.PicturesOf(leader, Session.FactionOf(army.Owner)) is { } pictures ? (army.Id, pictures) : null);
        }

        DrawTravellers(tile, centre);
    }

    /// <summary>
    /// How those whom the player would have to fight on a tile compare with the army that would attack them, as far as the
    /// player knows. Strengths say who should win, so close to each other nobody can be sure.
    /// </summary>
    internal Danger DangerAt(GridPoint tile)
    {
        PlayerView view = Session.View;
        List<Squad> defenders = view.OwnerAt(tile) == view.Viewer ? [] : view.DefendersAt(tile);
        return defenders.Count == 0 ? Danger.None
            : StrengthOfAttack is not { } ours ? Danger.Unknown
            : (view.StrengthOf(defenders) / (float)Math.Max(1, ours)) switch { <= WeakerUpTo => Danger.Weaker, <= EvenUpTo => Danger.Even, _ => Danger.Stronger };
    }

    /// <summary>The strength of those of the selected army who march, or else of the strongest army of the player. Null without any.</summary>
    internal int? StrengthOfAttack
    {
        get
        {
            PlayerView view = Session.View;
            IReadOnlyCollection<Squad> marching = Marching();
            return marching.Count > 0 ? view.StrengthOf(marching)
                : view.State.Armies.Where(army => army.Owner == view.Viewer).Select(army => (int?)view.StrengthOf(army.Squads)).Max();
        }
    }

    /// <summary>Where an army on the march is seen, and how it walks.</summary>
    /// <param name="end">The middle of the tile where it is already.</param>
    private (Vector2 Foot, FigurePose? Walk) OnTheMarch(int army, March march, Vector2 end)
    {
        int last = Math.Min((int)march.Walked, march.Way.Count - 2);
        (Vector2 from, Vector2 to) = (FootOn(last), FootOn(last + 1));
        float facing = _facings[army] = Ground.FromView(to - from).Angle();
        return (
            from.Lerp(to, Math.Min(1, march.Walked - last)),
            new FigurePose { Facing = facing, Pace = 1, Stride = march.Walked * Step * 2.6f });

        Vector2 FootOn(int step) => FootOfArmy(march.Way[step], end - WayTo(march.Way[step], march.Way[^1]));
    }

    protected override PlaceShape? PlaceOn(GridPoint tile) => Session.View.SiteAt(tile) is { } site ? Session.View.PlaceOf(site).Appearance : null;

    /// <summary>The ways of followers if they show, and above all of it who travels on the tile under the mouse.</summary>
    protected override void DrawOnTop()
    {
        ForgetWayNotes();
        if (ShowsWays)
        {
            DrawWays();
            DrawWayNotes();
        }

        // The map may have moved under a mouse that rests. What is new there shows in the next picture.
        PointAt(_mouse is { } at ? TileAt(at) : null);
        if (_hovered is { } tile)
        {
            // Somebody else may be there now, or another army may be selected.
            Pointer.Shape = CursorOn(tile);
            if (Session.View.TravellersOn(tile) is { Count: > 0 } travellers)
            {
                // Just above their signs.
                Vector2 middle = (FootOfTraveller(tile, Vector2.Zero, 0) + FootOfTraveller(tile, Vector2.Zero, travellers.Count - 1)) / 2;
                DrawNote(tile, middle - new Vector2(0, TravellerHeight + 4), EffectText.Passers(travellers));
            }
        }

        DrawNotes();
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

        // What stands right above a place comes first, because only what belongs to an arrow can make room for others.
        foreach (IGrouping<(string From, string To), FollowerWay> way in view.WaysOf(view.Viewer).GroupBy(way => (way.From, way.To)).OrderBy(way => way.Key.From != way.Key.To))
        {
            if (view.State.Sites.Find(site => site.Id == way.Key.From) is not { } from || view.State.Sites.Find(site => site.Id == way.Key.To) is not { } to)
            {
                continue;
            }

            string[] lines = [.. way.Select(Describe)];
            if (from.Id == to.Id)
            {
                DrawStay(to.Position, lines, color);
            }
            else
            {
                DrawWay(from.Position, to.Position, lines, color);
            }
        }
    }

    /// <summary>
    /// Travellers stand side by side in the right half of a yard, away from an army there and from whoever is beside the place.
    /// Elsewhere they are in the middle of their tile, or beside the army there.
    /// </summary>
    private Vector2 FootOfTraveller(GridPoint tile, Vector2 centre, int number) => PlaceOn(tile) is { } shape
        ? centre + (Ground.ToView(0.7f, -0.2f) * Scenery.MeasuresOf(shape).Reach) + new Vector2(number * TravellerWidth, 0)
        : FootOfArmy(tile, centre) + new Vector2((Session.View.ArmyAt(tile) is null ? number : number + 1) * TravellerWidth, 0);

    protected override void OnLeftClick(Vector2 at) => Click(at, isOrder: false);

    protected override void OnDoubleClick(Vector2 at)
    {
        GridPoint clicked = TileAt(at);
        EmitSignal(SignalName.TileDoubleClicked, new Vector2I(clicked.X, clicked.Y));
    }

    protected override void OnRightClick(Vector2 at) => Click(at, isOrder: true);

    private void Click(Vector2 at, bool isOrder)
    {
        GridPoint clicked = TileAt(at);
        EmitSignal(SignalName.TileClicked, new Vector2I(clicked.X, clicked.Y), isOrder);
    }

    /// <summary>
    /// Mercenaries and merchants. Whoever sees the tile sees them, on the way and where they stay. They have no ring, because
    /// nobody commands them.
    /// </summary>
    private void DrawTravellers(GridPoint tile, Vector2 centre)
    {
        IReadOnlyList<Traveller> travellers = Session.View.TravellersOn(tile);
        for (int number = 0; number < travellers.Count; number++)
        {
            bool isMerchant = travellers[number].Kind == TravellerKind.Merchant;
            DrawFigure(FootOfTraveller(tile, centre, number), isMerchant ? Merchant : Mercenary, hasSack: isMerchant);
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

    /// <param name="Way">All tiles of it, from the first to the one where the army is.</param>
    private sealed record March(List<GridPoint> Way)
    {
        /// <summary>In tiles.</summary>
        public float Walked { get; set; }

        /// <summary>Seconds for each tile, or 0 for as fast as the map likes.</summary>
        public float Pace { get; set; }

        /// <summary>Seconds since it arrived.</summary>
        public float Rested { get; set; }
    }
}
