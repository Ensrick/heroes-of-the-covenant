using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <summary>
/// Whom the squads of one side go for: whoever does the most harm and is the soonest gone, with the way to them. Nobody runs after
/// somebody whom they cannot catch. It is drawn up anew each time that the captains think.
/// </summary>
internal sealed class BattleTargets
{
    /// <summary>Whoever is faster than this share of the speed of somebody else can keep away from them.</summary>
    internal const int MuchFaster = 12_500;

    /// <summary>Whoever has kept their place for this long is not on the way to anybody.</summary>
    private const int StandingMs = 500;

    /// <summary>Enemies who are this close to a squad help it.</summary>
    private const int Beside = 7 * BattlePoint.Tile / 2;

    /// <summary>
    /// Whoever passes a squad closer than this has to fight it. Whoever goes for somebody already counts it by the other number less,
    /// and whoever is on the way around others by so much more. Otherwise they would turn back and forth between the two.
    /// </summary>
    private const int InTheWay = 5 * BattlePoint.Tile / 2;
    private const int Leeway = BattlePoint.Tile;

    /// <summary>Riders keep this far away from the enemies whom they ride around.</summary>
    private const int Around = 4 * BattlePoint.Tile;

    /// <summary>Somebody who runs away looks this far for a place that is this far away from everybody.</summary>
    private const int Flight = 6 * BattlePoint.Tile;
    private const int Safe = 4 * BattlePoint.Tile;

    /// <summary>Whoever goes for a squad that others stand beside has those against them too. So it counts only this share.</summary>
    private const int Covered = 7000;

    /// <summary>Those who go for somebody already are enough once they are worth this many times as much.</summary>
    private const int Enough = 4;

    /// <summary>Whoever is this close to shooters can guard them. Guards go at riders who are as close as the second one, and stand as far in front of the shooters as the third one.</summary>
    private const int Threat = 8 * BattlePoint.Tile;
    private const int Reaction = 5 * BattlePoint.Tile;
    private const int Post = 2 * BattlePoint.Tile;

    /// <summary>Whoever waits with archers for riders stays this close to them.</summary>
    private const int Company = 3 * BattlePoint.Tile;

    private readonly Battle _battle;
    private readonly BattlePlan _plan;
    private readonly bool _ridesAround;

    /// <summary>Enemies who are on the way around the side at its archers.</summary>
    private readonly List<BattleSquad> _comers;
    private readonly BattleSquad[] _ours;
    private readonly BattleSquad[] _enemies;
    private readonly Look[] _looks;

    /// <summary>What the others of the side who go for each squad are worth, and what damage they do to it every second.</summary>
    private readonly long[] _after;
    private readonly long[] _blows;
    private readonly int[] _whims;

    /// <summary>For enemies of whom somebody has asked: whether others stand beside them.</summary>
    private readonly Dictionary<BattleSquad, bool> _covers = [];

    /// <summary>For squads who look after shooters: whom they protect, and from whom.</summary>
    private readonly Dictionary<BattleSquad, (BattleSquad Protected, BattleSquad Riders)> _guards = [];

    /// <param name="Harm">See <see cref="Battle.HarmOf"/>.</param>
    /// <param name="Shoots">Whether it shoots as long as nobody is close.</param>
    /// <param name="KeepsDistance">Whether it stays away from everybody for that. Large creatures shoot and come all the same.</param>
    /// <param name="IsBusy">Whether it fights hand to hand.</param>
    /// <param name="IsHeld">Whether it stays where it is, because it fights, waits or has nowhere to go.</param>
    private readonly record struct Look(long Harm, long Health, bool Shoots, bool KeepsDistance, bool IsBusy, bool IsHeld);

