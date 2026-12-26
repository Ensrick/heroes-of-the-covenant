using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <summary>
/// How the computer keeps the squads of one side together until they meet the enemy: they go side by side, just as they stand, and
/// whoever is far ahead waits. Whoever arrives alone dies alone. It is drawn up anew each time that the captains think.
/// </summary>
internal sealed class BattleLine
{
    /// <summary>
    /// Whoever is this much closer to the enemy than the slowest waits for them. That is more than there is between two rows of a
    /// formation.
    /// </summary>
    private const int FarAhead = 4 * BattlePoint.Tile;

    /// <summary>
    /// Defenders go to meet an attacker who has come this close. That is before anybody charges, so that their riders do not
    /// stand still when it happens.
    /// </summary>
    private const int Welcome = 14 * BattlePoint.Tile;

    /// <summary>A squad stays on its way as long as it ends this close to where it should.</summary>
    private const int CloseEnough = 2 * BattlePoint.Tile;

    /// <summary>
    /// Whoever sees riders within this distance who only tease holds their place or goes on. It is so much more than what makes
    /// somebody on guard run after them that they cannot come that close before the captain thinks again.
    /// </summary>
    private const int Teased = 10 * BattlePoint.Tile;

    /// <summary>All enemies, or only those who cannot keep away if there are any.</summary>
    private readonly BattleSquad[] _enemies;
    private readonly BattleSquad[] _teasers;
    private readonly BattleSquad[] _line;
    private readonly bool _letsThemCome;

    /// <summary>
    /// Whether somebody waits for the slowest. Until those who are behind have caught up, they go straight to the enemy, because
    /// beside a squad that stands still they would march past them.
    /// </summary>
    private readonly bool _isApart;

    /// <summary>The way of the squad that is closest to an enemy. All others go beside it.</summary>
    private readonly (int X, int Y) _way;

    /// <summary>The slowest squad that fights hand to hand, and its way to the closest enemy.</summary>
    private readonly BattleSquad? _slowest;
    private readonly long _wayOfSlowest;

    /// <param name="line">All of the side who go on fighting.</param>
    /// <param name="teases">Whether an enemy rides around before them without coming to fight. Nobody gives up the line for that.</param>
    /// <param name="open">See <see cref="BattlePlan"/>.</param>
    /// <param name="areEqual">Whether both sides are about equal. If not, everybody waits until an enemy is near. Nobody asks before it matters.</param>
    /// <param name="aside">How far beside the enemy they go, to have more squads on one wing than the enemy.</param>
    /// <param name="goesToMeet">See <see cref="BattlePlan"/>.</param>
    public BattleLine(Battle battle, int side, BattleSquad[] line, Predicate<BattleSquad> teases, int open, Func<bool> areEqual, int aside, bool goesToMeet)
    {
        _line = line;
        BattleSquad[] enemies = [.. battle.Squads.Where(squad => squad.Side != side && squad.IsActive && Battle.CanSee(side, squad))];
        _teasers = Array.FindAll(enemies, teases);
        _enemies = _teasers.Length == enemies.Length ? enemies : [.. enemies.Except(_teasers)];
        IsOpen = _enemies.Length == 0 || line.Length == 0 || IsWithin(Battle.NearRadius) || (IsWithin(open) && areEqual());
        if (IsOpen)
        {
            return;
        }

        BattleSquad first = line.MinBy(WayToEnemy)!;
        BattleSquad met = ClosestTo(first);
        BattlePoint goal = battle.Arena.Beside(met.Centre, side, ahead: 0, aside);
        _way = (goal.X - first.Centre.X, goal.Y - first.Centre.Y);
        _letsThemCome = side == Battle.Defender && !goesToMeet && WayToEnemy(first) > Welcome && !IsOutshot(battle, side);
        _slowest = line.Where(squad => !Battle.KeepsItsDistance(squad)).OrderBy(squad => squad.Speed).ThenByDescending(WayToEnemy).FirstOrDefault();
        _wayOfSlowest = _slowest is null ? 0 : WayToEnemy(_slowest);
        _isApart = IsFarAhead(first);

        bool IsWithin(int distance) => Array.Exists(line, squad => WayToEnemy(squad) < distance);
    }

