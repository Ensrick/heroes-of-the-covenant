using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Shows one battle from the same angle as the world map, and turns clicks into squad orders. Figures are drawn between their
/// last two simulated positions, so movement is smooth at any speed.
/// </summary>
public partial class BattleView : Node2D
{
    private const int MostTicksPerFrame = 40;
    private const float DragThreshold = 8;
    private const float ScrollSpeed = 900;
    private const float LargestZoom = 2.5f;

    /// <summary>By itself the view never draws figures larger than this, and never shows less than that, in points of the view, however few there are.</summary>
    private const float LargestOwnZoom = 1.6f;
    private static readonly Vector2 LeastShown = new(860, 480);

    /// <summary>The view closes in once everybody would fit into this part of what it shows, and stops when hardly anything is left to gain.</summary>
    private const float BeginToClose = 0.8f;
    private const float StopClosing = 0.97f;

    /// <summary>After this time the view has closed in by two thirds, in seconds of the player.</summary>
    private const float ClosingSeconds = 1.5f;

    /// <summary>How long the field stays after the last blow, and how long rings, bars and lines take to fade there.</summary>
    private const float EndSeconds = 2.5f;

    /// <summary>How long a line over the field says that captains have given up the battle, or that somebody has hidden.</summary>
    private const float GivenUpSeconds = 4;

    /// <summary>Somebody who only waits reads so long before the end that the battle will end undecided.</summary>
    private const int WarningTicks = 20 * Battle.TicksPerSecond;
    private const float FadeSeconds = 0.5f;

    /// <summary>What a spell has done stands in letters of this size, and rises so far until it is gone.</summary>
    private const int TellingSize = 17;
    private const float Rise = 16;

    /// <summary>What the shield of a squad that holds its place takes up on the screen.</summary>
    internal static readonly Vector2 ShieldSize = new(18, 19);

    /// <summary>From the upper edge of the field to the foot of the highest line of text.</summary>
    private const float FirstLine = 18;

    /// <summary>A click this close to somebody means them, on the screen.</summary>
    private const float ClickDistance = 18;

    private static readonly Color Rock = new("857d74");

    /// <summary>Lighter than on the map, because a dark ring is lost on dark ground.</summary>
    private static readonly Color ColorOfNobody = new("b0a99c");
    private static readonly Color Dark = new(0.08f, 0.08f, 0.1f, 0.88f);

    private readonly HashSet<int> _selected = [];
    private readonly BattleAi _enemy = new(Battle.Defender);
    private readonly BattleAi _ally = new(Battle.Attacker);
    private readonly Brush _brush = new();
    private readonly BattleOrders _orders;
    private readonly BattleEffects _effects;
    private readonly SquadBanners _banners;
    private readonly Captions _captions = new();
    private readonly FigureModel _model;
    private readonly FigurePainters _painters = new();

    /// <summary>Only there if a content pack has pictures of somebody.</summary>
    private BattleSprites? _sprites;
    private readonly Node2D _ground = new();
    private readonly Node2D _field = new();
    private readonly Node2D _marks = new();
    private readonly List<(float Depth, int Number)> _order = [];

    /// <summary>Squads whose rings light up now, because somebody goes for them or the player is about to.</summary>
    private readonly Dictionary<BattleSquad, Color> _lit = [];
    private BattleAi _opponent = null!;
    private BattleAi _autopilot = null!;

    /// <summary>What to say about the side whose captains have given up the battle, once they have, and since when.</summary>
    private string? _givenUp;
    private float _sinceGivenUp;

    /// <summary>That an enemy has hidden, whom nobody sees since then, and since when.</summary>
    private string? _hasHidden;
    private float _sinceHidden;
    private BattlePoint[] _previous = [];
    private BattleActor[] _actors = [];
    private Vector2[] _places = [];

    /// <summary>What shows everybody in the picture that is on the screen. Null for whoever is too far away from it.</summary>
    private Appearance?[] _seen = [];
    private Crowd _crowd = null!;
    private Vector2I[] _rocks = [];
    private BattleGround _land = null!;
    private FieldTurn _turn = null!;
    private EdgeScroll _edge = null!;
    private double _pendingTicks;
    private Vector2? _dragStart;
    private Vector2 _dragEnd;
    private Vector2 _mouse;
    private bool _isCtrlDown;
    private bool _hasMetEnemy;

    /// <summary>Whether the battle has stopped by itself because the first blow has fallen, and the player has not gone on yet.</summary>
    private bool _hasStoppedByItself;

    /// <summary>Whether the player has been told that nobody is selected, and has not done anything about it yet.</summary>
    private bool _lacksSquads;

    /// <summary>The point in the middle of the free area, and how large everything is.</summary>
    private Vector2 _camera;
    private float _zoom = 1;

    /// <summary>What the view shows until the player moves it. It grows when somebody would leave it, and closes in on the fight.</summary>
    private Rect2? _shown;
    private bool _isClosing;

    /// <summary>From 0 to 1, so that the view does not start with a jerk.</summary>
    private float _closingPace;

    /// <summary>Seconds of the player since the last blow. Zero until then.</summary>
    private float _sinceEnd;
    private bool _hasFinished;
    private bool _isAutomatic;

    /// <summary>Whether the champions only wait for the player because of what the player chose in an earlier battle.</summary>
    private bool _waitsSinceBefore;

    /// <summary>The health of everybody before the last tick, to tell whom a spell has healed.</summary>
    private int[] _healthBefore = [];

    public BattleView()
    {
        _model = new FigureModel(_brush);
        _orders = new BattleOrders(_brush);
        _effects = new BattleEffects(_brush);
        _banners = new SquadBanners(_brush);
    }

    /// <summary>The battle is over, and the player has seen how it ended.</summary>
    [Signal]
    public delegate void FinishedEventHandler();

    [Signal]
    public delegate void PauseChangedEventHandler();

    public Battle Battle { get; private set; } = null!;

    /// <summary>The side the player commands.</summary>
    public int Side { get; private set; }

    public bool IsPaused { get; private set; } = true;

    /// <summary>
    /// Lets the computer command the player's side as well. The captains use everything that champions can do, because that is what
    /// they counted on before the battle. Only whoever was told in this battle to wait goes on waiting.
    /// </summary>
    public bool IsAutomatic
    {
        get => _isAutomatic;
        set
        {
            _isAutomatic = value;
            if (_waitsSinceBefore)
            {
                LetChampionsChoose(value);
            }
        }
    }

    public IReadOnlyCollection<int> SelectedSquads => _selected;

    /// <summary>The selected squads that still have shots. Only they can be told to shoot or to fight hand to hand.</summary>
    public IEnumerable<BattleSquad> SelectedShooters => _selected.Select(index => Battle.Squads[index]).Where(squad => squad.IsActive && squad.HasShotsLeft);

    /// <summary>The selected squads that know a spell or have an ability to use. They can be told whether to choose by themselves.</summary>
    public IEnumerable<BattleSquad> SelectedChampions => _selected.Select(index => Battle.Squads[index]).Where(squad => squad.IsActive && IsChampion(squad));

    /// <summary>Whose abilities and spells the player can choose: the first selected squad that has any. Null when none of them has.</summary>
    public BattleSquad? Champion => Battle.Squads.FirstOrDefault(squad => squad.Side == Side && squad.IsActive && IsChampion(squad) && _selected.Contains(squad.Index));

    private static bool IsChampion(BattleSquad squad) => squad.Spells.Count + squad.Abilities.Count > 0;

    /// <summary>Number of the spell whose target the player is choosing.</summary>
    public int? AimedSpell { get; private set; }

    public GameSession Session { get; set; } = null!;

    public (int Attacker, int Defender) Owners { get; set; }

    /// <summary>See <see cref="FieldTurn"/>. It decides at which of the two lower sides the player starts.</summary>
    public bool IsEnemyAtTheRight { get; set; }

    /// <summary>What the map shows around the battle, in tiles from there.</summary>
    internal Func<int, int, Land> LandAround { get; set; } = null!;

    /// <summary>What the attacked place looks like, or null for a battle in the open.</summary>
    public PlaceShape? Place { get; set; }

    /// <summary>How the people of the place build.</summary>
    public BuildStyle Houses { get; set; }

    /// <summary>The squads as the campaign knows them, by their ids: what they carry instead of the usual things of their faction, and what faith they have.</summary>
    public IReadOnlyDictionary<int, Squad> Known { get; set; } = new Dictionary<int, Squad>();

    /// <summary>Told what can be heard, and where on the screen.</summary>
    public Action<SoundCue, Vector2>? Heard { get; set; }

    /// <summary>Told what the player should read, or null once they know it and the usual hint can come back.</summary>
    public Action<string?>? Told { get; set; }

    /// <summary>The part of the screen that no bar covers.</summary>
    public Func<Rect2> FreeArea { get; set; } = null!;

    /// <summary>All of the screen where the field is seen, also behind the buttons for what the selected squads can do.</summary>
    public Func<Rect2> SeenArea { get; set; } = null!;

    /// <summary>All figures for whom a content pack has pictures.</summary>
    internal IEnumerable<SpritePlayer> SpritePlayers => _actors.Select(actor => actor.Sprite).OfType<SpritePlayer>();

    /// <summary>Whether the pictures that the battle needs so far have been loaded.</summary>
    internal bool HasSprites => _sprites is { IsReady: true };

    /// <summary>How large everything is drawn. 1 shows a tile as wide as <see cref="Ground.TileWidth"/>.</summary>
    internal float Zoom => _zoom;

    /// <summary>
    /// What stands over the field for a moment when a champion has gone down or captains give up the battle, while it is paused, and
    /// before it ends because nobody fights. Otherwise null.
    /// </summary>
    internal string? Notice => Battle.IsOver ? null
        : _fates.TryPeek(out string? fate) ? fate
        : _hasStoppedByItself ? "The first blow has fallen. Paused."
        : IsPaused ? "Paused. Give orders, then press Space."
        : _givenUp is not null && _sinceGivenUp < GivenUpSeconds ? _givenUp
        : _hasHidden is not null && _sinceHidden < GivenUpSeconds ? _hasHidden
        : Battle.QuietTicks < Battle.StalemateTicks - WarningTicks ? null
        : Side == Battle.Attacker ? "Nobody fights. Attack, or you withdraw soon."
        : "Nobody fights. The enemy withdraws soon.";

    /// <summary>Whether the battle is over, and the player still looks at the field.</summary>
    internal bool IsEnding => Battle.IsOver && !_hasFinished;

    /// <summary>What stands over the field after the last blow, or null before it. It takes a moment to appear.</summary>
    internal string? Result => Battle.IsOver && _sinceEnd > FadeSeconds ? ResultOf(Battle.Outcome, Side) : null;