    /// <param name="squads">All of the side who go on fighting.</param>
    /// <param name="dice">For the whims of the captain. They have to be the same each time.</param>
    /// <param name="ridesAround">Whether riders of the side go around the enemy at the archers, see <see cref="BattleRide"/>.</param>
    public BattleTargets(Battle battle, int side, BattlePlan plan, BattleSquad[] squads, Rng dice, bool ridesAround)
    {
        (_battle, _plan, _ours, _ridesAround) = (battle, plan, squads, ridesAround);
        _comers = plan.Escort ? BattleRide.UnderWay(battle, side, plan) : [];
        _enemies = [.. battle.Squads.Where(squad => squad.Side != side && squad.IsActive && Battle.CanSee(side, squad))];
        bool[] inMelee = battle.InMelee();
        _looks = new Look[battle.Squads.Count];
        foreach (BattleSquad squad in battle.Squads.Where(squad => squad.IsActive))
        {
            bool shoots = squad.HasShotsLeft && !squad.FightsHandToHand;
            bool keepsDistance = Battle.KeepsItsDistance(squad);
            bool isBusy = inMelee[squad.Index];
            bool isHeld = (isBusy && StandsToFight(squad)) || Stands(squad, keepsDistance) || (squad.Side != side && IsCornered(squad));
            long health = squad.FigureList.Sum(figure => (long)Math.Max(0, figure.Health));
            _looks[squad.Index] = new Look(Battle.HarmOf(squad, shoots), health, shoots, keepsDistance, isBusy, isHeld);
        }

        _after = new long[_looks.Length];
        _blows = new long[_looks.Length];
        foreach (BattleSquad squad in _ours)
        {
            Join(squad, squad.Order, 1);
        }

        _whims = [.. _looks.Select(_ => FixedMath.Whole + dice.Between(-_plan.Whim, _plan.Whim))];
        PostGuards();
    }

    /// <summary>What a squad does now that everybody fights. The others know it at once.</summary>
    public SquadOrder OrderFor(BattleSquad squad)
    {
        Join(squad, squad.Order, -1);
        SquadOrder order = _guards.TryGetValue(squad, out (BattleSquad Protected, BattleSquad Riders) duty) ? Guard(squad, duty.Protected, duty.Riders) : Best(squad);
        Join(squad, order, 1);
        return order;
    }

    /// <summary>Whether an enemy keeps away from all who fight hand to hand and on foot.</summary>
    public bool Teases(BattleSquad enemy)
    {
        BattleSquad[] foot = Array.FindAll(_ours, squad => !_looks[squad.Index].KeepsDistance && squad.Unit.Role != UnitRole.Cavalry);
        return foot.Length > 0 && Array.TrueForAll(foot, squad => KeepsAway(enemy, squad));
    }

    private void Join(BattleSquad squad, SquadOrder order, int sign)
    {
        if (order.TargetSquad >= 0 && IsAfter(order, order.TargetSquad) && _battle.Squads[order.TargetSquad].IsActive && Battle.CanSee(squad.Side, _battle.Squads[order.TargetSquad]))
        {
            _after[order.TargetSquad] += sign * squad.Strength;
            _blows[order.TargetSquad] += sign * _battle.DamagePerSecond(squad, _battle.Squads[order.TargetSquad], _looks[squad.Index].Shoots);
        }
    }

    /// <summary>Whether somebody goes for an enemy, straight or around others.</summary>
    private static bool IsAfter(SquadOrder order, int enemy) => order.Kind is OrderKind.Attack or OrderKind.Move && order.TargetSquad == enemy;

    private SquadOrder Best(BattleSquad squad)
    {
        long best = 0;
        SquadOrder found = SquadOrder.Guard;
        foreach (BattleSquad enemy in _enemies)
        {
            long score = ScoreOf(squad, enemy, 0);
            if (score <= best)
            {
                continue;
            }

            // Only now it is worth to look who stands between them.
            SquadOrder order = SquadOrder.AttackSquad(enemy.Index);
            int width = !IsAfter(squad.Order, enemy.Index) ? InTheWay : squad.Order.Kind == OrderKind.Move ? InTheWay + Leeway : InTheWay - Leeway;
            if (!_looks[squad.Index].Shoots && IsBlocked(squad.Centre, enemy.Centre, enemy, width))
            {
                // Nobody turns their back on somebody who strikes at them.
                if (!_looks[squad.Index].IsBusy && WayAround(squad, enemy) is { } corner)
                {
                    long longer = FixedMath.Sqrt(squad.Centre.SquaredDistanceTo(corner)) + FixedMath.Sqrt(corner.SquaredDistanceTo(enemy.Centre)) - FixedMath.Sqrt(squad.Centre.SquaredDistanceTo(enemy.Centre));
                    (score, order) = (ScoreOf(squad, enemy, longer), SquadOrder.MoveTo(corner) with { TargetSquad = enemy.Index });
                }
                else
                {
                    score = Math.Max(1, score / 3);
                }
            }

            if (score > best)
            {
                (best, found) = (score, order);
            }
        }

        return best > 0 ? found : Fallback(squad);
    }

