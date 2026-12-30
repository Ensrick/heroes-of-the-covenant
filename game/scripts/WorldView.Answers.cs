using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>How the map answers the mouse: what lies under it, the way that an army would go, and what waits at its end.</summary>
public partial class WorldView
{
    /// <summary>The mouse has to rest this long before the map tells who holds a place, so that nothing flickers on the way there.</summary>
    private const float HoverSeconds = 0.3f;
    private const float RefusalSeconds = 2;

    /// <summary>Between a plate and what it is about, and between a plate and the edge of the screen.</summary>
    private const float NoteGap = 12;
    private const float NoteMargin = 6;

    /// <summary>How long the map says that an army has arrived, in seconds.</summary>
    private const float WelcomeSeconds = 6;

    internal static readonly Color ThisTurn = Colors.White;
    internal static readonly Color LaterTurn = new("f2b13c");
    private static readonly Color Attack = new("f0364f");
    internal static readonly Color Night = new("14151a");

    private readonly Brush _way = new();

    /// <summary>Where the last picture has its plates.</summary>
    private readonly List<Rect2> _plates = [];

    /// <summary>The room that the plates had when they were drawn. A panel can grow meanwhile, like the top line with a message.</summary>
    private (Rect2 Free, Rect2[] Panels) _room = (default, []);
    private TravelPlan? _plan;
    private GridPoint? _pointed;
    private Site? _scriesFrom;

    /// <summary>How many steps of the plan are done at the end of each turn, this one first.</summary>
    private IReadOnlyList<int> _stages = [];

    /// <summary>The tile under the mouse, and where the mouse is while no panel lies between.</summary>
    private GridPoint? _hovered;
    private Vector2? _mouse;
    private float _rested;

    /// <summary>Whether something else is under the mouse than the picture shows.</summary>
    private bool _isStale;

    /// <summary>Whether the last move of the mouse went over the map and not over a panel.</summary>
    private bool _isOnMap;

    /// <summary>What the map has to say about an order of the player, where, and how much longer.</summary>
    private (GridPoint Tile, MapNote Note, float Seconds)? _answer;

    /// <summary>The part of the screen that no bar covers, and what else lies in front of the map.</summary>
    public required Func<Rect2> FreeArea { get; init; }

    public required Func<IEnumerable<Rect2>> Panels { get; init; }

    /// <summary>Whether the text is so large that a plate has only room for what matters most.</summary>
    public required Func<bool> IsCrowded { get; init; }

    /// <summary>A place of which a message has just told the player. It has a ring until they have found it: with a click, or with a way that ends there.</summary>
    public GridPoint? Pointed
    {
        get => _pointed;
        set
        {
            _pointed = value;
            QueueRedraw();
        }
    }

    /// <summary>The town for which the player chooses a spot that its magic shows them. A line shows how far that can be, and another one how much they would see.</summary>
    public Site? ScriesFrom
    {
        get => _scriesFrom;
        set
        {
            bool isNew = value?.Id != _scriesFrom?.Id;
            _scriesFrom = value;
            if (isNew)
            {
                QueueRedraw();
            }
        }
    }

    internal override (GridPoint Centre, int Distance)? LandInReach => ScriesFrom is { } town ? (town.Position, Session.Content.Rules.Scrying.Reach) : null;

    /// <summary>The path on show, waiting for a second click.</summary>
    public TravelPlan? Plan
    {
        get => _plan;
        set
        {
            _stages = value is null ? [] : Session.View.StagesOf(value, Marching());
            _plan = value;
            _answer = null;
            _pointed = value?.Path.Destination == _pointed ? null : _pointed;
            IsUnderWay = false;
            QueueRedraw();
        }
    }

    /// <summary>Whether the army goes on to the end of the path by itself.</summary>
    public bool IsUnderWay { get; set; }

