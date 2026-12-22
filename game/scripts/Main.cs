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
    private const string Introduction = "Right-click a tile to see the path, again to go. Build in your capital and free your temple.";
    private const string NoWayOut = "Your troops cannot get away this time.";
    private const string NothingToLoad = "You have not saved a game with F5 yet.";

    /// <summary>What the top bar says in battle while no spell is aimed.</summary>
    internal const string BattleHint = "Drag to select, right-click to move or attack. Space pauses, Home shows all.";

    /// <summary>What others do is seen at this pace, for each tile, and one move for at least so long.</summary>
    private const double OthersTileSeconds = 0.15;
    private const double OthersMoveSeconds = 0.3;

    /// <summary>Between the arrival of an army and the window that tells what it has met.</summary>
    private const double ArrivalSeconds = 0.25;
    private const double BattleReportSeconds = 1.5;

    /// <summary>Why an order is refused when an army has too little movement left.</summary>
    internal const string TooFar = "refusal.no-movement";

    /// <summary>A full army takes two rows.</summary>
    private const int SquadsInARow = 6;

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

    /// <summary>What lies behind the first menu, until a game begins.</summary>
    private StartPicture? _picture;
    private readonly SoundPlayer _sounds = new();
    private BattleView? _battleView;

    /// <summary>The sound with which the last battle has told its result, until the window about it opens.</summary>
    private SoundCue? _resultHeard;
    private TownScreen _townScreen = null!;
    private OverviewMap _overview = null!;

    /// <summary>Both sides of the battle that waits for the player or was fought last, first the one of the player.</summary>
    private Fighters[] _fighters = [];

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
    private Label _artifacts = null!;
    private GridContainer _squads = null!;
    private Label _message = null!;
    private TurnList _turnList = null!;
    private Button _endTurn = null!;
    private ProgressBar _movement = null!;
    private Control _worldBar = null!;
    private Button _nextArmy = null!;
    private Button _stay = null!;
    private Button _nextPlace = null!;
    private Control _placeBar = null!;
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

    // Id of the place that the player looks at, and whether their gold covered the last upkeep.
    private string? _place;
    private bool _isPaid = true;

    private readonly Stills _stills = new();

    /// <summary>What the player has to know about the turns of the others.</summary>
    private readonly List<News> _news = [];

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

        bool isTest = OS.GetCmdlineUserArgs().Contains("--smoke-test");
        if (isTest)
        {
            Settings.UseForTest();
            SmokeTest.KeepAwayFromSaves();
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
        GetTree().Root.SizeChanged += FitToWindow;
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
            _actions.Place(_battleBar);
            PlaceCards(_battleView);
            return;
        }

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
            else if (@event is InputEventKey { Pressed: true, PhysicalKeycode: Key.Home })
            {
                battle.ShowEveryone();
            }
            else if (@event is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: >= Key.Key1 and <= Key.Key9 } digit)
            {
                AimSpell((int)(digit.PhysicalKeycode - Key.Key1));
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

    internal TownScreen TownScreen => _townScreen;

    internal OverviewMap Overview => _overview;

    /// <summary>The squads of the selected army.</summary>
    internal IEnumerable<SquadCard> Squads => _squads.GetChildren().OfType<SquadCard>().Where(card => card.IsVisibleInTree());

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
        new Control[] { _topBar, _turnList, _worldBar, _placeBar, _battleBar, _actions, _ourCards, _theirCards, _dialog.Panel }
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

        // Everything begins in the capital, so that is what the player sees first.
        _place = session.HumanPlaces.FirstOrDefault()?.Id;
        _isPaid = true;
        _goals.Clear();
        _news.Clear();
        _heard.Clear();
        _told.Clear();
        _isWatching = false;
        _arrival = null;
        _isNewTurn = session.LastSaved is null;

        // While the editor waits, the player can also load a real game or begin one on another map.
        _isTrial = _editor is { } editor && editor.Map.Id == session.Map.Id;
        if (_editor is not null)
        {
            _editor.IsOpen = false;
        }

        _picture?.QueueFree();
        _picture = null;
        _world?.QueueFree();
        _battleView?.QueueFree();
        _battleView = null;
        _townScreen.Session = session;
        _townScreen.Hide();
        _world = new WorldView
        {
            Session = session,
            Marching = () => Marching,
            FreeArea = AreaBelowTopBar,
            Panels = () => new Control[] { _worldBar, _placeBar, _overview, _turnList }.Where(panel => panel.IsVisibleInTree()).Select(panel => panel.GetGlobalRect()),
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
        TellNews(LeadOn);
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
            new Choice("Controls (F1)", () => ShowControls(GoOn)),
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
            if (Selected is { } army)
            {
                _world.Show(army.Position);
                ShowGoal();
            }

            News[] news =
            [
                .. _isPaid ? (News[])[] : [new News("Your gold did not cover the upkeep, so nobody healed.")],
                .. _news,
                .. FollowerNews.Describe(_session, _heard).Select(sentence => new News(sentence)),
            ];
            if (_isNewTurn)
            {
                // The top line forgets them with the next click. The list keeps them until the turn ends.
                _isNewTurn = false;
                _told.Clear();
                _told.AddRange(news);
                SaveQuietly(hasJustBegun: true);
            }

            Say(state.Turn == 1 ? $"{_session.Map.Name}. {Introduction}" : string.Join(' ', [$"Turn {state.Turn}.", .. news.Select(item => item.Text)]));
            RefreshTurnList();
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
        }

        void Next() => TellNews(goOn);

        void StopExplaining()
        {
            Settings.Explains = false;
            Next();
        }
    }

    /// <summary>The open question stands aside, and what it is about comes into the middle of the land that shows beside it.</summary>
    private void KeepInView(GridPoint place)
    {
        Vector2 screen = GetViewport().GetVisibleRect().Size;
        float across = _world.ToScreen(place).X;
        _dialog.StandAside(isOnTheLeft: across > screen.X * 0.55f && across < screen.X, beside =>
        {
            Rect2[] bars = [.. new[] { _worldBar, _placeBar }.Where(bar => bar.IsVisibleInTree()).Select(bar => bar.GetGlobalRect()).Where(bar => beside.Intersects(bar))];
            float top = _topBar.Size.Y;
            float bottom = bars.Select(bar => bar.Position.Y).DefaultIfEmpty(beside.End.Y).Min();
            _world.Show(place, new Vector2(beside.GetCenter().X, (top + bottom) / 2) - (GetViewport().GetVisibleRect().Size / 2));
        });
    }

    /// <summary>Every order can set off what the maker of the map has planned. That can even end the game.</summary>
    private void SeeWhatHappened()
    {
        if (_session.HasNews || _session.IsOver)
        {
            WhenArrived(() => TellNews(() =>
            {
                if (_session.IsOver)
                {
                    GoOn();
                }
            }));
        }
    }

    private void ShowJournal() => _dialog.Ask(
        "Journal",
        string.Empty,
        Nothing,
        Widgets.LongText(string.Join("\n\n", Stories.Reverse().Select(entry => $"Turn {entry.Turn}: {entry.Name}\n{entry.Text}"))),
        ("Back", Nothing));

    /// <summary>The part of the journal that tells something.</summary>
    private IEnumerable<(int Turn, string Name, string Text)> Stories => _session.Journal.Where(entry => entry.Text.Length > 0);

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

        if (isOrder)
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
        string found = string.Empty;
        if (view.ArmyAt(tile) is { } army)
        {
            if (army.Owner == _session.HumanPlayer)
            {
                Select(army);
                found = Message;
            }
            else
            {
                found = $"{_session.NameOf(army.Owner)}, strength {view.StrengthOf(army.Squads)}.";
            }
        }

        Say($"{found} {EffectText.PassersThere(view.TravellersOn(tile))}".Trim());
    }

    /// <summary>A right click shows the way of the selected army. A second one on the same tile sends it there.</summary>
    private void OrderTo(GridPoint tile)
    {
        if (Selected is not { } army)
        {
            Say(_session.HumanArmies.Any() ? "Select an army first: click it, or press Tab." : string.Empty);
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
        if (_isWatching || Selected is not { } army)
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
        string[] hints =
        [
            army.Squads.Count > 1 ? "Click on squads below that should stay behind." : string.Empty,
            _session.HumanArmies.Count() > 1 ? "Right-click another army of yours to join it." : string.Empty,
        ];
        Say(string.Join(' ', hints).Trim());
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

    /// <summary>One squad more or less marches. A path on show may look different for those who are left.</summary>
    private void Take(int number, bool isMarching)
    {
        if (Selected is not { } army)
        {
            return;
        }

        // An army cannot leave its only squad behind. The card lights up again.
        int squad = army.Squads[number].Id;
        if (isMarching || army.Squads.Count == 1)
        {
            _staying.Remove(squad);
        }
        else
        {
            _staying.Add(squad);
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

        // The swords at the places compare their guards with those who march.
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
            return new Choice(
                $"{unit.Name}, level {champion.Level}\nwith {others} other {(others == 1 ? "squad" : "squads")}",
                () => Promote(champion),
                Explain(unit, champion.Level, _session.HumanPlayer),
                PersonOf(unit));
        }
    }

    private void Promote(Squad champion)
    {
        CommandResult result = _session.Execute(new PromoteLord(champion.Id));
        Say(result.IsDone ? $"{_session.Content.Units[champion.Unit].Name} is your lord now." : Text(result.Refusal!));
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
        bool takesFollowers = _session.View.RecruitsAt(place).Any(unit => unit.TakesFollower);
        _dialog.Ask(
            $"Recruit: {place.Name}",
            $"You have {EffectText.Gold(_session.View.State.Players[_session.HumanPlayer].Gold)} gold."
                + $"{(takesFollowers ? $" Followers here: {place.Followers}." : string.Empty)} {recruits.Text}"
                + (takesFollowers ? string.Empty : $" {WhoComesHere(place)}"),
            Nothing,
            recruits.Troops,
            recruits.Heroes,
            [
                .. recruits.Races.Where(race => !race.IsShown).Select(race => (race.Name, race.Show)),
                ("Back", Nothing),
            ]);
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
        if (offered.Length == 0)
        {
            return new RecruitChoices(Text("refusal.hostile"), Text("refusal.hostile"), [], [], []);
        }

        return new RecruitChoices(
            left > 0 ? $"Left to recruit this turn: {left}." : "More recruits come next turn.",
            "How many squads can still be recruited here this turn. Each of them takes a follower, except magical creatures. "
                + "A new squad joins the army at this place if there is room, or forms a new one.\nWhat is missing for the others can be built in your towns.",
            [.. offered.Where(unit => unit.Role != UnitRole.Champion).GroupBy(unit => unit.Role).OrderBy(role => role.Key).Select(role => role.Select(Offer).ToList())],
            [.. offered.Where(unit => unit.Role == UnitRole.Champion).Select(Offer)],
            [.. people.Races.Distinct().Where(race => everyone.Any(unit => unit.Race == race)).Select(race => ($"{_session.Content.Races[race].Adjective} troops", race == shown, (Action)(() => Show(race))))]);

        void Show(string race)
        {
            _race = race;
            show();
        }

        Choice Offer(UnitDef unit)
        {
            (int price, Goods needs, int level) = (campaign.PriceAt(place, unit), campaign.NeedsAt(place, unit), campaign.LevelOfRecruits(place, unit));
            string hint = Explain(unit, level, _session.HumanPlayer, needs)
                + (unit.TakesFollower ? "\nTakes a follower, and joins the army here or forms a new one" : "\nJoins the army here or forms a new one");
            string name = level > 1 ? $"{unit.Name}, level {level}" : unit.Name;
            Person person = PersonOf(unit);
            return !campaign.RecruitableTroops(place).Contains(unit) ? new Choice($"{name}\n{MissingFor(place, unit)}", null, hint, person, ChoiceState.Locked)
                : left == 0 ? new Choice($"{name}\ncan join next turn", null, hint, person)
                : !CampaignView.HasFollowerFor(place, unit) ? new Choice($"{name}\nneeds a follower", null, hint, person)
                : new Choice($"{name}\n{price} gold, {Change(campaign.NetIncomeOf(place, unit))} per turn"
                        + (needs == default ? string.Empty : $"\n({EffectText.AmountsInLines(needs)})"),
                    price > gold ? null : () => Recruit(place, unit), hint, person, IsTooDear: price > gold);
        }
    }

    /// <summary>What someone looks like in the colour of the player.</summary>
    private Person PersonOf(UnitDef unit) => PersonOf(unit, _session.HumanPlayer);

    private Person PersonOf(UnitDef unit, int owner)
    {
        Color side = _session.ColorOf(owner);
        FactionDef? faction = _session.FactionOf(owner);
        return new Person(_session.Content.LookOf(unit, faction), side, _stills.Of(_session.Content.PicturesOf(unit, faction), side));
    }

    private void Recruit(Site place, UnitDef unit)
    {
        CommandResult result = _session.Execute(new RecruitSquad(place.Id, unit.Id));
        if (result.IsDone)
        {
            Selected = _session.View.FindArmy(result.Events.OfType<SquadRecruited>().Single().Army);
        }

        Say(result.IsDone ? $"New at {place.Name}: {unit.Name}." : Text(result.Refusal!));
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
        _dialog.Ask(
            $"Followers: {place.Name}",
            followers.Text,
            Nothing,
            [followers.Guards],
            [
                .. followers.CanSend ? [("Send followers", () => AskWhereToSend(place, Math.Max(1, _session.View.IdleAt(place)), AskAboutFollowers))] : ((string, Action)[])[],
                (followers.Switch.Text, followers.Switch.Pressed!),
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
        int arriving = campaign.ArrivingAt(place);
        int idle = campaign.IdleAt(place);
        string sent = place.Settled > 0 ? $", {place.Settled} of them sent here by you" : string.Empty;
        string[] text =
        [
            idle < place.Followers ? $"Followers here: {place.Followers}{sent}. {idle} of them have nothing to do." : $"Here with nothing to do: {idle}{sent}.",
            arriving > 0 ? $"On their way here: {arriving}." : string.Empty,
            $"Guards: {place.Guards.Count}, room for {campaign.RoomAt(place)}.",
            DescribeNewGuards(place),
            isHostile ? "Its people do not go anywhere for you." : WhereTheyGo(),
        ];
        return new FollowerChoices(
            string.Join(' ', text.Where(part => part.Length > 0)),
            "How many squads stand guard here, and for how many there is room. Each of them is one follower.\n"
                + "Instead of a recruit, a guard can join the army here for the same price.",
            place.Followers > 0 && !isHostile,
            [.. place.Guards.Select(Offer)],
            new Choice(isByHand ? "Let them go by themselves" : "Send all of them yourself", () => LeaveFollowersTo(!isByHand, show), isByHand
                ? "At the end of your turns, all followers go to work and on guard by themselves again."
                : "From then on nobody begins to work or goes on guard anywhere until you say so."));

        // Where those go whom nobody has sent.
        string WhereTheyGo()
        {
            PlaceKind kind = campaign.PlaceOf(place).Kind;
            bool hasTown = campaign.State.Sites.Exists(site => site.Owner == player && campaign.PlaceOf(site).Kind == PlaceKind.Town);
            string toWork = isByHand ? string.Empty : hasTown ? "to work at your closest place that has some for them, or else " : "to work at your closest place that has some for them";
            return kind switch
            {
                PlaceKind.Village when place.KeepsEveryone => "Nobody leaves this village by themselves.",
                PlaceKind.Village when toWork.Length == 0 && !hasTown => "They stay here, because you have no town.",
                PlaceKind.Village => $"The village keeps {_session.Content.Rules.Followers.VillageKeeps}, all who work here and all whom you have sent here. The others go {toWork}{(hasTown ? "to your closest town" : string.Empty)}.",
                _ when isByHand => "You send all followers yourself.",
                PlaceKind.Town => $"At the end of your turn, those with nothing to do{(sent.Length > 0 ? " whom you have not sent here" : string.Empty)} go to work at your closest place that has some for them"
                    + (campaign.GuardsFrom(place).Count > 0 ? ", and then where guards are wanted." : ". Nobody goes on guard from a place that trains no troops."),
                _ => "They stay here until you send them on.",
            };
        }

        Choice Offer(Squad guard)
        {
            UnitDef unit = _session.Content.Units[guard.Unit];
            int price = campaign.PriceOf(player, guard);
            string hint = Explain(unit, guard.Level, player, campaign.NeedsOf(player, guard)) + "\nCan join the army here instead of a recruit";
            string name = $"{unit.Name}, level {guard.Level}";
            return campaign.RecruitsLeftAt(place) == 0 ? new Choice($"{name}\ncan join an army next turn", null, hint, PersonOf(unit))
                : new Choice($"{name}\njoins the army: {price} gold, {Change(campaign.NetIncomeOf(place, guard))} per turn", price > gold ? null : () => Enlist(place, guard), hint, PersonOf(unit), IsTooDear: price > gold);
        }
    }

    /// <summary>The followers of the player who come to guard a place. Empty when there are none.</summary>
    private string DescribeNewGuards(Site place) => _session.View.GuardsComingTo(place) is { Count: > 0 } guards
        ? $"On their way to stand guard: {EffectText.Squads(_session.Content, guards)}." : string.Empty;

    /// <summary>As whom followers of one place can stand guard at a place of the player, or what is missing.</summary>
    /// <param name="fewest">How many go at least. Without room for so many nobody can.</param>
    /// <param name="followers">How many go, read once the player has chosen.</param>
    private IEnumerable<Choice> WaysToGuard(Site from, Site to, int fewest, Func<int> followers)
    {
        PlayerView campaign = _session.View;
        string missing = from.Followers < fewest ? "\nneeds a follower" : campaign.FreeRoomAt(to) < fewest ? "\nnot enough room" : string.Empty;
        return campaign.GuardsOffered(from, to).Select(unit => new Choice(
            $"Stand guard as {unit.Name}{missing}",
            missing.Length > 0 ? null : () => Send(from, to, followers(), unit.Id),
            Explain(unit, campaign.LevelOfRecruits(to, unit), _session.HumanPlayer),
            PersonOf(unit)));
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
        _dialog.Ask(
            $"Send followers: {from.Name}",
            $"Followers here: {from.Followers}, and {campaign.IdleAt(from)} of them have nothing to do. When more go, others leave their work. "
                + "At a place of yours they live and stay, or each stands guard as one squad. "
                + "Sent to others, they leave your side and live there for whoever holds it when they arrive.",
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
            string whose = to == from ? "here" : WhoseIs(to);
            int turns = campaign.JourneyTurns(place.Cost);
            return new Choice(
                $"{to.Name}, {whose}\n{turns} {(turns == 1 ? "turn" : "turns")} away",
                () => AskHowToSend(from, to, Widgets.NumberIn(count), back),
                to.Owner == player ? string.Empty : "Nobody sees them on the way, not even you.");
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
                $"Send away: {to.Name}",
                $"{who} of {from.Name} leave your side for good. They make whoever holds {to.Name} stronger when they arrive.",
                AskAgain,
                ("Send them away", () => Send(from, to, followers, null)),
                ("Back", AskAgain));
            return;
        }

        _dialog.Ask(
            $"Send {who}: {to.Name}",
            $"Room for guards there: {campaign.FreeRoomAt(to)} of {campaign.RoomAt(to)} free. Each of them who stands guard is one squad, at the level of recruits there.",
            AskAgain,
            [
                [
                    .. to == from || !campaign.PlaceOf(to).IsSettled ? [] : (Choice[])[new Choice("Live there", () => Send(from, to, followers, null), "They stay there until you send them on or they join an army.", Look: ChoiceState.NotNow)],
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

        Say(result.IsDone ? $"A guard of {place.Name} has joined the army: {_session.Content.Units[guard.Unit].Name}." : Text(result.Refusal!));
        RefreshStatus();
        SeeWhatHappened();
    }

    /// <summary>
    /// Whom the player can hire from the mercenaries who stay at a place of theirs, and what a merchant there offers. They take
    /// no follower and are no recruits of the place.
    /// </summary>
    private void AskAboutTravellers()
    {
        if (Place is not { } place || _isWatching)
        {
            return;
        }

        PlayerView campaign = _session.View;
        int player = _session.HumanPlayer;
        int gold = campaign.State.Players[player].Gold;
        int deal = campaign.State.Players[player].TradeDeal;
        TravellerRules rules = _session.Content.Rules.Travellers;
        bool hasRoom = campaign.CanGatherAt(place);
        Squad[] mercenaries = [.. campaign.MercenariesAt(place)];
        Traveller[] merchants = [.. campaign.MerchantsAt(place)];
        List<Choice> wares = [.. merchants.Select(merchant => merchant.Artifact).OfType<string>().Select(id => _session.Content.Artifacts[id]).Select(Sell)];
        if (merchants.Length > 0)
        {
            wares.Add(deal > 0
                ? new Choice($"Better trade\nfor {deal} more {(deal == 1 ? "turn" : "turns")}", null, "You trade at better prices already.", Look: ChoiceState.NotNow)
                : new Choice(
                    $"Better trade for {rules.TradeTurns} turns\n{rules.TradePrice} gold, {Change(campaign.NetIncomeWithDeal(player))} per turn",
                    rules.TradePrice > gold ? null : () => BuyTrade(place),
                    $"Whatever goods are left over bring more gold, and what is missing costs less: the first {rules.Trade.SurplusStep} left over and the first {rules.Trade.ShortageStep} missing are worth a gold piece each. Food is always worth {rules.Trade.FoodPrice / 100}% of that.",
                    Look: ChoiceState.NotNow,
                    IsTooDear: rules.TradePrice > gold));
        }

        _dialog.Ask(
            $"Travellers: {place.Name}",
            $"You have {EffectText.Gold(gold)} gold. " + string.Join(' ', EffectText.Travellers(_session.Content, campaign.TravellersAt(place)))
                + (mercenaries.Length > 0 && !hasRoom ? " There is no room for anyone else here." : string.Empty),
            Nothing,
            [[.. mercenaries.Select(Hire)], wares],
            ("Back", Nothing));

        Choice Hire(Squad squad)
        {
            UnitDef unit = _session.Content.Units[squad.Unit];
            int price = campaign.WorthOf(squad);
            return new Choice(
                $"{unit.Name}, level {squad.Level}\n{price} gold, {Change(campaign.NetIncomeOf(place, squad))} per turn",
                price > gold || !hasRoom ? null : () => HireMercenary(place, squad),
                Explain(unit, squad.Level, player, campaign.NeedsOf(player, squad)) + "\nTakes no follower, and joins the army here or forms a new one",
                PersonOf(unit),
                IsTooDear: price > gold);
        }

        Choice Sell(ArtifactDef artifact) =>
            new($"{artifact.Name}\n{artifact.Price} gold", artifact.Price > gold ? null : () => BuyArtifact(place, artifact),
                $"{EffectText.Describe(artifact)}\nWaits here for a champion of yours", Look: ChoiceState.NotNow, IsTooDear: artifact.Price > gold);
    }

    private void HireMercenary(Site place, Squad squad)
    {
        CommandResult result = _session.Execute(new HireMercenary(place.Id, squad.Id));
        if (result.IsDone)
        {
            Selected = _session.View.FindArmy(result.Events.OfType<MercenaryHired>().Single().Army);
        }

        Say(result.IsDone ? $"Hired at {place.Name}: {_session.Content.Units[squad.Unit].Name}." : Text(result.Refusal!));
        RefreshStatus();
        SeeWhatHappened();
    }

    private void BuyArtifact(Site place, ArtifactDef artifact)
    {
        CommandResult result = _session.Execute(new BuyArtifact(place.Id, artifact.Id));
        Say(!result.IsDone ? Text(result.Refusal!)
            : result.Events.OfType<ArtifactTaken>().Any() ? $"Bought: {artifact.Name}. A champion of the army here carries it now."
            : $"Bought: {artifact.Name}. It waits at {place.Name} until a champion of yours comes.");
        RefreshStatus();
        SeeWhatHappened();
    }

    private void BuyTrade(Site place)
    {
        CommandResult result = _session.Execute(new BuyTrade(place.Id));
        Say(result.Events.OfType<TradeImproved>().FirstOrDefault() is { } improved ? $"You trade at better prices for {improved.Turns} turns." : Text(result.Refusal!));
        RefreshStatus();
        SeeWhatHappened();
    }

    /// <param name="show">Shows the followers again.</param>
    private void LeaveFollowersTo(bool isByHand, Action show)
    {
        CommandResult result = _session.Execute(new DirectFollowers(isByHand));
        Say(!result.IsDone ? Text(result.Refusal!)
            : isByHand ? "From now on you send all followers yourself. Whoever works goes on until you decide otherwise." : "All followers go to work and on guard by themselves again.");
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
        if (Place is not { } town || _isWatching)
        {
            return;
        }

        HideWorld();
        _townScreen.Show(town);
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

    private string EffectsOf(Site town, BuildingDef building)
    {
        PlayerView campaign = _session.View;
        FactionDef people = campaign.PeopleOf(town);

        // What stands already is part of the income, so a second one would not bring the same.
        string change = town.Buildings.Contains(building.Id) ? string.Empty : $" ({Change(campaign.NetIncomeOf(town, building))})";
        // The first building of a guild also brings its hero.
        bool isFirst = !town.Buildings.Exists(id => _session.Content.Buildings[id].District == building.District);
        string[] troops = [.. campaign.TroopsOf(town).Where(unit => (unit.Building == building.Id || (isFirst && unit.District == building.District))
            && (unit.Race is null || unit.Race == people.LeadingRace)).Select(unit => unit.Name)];
        string[] spells = [.. _session.Content.SpellsOf(campaign.State.Players[town.Owner].Faction.Faith).Where(spell => spell.Building == building.Id).Select(spell => spell.Name)];
        (bool IsPresent, string Text)[] effects =
        [
            (building.Pays, $"+{EffectText.Amounts(building.IncomePerWorker, building.YieldsPerWorker)} per turn from everyone who works in this district{change}"),
            (building.Pays && isFirst, $"Work for up to {campaign.PlaceOf(town).Workplaces} followers"),
            (troops.Length > 0, $"Recruits: {string.Join(", ", troops)}"),
            (spells.Length > 0, $"Spells for all your casters: {string.Join(", ", spells)}"),
            (building.Training > 0, $"Recruits of this district start {building.Training} level higher"),
            (building.Room > 0, $"Room for {building.Room} more squads of guards, each of them a follower"),
            (building.Mana > 0, $"+{building.Mana} mana for all your casters"),
            (building.Needs != default, $"-{EffectText.Amounts(0, building.Needs)} per turn{change}"),
        ];
        return string.Join('\n', effects.Where(effect => effect.IsPresent).Select(effect => effect.Text));
    }

    /// <summary>How much more or less gold the player would have every turn than now, like "-6".</summary>
    private string Change(int income) => Signed(income - _session.View.NetIncomeOf(_session.HumanPlayer));

    private static string Signed(int amount) => $"{amount:+0;-0;0}";

    private void Build(Site place, BuildingDef building)
    {
        CommandResult result = _session.Execute(new ConstructBuilding(place.Id, building.Id));
        Say(result.IsDone ? $"New at {place.Name}: {building.Name}." : Text(result.Refusal!));
        RefreshStatus();
        SeeWhatHappened();
    }

    private void Grow(Site place)
    {
        CommandResult result = _session.Execute(new GrowSettlement(place.Id));
        Say(result.IsDone ? $"{place.Name} has grown: {_session.View.PlaceOf(place).Name}." : Text(result.Refusal!));
        RefreshStatus();
        SeeWhatHappened();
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
            return Text("refusal.no-path");
        }

        PlayerView view = _session.View;
        string time = plan.ReachableSteps == plan.Path.Steps.Count ? "Reachable this turn." : "Takes more than one turn. The army marches on by itself when you end your turn.";
        return !view.IsExplored(tile) ? $"{time} Nobody has seen this land yet, so the way may turn out longer."
            : plan.EndsInBattle ? $"{time} {CompareStrength(marching, view.DefendersAt(tile))}"
                + (view.IsInSight(tile) ? string.Empty : $" That was on turn {view.SeenOn(view.SiteAt(tile)!)}.")
            : view.ArmyAt(tile) is not { } host ? time
            : host.Squads.Count + marching.Count <= _session.Content.Rules.ArmyMaximumSquads ? $"{time} The armies join. Right-click again to go."
            : Text("refusal.army-full");
    }

    private string CompareStrength(List<Squad> ours, List<Squad> theirs) =>
        $"Your strength {_session.View.StrengthOf(ours)}, theirs {_session.View.StrengthOf(theirs)}.";

    private void Travel(Army army, GridPoint tile)
    {
        CommandResult result = _session.Execute(new MoveArmy(army.Id, tile, [.. Marching.Select(squad => squad.Id)]));
        _world.Plan = null;
        _goals.Remove(army.Id);
        if (result.Refusal == TooFar && _staying.Count == 0)
        {
            // It has marched as far as it can, and goes on when the turn ends.
            _goals[army.Id] = tile;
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
        if (stop.Length == 0 && _session.View.State.Pending is null && Selected.Position != tile)
        {
            _goals[Selected.Id] = tile;
            ShowGoal();
        }

        Say(string.Join(' ', [.. DescribeFinds(result), .. result.Events.Select(Rumour).OfType<string>(), stop]));
        if (_session.View.State.Pending is { } battle)
        {
            WhenArrived(() => OfferBattle(battle));
        }
        else
        {
            SeeWhatHappened();
        }
    }

    private IEnumerable<string> DescribeFinds(CommandResult result) =>
        result.Events.OfType<ArtifactTaken>().Where(taken => taken.Player == _session.HumanPlayer)
            .Select(taken => $"You find an artifact. {EffectText.Describe(_session.Content.Artifacts[taken.Artifact])}.");

    /// <summary>Why an army did not go on, although it could.</summary>
    private string Explain(ArmyHalted halted) =>
        _session.View.ArmyAt(halted.Sighted) is { } army
            ? $"Your army has stopped. {_session.NameOf(army.Owner)} in sight, strength {_session.View.StrengthOf(army.Squads)}."
            : $"Your army has stopped. The guards are stronger than you knew, strength {_session.View.StrengthOf(_session.View.DefendersAt(halted.Sighted))}.";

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
        _sounds.Play(SoundCue.Battle);
        _dialog.Ask(
            isOurAttack ? "Battle!" : attacker.Owner == Player.Nobody ? "Creatures attack you!" : $"{_session.NameOf(attacker.Owner)} attacks you!",
            "Lead the fight yourself, or let your captains do it. Both follow the same rules and give the same experience."
                + (isOurAttack || campaign.CanFlee(Battle.Defender) ? string.Empty : $"\n{NoWayOut}"),
            null,
            Above(_fighters.Select(side => side.Show())),
            ("Fight", () => BeginBattle(isOurAttack ? Battle.Attacker : Battle.Defender, (attacker.Owner, campaign.OwnerAt(battle.Target)))),
            ("Automatic", () => ShowResult(_session.Execute(new FightAutomatically()))));
        KeepInView(battle.Target);
    }

    /// <summary>First the side of the player.</summary>
    private Fighters[] SidesOf(PendingBattle battle)
    {
        Army attacker = _session.View.FindArmy(battle.AttackingArmy)!;
        List<Squad> defenders = _session.View.DefendersAt(battle.Target);
        int defender = _session.View.OwnerAt(battle.Target);
        return attacker.Owner == _session.HumanPlayer
            ? [FightersOf("Your side", attacker.Squads, attacker.Owner), FightersOf(defender == Player.Nobody ? "The others" : _session.NameOf(defender), defenders, defender)]
            : [FightersOf("Your side", defenders, defender), FightersOf(attacker.Owner == Player.Nobody ? "The others" : _session.NameOf(attacker.Owner), attacker.Squads, attacker.Owner)];
    }

    private Fighters FightersOf(string name, List<Squad> squads, int owner)
    {
        return new(name, _session.View.StrengthOf(squads), [.. squads.Select(FighterOf)]);

        Fighter FighterOf(Squad squad)
        {
            // Whoever leads and whatever gives mana can be another one after the battle.
            UnitDef unit = _session.Content.Units[squad.Unit];
            int fullMana = _session.View.FullMana(owner, squad);
            bool isLord = IsLord(squad, owner);
            return new Fighter(SquadLeft.Of(squad), now => (
                StateOf(unit, now, owner, fullMana, isLord),
                Explain(unit, now.Level, owner, now: Describe(unit, now, owner, isLord))));
        }
    }

    /// <summary>What a squad can do, and what the culture and races of its side change about it.</summary>
    /// <param name="owner">Whom it fights for, or would fight for.</param>
    /// <param name="needs">Goods that it needs every turn, if they matter here.</param>
    /// <param name="now">See <see cref="EffectText.Describe(GameRules, UnitDef, int, Goods, string, IReadOnlyList{SquadChange})"/>.</param>
    private string Explain(UnitDef unit, int level, int owner, Goods needs = default, string now = "") => EffectText.Describe(
        _session.Content.Rules, unit, level, needs, now, owner == Player.Nobody ? null : _session.Content.ChangesOf(_session.View.State.Players[owner].Faction, unit));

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
            SeenArea = () => AreaBetweenBars().GrowSide(Side.Bottom, _actions.Height),
            LandAround = LandAround,
            Place = view.SiteAt(place) is { } site ? view.PlaceOf(site).Appearance : null,
            Houses = view.SiteAt(place)?.Houses ?? default,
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
        _retreat.TooltipText = _retreat.Disabled ? NoWayOut
            : side == Battle.Defender && _session.View.SiteAt(_session.View.State.Pending!.Target) is { Guards.Count: > 0 } ? "Guards who leave the field are lost."
            : string.Empty;
        RefreshBattleBar();
        Say(BattleHint);

        Land LandAround(int x, int y)
        {
            TerrainDef terrain = view.Map.TerrainAt(view.Map.Grid.Wrap(new GridPoint(place.X + x, place.Y + y)));
            return new Land(new Color(terrain.Color), terrain.Shape, 0, IsUnknown: terrain == PlayerView.Unexplored);
        }
    }

    /// <summary>What there was of a squad before the battle, and what its card shows.</summary>
    private Fighter FighterOf(SquadLeft left) => _fighters.SelectMany(side => side.Squads).First(fighter => fighter.Before.Squad == left.Squad);

    /// <summary>The cards of both sides stand in the row above the orders, with the actions of the selected squads between them.</summary>
    private void PlaceCards(BattleView view)
    {
        _ourCards.Refresh(view);
        _theirCards.Refresh(view);
        view.OnCard = _ourCards.Hovered ?? _theirCards.Hovered;
        float top = _battleBar.Position.Y - _actions.Height;
        float middle = _battleBar.Size.X / 2;
        (float left, float right) = _actions.Visible ? (_actions.Position.X, _actions.Position.X + _actions.Size.X) : (middle, middle);
        _ourCards.Place(new Rect2(0, top, left, _actions.Height));
        _theirCards.Place(new Rect2(right, top, _battleBar.Size.X - right, _actions.Height));
    }

    /// <summary>Nobody buys anything in a battle, so what the top line says about it gets all of the room.</summary>
    private void ShowStores(bool isVisible)
    {
        foreach (Control store in (Control[])[.. Stores, _fame])
        {
            store.Visible = isVisible;
        }
    }

    /// <summary>Between the top bar and the actions above the battle bar, so that nothing covers the battlefield.</summary>
    private Rect2 AreaBetweenBars()
    {
        Vector2 screen = GetViewport().GetVisibleRect().Size;
        return new Rect2(0, _topBar.Size.Y, screen.X, screen.Y - _topBar.Size.Y - _battleBar.Size.Y - _actions.Height);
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
        string title = BattleView.ResultOf(battle.Outcome, side);
        Dictionary<int, SquadLeft> left = battle.Left.ToDictionary(squad => squad.Squad);

        PlayResult(BattleView.CueOf(battle.Outcome, side));

        int risen = _fighters[0].RisenWith(left);
        string[] lines =
        [
            .. DescribePlaces(result),
            DescribeEscape(result, battle),
            DescribeExperience(wasOurAttack ? battle.AttackerExperience : battle.DefenderExperience),
            risen > 0 ? $"Squads that gained a level: {risen}." : string.Empty,
            wasOurAttack && battle.Loot > 0 ? $"You find {battle.Loot} gold." : string.Empty,
            .. DescribeFinds(result),
            .. result.Events.Select(Rumour).OfType<string>(),
            .. FollowerNews.Describe(_session, result.Events),
        ];
        _dialog.Ask(title, string.Join('\n', lines.Where(line => line.Length > 0)), GoOn, Above(_fighters.Select(side => side.ShowWith(left))), ("Continue", GoOn));
        KeepInView(battle.Target);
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

    /// <summary>The places that a battle has brought or cost the player, and what a new one brings every turn.</summary>
    private IEnumerable<string> DescribePlaces(CommandResult result)
    {
        foreach (SiteTaken taken in result.Events.OfType<SiteTaken>())
        {
            Site site = _session.View.State.Sites.Single(site => site.Id == taken.Site);
            if (_session.View.PlaceOf(site).Kind == PlaceKind.Lair)
            {
                // Nobody stays there, so it is about what they found.
                continue;
            }

            if (taken.From == _session.HumanPlayer)
            {
                yield return $"Lost: {site.Name}.";
            }
            else if (taken.To == _session.HumanPlayer)
            {
                string brings = EffectText.Amounts(_session.View.IncomeOf(site), _session.View.YieldsOf(site));
                yield return brings.Length > 0 ? $"Yours now: {site.Name}. It brings {brings} per turn." : $"Yours now: {site.Name}.";
            }
        }
    }

    /// <summary>Whether an army of this battle has got away beaten. Empty if nobody has.</summary>
    private string DescribeEscape(CommandResult result, BattleResolved battle)
    {
        // The winner moves onto the tile where the others have been.
        if (!result.Events.OfType<ArmyMoved>().Any(moved => moved.From == battle.Target))
        {
            return string.Empty;
        }

        return battle.Attacker == _session.HumanPlayer ? "The beaten army has got away. Yours can go on in the next turn." : "Your army has got away. Whoever has beaten it rests until their next turn.";
    }

    /// <summary>Squads of a faction with several races learn more slowly than its champions, and a lord learns faster. Empty when nobody learns anything.</summary>
    private string DescribeExperience(int each)
    {
        int ordinary = FixedMath.ApplyBasisPoints(each, _session.View.ExperienceShareOf(_session.HumanPlayer));
        int lord = each + FixedMath.ApplyBasisPoints(each, _session.Content.Rules.Lord.Experience);
        return each == 0 ? string.Empty : ordinary == each
            ? $"Each surviving squad gains {each} experience, a lord {lord}."
            : $"Each surviving champion gains {each} experience, a lord {lord}, every other squad {ordinary}.";
    }

    /// <summary>What everybody hears of, wherever it happens. Null for all the rest.</summary>
    private string? Rumour(CampaignEvent happened) => happened switch
    {
        LordFell fell when fell.Player == _session.HumanPlayer => "Your lord has fallen.",
        LordFell fell => $"The lord of {_session.NameOf(fell.Player)} has fallen.",
        PlayerDefeated beaten => $"{_session.NameOf(beaten.Player)} is out of the game.",
        _ => null,
    };

    private void ShowEnd()
    {
        CampaignState state = _session.View.State;
        bool isByPlan = state.Events.Exists(happened => happened.Then.Ending != EventEnding.None);
        string fate = isByPlan ? "You have missed the goal of this map." : "You have neither an army nor a town whose people join you.";
        (string title, string text) = state.Winner switch
        {
            null => ("You have lost", $"{fate} Your rivals fight on."),
            Player.Nobody => ("Nobody has won", "The last armies destroyed each other."),
            { } winner when winner == _session.HumanPlayer => ("You have won", isByPlan ? "You have reached the goal of this map." : "None of your rivals is left."),
            { } winner when state.Players[_session.HumanPlayer].IsDefeated => ("You have lost", $"{fate} {_session.NameOf(winner)} rules."),
            { } winner => ("You have lost", $"{_session.NameOf(winner)} has reached the goal of this map first."),
        };
        PlayResult(state.Winner == _session.HumanPlayer ? SoundCue.Victory : SoundCue.Defeat);
        _session.DeleteAutoSave();
        int? ruler = state.Winner switch
        {
            Player.Nobody => null,
            { } winner => winner,
            _ => state.Players.FindIndex(player => !player.IsDefeated) is >= 0 and int standing ? standing : null,
        };
        _dialog.Ask(
            title,
            $"{text} The game ended on turn {state.Turn}.",
            null,
            new EndPicture(_session.Content, state.Players, ruler, isBright: state.Winner == _session.HumanPlayer),
            [
                .. BackToTheEditor,
                ("New game", () => NewGame(GoOn)),
                ("Load (F9)", Load),
                (Dialog.Quit, Quit),
            ]);
    }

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

    private void Load(string file) => _dialog.Try("Loading failed", () => GameSession.Load(file), StartSession, GoOn);

    /// <summary>Ends the turn, or asks first while armies could still do something that nobody has told them.</summary>
    private void EndTurn()
    {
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
            idle.Count == 1 ? "One army can still move." : $"{idle.Count} armies can still move.",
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
        KeepInView(shown.Position);
    }

    /// <summary>
    /// Whether an army waits for an order. One that has a goal does not, because it marches on by itself or cannot get any closer
    /// this turn. Only an attack waits for the player.
    /// </summary>
    private bool IsIdle(Army army)
    {
        PlayerView view = _session.View;
        if (_goals.TryGetValue(army.Id, out GridPoint goal))
        {
            return goal != army.Position && view.PlanTravel(army, goal) is { } plan && IsAttack(plan);
        }

        // The same goes for a way that is only shown so far, and begins with a step for which too little movement is left.
        bool isMarkedTooFar = army.Id == Selected?.Id && _world.Plan is { ReachableSteps: 0 };
        return !isMarkedTooFar && CampaignView.MovementLeft(army.Squads) > 0
            && Torus.Directions.Select(step => view.Map.Grid.Offset(army.Position, step))
                .Any(tile => view.Map.TerrainAt(tile).IsPassable && view.PlanTravel(army, tile) is { Path.Steps.Count: 1, ReachableSteps: 1 });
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
            _news.Clear();
            _heard.Clear();
            _told.Clear();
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

        // Of the army on show, those whom the player told to stay do.
        List<Squad> marching = id == Selected?.Id ? Marching : army.Squads;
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
        if (_session.View.FindArmy(id) is not { } there || there.Position == goal)
        {
            _goals.Remove(id);
        }

        ArmyHalted? halted = result.Events.OfType<ArmyHalted>().SingleOrDefault();
        string news = string.Join(' ', [.. DescribeFinds(result), .. result.Events.Select(Rumour).OfType<string>(), halted is null ? string.Empty : Explain(halted)]).Trim();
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
        SeeWhatHappened();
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
                return BattleReportSeconds;
            case SiteTaken taken when taken.From == _session.HumanPlayer && _session.View.PlaceOf(SiteNamed(taken.Site)).Kind != PlaceKind.Lair:
                _news.Add(new News($"Lost: {SiteNamed(taken.Site).Name}.", SiteNamed(taken.Site).Position));
                break;
            case LairFilled filled when filled.From == _session.HumanPlayer:
                _news.Add(new News($"New creatures: {SiteNamed(filled.Site).Name}.", SiteNamed(filled.Site).Position));
                break;
            case TravellerArrived arrived when arrived.Player == _session.HumanPlayer:
                // Only the owner of the place hears of them. It is theirs, unless they have lost it since.
                Site? visited = _session.View.State.Sites.Find(site => site.Id == arrived.Site);
                _news.Add(new News(
                    $"{(arrived.Kind == TravellerKind.Mercenaries ? "Mercenaries" : "A merchant")} came to {visited?.Name ?? "one of your places"}, until turn {arrived.Leaves - 1}.",
                    visited?.Position));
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

    private void Save() => Say(!CanSave ? "You can save on your own turn and before a battle."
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
                ("Controls (F1)", () => ShowControls(OpenMenu)),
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
                : $"Your rivals earn {_session.IncomeOfRivals}% of what the same places would pay you.") + (savesAtTheEnd ? string.Empty : $"\n{LastSave}"),
            Nothing,
            [
                ("Back", Nothing),
                .. BackToTheEditor,
                .. Stories.Any() ? [("Journal", ShowJournal)] : ((string, Action)[])[],
                ("Save (F5)", Save),
                ("Load (F9)", Load),
                ("New game", () => NewGame(Nothing)),
                ("Controls (F1)", () => ShowControls(OpenMenu)),
                ("Options", () => ShowOptions(OpenMenu)),
                savesAtTheEnd ? (Dialog.SaveAndQuit, SaveAndQuit) : (Dialog.Quit, Quit),
            ]);
    }

    private void ScaleInterface(double by, Action back)
    {
        // Starts from the size on the screen, so that every press shows an effect when the window limits it.
        Settings.InterfaceScale = GetTree().Root.ContentScaleFactor + by;
        FitToWindow();
        ShowOptions(back);
    }

    private void ShowControls(Action back)
    {
        _dialog.Ask("Controls", string.Empty, back, Controls.Show(isBattle: _battleView is not null), (HowToPlay.Title, ShowHowToPlay), ("Back", back));
        _dialog.AnswerByEnter(back);

        void ShowHowToPlay() => _dialog.Ask(HowToPlay.Title, string.Empty, Again, HowToPlay.Show(), ("Back", Again));

        void Again() => ShowControls(back);
    }

    private void ShowOptions(Action back)
    {
        _dialog.Ask(
            "Options",
            "Everything is saved as soon as you change it.",
            back,
            ("Larger text", () => ScaleInterface(0.25, back)),
            ("Smaller text", () => ScaleInterface(-0.25, back)),
            ($"Louder, now {Settings.Volume}%", () => Change(() => Settings.Volume += 10)),
            ("Quieter", () => Change(() => Settings.Volume -= 10)),
            ($"Full screen: {OnOrOff(Settings.IsFullScreen)} (F11)", () => Change(ToggleFullScreen)),
            ($"Ask before a turn ends while armies can move: {OnOrOff(Settings.AsksBeforeEndTurn)}", () => Change(() => Settings.AsksBeforeEndTurn = !Settings.AsksBeforeEndTurn)),
            ($"Explain the game while you play: {OnOrOff(Settings.Explains)}", () => Change(() => Settings.Explains = !Settings.Explains)),
            ("Back", back));

        static string OnOrOff(bool isOn) => isOn ? "on" : "off";

        void Change(Action change)
        {
            change();
            ShowOptions(back);
        }
    }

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

    private static void ToggleFullScreen()
    {
        Settings.IsFullScreen = !Settings.IsFullScreen;
        ShowWindowMode();
    }

    /// <summary>This full screen is a window without a frame. The other kind, which the computer calls exclusive, makes switching to other programs slow.</summary>
    private static void ShowWindowMode() =>
        DisplayServer.WindowSetMode(Settings.IsFullScreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);

    /// <summary>
    /// On a full screen the mouse stays inside while the player looks at the map or a battle, because it would leave for a second
    /// screen where it should move the view. Any message or menu sets it free, and so does switching to another program.
    /// </summary>
    private void KeepMouse()
    {
        Input.MouseModeEnum wanted = Settings.IsFullScreen && !_dialog.Visible ? Input.MouseModeEnum.Confined : Input.MouseModeEnum.Visible;
        if (Input.MouseMode != wanted && DisplayServer.HasFeature(DisplayServer.Feature.Mouse))
        {
            Input.MouseMode = wanted;
        }
    }

    private void FitToWindow()
    {
        Window window = GetTree().Root;
        float most = Math.Min(window.Size.X / SmallestLayout.X, window.Size.Y / SmallestLayout.Y);
        window.ContentScaleFactor = Math.Min((float)Settings.InterfaceScale, most);
    }

    private void ChangeSpeed(double by)
    {
        Settings.BattleSpeed += by;
        RefreshBattleBar();
    }

    private void AimSpell(int number)
    {
        if (_battleView?.Aim(number) is { } spell)
        {
            Say($"{spell.Name}: click on {(spell.Target == SpellTarget.Friend ? "one of your squads" : "an enemy squad")}, or right-click to put it away.");
        }
    }

    /// <summary>The order that the interface calls Swap Weapons: the selected shooters fight hand to hand, or shoot again.</summary>
    private void SwapWeapons() => _battleView?.SwitchHandToHand();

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
        _status.Text = $"Turn {state.Turn}    {_session.NameOf(_session.HumanPlayer)}";
        RefreshGoods(human.Gold);
        RefreshFame();
        _chooseLord.Visible = human.Lord is null && _session.View.ChampionsOf(_session.HumanPlayer).Count > 0;
        _nextArmy.Visible = _session.HumanArmies.Count() > 1;
        _stay.Visible = Selected is not null;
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
        _details.Text = Selected is not { } army ? "You have no army. Recruit one in a town."
            : marching.Count == 0 ? "Everyone stays."
            : marching.Count < squads.Count ? $"{marching.Count} of {squads.Count} squads march"
            : Capitalized(NameOf(army));
        _traits.Visible = marching.Count > 0;
        if (marching.Count > 0)
        {
            int tiles = movement / Torus.StraightStep;
            string noticed = EffectText.Away(_session.View.VisibilityOf(marching));
            _strength.Text = $"{_session.View.StrengthOf(marching)}";
            _strength.TooltipText = "Strength: who has more of it should win a battle. Swords beside the name of a place compare its guards with your army: one if they are weaker, two if they are about as strong, three if they are stronger.";
            _march.Text = $"{tiles} of {fullMovement / Torus.StraightStep}";
            _march.TooltipText = $"Movement: this army can still cross {tiles} tiles of open ground in this turn. Woods, hills and marshes cost more.";
            _noticed.Text = noticed.Split(' ')[0];
            _noticed.TooltipText = $"Others see this army from {noticed}. The more squads it has, the farther. Nobody sees it from beyond their own sight.";
        }

        IReadOnlyList<ArtifactDef> artifacts = _session.View.ArtifactsOf(squads);
        _artifacts.Visible = artifacts.Count > 0;
        _artifacts.Text = $"Artifacts: {string.Join(", ", artifacts.Select(artifact => artifact.Name))}";
        _artifacts.TooltipText = string.Join('\n', artifacts.Select(EffectText.Describe));
        while (_squads.GetChildCount() < squads.Count)
        {
            AddSquadCard();
        }

        for (int number = 0; number < _squads.GetChildCount(); number++)
        {
            SquadCard card = _squads.GetChild<SquadCard>(number);
            card.Visible = number < squads.Count;
            if (card.Visible)
            {
                Squad squad = squads[number];
                UnitDef unit = _session.Content.Units[squad.Unit];
                bool isMarching = !_staying.Contains(squad.Id);
                card.SetPressedNoSignal(isMarching);
                card.Show(StateOf(squad, _session.HumanPlayer));
                string now = Describe(unit, SquadLeft.Of(squad), _session.HumanPlayer, IsLord(squad, _session.HumanPlayer));
                card.TooltipText = Explain(unit, squad.Level, _session.HumanPlayer, _session.View.NeedsOf(_session.HumanPlayer, squad), now)
                    + (squads.Count == 1 ? string.Empty : isMarching ? "\nA click leaves this squad behind when the army marches." : "\nStays here when the army marches. A click takes it along.");
            }
        }

        RefreshTurnList();
    }

    private bool IsLord(Squad squad, int owner) => owner != Player.Nobody && squad.Id == _session.View.State.Players[owner].Lord;

    private SquadState StateOf(Squad squad, int owner) =>
        StateOf(_session.Content.Units[squad.Unit], SquadLeft.Of(squad), owner, _session.View.FullMana(owner, squad), IsLord(squad, owner));

    private SquadState StateOf(UnitDef unit, SquadLeft now, int owner, int fullMana, bool isLord) => new(
        PersonOf(unit, owner),
        now.Level,
        unit.Figures > 1 ? now.Figures : 0,
        now.Health / (float)FullHealth(unit, now.Level),
        fullMana > 0 ? Math.Min(1, now.Mana / (float)fullMana) : null,
        isLord);

    private int FullHealth(UnitDef unit, int level) => Combat.AtLevel(_session.Content.Rules, unit, unit.Health, level) * unit.Figures;

    /// <summary>Every balance with its worth in gold, and how the gold changes every turn with all of that in it.</summary>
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
            label.ShowBalance(made - needed, worth);
            label.TooltipText = $"{use} Every turn you make {made} and need {needed}.\n" + (made == needed ? "That is just enough."
                : made > needed ? $"What is left over brings {worth} gold per turn. The first {rules.SurplusStep} are worth a gold piece each, all others less and less."
                : $"What is missing costs {-worth} gold per turn. The first {rules.ShortageStep} cost a gold piece each, all others more and more.") + compared;
        }

        void ShowFood()
        {
            int left = yields.Food - needs.Food;
            int worth = Trade.GoldForFood(rules, left);
            Hunger hunger = view.HungerOf(player);
            _food.ShowBalance(left, worth);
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
        Site[] places = [.. view.State.Sites.Where(site => site.Owner == player)];
        bool hasVillage = Array.Exists(places, site => view.PlaceOf(site).Kind == PlaceKind.Village);
        FollowerRules rules = _session.Content.Rules.Followers;
        _fame.Text = $"{view.FameOf(player)}";
        _fame.TooltipText = $"Fame: your places bring it. Each turn, every {rules.Fame} points of it bring a new follower to one of your villages. "
            + (hasVillage ? $"A village keeps {rules.VillageKeeps} and all who work there. The others go to work elsewhere or to your closest town, unless you let nobody leave." : "You have no village, so nobody new comes.")
            + $"\nFollowers: {places.Sum(site => site.Followers)} in your places, {view.WorkOf(player).Sum(industry => industry.Workers)} of them at work, {places.Sum(site => site.Guards.Count)} on guard, {view.State.Journeys.Sum(journey => journey.Followers)} on their way."
            + " W shows where they are going."
            + " Every squad and hero that you recruit takes one, except magical creatures."
            + (view.State.Players[player].DirectsFollowers ? "\nYou send all followers yourself, inside a town or with the Followers button of a place."
                : "\nAt the end of your turn, followers with nothing to do go to work elsewhere, and then where guards are wanted. You can also send them yourself, inside a town or with the Followers button of a place.");
    }

    /// <summary>What there is of a squad, to go on after its name and level.</summary>
    private string Describe(UnitDef unit, SquadLeft now, int owner, bool isLord) =>
        (!isLord ? string.Empty : owner == _session.HumanPlayer ? ", your lord" : ", their lord")
            + (now.Figures == 0 ? ": lost" : ": "
                + (unit.Figures > 1 ? $"{now.Figures} of {unit.Figures}, " : string.Empty)
                + $"{now.Health * 100L / FullHealth(unit, now.Level)}% health"
                + (unit.Mana > 0 ? $", {now.Mana} mana" : string.Empty));

    private void AddSquadCard()
    {
        int number = _squads.GetChildCount();
        SquadCard card = new(isChoice: true, isLarge: true);
        card.Toggled += isMarching => Take(number, isMarching);
        _squads.AddChild(card);
    }

    private void RefreshPlace()
    {
        _placeBar.Visible = Place is not null && _worldBar.Visible;
        if (Place is not { } site)
        {
            return;
        }

        PlayerView campaign = _session.View;
        PlaceDef place = campaign.PlaceOf(site);
        bool isOurs = site.Owner == _session.HumanPlayer;
        _recruit.Visible = isOurs && campaign.RecruitsAt(site).Count > 0 && place.Recruits > 0;
        _recruit.Disabled = campaign.RecruitsLeftAt(site) == 0;
        _recruit.TooltipText = _recruit.Disabled ? "More recruits come next turn." : string.Empty;
        _followers.Visible = isOurs && place.IsSettled;
        _travellers.Visible = isOurs && campaign.TravellersAt(site).Count > 0;

        // It shows the ways of all their followers, but only next to the followers of their own places. W works everywhere.
        _ways.Visible = _followers.Visible;
        _build.Visible = isOurs && campaign.BuildingsFor(site).Count > 0;
        _build.Text = place.Kind == PlaceKind.Village ? "Enter village" : "Enter town";
        _build.TooltipText = site.HasBuilt ? "It can build again next turn." : string.Empty;
        _placePanel.Show(
            campaign,
            site,
            WhoseIs(site),
            isOurs ? null : _world.StrengthOfAttack,
            guard => StateOf(guard, site.Owner),
            recruits: _recruit.Visible && campaign.RecruitsAt(site).Any(unit => unit.TakesFollower));
    }

    /// <summary>In few words, to go on after the name of a place.</summary>
    private string WhoseIs(Site site) => site.Owner == _session.HumanPlayer ? "yours"
        : site.Owner != Player.Nobody ? $"held by {_session.NameOf(site.Owner)}"
        : _session.View.DefendersAt(site.Position).Count > 0 ? "guarded" : "unguarded";

    private void Say(string text)
    {
        _message.Text = text;
        _message.Visible = text.Length > 0;
    }

    private static string Text(string key) => key switch
    {
        TooFar => "This army cannot get any closer this turn. It marches on by itself when you end your turn.",
        "refusal.no-path" => "There is no way to get there.",
        "refusal.not-your-army" => "You can only move your own armies, and only on your turn.",
        "refusal.battle-pending" => "A battle has to be fought first.",
        "refusal.no-battle" => "There is no battle to fight.",
        "refusal.army-full" => "There is not enough room for everyone there.",
        "refusal.nobody-marches" => "All squads stay behind. Click on those that should march.",
        "refusal.not-your-place" => "You can only do this at your own places, and only on your turn.",
        "refusal.not-for-hire" => "These troops cannot be recruited.",
        "refusal.hostile" => "Nobody in this town joins you.",
        "refusal.no-recruits" => "More recruits come next turn.",
        "refusal.no-followers" => "No follower is left here to join. Only magical creatures come without one.",
        "refusal.no-building" => "Something has to be built for them first.",
        "refusal.no-gold" => "You do not have enough gold.",
        "refusal.nothing-to-build" => "This cannot be built here.",
        "refusal.not-your-champion" => "Only a champion of your own faction can be the lord.",
        "refusal.has-lord" => "You have a lord already.",
        "refusal.has-built" => "This place has already built something this turn.",
        "refusal.cannot-grow" => "This place stays as large as it is.",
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
        "refusal.has-deal" => "You trade at better prices already.",
        "refusal.game-over" => "This game is over.",
        _ => key,
    };

    private void BuildInterface()
    {
        // In front of the panels of the map editor, because the questions are in here.
        _interface = new CanvasLayer { Layer = 2 };
        AddChild(_interface);

        _topBar = AddBar(Control.LayoutPreset.TopWide);

        // With large text or in a small window the message goes to a line of its own.
        HFlowContainer topRow = new();
        topRow.AddThemeConstantOverride("h_separation", 20);
        topRow.AddThemeConstantOverride("v_separation", 0);
        _message = new Label
        {
            CustomMinimumSize = new Vector2(300, 0),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Right,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _status = new Label();
        (_gold, _food, _drink, _armaments, _crystal, _fame) = (new(SignShape.Gold), new(SignShape.Food), new(SignShape.Drink), new(SignShape.Armaments), new(SignShape.Crystal), new(SignShape.Fame));
        _chooseLord = Widgets.Button("Choose a lord", AskWhoShouldLead);
        foreach (Control control in (Control[])[_status, _chooseLord, .. Stores, _fame, _message])
        {
            topRow.AddChild(control);
        }

        _topBar.AddChild(topRow);

        // The panels at the bottom may lie in front of it in a small window.
        _overview = new OverviewMap { FreeArea = AreaBelowTopBar };
        _interface.AddChild(_overview);
        _overview.Hide();
        _turnList = new TurnList { FreeArea = AreaForTurnList };
        _interface.AddChild(_turnList);

        _worldBar = AddBar(Control.LayoutPreset.BottomLeft);
        HBoxContainer sideRow = new();
        _movement = new ProgressBar
        {
            FillMode = (int)ProgressBar.FillModeEnum.BottomToTop,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(16, 0),
            SizeFlagsVertical = Control.SizeFlags.Fill,
        };
        _movement.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = Colors.Black });
        _movement.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = new Color("6cc24a") });
        _details = Widgets.Heading(18);
        _details.CustomMinimumSize = new Vector2(330, 0);
        _details.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _traits.AddThemeConstantOverride("separation", 18);
        foreach (SignLabel trait in (SignLabel[])[_strength, _march, _noticed])
        {
            _traits.AddChild(trait);
        }

        _squads = new GridContainer { Columns = SquadsInARow };
        VBoxContainer sideColumn = new();
        sideColumn.AddChild(_details);
        sideColumn.AddChild(_traits);
        _artifacts = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = Control.MouseFilterEnum.Stop };
        sideColumn.AddChild(_artifacts);
        sideColumn.AddChild(_squads);
        _nextArmy = Widgets.Button("Next army (Tab)", SelectNextArmy);
        _stay = Widgets.Button("Stay here (S)", Stay);
        _nextPlace = Widgets.Button("Next place (P)", ShowNextPlace);
        _endTurn = Widgets.Button("End turn (Space)", EndTurn);

        // Whatever is about armies stands right below the army.
        foreach (Button[] row in (Button[][])[[_stay, _nextArmy], [_endTurn, _nextPlace]])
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

        _placeBar = AddBar(Control.LayoutPreset.BottomRight);
        VBoxContainer placeColumn = new();
        _placePanel = new PlacePanel();
        placeColumn.AddChild(_placePanel);
        // With large text the buttons go below each other rather than widen the panel.
        HFlowContainer placeButtons = new();
        _recruit = Widgets.Button("Recruit", AskWhomToRecruit);
        _build = Widgets.Button("Enter town", EnterTown);
        _followers = Widgets.Button("Followers", AskAboutFollowers);
        _travellers = Widgets.Button("Travellers", AskAboutTravellers);

        // Next to the followers. The top line and the bar of the armies have no room left with large text.
        _ways = Widgets.Toggle("Ways (W)", Nothing);
        _ways.Toggled += ShowWays;
        _ways.TooltipText = "Shows on the map where all your followers are going: from where to where, how many, as whom they come to stand "
            + "guard, and the turn in which they arrive. A frame marks a place whose own followers come to guard it.\n"
            + "Those whom you send away to others belong to nobody on the way, so they do not show.";
        placeColumn.AddChild(_build);
        foreach (Button button in (Button[])[_recruit, _followers, _travellers, _ways])
        {
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            placeButtons.AddChild(button);
        }

        placeColumn.AddChild(placeButtons);
        _placeBar.AddChild(placeColumn);

        _battleBar = AddBar(Control.LayoutPreset.BottomWide);
        HBoxContainer orders = new() { Alignment = BoxContainer.AlignmentMode.Center };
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
        _automatic = new CheckButton { Text = "Automatic", FocusMode = Control.FocusModeEnum.None };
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
        _actions = new ActionBar(SwapWeapons, AimSpell);
        _interface.AddChild(_actions);
        _actions.Hide();
        _interface.AddChild(_ourCards = new BattleCards(isOurs: true) { Describe = left => FighterOf(left).Show(left) });
        _interface.AddChild(_theirCards = new BattleCards(isOurs: false) { Describe = left => FighterOf(left).Show(left) });

        _townScreen = new TownScreen
        {
            FreeArea = AreaBelowTopBar,
            EffectsOf = EffectsOf,
            PersonOf = PersonOf,
            Build = Build,
            Grow = Grow,
            KeepEveryone = KeepEveryone,
            RecruitsOf = town => RecruitsFor(town, _townScreen.Refresh),
            Assign = AssignWork,
            FollowersOf = town => FollowersFor(town, Nothing),
            WaysToGuard = (town, followers) => WaysToGuard(town, town, fewest: 1, followers),
            SendElsewhere = (town, followers) => AskWhereToSend(town, followers, Nothing),
            Travellers = AskAboutTravellers,
            NextTown = ShowNextTown,
            Leave = LeaveTown,
        };
        _interface.AddChild(_townScreen);
        _townScreen.Hide();

        // Last, so that it lies in front of everything else.
        _interface.AddChild(_dialog);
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
