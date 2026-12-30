using Covenant.Content;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;
using Godot;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Covenant.Game;

/// <summary>Switches between the world map and battles, and owns the interface around both.</summary>
public partial class Main : Node
{
    private const string Introduction = "Right-click a place to march there. Build in your capital and free your temple.";
    private const string NoWayOut = "Your troops cannot get away this time.";
    private const string GuardsAreLost = "Guards who leave the field are lost.";
    private const string NothingToLoad = "You have not saved a game with F5 yet.";

    /// <summary>What the top bar says in battle while no spell is aimed.</summary>
    internal const string BattleHint = "Drag to select, right-click to advance or attack (Ctrl: only walk).";

    /// <summary>What others do is seen at this pace, for each tile, and one move for at least so long.</summary>
    private const double OthersTileSeconds = 0.15;
    private const double OthersMoveSeconds = 0.3;

    /// <summary>Between the arrival of an army and the window that tells what it has met.</summary>
    private const double ArrivalSeconds = 0.25;
    private const double BattleReportSeconds = 1.5;

    /// <summary>Why an order is refused when an army has too little movement left.</summary>
    internal const string TooFar = "refusal.no-movement";

    /// <summary>The screen never waits longer than this for the computer to think.</summary>
    private const int MostThinkingMs = 10;

    /// <summary>Whoever only moves the camera gives no order.</summary>
    private static readonly string[] CameraActions = ["camera_left", "camera_right", "camera_up", "camera_down"];

    /// <summary>The interface is made for at least this much room. Larger text never leaves it less.</summary>
    private static readonly Vector2 SmallestLayout = new(800, 450);

    private readonly Dialog _dialog = new();
    private readonly GameMenu _menu;

    // Null on the start screen, before the first game.
    private GameSession _session = null!;
    private WorldView _world = null!;
    private Captains _captains = null!;

    /// <summary>What lies behind the first menu, until a game begins.</summary>
    private StartPicture? _picture;

    /// <summary>Whether the mouse has left the window since the game took hold of it.</summary>
    private bool _hasLostMouse;
    private readonly SoundPlayer _sounds = new();
    private BattleView? _battleView;

    /// <summary>The sound with which the last battle has told its result, until the window about it opens.</summary>
    private SoundCue? _resultHeard;
    private TownScreen _townScreen = null!;
    private OverviewMap _overview = null!;

    /// <summary>Both sides of the battle that waits for the player or was fought last, first the one of the player.</summary>
    private Fighters[] _fighters = [];

    /// <summary>What the place that is attacked brought the player before the battle. Empty if it is not theirs.</summary>
    private string _paid = string.Empty;

    /// <summary>Stays here, out of sight, while the player tries the map in a game.</summary>
    private EditorScreen? _editor;
    private CanvasLayer _interface = null!;
    private Control _topBar = null!;
    private Label _status = null!;
    private SignLabel _gold = null!;
    private SignLabel _drink = null!;
    private SignLabel _food = null!;
    private SignLabel _armaments = null!;
    private SignLabel _crystal = null!;
    private SignLabel _fame = null!;
    private Button _ways = null!;
    private Button _chooseLord = null!;
    private Label _details = null!;
    private readonly HBoxContainer _traits = new();
    private readonly SignLabel _strength = new(SignShape.Strength);
    private readonly SignLabel _march = new(SignShape.March);
    private readonly SignLabel _noticed = new(SignShape.Noticed);
    private Label _skills = null!;
    private Label _artifacts = null!;
    private ArmyCards _squads = null!;
    private Label _message = null!;
    private TurnList _turnList = null!;
    private Button _endTurn = null!;
    private ProgressBar _movement = null!;
    private Control _worldBar = null!;
    private Button _nextArmy = null!;
    private Button _stay = null!;
    private Button _nextPlace = null!;
    private Control _placeBar = null!;

    /// <summary>What the open question keeps in view, and the part of the screen beside it. Null when it keeps nothing.</summary>
    private (GridPoint Place, Rect2 Beside)? _kept;
    private PlacePanel _placePanel = null!;
    private Button _recruit = null!;
    private Button _build = null!;
    private Button _followers = null!;
    private Button _travellers = null!;
    private Control _battleBar = null!;

    /// <summary>Right above the battle bar: what the selected squads can do besides moving and attacking.</summary>
    private ActionBar _actions = null!;

    /// <summary>Beside them: how the squads of both sides are.</summary>
    private BattleCards _ourCards = null!;
    private BattleCards _theirCards = null!;
    private readonly ReserveLine _ourReserve = new(isOurs: true);
    private readonly ReserveLine _theirReserve = new(isOurs: false);

    /// <summary>The buttons in the battle bar.</summary>
    private HBoxContainer _orders = null!;

    /// <summary>How high the cards of a battle stand above the battle bar.</summary>
    private float _cardsAbove;

    /// <summary>Whether a spell was aimed a frame ago, while the top bar said how to cast it.</summary>
    private bool _wasAiming;
    private CheckButton _automatic = null!;
    private Button _retreat = null!;
    private Button _pause = null!;
    private Label _speed = null!;

    // Whether the player watches the others move, and how long the last move stays on the screen.
    private bool _isWatching;
    private double _untilNextMove;

    /// <summary>What the player gets to see once the army has been seen to arrive, like the offer of a battle.</summary>
    private Action? _arrival;
    private double _untilArrival;

    /// <summary>Whether the turn of the player has yet to be saved by itself.</summary>
    private bool _isNewTurn;

    /// <summary>Whether the player only tries a map that they are making. Such a game never takes the place of a real one.</summary>
    private bool _isTrial;

    /// <summary>
    /// Where armies of the player are going, by their ids. An army with a goal marches on by itself when the turn ends, until it
    /// is there. One whose goal is the tile where it stands stays there on purpose.
    /// </summary>
    private readonly Dictionary<int, GridPoint> _goals = [];

    /// <summary>Squads of the selected army that stay behind when it marches.</summary>
    private readonly HashSet<int> _staying = [];

    /// <summary>The race whose troops the player recruited last.</summary>
    private string? _race;

    /// <summary>Whether the player looked at elite squads last, or at everybody else.</summary>
    private bool _showsElites;

    // Id of the place that the player looks at, and whether their gold covered the last upkeep.
    private string? _place;
    private bool _isPaid = true;

    private readonly Stills _stills = new();

    /// <summary>Whether the window is meant to fill the screen, as it does when the program starts, and which screen that was.</summary>
    private bool _fillsScreen = true;
    private int _screen;

    /// <summary>What the player has to know about the turns of the others.</summary>
    private readonly List<News> _news = [];

    /// <summary>Which armies of the player have come to their goal by themselves since the turn began, and where.</summary>
    private readonly List<News> _arrivals = [];

    /// <summary>What the player has heard of their own followers on the way since their turn ended.</summary>
    private readonly List<FollowerEvent> _heard = [];

    public Main() => _menu = new GameMenu(_dialog, ChangeTo, Edit, _stills);

    public override void _Ready()
    {
        if (SheetPress.Pack is { } pack)
        {
            SetProcess(false);
            GetTree().Quit(SheetPress.Run(pack));
            return;
        }

        bool isTest = SmokeTest.IsWanted;
        if (isTest)
        {
            Settings.UseForTest();
            SmokeTest.KeepAwayFromSaves();
        }
        else
        {
            OlderSaves.KeepThoseOfTheBuildBefore();
        }

        Widgets.MakeExplanationsReadable();
        Widgets.MakeButtonsStandOut();
        Widgets.MakeHeadings();
        AddChild(_sounds);
        AddChild(new ExplanationMover());
        GetTree().NodeAdded += LetHear;
        BuildInterface();
        ShowWindowMode();
        FitToWindow();
        GetTree().Root.SizeChanged += () =>
        {
            FitToWindow();
            Callable.From(FillTheScreenAgain).CallDeferred();
        };
        GoOn();
        if (isTest)
        {
            SmokeTest.Run(this);
        }
    }

    public override void _ExitTree() => _stills.Dispose();

