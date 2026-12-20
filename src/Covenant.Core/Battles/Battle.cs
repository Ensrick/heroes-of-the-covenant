using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Battles;

/// <summary>
/// One battle, advanced in fixed ticks. Played, watched and automatic battles all run this class;
/// game speed only changes how often <see cref="Step"/> is called.
/// </summary>
public sealed class Battle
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
    private const int ArrivalDistance = 150;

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
    private int _lastDamageTick;

    public Battle(GameRules rules, Arena arena, IReadOnlyList<SquadSetup> attackers, IReadOnlyList<SquadSetup> defenders, Rng rng)
    {
        _rules = rules;
        _rng = rng;
        Arena = arena;
        _fieldsToEdges = [EdgeField(0), EdgeField(arena.Width - 1)];
        Deploy(Attacker, attackers);
        Deploy(Defender, defenders);
        Outcome = DecideOutcome();
    }

    public Arena Arena { get; }

    public int Tick { get; private set; }

    public BattleOutcome Outcome { get; private set; }

    public bool IsOver => Outcome != BattleOutcome.Undecided;

    public IReadOnlyList<BattleSquad> Squads => _squads;

    public IReadOnlyList<BattleFigure> Figures => _figures;

    public BattleSquad SquadOf(int figure) => _squadOfFigure[figure];

    /// <returns>False when the order makes no sense, for example for a dead squad or a friendly target.</returns>
    public bool Give(BattleCommand command)
    {
        if (IsOver || command.Squad < 0 || command.Squad >= _squads.Count)
        {
            return false;
        }

        BattleSquad squad = _squads[command.Squad];
        SquadOrder order = command.Order;
        if (squad.Side != command.Side || !squad.IsActive)
        {
            return false;
        }

        if (order.Kind == OrderKind.Attack)
        {
            if (order.TargetSquad < 0 || order.TargetSquad >= _squads.Count
                || _squads[order.TargetSquad].Side == squad.Side || !_squads[order.TargetSquad].IsActive)
            {
                return false;
            }
        }
        else if (order.Kind == OrderKind.Move)
        {
            BattlePoint destination = Arena.Clamp(order.Destination);
            GridPoint start = squad.FigureList.Find(figure => figure.IsAlive)!.Position.Cell;
            GridPoint goal = Arena.NearestReachable(start, destination.Cell);
            order = SquadOrder.MoveTo(goal == destination.Cell ? destination : BattlePoint.CentreOf(goal));
            _fieldsToPoints[squad.Index] = Arena.DistancesTo([goal]);
        }

        squad.Order = order;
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

        if (Tick % FieldRefreshTicks == 0)
        {
            _fieldsToSquads.Clear();
        }

        // Everyone acts on the same picture of the battlefield, so the order of the list favours nobody.
        BattlePoint[] before = new BattlePoint[_figures.Count];
        for (int id = 0; id < before.Length; id++)
        {
            before[id] = _figures[id].Position;
        }

        BattlePoint[] after = [.. before];
        foreach (BattleSquad squad in _squads)
        {
            if (squad.IsActive)
            {
                Act(squad, before, after);
            }
        }

        FlyProjectiles();
        ApplyHits();
        for (int id = 0; id < _figures.Count; id++)
        {
            _figures[id].Position = after[id];
        }

        LetSquadsEscape();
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
        foreach (BattleSquad squad in _squads)
        {
            hash.Add((long)squad.Order.Kind);
            hash.Add(squad.Order.TargetSquad);
            hash.Add(squad.Order.Destination.X);
            hash.Add(squad.Order.Destination.Y);
            hash.Add(squad.HasEscaped ? 1 : 0);
        }

        foreach (BattleFigure figure in _figures)
        {
            hash.Add(figure.Position.X);
            hash.Add(figure.Position.Y);
            hash.Add(figure.Health);
            hash.Add(figure.Cooldown);
            hash.Add(figure.ShotsLeft);
        }

        foreach (Projectile projectile in _projectiles)
        {
            hash.Add(projectile.At);
            hash.Add(projectile.Attack);
            hash.Add(projectile.LandsAt);
        }

        hash.Add(unchecked((long)_rng.Save().State));
        return hash.Value;
    }

    private void Deploy(int side, IReadOnlyList<SquadSetup> setups)
    {
        const int RowHeight = 4;
        const int ColumnWidth = 3;
        int inward = side == Attacker ? 1 : -1;
        int front = side == Attacker ? 6 : Arena.Width - 7;
        int perColumn = Math.Max(1, (Arena.Height - 2) / RowHeight);
        for (int number = 0; number < setups.Count; number++)
        {
            SquadSetup setup = setups[number];
            int column = number / perColumn;
            int inColumn = Math.Min(perColumn, setups.Count - (column * perColumn));
            int row = number % perColumn;
            int y = ((Arena.Height - ((inColumn - 1) * RowHeight)) / 2) + (row * RowHeight);
            int x = Math.Clamp(front - (inward * column * ColumnWidth), 1, Arena.Width - 2);
            AddSquad(side, setup, BattlePoint.CentreOf(new GridPoint(x, y)), inward);
        }
    }

    private void AddSquad(int side, SquadSetup setup, BattlePoint centre, int inward)
    {
        UnitDef unit = setup.Unit;
        BattleSquad squad = new(_squads.Count, side, setup)
        {
            MaximumHealth = Combat.AtLevel(_rules, unit, unit.Health, setup.Level),
            MeleeAttack = Combat.AtLevel(_rules, unit, unit.Melee.Attack, setup.Level),
            RangedAttack = Combat.AtLevel(_rules, unit, unit.Ranged?.Attack ?? 0, setup.Level),
        };
        _squads.Add(squad);
        for (int slot = 0; slot < setup.FigureHealth.Count; slot++)
        {
            BattlePoint place = Arena.Clamp(FormationPlace(centre, slot, setup.FigureHealth.Count, unit.Radius, inward));
            place = Arena.IsOpen(place) ? place : BattlePoint.CentreOf(Arena.NearestOpen(place.Cell));
            int health = Math.Clamp(setup.FigureHealth[slot], 1, squad.MaximumHealth);
            BattleFigure figure = new(_figures.Count, slot, health, unit.Ranged?.Shots ?? 0, place);
            squad.FigureList.Add(figure);
            _figures.Add(figure);
            _squadOfFigure.Add(squad);
        }
    }

    /// <summary>Two ranks, the front one nearer the enemy.</summary>
    private static BattlePoint FormationPlace(BattlePoint centre, int slot, int count, int radius, int inward)
    {
        int spacing = Math.Max(FormationSpacing, radius * 2);
        int perRank = (count + 1) / 2;
        int rank = slot / perRank;
        int inRank = rank == 0 ? perRank : count - perRank;
        int file = slot % perRank;
        return new BattlePoint(
            centre.X - (inward * rank * spacing),
            centre.Y + (((2 * file) - (inRank - 1)) * spacing / 2));
    }

    private int[] EdgeField(int column) =>
        Arena.DistancesTo(Enumerable.Range(0, Arena.Height).Select(y => new GridPoint(column, y)));

    private void Act(BattleSquad squad, BattlePoint[] before, BattlePoint[] after)
    {
        if (squad.Order.Kind == OrderKind.Attack && !_squads[squad.Order.TargetSquad].IsActive)
        {
            squad.Order = SquadOrder.Guard;
        }

        bool isWalking = squad.Order.Kind is OrderKind.Move or OrderKind.Retreat;
        int quarry = squad.Order.Kind switch
        {
            OrderKind.Attack => squad.Order.TargetSquad,
            OrderKind.Guard => NearestEnemySquad(squad, GuardRadius),
            _ => -1,
        };
        bool everyoneArrived = true;
        foreach (BattleFigure figure in squad.FigureList)
        {
            if (!figure.IsAlive)
            {
                continue;
            }

            figure.Cooldown = Math.Max(1 - TickMs, figure.Cooldown - TickMs);
            BattlePoint? goal = null;
            if (isWalking)
            {
                figure.Victim = -1;
                goal = WalkingGoal(squad, figure, before[figure.Id]);
                everyoneArrived &= goal is null;
            }
            else if (!TryFight(squad, figure, quarry, before) && quarry >= 0)
            {
                goal = ChaseGoal(figure, quarry, before);
            }

            after[figure.Id] = Walk(squad, figure, before, goal);
        }

        if (squad.Order.Kind == OrderKind.Move && everyoneArrived)
        {
            squad.Order = SquadOrder.Guard;
        }
    }

    private int NearestEnemySquad(BattleSquad squad, int within)
    {
        BattlePoint centre = squad.Centre;
        long best = (long)within * within;
        int found = -1;
        foreach (BattleSquad other in _squads)
        {
            if (other.Side != squad.Side && other.IsActive && centre.SquaredDistanceTo(other.Centre) < best)
            {
                best = centre.SquaredDistanceTo(other.Centre);
                found = other.Index;
            }
        }

        return found;
    }

    /// <summary>
    /// Attacks when someone is in reach. In melee a figure defends itself against anyone near;
    /// a squad ordered to shoot one target closes in on it rather than shooting at others.
    /// </summary>
    private bool TryFight(BattleSquad squad, BattleFigure figure, int quarry, BattlePoint[] before)
    {
        UnitDef unit = squad.Unit;
        figure.Victim = ClosestVictim(squad, figure, quarry, unit.Melee.Reach, quarryOnly: false, before);
        if (figure.Victim >= 0)
        {
            if (figure.Cooldown <= 0)
            {
                figure.Cooldown += unit.Melee.IntervalMs;
                _hits.Add(new PendingHit(figure.Id, figure.Victim, squad.MeleeAttack, WasShot: false));
            }

            return true;
        }

        if (unit.Ranged is not { } ranged || figure.ShotsLeft == 0)
        {
            return false;
        }

        bool quarryOnly = squad.Order.Kind == OrderKind.Attack;
        figure.Victim = ClosestVictim(squad, figure, quarry, ranged.Range, quarryOnly, before);
        if (figure.Victim >= 0 && figure.Cooldown <= 0)
        {
            Shoot(squad, figure, ranged, before);
        }

        return figure.Victim >= 0;
    }

    private void Shoot(BattleSquad squad, BattleFigure figure, RangedDef ranged, BattlePoint[] before)
    {
        figure.Cooldown += ranged.IntervalMs;
        figure.ShotsLeft--;
        long distance = FixedMath.Sqrt(before[figure.Id].SquaredDistanceTo(before[figure.Victim]));
        int flight = Math.Max(1, (int)(distance * TicksPerSecond / ranged.ProjectileSpeed));
        _projectiles.Add(new Projectile(figure.Id, figure.Victim, squad.RangedAttack, Tick + flight));
        _events.Add(new ShotFired(figure.Id, figure.Victim, flight));
        if (squad.FigureList.TrueForAll(member => !member.IsAlive || member.ShotsLeft == 0))
        {
            _events.Add(new SquadOutOfShots(squad.Index));
        }
    }

    /// <summary>The closest enemy figure in reach, taking the quarry first when any of it is in reach.</summary>
    private int ClosestVictim(BattleSquad squad, BattleFigure figure, int quarry, int reach, bool quarryOnly, BattlePoint[] before)
    {
        BattlePoint from = before[figure.Id];
        if (quarry >= 0)
        {
            int preferred = ClosestIn(_squads[quarry], from, reach + squad.Unit.Radius, before).Figure;
            if (preferred >= 0 || quarryOnly)
            {
                return preferred;
            }
        }

        (int Figure, long Distance) best = (-1, long.MaxValue);
        foreach (BattleSquad other in _squads)
        {
            if (other.Side != squad.Side && other.IsActive)
            {
                (int Figure, long Distance) candidate = ClosestIn(other, from, reach + squad.Unit.Radius, before);
                best = candidate.Distance < best.Distance ? candidate : best;
            }
        }

        return best.Figure;
    }

    private static (int Figure, long Distance) ClosestIn(BattleSquad enemies, BattlePoint from, int reach, BattlePoint[] before)
    {
        long limit = reach + enemies.Unit.Radius;
        (int Figure, long Distance) best = (-1, long.MaxValue);
        foreach (BattleFigure enemy in enemies.FigureList)
        {
            long distance = from.SquaredDistanceTo(before[enemy.Id]);
            if (enemy.IsAlive && distance <= limit * limit && distance < best.Distance)
            {
                best = (enemy.Id, distance);
            }
        }

        return best;
    }

    /// <summary>Where a moving or retreating figure heads next, or null when it has arrived.</summary>
    private BattlePoint? WalkingGoal(BattleSquad squad, BattleFigure figure, BattlePoint from)
    {
        if (squad.Order.Kind == OrderKind.Retreat)
        {
            return NextCell(_fieldsToEdges[squad.Side], from);
        }

        int[] field = _fieldsToPoints[squad.Index];
        if (field[Arena.IndexOf(from.Cell)] > 3 * Torus.StraightStep)
        {
            return NextCell(field, from);
        }

        BattlePoint destination = squad.Order.Destination;
        int inward = squad.Side == Attacker ? 1 : -1;
        BattlePoint place = Arena.Clamp(FormationPlace(destination, figure.Slot, squad.FigureList.Count, squad.Unit.Radius, inward));
        BattlePoint goal = IsClearLine(from, place) ? place : destination;
        bool hasArrived = from.SquaredDistanceTo(goal) <= (long)ArrivalDistance * ArrivalDistance;
        return hasArrived || !IsClearLine(from, goal) ? null : goal;
    }

    private BattlePoint? ChaseGoal(BattleFigure figure, int quarry, BattlePoint[] before)
    {
        BattlePoint from = before[figure.Id];
        int nearest = ClosestIn(_squads[quarry], from, (Arena.Width + Arena.Height) * BattlePoint.Tile, before).Figure;
        if (IsClearLine(from, before[nearest]))
        {
            return before[nearest];
        }

        if (!_fieldsToSquads.TryGetValue(quarry, out int[]? field))
        {
            field = Arena.DistancesTo(_squads[quarry].FigureList.Where(enemy => enemy.IsAlive).Select(enemy => enemy.Position.Cell));
            _fieldsToSquads[quarry] = field;
        }

        return NextCell(field, from);
    }

    private BattlePoint? NextCell(int[] field, BattlePoint from) =>
        Arena.Downhill(field, from.Cell) is { } next ? BattlePoint.CentreOf(next) : null;

    /// <summary>Samples the straight line every quarter tile.</summary>
    private bool IsClearLine(BattlePoint from, BattlePoint to)
    {
        int samples = (int)(FixedMath.Sqrt(from.SquaredDistanceTo(to)) / (BattlePoint.Tile / 4)) + 1;
        for (int sample = 1; sample <= samples; sample++)
        {
            BattlePoint point = new(
                from.X + (int)((long)(to.X - from.X) * sample / samples),
                from.Y + (int)((long)(to.Y - from.Y) * sample / samples));
            if (!Arena.IsOpen(point))
            {
                return false;
            }
        }

        return true;
    }

    private BattlePoint Walk(BattleSquad squad, BattleFigure figure, BattlePoint[] before, BattlePoint? goal)
    {
        BattlePoint from = before[figure.Id];
        int stepX = 0;
        int stepY = 0;
        if (goal is { } target)
        {
            long distance = FixedMath.Sqrt(from.SquaredDistanceTo(target));
            long stride = Math.Min(distance, squad.Unit.Speed / TicksPerSecond);
            if (distance > 0)
            {
                stepX = (int)((target.X - from.X) * stride / distance);
                stepY = (int)((target.Y - from.Y) * stride / distance);
            }
        }

        // Bodies only nudge each other. Terrain alone can stop a figure, so squads never jam.
        (int pushX, int pushY) = PushFromNeighbours(squad, figure, before);
        return FirstOpen(from, (stepX + pushX, stepY + pushY), (stepX, stepY), (stepX + pushX, 0), (0, stepY + pushY));
    }

    private BattlePoint FirstOpen(BattlePoint from, params ReadOnlySpan<(int X, int Y)> steps)
    {
        foreach ((int x, int y) in steps)
        {
            BattlePoint to = Arena.Clamp(new BattlePoint(from.X + x, from.Y + y));
            if (Arena.IsOpen(to))
            {
                return to;
            }
        }

        return from;
    }

    private (int X, int Y) PushFromNeighbours(BattleSquad squad, BattleFigure figure, BattlePoint[] before)
    {
        BattlePoint from = before[figure.Id];
        long x = 0;
        long y = 0;
        for (int id = 0; id < before.Length; id++)
        {
            BattleSquad other = _squadOfFigure[id];
            if (id == figure.Id || !_figures[id].IsAlive || other.HasEscaped)
            {
                continue;
            }

            long wanted = squad.Unit.Radius + other.Unit.Radius;
            long squared = before[id].SquaredDistanceTo(from);
            if (squared >= wanted * wanted)
            {
                continue;
            }

            long distance = FixedMath.Sqrt(squared);
            long strength = (wanted - distance) / 4;
            if (distance == 0)
            {
                y += id < figure.Id ? strength : -strength;
            }
            else
            {
                x += (from.X - before[id].X) * strength / distance;
                y += (from.Y - before[id].Y) * strength / distance;
            }
        }

        int limit = Math.Max(20, squad.Unit.Speed / TicksPerSecond / 2);
        return ((int)Math.Clamp(x, -limit, limit), (int)Math.Clamp(y, -limit, limit));
    }

    private void FlyProjectiles()
    {
        foreach (Projectile projectile in _projectiles)
        {
            if (projectile.LandsAt <= Tick)
            {
                _hits.Add(new PendingHit(projectile.By, projectile.At, projectile.Attack, WasShot: true));
            }
        }

        _projectiles.RemoveAll(projectile => projectile.LandsAt <= Tick);
    }

    /// <summary>All hits of a tick land together, so two figures can kill each other.</summary>
    private void ApplyHits()
    {
        foreach (PendingHit hit in _hits)
        {
            BattleSquad target = _squadOfFigure[hit.At];
            if (target.HasEscaped)
            {
                continue;
            }

            int expected = Combat.ExpectedDamage(_rules, hit.Attack, _squadOfFigure[hit.By].Unit, target.Unit);
            int damage = Combat.RollDamage(_rules, expected, _rng);

            // Damage beyond a kill carries over to the squad. Without this, overkill would make
            // single strong figures much weaker than their price against swarms.
            BattleFigure? victim = _figures[hit.At].IsAlive ? _figures[hit.At] : target.FigureList.Find(figure => figure.IsAlive);
            while (victim is not null && damage > 0)
            {
                int dealt = Math.Min(damage, victim.Health);
                victim.Health -= dealt;
                damage -= dealt;
                _lastDamageTick = Tick;
                _events.Add(new FigureHit(victim.Id, hit.By, dealt, hit.WasShot));
                if (!victim.IsAlive)
                {
                    _events.Add(new FigureDied(victim.Id, target.Index));
                    victim = target.FigureList.Find(figure => figure.IsAlive);
                }
            }
        }

        _hits.Clear();
    }

    private void LetSquadsEscape()
    {
        foreach (BattleSquad squad in _squads)
        {
            int edge = squad.Side == Attacker ? 0 : Arena.Width - 1;
            if (squad.Order.Kind == OrderKind.Retreat && squad.IsActive
                && squad.FigureList.TrueForAll(figure => !figure.IsAlive || figure.Position.Cell.X == edge))
            {
                squad.HasEscaped = true;
                _events.Add(new SquadEscaped(squad.Index));
            }
        }
    }

    private BattleOutcome DecideOutcome()
    {
        bool attackers = _squads.Exists(squad => squad.Side == Attacker && squad.IsActive);
        bool defenders = _squads.Exists(squad => squad.Side == Defender && squad.IsActive);
        return (attackers, defenders) switch
        {
            (true, true) => Tick - _lastDamageTick >= StalemateTicks ? BattleOutcome.Stalemate : BattleOutcome.Undecided,
            (true, false) => BattleOutcome.AttackerWins,
            (false, true) => BattleOutcome.DefenderWins,
            _ => BattleOutcome.Stalemate,
        };
    }

    private readonly record struct Projectile(int By, int At, int Attack, int LandsAt);

    private readonly record struct PendingHit(int By, int At, int Attack, bool WasShot);
}
