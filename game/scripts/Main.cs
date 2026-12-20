using Covenant.Content;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Switches between the world map and battles, and owns the interface around both.</summary>
public partial class Main : Node
{
    private const string FirstMap = "first-steps";
    private const string Introduction = "Click a tile to see the path, click it again to go. A red tile means a fight.";
    private const int RandomMapSize = 64;
    private const double ComputerMoveSeconds = 0.35;

    private readonly Queue<CampaignEvent> _computerEvents = new();
    private GameSession _session = null!;
    private WorldView _world = null!;
    private BattleView? _battleView;
    private CanvasLayer _interface = null!;
    private Label _status = null!;
    private Label _details = null!;
    private Label _message = null!;
    private ProgressBar _movement = null!;
    private Control _worldBar = null!;
    private Control _battleBar = null!;
    private CheckButton _automatic = null!;
    private Button _pause = null!;
    private Label _speed = null!;
    private PanelContainer _dialog = null!;
    private VBoxContainer _dialogContent = null!;
    private double _untilNextEvent;

    public override void _Ready()
    {
        GetTree().Root.ContentScaleFactor = (float)Settings.InterfaceScale;
        BuildInterface();
        string[] arguments = OS.GetCmdlineUserArgs();
        if (arguments.Contains("--smoke-test"))
        {
            SmokeTest.Run(this);
            return;
        }

        StartFirstSteps("base:order");
        NewGame();
    }