    /// <summary>
    /// Nobody is left whom the squad can catch. As long as enemy riders could come for the archers of the side, it stays with those. Otherwise
    /// shooters are chased all the same, because they cannot shoot meanwhile, and if there are none it waits for whoever comes.
    /// </summary>
    private SquadOrder Fallback(BattleSquad squad) => (_plan.Stays ? StayWithArchers(squad) : null)
        ?? (_enemies.Where(enemy => _looks[enemy.Index].Shoots).MinBy(enemy => squad.Centre.SquaredDistanceTo(enemy.Centre)) is { } shooters ? SquadOrder.AttackSquad(shooters.Index) : SquadOrder.Hold);

    /// <summary>
    /// How much good it does to go for somebody: the harm that they do no longer, for every second until they are gone, and less the
    /// longer the way is. 0 for nobody whom the squad can catch.
    /// </summary>
    /// <param name="longer">How much longer the way is than the straight one.</param>
    private long ScoreOf(BattleSquad squad, BattleSquad enemy, long longer)
    {
        Look own = _looks[squad.Index];
        Look other = _looks[enemy.Index];

        // Whoever strikes at riders goes on with that until they are gone.
        if (!own.Shoots && KeepsAway(enemy, squad) && !(own.IsBusy && squad.Quarry == enemy.Index))
        {
            return 0;
        }

        int reach = own.Shoots ? squad.Range : squad.Unit.Melee.Reach;
        long way = Math.Max(0, FixedMath.Sqrt(squad.Centre.SquaredDistanceTo(enemy.Centre)) - reach - squad.Unit.Radius - enemy.Unit.Radius) + longer;
        long time = way * 1000 / Math.Max(1, squad.Speed);
        int patience = own.KeepsDistance ? _plan.Shooting : _plan.Patience;

        long score = _battle.DamagePerSecond(squad, enemy, own.Shoots) * 1000 * other.Harm / other.Health * patience / (patience + time);
        score = other.KeepsDistance ? score * _plan.Shooters / FixedMath.Whole : score;
        score = other.KeepsDistance && own.KeepsDistance && _ridesAround && squad.Unit.Role == UnitRole.Cavalry ? score * _plan.Saddle : score;
        score = own.KeepsDistance && _plan.Comers != FixedMath.Whole && IsAfterArchers(enemy) ? score * _plan.Comers / FixedMath.Whole : score;
        if (!own.Shoots)
        {
            score = HasCover(enemy) ? score * Covered / FixedMath.Whole : score;
            score = squad.Unit.Charge is not null && enemy.Unit.Braces && !other.IsBusy ? score / 2 : score;
        }

        score = _plan.MindsSwings ? SwingSense.Weigh(_battle, squad, enemy, own.Shoots, score) : score;

        // Whoever will have fallen before the squad arrives needs no more enemies, as long as there is anybody else.
        score = _blows[enemy.Index] * time / 1000 >= other.Health ? score / 100 : score;
        score = IsAfter(squad.Order, enemy.Index) ? score * _plan.Stay / FixedMath.Whole : _after[enemy.Index] > (long)enemy.Strength * Enough ? score / 2 : score;
        score = _after[enemy.Index] > 0 ? score * _plan.Together / FixedMath.Whole : score;
        return Math.Max(1, score * _whims[enemy.Index] / FixedMath.Whole);
    }

    /// <summary>Whether somebody rides at archers of the side, or strikes at them.</summary>
    private bool IsAfterArchers(BattleSquad enemy) =>
        !_looks[enemy.Index].KeepsDistance && enemy.Unit.Role == UnitRole.Cavalry && (enemy.Quarry < 0 ? _comers.Contains(enemy) : _looks[enemy.Quarry].KeepsDistance);

    /// <summary>Whether others who are free to fight stand beside a squad.</summary>
    private bool HasCover(BattleSquad enemy)
    {
        if (!_covers.TryGetValue(enemy, out bool isCovered))
        {
            BattlePoint centre = enemy.Centre;
            isCovered = Array.Exists(_enemies, other => other != enemy && !_looks[other.Index].IsBusy && !_looks[other.Index].KeepsDistance && other.Centre.SquaredDistanceTo(centre) < (long)Beside * Beside);
            _covers[enemy] = isCovered;
        }

        return isCovered;
    }

    /// <summary>Whether somebody can stay out of the reach of a squad for as long as they like, and means to do that.</summary>
    private bool KeepsAway(BattleSquad enemy, BattleSquad squad) =>
        (long)enemy.Speed * FixedMath.Whole > (long)squad.Speed * MuchFaster && !_looks[enemy.Index].IsHeld && (_looks[enemy.Index].KeepsDistance || !Battle.IsComingFor(enemy, squad));

