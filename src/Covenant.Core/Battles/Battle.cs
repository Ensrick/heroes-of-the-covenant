using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Battles;

/// <summary>
/// One battle, advanced in fixed ticks. Played, watched and automatic battles all run this class;
/// game speed only changes how often <see cref="Step"/> is called.
/// </summary>
public sealed partial class Battle
{
    public const int Attacker = 0;
    public const int Defender = 1;
    public const int TickMs = 50;
    public const int TicksPerSecond = 1000 / TickMs;

    /// <summary>Without any damage for this long the battle is a stalemate.</summary>
    public const int StalemateTicks = 60 * TicksPerSecond;

    private const int FieldRefreshTicks = 10;
    private const int GuardRadius = 6 * BattlePoint.Tile;
    private const int FormationSpacing = 900;

    /// <summary>Nobody keeps in step with others any more once an enemy is this close.</summary>
    internal const int NearRadius = 8 * BattlePoint.Tile;

    /// <summary>
    /// Whoever was told to attack somebody first fights those who are this close, unless the way that is left to the target is
    /// shorter than the other number. Both count from edge to edge.
    /// </summary>
    private const int BesideGap = 3 * BattlePoint.Tile / 2;
    private const int FarGap = 3 * BattlePoint.Tile;

    /// <summary>For this long after being shot at, a guarding squad goes for the shooters.</summary>
    private const int UnderFireTicks = 5 * TicksPerSecond;

    /// <summary>Way left at which a moving figure starts to look for its own place in the formation.</summary>
    private const int FormingDistance = 3 * Arena.StraightStep;

    private readonly GameRules _rules;
    private readonly Rng _rng;
    private readonly List<BattleSquad> _squads = [];
    private readonly List<BattleFigure> _figures = [];
    private readonly List<BattleSquad> _squadOfFigure = [];
    private readonly List<Projectile> _projectiles = [];
    private readonly List<PendingHit> _hits = [];
    private readonly List<BattleEvent> _events = [];
    private readonly Dictionary<int, int[]> _fieldsToSquads = [];
    private readonly Dictionary<int, int[]> _fieldsToPoints = [];
    private readonly int[][] _fieldsToEdges;
    private readonly ulong _seed;
    private int _lastDamageTick;

    /// <param name="attackers">In the order of their army. The first of them begin, and the others wait where there are <paramref name="slots"/>.</param>
    /// <param name="defenders">The same for the other side.</param>
    /// <param name="slots">See <see cref="Slots"/>.</param>
    public Battle(GameRules rules, Arena arena, IReadOnlyList<SquadSetup> attackers, IReadOnlyList<SquadSetup> defenders, Rng rng, int? slots = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(slots ?? 1, 1, nameof(slots));
        _rules = rules;
        _rng = rng;
        _seed = rng.Save().State;
        Arena = arena;
        Slots = slots;
        _fieldsToEdges = [arena.DistancesTo(arena.EdgeOf(Attacker)), arena.DistancesTo(arena.EdgeOf(Defender))];
        _grid = new FigureGrid(arena.Width, arena.Height);
        Deploy(Attacker, attackers);
        Deploy(Defender, defenders);
        _stands = new bool[_figures.Count];
        _fights = new bool[_figures.Count];
        _hasStanding = _squads.Exists(squad => squad.Standing.Count > 0);
        Outcome = DecideOutcome();
    }

    public Arena Arena { get; }

    public int Tick { get; private set; }

    public BattleOutcome Outcome { get; private set; }

    public bool IsOver => Outcome != BattleOutcome.Undecided;

    /// <summary>For how long nobody has been hurt. With <see cref="StalemateTicks"/> the battle is over.</summary>
    public int QuietTicks => Tick - _lastDamageTick;

    public IReadOnlyList<BattleSquad> Squads => _squads;

    public IReadOnlyList<BattleFigure> Figures => _figures;

    public BattleSquad SquadOf(int figure) => _squadOfFigure[figure];

    /// <summary>Whether the other side has won. A battle without a decision has no loser.</summary>
    public bool HasLost(int side) => Outcome == (side == Attacker ? BattleOutcome.DefenderWins : BattleOutcome.AttackerWins);