    /// <summary>
    /// What the map says about the tile under the mouse: who travels there, like "Mercenaries and a merchant". Empty where the
    /// player sees nobody travel.
    /// </summary>
    public string Hint => _hovered is { } tile ? EffectText.Passers(Session.View.TravellersOn(tile)) : string.Empty;

    /// <summary>What the plate at the end of the path says.</summary>
    internal MapNote? GoalNote => _plan is { } plan ? MapNote.Of(Session.View, plan, _stages, Marching(), DangerAt(plan.Path.Destination), ForecastAt(plan.Path.Destination), IsUnderWay) : null;

    /// <summary>What the plate says about whoever holds the tile under the mouse, once it has rested there.</summary>
    internal MapNote? HoverNote => _hovered is { } tile && _rested >= HoverSeconds && _plan?.Path.Destination != tile ? NoteOn(tile) : null;

    /// <summary>What came of the last order of the player: why nobody goes there, or what an army that has arrived can do.</summary>
    internal MapNote? Answer => IsMarching ? null : _answer?.Note;

    /// <summary>Where the plates with these answers are on the screen.</summary>
    internal IReadOnlyList<Rect2> Plates => _plates;

    /// <summary>Says for a moment at a tile why nobody goes there.</summary>
    public void Refuse(GridPoint tile, string why)
    {
        _answer = (tile, new MapNote(why, Banner.ColorOf(Danger.Stronger)), RefusalSeconds);
        QueueRedraw();
    }

    /// <summary>Says for a while at a tile what an army can do there, once it has been seen to arrive.</summary>
    public void Welcome(GridPoint tile, string title, string detail)
    {
        _answer = (tile, new MapNote(title, Widgets.Gilt, detail), WelcomeSeconds);
        QueueRedraw();
    }

    /// <summary>A window has opened in front of the map, so the mouse does not rest there any more, even if it has not moved since.</summary>
    public void LeaveTheMouse() => _isOnMap = false;

