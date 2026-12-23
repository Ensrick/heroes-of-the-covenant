using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>Ways to lead one squad of riders by hand, for reports that ask what it is worth. Everybody else follows a captain.</summary>
internal static class Riding
{
    /// <summary>How often somebody looks after the riders.</summary>
    private const int LookTicks = Battle.TicksPerSecond / 2;

    /// <summary>Whoever wants to be followed stays this far away from the closest enemy, and never comes closer than the other number.</summary>
    private const int Teasing = 11 * BattlePoint.Tile / 2;
    private const int Danger = 4 * BattlePoint.Tile;

    /// <summary>How far they ride at once.</summary>
    private const int Ride = 5 * BattlePoint.Tile;

    /// <summary>Rides around right before the eyes of the enemy, out of the reach of everybody on foot. Those who shoot stop for it.</summary>
    public static void Circle(Battle battle, BattleSquad riders)
    {
        if (battle.Tick % LookTicks != 0)
        {
            return;
        }

        BattlePoint centre = riders.Centre;
        BattleSquad[] enemies = Enemies(battle, riders);
        long closest = Closest(centre);
        SquadOrder order;
        if (riders.HasShotsLeft && closest > (long)Danger * Danger && closest < (long)riders.Range * riders.Range)
        {
            order = SquadOrder.Hold;
        }
        else
        {
            // As close to the right distance as possible, and rather on than back.
            BattlePoint heading = riders.Order.Kind == OrderKind.Move ? riders.Order.Destination : centre;
            order = SquadOrder.MoveTo(Around(battle, centre, Ride).MinBy(point =>
                Math.Abs(Math.Sqrt(Closest(point)) - Teasing) + (Closest(point) < (long)Danger * Danger ? 20_000 : 0) + (Math.Sqrt(point.SquaredDistanceTo(heading)) / 4)));
        }

        Tell(battle, riders, order);

        long Closest(BattlePoint point) => enemies.Min(enemy => point.SquaredDistanceTo(enemy.Centre));
    }

    /// <summary>
    /// Waits with the others until the lines have met. Then the riders strike at shooters and at those who are busy with somebody
    /// else, leave as soon as somebody strikes back at them hand to hand, and come again with a new run-up.
    /// </summary>
    public static void StrikeAndLeave(Battle battle, BattleSquad riders)
    {
        bool hasBegun = battle.Squads.Any(squad => squad != riders && squad.Side == riders.Side && IsStruck(battle, squad, null));
        if (battle.Tick % LookTicks != 0 || !hasBegun)
        {
            return;
        }

        BattleSquad[] enemies = Enemies(battle, riders);
        if (IsStruck(battle, riders, squad => squad.Unit.Role != UnitRole.Missile) || (riders.Order.Kind == OrderKind.Move && riders.Figures.Any(figure => figure.IsAlive && figure.Momentum > 0)))
        {
            BattlePoint refuge = Around(battle, riders.Centre, 8 * BattlePoint.Tile).MaxBy(point => enemies.Min(enemy => point.SquaredDistanceTo(enemy.Centre)));
            Tell(battle, riders, riders.Order.Kind == OrderKind.Move ? riders.Order : SquadOrder.MoveTo(refuge));
            return;
        }

        BattleSquad? target = enemies.Where(enemy => enemy.Unit.Role == UnitRole.Missile || IsStruck(battle, enemy, null))
            .MinBy(enemy => enemy.Centre.SquaredDistanceTo(riders.Centre) * (enemy.Unit.Role == UnitRole.Missile ? 1 : 2));
        if (target is not null)
        {
            Tell(battle, riders, SquadOrder.AttackSquad(target.Index));
        }
    }

    /// <summary>Between the closest two figures of two squads, from edge to edge.</summary>
    public static long GapBetween(BattleSquad squad, BattleSquad other) => (long)Math.Sqrt(
        squad.Figures.Where(figure => figure.IsAlive).Min(figure => other.Figures.Where(enemy => enemy.IsAlive).Min(enemy => figure.Position.SquaredDistanceTo(enemy.Position))))
        - squad.Unit.Radius - other.Unit.Radius;

    /// <summary>Whether somebody fights a squad hand to hand.</summary>
    /// <param name="isMeant">Who counts, or null for everybody.</param>
    private static bool IsStruck(Battle battle, BattleSquad squad, Predicate<BattleSquad>? isMeant) => battle.Figures.Any(figure =>
        figure.IsAlive && figure.Victim >= 0 && battle.SquadOf(figure.Victim) == squad && isMeant?.Invoke(battle.SquadOf(figure.Id)) != false
        && figure.Position.SquaredDistanceTo(battle.Figures[figure.Victim].Position) < 4L * BattlePoint.Tile * BattlePoint.Tile);

    private static BattleSquad[] Enemies(Battle battle, BattleSquad riders) => [.. battle.Squads.Where(squad => squad.Side != riders.Side && squad.IsActive)];

    private static IEnumerable<BattlePoint> Around(Battle battle, BattlePoint centre, int way) => Torus.Directions.Select(direction =>
    {
        int length = direction.X != 0 && direction.Y != 0 ? way * 7 / 10 : way;
        return battle.Arena.Clamp(new BattlePoint(centre.X + (direction.X * length), centre.Y + (direction.Y * length)));
    });

    private static void Tell(Battle battle, BattleSquad riders, SquadOrder order)
    {
        if (riders.Order != order)
        {
            battle.Give(new BattleCommand(riders.Side, riders.Index, order));
        }
    }
}