    /// <returns>False when the order makes no sense, for example for a dead squad, a friendly target or one that nobody sees.</returns>
    public bool Give(BattleCommand command)
    {
        if (Commanded(command.Side, command.Squad) is not { } squad)
        {
            return false;
        }

        SquadOrder order = command.Order;
        if (order.Kind == OrderKind.Cast)
        {
            if (!CanCast(squad, order.Spell, order.TargetSquad))
            {
                return false;
            }
        }
        else if (order.Kind == OrderKind.Attack)
        {
            if (!CanFind(squad, order.TargetSquad) || _squads[order.TargetSquad].Side == squad.Side)
            {
                return false;
            }
        }
        else if (order.Kind is OrderKind.Move or OrderKind.Advance)
        {
            BattlePoint destination = Arena.Clamp(order.Destination);
            GridPoint start = squad.FigureList.Find(figure => figure.IsAlive)!.Position.Cell;
            int[] field = Arena.DistancesTo([destination.Cell]);
            if (field[Arena.IndexOf(start)] == int.MaxValue)
            {
                destination = BattlePoint.CentreOf(Arena.NearestReachable(start, destination.Cell));
                field = Arena.DistancesTo([destination.Cell]);
            }

            order = order with { Destination = destination };
            _fieldsToPoints[squad.Index] = field;
        }

        // After a spell a squad goes on with what it was told before that, and not with another spell.
        squad.Later = order.Kind != OrderKind.Cast ? SquadOrder.Guard : squad.Order.Kind == OrderKind.Cast ? squad.Later : squad.Order;
        squad.Order = order;
        squad.Pace = command.Pace;
        squad.IsJoining = false;
        squad.IsOwnChoice = command.IsOwnChoice && order.Kind == OrderKind.Cast;
        squad.CastingMs = 0;
        NoteWhetherCalledOff(squad.Side);
        LeaveOthers(squad);
        StartWalking(squad);
        return true;
    }

    /// <returns>False for a squad that knows no spells and has no abilities, and where an order would be refused.</returns>
    public bool Give(SpellChoice choice)
    {
        if (Commanded(choice.Side, choice.Squad) is not { } squad || squad.Spells.Count + squad.Abilities.Count == 0)
        {
            return false;
        }

        squad.CastsAlone = choice.CastsAlone;
        if (squad.IsOwnChoice && !choice.CastsAlone)
        {
            GoOn(squad);
        }

        return true;
    }

    /// <returns>False for a squad without shots, which fights hand to hand anyway, and where an order would be refused.</returns>
    public bool Give(WeaponChoice choice)
    {
        if (Commanded(choice.Side, choice.Squad) is not { HasShotsLeft: true } squad)
        {
            return false;
        }

        squad.ChoosesBlows = choice.HandToHand;
        return true;
    }

    /// <summary>Advances one tick and returns what happened. The list is reused by the next call.</summary>
    public IReadOnlyList<BattleEvent> Step()
    {
        _events.Clear();
        if (IsOver)
        {
            return _events;
        }

        _events.AddRange(_news);
        _news.Clear();
        if (Tick % FieldRefreshTicks == 0)
        {
            _fieldsToSquads.Clear();
        }

        // Everyone acts on the same picture of the battlefield, so the order of the list favours nobody.
        BattlePoint[] before = new BattlePoint[_figures.Count];
        foreach (BattleFigure figure in _figures)
        {
            before[figure.Id] = figure.Position;
            _stands[figure.Id] = Stands(figure);
            _fights[figure.Id] = FightsHandToHand(figure);
            figure.IsBraced = IsReadyForCharge(figure);
        }

        FillGrid(before);
        EndSpells();
        LeadTheNew();
        AdvanceAbilities();

        // Each choice rests only on where everybody was before, and on whom they fought then.
        int[] quarries = [.. _squads.Select(squad => squad.IsActive ? FindQuarry(squad) : -1)];
        foreach (BattleSquad squad in _squads)
        {
            squad.Quarry = quarries[squad.Index];
            squad.Pace = squad.Pace > 0 && squad.IsActive && IsNear(squad) ? 0 : squad.Pace;
        }

        BattlePoint[] after = [.. before];
        foreach (BattleSquad squad in _squads)
        {
            if (squad.IsActive)
            {
                Act(squad, quarries[squad.Index], before, after);
            }
        }

        FlyTheDead(after);
        FlyProjectiles();
        ApplyHits();
        ApplySpells();
        for (int id = 0; id < _figures.Count; id++)
        {
            _figures[id].Position = after[id];
        }

        _squads.ForEach(squad => squad.ForgetCentre());

        LetSquadsEscape();
        FillSlots();
        Tick++;
        Outcome = DecideOutcome();
        if (IsOver)
        {
            _events.Add(new BattleEnded(Outcome));
        }

        return _events;
    }