    /// <summary>From 0 to 1, how clearly the result can be read.</summary>
    internal float ResultStrength => Math.Clamp((_sinceEnd - FadeSeconds) / 0.3f, 0, 1);

    /// <summary>What is seen for a moment of blows, shots and spells.</summary>
    internal BattleEffects Effects => _effects;

    /// <summary>Whether the caster has to walk before the spell reaches the squad under the mouse.</summary>
    internal bool IsTooFar => AimedSpell is { } spell && Pointed is { } target && Champion is { } caster && !Battle.IsInReach(caster, caster.Spells[spell], target);

    /// <summary>What a right-click would tell the selected squads now. Null where it would not tell them anything.</summary>
    internal OrderKind? Offer { get; private set; }

    /// <summary>How many orders of the player are being answered on the field at the moment.</summary>
    internal int Answers => _orders.Answers;

    /// <summary>The squad under the mouse, if a click there would mean it.</summary>
    internal BattleSquad? Pointed { get; private set; }

    /// <summary>All squads whose rings light up now.</summary>
    internal IEnumerable<BattleSquad> Lit => _lit.Keys;

    /// <summary>Whether the view still shows everybody by itself. That ends when the player moves it, until they ask for it again.</summary>
    public bool ShowsEveryone => _shown is not null;

    /// <summary>The tile in the middle of what is seen now.</summary>
    internal Vector2 Middle => Ground.FromView(_camera);

    /// <summary>Where a point of the battlefield is on the screen.</summary>
    public Vector2 ToScreen(BattlePoint point) => ToScreen(_turn.TileOf(point));

    /// <summary>How the field lies on the screen.</summary>
    internal FieldTurn Turn => _turn;

    public void Begin(Battle battle, int side)
    {
        Battle = battle;
        Side = side;
        _opponent = side == Battle.Attacker ? _enemy : _ally;
        _autopilot = side == Battle.Attacker ? _ally : _enemy;
        _turn = _orders.Turn = new FieldTurn(battle.Arena, side, IsEnemyAtTheRight);
        _previous = [.. battle.Figures.Select(figure => figure.Position)];
        _healthBefore = [.. battle.Figures.Select(figure => figure.Health)];
        _actors = [.. battle.Figures.Select(ActorOf)];
        if (Array.Exists(_actors, actor => actor.Sprite is not null) || HasSpritesInReserve)
        {
            _sprites = new BattleSprites(RoomForSheets);
            foreach (SpritePlayer sprite in SpritePlayers)
            {
                _sprites.Prepare(sprite);
            }

            PrepareToPart(_actors);
        }

        _rocks = [.. Enumerable.Range(0, battle.Arena.Width * battle.Arena.Height).Select(battle.Arena.CellAt).Where(cell => !battle.Arena.IsOpen(cell)).Select(cell => (Vector2I)_turn.TileOf(BattlePoint.CentreOf(cell)))];
        _places = [.. battle.Figures.Select(figure => _turn.TileOf(figure.Position))];
        Vector2[] rocks = [.. _rocks.Select(rock => new Vector2(rock.X + 0.5f, rock.Y + 0.5f))];
        _crowd = new Crowd(
            [.. _actors.Select(actor => actor.Squad.Side)], [.. _actors.Select(actor => (float)actor.Squad.Unit.Radius / BattlePoint.Tile)],
            _places, rocks, _turn.Size);
        _mounts = new LooseMounts(_turn.Size, rocks);
        _land = new BattleGround(_turn.Size, LandAround, Place, Houses, _turn.EndOf(Battle.Defender));
        _effects.Dust = _land.Color.Lightened(0.5f);
        _waitsSinceBefore = !Settings.ChampionsActAlone;
        if (_waitsSinceBefore)
        {
            LetChampionsChoose(false);
        }

        SelectAll();
        ShowEveryone();
    }

    public override void _Ready()
    {
        AddChild(_edge = new EdgeScroll());

        // Nothing on it ever changes, so it is drawn once.
        _ground.Draw += () => _land.Paint(ColorOf(Battle.Defender)).DrawOn(_ground);
        _field.Draw += DrawField;
        _marks.Draw += DrawMarks;
        if (_sprites is not null)
        {
            _field.Material = _sprites.Material;
            _field.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        }

        AddChild(_ground);
        AddChild(_field);
        AddChild(_marks);
        PlaceCamera();
    }

    public override void _ExitTree()
    {
        Pointer.Shape = Input.CursorShape.Arrow;
        _field.Material = null;
        _sprites?.Dispose();
        _sprites = null;
    }

    /// <summary>How a battle ended, for one of its sides.</summary>
    public static string ResultOf(BattleOutcome outcome, int side) =>
        outcome is BattleOutcome.Stalemate or BattleOutcome.Undecided ? "No decision"
        : (outcome == BattleOutcome.AttackerWins) == (side == Battle.Attacker) ? "Victory"
        : "Defeat";

    /// <summary>What that sounds like. Nothing if nobody has won.</summary>
    public static SoundCue? CueOf(BattleOutcome outcome, int side) => ResultOf(outcome, side) switch
    {
        "Victory" => SoundCue.Victory,
        "Defeat" => SoundCue.Defeat,
        _ => null,
    };

    /// <summary>
    /// The player has seen enough of a battle that is over. That does nothing until they can read how it ended, because whoever
    /// is just giving orders when the last blow falls would skip the end by accident.
    /// </summary>
    public void Leave()
    {
        if (IsEnding && Result is not null)
        {
            _hasFinished = true;
            EmitSignal(SignalName.Finished);
        }
    }

    public void SetPaused(bool isPaused)
    {
        if (Battle.IsOver)
        {
            return;
        }

        IsPaused = isPaused;
        _hasStoppedByItself = false;
        EmitSignal(SignalName.PauseChanged);
    }

    public void SelectAll()
    {
        _selected.Clear();
        _selected.UnionWith(Battle.Squads.Where(squad => squad.Side == Side && squad.IsActive).Select(squad => squad.Index));
        BeHeard();
    }

    /// <summary>Moves the view so that nobody is outside, and keeps it that way.</summary>
    public void ShowEveryone()
    {
        _shown = BoxOfAll() is { } all ? WithRoom(all) : _shown;
        _isClosing = false;
        _edge?.Ignore();
    }

    /// <summary>The squad whose card is under the mouse. It counts as if the mouse were on the squad itself.</summary>
    public BattleSquad? OnCard { get; set; }

    /// <summary>The ability of the <see cref="Champion"/> whose button is under the mouse. The field shows whom it would help.</summary>
    public int? OnAbility { get; set; }

    /// <summary>
    /// Whether the player sees a squad. Nobody sees an enemy who hides: not where they are, not their banner, not how they are.
    /// Everything that shows a squad or lets the player find it asks this.
    /// </summary>
    public bool IsInSight(BattleSquad squad) => Battle.IsOver || Battle.CanSee(Side, squad);

    /// <summary>The colour in which a squad lights up now, because somebody goes for it or is about to. Null if nobody does.</summary>
    public Color? LightOn(BattleSquad squad) => _lit.TryGetValue(squad, out Color light) ? light : null;

    /// <summary>Selects a squad of the player, alone or with those who are selected already.</summary>
    public void Select(BattleSquad squad, bool isAdding)
    {
        if (!isAdding)
        {
            _selected.Clear();
        }

        _selected.Add(squad.Index);
        BeHeard();
    }

    /// <summary>Moves the view to a squad.</summary>
    public void LookAt(BattleSquad squad)
    {
        if (squad.IsActive && IsInSight(squad))
        {
            _shown = null;
            Vector2 at = _turn.TileOf(squad.Centre);
            _camera = Ground.ToView(at.X, at.Y);
        }
    }

    /// <summary>Sends the selected squads against another one.</summary>
    public void Attack(BattleSquad target)
    {
        if (!HasNobody() && GroupOrder.Attack(Battle, Selected, target))
        {
            Sound(SoundCue.March, target);
            _orders.Answer(default, target, OrderKind.Attack);
        }
    }

    /// <summary>Casts the aimed spell on a squad, if it is meant for that side.</summary>
    public void CastOn(BattleSquad target)
    {
        if (AimedSpell is not { } spell || !IsFor(spell, target))
        {
            return;
        }

        if (Battle.Give(new BattleCommand(Side, Champion!.Index, SquadOrder.Cast(spell, target.Index))))
        {
            _orders.Answer(default, target, OrderKind.Cast);
            Sound(SoundCue.March, target);
        }

        Aim(null);
    }

    private bool IsFor(int spell, BattleSquad target) => target.IsActive && IsInSight(target) && (Champion!.Spells[spell].Target == SpellTarget.Friend) == (target.Side == Side);

    /// <summary>The player has chosen something that only the <see cref="Champion"/> can do, with its button or with a digit.</summary>
    /// <param name="number">First come the abilities, which the champion uses at once, and then the spells, which need a target.</param>
    /// <returns>The spell whose target the player has to choose now. Null for everything else.</returns>
    public SpellDef? Choose(int number)
    {
        if (Champion is not { } champion || number >= champion.Abilities.Count)
        {
            return Aim(number - (Champion?.Abilities.Count ?? 0));
        }

        if (!Battle.IsOver)
        {
            Battle.Give(new AbilityCall(Side, champion.Index, number));
        }

        return null;
    }

    /// <summary>The next click on a squad casts this spell on it. Null stops that.</summary>
    /// <returns>The spell, if the caster can cast it now.</returns>
    public SpellDef? Aim(int? spell)
    {
        AimedSpell = !Battle.IsOver && spell is { } number && Champion is { } caster && number < caster.Spells.Count && caster.Mana >= caster.Spells[number].Mana ? number : null;
        return AimedSpell is { } aimed ? Champion!.Spells[aimed] : null;
    }

    public void Order(SquadOrder order)
    {
        if (Battle.IsOver || HasNobody())
        {
            return;
        }

        int[] told = [.. _selected.Where(squad => Battle.Give(new BattleCommand(Side, squad, order)))];
        if (told.Length > 0)
        {
            Sound(SoundCue.March, Battle.Squads[told[0]]);
        }
    }

    /// <summary>Tells the player that nobody is selected who could follow an order, if that is so.</summary>
    private bool HasNobody()
    {
        _lacksSquads = !_selected.Any(squad => Battle.Squads[squad].IsActive);
        if (_lacksSquads)
        {
            Told?.Invoke("Nobody is selected. Drag a box around your squads, or press A.");
        }

        return _lacksSquads;
    }

