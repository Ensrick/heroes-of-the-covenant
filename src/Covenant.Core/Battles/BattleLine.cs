using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <summary>
/// How the computer keeps the squads of one side together until they meet the enemy. Whoever arrives alone dies alone. It is
/// drawn up anew each time that the captains think.
/// </summary>
internal sealed class BattleLine
{
    /// <summary>Whoever is this much closer to the enemy than the slowest waits for them.</summary>
    private const int FarAhead = 3 * BattlePoint.Tile / 2;

    /// <summary>
    /// Defenders go to meet an attacker who has come this close. That is before anybody charges, so that their riders do not
    /// stand still when it happens.
    /// </summary>
    private const int Welcome = 14 * BattlePoint.Tile;

    private readonly Battle _battle;
    private readonly bool _hasMet;
    private readonly bool _letsThemCome;

    /// <summary>The slowest squad that fights hand to hand, and its way to the closest enemy.</summary>
    private readonly BattleSquad? _slowest;
    private readonly long _wayOfSlowest;

    /// <param name="squads">All of the side who go on fighting.</param>
    public BattleLine(Battle battle, int side, IReadOnlyCollection<BattleSquad> squads)
    {
        _battle = battle;
        _hasMet = squads.Any(battle.IsNear);
        _letsThemCome = side == Battle.Defender && squads.All(squad => WayToEnemy(squad) > Welcome) && !IsOutshot(battle, side);
        _slowest = squads.Where(squad => !Shoots(squad)).OrderBy(squad => squad.Speed).ThenByDescending(WayToEnemy).FirstOrDefault();
        _wayOfSlowest = _slowest is null ? 0 : WayToEnemy(_slowest);
    }

    /// <summary>
    /// Whether a squad stays where it is for now: the defenders until somebody comes close, and everybody who is far ahead of the
    /// slowest. Mounted archers get away from whoever comes, so they need nobody beside them.
    /// </summary>
    public bool Waits(BattleSquad squad) => !_battle.IsNear(squad) && !(Shoots(squad) && squad.Unit.Role == UnitRole.Cavalry)
        && (_letsThemCome || WayToEnemy(squad) + FarAhead < _wayOfSlowest);

    /// <summary>How fast a squad goes: with the slowest until the armies meet. 0 for as fast as it can, like those who are behind.</summary>
    public int PaceOf(BattleSquad squad) =>
        _hasMet || _slowest is null || Shoots(squad) || squad.Speed <= _slowest.Speed || WayToEnemy(squad) > _wayOfSlowest ? 0 : _slowest.Speed;

    private long WayToEnemy(BattleSquad squad)
    {
        BattlePoint centre = squad.Centre;
        return FixedMath.Sqrt(_battle.Squads.Where(enemy => enemy.Side != squad.Side && enemy.IsActive).Min(enemy => centre.SquaredDistanceTo(enemy.Centre)));
    }

    /// <summary>Whether the enemy shoots farther or more, so that nobody can wait for them.</summary>
    private static bool IsOutshot(Battle battle, int side)
    {
        (int range, long damage) = ShotsOf(side);
        (int theirRange, long theirDamage) = ShotsOf(1 - side);
        return theirRange > range || theirDamage > damage;

        (int Range, long Damage) ShotsOf(int side) => battle.Squads.Where(squad => squad.Side == side && squad.IsActive && Shoots(squad))
            .Aggregate((Range: 0, Damage: 0L), (sum, squad) => (Math.Max(sum.Range, squad.Range), sum.Damage + DamageOf(squad)));

        // In a second.
        static long DamageOf(BattleSquad squad) =>
            squad.Figures.Count(figure => figure.IsAlive && figure.ShotsLeft > 0) * (long)squad.RangedAttack * 1000 / squad.RangedInterval * squad.Unit.Ranged!.Accuracy / FixedMath.Whole;
    }

    private static bool Shoots(BattleSquad squad) => squad.HasShotsLeft && !squad.FightsHandToHand;
}