    /// <summary>Fingerprint of everything that decides the rest of the battle.</summary>
    public ulong Hash()
    {
        StateHash hash = new();
        hash.Add(Tick);
        hash.Add(_lastDamageTick);
        hash.Add(unchecked((long)_seed));
        foreach (BattleSquad squad in _squads)
        {
            hash.Add((long)squad.Order.Kind);
            hash.Add(squad.Order.TargetSquad);
            hash.Add(squad.Order.Destination.X);
            hash.Add(squad.Order.Destination.Y);
            hash.Add(squad.HasEscaped ? 1 : 0);
            hash.Add(squad.LastShooter);
            hash.Add(squad.LastShotTick);
            hash.Add(squad.Order.Spell);
            hash.Add(squad.Mana);
            hash.Add(squad.CastingMs);
            hash.Add(squad.ChoosesBlows ? 1 : 0);
            hash.Add((long)squad.Later.Kind);
            hash.Add(squad.Later.TargetSquad);
            hash.Add(squad.Later.Destination.X);
            hash.Add(squad.Later.Destination.Y);
            hash.Add(squad.IsOwnChoice ? 1 : 0);
            hash.Add(squad.CastsAlone ? 1 : 0);
            hash.Add(squad.Pace);
            foreach ((SpellDef spell, int endsAt) in squad.Changes)
            {
                hash.Add(spell.Id);
                hash.Add(endsAt);
            }

            squad.AddAbilitiesTo(hash);
        }

        foreach (BattleFigure figure in _figures)
        {
            hash.Add(figure.Position.X);
            hash.Add(figure.Position.Y);
            hash.Add(figure.Health);
            hash.Add(figure.Cooldown);
            hash.Add(figure.ShotsLeft);
            hash.Add(figure.HasArrived ? 1 : 0);
            hash.Add(figure.Place?.X ?? -1);
            hash.Add(figure.Place?.Y ?? -1);
            hash.Add(figure.IsCutOff ? 1 : 0);
            hash.Add(figure.Victim);
            hash.Add(figure.StandingMs);
            hash.Add(figure.DownMs);
            hash.Add(figure.SteadyMs);
            hash.Add(figure.ReelingMs);
            hash.Add(figure.ComposedMs);
            hash.Add(figure.Interruptions);
            hash.Add(figure.Thrown.X);
            hash.Add(figure.Thrown.Y);
            hash.Add(figure.Momentum);
            hash.Add(figure.Heading.X);
            hash.Add(figure.Heading.Y);
            hash.Add(figure.Trampled.Count);
            figure.Trampled.ForEach(victim => hash.Add(victim));
            figure.Crash?.AddTo(hash);
            figure.Breath?.AddTo(hash);
            if (_squadOfFigure[figure.Id].Unit.Melee.Blows is not null)
            {
                hash.Add(figure.BlowsStruck);
            }
        }

        foreach (Projectile projectile in _projectiles)
        {
            hash.Add(projectile.By);
            hash.Add(projectile.At);
            hash.Add(projectile.WillHit ? projectile.Attack : 0);
            hash.Add(projectile.LandsAt);
            if (projectile.Place is { } place)
            {
                hash.Add(place.X);
                hash.Add(place.Y);
                hash.Add(projectile.Attack);
            }
        }

        if (Slots is not null)
        {
            AddReserve(hash);
        }

        hash.Add(unchecked((long)_rng.Save().State));
        return hash.Value;
    }

    /// <summary>Everybody who has a slot starts in the <see cref="Formation"/> of their side.</summary>
    private void Deploy(int side, IReadOnlyList<SquadSetup> setups)
    {
        int first = Math.Min(setups.Count, Slots ?? setups.Count);
        BattlePoint[] places = Formation.PlacesOf(Arena, side, [.. setups.Take(first).Select(setup => setup.Unit)]);
        for (int number = 0; number < first; number++)
        {
            AddSquad(side, setups[number], places[number]);
        }

        _waiting[side].AddRange(setups.Skip(first));
    }