    /// <summary>The player has selected somebody, so they need no advice how to.</summary>
    private void BeHeard()
    {
        if (_lacksSquads && _selected.Count > 0)
        {
            _lacksSquads = false;
            Told?.Invoke(null);
        }
    }

    private BattleSquad[] Selected => [.. _selected.Order().Select(index => Battle.Squads[index]).Where(squad => squad.IsActive)];

    /// <summary>
    /// Lets the selected champions choose spells and abilities by themselves, or stops that if all of them do already. The next battle
    /// begins that way too.
    /// </summary>
    public void SwitchCasting()
    {
        List<BattleSquad> champions = [.. SelectedChampions];
        bool actAlone = !champions.TrueForAll(squad => squad.CastsAlone);
        foreach (BattleSquad squad in champions)
        {
            Battle.Give(new SpellChoice(Side, squad.Index, actAlone));
        }

        if (champions.Count > 0)
        {
            Settings.ChampionsActAlone = actAlone;
            _waitsSinceBefore = false;
        }
    }

    private void LetChampionsChoose(bool actAlone)
    {
        foreach (BattleSquad champion in Battle.Squads.Where(squad => squad.Side == Side && IsChampion(squad)))
        {
            Battle.Give(new SpellChoice(Side, champion.Index, actAlone));
        }
    }

    /// <summary>Tells the selected shooters to fight hand to hand, or to shoot again if all of them do already.</summary>
    public void SwitchHandToHand()
    {
        List<BattleSquad> shooters = [.. SelectedShooters];
        bool handToHand = !shooters.TrueForAll(squad => squad.ChoosesBlows);
        foreach (BattleSquad squad in shooters)
        {
            Battle.Give(new WeaponChoice(Side, squad.Index, handToHand));
        }
    }

    public override void _Process(double delta)
    {
        double passed = 0;
        if (Battle.IsOver)
        {
            // Whoever falls and whatever flies still gets to the ground, at a speed at which everybody sees it.
            passed = delta;
            _pendingTicks = Math.Min(_pendingTicks + (passed * Battle.TicksPerSecond), 1);

            // On a slow computer too, there are enough pictures to see how it ends.
            _sinceEnd += Math.Min((float)delta, 0.1f);
        }
        else if (!IsPaused)
        {
            passed = delta * Settings.BattleSpeed;
            _sinceGivenUp += (float)delta;
            _sinceHidden += (float)delta;
            _pendingTicks = Math.Min(_pendingTicks + (passed * Battle.TicksPerSecond), MostTicksPerFrame);
            while (_pendingTicks >= 1 && !Battle.IsOver && !IsPaused)
            {
                _pendingTicks--;
                Advance();
            }
        }

        // Between two ticks a figure is on its way from where it was to where it is.
        float part = IsPaused ? 1 : (float)Math.Clamp(_pendingTicks, 0, 1);
        for (int id = 0; id < _places.Length; id++)
        {
            _places[id] = _turn.TileOf(_previous[id]).Lerp(_turn.TileOf(Battle.Figures[id].Position), part);
        }

        _crowd.Move(_places, id => !IsInTheBattle(_actors[id]));
        foreach (BattleActor actor in _actors)
        {
            actor.Move(Battle, _crowd, _turn, (float)passed);
            if (actor.HasJustLanded)
            {
                _effects.Fall(actor.At);
            }
        }

        _mounts.Move((float)passed);
        _effects.Age(passed, delta);
        AgeFates((float)delta);

        if (AimedSpell is { } aimed)
        {
            // The caster may have fallen, or used up the mana.
            Aim(aimed);
        }

        _selected.RemoveWhere(index => !Battle.Squads[index].IsActive);
        _orders.Age((float)delta);
        LightUp();
        Vector2 direction = (Input.GetVector("camera_left", "camera_right", "camera_up", "camera_down") + _edge.Direction).LimitLength();
        if (direction != Vector2.Zero)
        {
            MoveCamera(direction * ScrollSpeed * (float)delta);
        }

        CloseIn((float)delta);
        PlaceCamera();
        PlaceBanners((float)delta);
        _sprites?.Update();
        _field.QueueRedraw();
        _marks.QueueRedraw();
        if (_sinceEnd >= EndSeconds)
        {
            Leave();
        }
    }