    /// <summary>Shooters who keep away only stop to shoot.</summary>
    private static bool Stands(BattleSquad squad, bool keepsDistance) => !keepsDistance && squad.FigureList.TrueForAll(figure => !figure.IsAlive || figure.StandingMs >= StandingMs);

    /// <summary>Riders who gallop past somebody can be struck, too, but that does not hold them.</summary>
    private static bool StandsToFight(BattleSquad squad) => squad.FigureList.Exists(figure => figure.IsAlive && figure.StandingMs >= StandingMs);

    private bool IsCornered(BattleSquad enemy)
    {
        BattlePoint centre = enemy.Centre;
        return !World.Torus.Directions.Any(direction =>
        {
            BattlePoint refuge = _battle.Arena.Clamp(new BattlePoint(centre.X + (direction.X * Flight), centre.Y + (direction.Y * Flight)));
            return Array.TrueForAll(_ours, squad => refuge.SquaredDistanceTo(squad.Centre) > (long)Safe * Safe);
        });
    }

    /// <summary>Whether somebody who fights hand to hand stands on a straight way, close enough to stop whoever takes it.</summary>
    private bool IsBlocked(BattlePoint from, BattlePoint to, BattleSquad goal, int width = InTheWay)
    {
        long wayX = to.X - from.X;
        long wayY = to.Y - from.Y;
        long squared = (wayX * wayX) + (wayY * wayY);
        return squared > 0 && Array.Exists(_enemies, enemy =>
        {
            if (enemy == goal || _looks[enemy.Index].KeepsDistance)
            {
                return false;
            }

            BattlePoint centre = enemy.Centre;
            long along = ((centre.X - from.X) * wayX) + ((centre.Y - from.Y) * wayY);
            long across = Math.Abs(((centre.X - from.X) * wayY) - ((centre.Y - from.Y) * wayX));

            // Whoever stands beside the goal protects it, but does not bar the way to it.
            return along > 0 && along < squared && across / FixedMath.Sqrt(squared) < width && centre.SquaredDistanceTo(goal.Centre) > (long)InTheWay * InTheWay;
        });
    }

    /// <summary>
    /// A point beside the enemies in the way, from which the rest of the way is free. Null for whoever is not fast enough to get
    /// around them, or when there is no room. Whoever is on the way around one side already stays on it as long as it is free.
    /// </summary>
    private BattlePoint? WayAround(BattleSquad squad, BattleSquad goal)
    {
        BattlePoint from = squad.Centre;
        BattlePoint to = goal.Centre;
        long wayX = to.X - from.X;
        long wayY = to.Y - from.Y;
        long length = Math.Max(1, FixedMath.Sqrt((wayX * wayX) + (wayY * wayY)));
        List<(long Across, long Along)> between = [];
        foreach (BattleSquad enemy in _enemies)
        {
            if (enemy == goal || _looks[enemy.Index].KeepsDistance)
            {
                continue;
            }

            if ((long)squad.Speed * FixedMath.Whole <= (long)enemy.Speed * MuchFaster && !_looks[enemy.Index].IsBusy)
            {
                return null;
            }

            long along = (((enemy.Centre.X - from.X) * wayX) + ((enemy.Centre.Y - from.Y) * wayY)) / length;
            long across = (((enemy.Centre.X - from.X) * wayY) - ((enemy.Centre.Y - from.Y) * wayX)) / length;
            if (along > 0 && along < length)
            {
                between.Add((across, along));
            }
        }

        if (between.Count == 0)
        {
            return null;
        }

        BattlePoint? present = squad.Order.Kind == OrderKind.Move && squad.Order.TargetSquad == goal.Index ? squad.Order.Destination : null;
        BattlePoint? best = null;
        long shortest = long.MaxValue;
        foreach ((bool isLeft, (long outermost, long along)) in ((bool, (long, long))[])[(true, between.Min()), (false, between.Max())])
        {
            long across = isLeft ? outermost - Around : outermost + Around;
            BattlePoint corner = new((int)(from.X + (((along * wayX) + (across * wayY)) / length)), (int)(from.Y + (((along * wayY) - (across * wayX)) / length)));
            long way = present?.SquaredDistanceTo(corner) ?? (from.SquaredDistanceTo(corner) + corner.SquaredDistanceTo(to));
            if (way < shortest && _battle.Arena.IsOpen(corner) && !IsBlocked(from, corner, goal) && !IsBlocked(corner, to, goal))
            {
                (best, shortest) = (corner, way);
            }
        }

        return best;
    }