    private void AddSquad(int side, SquadSetup setup, BattlePoint centre)
    {
        UnitDef unit = setup.Unit;
        BattleSquad squad = new(_squads.Count, side, setup, _rules);
        _squads.Add(squad);
        for (int slot = 0; slot < setup.FigureHealth.Count; slot++)
        {
            BattlePoint place = Arena.Clamp(PlaceInSquad(centre, side, slot, setup.FigureHealth.Count, unit.Radius));
            place = Arena.IsOpen(place) ? place : BattlePoint.CentreOf(Arena.NearestOpen(place.Cell));
            int health = Math.Clamp(setup.FigureHealth[slot], 1, squad.MaximumHealth);
            BattleFigure figure = new(_figures.Count, slot, health, squad.ShotsAtStart, place)
            {
                Crash = unit.Crash is null ? null : new BattleCrash(),
                Breath = unit.Breath is null ? null : new BattleBreath(),
            };
            squad.FigureList.Add(figure);
            _figures.Add(figure);
            _squadOfFigure.Add(squad);
        }
    }

    /// <summary>Two ranks, the front one nearer the enemy.</summary>
    private BattlePoint PlaceInSquad(BattlePoint centre, int side, int slot, int count, int radius)
    {
        int spacing = Math.Max(FormationSpacing, radius * 2);
        int perRank = (count + 1) / 2;
        int rank = slot / perRank;
        int inRank = rank == 0 ? perRank : count - perRank;
        int file = slot % perRank;
        return Arena.Beside(centre, side, -rank * spacing, ((2 * file) - (inRank - 1)) * spacing / 2);
    }

    private void Act(BattleSquad squad, int quarry, BattlePoint[] before, BattlePoint[] after)
    {
        bool isWalking = IsWalking(squad, quarry);
        if (squad.Order.Kind == OrderKind.Advance && !isWalking)
        {
            // Wherever the fight leads them, they look for their way again afterwards.
            StartWalking(squad);
        }

        foreach (BattleFigure figure in squad.FigureList)
        {
            if (!figure.IsAlive)
            {
                continue;
            }

            // An interrupted attack waits. It neither starts over nor gets done in the meantime.
            bool isInterrupted = figure.IsInterrupted;
            if (!isInterrupted)
            {
                figure.Cooldown = Math.Max(1 - TickMs, figure.Cooldown - TickMs);
            }

            figure.SteadyMs = Math.Max(0, figure.SteadyMs - TickMs);
            figure.ComposedMs = Math.Max(0, figure.ComposedMs - TickMs);
            figure.DownMs = Math.Max(0, figure.DownMs - TickMs);
            figure.ReelingMs = Math.Max(0, figure.ReelingMs - TickMs);
            if (figure.Breath is { } breath)
            {
                breath.PauseMs = Math.Max(0, breath.PauseMs - TickMs);
            }

            (figure.LastVictim, figure.Victim) = (figure.Victim, -1);

            // Nobody breaks out and breathes at the same time. Whatever has begun first goes on.
            if ((BreakOut(squad, figure, quarry, isWalking, isInterrupted || IsBreathing(figure), before)
                ?? Breathe(squad, figure, quarry, isInterrupted, before)) is { } farther)
            {
                after[figure.Id] = farther;
                continue;
            }

            BattlePoint? goal = isInterrupted ? null : FightOrGo(squad, figure, quarry, isWalking, before);
            figure.StandingMs = isInterrupted || goal is not null ? 0 : figure.StandingMs + TickMs;
            after[figure.Id] = Fly(figure, Walk(squad, figure, isWalking, before, goal));
        }

        if (squad.Order.Kind is OrderKind.Move or OrderKind.Advance && squad.HasArrived)
        {
            // Whoever was led out of a rain of arrows does not run back into it.
            squad.Order = SquadOrder.Guard;
            squad.LastShooter = -1;
        }
    }