    /// <summary>Whatever else a key or the mouse does, the sign beside the mouse knows whether Ctrl is held down.</summary>
    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventWithModifiers keys)
        {
            _isCtrlDown = keys is InputEventKey { Keycode: Key.Ctrl } ctrl ? ctrl.Pressed : keys.CtrlPressed;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right, Pressed: true } when Battle.IsOver:
                Leave();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true } button:
                ZoomBy(1.1f, button.Position);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true } button:
                ZoomBy(1 / 1.1f, button.Position);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } button when AimedSpell is not null:
                CastAt(button.Position);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } when AimedSpell is not null:
                Aim(null);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button when button.Pressed:
                _dragStart = _dragEnd = button.Position;
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button when _dragStart is { } start:
                Select(start, button.Position, Input.IsKeyPressed(Key.Shift));
                _dragStart = null;
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } button:
                OrderAt(button.Position, onlyWalk: button.CtrlPressed);
                break;
            case InputEventMouseMotion motion when (motion.ButtonMask & MouseButtonMask.Middle) != 0:
                _mouse = motion.Position;
                MoveCamera(-motion.Relative);
                break;
            case InputEventMouseMotion motion:
                _mouse = motion.Position;
                _dragEnd = motion.Position;
                break;
            default:
                return;
        }

        GetViewport().SetInputAsHandled();
    }

    private static bool IsInTheBattle(BattleActor actor) => !actor.IsDead && actor.IsShown;

    /// <summary>The place that somebody takes up in the view, with a little room around.</summary>
    private static Rect2 BoxOf(BattleActor actor)
    {
        Vector2 feet = Ground.ToView(actor.At.X, actor.At.Y);
        float top = feet.Y - Ground.ToView(actor.At.X, actor.At.Y, FigureModel.HeightOf(actor.Look)).Y;
        return new Rect2(feet.X - 70, feet.Y - top - 40, 140, top + 90);
    }

    private Vector2 ToScreen(Vector2 tile, float above = 0) => ToScreen(new Vector3(tile.X, tile.Y, above));

    private Vector2 ToScreen(Vector3 point) => ((Ground.ToView(point) - _camera) * _zoom) + Stage().GetCenter();

    private Vector2 ToTile(Vector2 screen) => Ground.FromView(((screen - Stage().GetCenter()) / _zoom) + _camera);

    /// <summary>Where the battle is seen. The line at the top belongs to the <see cref="Notice"/>, so that it hides nobody.</summary>
    private Rect2 Stage()
    {
        Rect2 area = FreeArea();
        float line = LineOf(NoticeSize(area));
        return new Rect2(area.Position + new Vector2(0, line), area.Size - new Vector2(0, line));
    }

    /// <summary>What everybody takes up who is still in the battle, or null if that is nobody.</summary>
    private Rect2? BoxOfAll()
    {
        Rect2? all = null;
        foreach (BattleActor actor in _actors.Where(actor => IsInTheBattle(actor) && IsInSight(actor.Squad)))
        {
            all = all?.Merge(BoxOf(actor)) ?? BoxOf(actor);
        }

        return all;
    }

    /// <summary>The same with more around it, if it is too small to be shown alone.</summary>
    private static Rect2 WithRoom(Rect2 box)
    {
        Vector2 size = box.Size.Max(LeastShown);
        return new Rect2(box.GetCenter() - (size / 2), size);
    }

    /// <summary>
    /// As long as the view shows everybody by itself, it gives way at once when somebody would leave it. When they come together
    /// it slowly closes in, but it keeps still while the player gives orders or aims, and at the end.
    /// </summary>
    /// <param name="seconds">Of the player. The view does not move faster in a faster battle.</param>
    private void CloseIn(float seconds)
    {
        if (_shown is not { } shown || BoxOfAll() is not { } all)
        {
            return;
        }

        shown = Opened(shown, shown.Merge(all), seconds);
        Rect2 goal = WithRoom(all);
        float needed = OwnZoom(shown) / OwnZoom(goal);
        _isClosing = needed < (_isClosing ? StopClosing : BeginToClose);
        bool mayMove = _isClosing && !IsPaused && !Battle.IsOver && _dragStart is null && AimedSpell is null;
        _closingPace = mayMove ? Math.Min(1, _closingPace + (seconds / 0.7f)) : 0;
        float part = 1 - MathF.Exp(-_closingPace * seconds / ClosingSeconds);
        Vector2 start = shown.Position.Lerp(goal.Position, part);
        _shown = new Rect2(start, shown.End.Lerp(goal.End, part) - start);
    }

    /// <summary>How large the view draws everything when it shows just this.</summary>
    private float OwnZoom(Rect2 shown)
    {
        Rect2 area = Stage();
        return Math.Min(LargestOwnZoom, Math.Min(area.Size.X / shown.Size.X, area.Size.Y / shown.Size.Y));
    }

    private void PlaceCamera()
    {
        Rect2 area = Stage();
        if (_shown is { } shown)
        {
            _camera = shown.GetCenter();
            _zoom = OwnZoom(shown);
        }

        Transform2D view = new(0, Vector2.One * _zoom, 0, area.GetCenter() - (_camera * _zoom));
        (_ground.Transform, _field.Transform) = (view, view);
    }

    /// <param name="by">In points of the screen.</param>
    internal void MoveCamera(Vector2 by)
    {
        _shown = null;
        Vector2 tile = Ground.FromView(_camera + (by / _zoom));
        tile = tile.Clamp(Vector2.Zero, _turn.Size);
        _camera = Ground.ToView(tile.X, tile.Y);
    }

    /// <summary>What lies under the mouse stays there.</summary>
    private void ZoomBy(float factor, Vector2 around)
    {
        Rect2 area = Stage();
        float tiles = _turn.Size.X + _turn.Size.Y;
        float whole = Math.Min(area.Size.X / (tiles * Ground.TileWidth / 2), area.Size.Y / (tiles * Ground.TileHeight / 2));
        float zoom = Math.Clamp(_zoom * factor, Math.Min(whole, _zoom), LargestZoom);
        Vector2 aside = around - area.GetCenter();
        Vector2 move = aside * ((zoom / _zoom) - 1);
        _zoom = zoom;
        MoveCamera(move);
    }

    /// <summary>Everyone, those in front last.</summary>
    private void DrawField()
    {
        _brush.Clear();
        Array.Resize(ref _seen, _actors.Length);
        Array.Clear(_seen);
        _model.Outline = Math.Clamp(1 / _zoom, 0.7f, 1.8f);
        _effects.Pixel = 1 / _zoom;
        DrawOrders();

        // Whoever is close to its edge may still reach into the picture, but nobody is as large as this.
        Rect2 seen = (_field.GetGlobalTransformWithCanvas().AffineInverse() * GetViewportRect()).Grow(5 * Ground.Unit);
        foreach (BattleActor actor in _actors.Where(actor => IsInTheBattle(actor) && IsSeen(actor)))
        {
            DrawUnder(actor);
        }

        foreach (LooseMount mount in Mounts.Where(mount => IsClose(mount.At)))
        {
            DrawUnder(mount);
        }

        _effects.Breaths = [.. _actors.Where(actor => Breathes(actor.Figure) && IsInSight(actor.Squad)).Select(BreathOf)];
        _effects.DrawBelow();

        // The fallen lie flat, so everybody who stands covers them.
        InOrder(number => _actors[number].LiesDead);
        DrawAll();
        InOrder(number => _actors[number].IsShown && !_actors[number].LiesDead);
        for (int rock = 0; rock < _rocks.Length; rock++)
        {
            _order.Add((_rocks[rock].X + _rocks[rock].Y + 1, -1 - rock));
        }

        for (int mount = 0; mount < Mounts.Count; mount++)
        {
            if (IsClose(Mounts[mount].At))
            {
                _order.Add((Mounts[mount].At.X + Mounts[mount].At.Y, _actors.Length + mount));
            }
        }

        _order.Sort();
        DrawAll();
        _effects.DrawAbove(DrawMissile);
        foreach (BattleActor actor in _actors.Where(actor => actor.Squad == Pointed && IsInTheBattle(actor)))
        {
            DrawHealth(actor);
        }

        _orders.DrawAnswers();

        _brush.DrawOn(_field);

        bool IsSeen(BattleActor actor) => IsInSight(actor.Squad) && IsClose(actor.At);

        bool IsClose(Vector2 at) => seen.HasPoint(Ground.ToView(at.X, at.Y));

        void InOrder(Predicate<int> isWanted)
        {
            _order.Clear();
            for (int number = 0; number < _actors.Length; number++)
            {
                if (isWanted(number) && IsSeen(_actors[number]))
                {
                    _order.Add((_actors[number].At.X + _actors[number].At.Y, number));
                }
            }

            _order.Sort();
        }
    }

    /// <summary>Everybody in the order in which they cover each other, and the rocks and the mounts without riders among them.</summary>
    private void DrawAll()
    {
        if (_sprites is null)
        {
            _brush.DrawOn(_field);
            _brush.Clear();
            _painters.Draw(_field, _order.Count, _model.Outline, (place, brush, model) => Draw(_order[place].Number, brush, model));
            return;
        }

        // Pictures lie between what the brush paints, so everything has to be painted one after the other.
        foreach ((_, int number) in _order)
        {
            Draw(number, _brush, _model);
        }

        void Draw(int number, Brush brush, FigureModel model)
        {
            if (number < 0)
            {
                DrawRock(brush, _rocks[-1 - number]);
            }
            else if (number >= _actors.Length)
            {
                DrawMount(model, Mounts[number - _actors.Length]);
            }
            else
            {
                DrawFigure(model, _actors[number]);
            }
        }
    }

    private void DrawFigure(FigureModel model, BattleActor actor)
    {
        Color color = ColorOf(actor.Squad);
        Vector2 feet = Ground.ToView(actor.At.X, actor.At.Y);
        float light = 1 - (BattleActor.Darkness * actor.Pose.Shade) + (0.15f * actor.Pose.Flash);
        if (_sprites is not null && actor.Sprite is { } sprite)
        {
            // What the brush has painted so far lies behind the picture.
            _brush.DrawOn(_field);
            _brush.Clear();
            if (_sprites.Draw(_field, sprite, feet, color, light))
            {
                _seen[actor.Figure.Id] = new Appearance(sprite.Shown, feet, light);
                return;
            }
        }

        _seen[actor.Figure.Id] = new Appearance(null, feet, light);
        model.Draw(actor.Look, actor.Pose, actor.At, color);
    }

    private bool DrawMissile(SpritePlayer thrower, Pictured missile, int view, double seconds, Vector2 at)
    {
        if (_sprites is null)
        {
            return false;
        }

        _brush.DrawOn(_field);
        _brush.Clear();
        return _sprites.Draw(_field, thrower, missile, view, seconds, at);
    }

    private Color ColorOf(BattleSquad squad) => ColorOf(squad.Side);

    private Color ColorOf(int side) => OwnerOf(side) < 0 ? ColorOfNobody : Session.ColorOf(OwnerOf(side));

    private int OwnerOf(int side) => side == Battle.Attacker ? Owners.Attacker : Owners.Defender;

    /// <summary>What lies on the ground around the feet: a shadow, a ring in the colour of the side, a white one if it is selected.</summary>
    private void DrawUnder(BattleActor actor)
    {
        BattleSquad squad = actor.Squad;
        float radius = (float)squad.Unit.Radius / BattlePoint.Tile;
        Color color = ColorOf(squad);
        if (Battle.IsCharging(actor.Figure))
        {
            // Dust behind a rider, the longer the faster it is.
            Vector2 back = -Vector2.FromAngle(actor.Pose.Facing) * 2.4f * Battle.MomentumShare(actor.Figure) / FixedMath.Whole;
            Vector2 aside = back.Normalized().Orthogonal() * radius * 0.8f;
            Color dust = new(_land.Color.Lightened(0.45f), 0.6f);
            _brush.Quad(View(actor.At - aside), View(actor.At + aside), View(actor.At + back + (aside * 0.4f)), View(actor.At + back - (aside * 0.4f)), dust, new Color(dust, 0));
        }

        _brush.Disc(actor.At, radius, new Color(0, 0, 0, 0.32f));
        if (Fading <= 0)
        {
            return;
        }

        SquadBanners.Ring(_brush, actor.At, radius, color, isBroken: OwnerOf(squad.Side) < 0, Fading);
        bool isSelected = _selected.Contains(squad.Index);
        if (isSelected)
        {
            _brush.Ring(actor.At, radius, radius + 0.08f, new Color(Colors.White, Fading));
        }

        if (_lit.TryGetValue(squad, out Color light))
        {
            float inner = radius + (isSelected ? 0.1f : 0.02f);
            _brush.Ring(actor.At, inner, inner + 0.14f, new Color(0, 0, 0, 0.35f * light.A));
            _brush.Ring(actor.At, inner, inner + 0.1f, light);
        }

        if (squad.Order.Kind == OrderKind.Cast)
        {
            _brush.Ring(actor.At, radius + 0.1f, radius + 0.22f, new Color(Colors.Gold, Fading), (float)squad.CastingMs / Math.Max(1, squad.Spells[squad.Order.Spell].CastMs));
        }

        static Vector2 View(Vector2 tile) => Ground.ToView(tile.X, tile.Y);
    }

    private void DrawRock(Brush brush, Vector2I cell)
    {
        // Each one looks a little different, but always the same.
        int kind = ((cell.X * 7) + (cell.Y * 13)) % 5;
        Vector3 middle = new(cell.X + 0.5f, cell.Y + 0.5f, 0);
        Color color = Rock.Lerp(_land.Color, 0.12f).Darkened(0.05f * (kind % 3));
        brush.Disc(new Vector2(middle.X, middle.Y), 0.7f, new Color(0, 0, 0, 0.35f), new Color(0, 0, 0, 0));
        Stone(new Vector3(-0.12f, -0.1f, 0.2f), 0.32f, new Vector3(0.1f, 0.05f, 0.55f + (0.08f * kind)), 0.2f);
        Stone(new Vector3(0.2f, 0.12f, 0.12f), 0.22f, new Vector3(0.22f, 0.2f, 0.3f + (0.04f * kind)), 0.13f);

        void Stone(Vector3 low, float wide, Vector3 high, float narrow)
        {
            ReadOnlySpan<Ball> balls = [new Ball(middle + low, wide), new Ball(middle + high, narrow)];
            brush.Hull(balls, Colors.Black.Lerp(color, 0.25f), _model.Outline, 9, isFlat: true);
            brush.Hull(balls, color, 0, 9);
        }
    }

    /// <summary>A bar above the head of whoever is hurt in the squad under the mouse. On everybody they would cover the faces.</summary>
    private void DrawHealth(BattleActor actor)
    {
        float health = (float)actor.Figure.Health / actor.Squad.MaximumHealth;
        if (health >= 1 || Fading <= 0)
        {
            return;
        }

        float wide = 34;
        Vector2 at = Ground.ToView(actor.At.X, actor.At.Y, FigureModel.HeightOf(actor.Look) + 0.12f) - new Vector2(wide / 2, 0);
        _brush.Bar(new Rect2(at - new Vector2(1, 1), new Vector2(wide + 2, 6)), new Color(Colors.Black, Fading));
        _brush.Bar(new Rect2(at, new Vector2(SquadCard.FilledOf(wide, health), 4)), new Color(health > 0.5f ? Colors.LimeGreen : health > 0.25f ? Colors.Orange : Colors.Red, Fading));
    }

    /// <summary>Text and signs that are as large at every distance.</summary>
    private void DrawMarks()
    {
        DrawBanners();
        _captions.Clear();
        if (Battle.IsOver)
        {
            // The last blow may have been that of a spell.
            foreach (BattleEffects.Telling telling in _effects.Tellings)
            {
                DrawTelling(telling);
            }

            DrawResult();
            return;
        }

        BattleSquad[] shown = [.. Battle.Squads.Where(squad => squad.IsActive && IsInSight(squad))];
        foreach (BattleSquad squad in shown)
        {
            DrawHealth(squad);
        }

        // Whatever comes first stays closest to its squad. A shield says nothing about who holds, so it never leaves the banner,
        // and that keeps the room for it.
        foreach (BattleSquad squad in Battle.Squads.Where(IsHolding))
        {
            Vector2 place = PlaceAbove(squad, line: 0, 9) - new Vector2(0, 5);
            _captions.Keep(new Rect2(place - new Vector2(9, 9), ShieldSize));
            DrawShield(place, StrengthOf(squad));
        }

        // The player waits for the name.
        if (_dragStart is null && Pointed is { } pointed)
        {
            DrawName(pointed);
        }

        foreach (BattleSquad squad in shown)
        {
            List<(string Text, Color Color)> notes = NotesOf(squad);
            foreach ((int line, (string text, Color color)) in notes.Index())
            {
                DrawAbove(squad, line, text, 14, color);
            }
        }

        // What a spell has done stands there longer than the damage of a critical hit, so every number that it would cover goes.
        foreach (BattleEffects.Telling telling in _effects.Tellings)
        {
            Rect2 room = DrawTelling(telling);
            _effects.Forget(spike => RoomOf(spike).Intersects(room));
        }

        foreach (BattleEffects.Spike spike in _effects.Spikes)
        {
            DrawSpike(spike);
        }

        DrawFates();
        if (IsTooFar && OnCard is null)
        {
            DrawBeside(_mouse, "Has to walk closer first");
        }

        if (Offer is { } offer && OnCard is null)
        {
            Rect2 area = Stage().Grow(-14);
            OrderSign.Draw(_marks, offer, (_mouse + new Vector2(22, 20)).Clamp(area.Position, area.End), 1.25f);
        }

        if (_dragStart is { } start)
        {
            _marks.DrawRect(new Rect2(start, _dragEnd - start).Abs(), Colors.White, filled: false, width: 2);
        }

        DrawNotice();
    }

    /// <summary>Finds out who is under the mouse, and which squads an order or that click is about.</summary>
    private void LightUp()
    {
        _lit.Clear();
        Pointed = Battle.IsOver || _dragStart is not null ? null
            : OnCard is { IsActive: true } card && IsInSight(card) && (AimedSpell is not { } wanted || IsFor(wanted, card)) ? card
            : GetViewport().GuiGetHoveredControl() is not null ? null
            : AimedSpell is { } spell ? TargetAt(_mouse, spell)
            : SquadAt(_mouse, isOurs: null) is { } index ? Battle.Squads[index]
            : null;
        foreach (BattleSquad squad in Battle.Squads)
        {
            // Whoever advances, or has to deal with somebody else first, fights another one than the order says.
            LightTarget(squad, squad.Order.Kind is OrderKind.Attack or OrderKind.Cast ? squad.Order.TargetSquad : -1);
            LightTarget(squad, squad.Order.Kind is OrderKind.Attack or OrderKind.Advance ? squad.Quarry : -1);
        }

        bool canAttack = AimedSpell is null && Pointed is { } pointed && pointed.Side != Side && _selected.Count > 0;
        if (canAttack)
        {
            _lit[Pointed!] = BattleOrders.ColorOf(OrderKind.Attack);
        }

        bool isOnGround = AimedSpell is null && !canAttack && !Battle.IsOver && _dragStart is null && OnCard is null && GetViewport().GuiGetHoveredControl() is null && Stage().HasPoint(_mouse);
        Offer = IsAutomatic || Selected is not { Length: > 0 } selected ? null
            : canAttack ? OrderKind.Attack
            : isOnGround ? OrderOnGround(selected, PointAt(_mouse), _isCtrlDown)
            : null;

        if (AimedSpell is { } aimed && Pointed is { } goal)
        {
            // Exactly those whom it would reach if it worked now.
            SpellDef cast = Champion!.Spells[aimed];
            foreach (BattleSquad affected in Battle.AffectedBy(cast, goal).Where(IsInSight))
            {
                _lit[affected] = BattleEffects.ColorOf(cast);
            }
        }

        if (HoveredAbility is { } help)
        {
            foreach (BattleSquad helped in Battle.ReachedBy(Champion!, help))
            {
                _lit[helped] = Colors.Gold;
            }
        }

        if (OnCard is not null && Pointed is { } found)
        {
            // Whoever looks at a card wants to know where on the field that squad is.
            _lit.TryAdd(found, Colors.White);
        }

        Pointer.Shape = canAttack || AimedSpell is not null ? Input.CursorShape.Cross : Input.CursorShape.Arrow;
    }

    /// <summary>Marks a squad in the colour of the order that somebody has about it, unless that of another one marks it more.</summary>
    /// <param name="target">Its number, or -1 for nobody.</param>
    private void LightTarget(BattleSquad squad, int target)
    {
        float strength = target >= 0 && Battle.Squads[target].IsActive ? StrengthOf(squad) : 0;
        if (strength > 0 && !(_lit.TryGetValue(Battle.Squads[target], out Color before) && before.A >= strength))
        {
            _lit[Battle.Squads[target]] = new Color(BattleOrders.ColorOf(squad.Order.Kind), strength);
        }
    }

    /// <summary>How well one sees what a squad has been told: that of the selected ones always, and while the battle is paused also that of the others.</summary>
    /// <returns>From 0 to 1. Always 0 for the enemy, and while the captains lead.</returns>
    private float StrengthOf(BattleSquad squad) => IsAutomatic || squad.Side != Side || !squad.IsActive ? 0 : _selected.Contains(squad.Index) ? Fading : IsPaused ? 0.5f : 0;

    /// <summary>1 during the battle. After the last blow everything that helps to lead it fades away.</summary>
    private float Fading => Math.Clamp(1 - (_sinceEnd / FadeSeconds), 0, 1);

    private void DrawOrders()
    {
        // Those of the selected squads lie on top.
        foreach (BattleSquad squad in Battle.Squads.OrderBy(StrengthOf))
        {
            if (StrengthOf(squad) is > 0 and var strength)
            {
                _orders.Draw(Battle, squad, strength);
            }
        }

        if (HoveredAbility is { } ability)
        {
            _orders.Reach(_turn.TileOf(Champion!.Centre), (float)ability.Radius / BattlePoint.Tile, Colors.Gold);
        }

        if (AimedSpell is { } spell && Champion is { } caster)
        {
            Color color = BattleEffects.ColorOf(caster.Spells[spell]);
            Vector2 from = _turn.TileOf(caster.Centre);
            _orders.Reach(from, (float)(caster.Spells[spell].Range + caster.Unit.Radius) / BattlePoint.Tile, color);
            if (IsTooFar)
            {
                _orders.Dashes(from, _turn.TileOf(Pointed!.Centre), 1.1f, color, 1, hasPoint: true);
            }
        }
    }

    /// <summary>The ability under the mouse, if it helps those around the champion and can still be used.</summary>
    private AbilityDef? HoveredAbility => OnAbility is { } number && Champion is { } champion && number < champion.Abilities.Count && !Battle.IsOver && !champion.IsUsed(number)
        && AbilityText.ReachesOthers(champion.Abilities[number]) ? champion.Abilities[number] : null;

    /// <summary>What a spell or an ability has done, above the squad that it was for. It rises a little.</summary>
    /// <returns>All of the screen that it covers until it is gone.</returns>
    private Rect2 DrawTelling(BattleEffects.Telling telling)
    {
        (float rise, float strength) = BattleEffects.ShapeOf(telling);
        Vector2 at = PlaceOf(telling);

        // All of the way up is taken from the beginning, so that nothing has to give way while it rises.
        Rect2 wanted = Captions.PlateOf(at, WidthOf(telling.Text, TellingSize), TellingSize).GrowSide(Godot.Side.Top, Rise);
        Vector2 away = MakeRoom(wanted, telling.Squad, telling.Text);
        at += away;
        at.Y = Math.Max(at.Y - (Rise * rise), Stage().Position.Y + FirstLine);
        Write(telling.Text, at, TellingSize, telling.Color, strength);
        return new Rect2(wanted.Position + away, wanted.Size);
    }

    /// <summary>How far a text or a sign has to move so that it lies on nothing else. See <see cref="Captions.Take"/>.</summary>
    private Vector2 MakeRoom(Rect2 wanted, BattleSquad squad, string text) =>
        _captions.Take(wanted, squad.Index, text, Stage().Position.Y, (room, isBelow) => _banners.CoveredBy(room, except: isBelow ? null : squad.Index));

    /// <summary>A line of text on a dark plate, so that it can be read on any ground.</summary>
    /// <param name="at">The left end of the line on which the letters stand.</param>
    /// <param name="strength">From 0 to 1.</param>
    private void Write(string text, Vector2 at, int size, Color color, float strength = 1)
    {
        Font font = ThemeDB.FallbackFont;
        _marks.DrawRect(Captions.PlateOf(at, WidthOf(text, size), size), new Color(Dark, 0.7f * strength));
        _marks.DrawStringOutline(font, at, text, fontSize: size, size: 4, modulate: new Color(0, 0, 0, strength));
        _marks.DrawString(font, at, text, fontSize: size, modulate: new Color(color, strength));
    }

    private static float WidthOf(string text, int size) => ThemeDB.FallbackFont.GetStringSize(text, fontSize: size).X;
    /// <summary>The damage of a critical hit, above whom it has hit.</summary>
    private void DrawSpike(BattleEffects.Spike spike)
    {
        Font font = ThemeDB.FallbackFont;
        (float rise, float strength) = BattleEffects.ShapeOf(spike);
        Vector2 at = RoomOf(spike).Position + new Vector2(0, TellingSize + (Rise * (1 - rise)));
        _marks.DrawStringOutline(font, at, TextOf(spike.Damage), fontSize: TellingSize, size: 6, modulate: new Color(0, 0, 0, strength));
        _marks.DrawString(font, at, TextOf(spike.Damage), fontSize: TellingSize, modulate: new Color(Colors.Gold, strength));
    }

    /// <summary>The damage of a critical hit stands where no other does. If there is no room at all, the older ones above the victim go.</summary>
    internal void ShowCritical(int figure, int damage)
    {
        Vector3 head = BattleEffects.HeadOf(_actors[figure]);
        Vector2? aside = FreePlaceFor(head, damage);
        if (aside is null)
        {
            Rect2 room = RoomOf(new BattleEffects.Spike(head, damage, Vector2.Zero, 0));
            _effects.Forget(spike => RoomOf(spike).Intersects(room));
        }

        _effects.Tell(_actors[figure], damage, aside ?? Vector2.Zero);
    }

    private static string TextOf(int damage) => $"{damage}!";

    /// <summary>All of the screen that the damage of a critical hit covers until it is gone.</summary>
    internal Rect2 RoomOf(BattleEffects.Spike spike)
    {
        float wide = ThemeDB.FallbackFont.GetStringSize(TextOf(spike.Damage), fontSize: TellingSize).X;
        Vector2 at = KeepInside(ToScreen(spike.At) + spike.Aside, wide / 2);
        return new Rect2(at - new Vector2(wide / 2, TellingSize + Rise + 2), new Vector2(wide, TellingSize + Rise));
    }

    /// <summary>In a close fight several critical hits land next to each other. Each new number stands beside or above those that are still there.</summary>
    /// <returns>How far from the head of the victim, or null if everything close to it is taken.</returns>
    private Vector2? FreePlaceFor(Vector3 head, int damage)
    {
        Rect2[] taken = [.. _effects.Spikes.Select(RoomOf), .. _captions.Rooms];
        Vector2 step = RoomOf(new BattleEffects.Spike(head, damage, Vector2.Zero, 0)).Size + new Vector2(8, 0);
        for (int row = 0; row < 3; row++)
        {
            // Farther away it would seem to belong to somebody else.
            foreach (int column in (int[])[0, 1, -1])
            {
                Vector2 aside = new(column * step.X, -row * step.Y);
                Rect2 room = RoomOf(new BattleEffects.Spike(head, damage, aside, 0));
                if (!taken.Any(other => other.Intersects(room)))
                {
                    return aside;
                }
            }
        }

        return null;
    }

    /// <summary>The left end of the line on which it stands in the beginning.</summary>
    private Vector2 PlaceOf(BattleEffects.Telling telling)
    {
        float half = WidthOf(telling.Text, TellingSize) / 2;
        Vector2 middle = telling.Squad.IsActive && IsInSight(telling.Squad)
            ? PlaceAbove(telling.Squad, Shields(telling.Squad) + NotesOf(telling.Squad).Count + (telling.Squad == Pointed ? 1 : 0), half)
            : KeepInside(ToScreen(telling.At, FigureModel.Height) - new Vector2(0, 14), half);
        return middle - new Vector2(half, 4);
    }

    /// <summary>A few words right below the mouse, or above it at the lower end of the field.</summary>
    private void DrawBeside(Vector2 mouse, string text)
    {
        const int Size = 14;
        Rect2 area = Stage();
        float wide = WidthOf(text, Size);
        Vector2 at = new(Math.Clamp(mouse.X + 16, area.Position.X + 4, area.End.X - wide - 4), mouse.Y + (mouse.Y + 40 > area.End.Y ? -14 : 32));
        Write(text, at, Size, Colors.White);
    }

    /// <summary>Whether a squad shows the shield of those who have been told to hold their place.</summary>
    private bool IsHolding(BattleSquad squad) => squad.Order.Kind == OrderKind.Hold && StrengthOf(squad) > 0;

    /// <summary>How many lines a shield takes away from the words above a squad.</summary>
    private int Shields(BattleSquad squad) => IsHolding(squad) ? 1 : 0;

    /// <summary>The sign of a squad that has been told to hold its place.</summary>
    private void DrawShield(Vector2 middle, float strength)
    {
        Vector2[] shape = [.. ((Vector2[])[new(-8, -9), new(0, -7), new(8, -9), new(8, 0), new(5, 6), new(0, 10), new(-5, 6), new(-8, 0)]).Select(corner => middle + corner)];
        _marks.DrawColoredPolygon(shape, new Color("5d6b80", strength));
        _marks.DrawColoredPolygon([shape[1], shape[2], shape[3], shape[4], shape[5]], new Color("8494ab", strength));
        _marks.DrawPolyline([.. shape, shape[0]], new Color(0, 0, 0, strength), 4, antialiased: true);
        _marks.DrawPolyline([.. shape, shape[0]], new Color(Colors.White, strength), 1.5f, antialiased: true);
    }

    private static int NoticeSize(Rect2 area) => area.Size.Y < 400 ? 20 : 26;

    private static float LineOf(int size) => MathF.Ceiling(size * 1.35f);

    /// <summary>A frame around the field and a line at its top say that the battle is paused, because it looks the same as one in which nothing happens.</summary>
    private void DrawNotice()
    {
        if (Notice is not { } notice)
        {
            return;
        }

        const float Slant = 14;
        Rect2 area = FreeArea();
        int size = NoticeSize(area);
        float half = (Widgets.HeadingFont.GetStringSize(notice, fontSize: size).X / 2) + 12;
        (float middle, float top, float bottom) = (area.GetCenter().X, area.Position.Y, area.Position.Y + LineOf(size));
        if (IsPaused)
        {
            _marks.DrawRect(SeenArea().Grow(-1.5f), Widgets.Gilt, filled: false, width: 3);
        }

        Vector2[] plate = [new(middle - half - Slant, top), new(middle - half, bottom), new(middle + half, bottom), new(middle + half + Slant, top)];
        _marks.DrawColoredPolygon(plate, Dark);
        _marks.DrawPolyline(plate, Widgets.Gilt, 2, antialiased: true);
        float baseline = ((top + bottom) / 2) + ((Widgets.HeadingFont.GetAscent(size) - Widgets.HeadingFont.GetDescent(size)) / 2);
        _marks.DrawString(Widgets.HeadingFont, new Vector2(middle - half, baseline), notice, HorizontalAlignment.Center, 2 * half, size, Widgets.Gilt);
    }

    /// <summary>One bar for a squad that has lost health or figures, right below its banner.</summary>
    private void DrawHealth(BattleSquad squad)
    {
        if (squad == Pointed || _banners.Of(squad.Index)?.Bar is not { } bar)
        {
            return;
        }

        float health = HealthOf(squad);
        _marks.DrawRect(bar.Grow(1), Colors.Black);
        _marks.DrawRect(new Rect2(bar.Position, new Vector2(SquadCard.FilledOf(bar.Size.X, health), bar.Size.Y)), SquadCard.ColorOf(health));
    }

    /// <summary>From 0 to 1, together with those who have fallen.</summary>
    private static float HealthOf(BattleSquad squad) => squad.Figures.Sum(figure => figure.Health) / ((float)squad.MaximumHealth * squad.Unit.Figures);

    /// <summary>Who that is, for whoever the mouse rests on.</summary>
    private void DrawName(BattleSquad squad) =>
        DrawAbove(squad, NotesOf(squad).Count, WordsAbout(squad, AimedSpell is { } aimed ? Champion!.Spells[aimed] : null), 15, Colors.White);

    /// <summary>Who a squad is, and how it is.</summary>
    /// <param name="spell">The one that would be cast on it, if there is one.</param>
    internal string WordsAbout(BattleSquad squad, SpellDef? spell)
    {
        int alive = squad.Figures.Count(figure => figure.IsAlive);
        long health = EffectText.PercentOf(squad.Figures.Sum(figure => (long)figure.Health), (long)squad.MaximumHealth * squad.Unit.Figures);
        string text = $"{squad.Unit.Name}, level {squad.Level}: {alive} of {squad.Unit.Figures}, {health}% health";

        // Only what harms them is ever resisted.
        return spell is { Target: SpellTarget.Foe } && squad.ResistanceTo(spell.Element) is not 0 and int resistance
            ? $"{text}, suffers {Math.Abs(resistance) / 100}% {(resistance > 0 ? "less" : "more")} from {Session.Content.Elements[spell.Element].Name}" : text;
    }

    /// <summary>
    /// What everybody can see about a squad: the spells and abilities that change it, the order to fight hand to hand while it could
    /// shoot, and that a creature is about to breathe at those in front of it. That one of the player hides is only a word above them, which stands in until somebody designs how it looks.
    /// </summary>
    private List<(string Text, Color Color)> NotesOf(BattleSquad squad)
    {
        List<(string Text, Color Color)> notes = [];
        if (squad.Changes.Count + squad.Voices.Count > 0)
        {
            notes.Add((string.Join(", ", [.. squad.Changes.Select(change => change.Spell.Name), .. squad.Voices.Select(voice => voice.Ability.Name)]), Colors.Gold));
        }

        if (squad.IsHidden)
        {
            notes.Add(($"Hidden, {(squad.HiddenMs + 999) / 1000} s", Colors.White));
        }

        if (squad.ChoosesBlows && squad.HasShotsLeft)
        {
            notes.Add(("Hand to hand", Colors.White));
        }

        if (squad.Unit.Breath is { } breath && squad.Figures.FirstOrDefault(Breathes) is { } figure)
        {
            notes.Add((figure.Breath!.IsDrawing ? $"{breath.Name} in a moment" : breath.Name, SpellPainter.GlowOf(Session.Content.Elements[breath.Element]).Lightened(0.35f)));
        }

        return notes;
    }

    /// <summary>How the battle ended, in large letters in the upper third of the field.</summary>
    private void DrawResult()
    {
        if (Result is not { } result)
        {
            return;
        }

        Rect2 area = Stage();
        Font font = Widgets.HeadingFont;
        int size = (int)Math.Min(64, area.Size.Y / 6);
        float strength = ResultStrength;
        Vector2 middle = new(area.GetCenter().X, area.Position.Y + (area.Size.Y * 0.24f));

        // A dark band that fades out to both sides of the word, so that it can be read on any ground.
        (float wide, float high) = (area.Size.X * 0.38f, size * 0.95f);
        float plain = Math.Min((font.GetStringSize(result, fontSize: size).X / 2) + 20, wide - 1);
        Band(-high, high, new Color(0.04f, 0.04f, 0.06f, 0.62f * strength));
        Band(-high, 2 - high, new Color(Widgets.Gilt, 0.8f * strength));
        Band(high - 2, high, new Color(Widgets.Gilt, 0.8f * strength));

        Color color = result switch { "Victory" => Widgets.Gilt, "Defeat" => new Color("ee8f7c"), _ => new Color("d5d8de") };
        Vector2 at = new(middle.X - wide, middle.Y + ((font.GetAscent(size) - font.GetDescent(size)) / 2));
        _marks.DrawStringOutline(font, at, result, HorizontalAlignment.Center, 2 * wide, size, 10, new Color(0, 0, 0, strength));
        _marks.DrawString(font, at, result, HorizontalAlignment.Center, 2 * wide, size, new Color(color, strength));

        void Band(float top, float bottom, Color paint)
        {
            Color clear = new(paint, 0);
            (float From, float To, Color First, Color Last)[] parts = [(-wide, -plain, clear, paint), (-plain, plain, paint, paint), (plain, wide, paint, clear)];
            foreach ((float from, float to, Color first, Color last) in parts)
            {
                _marks.DrawPolygon([middle + new Vector2(from, top), middle + new Vector2(to, top), middle + new Vector2(to, bottom), middle + new Vector2(from, bottom)], [first, last, last, first]);
            }
        }
    }

    /// <summary>A line of text right above or beside the banner of a squad, so that nobody takes it for that of another one. It never leaves the free area.</summary>
    /// <param name="line">How many other lines of words are below it.</param>
    private void DrawAbove(BattleSquad squad, int line, string text, int size, Color color)
    {
        float wide = WidthOf(text, size);
        Vector2 at = PlaceAbove(squad, Shields(squad) + line, wide / 2) - new Vector2(wide / 2, 0);
        Write(text, at + MakeRoom(Captions.PlateOf(at, wide, size), squad, text), size, color);
    }

    /// <summary>Where something stands that belongs to a squad: above its banner, or beside it where there is no room above.</summary>
    /// <param name="line">How many lines of text come before it. The first one stands closest to the banner.</param>
    /// <param name="half">Half of how wide it is, whatever stands there.</param>
    internal Vector2 PlaceAbove(BattleSquad squad, int line, float half)
    {
        const int LineHeight = Captions.LineHeight;
        if (_banners.Of(squad.Index) is not { } banner)
        {
            return KeepInside(ToScreen(_turn.TileOf(squad.Centre), FigureModel.Height) - new Vector2(0, 14 + (line * LineHeight)), half);
        }

        Rect2 stage = Stage();
        float highest = stage.Position.Y + FirstLine;
        float lowest = banner.Top.Y - 6;
        int above = Math.Max(0, Mathf.FloorToInt((lowest - highest) / LineHeight) + 1);
        if (line < above)
        {
            return KeepInside(new Vector2(banner.Top.X, lowest - (line * LineHeight)), half);
        }

        // Whatever has no room above the banner stands beside it, one line below the other, and rather not on the banner of somebody else.
        float down = Math.Max(highest, banner.Flag.Position.Y + 14) + ((line - above) * LineHeight);
        float aside = (banner.Cloth.Size.X / 2) + half + 6;
        (Vector2 right, Vector2 left) = (new(banner.Top.X + aside, down), new(banner.Top.X - aside, down));
        bool isLeft = right.X + half + 4 > stage.End.X || (left.X - half - 4 >= stage.Position.X && Covered(right) > Covered(left));
        return KeepInside(isLeft ? left : right, half);

        float Covered(Vector2 place) => _banners.CoveredBy(new Rect2(place - new Vector2(half, 13), 2 * half, 17), except: squad.Index);
    }

    /// <summary>Every squad has a banner above it. They fade away after the last blow, like everything else that helps to lead.</summary>
    private void PlaceBanners(float seconds)
    {
        List<(int Figure, Vector2 Head)>[] heads = [.. Battle.Squads.Select(_ => new List<(int, Vector2)>())];
        foreach (BattleActor actor in _actors.Where(actor => IsInTheBattle(actor) && IsInSight(actor.Squad)))
        {
            heads[actor.Squad.Index].Add((actor.Figure.Id, ToScreen(actor.At, FigureModel.HeightOf(actor.Look))));
        }

        _banners.Place(
            [.. Battle.Squads.Select(squad => (squad.Index, RankOf(squad), HealthOf(squad) < 1, IsHolding(squad), (IReadOnlyList<(int, Vector2)>)heads[squad.Index]))],
            Stage(), BannerSize, seconds);
    }

    /// <summary>They grow with the people, but are never so small that one cannot tell the colours. With large text they grow less than that, or they would hide the field.</summary>
    private float BannerSize => Math.Clamp(_zoom * 1.25f, 1 / Mathf.Sqrt(Math.Max(1, GetWindow().ContentScaleFactor)), 1.6f);

    private void DrawBanners()
    {
        if (Fading <= 0)
        {
            return;
        }

        _brush.Clear();
        foreach (BattleSquad squad in _banners.InOrder.Select(index => Battle.Squads[index]))
        {
            Color? edge = _lit.TryGetValue(squad, out Color light) ? light : _selected.Contains(squad.Index) ? Colors.White : null;
            _banners.Draw(squad.Index, RankOf(squad), CutOf(squad.Side), ColorOf(squad), edge, Fading);
        }

        _brush.DrawOn(_marks);
    }

    /// <summary>The lord of a side, one of its other champions, or neither.</summary>
    internal SquadRank RankOf(BattleSquad squad) =>
        OwnerOf(squad.Side) is >= 0 and var owner && Session.View.State.Players[owner].Lord == squad.SquadId ? SquadRank.Lord
        : squad.Unit.Role == UnitRole.Champion ? SquadRank.Champion
        : SquadRank.None;

    /// <summary>The cloth is cut in the way of those who carry it. Nobody has one of their own.</summary>
    private HouseShape? CutOf(int side) => Session.FactionOf(OwnerOf(side)) is { } faction ? Session.Content.Cultures[faction.Culture].Houses : null;

    /// <summary>For the test: the places of all texts and signs above squads.</summary>
    internal IReadOnlyList<Rect2> Written => _captions.Rooms;

    /// <summary>For the test: where the banner of a squad is seen, or null.</summary>
    internal SquadBanners.Shown? BannerOf(BattleSquad squad) => _banners.Of(squad.Index);

    /// <summary>For the test: how much memory the sheets of the next battle may take, in bytes. See <see cref="SpriteStore"/>.</summary>
    internal static long RoomForSheets { get; set; } = SpriteStore.UsualRoom;

    /// <summary>For the test: whether a sheet is in memory.</summary>
    internal bool HasSheet(SpriteSheet sheet) => _sprites is not null && _sprites.Has(sheet);

    /// <summary>For the test: whether the pictures of everybody who can die are in memory.</summary>
    internal bool HasBodies => _sprites is { HasBodies: true };

    /// <summary>For the test: everybody who has fallen for good.</summary>
    internal IEnumerable<BattleActor> Dead => _actors.Where(actor => actor.IsDead);

    /// <summary>For the test: what shows somebody in the last picture, or null if they are too far away from it.</summary>
    internal Appearance? AppearanceOf(BattleFigure figure) => _seen[figure.Id];

    /// <summary>For the test: where somebody is drawn, and where the rules say that they are.</summary>
    internal (Vector2 Drawn, Vector2 Real) PlaceOf(BattleFigure figure) => (_crowd.PlaceOf(figure.Id), _places[figure.Id]);

    /// <summary>No text leaves the part of the screen where the battle is seen.</summary>
    /// <param name="half">Half of how wide it is.</param>
    private Vector2 KeepInside(Vector2 place, float half)
    {
        Rect2 area = Stage();
        return place.Clamp(area.Position + new Vector2(half + 4, FirstLine), area.End - new Vector2(half + 4, 8));
    }

    /// <summary>Somebody who only sees backs would not know that the captains have ordered it. The player knows their own orders.</summary>
    private void TellWhoGivesUp()
    {
        if (_givenUp is not null)
        {
            return;
        }

        foreach (int side in IsAutomatic ? (int[])[1 - Side, Side] : [1 - Side])
        {
            BattleSquad[] able = [.. Battle.Squads.Where(squad => squad.Side == side && squad.IsActive && squad.CanFlee)];
            if (able.Length > 0 && Array.TrueForAll(able, squad => squad.Order.Kind == OrderKind.Retreat))
            {
                _givenUp = side == Side ? "Your captains give up the battle and retreat." : $"{Session.NameOf(OwnerOf(side))} gives up the battle and retreats.";
                _sinceGivenUp = 0;
            }
        }
    }

    private BattleSquad? TargetAt(Vector2 screen, int spell) =>
        SquadAt(screen, isOurs: Champion!.Spells[spell].Target == SpellTarget.Friend) is { } index ? Battle.Squads[index] : null;

    private void CastAt(Vector2 screen)
    {
        if (AimedSpell is { } spell && TargetAt(screen, spell) is { } target)
        {
            CastOn(target);
        }
    }

    private void Advance()
    {
        for (int id = 0; id < _previous.Length; id++)
        {
            _previous[id] = Battle.Figures[id].Position;
            _healthBefore[id] = Battle.Figures[id].Health;
        }

        // Where a squad stood is known only from before, because a spell may leave nobody of it.
        Vector2?[] centres = [.. Battle.Squads.Select(squad => squad.IsActive ? _turn.TileOf(squad.Centre) : (Vector2?)null)];

        _opponent.Act(Battle);
        if (IsAutomatic)
        {
            _autopilot.Act(Battle);
        }
        else
        {
            _autopilot.Cast(Battle);
        }

        TellWhoGivesUp();
        IReadOnlyList<BattleEvent> events = Battle.Step();
        foreach (BattleEvent happened in events)
        {
            switch (happened)
            {
                case ShotFired shot:
                    ShowShot(shot);
                    break;
                case ShotBurst burst:
                    ShowBurst(burst, events);
                    break;
                case SpellCast cast:
                    foreach (BattleActor caster in _actors.Where(actor => actor.Squad.Index == cast.BySquad))
                    {
                        caster.Release();
                    }

                    ShowSpell(cast, events, centres);
                    break;
                case AbilityUsed used:
                    if (IsInSight(Battle.Squads[used.Squad]))
                    {
                        BattleSquad by = Battle.Squads[used.Squad];
                        _effects.Tell(by, _turn.TileOf(by.Centre), AbilityText.Done(used.Ability, used.Reached), Colors.Gold);
                        Sound(SoundCue.March, by);
                    }

                    break;
                case SquadHidden hidden:
                    if (Battle.Squads[hidden.Squad] is var gone && !IsInSight(gone))
                    {
                        (_hasHidden, _sinceHidden) = ($"{EffectText.One(gone.Unit)} of the enemy has hidden.", 0);
                    }

                    break;
                case FigureHit hit:
                    _actors[hit.Figure].Suffer();
                    if (hit.Kind is not (HitKind.Spell or HitKind.Breath))
                    {
                        _effects.Hurt(_actors[hit.Figure], PlaceOfBlow(hit.Figure, hit.ByFigure), _actors[hit.Figure].At - _actors[hit.ByFigure].At);
                        if (hit.IsCritical)
                        {
                            ShowCritical(hit.Figure, hit.Damage);
                            Sound(SoundCue.Critical, hit.Figure);
                        }

                        Sound(hit.Kind == HitKind.Impact ? SoundCue.RideDown : _actors[hit.Figure].Look.Armoured ? SoundCue.BlowOnArmour : SoundCue.Blow, hit.Figure);
                    }

                    if (hit.Kind is not (HitKind.Shot or HitKind.Burst or HitKind.Spell or HitKind.Breath))
                    {
                        _actors[hit.ByFigure].Strike();
                    }

                    if (!_hasMetEnemy)
                    {
                        // Fast speeds would otherwise skip the moment where orders matter most.
                        _hasMetEnemy = true;
                        if (!IsAutomatic && Settings.BattleSpeed > 2)
                        {
                            SetPaused(true);
                            _hasStoppedByItself = true;
                        }
                    }

                    break;
                case BlowMissed missed:
                    _actors[missed.ByFigure].Strike();
                    Sound(SoundCue.Miss, missed.ByFigure);
                    break;
                case FigureAvoided avoided:
                    if (avoided.Kind != HitKind.Shot)
                    {
                        _actors[avoided.ByFigure].Strike();
                        Sound(avoided.IsSeen ? SoundCue.Parry : SoundCue.Miss, avoided.Figure);
                    }

                    if (avoided.IsSeen)
                    {
                        _actors[avoided.Figure].Shake(stagger: null);
                        _effects.Parry(_actors[avoided.Figure], PlaceOfBlow(avoided.Figure, avoided.ByFigure));
                    }

                    break;
                case FigureStaggered staggered:
                    _actors[staggered.Figure].Shake(staggered.Stagger);
                    if (staggered.Stagger >= Stagger.ThrownBack)
                    {
                        _effects.Throw(_actors[staggered.Figure].At);
                    }

                    break;
                case FigureDied died:
                    Sound(DeathOf(_actors[died.Figure].Look), died.Figure);
                    PartFromMount(died);
                    break;
                case SquadArrived arrived:
                    Welcome(Battle.Squads[arrived.Squad]);
                    break;
                case BattleEnded ended:
                    End(ended.Outcome);
                    break;
                default:
                    break;
            }
        }

        FollowBreaths(events);

        // Last, because that nobody of a squad is left matters more than what a spell has done to it.
        TellOfTheFallen(events, centres);
    }

    /// <summary>Where a blow meets somebody, from their feet: at the chest, on the side from which it came.</summary>
    private Vector3 PlaceOfBlow(int figure, int byFigure)
    {
        BattleActor actor = _actors[figure];
        Vector2 at = (_actors[byFigure].At - actor.At).Normalized() * actor.Squad.Unit.Radius * 0.7f / BattlePoint.Tile;
        return new Vector3(at.X, at.Y, FigureModel.HeightOf(actor.Look) * 0.62f);
    }

    private void ShowShot(ShotFired shot)
    {
        BattleActor shooter = _actors[shot.ByFigure];
        Vector2 from = _crowd.PlaceOf(shot.ByFigure);
        Vector2 to = _crowd.PlaceOf(shot.AtFigure);
        if (!shot.WillHit)
        {
            // Only where a shot bursts does it matter to anybody where it comes down.
            to = shot.Place is { } place ? _turn.TileOf(place) : to + ((to - from).Normalized().Orthogonal() * (shot.ByFigure % 2 == 0 ? 1 : -1));
        }

        _effects.Shoot(shooter, shot.WillHit ? _actors[shot.AtFigure] : null, from, to, (double)shot.FlightTicks / Battle.TicksPerSecond, ElementOf(shooter));
        shooter.Shoot();
        Sound(SoundCue.Shot, shot.ByFigure);
    }

    /// <param name="events">Everything that happened together with it.</param>
    private void ShowBurst(ShotBurst burst, IReadOnlyList<BattleEvent> events)
    {
        BattleActor shooter = _actors[burst.ByFigure];
        ElementDef? element = ElementOf(shooter);
        Vector2[] feet = [.. events.OfType<FigureHit>().Where(hit => hit.ByFigure == burst.ByFigure && hit.Kind is HitKind.Shot or HitKind.Burst).Select(hit => _actors[hit.Figure].At)];
        _effects.ComeDown(element, _turn.TileOf(burst.At), (float)shooter.Squad.Unit.Ranged!.Burst!.Radius / BattlePoint.Tile, feet);
        if (element is not null)
        {
            Heard?.Invoke(SoundCue.Spell, ToScreen(burst.At));
        }
    }

    /// <summary>Of the shots of somebody, or null if they are only of wood and steel.</summary>
    private ElementDef? ElementOf(BattleActor shooter) => shooter.Squad.Unit.Ranged?.Element is { } element ? Session.Content.Elements[element] : null;

    /// <summary>Lights up everybody whom a spell reaches, and says what it has done.</summary>
    /// <param name="events">Everything that happened together with it.</param>
    /// <param name="centres">Where each squad was before the spell, or null for those who had left the battle already.</param>
    private void ShowSpell(SpellCast cast, IReadOnlyList<BattleEvent> events, Vector2?[] centres)
    {
        if (centres[cast.AtSquad] is not { } middle)
        {
            return;
        }

        Heard?.Invoke(SoundCue.Spell, ToScreen(middle));
        float radius = (float)cast.Spell.Radius / BattlePoint.Tile;
        BattleSquad target = Battle.Squads[cast.AtSquad];
        BattleSquad[] reached = [.. Battle.Squads.Where(squad => squad.Side == target.Side && centres[squad.Index] is { } centre && (squad == target || centre.DistanceTo(middle) <= radius))];
        BattleFigure[] figures = [.. reached.SelectMany(squad => squad.Figures).Where(figure => _healthBefore[figure.Id] > 0)];
        ElementDef element = Session.Content.Elements[cast.Spell.Element];
        _effects.Cast(cast.Spell, element, [.. reached.Select(squad => centres[squad.Index]!.Value)], [.. figures.Select(figure => _actors[figure.Id].At)]);
        string text = EffectText.Done(cast.Spell, Battle.Squads[cast.BySquad], events, healed: figures.Count(figure => figure.Health > _healthBefore[figure.Id]));
        _effects.Tell(target, middle, text, SpellPainter.GlowOf(element).Lightened(0.35f));
    }

    /// <summary>The last blow has fallen. The field stays for a moment, so that the player sees how it ended.</summary>
    private void End(BattleOutcome outcome)
    {
        IsPaused = false;
        _dragStart = null;
        Aim(null);
        if (CueOf(outcome, Side) is { } cue)
        {
            Heard?.Invoke(cue, Stage().GetCenter());
        }

        EmitSignal(SignalName.PauseChanged);
    }

    private void Sound(SoundCue cue, int figure) => Heard?.Invoke(cue, ToScreen(_actors[figure].At));

    private void Sound(SoundCue cue, BattleSquad squad) => Heard?.Invoke(cue, ToScreen(_turn.TileOf(squad.Centre)));

    private static SoundCue DeathOf(LookDef look)
    {
        const int Giant = 13000;
        return look.Body != BodyShape.Person ? SoundCue.AnimalDeath : look.Size >= Giant ? SoundCue.GiantDeath : SoundCue.Death;
    }

    private void Select(Vector2 from, Vector2 to, bool isAdding)
    {
        if (!isAdding)
        {
            _selected.Clear();
        }

        if (from.DistanceTo(to) < DragThreshold)
        {
            if (SquadAt(to, isOurs: true) is { } clicked)
            {
                _selected.Add(clicked);
            }

            BeHeard();
            return;
        }

        // Touching the feet or the chest is enough.
        Rect2 box = new Rect2(from, to - from).Abs();
        _selected.UnionWith(_actors
            .Where(actor => actor.Squad.Side == Side && IsInTheBattle(actor))
            .Where(actor => box.HasPoint(ToScreen(actor.At)) || box.HasPoint(ToScreen(actor.At, FigureModel.HeightOf(actor.Look) * 0.6f)))
            .Select(actor => actor.Squad.Index));
        BeHeard();
    }

    /// <summary>
    /// The squad of whoever is seen at a point of the screen, or null. Banners are drawn over everybody, so they come first. Where
    /// bodies cover each other, the one in front counts, as it is drawn. A click close beside a banner or a body still means it,
    /// because figures are small from far away.
    /// </summary>
    /// <param name="isOurs">Null for either side.</param>
    private int? SquadAt(Vector2 screen, bool? isOurs)
    {
        if (_banners.At(screen, index => IsWanted(Battle.Squads[index])) is { } flag)
        {
            return flag;
        }

        (BattleActor? found, float closest) = (null, ClickDistance);
        foreach (BattleActor actor in _actors.Where(actor => IsInTheBattle(actor) && IsWanted(actor.Squad)))
        {
            float distance = DistanceTo(actor, screen);
            if (distance < closest || (distance == closest && found is not null && DepthOf(actor) > DepthOf(found)))
            {
                (found, closest) = (actor, distance);
            }
        }

        return (closest > 0 ? _banners.At(screen, index => IsWanted(Battle.Squads[index]), near: 3) : null) ?? found?.Squad.Index;

        bool IsWanted(BattleSquad squad) => squad.IsActive && IsInSight(squad) && (isOurs is null || (squad.Side == Side) == isOurs);
    }

    /// <summary>Whoever has more of it is drawn in front.</summary>
    private static float DepthOf(BattleActor actor) => actor.At.X + actor.At.Y;

    /// <summary>From a point of the screen to the body of somebody as it is drawn now, or nothing if it covers the point.</summary>
    private float DistanceTo(BattleActor actor, Vector2 screen) => Math.Max(0, _model.PartsOf(actor.Look, actor.Pose, actor.At).Min(part =>
        screen.DistanceTo(Geometry2D.GetClosestPointToSegment(screen, ToScreen(part.From), ToScreen(part.To))) - (part.Radius * Ground.Unit * _zoom)));

    /// <summary>A point of the screen where somebody can be clicked, because nobody else of that side is in front of it, and no banner of theirs. Null if there is none.</summary>
    /// <param name="forBothSides">Whether nobody of the other side may be in front either, as when the mouse only rests there.</param>
    internal Vector2? SpotOn(BattleFigure figure, bool forBothSides = false)
    {
        BattleActor actor = _actors[figure.Id];
        BattleActor[] before = [.. _actors.Where(other => IsInTheBattle(other) && (forBothSides || other.Squad.Side == actor.Squad.Side) && other.Squad != actor.Squad && DepthOf(other) >= DepthOf(actor))];
        return _model.PartsOf(actor.Look, actor.Pose, actor.At)
            .SelectMany(part => Enumerable.Range(0, 5).Select(step => ToScreen(part.From.Lerp(part.To, step / 4f))))
            .Where(point => before.All(other => DistanceTo(other, point) > 0) && _banners.At(point, index => (forBothSides || Battle.Squads[index].Side == actor.Squad.Side) && index != actor.Squad.Index) is null)
            .Select(point => (Vector2?)point)
            .FirstOrDefault();
    }

    /// <param name="onlyWalk">Whether nobody stops for a fight on the way, wherever it leads.</param>
    private void OrderAt(Vector2 screen, bool onlyWalk)
    {
        if (HasNobody())
        {
            return;
        }

        if (SquadAt(screen, isOurs: false) is { } target)
        {
            Attack(Battle.Squads[target]);
            return;
        }

        BattlePoint point = PointAt(screen);
        OrderKind order = OrderOnGround(Selected, point, onlyWalk);
        if (order == OrderKind.Advance)
        {
            GroupOrder.Advance(Battle, Selected, point);
        }
        else
        {
            GroupOrder.Move(Battle, Selected, point);
        }

        _orders.Answer(ToTile(screen), null, order);
        Heard?.Invoke(SoundCue.March, screen);
    }

    /// <summary>Towards an enemy squads advance and fight on the way. Away from them all they only walk, or nobody could ever be led out of a fight.</summary>
    private OrderKind OrderOnGround(BattleSquad[] squads, BattlePoint point, bool onlyWalk) =>
        !onlyWalk && GroupOrder.IsTowardsEnemy(Battle, squads, point) ? OrderKind.Advance : OrderKind.Move;

    private BattlePoint PointAt(Vector2 screen) => _turn.PointAt(ToTile(screen));
}
