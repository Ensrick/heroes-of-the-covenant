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
    /// What somebody does who leads riders with care. They wait with the others until the lines have met, ride around the enemies
    /// to their shooters, and strike at them. Then they fall in the backs of those who are busy. When more enemies turn on them than
    /// they can take, they leave and come again with a new run-up.
    /// </summary>
    public static void StrikeTheWeak(Battle battle, BattleSquad riders)
    {
        bool hasBegun = battle.Squads.Any(squad => squad != riders && squad.Side == riders.Side && IsStruck(battle, squad, null));
        if (battle.Tick % LookTicks != 0 || !hasBegun)
        {
            return;
        }

        BattleSquad[] enemies = Enemies(battle, riders);
        bool isLeaving = riders.Order.Kind == OrderKind.Move && enemies.Any(enemy => enemy.Quarry == riders.Index && enemy.Centre.SquaredDistanceTo(riders.Centre) < 36L * BattlePoint.Tile * BattlePoint.Tile);
        if (isLeaving || enemies.Where(enemy => IsStruck(battle, riders, squad => squad == enemy) && enemy.Unit.Role != UnitRole.Missile).Sum(enemy => enemy.Strength) * 4 > riders.Strength * 5)
        {
            BattlePoint refuge = Around(battle, riders.Centre, 8 * BattlePoint.Tile).MaxBy(point => enemies.Min(enemy => point.SquaredDistanceTo(enemy.Centre)));
            Tell(battle, riders, riders.Order.Kind == OrderKind.Move ? riders.Order : SquadOrder.MoveTo(refuge));
            return;
        }

        BattleSquad? target = enemies.Where(enemy => enemy.Unit.Role == UnitRole.Missile).MinBy(enemy => enemy.Centre.SquaredDistanceTo(riders.Centre))
            ?? enemies.Where(enemy => IsStruck(battle, enemy, null)).MinBy(enemy => enemy.Centre.SquaredDistanceTo(riders.Centre));
        if (target is not null)
        {
            Tell(battle, riders, Corner(battle, riders, target, enemies) is { } corner ? SquadOrder.MoveTo(corner) : SquadOrder.AttackSquad(target.Index));
        }
    }

    /// <summary>A point above or below all enemies who fight hand to hand, beside the target. Null when nobody stands between it and the riders.</summary>
    private static BattlePoint? Corner(Battle battle, BattleSquad riders, BattleSquad target, BattleSquad[] enemies)
    {
        (BattlePoint from, BattlePoint to) = (riders.Centre, target.Centre);
        double length = Math.Max(1, Math.Sqrt(from.SquaredDistanceTo(to)));
        BattleSquad[] fighters = [.. enemies.Where(enemy => enemy != target && enemy.Unit.Role != UnitRole.Missile)];
        bool isBarred = fighters.Any(enemy =>
        {
            double along = (((double)(enemy.Centre.X - from.X) * (to.X - from.X)) + ((double)(enemy.Centre.Y - from.Y) * (to.Y - from.Y))) / length;
            double across = (((double)(enemy.Centre.X - from.X) * (to.Y - from.Y)) - ((double)(enemy.Centre.Y - from.Y) * (to.X - from.X))) / length;
            return along > 0 && along < length && Math.Abs(across) < 3 * BattlePoint.Tile;
        });
        if (!isBarred)
        {
            return null;
        }

        int above = fighters.Min(enemy => enemy.Centre.Y) - (4 * BattlePoint.Tile);
        int below = fighters.Max(enemy => enemy.Centre.Y) + (4 * BattlePoint.Tile);
        BattlePoint corner = battle.Arena.Clamp(new BattlePoint(to.X, Math.Abs(from.Y - above) + Math.Abs(to.Y - above) < Math.Abs(from.Y - below) + Math.Abs(to.Y - below) ? above : below));
        return corner.SquaredDistanceTo(from) < 4L * BattlePoint.Tile * BattlePoint.Tile ? null : corner;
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

    private static BattleSquad[] Enemies(Battle battle, BattleSquad riders) => [.. battle.Squads.Where(squad => squad.Side != riders.Side && squad.IsActive && Battle.CanSee(riders.Side, squad))];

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