    /// <summary>
    /// Whether a squad is on its way to a place or to the edge. On an advance only as long as there is nobody to fight, and
    /// spearmen stop there for a charge.
    /// </summary>
    private bool IsWalking(BattleSquad squad, int quarry) => squad.Order.Kind is OrderKind.Move or OrderKind.Retreat
        || (squad.Order.Kind == OrderKind.Advance && quarry < 0 && !(squad.Unit.Braces && IsCharged(squad)));

    private static void StartWalking(BattleSquad squad)
    {
        foreach (BattleFigure figure in squad.FigureList)
        {
            figure.HasArrived = false;
            figure.Place = null;
            figure.IsCutOff = false;
        }
    }

    /// <summary>Lets a figure fight, or tells where it goes instead.</summary>
    private BattlePoint? FightOrGo(BattleSquad squad, BattleFigure figure, int quarry, bool isWalking, BattlePoint[] before)
    {
        if (isWalking && !figure.HasArrived)
        {
            RideDown(squad, figure, before);

            // Whoever advances shoots at those who are too far away to go for them.
            return squad.Order.Kind == OrderKind.Advance && TryFight(squad, figure, quarry, before) ? null : WalkingGoal(squad, figure, before[figure.Id]);
        }

        if (squad.Order.Kind == OrderKind.Cast)
        {
            return CastOrGo(squad, figure, before);
        }

        // Whoever can still shoot has no reason to ride into the enemy, unless told to fight hand to hand.
        if (quarry >= 0 && !Shoots(squad, figure) && RideDown(squad, figure, before) && ChargeGoal(figure, quarry, before) is { } next)
        {
            return next;
        }

        return !TryFight(squad, figure, quarry, before) && quarry >= 0 ? ChaseGoal(figure, quarry, before) : null;
    }

    /// <summary>The enemy squad that a squad goes for, or -1. Whoever hides goes for nobody but whom they were told to attack.</summary>
    private int FindQuarry(BattleSquad squad)
    {
        if (squad.Order.Kind == OrderKind.Cast && !CanFind(squad, squad.Order.TargetSquad))
        {
            GoOn(squad);
        }

        if (squad.Order.Kind == OrderKind.Attack && !CanFind(squad, squad.Order.TargetSquad))
        {
            squad.Order = SquadOrder.Guard;
        }

        if (squad.IsHidden)
        {
            return squad.Order.Kind == OrderKind.Attack ? squad.Order.TargetSquad : -1;
        }

        return squad.Order.Kind switch
        {
            OrderKind.Attack => AttackQuarry(squad),

            // Only who stands still can stop a charge.
            OrderKind.Guard when !(squad.Unit.Braces && IsCharged(squad)) => GuardQuarry(squad),
            OrderKind.Advance when !(squad.Unit.Braces && IsCharged(squad)) => NearestEnemySquad(squad, GuardRadius),
            _ => -1,
        };
    }

    /// <summary>
    /// Whom a squad fights that was told to attack another one. Nobody runs past somebody who strikes at them, or who stands right
    /// beside them while the target is still far away. Only riders in the middle of a charge do.
    /// </summary>
    private int AttackQuarry(BattleSquad squad)
    {
        BattleSquad target = _squads[squad.Order.TargetSquad];
        long way = LeastGap(squad, target) > FarGap ? long.MaxValue : GapBetween(squad, target);
        if (way <= BesideGap || squad.FigureList.Exists(figure => figure.IsAlive && IsCharging(figure)))
        {
            return target.Index;
        }

        (int found, long closest) = (target.Index, BesideGap);
        BattlePoint centre = squad.Centre;
        foreach (BattleSquad other in _squads)
        {
            if (other.Side != squad.Side && other != target && other.IsActive && !other.IsHidden && centre.SquaredDistanceTo(other.Centre) <= (long)GuardRadius * GuardRadius
                && LeastGap(squad, other) < closest && GapBetween(squad, other) is var gap && gap < closest && (way > FarGap || Strikes(other, squad)))
            {
                (found, closest) = (other.Index, gap);
            }
        }

        return found;
    }

    /// <summary>The gap between two squads is at least this. Measuring everybody against everybody takes much longer.</summary>
    private static long LeastGap(BattleSquad squad, BattleSquad other) =>
        FixedMath.Sqrt(squad.Centre.SquaredDistanceTo(other.Centre)) - squad.Spread - other.Spread - squad.Unit.Radius - other.Unit.Radius - 1;