    /// <summary>Panels keep their moves of the mouse for themselves, so the map only learns here that it lies below one now.</summary>
    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouseMotion)
        {
            _isOnMap = false;
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationExitTree || (long)what == NotificationWMMouseExit || (what == NotificationVisibilityChanged && !IsVisibleInTree()))
        {
            _mouse = null;
            PointAt(null);
            Pointer.Shape = Input.CursorShape.Arrow;
        }
    }

    /// <summary>A full picture of the map takes a while from far away, so only something new under the mouse draws it again.</summary>
    protected override void OnMove(Vector2 before, Vector2 now, bool isDown)
    {
        (_mouse, _isOnMap) = (now, true);
        PointAt(TileAt(now));
    }

    private void WatchTheMouse(float seconds)
    {
        if (!_isOnMap && _mouse is not null)
        {
            _mouse = null;
            PointAt(null);
        }

        float before = _rested;
        _rested += seconds;
        _isStale |= before < HoverSeconds && HoverNote is not null;
        if (_answer is { } answer && !IsMarching)
        {
            _answer = answer.Seconds > seconds ? answer with { Seconds = answer.Seconds - seconds } : null;
            _isStale |= _answer is null;
        }

        _isStale |= _plates.Count > 0 && (FreeArea() != _room.Free || !Panels().SequenceEqual(_room.Panels));
        if (_isStale)
        {
            _isStale = false;
            QueueRedraw();
        }
    }

    private void PointAt(GridPoint? tile)
    {
        if (tile == _hovered)
        {
            return;
        }

        _isStale |= HoldsSomething(_hovered) || HoldsSomething(tile);
        (_hovered, _rested) = (tile, 0);
        if (tile is { } there)
        {
            Pointer.Shape = CursorOn(there);
        }

        if (ScriesFrom is not null)
        {
            RedrawTop();
        }
    }

    private bool HoldsSomething(GridPoint? tile) =>
        tile is { } at && (Session.View.SiteAt(at) is not null || Session.View.ArmyAt(at) is not null || Session.View.TravellersOn(at).Count > 0);

    /// <summary>What an order to go to a tile would mean. Panels have pointers of their own, so this one can stay while the mouse is over them.</summary>
    private Input.CursorShape CursorOn(GridPoint tile)
    {
        PlayerView view = Session.View;
        return ScriesFrom is { } town ? view.CanScry(town, tile) ? Input.CursorShape.Cross : Input.CursorShape.Forbidden
            : IsHeldByOthers(tile) ? Selected is null ? Input.CursorShape.PointingHand : Input.CursorShape.Cross
            : view.ArmyAt(tile) is not null || view.SiteAt(tile) is not null || view.TravellersOn(tile).Count > 0 ? Input.CursorShape.PointingHand
            : Selected is not null && !view.Map.TerrainAt(tile).IsPassable ? Input.CursorShape.Forbidden
            : Input.CursorShape.Arrow;
    }

    /// <summary>Who holds a tile against the player, and how strong they are. Null where there is nobody.</summary>
    private MapNote? NoteOn(GridPoint tile)
    {
        PlayerView view = Session.View;
        string seen = GuardText.ArmySeenAt(view, tile);
        if (!IsHeldByOthers(tile))
        {
            if (view.ArmyAt(tile) is { Castle: not null } riders)
            {
                return new MapNote("Your riders", Colors.White, "They protect the land around their castle");
            }

            return view.SiteAt(tile) is not { } site || site.Owner == view.Viewer ? null
                : view.IsAtPeace(site) ? new MapNote("Its lord lives in peace", Colors.White, CastleText.Brief(view, site))
                : seen.Length > 0 ? new MapNote("An army was here", Colors.White, $"{seen}\n{WhenSeen()}")
                : new MapNote("Nobody guards it", Banner.ColorOf(Danger.Weaker), WhenSeen());
        }

        Army? army = view.ArmyAt(tile);
        Site? place = view.SiteAt(tile);
        string? theirs = army is not null ? ThemeText.NameOf(Session, army) : ThemeText.IsKnown(Session.Content, place!) ? ThemeText.NameOf(Session, place!) : null;
        bool isLair = place is not null && view.PlaceOf(place).Kind == PlaceKind.Lair;
        string who = HomeText.Who(theirs, army is not null, place?.Defenders().Count ?? 0, isBrief: isLair || IsCrowded());

        // Whoever is probably stronger by now is not worth a comparison, and the plate stays narrow enough for the largest text.
        string[] numbers = [HaveGrown() || StrengthOfAttack is not { } ours ? string.Empty : $"{(Selected is null ? "Your strongest army: strength" : "Your strength")} {ours}", WhenSeen()];
        string[] detail =
        [
            string.Join(". ", numbers.Where(part => part.Length > 0)), CastleText.SiegeInShort(view, tile), seen.Length > 0 ? $"An army was here, too: {seen}" : string.Empty,
            army is null ? string.Empty : ThemeText.OnPlate(ThemeText.LineOf(Session, army), IsCrowded()),
        ];
        return new MapNote(
            $"{who}: strength {view.StrengthOf(view.DefendersAt(tile))}", Banner.ColorOf(DangerAt(tile)), string.Join('\n', detail.Where(part => part.Length > 0)),
            StrengthOfAttack is null ? string.Empty : ForecastText.Describe(ForecastAt(tile)));

        string WhenSeen() => view.IsInSight(tile) || view.SiteAt(tile) is not { } place ? string.Empty
            : $"Seen on turn {view.SeenOn(place)}" + (HaveGrown() ? ", probably stronger now" : string.Empty);

        bool HaveGrown() => view.SiteAt(tile) is { } place && view.HaveGrownSince(place, view.SeenOn(place));
    }

    /// <summary>The path lies in front of buildings, and behind figures and names, and so does the line around the land in reach.</summary>
    protected override void DrawBetween()
    {
        if (LandInReach is { } reach)
        {
            DrawReach(reach.Centre, reach.Distance, Colors.White);
        }

        if (_plan is not { } plan)
        {
            return;
        }

        // Nothing covers the name of the goal and its swords. The ring around the goal shows that the way ends there.
        Rect2 goal = PlaceOn(plan.Path.Destination) is null ? default : ExtentOf(plan.Path.Destination);
        float size = SizeFromAfar;
        List<(Vector2 At, int Turn)> stops = [];
        _way.Clear();
        int turn = 0;
        for (int step = 0; step < plan.Path.Steps.Count; step++)
        {
            while (step >= _stages[turn])
            {
                turn++;
            }

            GridPoint tile = plan.Path.Steps[step].Point;
            Vector2 centre = NearestCentreOf(tile);
            Color color = turn == 0 ? ThisTurn : LaterTurn;
            _way.Move(centre, size);
            if (step == plan.Path.Steps.Count - 1)
            {
                // Around a place or an army, a ring shows it.
                if (PlaceOn(tile) is null && Session.View.ArmyAt(tile) is null)
                {
                    _way.Ring(Vector2.Zero, 0.14f, 0.29f, Night);
                    _way.Ring(Vector2.Zero, 0.17f, 0.26f, color);
                    _way.Disc(Vector2.Zero, 0.09f, Night);
                    _way.Disc(Vector2.Zero, 0.06f, color);
                }
            }
            else if (step + 1 == _stages[turn])
            {
                stops.Add((centre, turn + 1));
            }
            else if (!goal.HasPoint(ToScreen(tile)))
            {
                _way.Disc(Vector2.Zero, 0.145f, Night);
                _way.Disc(Vector2.Zero, 0.11f, color);
            }
        }

        _way.Move(Vector2.Zero, 1);
        _way.DrawOn(Pen);

        // Where the army spends a night, with the turn in which it gets there.
        foreach ((Vector2 at, int number) in stops)
        {
            Pen.DrawCircle(at, 11 * size, Night, antialiased: true);
            Pen.DrawCircle(at, 9 * size, number == 1 ? ThisTurn : LaterTurn, antialiased: true);
            string text = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            int letters = Mathf.RoundToInt(14 * size);
            Vector2 foot = at + new Vector2(-ThemeDB.FallbackFont.GetStringSize(text, fontSize: letters).X / 2, 5 * size);
            Pen.DrawString(ThemeDB.FallbackFont, foot, text, fontSize: letters, modulate: Night);
        }
    }

    /// <summary>The colour that marks whatever stands where the path on show ends. Null for all other tiles.</summary>
    private Color? GoalColorOf(GridPoint tile) =>
        _plan is not { } plan || plan.Path.Destination != tile ? null : plan.EndsInBattle ? Attack : _stages.Count == 1 ? ThisTurn : LaterTurn;

    /// <summary>
    /// A light on the ground below the place that the mouse points at or where the path on show ends. The one below a place of which
    /// a message has told is wider, because somebody has to find it who does not know where to look. It can also be about open land
    /// where nothing shows, like that of an army which only spies have seen.
    /// </summary>
    private void DrawGround(GridPoint tile, Vector2 centre)
    {
        const float OpenLand = 1.2f;
        if (PlaceOn(tile) is not { } shape)
        {
            if (_pointed == tile)
            {
                DrawRing(centre, OpenLand, Widgets.Gilt, width: 5);
            }

            return;
        }

        float reach = Scenery.MeasuresOf(shape).Reach;
        if ((GoalColorOf(tile) ?? (_hovered == tile ? Colors.White : null)) is { } color)
        {
            DrawRing(centre, reach * 1.45f, color);
        }
        else if (_pointed == tile)
        {
            DrawRing(centre, reach * 1.75f, Widgets.Gilt, width: 5);
        }
    }

    /// <summary>In the size of the interface, wherever the camera is.</summary>
    private void DrawNotes()
    {
        Pen.DrawSetTransform(Vector2.Zero);
        _plates.Clear();
        _room = (FreeArea(), [.. Panels()]);
        if (GoalNote is { } goal)
        {
            DrawNoteOn(_plan!.Path.Destination, goal);
        }

        if (_answer is { } answer && !IsMarching)
        {
            DrawNoteOn(answer.Tile, answer.Note);
        }
        else if (HoverNote is { } note)
        {
            DrawNoteOn(_hovered!.Value, note);
        }
    }

    /// <summary>Above whatever stands on a tile, or beside it where that does not fit. Nothing if the tile does not show.</summary>
    private void DrawNoteOn(GridPoint tile, MapNote note)
    {
        Rect2 free = FreeArea().Grow(-NoteMargin);
        Rect2[] panels = [.. Panels()];
        Vector2 middle = ToScreen(tile);
        if (!free.HasPoint(middle) || Array.Exists(panels, panel => panel.HasPoint(middle)))
        {
            return;
        }

        (Rect2 about, Vector2 size) = (ExtentOf(tile), note.Size);
        if (tile == _hovered && Session.View.TravellersOn(tile).Count > 0)
        {
            // Above their heads stands who they are.
            float top = ToScreen(tile, above: HintHeight - FootOfTraveller(tile, Vector2.Zero, 0).Y).Y;
            about = about.GrowSide(Side.Top, Math.Max(0, about.Position.Y - top));
        }

        float left = Math.Clamp(about.GetCenter().X - (size.X / 2), free.Position.X, Math.Max(free.Position.X, free.End.X - size.X));
        Rect2[] choices =
        [
            new(left, about.Position.Y - NoteGap - size.Y, size),
            new(left, about.End.Y + NoteGap, size),
            new(about.End.X + NoteGap, middle.Y - (size.Y / 2), size),
            new(about.Position.X - NoteGap - size.X, middle.Y - (size.Y / 2), size),
        ];

        // It does not hide the army that it speaks to if there is another way.
        Rect2 ours = Selected is { } army && army.Position != tile ? ExtentOf(army.Position) : default;
        int best = Array.FindIndex(choices, choice => Fits(choice) && !ours.Intersects(choice));
        best = best < 0 ? Array.FindIndex(choices, Fits) : best;
        Rect2 box = best < 0 ? LeastCovered(choices, about, free, panels) : choices[best];
        note.DrawOn(Pen, box, about);
        _plates.Add(box);

        bool Fits(Rect2 choice) => free.Encloses(choice) && !Array.Exists(panels, panel => panel.Intersects(choice));
    }

    /// <summary>
    /// Where a plate goes that fits nowhere beside its tile, because large text leaves little room: along the edges of the panels and
    /// of the screen, wherever they hide the least of it. Then it hides as little as possible of what it is about, and stays close.
    /// </summary>
    private static Rect2 LeastCovered(Rect2[] choices, Rect2 about, Rect2 free, Rect2[] panels)
    {
        Vector2 size = choices[0].Size;
        Vector2 last = (free.End - size).Max(free.Position);
        IEnumerable<float> columns = panels.SelectMany(panel => new[] { panel.End.X + NoteGap, panel.Position.X - NoteGap - size.X })
            .Concat(choices.Select(choice => choice.Position.X)).Append(free.Position.X).Append(last.X);
        IEnumerable<float> rows = panels.SelectMany(panel => new[] { panel.End.Y + NoteGap, panel.Position.Y - NoteGap - size.Y })
            .Concat(choices.Select(choice => choice.Position.Y)).Append(free.Position.Y).Append(last.Y);
        return columns.SelectMany(_ => rows, (column, row) => new Rect2(new Vector2(column, row).Clamp(free.Position, last), size))
            .MinBy(place => (panels.Sum(panel => panel.Intersection(place).Area), about.Intersection(place).Area, place.GetCenter().DistanceSquaredTo(about.GetCenter())));
    }
}