    /// <summary>Where a squad waits for enemy riders who are not here yet: beside the closest archers of the side. Null if there is nobody to wait for.</summary>
    private SquadOrder? StayWithArchers(BattleSquad squad)
    {
        if (_looks[squad.Index].Shoots || !Array.Exists(_enemies, enemy => enemy.Unit.Role == UnitRole.Cavalry && !_looks[enemy.Index].KeepsDistance)
            || _ours.Where(other => _looks[other.Index].KeepsDistance && other.Unit.Role != UnitRole.Cavalry).MinBy(other => other.Centre.SquaredDistanceTo(squad.Centre)) is not { } archers)
        {
            return null;
        }

        return squad.Centre.SquaredDistanceTo(archers.Centre) <= (long)Company * Company ? SquadOrder.Hold : SquadOrder.MoveTo(archers.Centre);
    }

    /// <summary>
    /// For each squad of enemy riders who are free to come for shooters, somebody close stays with those. If they strike at shooters
    /// already, somebody comes back for them. It takes as many as are worth enough next to the riders.
    /// </summary>
    private void PostGuards()
    {
        foreach (BattleSquad riders in _enemies)
        {
            Look look = _looks[riders.Index];
            BattleSquad? soft = look.KeepsDistance ? null : look.IsBusy ? StruckBy(riders) : ThreatenedBy(riders);
            if (soft is null)
            {
                continue;
            }

            int reach = look.IsBusy || _comers.Contains(riders) ? _plan.Rescue : Threat;
            IEnumerable<BattleSquad> free = _ours.Where(squad => !_looks[squad.Index].Shoots && !_looks[squad.Index].IsBusy && !_guards.ContainsKey(squad) && squad.Centre.SquaredDistanceTo(soft.Centre) < (long)reach * reach)
                .OrderBy(squad => squad.Centre.SquaredDistanceTo(soft.Centre) / (squad.Unit.Braces ? 4 : 1));
            long missing = Math.Max(1, (long)riders.Strength * _plan.Guards / FixedMath.Whole);
            foreach (BattleSquad guard in free.ToArray())
            {
                if (missing <= 0)
                {
                    break;
                }

                _guards[guard] = (soft, riders);
                missing -= guard.Strength;
            }
        }
    }

    /// <summary>The closest shooters whom free riders could come for. Whoever has set out for somebody else is no danger to them now.</summary>
    private BattleSquad? ThreatenedBy(BattleSquad riders)
    {
        BattleSquad? soft = _ours.Where(squad => _looks[squad.Index].KeepsDistance && !_looks[squad.Index].IsBusy && (riders.Quarry < 0 || riders.Quarry == squad.Index)
                && (long)riders.Speed * FixedMath.Whole > (long)squad.Speed * MuchFaster)
            .MinBy(squad => squad.Centre.SquaredDistanceTo(riders.Centre));
        return soft is null || (!_comers.Contains(riders) && soft.Centre.SquaredDistanceTo(riders.Centre) > (long)_plan.Watch * _plan.Watch) ? null : soft;
    }

    /// <summary>The shooters at whom riders strike.</summary>
    private BattleSquad? StruckBy(BattleSquad riders) =>
        _plan.Rescue > 0 && riders.Unit.Role == UnitRole.Cavalry ? Array.Find(_ours, squad => squad.Index == riders.Quarry && _looks[squad.Index].KeepsDistance) : null;

    private SquadOrder Guard(BattleSquad squad, BattleSquad soft, BattleSquad riders)
    {
        if (_looks[riders.Index].IsBusy)
        {
            return SquadOrder.AttackSquad(riders.Index);
        }

        BattlePoint centre = soft.Centre;
        long distance = FixedMath.Sqrt(centre.SquaredDistanceTo(riders.Centre));
        if (distance < Reaction && (!KeepsAway(riders, squad) || (_plan.Escort && riders.Quarry == soft.Index)))
        {
            return SquadOrder.AttackSquad(riders.Index);
        }

        BattlePoint post = distance <= Post ? centre : new(
            (int)(centre.X + ((riders.Centre.X - centre.X) * (long)Post / distance)), (int)(centre.Y + ((riders.Centre.Y - centre.Y) * (long)Post / distance)));
        return squad.Centre.SquaredDistanceTo(post) <= (long)Post * Post ? SquadOrder.Hold : SquadOrder.MoveTo(post);
    }
}