    /// <summary>Whoever closes the window in the middle of a turn can go on there.</summary>
    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
        {
            SaveQuietly();
        }
    }

    public override void _Process(double delta)
    {
        KeepMouse();
        _sounds.HasLand = _battleView is not null || _picture is { Visible: true } || _world is { Visible: true };
        if (_battleView is not null)
        {
            // A spell is put away once it is given, at a right-click or Esc, and when its caster falls, runs out of mana
            // or is no longer selected. Then the top bar says again how to fight.
            if (_wasAiming && _battleView.AimedSpell is null)
            {
                Say(BattleHint);
            }

            _wasAiming = _battleView.AimedSpell is not null;
            _actions.Refresh(_battleView);
            PlaceCards(_battleView);
            return;
        }

        // The list opens above the card of a place, and with large text there is not room for all of both.
        _placePanel.IsShort = _turnList.NeedsRoom;
        if (IsArriving && !_dialog.Visible && !IsSeenMoving)
        {
            _untilArrival -= delta;
            if (_untilArrival <= 0)
            {
                Arrive();
            }
        }

        if (_isWatching && !_dialog.Visible && !IsEditing)
        {
            _untilNextMove -= delta;
            if (_untilNextMove <= 0)
            {
                WatchOthers();
            }
        }
    }

    /// <summary>F11 and Alt+Enter switch between window and full screen everywhere, even while a dialog is open.</summary>
    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false } key && (key.PhysicalKeycode == Key.F11 || (key.AltPressed && key.PhysicalKeycode is Key.Enter or Key.KpEnter)))
        {
            ToggleFullScreen();
            GetViewport().SetInputAsHandled();
        }
        else if (IsOrder(@event) && _world?.IsVisibleInTree() == true && !_dialog.Visible && SkipMarches()
            && !@event.IsActionPressed("quick_save") && !@event.IsActionPressed("quick_load"))
        {
            // Saving and loading work in front of an open window too.
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>Whether this could be an order of the player, who otherwise only looks around on the map.</summary>
    private static bool IsOrder(InputEvent @event) => @event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }
        || (@event is InputEventKey { Pressed: true, Echo: false } && !CameraActions.Any(action => @event.IsActionPressed(action)));

    /// <summary>Nobody has to wait for a picture: an order first shows every army where it is already.</summary>
    /// <returns>Whether that was all, because there is something that the player has to see before the order.</returns>
    private bool SkipMarches()
    {
        _world.FinishMarches();
        _untilNextMove = 0;
        bool isArriving = IsArriving;
        Arrive();
        return isArriving;
    }

    /// <summary>Lets the player see the army arrive before a window covers the map. Without anybody on the way, that is now.</summary>
    private void WhenArrived(Action then)
    {
        (_arrival, _untilArrival) = (then, ArrivalSeconds);
        if (!IsSeenMoving)
        {
            Arrive();
        }
    }

    /// <summary>Behind the picture of a town the map stands still, so nobody would ever arrive there.</summary>
    private bool IsSeenMoving => _world is { Visible: true, IsMoving: true };

    private void Arrive()
    {
        Action? then = _arrival;
        _arrival = null;
        then?.Invoke();
    }

    /// <summary>An open dialog sees keys first and lets only saving and loading through.</summary>
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (_battleView is { IsEnding: true } over)
        {
            // Not Space, because whoever wanted to pause would miss the end.
            if (@event is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Enter or Key.KpEnter or Key.Escape })
            {
                over.Leave();
            }

            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event.IsActionPressed("ui_cancel"))
        {
            if (_townScreen.Town is not null)
            {
                LeaveTown();
            }
            else if (_scryFrom is not null)
            {
                StopScrying();
            }
            else if (_battleView?.AimedSpell is null)
            {
                OpenMenu();
            }
            else
            {
                _battleView.Aim(null);
            }
        }
        else if (!IsEditing && @event is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.F1 })
        {
            _battleView?.SetPaused(true);
            ShowControls(_session is null ? GoOn : Nothing);
        }
        else if (IsEditing)
        {
            if (!_editor!.Press(@event))
            {
                return;
            }
        }
        else if (_battleView is { } battle)
        {
            if (@event.IsActionPressed("battle_pause"))
            {
                battle.SetPaused(!battle.IsPaused);
            }
            else if (@event.IsActionPressed("select_all"))
            {
                battle.SelectAll();
            }
            else if (@event.IsActionPressed("hold"))
            {
                battle.Order(SquadOrder.Hold);
            }
            else if (@event.IsActionPressed("hand_to_hand"))
            {
                SwapWeapons();
            }
            else if (@event.IsActionPressed("cast_alone"))
            {
                battle.SwitchCasting();
            }
            else if (@event is InputEventKey { Pressed: true, PhysicalKeycode: Key.Home })
            {
                battle.ShowEveryone();
            }
            else if (@event is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: >= Key.Key1 and <= Key.Key9 } digit)
            {
                ChooseSkill((int)(digit.PhysicalKeycode - Key.Key1));
            }
        }
        else if (_townScreen.Town is not null)
        {
            // The turn ends outside, where the player sees what comes.
            if (!@event.IsActionPressed("next_place"))
            {
                return;
            }

            ShowNextTown();
        }
        else if (@event.IsActionPressed("end_turn", exactMatch: true))
        {
            EndTurn();
        }
        else if (@event.IsActionPressed("next_army", exactMatch: true))
        {
            SelectNextArmy();
        }
        else if (@event.IsActionPressed("next_place"))
        {
            ShowNextPlace();
        }
        else if (@event.IsActionPressed("stay", exactMatch: true))
        {
            Stay();
        }
        else if (@event.IsActionPressed("show_ways"))
        {
            _ways.ButtonPressed = !_ways.ButtonPressed;
        }
        else if (@event.IsActionPressed("quick_save"))
        {
            Save();
        }
        else if (@event.IsActionPressed("quick_load"))
        {
            Load();
        }
        else
        {
            return;
        }

        GetViewport().SetInputAsHandled();
    }

    internal GameSession? Session => _session;

    internal WorldView World => _world;

    internal BattleView? CurrentBattle => _battleView;

    internal ActionBar Actions => _actions;

    /// <summary>The cards of both sides in a battle.</summary>
    internal (BattleCards Ours, BattleCards Theirs) Cards => (_ourCards, _theirCards);

    /// <summary>What stands above them where somebody has to wait.</summary>
    internal (ReserveLine Ours, ReserveLine Theirs) Reserves => (_ourReserve, _theirReserve);

    internal TownScreen TownScreen => _townScreen;

    internal OverviewMap Overview => _overview;

    /// <summary>The squads of the selected army.</summary>
    internal IEnumerable<SquadCard> Squads => _squads.Cards.Where(card => card.IsVisibleInTree());

    /// <summary>The list in which they stand.</summary>
    internal ArmyCards ArmyCards => _squads;

    internal EditorScreen? Editor => _editor;

    internal Dialog Dialog => _dialog;

    internal string Message => _message.Text;

    /// <summary>What the player knows about the open place.</summary>
    internal PlacePanel PlacePanel => _placePanel;

    /// <summary>Gold and goods, each with what it changes every turn.</summary>
    internal IEnumerable<SignLabel> Stores => [_gold, _food, _drink, _armaments, _crystal];

    /// <summary>The fame of the player, which brings new followers.</summary>
    internal SignLabel Fame => _fame;

    /// <summary>Shows on the map where the followers of the player are going.</summary>
    internal Button Ways => _ways;

    /// <summary>Everything that has to fit on the screen.</summary>
    internal IEnumerable<Control> Panels =>
        new Control[] { _topBar, _turnList, _worldBar, _placeBar, _battleBar, _actions, _ourCards, _theirCards, _ourReserve, _theirReserve, _dialog.Panel }
            .Concat(_townScreen.Panels).Concat(_editor?.Panels ?? []).Where(panel => panel.IsVisibleInTree());

    internal bool IsPlayersTurn => _session.View.IsHumanTurn && !_isWatching && !IsArriving && _battleView is null && !_dialog.Visible;

    /// <summary>Whether an army is still seen on its way to something that the player has to know.</summary>
    internal bool IsArriving => _arrival is not null;

    private bool IsEditing => _editor is { IsOpen: true };

    private Army? Selected
    {
        get => _world.Selected;
        set
        {
            _world.Selected = value;
            _staying.Clear();
            LeaveStudents();
        }
    }

    /// <summary>The place that the player looks at, as they know it.</summary>
    internal Site? Place => _session.View.State.Sites.Find(site => site.Id == _place);

    /// <summary>Those of the selected army who follow the next order.</summary>
    private List<Squad> Marching => [.. Selected?.Squads.Where(squad => !_staying.Contains(squad.Id)) ?? []];

    /// <summary>The player begins another game. The one that they leave for it can go on where it is.</summary>
    private void ChangeTo(GameSession session)
    {
        SaveQuietly();
        StartSession(session);
    }

    internal void StartSession(GameSession session)
    {
        _session = session;
        _sounds.Load(session.Content);
        _stills.Prepare(session.Content.Sprites.Values);
        session.Executed += (command, result) =>
        {
            if (SoundPlayer.CueOf(command, result, session.HumanPlayer) is { } cue)
            {
                _sounds.Play(cue);
            }
        };
        _race = null;
        _showsElites = false;

        // Everything begins in the capital, so that is what the player sees first.
        _place = session.HumanPlaces.FirstOrDefault()?.Id;
        _isPaid = true;
        _goals.Clear();
        _sought.Clear();
        _news.Clear();
        _arrivals.Clear();
        _heard.Clear();
        _told.Clear();
        _restful.Clear();
        _scryFrom = null;
        _toldToScry.Clear();
        _toldToStudy.Clear();
        _sighted.Clear();
        _letGo.Clear();
        _isWatching = false;
        _arrival = null;
        _knowsTheEnd = false;
        _isNewTurn = session.LastSaved is null;
        if (!_isNewTurn)
        {
            // The list has told of that before the game was saved.
            RemindToScry(turn: 0);
            RemindToStudy(turn: 0);
        }

        // While the editor waits, the player can also load a real game or begin one on another map.
        _isTrial = _editor is { } editor && editor.Map.Id == session.Map.Id;
        if (_editor is not null)
        {
            _editor.IsOpen = false;
        }

        _picture?.QueueFree();
        _picture = null;
        _world?.QueueFree();
        _captains?.QueueFree();
        _battleView?.QueueFree();
        _battleView = null;
        _townScreen.Session = session;
        _townScreen.Hide();
        AddChild(_captains = new Captains());
        _captains.Told += HearTheCaptains;
        _world = new WorldView
        {
            Session = session,
            Captains = _captains,

            // This map may be drawn once more after another game has begun. It must not ask about those who march in that one.
            Marching = () => _session == session ? Marching : [],
            FreeArea = AreaBelowTopBar,
            IsCrowded = () => _dialog.IsCrowded,
            Panels = () => new Control[] { _worldBar, _placeBar, _overview, _turnList, _dialog.Panel }.Where(panel => panel.IsVisibleInTree()).Select(panel => panel.GetGlobalRect()),
            ShowsWays = _ways.ButtonPressed,
        };
        _world.TileClicked += (tile, isOrder) => ClickTile(new GridPoint(tile.X, tile.Y), isOrder);
        _world.TileDoubleClicked += tile => OpenTile(new GridPoint(tile.X, tile.Y));
        AddChild(_world);
        _world.Focus(session.HumanArmies.FirstOrDefault()?.Position ?? session.HumanStart);
        _overview.Begin(_world, session.HumanStart);
        _dialog.Hide();
        _topBar.Show();
        ShowWorld();
        GoOn();

        // An older game has got something that it did not have when it was saved.
        if (SmithText.TellMoved(session.View, session.Truth.CaughtUp) is { Length: > 0 } moved)
        {
            Say(moved);
        }
    }

    /// <summary>Leads to whatever comes next: the end, a battle, the moves of the others, or the player's turn.</summary>
    private void GoOn()
    {
        if (_session is null)
        {
            ShowPicture();
            ShowFirstScreen();
            return;
        }

        RefreshWorld();
        TellWhoStoppedCasting(() => TellNews(LeadOn));
    }

    private void ShowPicture()
    {
        if (_picture is null && StartPicture.TryMake() is { } picture)
        {
            AddChild(_picture = picture);
            _sounds.Load(picture.Content);
            _stills.Prepare(picture.Content.Sprites.Values);
        }

        _picture?.Show();
    }

    private void ShowFirstScreen()
    {
        Choice? resume = GameSession.Newest() is not { } last ? null
            : new Choice(last.About is { } game ? $"Continue\n{game.Leader}, turn {game.Turn}" : "Continue", () => Load(last.File));
        bool canLoad = File.Exists(GameSession.QuickSave);
        _menu.Begin(
            resume,
            new Choice("Load (F9)", canLoad ? Load : null, canLoad ? string.Empty : NothingToLoad),
            new Choice("Options", () => ShowOptions(GoOn)),
            new Choice(HelpButton, () => ShowControls(GoOn)),
            new Choice(Dialog.Quit, Quit));
    }

    private void LeadOn()
    {
        CampaignState state = _session.View.State;
        if (_session.IsWaiting)
        {
            if (!_isWatching)
            {
                Say("The others are moving.");
                _isWatching = true;
                _isNewTurn = true;
                _untilNextMove = 0;
                RefreshTurnList();
            }

            return;
        }

        _isWatching = false;
        if (_session.IsOver)
        {
            ShowEnd();
        }
        else if (state.Pending is { } battle)
        {
            if (_world.IsMoving)
            {
                // The view goes with whoever attacks.
                _world.Show(battle.Target);
            }

            WhenArrived(() => OfferBattle(battle));
        }
        else
        {
            int? met = _isNewTurn ? FollowTravellers() : null;
            if (Selected is { } army)
            {
                _world.Show(army.Position);
                ShowGoal();
            }

            News[] news =
            [
                .. _isPaid ? (News[])[] : [new News("Nobody healed", Detail: "your gold did not cover the upkeep")],
                .. _arrivals,
                .. _news,
                .. _isNewTurn ? BandsInSight() : [],
                .. FollowerNews.Describe(_session, _heard).Select(sentence => new News(sentence)),
            ];
            if (_isNewTurn)
            {
                // The top line forgets them with the next click. The list keeps them until the turn ends.
                _isNewTurn = false;
                _told.Clear();
                _told.AddRange(news);
                _arrivals.Clear();
                RemindToScry(state.Turn);
                SaveQuietly(hasJustBegun: true);
            }

            Say(state.Turn == 1 ? $"{_session.Map.Name}. {Introduction}" : string.Join(' ', [$"Turn {state.Turn}.", .. news.Select(item => item.Sentence).Where(sentence => sentence.Length > 0)]));
            RefreshTurnList();
            if (met is { } arrived)
            {
                Meet(_session.View.FindArmy(arrived)!, isFollowed: false);
            }
        }
    }

    /// <summary>Tells the player what the maker of the map let happen to them, one thing after the other.</summary>
    /// <param name="goOn">What comes after that, or at once if there is no news.</param>
    private void TellNews(Action goOn)
    {
        if (_session.NextNews() is not { } news)
        {
            goOn();
            return;
        }

        _sounds.Play(SoundCue.Message);
        (string, Action)[] answers = [("Continue", Next), .. news.IsLesson ? [(Dialog.NoMoreLessons, StopExplaining)] : ((string, Action)[])[]];
        _dialog.Ask(news.Name, string.Empty, Next, Widgets.LongText(news.Text), answers);
        _dialog.AnswerByEnter(Next);
        if (news.Place is { } place)
        {
            KeepInView(place);
            PointAt(place);
        }

        void Next() => TellNews(goOn);

        void StopExplaining()
        {
            Settings.Explains = false;
            _world.Pointed = null;
            Next();
        }
    }

    /// <summary>The open question stands aside, and what it is about comes into the middle of the land that shows beside it.</summary>
    /// <param name="isAlone">
    /// Whether everything makes room that nobody can use meanwhile. Only the panel of the place stays, at the left. With large text
    /// there is never room for more.
    /// </param>
    private void KeepInView(GridPoint place, bool isAlone = false)
    {
        isAlone |= _dialog.IsCrowded;
        MakeRoomForTheWindow(isAlone);
        Vector2 screen = GetViewport().GetVisibleRect().Size;
        float across = _world.ToScreen(place).X;
        _dialog.StandAside(isOnTheLeft: !isAlone && across > screen.X * 0.55f && across < screen.X, () => _topBar.Size.Y, beside =>
        {
            _kept = (place, beside);
            ShowWhatIsKept();
        });
    }

    /// <summary>
    /// Again whenever a bar gets another size. The panel of a place that has just changed is far too high until its lines are wrapped,
    /// and the middle of what it leaves free would be outside of the screen then. The view would look for it for ever.
    /// </summary>
    private void ShowWhatIsKept()
    {
        if (_kept is not (GridPoint place, Rect2 beside))
        {
            return;
        }

        Rect2[] bars = [.. new[] { _worldBar, _placeBar }.Where(bar => bar.IsVisibleInTree()).Select(bar => bar.GetGlobalRect()).Where(bar => beside.Intersects(bar))];
        float top = _topBar.Size.Y;
        float bottom = bars.Select(bar => bar.Position.Y).DefaultIfEmpty(beside.End.Y).Min();
        _world.Show(place, new Vector2(beside.GetCenter().X, (top + bottom) / 2) - (GetViewport().GetVisibleRect().Size / 2));
        _world.QueueRedraw();
    }

    /// <summary>Every order can set off what the maker of the map has planned. That can even end the game.</summary>
    /// <param name="then">What comes after that, or at once if nothing happened. Nothing comes after the end of the game.</param>
    private void SeeWhatHappened(Action? then = null)
    {
        if (!_session.HasNews && !_session.IsOver)
        {
            then?.Invoke();
            return;
        }

        WhenArrived(() => TellNews(() =>
        {
            if (_session.IsOver)
            {
                GoOn();
            }
            else
            {
                then?.Invoke();
            }
        }));
    }

    /// <summary>Brings the map and everything around it in line with the campaign.</summary>
    private void RefreshWorld()
    {
        if (Selected is not { } army || _session.View.FindArmy(army.Id) is null)
        {
            Selected = _session.HumanArmies.FirstOrDefault();
        }

        RefreshStatus();
        _world.QueueRedraw();
    }

    /// <param name="isOrder">The left button selects an army of one's own. The right one sends the selected army there, to join it.</param>
    private void ClickTile(GridPoint tile, bool isOrder)
    {
        if (SkipMarches() || _isWatching)
        {
            return;
        }

        if (_scryFrom is not null)
        {
            if (isOrder)
            {
                StopScrying();
            }
            else
            {
                ScryAt(tile);
            }
        }
        else if (isOrder)
        {
            OrderTo(tile);
        }
        else
        {
            LookAt(tile);
        }

        RefreshStatus();
    }

    /// <summary>A double click enters a town or a village of the player. Anywhere else it does what a click does.</summary>
    private void OpenTile(GridPoint tile)
    {
        ClickTile(tile, isOrder: false);
        if (_build.IsVisibleInTree() && Place?.Position == tile)
        {
            EnterTown();
        }
    }

    /// <summary>A left click selects and tells what is there. It never sends anybody anywhere, and it puts away the path on show.</summary>
    private void LookAt(GridPoint tile)
    {
        PlayerView view = _session.View;
        _place = view.SiteAt(tile)?.Id;
        _world.Plan = null;
        _world.Pointed = _world.Pointed == tile ? null : _world.Pointed;
        string found = string.Empty;
        bool isSelected = Selected?.Position == tile;
        if (view.ArmyAt(tile) is { } army)
        {
            if (army.Obeys(_session.HumanPlayer))
            {
                Select(army);
                found = Message;
            }
            else if (army.Owner == _session.HumanPlayer)
            {
                found = CastleText.OfRiders(view, army);
            }
            else
            {
                string skills = SkillText.Listed(view, army.Squads);
                found = $"{ThemeText.About(_session, army)}{(skills.Length > 0 ? $" Skills: {skills}." : string.Empty)}";
            }
        }

        Say($"{found} {EffectText.PassersThere(view.TravellersOn(tile))}".Trim());
        LookAtTravellers(tile, hasSelected: !isSelected && Selected?.Position == tile);
    }

    /// <summary>A right click shows the way of the selected army. A second one on the same tile sends it there.</summary>
    private void OrderTo(GridPoint tile)
    {
        if (Selected is not { } army)
        {
            Say(_session.HumanArmies.Any() ? "Select an army first: click it, or press Tab." : string.Empty);
        }
        else if (_session.View.TravellersWith(army).Any(traveller => traveller.Position == tile)
            && (tile == army.Position || (_session.View.ArmyAt(tile) is null && _session.View.SiteAt(tile) is null)))
        {
            // A place where they only pass by comes first, or nobody could enter or attack it.
            AskOnTheRoad(army.Id);
        }
        else if (tile == army.Position)
        {
            Stay();
        }
        else if (_world.Plan?.Path.Destination == tile)
        {
            Travel(army, tile);
        }
        else
        {
            ShowPath(army, tile);
        }
    }

    /// <summary>The selected army stays where it is, even if it was on its way, and nobody asks about it when the turn ends.</summary>
    private void Stay()
    {
        if (_isWatching || _session.IsOver || Selected is not { } army)
        {
            return;
        }

        _goals[army.Id] = army.Position;
        _world.Plan = null;
        Say("This army stays here until you send it somewhere.");
        RefreshStatus();
    }

    private void Select(Army army)
    {
        Selected = army;
        Say($"Right-click a place to march there.{(_session.HumanArmies.Count() > 1 ? " Right-click another army of yours to join it." : string.Empty)}");
        ShowGoal();
    }

    /// <summary>The way that the selected army still has to go, if it has a goal and anybody marches there.</summary>
    private void ShowGoal()
    {
        if (Selected is { } army && _goals.TryGetValue(army.Id, out GridPoint goal) && goal != army.Position && Marching is { Count: > 0 } marching)
        {
            _world.Plan = _session.View.PlanTravel(army, goal, marching);
            _world.IsUnderWay = true;
        }
    }

    private void ShowPath(Army army, GridPoint tile)
    {
        List<Squad> marching = Marching;
        _world.Plan = marching.Count > 0 ? _session.View.PlanTravel(army, tile, marching) : null;
        if (_world.Plan is null)
        {
            _world.Refuse(tile, marching.Count > 0 ? "No way there" : "Everyone stays behind");
        }

        // Whoever is left of an army with this goal still marches on by themselves.
        _world.IsUnderWay = _goals.TryGetValue(army.Id, out GridPoint goal) && goal == tile;

        string plan = marching.Count > 0 ? DescribePlan(marching, tile) : Text("refusal.nobody-marches");
        Say($"{plan} {EffectText.PassersThere(_session.View.TravellersOn(tile))}".TrimEnd());
    }

    /// <summary>Some squads more or fewer march. A path on show may look different for those who are left.</summary>
    /// <param name="squads">Their ids.</param>
    private void Take(IReadOnlyList<int> squads, bool isMarching)
    {
        if (Selected is not { } army)
        {
            return;
        }

        // An army cannot leave its only squad behind. The card lights up again.
        if (isMarching || army.Squads.Count == 1)
        {
            _staying.ExceptWith(squads);
        }
        else
        {
            _staying.UnionWith(squads);
        }

        if (_world.Plan is { } plan)
        {
            ShowPath(army, plan.Path.Destination);
        }
        else
        {
            // The first to march again have the goal that the army had before everybody stayed.
            ShowGoal();
        }

        // The swords at the places are about those who march.
        _world.QueueRedraw();
        RefreshStatus();
    }

    private void SelectNextArmy()
    {
        List<Army> armies = [.. _session.HumanArmies];
        if (_isWatching || armies.Count == 0)
        {
            return;
        }

        // Without a selected army the search gives -1, so the first one comes next.
        Army next = armies[(armies.FindIndex(army => army.Id == Selected?.Id) + 1) % armies.Count];
        ShowArmy(next);
    }

    /// <summary>Opens one place of the player after another, wherever their armies are.</summary>
    private void ShowNextPlace()
    {
        if (_isWatching)
        {
            return;
        }

        List<Site> places = [.. _session.HumanPlaces];
        if (places.Count == 0)
        {
            Say("You do not own any place.");
            return;
        }

        Site next = places[(places.FindIndex(site => site.Id == _place) + 1) % places.Count];
        _place = next.Id;
        _world.Focus(next.Position);
        RefreshStatus();
    }

    private void AskWhoShouldLead()
    {
        if (_isWatching)
        {
            return;
        }

        LordRules rules = _session.Content.Rules.Lord;
        _dialog.Ask(
            "Choose a lord",
            $"A lord learns {rules.Experience / 100}% faster than other champions and needs nothing. The other squads in their army need {rules.Relief / 100}% less.",
            Nothing,
            [[.. _session.View.ChampionsOf(_session.HumanPlayer).Select(Offer)]],
            ("Back", Nothing));

        Choice Offer(Squad champion)
        {
            UnitDef unit = _session.Content.Units[champion.Unit];
            int others = _session.HumanArmies.Single(army => army.Squads.Contains(champion)).Squads.Count - 1;
            string skills = SkillText.Listed(_session.View, [champion]);
            return new Choice(
                $"{NameOf(champion)}, level {champion.Level}\nwith {others} other {(others == 1 ? "squad" : "squads")}{(skills.Length > 0 ? $"\n{skills}" : string.Empty)}",
                () => Promote(champion),
                Explain(champion, _session.HumanPlayer, skills: SkillText.About(_session.View, champion)),
                PersonOf(unit, _session.HumanPlayer, champion.Kit, champion.Faith));
        }
    }

    private void Promote(Squad champion)
    {
        CommandResult result = _session.Execute(new PromoteLord(champion.Id));
        Say(result.IsDone ? $"{NameOf(champion)} is your lord now." : Text(result.Refusal!));
        RefreshWorld();
        SeeWhatHappened();
    }

    private void AskWhomToRecruit()
    {
        if (Place is not { } place || _isWatching)
        {
            return;
        }

        RecruitChoices recruits = RecruitsFor(place, AskWhomToRecruit);
        (string title, string text) = AboutRecruitsOf(place, recruits);
        _dialog.Ask(
            title,
            text,
            Nothing,
            WindowOf(recruits),
            [
                .. recruits.Races.Where(race => !race.IsShown).Select(race => (race.Name, race.Show)),
                .. recruits.Elites is { } elites ? [(elites.AreShown ? RecruitChoices.AllOthers : RecruitChoices.EliteSquads, elites.Flip)] : Array.Empty<(string, Action)>(),
                ("Back", Nothing),
            ]);
        _dialog.AnswerSideBySide();

        // Enter recruits, and that is not one of these answers.
        _dialog.AnswerByEnter(AskWhomToRecruit);
    }

    /// <summary>Everyone whom the player can recruit at a place of theirs one day, with the price, or with what is missing now.</summary>
    /// <param name="show">Shows the choices again, once the player has chosen another race.</param>
    private RecruitChoices RecruitsFor(Site place, Action show)
    {
        PlayerView campaign = _session.View;
        int gold = campaign.State.Players[_session.HumanPlayer].Gold;
        int left = campaign.RecruitsLeftAt(place);
        FactionDef people = campaign.PeopleOf(place);
        string shown = _race is { } last && people.Races.Contains(last) ? last : people.LeadingRace;
        IReadOnlyList<UnitDef> everyone = campaign.RecruitsAt(place);
        UnitDef[] offered = [.. everyone.Where(unit => unit.Race is null || unit.Race == shown)];
        bool hasBoth = offered.DistinctBy(unit => unit.Elite).Count() > 1;
        if (hasBoth)
        {
            offered = Array.FindAll(offered, unit => unit.Elite == _showsElites);
        }

        if (offered.Length == 0)
        {
            // Without a reason these are people of the player's own who only have nobody to offer, as a pack can have it.
            string? why = FollowerText.WhyNobodyJoins(_session.Content, people, campaign.State.Players[_session.HumanPlayer].Faction);
            return why is null ? new RecruitChoices(Text("refusal.hostile"), string.Empty, [], [], []) : new RecruitChoices($"{why} {FollowerText.StillGoodFor}", why, [], [], []);
        }

        return new RecruitChoices(
            left > 0 ? $"Left to recruit this turn: {left}." : DeedText.WhyNoRecruits(place),
            "How many squads you can still recruit here this turn.\nEach takes one follower. Magical creatures take none.\n"
                + "They join the army here if it has room, or form a new one.",
            [.. offered.Where(unit => unit.Role != UnitRole.Champion).GroupBy(unit => unit.Role).OrderBy(role => role.Key).Select(role => role.Select(Offer).ToList())],
            [.. offered.Where(unit => unit.Role == UnitRole.Champion).Select(Offer)],
            [.. people.Races.Distinct().Where(race => everyone.Any(unit => unit.Race == race)).Select(race => ($"{_session.Content.Races[race].Adjective} troops", race == shown, (Action)(() => Show(race))))],
            hasBoth ? (_showsElites, FlipElites) : null);

        void Show(string race)
        {
            _race = race;
            show();
        }

        void FlipElites()
        {
            _showsElites = !_showsElites;
            show();
        }

        RecruitOffer Offer(UnitDef unit)
        {
            Choice card = CardOf(unit);
            return new RecruitOffer(unit, card, () => SheetOf(place, unit, card));
        }

        Choice CardOf(UnitDef unit)
        {
            (int price, int level) = (campaign.PriceAt(place, unit), campaign.LevelOfRecruits(place, unit));
            string title = TitleOf(place, unit);
            string hint = $"{UnitText.Introduce(_session.Content, unit, title)}\n{HowToRecruit}";

            // Whoever has a title of their own has to say what they are, and the panel says what that is good for.
            string goodFor = title == unit.Name ? UnitText.GoodFor(_session.Content, unit) : unit.Name;
            string name = level > 1 ? $"{title}, level {level}" : title;
            Person person = PersonOf(unit, place.People?.Faith);
            if (!campaign.RecruitableTroops(place).Contains(unit))
            {
                // Whoever comes to a temple needs a town to have it, and that takes the last line. The panel says the rest.
                string missing = MissingFor(place, unit);
                return new Choice(missing.Contains('\n') ? $"{name}\n{missing}" : $"{name}\n{missing}\n{goodFor}", null, hint, person, ChoiceState.Locked);
            }

            int change = ChangeOnTheMarch(campaign.NetIncomeOnTheMarch(place, unit));
            return left == 0 ? new Choice($"{name}\nnext turn: {price} gold\n{goodFor}", null, hint, person)
                : !CampaignView.HasFollowerFor(place, unit) ? new Choice($"{name}\nno followers: {price} gold\n{goodFor}", null, hint, person)
                : new Choice($"{name}\n{PriceAndUpkeep(price, change)}\n{goodFor}", price > gold ? null : () => Recruit(place, unit), hint, person, IsTooDear: price > gold);
        }
    }

    /// <summary>What someone looks like in the colour of the player.</summary>
    /// <param name="faith">Theirs, or null if it is that of the player.</param>
    private Person PersonOf(UnitDef unit, string? faith) => PersonOf(unit, _session.HumanPlayer, faith: faith);

    /// <param name="kit">What it carries instead of the usual things, or null.</param>
    /// <param name="faith">Theirs, or null if it is that of the owner.</param>
    /// <param name="then">What the pictures of a pack show it with, if that is not the same.</param>
    /// <param name="isLord">Whether it leads the owner. A pack can have pictures only for lords.</param>
    private Person PersonOf(UnitDef unit, int owner, Kit? kit = null, string? faith = null, Kit? then = null, bool isLord = false)
    {
        Color side = _session.ColorOf(owner);
        FactionDef? faction = _session.FactionOf(owner);
        return new Person(_session.Content.LookOf(unit, faction, kit, faith), side, _stills.Of(_session.Content.PicturesOf(unit, faction, then ?? kit, isLord), side));
    }

    private void Recruit(Site place, UnitDef unit)
    {
        CommandResult result = _session.Execute(new RecruitSquad(place.Id, unit.Id));
        SquadRecruited? recruited = result.Events.OfType<SquadRecruited>().SingleOrDefault();
        if (recruited is not null)
        {
            Selected = _session.View.FindArmy(recruited.Army);
        }

        Say(recruited is not null ? ThemeText.And($"New at {place.Name}: {TitleOf(place, unit)}.{OwnSkillOf(recruited.Squad)}", ThemeText.OfRecruit(_session.View, place, unit)) : Text(result.Refusal!));
        RefreshStatus();
        SeeWhatHappened();
    }

    /// <summary>
    /// What the player can do with the followers of a place of theirs: send some of them elsewhere, let a guard join the army
    /// there, and decide whether followers with nothing to do go anywhere by themselves.
    /// </summary>
    private void AskAboutFollowers()
    {
        if (Place is not { } place || _isWatching)
        {
            return;
        }

        // The orders stay below the guards, so that they can be seen even when the guards have to be scrolled.
        FollowerChoices followers = FollowersFor(place, AskAboutFollowers);
        CheckButton byThemselves = Widgets.Switch(FollowerText.Switch, FollowerText.AboutSwitch, followers.Flip);
        byThemselves.ButtonPressed = followers.GoByThemselves;
        byThemselves.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        _dialog.Ask(
            $"Followers: {place.Name}",
            followers.Text,
            Nothing,
            byThemselves,
            [followers.Guards],
            [],
            [
                .. followers.CanSend ? [("Send followers", () => AskWhereToSend(place, Math.Max(1, _session.View.IdleAt(place)), AskAboutFollowers))] : ((string, Action)[])[],
                ("Back", Nothing),
            ]);
    }

    /// <summary>How many followers and guards a place of the player has, and what the player can do with them there.</summary>
    /// <param name="show">Shows them again, once the player has decided whether followers go anywhere by themselves.</param>
    private FollowerChoices FollowersFor(Site place, Action show)
    {
        PlayerView campaign = _session.View;
        int player = _session.HumanPlayer;
        int gold = campaign.State.Players[player].Gold;
        bool isByHand = campaign.State.Players[player].DirectsFollowers;
        bool isHostile = campaign.AttitudeAt(place, player) == Attitude.Hostile;
        return new FollowerChoices(
            FollowerText.About(campaign, place),
            "How many squads stand guard here, and how many there is room for.\nEach of them is one follower.\n"
                + "A guard can join your army here instead of a recruit, for the same price.",
            place.Followers > 0 && !isHostile,
            [.. place.Guards.Select(Offer)],
            !isByHand,
            () => LeaveFollowersTo(!isByHand, show));

        Choice Offer(Squad guard)
        {
            UnitDef unit = _session.Content.Units[guard.Unit];
            int price = campaign.PriceOf(player, guard);
            int change = ChangeOnTheMarch(campaign.NetIncomeOnTheMarch(place, guard));
            string hint = Explain(guard, player, campaign.NeedsOf(player, guard)) + "\nCan join the army here instead of a recruit" + AboutUpkeep(change, campaign.NetIncomeOf(place, guard));
            string name = $"{NameOf(guard)}, level {guard.Level}";
            Person person = PersonOf(unit, player, guard.Kit, guard.Faith);
            return campaign.RecruitsLeftAt(place) == 0 ? new Choice($"{name}\njoins next turn: {price} gold", null, hint, person)
                : new Choice($"{name}\njoins the army: {PriceAndUpkeep(price, change)}", price > gold ? null : () => Enlist(place, guard), hint, person, IsTooDear: price > gold);
        }
    }

    /// <summary>As whom followers of one place can stand guard at a place of the player, or what is missing.</summary>
    /// <param name="fewest">How many go at least. Without room for so many nobody can.</param>
    /// <param name="followers">How many go, read once the player has chosen.</param>
    private IEnumerable<Choice> WaysToGuard(Site from, Site to, int fewest, Func<int> followers)
    {
        PlayerView campaign = _session.View;
        string missing = from.Followers < fewest ? "\nneeds a follower" : campaign.FreeRoomAt(to) < fewest ? $"\n{WhyNoRoomAt(to)}" : string.Empty;
        return campaign.GuardsOffered(from, to).Select(unit => new Choice(
            $"Stand guard as {campaign.TitleOfGuard(from, to, unit)}{missing}",
            missing.Length > 0 ? null : () => Send(from, to, followers(), unit.Id),
            EffectText.Describe(
                _session.Content, unit, campaign.LevelOfRecruits(to, unit), needs: default, owner: _session.FactionOf(_session.HumanPlayer),
                faith: campaign.PeopleOfGuard(from, to, unit)?.Faith, title: campaign.TitleOfGuard(from, to, unit)),
            PersonOf(unit, campaign.PeopleOfGuard(from, to, unit)?.Faith)));
    }

    /// <summary>Asks how many followers of a place go, and where to: places of the player first, then those of others, the closest first.</summary>
    /// <param name="followers">How many the question begins with.</param>
    /// <param name="back">Where the player came from.</param>
    private void AskWhereToSend(Site from, int followers, Action back)
    {
        PlayerView campaign = _session.View;
        int player = _session.HumanPlayer;
        int[] costs = Pathfinder.CostsFrom(campaign.Map, from.Position);
        (Site Site, int Cost)[] places = [.. campaign.State.Sites.Where(site => campaign.PlaceOf(site) is var place && (place.IsSettled || (place.Kind == PlaceKind.Hamlet && site.Owner == player)))
            .Select(site => (site, costs[campaign.Map.Grid.IndexOf(site.Position)])).Where(place => place.Item2 != Pathfinder.Unreachable).OrderBy(place => place.Item2)];
        SpinBox count = Widgets.NumberField(followers, 1, from.Followers);
        int idle = campaign.IdleAt(from);
        _dialog.Ask(
            $"Send followers from {from.Name}",
            $"Followers here: {from.Followers}. {(idle == 0 ? "Whoever goes leaves their work. " : idle < from.Followers ? $"The {idle} with nothing to do go first. " : string.Empty)}"
                + "At your own places they can live or stand guard. "
                + "At any other place they are lost to you, and help whoever holds it.",
            back,
            Widgets.Form(("How many", count)),
            [
                [.. places.Where(place => place.Site.Owner == player && ((place.Site != from && campaign.PlaceOf(place.Site).IsSettled) || campaign.GuardsOffered(from, place.Site).Count > 0)).Select(Offer)],
                [.. places.Where(place => place.Site.Owner != player).Select(Offer)],
            ],
            [],
            ("Back", back));

        Choice Offer((Site Site, int Cost) place)
        {
            Site to = place.Site;
            int turns = campaign.JourneyTurns(place.Cost);

            // Whoever cannot live there needs room to stand guard.
            bool isFull = to.Owner == player && (to == from || !campaign.PlaceOf(to).IsSettled) && campaign.FreeRoomAt(to) == 0;
            string when = $"{turns} {(turns == 1 ? "turn" : "turns")}";
            void AskHow() => AskHowToSend(from, to, Widgets.NumberIn(count), back);
            return to.Owner == player
                ? new Choice(
                    (to == from ? $"{to.Name}, as guards\n" : $"{to.Name}, {WhoseIs(to)}\n") + (isFull ? WhyNoRoomAt(to) : to == from ? $"ready in {when}" : $"{when} away"),
                    isFull ? null : AskHow)
                : new Choice($"{to.Name}, {WhoseIs(to)}\nlost to you, {when} away", AskHow, "Nobody sees them on the way, not even you.", Look: ChoiceState.NotNow, IsTooDear: true, KeepsLook: true);
        }
    }

    /// <summary>Followers who go to a place of the player can live there or stand guard. Those who go to others simply leave.</summary>
    /// <param name="back">Where the player came from before they were asked where to.</param>
    private void AskHowToSend(Site from, Site to, int followers, Action back)
    {
        PlayerView campaign = _session.View;
        string who = followers == 1 ? "1 follower" : $"{followers} followers";
        if (to.Owner != _session.HumanPlayer)
        {
            _dialog.Ask(
                $"Send away to {to.Name}",
                $"{who} of {from.Name} leave your side for good, and will help whoever holds {to.Name}.",
                AskAgain,
                ("Send them away", () => Send(from, to, followers, null)),
                ("Back", AskAgain));
            return;
        }

        _dialog.Ask(
            $"Send {who} to {to.Name}",
            $"Each follower who stands guard is one squad. There is room for {campaign.FreeRoomAt(to)} more.",
            AskAgain,
            [
                [
                    .. to == from || !campaign.PlaceOf(to).IsSettled ? [] : (Choice[])[new Choice("Live there", () => Send(from, to, followers, null), "They stay and work there until you send them on.", Look: ChoiceState.NotNow)],
                    .. WaysToGuard(from, to, followers, () => followers),
                ],
            ],
            ("Back", AskAgain));

        void AskAgain() => AskWhereToSend(from, followers, back);
    }

    private void Send(Site from, Site to, int followers, string? guard)
    {
        CommandResult result = _session.Execute(new SendFollowers(from.Id, to.Id, followers, guard));
        string what = guard is null ? to.Owner == _session.HumanPlayer ? $"to live at {to.Name}" : $"away to {to.Name}" : $"to guard {to.Name}";
        Say(result.Events.OfType<FollowersSent>().FirstOrDefault() is not { } sent ? Text(result.Refusal!)
            : to == from ? $"New guards at {to.Name}: {followers}, from turn {sent.Arrives} on."
            : $"{followers} of {from.Name} set out {what}. They arrive on turn {sent.Arrives}.");
        RefreshStatus();
        _world.QueueRedraw();
        SeeWhatHappened();
    }

    private void Enlist(Site place, Squad guard)
    {
        CommandResult result = _session.Execute(new EnlistGuard(place.Id, guard.Id));
        if (result.IsDone)
        {
            Selected = _session.View.FindArmy(result.Events.OfType<GuardEnlisted>().Single().Army);
        }

        Say(result.IsDone ? $"A guard of {place.Name} has joined the army: {NameOf(guard)}." : Text(result.Refusal!));
        RefreshStatus();
        SeeWhatHappened();
    }

    /// <summary>
    /// Whom the player can hire from the mercenaries who stay at a place of theirs, and what a merchant there offers. They take
    /// no follower and are no recruits of the place.
    /// </summary>
    private void AskAboutTravellers()
    {
        if (Place is { } place && !_isWatching)
        {
            DealWith(MeetingAt(place));
        }
    }

    private void DealWith(Meeting meeting)
    {
        const int LettersOnWares = 32;
        PlayerView campaign = _session.View;
        int player = _session.HumanPlayer;
        int gold = campaign.State.Players[player].Gold;
        int deal = campaign.State.Players[player].TradeDeal;
        TravellerRules rules = _session.Content.Rules.Travellers;
        Squad[] mercenaries = [.. meeting.Mercenaries];
        Traveller[] merchants = [.. meeting.Merchants];
        List<Choice> wares = [.. merchants.Select(merchant => merchant.Artifact).OfType<string>().Select(id => _session.Content.Artifacts[id]).Select(Sell)];
        if (merchants.Length > 0)
        {
            wares.Add(deal > 0
                ? new Choice($"Better trade\nfor {deal} more {(deal == 1 ? "turn" : "turns")}", null, "You trade at better prices already.", Look: ChoiceState.NotNow)
                : new Choice(
                    $"Better trade for {rules.TradeTurns} turns\n{rules.TradePrice} gold, {Change(campaign.NetIncomeWithDeal(player))} per turn\nYour goods bring more gold",
                    rules.TradePrice > gold ? null : () => BuyTrade(meeting),
                    $"Whatever goods are left over bring more gold, and what is missing costs less: the first {rules.Trade.SurplusStep} left over and the first {rules.Trade.ShortageStep} missing are worth a gold piece each. Food is always worth {rules.Trade.FoodPrice / 100}% of that.",
                    Look: ChoiceState.NotNow,
                    IsTooDear: rules.TradePrice > gold));
        }

        _dialog.Ask(
            meeting.Title,
            $"You have {EffectText.Gold(gold)} gold. " + string.Join(' ', EffectText.Travellers(_session.Content, meeting.Travellers))
                + (meeting.About.Length > 0 ? $" {meeting.About}" : string.Empty),
            Nothing,
            [.. ((Choice[][])[[.. mercenaries.Select(Hire)], [.. wares], [.. SetsForSale(meeting)]]).Where(column => column.Length > 0)],
            ("Back", Nothing));

        Choice Hire(Squad squad)
        {
            UnitDef unit = _session.Content.Units[squad.Unit];
            (int onTheMarch, int now) = meeting.Income(squad);
            (int price, int change) = (campaign.WorthOf(squad), ChangeOnTheMarch(onTheMarch));
            return new Choice(
                $"{NameOf(squad)}, level {squad.Level}\n{PriceAndUpkeep(price, change)}\n{UnitText.GoodForInLines(_session.Content, unit)}",
                price > gold ? null : () => HireMercenary(meeting, squad),
                ThemeText.Below(
                    Explain(squad, player, campaign.NeedsOf(player, squad)) + $"\nTakes no follower. {meeting.Joins.Squad}" + AboutUpkeep(change, now),
                    ThemeText.OfMercenary(campaign, squad),
                    _dialog.IsCrowded),
                PersonOf(unit, player, squad.Kit, squad.Faith),
                IsTooDear: price > gold);
        }

        Choice Sell(ArtifactDef artifact) =>
            new($"{artifact.Name}\n{artifact.Price} gold\n{Capitalized(Widgets.Wrapped(EffectText.EffectOf(artifact), LettersOnWares))}{(meeting.NoBearer.Length > 0 ? $"\n{meeting.NoBearer}" : string.Empty)}",
                artifact.Price > gold || meeting.NoBearer.Length > 0 ? null : () => BuyArtifact(meeting, artifact), $"{EffectText.Describe(artifact)}\n{meeting.Joins.Artifact}", Look: ChoiceState.NotNow, IsTooDear: artifact.Price > gold);
    }

    private void HireMercenary(Meeting meeting, Squad squad)
    {
        CommandResult result = _session.Execute(meeting.Hire(squad));
        if (result.IsDone)
        {
            Selected = _session.View.FindArmy(result.Events.OfType<MercenaryHired>().Single().Army);
        }

        Say(result.IsDone ? ThemeText.And($"Hired: {NameOf(squad)}.", ThemeText.OfMercenary(_session.View, squad)) : Text(result.Refusal!));
        RefreshStatus();
        SeeWhatHappened(meeting.Again);
    }

    private void BuyArtifact(Meeting meeting, ArtifactDef artifact)
    {
        CommandResult result = _session.Execute(meeting.BuyArtifact(artifact));
        Say(!result.IsDone ? Text(result.Refusal!)
            : result.Events.OfType<ArtifactTaken>().Any() ? $"Bought: {artifact.Name}. A champion of the army here carries it now."
            : $"Bought: {artifact.Name}. It waits here until a champion of yours comes.");
        RefreshStatus();
        SeeWhatHappened(meeting.Again);
    }

    private void BuyTrade(Meeting meeting)
    {
        CommandResult result = _session.Execute(meeting.BuyTrade);
        Say(result.Events.OfType<TradeImproved>().FirstOrDefault() is { } improved ? $"You trade at better prices for {improved.Turns} turns." : Text(result.Refusal!));
        RefreshStatus();
        SeeWhatHappened(meeting.Again);
    }

    /// <param name="show">Shows the followers again.</param>
    private void LeaveFollowersTo(bool isByHand, Action show)
    {
        CommandResult result = _session.Execute(new DirectFollowers(isByHand));
        Say(!result.IsDone ? Text(result.Refusal!)
            : isByHand ? "From now on, followers in all your places wait until you send them. Whoever works goes on." : "Followers in all your places find work and go on guard by themselves again.");
        RefreshStatus();
        show();
    }

    /// <summary>Sends so many followers to work in a district of a town, or lets them go by themselves without a number.</summary>
    private void AssignWork(Site town, string district, int? workers)
    {
        CommandResult result = _session.Execute(new AssignWorkers(town.Id, district, workers));
        Say(result.IsDone ? string.Empty : Text(result.Refusal!));
        RefreshStatus();
    }

    /// <summary>Shows the inside of the chosen town, where the player builds.</summary>
    private void EnterTown()
    {
        if (Place is not { } town || _isWatching || _session.IsOver)
        {
            return;
        }

        HideWorld();
        _townScreen.Show(town);
        RefreshMenuButton();
        Say(string.Empty);
    }

    private void LeaveTown()
    {
        _townScreen.Hide();
        ShowWorld();
        Say(string.Empty);
        RefreshStatus();
    }

    private void ShowNextTown()
    {
        List<Site> towns = [.. _session.HumanPlaces.Where(site => _session.View.BuildingsFor(site).Count > 0)];
        Site next = towns[(towns.FindIndex(site => site.Id == _place) + 1) % towns.Count];
        _place = next.Id;
        _world.Focus(next.Position);
        _townScreen.Show(next);
    }

    /// <summary>How much more or less gold the player would have every turn than now, like "-6".</summary>
    private string Change(int income) => Signed(income - _session.View.NetIncomeOf(_session.HumanPlayer));

    private static string Signed(int amount) => $"{amount:+0;-0;0}";

    private void Build(Site place, BuildingDef building)
    {
        CommandResult result = _session.Execute(new ConstructBuilding(place.Id, building.Id));
        Say(result.IsDone ? $"{place.Name} builds: {building.Name}, {ConstructionText.Left(building.Turns)}." : Text(result.Refusal!));
        RefreshStatus();
        SeeWhatHappened();
    }

    private void Grow(Site place)
    {
        CommandResult result = _session.Execute(new GrowSettlement(place.Id));
        Say(result.IsDone ? $"{place.Name} begins to grow, {ConstructionText.Left(_session.View.PlaceOf(place).Grows!.Turns)}." : Text(result.Refusal!));
        RefreshStatus();
        SeeWhatHappened();
    }

    /// <summary>Nobody loses gold by a click that they did not mean, so the game asks first.</summary>
    private void AskToCallOff(Site place, Construction work)
    {
        string name = ConstructionText.NameOf(_session.View, place, work);
        _dialog.Ask($"Call off: {name}?", $"It has {ConstructionText.Left(_session.View.TurnsLeft(work))}. {ConstructionText.Refund(_session.View, work)}", Nothing, ("Go on building", Nothing), ("Call it off", () =>
        {
            CommandResult result = _session.Execute(new CallOffBuilding(place.Id, work.Building));
            Say(result.IsDone ? $"{place.Name} no longer builds: {name}." : Text(result.Refusal!));
            RefreshStatus();
        }));
    }

    private void KeepEveryone(Site place, bool everyone)
    {
        CommandResult result = _session.Execute(new KeepFollowers(place.Id, everyone));
        Say(result.IsDone ? string.Empty : Text(result.Refusal!));
        RefreshStatus();
    }

    private string DescribePlan(List<Squad> marching, GridPoint tile)
    {
        if (_world.Plan is not { } plan)
        {
            return Text(_session.View.ArmyAt(tile) is { Castle: not null } riders && riders.Owner == _session.HumanPlayer ? "refusal.riders" : "refusal.no-path");
        }

        PlayerView view = _session.View;
        string time = plan.ReachableSteps == plan.Steps ? "Reachable this turn." : "Takes more than one turn. The army marches on by itself when you end your turn.";
        return !view.IsExplored(tile) ? $"{time} Nobody has seen this land yet, so the way may turn out longer."
            : plan.EndsAtGate ? plan.Steps == 0 ? CastleText.AtGate(view, view.SiteAt(tile)!) : $"{time} {CastleText.AtGate(view, view.SiteAt(tile)!)}"
            : plan.EndsInBattle ? $"{time} {CompareStrength(marching, view.DefendersAt(tile))}"
                + (view.IsInSight(tile) ? string.Empty : $" That was on turn {view.SeenOn(view.SiteAt(tile)!)}.")
            : view.ArmyAt(tile) is null ? time
            : $"{time} The armies join. Right-click again to go.";
    }

    private string CompareStrength(List<Squad> ours, List<Squad> theirs) =>
        $"Your strength {_session.View.StrengthOf(ours)}, theirs {_session.View.StrengthOf(theirs)}.";

    /// <param name="isSure">Whether the player has agreed already to what somebody loses who marches.</param>
    private void Travel(Army army, GridPoint tile, bool isSure = false)
    {
        if (StandsAtGate(army, tile))
        {
            AskToBesiege(army, tile);
            return;
        }

        if (!isSure && (AsksAboutStudies(() => Travel(army, tile, isSure: true)) || AsksAboutSiege(army, tile, () => Travel(army, tile, isSure: true))))
        {
            return;
        }

        CommandResult result = _session.Execute(new MoveArmy(army.Id, tile, [.. Marching.Select(squad => squad.Id)]));
        _world.Plan = null;
        _goals.Remove(army.Id);
        if (result.Refusal == TooFar && _staying.Count == 0)
        {
            // It has marched as far as it can, and goes on when the turn ends.
            SetGoal(army.Id, tile);
            ShowGoal();
        }

        if (!result.IsDone)
        {
            Say(Text(result.Refusal!));
            return;
        }

        FollowSelected(result);
        _world.ShowMarch(result.Events);
        _world.Follow(Selected!.Position);
        _place = _session.View.SiteAt(Selected.Position)?.Id ?? _place;
        string stop = result.Events.OfType<ArmyHalted>().SingleOrDefault() is { } halted ? Explain(halted)
            : _session.View.PlanTravel(Selected, tile) is null && Selected.Position != tile ? Text("refusal.no-path")
            : string.Empty;
        if (stop.Length == 0 && _session.View.State.Pending is null && Selected.Position != tile && !IsAtGate(Selected, tile))
        {
            SetGoal(Selected.Id, tile);
            ShowGoal();
        }

        Say(string.Join(' ', [.. BattleNews.Taken(_session, result.Events), .. DescribeFinds(result), .. result.Events.Select(Rumour).OfType<string>(), stop]));
        if (_session.View.State.Pending is { } battle)
        {
            WhenArrived(() => OfferBattle(battle));
        }
        else
        {
            bool isNew = result.Events.OfType<SiteTaken>().Any(taken => taken.To == _session.HumanPlayer && taken.Site == _session.View.SiteAt(tile)?.Id);
            SeeWhatHappened(() => HearThanks(result, () => AskAboutSpoils(result, () => Visit(tile, isNew))));
        }
    }

    /// <summary>
    /// The selected army has come to a place, if it got that far. Whoever can be dealt with there opens their window at once.
    /// Everywhere else the map says for a while what can be done, because nothing happens by itself.
    /// </summary>
    /// <param name="isNew">Whether the player owns the place since this moment.</param>
    private void Visit(GridPoint tile, bool isNew)
    {
        PlayerView view = _session.View;
        if (Selected is { } besieger && StandsAtGate(besieger, tile))
        {
            WhenArrived(() => AskToBesiege(besieger, tile));
            return;
        }

        if (Selected is { } army && HasMet(army, tile))
        {
            Meet(army, isFollowed: true);
            return;
        }

        if (Selected?.Position != tile || view.SiteAt(tile) is not { } place)
        {
            return;
        }

        bool isOurs = place.Owner == _session.HumanPlayer;
        string left = view.PlaceOf(place).Kind == PlaceKind.Lair ? ThemeText.OnPlate(ThemeText.At(view.Content, place), isCrowded: false) : string.Empty;
        _world.Welcome(tile, isNew && isOurs ? $"{place.Name} is yours" : "Your army has arrived", left.Length > 0 ? left : isOurs ? WhatToDoAt(place, Selected) : "Nobody is here");
        if (isOurs && view.TravellersAt(place).Count > 0)
        {
            _place = place.Id;
            WhenArrived(AskAboutTravellers);
        }
    }

    /// <summary>What a place of the player has to offer in this turn, in a few words.</summary>
    private string WhatToDoAt(Site place, Army army)
    {
        (bool IsPossible, string Name)[] orders = [(CanBuildAt(place), "build"), (CanRecruitAt(place), "recruit")];
        string can = string.Join(" and ", orders.Where(order => order.IsPossible).Select(order => order.Name));
        bool isHurt = army.Squads.Exists(squad => squad.FigureHealth.Sum() < FullHealth(_session.Content.Units[squad.Unit], squad.Level));
        string[] offers =
        [
            can.Length > 0 ? $"You can {can} here" : string.Empty,
            AboutSmiths(place),
            AboutHealers(place),
            isHurt && _session.View.PlaceOf(place).Healing > 0 ? "Your wounded heal faster here" : string.Empty,
        ];
        return string.Join('\n', offers.Where(offer => offer.Length > 0).DefaultIfEmpty("Nothing else to do here in this turn"));
    }

    private bool CanBuildAt(Site site) =>
        _session.View.OffersAt(site).Any(building => building.Price <= _session.View.State.Players[_session.HumanPlayer].Gold);

    /// <param name="who">Who of them counts. Everybody without it.</param>
    private bool CanRecruitAt(Site site, Func<UnitDef, bool>? who = null)
    {
        PlayerView view = _session.View;
        return view.RecruitsLeftAt(site) > 0
            && view.TroopsReadyAt(site).Any(unit => (who is null || who(unit)) && view.PriceAt(site, unit) <= view.State.Players[_session.HumanPlayer].Gold);
    }

    private IEnumerable<string> DescribeFinds(CommandResult result) =>
        result.Events.OfType<ArtifactTaken>().Where(taken => taken.Player == _session.HumanPlayer)
            .Select(taken => $"You find an artifact. {EffectText.Describe(_session.Content.Artifacts[taken.Artifact])}.")
            .Concat(RewardsIn(result).Select(reward => CastleText.Thanks(_session.View, reward)));

    /// <summary>Those who carried out an order stay selected, whichever army they belong to now.</summary>
    private void FollowSelected(CommandResult result)
    {
        int? followed = Selected?.Id;
        foreach (CampaignEvent happened in result.Events)
        {
            followed = happened switch
            {
                ArmySplit split when split.Army == followed => split.Part,
                ArmiesMerged merged when merged.Army == followed => merged.Into,
                _ => followed,
            };
        }

        if (followed is { } id && _session.View.FindArmy(id) is { } army)
        {
            Selected = army;
        }
    }

    private void OfferBattle(PendingBattle battle)
    {
        PlayerView campaign = _session.View;
        Army attacker = campaign.FindArmy(battle.AttackingArmy)!;
        bool isOurAttack = attacker.Owner == _session.HumanPlayer;
        _fighters = SidesOf(battle);
        _paid = campaign.SiteAt(battle.Target) is { } place && place.Owner == _session.HumanPlayer ? BattleNews.Brings(campaign, place) : string.Empty;

        // The panel at the lower left is about the place of the battle, and never about another one.
        _place = campaign.SiteAt(battle.Target)?.Id;
        RefreshStatus();
        _sounds.Play(SoundCue.Battle);
        string warning = isOurAttack ? GuardText.Warning(campaign, campaign.DefendersAt(battle.Target), campaign.OwnerAt(battle.Target), campaign.SiteAt(battle.Target))
            : GuardText.Warning(campaign, attacker.Squads, attacker.Owner);
        string seen = SeenOf(battle);
        const string Automatic = "The computer leads, by the same rules.";
        string wayOut = WayOut(isOurAttack ? Battle.Attacker : Battle.Defender);
        Label ways = Words($"Automatic: {char.ToLowerInvariant(Automatic[0])}{Automatic[1..]}\n{wayOut}");

        // Who fights matters every time, and the explanation only the first time.
        _dialog.Ask(
            TitleOf(attacker.Owner, campaign.SiteAt(battle.Target)),
            string.Empty,
            null,
            Above(
            [
                new ForecastLabel(ExpectationOf(battle)),
                .. Array.Exists(_fighters, side => side.HasReserve) ? [Words(SlotText.Rule(campaign.SlotsAt(battle.Target)!.Value))] : (Control[])[],
                .. _fighters.Select(side => side.Show()),
                .. seen.Length > 0 && !_dialog.IsCrowded ? (Control[])[Words(seen)] : [],
                .. warning.Length > 0 ? (Control[])[Words(warning)] : [],
                ways,

                // With the largest text it is the first thing that has to scroll.
                .. seen.Length > 0 && _dialog.IsCrowded ? (Control[])[Words(seen)] : [],
            ]),
            ("Fight", () => BeginBattle(isOurAttack ? Battle.Attacker : Battle.Defender, (attacker.Owner, campaign.OwnerAt(battle.Target)))),
            ("Automatic", () => ShowResult(_session.Execute(new FightAutomatically()))));
        _dialog.AnswerSideBySide(areAlike: true);
        _dialog.SpareFirst(ways, wayOut.Replace(". ", ".\n", StringComparison.Ordinal), Automatic);
        KeepInView(battle.Target, isAlone: true);
    }

    /// <summary>Whether the player can order a retreat in the battle that waits, and what becomes of whoever follows it.</summary>
    private string WayOut(int side) => !_session.View.CanFlee(side) ? NoWayOut
        : side == Battle.Attacker ? "If you retreat, your army stays where it is."
        : $"If you retreat, your army moves one tile away.{(HasGuards(side) ? $" {GuardsAreLost}" : string.Empty)}";

    /// <summary>Whether somebody fights for the player there who never leaves the place.</summary>
    private bool HasGuards(int side) => side == Battle.Defender && _session.View.SiteAt(_session.View.State.Pending!.Target) is { } place && place.Defenders().Count > 0;

    /// <summary>First the side of the player.</summary>
    private Fighters[] SidesOf(PendingBattle battle)
    {
        Army attacker = _session.View.FindArmy(battle.AttackingArmy)!;
        List<Squad> defenders = _session.View.DefendersAt(battle.Target);
        int defender = _session.View.OwnerAt(battle.Target);
        Site? place = _session.View.SiteAt(battle.Target);
        return attacker.Owner == _session.HumanPlayer
            ? [FightersOf("Your side", attacker.Squads, attacker.Owner), FightersOf(NameOfDefender(battle.Target), defenders, defender, place)]
            : [FightersOf("Your side", defenders, defender, place), FightersOf(ThemeText.NameOf(_session, attacker), attacker.Squads, attacker.Owner)];
    }

    /// <param name="at">The place that they defend, if there is one.</param>
    private Fighters FightersOf(string name, List<Squad> squads, int owner, Site? at = null)
    {
        return new(name, _session.View.StrengthOf(squads), [.. squads.Select(FighterOf)], _session.View.SlotsAt(_session.View.State.Pending!.Target));

        Fighter FighterOf(Squad squad)
        {
            // Whoever leads, whatever gives mana and whoever carries an artifact can be another one after the battle.
            UnitDef unit = _session.Content.Units[squad.Unit];
            int fullMana = _session.View.FullMana(owner, squad);
            bool isLord = IsLord(squad, owner);
            string[] artifacts = [.. _session.View.ArtifactsOf([squad]).Select(artifact => artifact.Name)];
            string skills = SkillText.About(_session.View, squad);
            return new Fighter(SquadLeft.Of(squad), now => (
                StateOf(unit, now, owner, fullMana, isLord, squad.Kit, squad.Faith),
                Explain(squad, owner, now: Describe(unit, now, owner, isLord), skills: skills, level: now.Level, at: at)
                    + (artifacts.Length == 0 ? string.Empty : $"\n{(now.Figures == 0 ? "Carried" : "Carries")}: {string.Join(", ", artifacts)}")));
        }
    }

    /// <summary>What a squad can do, what it carries, and what the culture and races of its side change about it.</summary>
    /// <param name="owner">Whom it fights for, or would fight for.</param>
    /// <param name="needs">Goods that it needs every turn, if they matter here.</param>
    /// <param name="now">See <see cref="EffectText.Describe(GameContent, UnitDef, int, Goods, string, FactionDef?, string, Kit?, string?, string?)"/>.</param>
    /// <param name="skills">See <see cref="SkillText.About"/>.</param>
    /// <param name="level">If it has another one now.</param>
    /// <param name="at">The place that it defends, if there is one.</param>
    private string Explain(Squad squad, int owner, Goods needs = default, string now = "", string skills = "", int? level = null, Site? at = null) => EffectText.Describe(
        _session.Content, _session.Content.Units[squad.Unit], level ?? squad.Level, needs, now, _session.FactionOf(owner), skills, squad.Kit, squad.Faith, _session.View.TitleOf(squad, owner, at));

    private static ScrollContainer Above(IEnumerable<Control> parts)
    {
        VBoxContainer column = new();
        foreach (Control part in parts)
        {
            column.AddChild(part);
        }

        return Widgets.Scroll(column);
    }

    private void BeginBattle(int side, (int Attacker, int Defender) owners)
    {
        GridPoint place = _session.View.State.Pending!.Target;
        PlayerView view = _session.View;
        _fighters = SidesOf(view.State.Pending);
        _battleView = new BattleView
        {
            Session = _session,
            Owners = owners,
            FreeArea = AreaBetweenBars,
            SeenArea = () => AreaBetweenBars() with { End = new Vector2(_topBar.Size.X, _battleBar.Position.Y) },
            IsEnemyAtTheRight = FieldTurn.IsAtTheRight(WayToEnemy()),
            LandAround = LandAround,
            Place = view.SiteAt(place) is { } site ? view.PlaceOf(site).Appearance : null,
            Houses = view.SiteAt(place) is { } attacked ? _session.Content.StyleOf(attacked).Building : default,
            Known = SquadsAt(view.State.Pending!),
            Titles = TitlesAt(view.State.Pending!),
        };
        _battleView.Begin(_session.CreatePendingBattle(), side);
        _battleView.Finished += () => Callable.From(EndBattle).CallDeferred();
        _battleView.PauseChanged += RefreshBattleBar;
        _battleView.Heard = (cue, at) => _sounds.Play(cue, at);
        _battleView.Told = words => Say(words ?? BattleHint);
        AddChild(_battleView);
        HideWorld();
        ShowStores(false);
        _chooseLord.Hide();
        _battleBar.Show();
        _automatic.ButtonPressed = false;
        _retreat.Disabled = !_session.View.CanFlee(side);
        string[] warnings = [HasGuards(side) ? GuardsAreLost : string.Empty, _battleView.Battle.Waiting(side).Count > 0 ? SlotText.WhenAllRetreat : string.Empty];
        _retreat.TooltipText = _retreat.Disabled ? NoWayOut : string.Join('\n', warnings.Where(warning => warning.Length > 0));
        RefreshBattleBar();
        Say(BattleHint);

        GridPoint WayToEnemy()
        {
            GridPoint attacker = view.FindArmy(view.State.Pending!.AttackingArmy)!.Position;
            return side == Battle.Attacker ? view.Map.Grid.Delta(attacker, place) : view.Map.Grid.Delta(place, attacker);
        }

        Land LandAround(int x, int y)
        {
            GridPoint tile = view.Map.Grid.Wrap(new GridPoint(place.X + x, place.Y + y));
            TerrainDef terrain = view.Map.TerrainAt(tile);
            (Color color, LandTint? tint) = _session.Land.Of(terrain, tile);
            return new Land(color, terrain.Shape, LandPainter.HashOf(tile.X, tile.Y), IsUnknown: terrain == PlayerView.Unexplored, Tint: tint);
        }
    }

    /// <summary>What there was of a squad before the battle, and what its card shows.</summary>
    private Fighter FighterOf(SquadLeft left) => _fighters.SelectMany(side => side.Squads).First(fighter => fighter.Before.Squad == left.Squad);

    /// <summary>
    /// The cards of both sides stand in the corners at the lower edge, with the orders and the actions of the selected squads
    /// between them. Where there is no room beside the orders, they stand above them.
    /// </summary>
    private void PlaceCards(BattleView view)
    {
        _ourCards.Refresh(view);
        _theirCards.Refresh(view);
        _ourReserve.Refresh(view);
        _theirReserve.Refresh(view);
        view.OnCard = _ourCards.Hovered ?? _theirCards.Hovered;
        view.OnAbility = _actions.HoveredAbility;
        Vector2 screen = GetViewport().GetVisibleRect().Size;
        float beside = (screen.X - _orders.GetCombinedMinimumSize().X) / 2 - 24;
        bool isBeside = CardLayout.FitsBeside(beside);
        float least = ActionBar.LeastHeight + (isBeside ? _battleBar.Size.Y - (2 * CardLayout.Margin) : -2 * CardLayout.Gap);
        float width = isBeside ? beside - (2 * CardLayout.Margin) : ((screen.X - _actions.WidestIn(view)) / 2) - (3 * CardLayout.Gap);
        CardLayout ours = CardLayout.For(_ourCards.Count, width - _ourCards.RoomForBar, least, screen.Y, isBeside);
        CardLayout theirs = CardLayout.For(_theirCards.Count, width - _theirCards.RoomForBar, least, screen.Y, isBeside);

        // Where one side needs more height, the other one can use it too.
        least = Math.Max(least, Math.Max(ours.Height, theirs.Height));
        (ours, theirs) = (CardLayout.For(_ourCards.Count, width - _ourCards.RoomForBar, least, screen.Y, isBeside), CardLayout.For(_theirCards.Count, width - _theirCards.RoomForBar, least, screen.Y, isBeside));
        float high = Math.Max(least, Math.Max(ours.Height, theirs.Height)) + (2 * (isBeside ? CardLayout.Margin : CardLayout.Gap));
        float above = Math.Max(_ourReserve.Height, _theirReserve.Height);
        if (isBeside)
        {
            _ourCards.Place(ours, new Rect2(0, screen.Y - high, beside, high), hasFrame: true);
            _theirCards.Place(theirs, new Rect2(screen.X - beside, screen.Y - high, beside, high), hasFrame: true);
            (_battleBar.OffsetLeft, _battleBar.OffsetRight) = (_ourCards.Size.X, -_theirCards.Size.X);
            _actions.Place(_battleBar, aside: 0);
            _ourReserve.Place(new Rect2(0, 0, beside, screen.Y - high));
            _theirReserve.Place(new Rect2(screen.X - beside, 0, beside, screen.Y - high));
            _cardsAbove = high + above - _battleBar.Size.Y;
            return;
        }

        (_battleBar.OffsetLeft, _battleBar.OffsetRight) = (0, 0);
        _actions.Place(_battleBar, width);
        float top = _battleBar.Position.Y - high;
        (float left, float right) = _actions.Visible ? (_actions.Position.X, _actions.Position.X + _actions.Size.X) : (screen.X / 2, screen.X / 2);
        _ourCards.Place(ours, new Rect2(0, top, left, high), hasFrame: false);
        _theirCards.Place(theirs, new Rect2(right, top, screen.X - right, high), hasFrame: false);
        _ourReserve.Place(new Rect2(0, 0, left, top));
        _theirReserve.Place(new Rect2(right, 0, screen.X - right, top));
        _cardsAbove = high + above;
    }

    /// <summary>Nobody buys anything in a battle, so what the top line says about it gets all of the room.</summary>
    private void ShowStores(bool isVisible)
    {
        foreach (Control store in (Control[])[.. Stores, _fame])
        {
            store.Visible = isVisible;
        }
    }

    /// <summary>Between the top bar and whatever stands higher, the cards or the actions above the battle bar, so that nothing covers the battlefield.</summary>
    private Rect2 AreaBetweenBars()
    {
        Vector2 screen = GetViewport().GetVisibleRect().Size;
        return new Rect2(0, _topBar.Size.Y, screen.X, screen.Y - _topBar.Size.Y - _battleBar.Size.Y - Math.Max(_actions.Height, _cardsAbove));
    }

    private Rect2 AreaBelowTopBar()
    {
        Vector2 screen = GetViewport().GetVisibleRect().Size;
        return new Rect2(0, _topBar.Size.Y, screen.X, screen.Y - _topBar.Size.Y);
    }

    private void EndBattle()
    {
        // The field has just told the result aloud.
        _resultHeard = BattleView.CueOf(_battleView!.Battle.Outcome, _battleView.Side);
        CommandResult result = _session.FinishPendingBattle(_battleView.Battle);
        _battleView.QueueFree();
        _battleView = null;
        ShowWorld();
        Say(string.Empty);
        ShowResult(result);
    }

    private void ShowResult(CommandResult result)
    {
        FollowSelected(result);
        RefreshWorld();
        if (_session.IsOver)
        {
            GoOn();
            return;
        }

        BattleResolved battle = result.Events.OfType<BattleResolved>().Single();
        bool wasOurAttack = battle.Attacker == _session.HumanPlayer;
        int side = wasOurAttack ? Battle.Attacker : Battle.Defender;
        SoundCue? ending = BattleView.CueOf(battle.Outcome, side);
        string title = FallenText.Title(_session, result.Events, BattleView.ResultOf(battle.Outcome, side), isWon: ending == SoundCue.Victory);
        Dictionary<int, SquadLeft> left = battle.Left.ToDictionary(squad => squad.Squad);

        PlayResult(SetsIn(result).Any() ? SoundCue.Triumph : ending);

        int risen = _fighters[0].RisenWith(left);

        // The title names a champion who is dead. Only the loss of a place comes before what helps them.
        IEnumerable<string> fallen = FallenText.AfterBattle(_session, result.Events, _fighters[0]);
        IEnumerable<string> ended = BattleNews.Describe(_session, result.Events, _fighters[0], _fighters[1], _paid);
        string[] news =
        [
            .. BattleNews.LostIn(_session, result.Events) is null ? fallen.Concat(ended) : ended.Concat(fallen),
            .. DescribeCaptives(result),
            .. DescribeSets(result),
            .. result.Events.Select(Rumour).OfType<string>(),
            BattleNews.WhatNow(_session, result.Events, _fighters[0]),
        ];

        // A town that falls has much to tell. With large text all of it only fits where it can be scrolled.
        string[] details =
        [
            LearningText.Describe(_session.View, battle, _fighters[0]),
            risen > 0 ? $"Squads that gained a level: {risen}." : string.Empty,
            DescribeLearners(),
            wasOurAttack && battle.Loot > 0 ? $"You find {battle.Loot} gold." : string.Empty,
            .. DescribeFinds(result),
            .. FollowerNews.Describe(_session, result.Events),
        ];

        // Whatever nobody expects comes first.
        IEnumerable<Control> rest = Joined(details) is { Length: > 0 } text ? [Words(text)] : [];
        _dialog.Ask(title, string.Empty, GoOn, Above([Words(Joined(news)), .. PickersOf(result), .. CardsOfCaptives(result), .. rest, .. _fighters.Select(side => side.ShowWith(left, StrengthNow(side, left), squad => LearningText.About(_session.View, battle, squad)))]), [(TakenIn(result) is null ? "Continue" : Keep, GoOn), .. WaysToSack(result)]);
        _dialog.AnswerByEnter(GoOn);
        NoteCaptives(result);
        KeepInView(battle.Target, isAlone: true);

        static string Joined(string[] lines) => string.Join('\n', lines.Where(line => line.Length > 0));
    }

    /// <summary>Nobody hears the same result twice, on the battlefield and in the window after it.</summary>
    private void PlayResult(SoundCue? cue)
    {
        if (cue is { } result && result != _resultHeard)
        {
            _sounds.Play(result);
        }

        _resultHeard = null;
    }

    /// <summary>What everybody hears of, wherever it happens. Null for all the rest.</summary>
    private string? Rumour(CampaignEvent happened) => happened switch
    {
        LordFell fell when fell.Player != _session.HumanPlayer => $"The lord of {_session.NameOf(fell.Player)} has fallen.",
        PlayerDefeated beaten => $"{_session.NameOf(beaten.Player)} is out of the game.",
        SiegeEnded ended when ended.Player == _session.HumanPlayer => $"The siege of {_session.View.State.Sites.Find(site => site.Id == ended.Site)?.Name ?? "the castle"} is over, and the siege equipment is lost.",
        _ => null,
    };

    private void NewGame(Action back) => _menu.ChooseWorld(back);

    /// <summary>The way back for someone who only tries their map.</summary>
    private (string Text, Action Pressed)[] BackToTheEditor => _editor is null ? [] : [("Back to the editor", ShowEditor)];

    private void Edit(GameContent content, MapFolder folder, MapFile map, string? file)
    {
        CloseEditor();
        _editor = new EditorScreen(content, folder, map, file, _dialog, _stills, played => _menu.Prepare(content, played, Nothing), OpenMenu);
        AddChild(_editor);
        ShowEditor();
    }

    private void ShowEditor()
    {
        if (_session is not null)
        {
            HideWorld();
            _topBar.Hide();
        }

        _picture?.Hide();
        _editor!.IsOpen = true;
    }

    private void LeaveEditor()
    {
        CloseEditor();
        if (_session is not null)
        {
            ShowWorld();
            _topBar.Show();
        }

        GoOn();
    }

    private void CloseEditor()
    {
        if (_editor is not null)
        {
            _editor.IsOpen = false;
            _editor.QueueFree();
            _editor = null;
        }
    }

    private void Load()
    {
        if (File.Exists(GameSession.QuickSave))
        {
            Load(GameSession.QuickSave);
        }
        else
        {
            _dialog.Ask("No saved game", NothingToLoad, GoOn, ("Back", GoOn));
        }
    }

    private void Load(string file) => _dialog.Load<GameSession>("Loading the game", "Loading failed", () => () => GameSession.Load(file), StartSession, GoOn);

    /// <summary>Ends the turn, or asks first while armies could still do something that nobody has told them.</summary>
    private void EndTurn()
    {
        if (_session.IsOver)
        {
            ShowEnd();
            return;
        }

        if (_isWatching || !_session.View.IsHumanTurn)
        {
            return;
        }

        List<Army> idle = Settings.AsksBeforeEndTurn ? [.. _session.HumanArmies.Where(IsIdle)] : [];
        if (idle.Count == 0)
        {
            FinishTurn();
            return;
        }

        // The one that the player looks at already, if it is one of them.
        Army shown = idle.Find(army => army.Id == Selected?.Id) ?? idle[0];
        _dialog.Ask(
            "End the turn?",
            StillOpen(),
            Nothing,
            ("End the turn (Space)", FinishTurn),
            ("Show me", () => ShowArmy(shown)),
            ("End it, and never ask again", () =>
            {
                Settings.AsksBeforeEndTurn = false;
                FinishTurn();
            }),
            ("Back", Nothing));
        _dialog.AgreeByRepeating(FinishTurn);
        KeepInView(shown.Position, isAlone: true);
    }

    /// <summary>
    /// Whether an army waits for an order. One that has a goal does not, because it marches on by itself or cannot get any closer
    /// this turn. Only an attack waits for the player.
    /// </summary>
    private bool IsIdle(Army army)
    {
        PlayerView view = _session.View;
        IReadOnlyList<Squad> free = CampaignView.FreeToMarch(army);
        if (free.Count == 0)
        {
            return false;
        }

        // Whoever besieges a castle has something to do. The list has a line of its own for that.
        if (view.BesiegedBy(army) is not null)
        {
            return false;
        }

        if (_goals.TryGetValue(army.Id, out GridPoint goal))
        {
            return goal != army.Position && view.PlanTravel(army, goal, free) is { } plan && IsAttack(plan);
        }

        // The same goes for a way that is only shown so far, and begins with a step for which too little movement is left.
        bool isMarkedTooFar = army.Id == Selected?.Id && _world.Plan is { ReachableSteps: 0 };
        return !isMarkedTooFar && CampaignView.MovementLeft(free) > 0
            && Torus.Directions.Select(step => view.Map.Grid.Offset(army.Position, step))
                .Any(tile => view.Map.TerrainAt(tile).IsPassable && view.PlanTravel(army, tile, free) is { Path.Steps.Count: 1, ReachableSteps: 1 });
    }

    /// <summary>Whether this way ends in a battle that could begin this turn.</summary>
    private static bool IsAttack(TravelPlan plan) => plan.EndsInBattle && plan.ReachableSteps == plan.Path.Steps.Count;

    /// <summary>
    /// Everyone with a goal marches on, and then the turn ends. If one of them meets something, the player sees that first. The
    /// game also asks before anyone goes hungry, and only now, because whoever leaves a place of their own needs more food.
    /// </summary>
    private void FinishTurn()
    {
        foreach (Army army in _session.HumanArmies.Where(army => _goals.ContainsKey(army.Id)).ToArray())
        {
            if (!MarchesOn(army.Id))
            {
                return;
            }
        }

        if (_session.View.HungerOf(_session.HumanPlayer) is { Missing: > 0 } hunger)
        {
            _dialog.Ask("End the turn?", Describe(hunger), Nothing, ("End the turn (Space)", BeginNextTurn), ("Back", Nothing));
            _dialog.AgreeByRepeating(BeginNextTurn);
            return;
        }

        BeginNextTurn();
    }

    /// <summary>What happens at the beginning of the next turn if there is still too little food and gold.</summary>
    private string Describe(Hunger hunger)
    {
        (bool IsTrue, string Text)[] victims =
        [
            (_session.View.FollowersOf(_session.HumanPlayer) > 0, "followers will leave or starve"),
            (_session.View.EatersOf(_session.HumanPlayer).Any(), "your soldiers will lose health"),
        ];
        return $"Your people need {hunger.Needed} food each turn, and there is no gold for {hunger.Missing} of it. Until there is enough again, "
            + $"{string.Join(" and ", victims.Where(victim => victim.IsTrue).Select(victim => victim.Text))}.";
    }

    private void BeginNextTurn()
    {
        // Nobody can save while the others move, so whoever leaves then can go on here.
        SaveQuietly();
        if (_session.Execute(new EndTurn()).IsDone)
        {
            _world.Plan = null;
            _world.Pointed = null;
            _news.Clear();
            _heard.Clear();
            _told.Clear();
            _scryFrom = null;
            GoOn();
        }
    }

    /// <summary>Lets an army go on to its goal, as far as it gets. Never into a battle, because that is for the player to decide.</summary>
    /// <returns>Whether the turn can end. False if something happened that the player has to see first.</returns>
    private bool MarchesOn(int id)
    {
        PlayerView view = _session.View;
        if (view.FindArmy(id) is not { } army)
        {
            _goals.Remove(id);
            return true;
        }

        if (_goals[id] == army.Position)
        {
            return true;
        }

        // Of the army on show, those whom the player told to stay do. Nobody breaks off what they study by going on, because nothing asks here.
        IReadOnlyList<Squad> marching = id == Selected?.Id ? Marching.FindAll(squad => squad.Study is null) : CampaignView.FreeToMarch(army);
        if (marching.Count == 0)
        {
            return true;
        }

        GridPoint goal = _goals[id];
        if (view.PlanTravel(army, goal, marching) is not { } plan)
        {
            _goals.Remove(id);
            ShowArmy(army);
            Say($"This army cannot go on. {Text("refusal.no-path")}");
            return false;
        }

        if (plan.ReachableSteps == 0 || IsAttack(plan))
        {
            return true;
        }

        CommandResult result = _session.Execute(new MoveArmy(id, goal, [.. marching.Select(squad => squad.Id)]));
        if (!result.IsDone)
        {
            return true;
        }

        FollowSelected(result);
        if (result.Events.OfType<ArmySplit>().FirstOrDefault() is { } split && split.Army == id)
        {
            // Only those who march have the goal.
            _goals.Remove(id);
            id = split.Part;
            _goals[id] = goal;
        }

        _world.ShowMarch(result.Events);
        Army? there = _session.View.FindArmy(id);
        if (there is null || there.Position == goal || IsAtGate(there, goal))
        {
            _goals.Remove(id);
        }

        if (there?.Position == goal && _session.View.SiteAt(goal) is { } reached)
        {
            _arrivals.Add(new News($"Arrived at {reached.Name}: {NameOf(there)}.", goal));
        }

        ArmyHalted? halted = result.Events.OfType<ArmyHalted>().SingleOrDefault();
        string news = string.Join(' ', [.. BattleNews.Taken(_session, result.Events), .. DescribeFinds(result), .. result.Events.Select(Rumour).OfType<string>(), halted is null ? string.Empty : Explain(halted)]).Trim();
        if (halted is not null)
        {
            // It goes on only when the player means it.
            _goals.Remove(id);
        }

        if (news.Length > 0)
        {
            if (_session.View.FindArmy(id) is { } stopped)
            {
                ShowArmy(stopped);
            }

            Say(news);
        }

        RefreshWorld();
        SeeWhatHappened(() => HearThanks(result, () => AskAboutSpoils(result, () =>
        {
            // Before those whom it has reached go on, the player can deal with them.
            if (_session.View.FindArmy(id) is not { } arrived)
            {
                return;
            }

            if (HasMet(arrived, goal))
            {
                Meet(arrived, isFollowed: false);
            }
            else if (StandsAtGate(arrived, goal))
            {
                ShowArmy(arrived);
                WhenArrived(() => AskToBesiege(arrived, goal));
            }
        })));
        return news.Length == 0 && !_dialog.Visible && !IsArriving;
    }

    private void ShowArmy(Army army)
    {
        Select(army);
        _world.Show(army.Position);
        RefreshStatus();
    }

    /// <summary>Lets the others move until there is something to look at, or the player is needed.</summary>
    private void WatchOthers()
    {
        Stopwatch watch = Stopwatch.StartNew();
        while (_untilNextMove <= 0 && watch.ElapsedMilliseconds < MostThinkingMs)
        {
            if (!_session.IsWaiting)
            {
                GoOn();
                return;
            }

            double march = 0;
            foreach (CampaignEvent happened in _session.LetOthersMove())
            {
                double seconds = Show(happened);
                if (happened is ArmyMoved && seconds > 0)
                {
                    // Tile after tile, and the next move begins when this one has been seen.
                    march += seconds;
                    seconds = Math.Max(march, OthersMoveSeconds);
                }

                _untilNextMove = Math.Max(_untilNextMove, seconds);
            }
        }

        RefreshWorld();
    }

    /// <summary>The camera follows what the others do, as far as the player can see it.</summary>
    /// <returns>How many seconds it deserves. None if there is nothing to see.</returns>
    private double Show(CampaignEvent happened)
    {
        switch (happened)
        {
            case TurnBegan began:
                // The last one that comes in is always that of the player.
                _isPaid = began.IsPaid;
                break;
            case ArmyMoved moved when _session.View.FindArmy(moved.Army) is not null:
                _world.ShowMarch([moved], OthersTileSeconds);
                _world.Follow(moved.To);
                return OthersTileSeconds;
            case BattleResolved battle when battle.Defender == _session.HumanPlayer || _session.View.IsInSight(battle.Target):
                _world.Focus(battle.Target);
                Say(Report(battle));
                if (battle.Attacker == _session.HumanPlayer)
                {
                    _news.Add(new News(Report(battle), battle.Target, "riders from your castle"));
                }

                return BattleReportSeconds;
            case SiteTaken taken when taken.From == _session.HumanPlayer && _session.View.PlaceOf(SiteNamed(taken.Site)).Kind != PlaceKind.Lair:
                _news.Add(TakenBy(taken.To, SiteNamed(taken.Site)));
                break;
            case SiteTaken taken when taken.To == _session.HumanPlayer && _session.View.PlaceOf(SiteNamed(taken.Site)).Kind != PlaceKind.Castle:
                // In the turn of others only those who ride out of castles take anything for the player.
                _news.Add(new News($"{SiteNamed(taken.Site).Name} is yours again.", SiteNamed(taken.Site).Position, "riders from your castle won it back"));
                break;
            case CastleJoined joined when joined.Player == _session.HumanPlayer:
                _news.Add(new News($"The lord of {SiteNamed(joined.Site).Name} joins you.", SiteNamed(joined.Site).Position));
                break;
            case BuildingFinished finished when finished.Player == _session.HumanPlayer:
                TellOfBuilding(finished);
                break;
            case StudyFinished finished when finished.Player == _session.HumanPlayer:
                TellOfStudy(finished);
                break;
            case StudyEnded ended when ended.Player == _session.HumanPlayer:
                TellOfStudy(ended);
                break;
            case SettlementGrew grown when grown.Player == _session.HumanPlayer:
                TellOfGrowth(grown);
                break;
            case LairFilled filled when filled.From == _session.HumanPlayer:
                _news.Add(new News($"New creatures: {SiteNamed(filled.Site).Name}.", SiteNamed(filled.Site).Position));
                break;
            case DeedDone done when done.Victim == _session.HumanPlayer:
                _news.Add(NewsOf(done, SiteNamed(done.Site)));
                break;
            case SiegeBegan siege when SiteNamed(siege.Site) is { } besieged && besieged.Owner == _session.HumanPlayer:
                _news.Add(new News($"Besieged: {besieged.Name}", besieged.Position, $"by {_session.NameOf(siege.Player)}")
                {
                    Sentence = $"{_session.NameOf(siege.Player)} besieges {besieged.Name}.",
                    Explanation = CastleText.Siege(_session.View, besieged),
                });
                break;
            case PlaceRaided raided when raided.Victim == _session.HumanPlayer:
                _news.Add(NewsOf(raided, SiteNamed(raided.Site)));
                break;
            case TravellerArrived arrived when arrived.Player == _session.HumanPlayer:
                // Only the owner of the place hears of them. It is theirs, unless they have lost it since.
                Site? visited = _session.View.State.Sites.Find(site => site.Id == arrived.Site);
                _news.Add(new News(
                    $"{(arrived.Kind == TravellerKind.Mercenaries ? "Mercenaries" : "A merchant")} at {visited?.Name ?? "one of your places"}",
                    visited?.Position,
                    $"until turn {arrived.Leaves - 1}"));
                break;
            case RumoursHeard heard when heard.Player == _session.HumanPlayer:
                TellOfRumours(heard);
                break;
            case FollowerEvent heard when heard.Player == _session.HumanPlayer:
                // Nobody hears of the followers of others, wherever they go.
                _heard.Add(heard);
                break;
            default:
                if (Rumour(happened) is { } rumour)
                {
                    _news.Add(new News(rumour));
                }

                break;
        }

        return 0;

        Site SiteNamed(string id) => _session.View.State.Sites.Single(site => site.Id == id);

        string Report(BattleResolved battle)
        {
            (string attacker, string defender) = (_session.NameOf(battle.Attacker), _session.NameOf(battle.Defender));
            string place = _session.View.SiteAt(battle.Target) is { } site ? $" at {site.Name}" : string.Empty;
            return battle.Outcome switch
            {
                BattleOutcome.AttackerWins => $"{attacker} beat {defender}{place}.",
                BattleOutcome.DefenderWins => $"{defender} held out against {attacker}{place}.",
                _ => $"{attacker} and {defender} fought{place}, but nobody won.",
            };
        }
    }

    /// <summary>Not in the middle of a battle or of what the others do. The news at the beginning of a turn belong to the turn.</summary>
    private bool CanSave => _session is { IsOver: false, IsWaiting: false } && _battleView is null;

    private void Save() => Say(_session is { IsOver: true } ? "This game is over, so there is nothing to save." : !CanSave ? "You can save on your own turn and before a battle."
        : _session.Save(GameSession.QuickSave) is { } problem ? $"Saving failed: {problem}"
        : "Saved.");

    /// <summary>The game saves itself, if it can. What goes wrong is only in the log, because the player has not asked for it.</summary>
    /// <param name="hasJustBegun">Whether the player has done nothing in this turn yet.</param>
    private void SaveQuietly(bool hasJustBegun = false)
    {
        if (CanSave && !_isTrial && _session.WouldReplace is null)
        {
            _session.Save(GameSession.AutoSave, hasJustBegun);
        }
    }

    /// <summary>Whoever asked for a save does not leave without one, unless they say so. Nor does a look at a new world cost them a long game.</summary>
    private void SaveAndQuit()
    {
        if (_session.WouldReplace is { } before)
        {
            _dialog.Ask(
                "Save over another game?",
                $"The game that you played before is saved: {before.Leader}, turn {before.Turn}. This one would take its place.",
                OpenMenu,
                ("Save this game and quit", SaveOrAsk),
                ("Quit without saving", () => GetTree().Quit()),
                ("Back", OpenMenu));
            return;
        }

        SaveOrAsk();

        void SaveOrAsk()
        {
            if (_session.Save(GameSession.AutoSave) is not { } problem)
            {
                GetTree().Quit();
                return;
            }

            _dialog.Ask("Saving failed", $"You can go on playing. {LastSave}\n{problem}", OpenMenu, ("Try again", SaveOrAsk), ("Quit without saving", () => GetTree().Quit()), ("Back", OpenMenu));
        }
    }

    /// <summary>Where somebody who leaves without a save can go on.</summary>
    private string LastSave => _isTrial ? "A game that only tries a map does not save itself." : _session.LastSaved switch
    {
        null => "This game has not been saved yet.",
        var (turn, _) when turn != _session.View.State.Turn => $"The last save is from turn {turn}.",
        (_, true) => "The last save is from the beginning of this turn.",
        _ => "The last save is from this turn.",
    };

    private void OpenMenu()
    {
        if (_battleView is { } battle)
        {
            battle.SetPaused(true);
            _dialog.Ask(
                "Menu",
                $"The battle is paused.\n{LastSave}",
                Nothing,
                ("Back to the battle", Nothing),
                (HelpButton, () => ShowControls(OpenMenu)),
                ("Options", () => ShowOptions(OpenMenu)),
                (Dialog.Quit, Quit));
            return;
        }

        if (IsEditing)
        {
            _editor!.Write();
            _dialog.Ask(
                "Map editor",
                $"{EditorScreen.Instructions} Every change is saved at once.",
                Nothing,
                ("Back to the map", Nothing),
                ("Your own maps", () => _menu.ChooseMap(Nothing)),
                ("Options", () => ShowOptions(OpenMenu)),
                ("Leave the editor", LeaveEditor),
                (Dialog.Quit, Quit));
            return;
        }

        bool savesAtTheEnd = CanSave && !_isTrial;
        _dialog.Ask(
            "Menu",
            (_session!.IncomeOfRivals == 100 ? "Your rivals earn as much as you from the same places."
                : $"Your rivals earn {_session.IncomeOfRivals}% of what the same places would pay you.") + (savesAtTheEnd || _session.IsOver ? string.Empty : $"\n{LastSave}"),
            Nothing,
            [
                ("Back", Nothing),
                .. BackToTheEditor,
                ("Journal", () => ShowJournal(Nothing)),
                _session.IsOver ? ("Back to the end", ShowEnd) : ("Save (F5)", Save),
                ("Load (F9)", Load),
                ("New game", () => NewGame(Nothing)),
                (HelpButton, () => ShowControls(OpenMenu)),
                ("Options", () => ShowOptions(OpenMenu)),
                savesAtTheEnd ? (Dialog.SaveAndQuit, SaveAndQuit) : (Dialog.Quit, Quit),
            ]);
    }

    private void ShowControls(Action back)
    {
        _dialog.Ask("Help and controls", string.Empty, back, Controls.Show(isBattle: _battleView is not null), (HowToPlay.Title, ShowHowToPlay), ("Back", back));
        _dialog.AnswerByEnter(back);

        void ShowHowToPlay() => _dialog.Ask(HowToPlay.Title, string.Empty, Again, HowToPlay.Show(), ("Back", Again));

        void Again() => ShowControls(back);
    }

    private void ShowOptions(Action back) => _dialog.Ask(
        "Options",
        "Everything is saved as soon as you change it.",
        back,
        new OptionsPage(FitToWindow, () => LargestText, ToggleFullScreen),
        ("Back", back));

    /// <summary>Whatever can be pressed sounds like it. Nodes can enter the tree more than once.</summary>
    private void LetHear(Node node)
    {
        Callable click = new(this, MethodName.Click);
        if (node is BaseButton button && !button.IsConnected(BaseButton.SignalName.Pressed, click))
        {
            button.Connect(BaseButton.SignalName.Pressed, click);
        }
    }

    private void Click() => _sounds.Play(SoundCue.Button);

    private void ToggleFullScreen()
    {
        Settings.IsFullScreen = !Settings.IsFullScreen;
        ShowWindowMode();
    }

    /// <summary>This full screen is a window without a frame. The other kind, which the computer calls exclusive, makes switching to other programs slow.</summary>
    /// <remarks>
    /// When another program moves a window that fills the screen, as tiling window managers do, the engine takes it for an
    /// ordinary one, but still cuts it to the size that it had. Then part of the game is missing, and Windows draws the frame of
    /// a cut window as it did decades ago. Filling the screen once more before leaving it lets the engine forget the cut.
    /// </remarks>
    private void ShowWindowMode()
    {
        if (!Settings.IsFullScreen && _fillsScreen)
        {
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
        }

        _fillsScreen = Settings.IsFullScreen;
        DisplayServer.WindowSetMode(_fillsScreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
        _screen = DisplayServer.WindowGetCurrentScreen();
    }

    /// <summary>
    /// Somebody else has moved the window that fills the screen. On another screen it fills that one, but only once, so that it
    /// never fights with a program that arranges windows. Whatever size it gets then, all of it shows.
    /// </summary>
    private void FillTheScreenAgain()
    {
        if (!_fillsScreen || DisplayServer.WindowGetMode() is not DisplayServer.WindowMode.Windowed)
        {
            return;
        }

        int screen = DisplayServer.WindowGetCurrentScreen();
        if (screen != _screen)
        {
            _screen = screen;
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
        }
        else if (DisplayServer.GetName() == "Windows")
        {
            // This also cuts the window anew, to the size that it has now.
            DisplayServer.WindowSetMousePassthrough([]);
        }
    }

    /// <summary>
    /// The mouse stays inside of the game while the player looks at the map or a battle, because it would leave for a second screen
    /// or another window where it should move the view. Any message or menu sets it free, and so does switching to another program.
    /// </summary>
    /// <remarks>
    /// The engine takes hold of the mouse again whenever the window moves, also while somebody works with another program. So it is
    /// told to let go as soon as the window is not in use. Other programs can make the computer forget the hold, and then the mouse
    /// gets out once and is caught when it comes back. It is only caught inside and with no button down, or nobody could move the
    /// window by its title.
    /// </remarks>
    private void KeepMouse()
    {
        if (!DisplayServer.HasFeature(DisplayServer.Feature.Mouse))
        {
            return;
        }

        if (!Settings.KeepsMouse || _dialog.Visible || _picture is { Visible: true } || !GetWindow().HasFocus())
        {
            if (Input.MouseMode != Input.MouseModeEnum.Visible)
            {
                Input.MouseMode = Input.MouseModeEnum.Visible;
            }

            return;
        }

        // The engine does not always say when the mouse leaves, so this looks where it is.
        if (!new Rect2I(DisplayServer.WindowGetPosition(), DisplayServer.WindowGetSize()).HasPoint(DisplayServer.MouseGetPosition()))
        {
            _hasLostMouse = true;
        }
        else if ((Input.MouseMode != Input.MouseModeEnum.Confined || _hasLostMouse) && DisplayServer.MouseGetButtonState() == 0)
        {
            // The engine does nothing when the mode stays the same.
            Input.MouseMode = Input.MouseModeEnum.Visible;
            Input.MouseMode = Input.MouseModeEnum.Confined;
            _hasLostMouse = false;
        }
    }

    /// <summary>For how large a text the window has room.</summary>
    private float LargestText => Math.Min(GetTree().Root.Size.X / SmallestLayout.X, GetTree().Root.Size.Y / SmallestLayout.Y);

    private void FitToWindow()
    {
        GetTree().Root.ContentScaleFactor = Math.Min((float)Settings.InterfaceScale, LargestText);
        FitSkills();
    }

    private void ChangeSpeed(double by)
    {
        Settings.BattleSpeed += by;
        RefreshBattleBar();
    }

    /// <summary>Uses an ability of the selected champion, or asks for the target of a spell.</summary>
    private void ChooseSkill(int number)
    {
        if (_battleView?.Choose(number) is { } spell)
        {
            Say($"{spell.Name}: click on {(spell.Target == SpellTarget.Friend ? "one of your squads" : "an enemy squad")}, or right-click to put it away.");
        }
    }

    /// <summary>The order that the interface calls Swap Weapons: the selected shooters fight hand to hand, or shoot again.</summary>
    private void SwapWeapons() => _battleView?.SwitchHandToHand();

    private void SwitchCasting() => _battleView?.SwitchCasting();

    private void RefreshBattleBar()
    {
        _pause.Text = _battleView?.IsPaused == true ? "Start (Space)" : "Pause (Space)";
        _speed.Text = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Settings.BattleSpeed:0.0}x");
    }

    private void HideWorld()
    {
        _world.Hide();
        _world.ProcessMode = ProcessModeEnum.Disabled;
        _overview.Hide();
        _worldBar.Hide();
        _placeBar.Hide();
        RefreshTurnList();
    }

    private void ShowWorld()
    {
        _world.Show();
        _world.ProcessMode = ProcessModeEnum.Inherit;
        _overview.Show();
        _worldBar.Show();
        _battleBar.Hide();
        _actions.Hide();
        _ourCards.Hide();
        _theirCards.Hide();
        _ourReserve.Hide();
        _theirReserve.Hide();
        ShowStores(true);
    }

    /// <summary>
    /// Shows on the map where the followers of the player are going, or stops. The map does not show small groups otherwise,
    /// so that it stays easy to read.
    /// </summary>
    private void ShowWays(bool isOn)
    {
        if (_session is null)
        {
            return;
        }

        _world.ShowsWays = isOn;
        if (IsPlayersTurn)
        {
            int travelling = _session.View.State.Journeys.Sum(journey => journey.Followers);
            Say(!isOn ? string.Empty
                : travelling == 0 ? "None of your followers is on the way."
                : $"Your followers on their way: {travelling}. Each arrow says who goes there and in which turn they arrive.");
        }
    }

    private void RefreshStatus()
    {
        CampaignState state = _session.View.State;
        Player human = state.Players[_session.HumanPlayer];
        RefreshMenuButton();
        _status.Text = $"Turn {state.Turn}";
        _people.Text = _session.NameOf(_session.HumanPlayer);
        RefreshGoods(human.Gold);
        RefreshFame();
        _chooseLord.Visible = human.Lord is null && !_session.IsOver && _session.View.ChampionsOf(_session.HumanPlayer).Count > 0;
        _nextArmy.Visible = _session.HumanArmies.Count() > 1;
        _stay.Visible = Selected is not null && !_session.IsOver;
        _stay.Disabled = Selected is { } waiting && _goals.TryGetValue(waiting.Id, out GridPoint goal) && goal == waiting.Position;
        _stay.TooltipText = _stay.Disabled ? "This army stays here until you send it somewhere."
            : "The army stays here until you send it somewhere, even if it was on its way. Nobody asks about it when you end the turn.";
        _nextPlace.Visible = _session.HumanPlaces.Any();
        RefreshPlace();
        _townScreen.Refresh();
        List<Squad> squads = Selected?.Squads ?? [];
        List<Squad> marching = Marching;
        int movement = marching.Count > 0 ? CampaignView.MovementLeft(marching) : 0;

        // Whoever leaves the bearer of an artifact still has what it gave them this morning.
        int fullMovement = marching.Count > 0 ? Math.Max(movement, _session.View.FullMovement(marching)) : 0;
        _movement.MaxValue = Math.Max(1, fullMovement);
        _movement.Value = movement;
        _details.Text = Selected is not { } army ? _session.IsOver ? "You have no army left." : "You have no army. Recruit one in a town."
            : marching.Count == 0 ? "Everyone stays."
            : marching.Count < squads.Count ? $"{marching.Count} of {squads.Count} squads march"

            // The name of every other army says how many there are.
            : Capitalized(squads.Count > ArmyCards.InSight && IsOfLord(army) ? $"{NameOf(army)}: {squads.Count} squads" : NameOf(army));
        _movement.TooltipText = string.Empty;
        _movement.Visible = Selected is not null;
        _traits.Visible = marching.Count > 0;
        if (marching.Count > 0)
        {
            int tiles = movement / Torus.StraightStep;
            string noticed = EffectText.Away(_session.View.VisibilityOf(marching));
            _strength.Text = $"{_session.View.StrengthOf(marching)}";
            string mana = marching.Exists(squad => _session.Content.Units[squad.Unit].Mana > 0) ? ", with the mana it has left" : string.Empty;
            _strength.TooltipText = $"Strength: what this army is worth with its wounds and better weapons{mana} and with what its champions carry, know and can do. {ForecastText.Swords}";
            _march.Text = $"{tiles} of {fullMovement / Torus.StraightStep}";
            _march.TooltipText = $"Movement: this army can still cross {tiles} tiles of open ground in this turn. Woods, hills and marshes cost more.";
            _movement.TooltipText = _march.TooltipText;
            _noticed.Text = $"seen from {noticed.Split(' ')[0]}";
            string quieter = marching.Exists(squad => !_session.Content.Units[squad.Unit].Stealthy) && _session.View.QuietestOf(marching) is { } quiet
                ? $" {AbilityText.Quieter(NameOf(quiet.Squad), quiet.Quiet)}" : string.Empty;
            _noticed.TooltipText = $"Others see this army from {noticed}. The more squads it has, the farther.{quieter} Nobody sees it from beyond their own sight.";
        }

        IReadOnlyList<ArtifactDef> artifacts = _session.View.ArtifactsOf(squads);
        _artifacts.Visible = artifacts.Count > 0;
        _artifacts.Text = $"Artifacts: {string.Join(", ", artifacts.Select(artifact => artifact.Name))}";
        _artifacts.TooltipText = string.Join('\n', artifacts.Select(EffectText.Describe));
        ShowSquads();
        ShowSkills(squads);
        RefreshTurnList();
    }

    private bool IsLord(Squad squad, int owner) => owner != Player.Nobody && squad.Id == _session.View.State.Players[owner].Lord;

    private SquadState StateOf(Squad squad, int owner) =>
        StateOf(_session.Content.Units[squad.Unit], SquadLeft.Of(squad), owner, _session.View.FullMana(owner, squad), IsLord(squad, owner), squad.Kit, squad.Faith);

    private SquadState StateOf(UnitDef unit, SquadLeft now, int owner, int fullMana, bool isLord, Kit? kit, string? faith) => new(
        PersonOf(unit, owner, kit, faith, isLord: isLord),
        now.Level,
        unit.Figures > 1 ? now.Figures : 0,
        now.Health / (float)FullHealth(unit, now.Level),
        fullMana > 0 ? Math.Min(1, now.Mana / (float)fullMana) : null,
        isLord,
        IsInjured: now.IsInjured,
        IsDead: now is { Figures: 0, IsInjured: false } && BattleNews.IsChampion(unit));

    private int FullHealth(UnitDef unit, int level) => Combat.AtLevel(_session.Content.Rules, unit, unit.Health, level) * unit.Figures;

    /// <summary>Every balance, and how the gold changes every turn with all of them in it. What each is worth in gold stands in its explanation.</summary>
    private void RefreshGoods(int gold)
    {
        PlayerView view = _session.View;
        int player = _session.HumanPlayer;
        (int net, int income, int deal) = (view.NetIncomeOf(player), view.IncomeOf(player), view.State.Players[player].TradeDeal);
        _gold.ShowStore(EffectText.Gold(gold), net);
        (Goods away, Goods atHome) = (view.NeedsWithArmies(player, areAway: true), view.NeedsWithArmies(player, areAway: false));
        _gold.TooltipText = $"Gold: every turn your places pay {income} gold, and your goods {(net < income ? "cost" : "bring")} {Math.Abs(net - income)}."
            + (away == atHome ? string.Empty
                : $"\nArmies need {100 - (_session.Content.Rules.Garrisons.ArmyNeeds / 100)}% less food and other goods while they stay at a town, village, temple or hamlet of yours."
                    + $"\nAll armies there: {Signed(view.NetIncomeWithArmies(player, areAway: false))} gold per turn\nAll armies away: {Signed(view.NetIncomeWithArmies(player, areAway: true))} gold per turn\nRight now: {Signed(net)}")
            + (deal > 0 ? $"\nA merchant trades with you at better prices for {deal} more {(deal == 1 ? "turn" : "turns")}." : string.Empty);
        (Goods yields, Goods needs) = (view.YieldsOf(player), view.NeedsOf(player));
        TradeRules rules = view.TradeRulesOf(player);
        ShowFood();
        ShowGood(_drink, "Drink", "Drink is for your troops.", yields.Drink, needs.Drink, Compared(atHome.Drink, away.Drink));
        ShowGood(_armaments, "Armaments", "Armaments are weapons and armour.", yields.Armaments, needs.Armaments, Compared(atHome.Armaments, away.Armaments));
        ShowGood(_crystal, "Crystal", "Crystal is for champions, magical creatures and the mages' guild.", yields.Crystal, needs.Crystal, Compared(atHome.Crystal, away.Crystal));

        static string Compared(int atHome, int away) => atHome == away ? string.Empty : $"\nWith all armies at places of yours you need {atHome}, and with all of them away {away}.";

        void ShowGood(SignLabel label, string name, string use, int made, int needed, string compared)
        {
            int worth = Trade.GoldFor(rules, made - needed);
            label.ShowBalance(made - needed);
            label.TooltipText = $"{use} Every turn you make {made} and need {needed}.\n" + (made == needed ? "That is just enough."
                : made > needed ? $"What is left over brings {worth} gold per turn. The first {rules.SurplusStep} are worth a gold piece each, all others less and less."
                : $"What is missing costs {-worth} gold per turn. The first {rules.ShortageStep} cost a gold piece each, all others more and more.") + compared;
        }

        void ShowFood()
        {
            int left = yields.Food - needs.Food;
            int worth = Trade.GoldForFood(rules, left);
            Hunger hunger = view.HungerOf(player);
            _food.ShowBalance(left);
            _food.TooltipText = $"Food is for your troops and for your followers: {_session.Content.Rules.Food.Followers} of them eat one each turn. Every turn you make {yields.Food} and need {needs.Food}.\n"
                + (left == 0 ? "That is just enough."
                    : $"{(left > 0 ? "What is left over brings" : "What is missing costs")} {Math.Abs(worth)} gold per turn. Food is worth {rules.FoodPrice / 100}% of what other goods are.")
                + Compared(atHome.Food, away.Food)
                + (hunger.Missing > 0 ? $"\n{Describe(hunger)}" : string.Empty);
        }
    }

    /// <summary>Fame, and the followers whom it brings.</summary>
    private void RefreshFame()
    {
        PlayerView view = _session.View;
        int player = _session.HumanPlayer;
        _fame.Text = $"{view.FameOf(player)}";
        _fame.TooltipText = FollowerText.AboutFame(view, player);
    }

    /// <summary>What there is of a squad, to go on after its name and level.</summary>
    private string Describe(UnitDef unit, SquadLeft now, int owner, bool isLord) =>
        (!isLord ? string.Empty : owner == _session.HumanPlayer ? ", your lord" : ", their lord")
            + (now.IsInjured && now.Figures == 0 ? $": injured, lives if {(owner == _session.HumanPlayer ? "you" : "they")} win"
                : now.Figures == 0 ? BattleNews.IsChampion(unit) ? ": dead" : ": lost"
                : (now.IsInjured ? ": went down and was only injured, " : ": ")
                + (unit.Figures > 1 ? $"{now.Figures} of {unit.Figures}, " : string.Empty)
                + $"{EffectText.PercentOf(now.Health, FullHealth(unit, now.Level))}% health"
                + (unit.Mana > 0 ? $", {now.Mana} mana" : string.Empty));

    private void RefreshPlace()
    {
        RefreshScrying();
        _placeBar.Visible = Place is not null && _world.Visible;
        if (Place is not { } site)
        {
            return;
        }

        PlayerView campaign = _session.View;
        PlaceDef place = campaign.PlaceOf(site);
        bool isOurs = site.Owner == _session.HumanPlayer && !_session.IsOver;
        _recruit.Visible = isOurs && campaign.RecruitsAt(site).Count > 0 && place.Recruits > 0;
        _recruit.Disabled = campaign.RecruitsLeftAt(site) == 0;
        _recruit.TooltipText = _recruit.Disabled ? DeedText.WhyNoRecruits(site) : string.Empty;
        _followers.Visible = isOurs && place.IsSettled;
        _travellers.Visible = isOurs && campaign.TravellersAt(site).Count > 0;
        DressImprove(site, isOurs);
        SmithText.Dress(_equip, campaign, site, isOurs);
        HealerText.Dress(_healers, campaign, site, isOurs);
        StudyText.Dress(_study, campaign, site, isOurs);
        ServiceText.Dress(_scry, campaign, site, isOurs);
        FallenText.Dress(_returns, campaign, site, isOurs);

        // It shows the ways of all their followers, but only next to the followers of their own places. W works everywhere.
        _ways.Visible = _followers.Visible;
        _build.Visible = _build.GetParent<Control>().Visible = isOurs && campaign.BuildingsFor(site).Count > 0;
        _build.Text = place.Kind == PlaceKind.Village ? "Enter village" : "Enter town";
        _build.TooltipText = string.Join('\n', ((string[])
        [
            site.IsResting ? DeedText.Damaged : string.Empty,
            site.UnderWay.Count > 0 ? $"Being built: {ConstructionText.Listed(campaign, site)}." : string.Empty,
        ]).Where(part => part.Length > 0));
        RefreshPeople(site);
        RefreshDeeds(site);

        // What a rogue can do or has done there needs a button or a line more, and the list above the panel has news of it. A castle has much to
        // tell as well. In a window lower than this there would be no room for both.
        const int HighEnough = 600;
        bool hasDeeds = _deeds.Visible || campaign.IsOnWatch(site) || DeedText.AboutPlace(campaign, site, isOld: false).Any();
        _placePanel.Show(
            campaign,
            site,
            WhoseIs(site),
            isOurs ? null : _world.StrengthOfAttack,
            ForecastText.Describe(_world.ForecastAt(site.Position)),
            guard => StateOf(guard, site.Owner),
            recruits: _recruit.Visible && campaign.RecruitsAt(site).Any(unit => unit.TakesFollower),
            hasDeeds,

            // The list has the same warning, and with the largest text a line more here would take its room.
            warning: isOurs && !_dialog.IsCrowded ? ServiceText.AtPlace(_session, site) : string.Empty,
            isCrowded: _dialog.IsCrowded || ((hasDeeds || place.Kind == PlaceKind.Castle) && GetViewport().GetVisibleRect().Size.Y < HighEnough));
    }

    /// <summary>In few words, to go on after the name of a place.</summary>
    private string WhoseIs(Site site) => site.Owner == _session.HumanPlayer ? "yours"
        : site.Owner != Player.Nobody ? $"held by {_session.NameOf(site.Owner)}"
        : _session.View.IsAtPeace(site) ? "at peace"
        : _session.View.DefendersAt(site.Position).Count > 0 ? "guarded" : "unguarded";

    private void Say(string text)
    {
        _message.Text = text;
        _isMessageAway = false;
        PlaceTheMessage();
    }

    private static string Text(string key) => key switch
    {
        TooFar => "This army cannot get any closer this turn. It marches on by itself when you end your turn.",
        "refusal.no-path" => "There is no way to get there.",
        "refusal.at-peace" => "The lord of this castle lives in peace. Nobody can attack or enter it.",
        "refusal.siege" => "The gate of this castle is shut. Nobody can attack it without siege equipment.",
        "refusal.sack" => "Only in the turn in which you take a place can you pillage or raze it.",
        "refusal.riders" => "These riders protect the land of their castle by themselves. Nobody can order them or join them.",
        "refusal.not-your-army" => "You can only move your own armies, and only on your turn.",
        "refusal.battle-pending" => "A battle has to be fought first.",
        "refusal.no-battle" => "There is no battle to fight.",
        "refusal.nobody-marches" => "All squads stay behind. Click on those that should march.",
        "refusal.not-your-place" => "You can only do this at your own places, and only on your turn.",
        "refusal.not-for-hire" => "These troops cannot be recruited.",
        "refusal.hostile" => "Nobody in this town joins you.",
        "refusal.no-recruits" => "More recruits come next turn.",
        "refusal.no-followers" => "No follower is left here to join. Only magical creatures come without one.",
        "refusal.no-building" => "Something has to be built for them first.",
        "refusal.no-gold" => "You do not have enough gold.",
        "refusal.nothing-to-build" => "This cannot be built here.",
        "refusal.stands-already" => "This stands here already, or it is being built.",
        "refusal.no-room-to-build" => "This place is not large enough for that building.",
        "refusal.needs-building" => "Something else has to be built here first.",
        "refusal.not-your-champion" => "Only a champion of your own faction can be the lord.",
        "refusal.has-lord" => "You have a lord already.",
        "refusal.cannot-learn" => "Only a champion of your own can learn.",
        "refusal.nothing-to-learn" => "They have nothing to learn now.",
        "refusal.not-under-way" => "Nobody builds that here.",
        "refusal.cannot-grow" => "This place cannot grow now.",
        "refusal.nobody-leaves" => "Followers only leave villages by themselves.",
        "refusal.unknown-place" => "You do not know that place.",
        "refusal.nobody-lives-there" => "Nobody can live there.",
        "refusal.already-there" => "They are there already.",
        "refusal.not-enough-followers" => "There are not that many followers here.",
        "refusal.cannot-guard" => "The guilds cannot train them as these troops.",
        "refusal.no-room" => "There is not enough room for that many guards there.",
        "refusal.no-work" => "Nobody finds work there.",
        "refusal.no-workplace" => "There is not enough room for that many workers.",
        "refusal.not-a-guard" => "They do not guard this place.",
        "refusal.no-mercenary" => "These mercenaries are not here to be hired.",
        "refusal.not-for-sale" => "Nobody here sells that.",
        "refusal.no-merchant" => "No merchant is here.",
        "refusal.no-champion-here" => "No champion in this army can carry it.",
        "refusal.has-deal" => "You trade at better prices already.",
        "refusal.set-is-gone" => "Somebody wears them already.",
        "refusal.cannot-use-set" => "They would not be better off with these.",
        "refusal.nobody-better-off" => "Nobody in your army here would be better off with that.",
        "refusal.no-army-here" => "You need an army at this place.",
        "refusal.no-smith" => "Nobody here makes that.",
        "refusal.not-for-them" => "Nothing that is made here is for them.",
        "refusal.no-healers" => "No healers work here.",
        "refusal.nobody-wounded" => "Nobody here is wounded.",
        "refusal.healed-today" => "Healers can only help the same squad once in a turn.",
        "refusal.no-school" => "The guild of this champion has no school here.",
        "refusal.not-taught" => "Nobody teaches that here.",
        "refusal.not-at-school" => "They have to be in the town for that.",
        "refusal.studying" => "They are studying something now.",
        "refusal.nothing-more" => "They know all of it already.",
        "refusal.needs-masters" => "This school cannot teach them more of it.",
        "refusal.no-scrying" => "Nothing here lets you see far away.",
        "refusal.scried" => "This town has shown you a spot already. It takes some turns until the next one.",
        "refusal.too-far-to-scry" => "That spot is too far away. Choose one within the ring, or press Esc.",
        "refusal.nobody-fallen" => "None of your champions has fallen.",
        "refusal.nobody-returns" => "Nobody comes back here. That takes a temple.",
        "refusal.other-faith" => "They only come back in a temple of their own faith.",
        "refusal.no-enchanter" => "No Enchanter works here.",
        "refusal.takes-no-gear" => "They keep the weapons and armour that they have.",
        "refusal.has-new-set" => "They put on something as good when the turn ends.",
        "refusal.nothing-better" => "Nobody here can make anything better for them.",
        "refusal.too-tired" => "They have marched too far today.",
        "refusal.damaged" => DeedText.Damaged,
        "refusal.game-over" => "This game is over.",
        _ => key,
    };

    private void BuildInterface()
    {
        // In front of the panels of the map editor, because the questions are in here.
        _interface = new CanvasLayer { Layer = 2 };
        AddChild(_interface);

        _topBar = AddBar(Control.LayoutPreset.TopWide);

        HFlowContainer topRow = new();
        topRow.AddThemeConstantOverride("h_separation", 20);
        topRow.AddThemeConstantOverride("v_separation", 0);
        _message = new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, HorizontalAlignment = HorizontalAlignment.Right };
        _status = new Label();
        _people.Pressed += () => AskAboutPeople(_session.HumanPlayer);
        (_gold, _food, _drink, _armaments, _crystal, _fame) = (new(SignShape.Gold), new(SignShape.Food), new(SignShape.Drink), new(SignShape.Armaments), new(SignShape.Crystal), new(SignShape.Fame));
        _chooseLord = Widgets.LowButton("Choose a lord", AskWhoShouldLead);
        foreach (Control control in (Control[])[_status, _people, _chooseLord, .. Stores, _fame, _message])
        {
            control.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            topRow.AddChild(control);
        }

        _topBar.AddChild(BesideTheMenu(topRow));

        // The panels at the bottom may lie in front of it in a small window.
        _overview = new OverviewMap { FreeArea = AreaBelowTopBar };
        _interface.AddChild(_overview);
        _overview.Hide();
        _turnList = new TurnList { FreeArea = AreaForTurnList, RoomMade = () => _placeBar.IsVisibleInTree() ? _placePanel.RoomMade : 0 };
        _interface.AddChild(_turnList);

        _worldBar = AddBar(Control.LayoutPreset.BottomRight);
        _worldBar.AddToGroup(ExplanationMover.OnTheLeft);
        HBoxContainer sideRow = new();
        _movement = new ProgressBar
        {
            FillMode = (int)ProgressBar.FillModeEnum.BottomToTop,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(16, 0),
            SizeFlagsVertical = Control.SizeFlags.Fill,
        };
        _movement.SetBox("background", new StyleBoxFlat { BgColor = Colors.Black });
        _movement.SetBox("fill", new StyleBoxFlat { BgColor = Sign.OfMarches });
        _details = Widgets.Heading(18);
        _details.CustomMinimumSize = new Vector2(330, 0);
        _details.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _details.MouseFilter = Control.MouseFilterEnum.Stop;
        _traits.AddThemeConstantOverride("separation", 18);
        foreach (SignLabel trait in (SignLabel[])[_strength, _march, _noticed])
        {
            _traits.AddChild(trait);
        }

        _squads = new ArmyCards { Take = Take, Arrange = Arrange, Learn = AskWhatToLearn, Look = LookAtSquad, TakenUp = TellHowToArrange };
        VBoxContainer sideColumn = new();
        sideColumn.AddChild(_details);
        sideColumn.AddChild(_traits);
        _skills = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = Control.MouseFilterEnum.Stop };
        sideColumn.AddChild(_skills);
        _artifacts = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = Control.MouseFilterEnum.Stop };
        sideColumn.AddChild(_artifacts);
        sideColumn.AddChild(_squads);
        _nextArmy = Widgets.Button("Next army (Tab)", SelectNextArmy);
        _stay = Widgets.Button("Stay here (S)", Stay);
        _nextPlace = Widgets.Button("Next place (P)", ShowNextPlace);
        _endTurn = Widgets.Button("End turn (Space)", EndTurn);

        // Whatever is about armies stands right below the army, and the end of the turn in the corner of the screen.
        foreach (Button[] row in (Button[][])[[_stay, _nextArmy], [_nextPlace, _endTurn]])
        {
            HBoxContainer buttons = new();
            foreach (Button button in row)
            {
                button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                buttons.AddChild(button);
            }

            sideColumn.AddChild(buttons);
        }

        sideRow.AddChild(_movement);
        sideRow.AddChild(sideColumn);
        _worldBar.AddChild(sideRow);

        _placeBar = AddBar(Control.LayoutPreset.BottomLeft);
        _placeBar.AddToGroup(ExplanationMover.OnTheRight);
        _worldBar.Resized += ShowWhatIsKept;
        _placeBar.Resized += ShowWhatIsKept;
        VBoxContainer placeColumn = new();
        _placePanel = new PlacePanel { Look = squad => ShowAllAbout(squad, Place!.Owner, Place) };
        placeColumn.AddChild(_placePanel);
        // With large text the buttons go below each other rather than widen the panel.
        HFlowContainer placeButtons = new();
        _recruit = Widgets.Button("Recruit", AskWhomToRecruit);
        _build = Widgets.Button("Enter town", EnterTown);
        _improve = Widgets.Button(string.Empty, AskToImprove);
        _followers = Widgets.Button("Followers", AskAboutFollowers);
        _travellers = Widgets.Button("Travellers", AskAboutTravellers);
        _equip = Widgets.Button("Equip", AskWhomToEquip);
        _healers = Widgets.Button("Healers", AskHealers);
        _study = Widgets.Button("Study", AskWhoStudies);
        _scry = Widgets.Button("Scry", AskWhereToScry);
        _returns = Widgets.Button("Bring back", AskTemple);
        _deeds = Widgets.Button(string.Empty, AskAboutDeeds);

        // Next to the followers. The top line and the bar of the armies have no room left with large text.
        _ways = Widgets.Toggle("On the way (W)", Nothing);
        _ways.Toggled += ShowWays;
        _ways.TooltipText = "Shows on the map where all your followers are going: from where to where, how many, as whom they come to stand "
            + "guard, and the turn in which they arrive. A frame marks a place whose own followers come to guard it.\n"
            + "Those whom you send away to others belong to nobody on the way, so they do not show.";
        _theirPeople = Widgets.Button(string.Empty, () => AskAboutPeople(Place!.Owner));

        // What is done in the town, side by side. With large text one more line would leave no room for the list above it.
        HBoxContainer inTown = new();
        foreach (Button button in (Button[])[_build, _equip, _healers, _study, _scry])
        {
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            inTown.AddChild(button);
        }

        placeColumn.AddChild(inTown);
        placeColumn.AddChild(_theirPeople);
        foreach (Button button in (Button[])[_recruit, _improve, _returns, _followers, _travellers, _ways, _deeds])
        {
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            placeButtons.AddChild(button);
        }

        placeColumn.AddChild(placeButtons);
        _placeBar.AddChild(placeColumn);

        _battleBar = AddBar(Control.LayoutPreset.BottomWide);
        HBoxContainer orders = _orders = new() { Alignment = BoxContainer.AlignmentMode.Center };
        _pause = Widgets.Button("Start (Space)", () => _battleView?.SetPaused(!_battleView.IsPaused));
        _speed = new Label { CustomMinimumSize = new Vector2(60, 0), HorizontalAlignment = HorizontalAlignment.Center };
        orders.AddChild(_pause);
        orders.AddChild(Widgets.Button("Slower", () => ChangeSpeed(-Settings.SpeedStep)));
        orders.AddChild(_speed);
        orders.AddChild(Widgets.Button("Faster", () => ChangeSpeed(Settings.SpeedStep)));
        orders.AddChild(Widgets.Button("Select all (A)", () => _battleView?.SelectAll()));
        Button hold = Widgets.Button("Hold", () => _battleView?.Order(SquadOrder.Hold));
        hold.TooltipText = "(H) The selected squads stay where they are,\nand fight only whoever comes into their reach.";
        orders.AddChild(hold);
        _retreat = Widgets.Button("Retreat", () => _battleView?.Order(SquadOrder.Retreat));
        orders.AddChild(_retreat);
        _automatic = new CheckButton
        {
            Text = "Automatic",
            FocusMode = Control.FocusModeEnum.None,
            TooltipText = "Your captains lead, by the same rules as you and for\nthe same experience. Take over again when you like.",
        };
        _automatic.Toggled += isOn =>
        {
            if (_battleView is not null)
            {
                _battleView.IsAutomatic = isOn;
            }
        };
        orders.AddChild(_automatic);
        _battleBar.AddChild(orders);

        // Above the orders, which stay where they are whoever is selected.
        _actions = new ActionBar(SwapWeapons, SwitchCasting, ChooseSkill);
        _interface.AddChild(_actions);
        _actions.Hide();
        _interface.AddChild(_ourCards = new BattleCards(isOurs: true) { Describe = left => FighterOf(left).Show(left) });
        _interface.AddChild(_theirCards = new BattleCards(isOurs: false) { Describe = left => FighterOf(left).Show(left) });
        _interface.AddChild(_ourReserve);
        _interface.AddChild(_theirReserve);

        AddChild(_largeSheet);
        _townScreen = new TownScreen
        {
            LargeSheet = _largeSheet,
            FreeArea = AreaBelowTopBar,
            PersonOf = (unit, owner, kit, faith) => PersonOf(unit, owner, kit, faith),
            Build = Build,
            Aim = AimAt,
            Grow = Grow,
            CallOff = AskToCallOff,
            KeepEveryone = KeepEveryone,
            RecruitsOf = town => RecruitsFor(town, _townScreen.Refresh),
            Assign = AssignWork,
            FollowersOf = town => FollowersFor(town, Nothing),
            WaysToGuard = (town, followers) => WaysToGuard(town, town, fewest: 1, followers),
            SendElsewhere = (town, followers) => AskWhereToSend(town, followers, Nothing),
            Travellers = AskAboutTravellers,
            Equip = AskWhomToEquip,
            Healers = AskHealers,
            Study = AskWhoStudies,
            Scry = AskWhereToScry,
            BringBack = AskTemple,
            NextTown = ShowNextTown,
            Leave = LeaveTown,
        };
        _interface.AddChild(_townScreen);
        _townScreen.Hide();

        // Last, so that it lies in front of everything else.
        _interface.AddChild(_dialog);
        MindTheWindow();
    }

    /// <summary>A bar along an edge of the screen. Hidden until it is needed, and it grows away from its edge.</summary>
    private PanelContainer AddBar(Control.LayoutPreset edge)
    {
        PanelContainer bar = Widgets.Panel();
        bar.GrowVertical = edge == Control.LayoutPreset.TopWide ? Control.GrowDirection.End : Control.GrowDirection.Begin;
        bar.GrowHorizontal = edge == Control.LayoutPreset.BottomRight ? Control.GrowDirection.Begin : Control.GrowDirection.End;
        _interface.AddChild(bar);
        bar.SetAnchorsAndOffsetsPreset(edge);
        bar.Hide();
        return bar;
    }

    private void Quit()
    {
        SaveQuietly();
        GetTree().Quit();
    }

    /// <summary>For the test.</summary>
    internal SoundPlayer Sounds => _sounds;

    private static void Nothing()
    {
    }
}