    /// <summary>Between the closest two figures of two squads, from edge to edge.</summary>
    private static long GapBetween(BattleSquad squad, BattleSquad other)
    {
        long closest = long.MaxValue;
        foreach (BattleFigure figure in squad.FigureList)
        {
            foreach (BattleFigure enemy in other.FigureList)
            {
                closest = figure.IsAlive && enemy.IsAlive ? Math.Min(closest, figure.Position.SquaredDistanceTo(enemy.Position)) : closest;
            }
        }

        return FixedMath.Sqrt(closest) - squad.Unit.Radius - other.Unit.Radius;
    }

    /// <summary>Whether anybody of a squad fights somebody of the other one hand to hand.</summary>
    private bool Strikes(BattleSquad squad, BattleSquad other)
    {
        long reach = squad.Unit.Melee.Reach + squad.Unit.Radius + other.Unit.Radius;
        return squad.FigureList.Exists(figure => figure.IsAlive && figure.Victim >= 0 && _squadOfFigure[figure.Victim] == other
            && figure.Position.SquaredDistanceTo(_figures[figure.Victim].Position) <= reach * reach);
    }

    /// <summary>Whether an enemy is so close that a squad no longer keeps in step with others.</summary>
    public bool IsNear(BattleSquad squad) => NearestEnemySquad(squad, NearRadius) >= 0;

    /// <summary>Whom a guarding squad goes for: whoever comes close, otherwise whoever shoots at it from afar.</summary>
    private int GuardQuarry(BattleSquad squad)
    {
        int near = NearestEnemySquad(squad, GuardRadius);
        return near < 0 && IsUnderFire(squad) ? squad.LastShooter : near;
    }

    private bool IsUnderFire(BattleSquad squad) =>
        squad.LastShooter >= 0 && Tick - squad.LastShotTick < UnderFireTicks && CanFind(squad, squad.LastShooter);

    /// <summary>A squad under fire from several sides keeps to the first shooter instead of running back and forth.</summary>
    private void NoticeShot(BattleSquad squad, int shooter)
    {
        squad.LastShooter = IsUnderFire(squad) ? squad.LastShooter : shooter;
        squad.LastShotTick = squad.LastShooter == shooter ? Tick : squad.LastShotTick;
    }

    private int NearestEnemySquad(BattleSquad squad, int within)
    {
        BattlePoint centre = squad.Centre;
        long best = (long)within * within;
        int found = -1;
        foreach (BattleSquad other in _squads)
        {
            if (other.Side != squad.Side && other.IsActive && !other.IsHidden && centre.SquaredDistanceTo(other.Centre) < best)
            {
                best = centre.SquaredDistanceTo(other.Centre);
                found = other.Index;
            }
        }

        return found;
    }

    private bool IsActive(int squad) => squad >= 0 && squad < _squads.Count && _squads[squad].IsActive;

    /// <summary>The squad, if the battle goes on, it is still on the field, and this side commands it. Otherwise null.</summary>
    private BattleSquad? Commanded(int side, int squad) =>
        !IsOver && IsActive(squad) && _squads[squad].Side == side ? _squads[squad] : null;

    private void LetSquadsEscape()
    {
        foreach (BattleSquad squad in _squads)
        {
            if (squad.Order.Kind == OrderKind.Retreat && squad.IsActive && squad.HasArrived)
            {
                squad.HasEscaped = true;
                squad.HiddenMs = 0;
                _events.Add(new SquadEscaped(squad.Index));
            }
        }
    }

    private BattleOutcome DecideOutcome()
    {
        bool attackers = HasReserve(Attacker) || _squads.Exists(squad => squad.Side == Attacker && squad.IsActive);
        bool defenders = HasReserve(Defender) || _squads.Exists(squad => squad.Side == Defender && squad.IsActive);
        return (attackers, defenders) switch
        {
            (true, true) => QuietTicks >= StalemateTicks ? BattleOutcome.Stalemate : BattleOutcome.Undecided,
            (true, false) => BattleOutcome.AttackerWins,
            (false, true) => BattleOutcome.DefenderWins,
            _ => BattleOutcome.Stalemate,
        };
    }
}