    public override void _Process(double delta)
    {
        if (_battleView is not null || _computerEvents.Count == 0)
        {
            return;
        }

        _untilNextEvent -= delta;
        if (_untilNextEvent <= 0)
        {
            ShowComputerEvent(_computerEvents.Dequeue());
            if (_computerEvents.Count == 0)
            {
                FinishComputerTurns();
            }
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event.IsActionPressed("ui_cancel"))
        {
            ToggleMenu();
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
        }
        else if (@event.IsActionPressed("end_turn"))
        {
            EndTurn();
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

    internal BattleView? CurrentBattle => _battleView;

    internal bool IsDialogOpen => _dialog.Visible;

    internal IEnumerable<Control> Panels => _interface.GetChildren().OfType<Control>().Where(panel => panel.Visible);

    internal bool IsShowingComputerTurn => _computerEvents.Count > 0;

    internal void StartSession(GameSession session)
    {
        _session = session;
        _computerEvents.Clear();
        _world?.QueueFree();
        _battleView?.QueueFree();
        _battleView = null;
        _world = new WorldView { Session = session };
        _world.TileClicked += tile => ClickTile(new GridPoint(tile.X, tile.Y));
        AddChild(_world);
        _dialog.Hide();
        Army? army = session.Campaign.State.Armies.Find(army => army.Owner == session.HumanPlayer);
        _world.Selected = army;
        if (army is not null)
        {
            _world.Focus(army.Position);
        }

        ShowWorld();
        if (session.Campaign.State.Pending is not null)
        {
            OfferBattle();
        }
    }

    internal void ClickTile(GridPoint tile)
    {
        if (_computerEvents.Count > 0 || _dialog.Visible)
        {
            return;
        }

        Campaign campaign = _session.Campaign;
        if (campaign.ArmyAt(tile) is { } army && army.Owner == _session.HumanPlayer && army != _world.Selected && _world.Plan?.Path.Destination != tile)
        {
            // The first click on another army of ours selects it. With a path on show, the second click merges.
            _world.Selected = army;
        }
        else if (_world.Selected is { } selected)
        {
            if (_world.Plan?.Path.Destination == tile)
            {
                Travel(selected, tile);
            }
            else
            {
                _world.Plan = campaign.PlanTravel(selected, tile);
                Say(DescribePlan(campaign, tile));
            }
        }

        RefreshStatus();
    }

    private string DescribePlan(Campaign campaign, GridPoint tile)
    {
        if (_world.Plan is not { } plan)
        {
            return "There is no way to get there.";
        }

        string time = plan.ReachableSteps == plan.Path.Steps.Count ? "Reachable this turn." : "Takes more than one turn.";
        if (!plan.EndsInBattle)
        {
            return time;
        }

        int ours = campaign.StrengthOf(_world.Selected!.Squads);
        int theirs = campaign.StrengthOf(campaign.ArmyAt(tile)?.Squads ?? campaign.SiteAt(tile)!.Guards);
        return $"{time} Your strength {ours}, theirs {theirs}.";
    }

    private void Travel(Army army, GridPoint tile)
    {
        CommandResult result = _session.Campaign.Execute(new MoveArmy(army.Id, tile));
        _world.Plan = null;
        if (!result.IsDone)
        {
            Say(Text(result.Refusal!));
            return;
        }

        if (result.Events.OfType<ArmiesMerged>().FirstOrDefault() is { } merged)
        {
            _world.Selected = _session.Campaign.FindArmy(merged.Into);
        }

        _world.Focus(army.Position);
        if (_session.Campaign.State.Pending is not null)
        {
            OfferBattle();
        }
    }

    private void OfferBattle() => ShowDialog(
        "Battle!",
        "Lead the fight yourself, or let your captains do it. Both follow the same rules and give the same experience.",
        ("Fight", BeginBattle),
        ("Automatic", () =>
        {
            CommandResult result = _session.Campaign.Execute(new FightAutomatically());
            ShowResult(result);
        }));

    private void BeginBattle()
    {
        PendingBattle pending = _session.Campaign.State.Pending!;
        int attacker = _session.Campaign.FindArmy(pending.AttackingArmy)!.Owner;
        int defender = _session.Campaign.ArmyAt(pending.Target)?.Owner ?? Player.Nobody;
        _battleView = new BattleView { Session = _session, Owners = (attacker, defender) };
        _battleView.Begin(_session.Campaign.CreatePendingBattle(), attacker == _session.HumanPlayer ? Battle.Attacker : Battle.Defender);
        _battleView.Finished += () => Callable.From(EndBattle).CallDeferred();
        _battleView.PauseChanged += RefreshBattleBar;
        AddChild(_battleView);
        _world.Hide();
        _world.ProcessMode = ProcessModeEnum.Disabled;
        _worldBar.Hide();
        _battleBar.Show();
        _automatic.ButtonPressed = false;
        RefreshBattleBar();
        Say("Drag a box to select, right-click to move or attack. Space starts and pauses.");
    }

    private void EndBattle()
    {
        CommandResult result = _session.Campaign.FinishPendingBattle(_battleView!.Battle);
        _battleView.QueueFree();
        _battleView = null;
        ShowWorld();
        Say(string.Empty);
        ShowResult(result);
    }

    private void ShowResult(CommandResult result)
    {
        BattleResolved battle = result.Events.OfType<BattleResolved>().Single();
        if (_world.Selected is { } army && _session.Campaign.FindArmy(army.Id) is null)
        {
            _world.Selected = _session.Campaign.State.Armies.Find(other => other.Owner == _session.HumanPlayer);
        }

        RefreshStatus();
        _world.QueueRedraw();
        if (_session.Campaign.State.Winner is { } winner)
        {
            ShowEnd(winner);
            return;
        }

        string title = battle.Outcome switch
        {
            BattleOutcome.AttackerWins => "Victory",
            BattleOutcome.Stalemate => "No decision",
            _ => "Defeat",
        };
        int levels = result.Events.OfType<SquadLevelled>().Count(level => _world.Selected?.Squads.Exists(squad => squad.Id == level.Squad) == true);
        string text = $"Each surviving squad gains {battle.ExperienceEach} experience."
            + (battle.Loot > 0 ? $"\nYou find {battle.Loot} gold." : string.Empty)
            + (levels > 0 ? $"\nSquads that gained a level: {levels}." : string.Empty);
        ShowDialog(title, text, ("Continue", Nothing));
    }

    private void ShowEnd(int winner) => ShowDialog(
        winner == _session.HumanPlayer ? "You have won" : "You have lost",
        $"{_session.NameOf(winner)} rules on turn {_session.Campaign.State.Turn}.",
        ("New game", NewGame),
        ("Quit", () => GetTree().Quit()));

    internal void NewGame() => ShowDialog(
        "New game",
        "Choose a faith and a world. Random worlds are different every time, and fair to both sides.",
        ("Order, random world", () => StartRandom("base:order")),
        ("Chaos, random world", () => StartRandom("base:chaos")),
        ("Order, First Steps", () => StartFirstSteps("base:order")),
        ("Chaos, First Steps", () => StartFirstSteps("base:chaos")));

    private void StartFirstSteps(string faith)
    {
        StartSession(GameSession.StartNew(FirstMap, faith, NewSeed()));
        Say(Introduction);
    }

    private void StartRandom(string faith)
    {
        ulong seed = NewSeed();
        StartSession(GameSession.StartRandom(RandomMapSize, faith, seed));
        Say($"World {seed}. {Introduction}");
    }

    /// <summary>Short enough to tell a friend.</summary>
    private static ulong NewSeed() => GD.Randi() % 1_000_000;

    internal void EndTurn()
    {
        if (!_session.IsHumanTurn || _computerEvents.Count > 0 || !_session.Campaign.Execute(new EndTurn()).IsDone)
        {
            return;
        }

        _world.Plan = null;
        while (_session.Campaign.State.Winner is null && !_session.IsHumanTurn)
        {
            foreach (CampaignEvent happened in CampaignAi.PlayTurn(_session.Campaign))
            {
                _computerEvents.Enqueue(happened);
            }
        }

        _untilNextEvent = 0;
        RefreshStatus();
    }

    /// <summary>The camera follows what the others do, so nothing happens behind the player's back.</summary>
    private void ShowComputerEvent(CampaignEvent happened)
    {
        _untilNextEvent = 0;
        GridPoint? place = happened switch
        {
            ArmyMoved moved => moved.To,
            BattleResolved battle => battle.Target,
            _ => null,
        };
        if (place is { } point)
        {
            _world.Focus(point);
            _untilNextEvent = ComputerMoveSeconds;
        }

        if (happened is BattleResolved resolved)
        {
            Say($"A battle at {resolved.Target}: {(resolved.Outcome == BattleOutcome.AttackerWins ? "the attacker won" : "the defender held")}.");
        }
    }

    private void FinishComputerTurns()
    {
        if (_session.Campaign.State.Winner is { } winner)
        {
            ShowEnd(winner);
            return;
        }

        Army? army = _session.Campaign.State.Armies.Find(army => army.Owner == _session.HumanPlayer);
        if (_world.Selected is null || _session.Campaign.FindArmy(_world.Selected.Id) is null)
        {
            _world.Selected = army;
        }

        if (_world.Selected is { } selected)
        {
            _world.Focus(selected.Position);
        }

        Say($"Turn {_session.Campaign.State.Turn}.");
        RefreshStatus();
    }

    private void Save()
    {
        if (!_session.IsHumanTurn || _computerEvents.Count > 0 || _battleView is not null)
        {
            Say("You can save on your own turn, outside a battle.");
            return;
        }

        try
        {
            _session.Save(GameSession.QuickSave);
            Say("Saved.");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.PushError(error.ToString());
            Say($"Saving failed: {error.Message}");
        }
    }

    private void Load()
    {
        try
        {
            StartSession(GameSession.Load(GameSession.QuickSave));
            Say("Loaded.");
        }
        catch (ContentException error)
        {
            Say($"Loading failed: {error.Message}");
        }
    }

    private void ToggleMenu()
    {
        if (_session.Campaign.State.Pending is not null && _battleView is null)
        {
            return;
        }

        if (_dialog.Visible)
        {
            _dialog.Hide();
            return;
        }

        _battleView?.SetPaused(true);
        if (_battleView is not null)
        {
            ShowDialog("Menu", "The battle is paused.", ("Back to the battle", Nothing), ("Quit", () => GetTree().Quit()));
            return;
        }

        ShowDialog(
            "Menu",
            "Text and button size is saved as soon as you change it.",
            ("Back", Nothing),
            ("Save (F5)", Save),
            ("Load (F9)", Load),
            ("New game", NewGame),
            ("Larger text", () => ScaleInterface(0.25)),
            ("Smaller text", () => ScaleInterface(-0.25)),
            ("Quit", () => GetTree().Quit()));
    }

    private void ScaleInterface(double by)
    {
        Settings.InterfaceScale += by;
        GetTree().Root.ContentScaleFactor = (float)Settings.InterfaceScale;
        _world.QueueRedraw();
        ToggleMenu();
    }

    private void ChangeSpeed(double by)
    {
        Settings.BattleSpeed += by;
        RefreshBattleBar();
    }

    private void RefreshBattleBar()
    {
        _pause.Text = _battleView?.IsPaused == true ? "Start (Space)" : "Pause (Space)";
        _speed.Text = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Settings.BattleSpeed:0.0}x");
    }

    private void ShowWorld()
    {
        _world.Show();
        _world.ProcessMode = ProcessModeEnum.Inherit;
        _worldBar.Show();
        _battleBar.Hide();
        RefreshStatus();
    }

    private void RefreshStatus()
    {
        CampaignState state = _session.Campaign.State;
        Player human = state.Players[_session.HumanPlayer];
        _status.Text = $"Turn {state.Turn}    {_session.NameOf(_session.HumanPlayer)}    Gold {human.Gold}";
        if (_world.Selected is not { Squads.Count: > 0 } army)
        {
            _details.Text = "No army selected.";
            _movement.Value = 0;
            return;
        }

        _movement.MaxValue = _session.Campaign.FullMovement(army);
        _movement.Value = army.Movement;
        _details.Text = $"Movement {army.Movement} of {_session.Campaign.FullMovement(army)}\n" + string.Join('\n', army.Squads.Select(squad =>
        {
            Covenant.Core.Definitions.UnitDef unit = _session.Content.Units[squad.Unit];
            int full = Covenant.Core.Balance.Combat.AtLevel(_session.Content.Rules, unit, unit.Health, squad.Level) * unit.Figures;
            return $"{unit.Name}, level {squad.Level}: {squad.FigureHealth.Count} of {unit.Figures}, {squad.FigureHealth.Sum() * 100L / full}% health";
        }));
    }

    private void Say(string text) => _message.Text = text;

    private static string Text(string key) => key switch
    {
        "refusal.no-movement" => "This army has no movement left this turn.",
        "refusal.no-path" => "There is no way to get there.",
        _ => key,
    };

    private void BuildInterface()
    {
        _interface = new CanvasLayer();
        AddChild(_interface);

        PanelContainer top = Panel(Control.LayoutPreset.TopWide);
        HBoxContainer topRow = new();
        _status = new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _message = new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, HorizontalAlignment = HorizontalAlignment.Right };
        topRow.AddChild(_status);
        topRow.AddChild(_message);
        top.AddChild(topRow);

        PanelContainer side = Panel(Control.LayoutPreset.BottomLeft);
        side.GrowVertical = Control.GrowDirection.Begin;
        HBoxContainer sideRow = new();
        _movement = new ProgressBar
        {
            FillMode = (int)ProgressBar.FillModeEnum.BottomToTop,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(16, 0),
        };
        _movement.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = Colors.Black });
        _movement.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = new Color("6cc24a") });
        _details = new Label { CustomMinimumSize = new Vector2(330, 0) };
        VBoxContainer sideColumn = new();
        sideColumn.AddChild(_details);
        sideColumn.AddChild(Button("End turn (Enter)", EndTurn));
        sideRow.AddChild(_movement);
        sideRow.AddChild(sideColumn);
        side.AddChild(sideRow);
        _worldBar = side;

        PanelContainer bottom = Panel(Control.LayoutPreset.BottomWide);
        bottom.GrowVertical = Control.GrowDirection.Begin;
        HBoxContainer orders = new() { Alignment = BoxContainer.AlignmentMode.Center };
        bottom.AddChild(orders);
        _battleBar = bottom;
        _pause = Button("Start (Space)", () => _battleView?.SetPaused(!_battleView.IsPaused));
        _speed = new Label { CustomMinimumSize = new Vector2(60, 0), HorizontalAlignment = HorizontalAlignment.Center };
        orders.AddChild(_pause);
        orders.AddChild(Button("Slower", () => ChangeSpeed(-Settings.SpeedStep)));
        orders.AddChild(_speed);
        orders.AddChild(Button("Faster", () => ChangeSpeed(Settings.SpeedStep)));
        orders.AddChild(Button("Select all (A)", () => _battleView?.SelectAll()));
        orders.AddChild(Button("Hold", () => _battleView?.Order(SquadOrder.Guard)));
        orders.AddChild(Button("Retreat", () => _battleView?.Order(SquadOrder.Retreat)));
        _automatic = new CheckButton { Text = "Automatic", FocusMode = Control.FocusModeEnum.None };
        _automatic.Toggled += isOn =>
        {
            if (_battleView is not null)
            {
                _battleView.IsAutomatic = isOn;
            }
        };
        orders.AddChild(_automatic);
        _battleBar.Hide();

        _dialog = Panel(Control.LayoutPreset.Center);
        _dialog.GrowHorizontal = Control.GrowDirection.Both;
        _dialog.GrowVertical = Control.GrowDirection.Both;
        _dialogContent = new VBoxContainer { CustomMinimumSize = new Vector2(420, 0) };
        _dialog.AddChild(_dialogContent);
        _dialog.Hide();
    }

    private PanelContainer Panel(Control.LayoutPreset place)
    {
        PanelContainer panel = new();
        StyleBoxFlat background = new() { BgColor = new Color(0.1f, 0.1f, 0.12f, 0.93f) };
        background.SetContentMarginAll(10);
        panel.AddThemeStyleboxOverride("panel", background);
        _interface.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(place);
        return panel;
    }

    private static Button Button(string text, Action pressed)
    {
        // Without focus, Space and Enter always reach the game instead of the last button used.
        Button button = new() { Text = text, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += pressed;
        return button;
    }

    private static void Nothing()
    {
    }

    /// <summary>Presses a button of the open dialog, as a player would.</summary>
    internal void Choose(string text) =>
        _dialogContent.GetChildren().OfType<Button>().Single(button => !button.IsQueuedForDeletion() && button.Text == text).EmitSignal(BaseButton.SignalName.Pressed);

    /// <summary>Choosing anything closes the dialog.</summary>
    private void ShowDialog(string title, string text, params (string Text, Action Pressed)[] choices)
    {
        foreach (Node child in _dialogContent.GetChildren())
        {
            _dialogContent.RemoveChild(child);
            child.QueueFree();
        }

        Label heading = new() { Text = title, HorizontalAlignment = HorizontalAlignment.Center };
        heading.AddThemeFontSizeOverride("font_size", 26);
        _dialogContent.AddChild(heading);
        _dialogContent.AddChild(new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        foreach ((string choice, Action pressed) in choices)
        {
            _dialogContent.AddChild(Button(choice, () =>
            {
                _dialog.Hide();
                pressed();
            }));
        }

        _dialog.Show();

        // A container grows with its content, but shrinks only when told to.
        Callable.From(() => _dialog.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center)).CallDeferred();
    }
}