    /// <summary>Whether an enemy is near one of them. Then everybody fights.</summary>
    public bool IsOpen { get; }

    /// <summary>What a squad does to stay in line. Null once an enemy is near one of them, because then everybody fights.</summary>
    public SquadOrder? OrderFor(BattleSquad squad)
    {
        if (IsOpen)
        {
            return null;
        }

        bool waits = _letsThemCome || IsFarAhead(squad);
        if (!Battle.KeepsItsDistance(squad) && Array.Find(_teasers, rider => IsNear(squad, rider)) is { } teaser)
        {
            // Riders of the side drive them away from those on foot. Everybody else goes on with what they were about.
            bool drives = (long)squad.Speed * 5 / 4 >= teaser.Speed && Array.Exists(_line, foot => foot.Unit.Role != UnitRole.Cavalry && IsNear(foot, teaser));
            return drives ? SquadOrder.AttackSquad(teaser.Index) : waits ? SquadOrder.Hold : SquadOrder.AttackSquad(ClosestTo(squad).Index);
        }

        if (waits)
        {
            return SquadOrder.Guard;
        }

        BattlePoint goal = _isApart ? ClosestTo(squad).Centre : new(squad.Centre.X + _way.X, squad.Centre.Y + _way.Y);
        return squad.Order.Kind == OrderKind.Advance && squad.Order.Destination.SquaredDistanceTo(goal) <= (long)CloseEnough * CloseEnough ? squad.Order : SquadOrder.AdvanceTo(goal);
    }

    /// <summary>How fast a squad goes in line: as fast as the slowest. 0 for as fast as it can.</summary>
    public int PaceOf(BattleSquad squad) => _slowest is null || squad.Speed <= _slowest.Speed ? 0 : _slowest.Speed;

    private static bool IsNear(BattleSquad squad, BattleSquad enemy) => squad.Centre.SquaredDistanceTo(enemy.Centre) < (long)Teased * Teased;

    private bool IsFarAhead(BattleSquad squad) => WayToEnemy(squad) + FarAhead < _wayOfSlowest;

    private BattleSquad ClosestTo(BattleSquad squad)
    {
        BattlePoint centre = squad.Centre;
        return _enemies.MinBy(enemy => centre.SquaredDistanceTo(enemy.Centre))!;
    }

    private long WayToEnemy(BattleSquad squad) => FixedMath.Sqrt(squad.Centre.SquaredDistanceTo(ClosestTo(squad).Centre));

    /// <summary>Whether the enemy shoots farther or more, so that nobody can wait for them. Shots that burst hit several of those who wait.</summary>
    private static bool IsOutshot(Battle battle, int side)
    {
        (int range, long damage) = ShotsOf(side);
        (int theirRange, long theirDamage) = ShotsOf(1 - side);
        return theirRange > range || theirDamage > damage;

        (int Range, long Damage) ShotsOf(int shooters) => battle.Squads.Where(squad => squad.Side == shooters && squad.IsActive && Battle.CanSee(side, squad) && Shoots(squad))
            .Aggregate((Range: 0, Damage: 0L), (sum, squad) => (Math.Max(sum.Range, squad.Range), sum.Damage + DamageOf(squad)));

        // In a second.
        long DamageOf(BattleSquad squad) =>
            squad.Figures.Count(figure => figure.IsAlive && figure.ShotsLeft > 0) * (long)squad.RangedAttack * 1000 / squad.RangedInterval * squad.Accuracy / FixedMath.Whole * squad.AverageRoll / FixedMath.Whole
                * battle.WhomABurstHits(squad.Unit) / FixedMath.Whole;
    }

    private static bool Shoots(BattleSquad squad) => squad.HasShotsLeft && !squad.FightsHandToHand;
}
