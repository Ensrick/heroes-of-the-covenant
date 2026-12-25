namespace Covenant.Core.Battles;

/// <summary>
/// What one click means for several squads at once. They keep their places beside each other, and whoever goes to meet the enemy
/// stays with the slowest of them until one is near.
/// </summary>
public static class GroupOrder
{
    /// <summary>
    /// Whether a click on the ground sends squads towards an enemy, and not away from them: those who are closest to that point
    /// would be closer to the squads than they are now.
    /// </summary>
    public static bool IsTowardsEnemy(Battle battle, IReadOnlyCollection<BattleSquad> squads, BattlePoint point)
    {
        if (squads.Count == 0)
        {
            return false;
        }

        int side = squads.First().Side;
        BattlePoint middle = MiddleOf(squads);
        return battle.Squads.Where(enemy => enemy.Side != side && enemy.IsActive && Battle.CanSee(side, enemy)).MinBy(enemy => point.SquaredDistanceTo(enemy.Centre)) is { } closest
            && closest.Centre.SquaredDistanceTo(point) < closest.Centre.SquaredDistanceTo(middle);
    }

    /// <summary>Everybody goes there as fast as they can, and nobody stops for a fight.</summary>
    public static void Move(Battle battle, IReadOnlyCollection<BattleSquad> squads, BattlePoint point) => Send(battle, squads, point, SquadOrder.MoveTo, pace: 0);

    /// <summary>They go there together, and fight whoever is closest on the way.</summary>
    public static void Advance(Battle battle, IReadOnlyCollection<BattleSquad> squads, BattlePoint point) => Send(battle, squads, point, SquadOrder.AdvanceTo, PaceOf(squads));

    /// <summary>They go for one enemy squad together.</summary>
    /// <returns>Whether anybody could be told that.</returns>
    public static bool Attack(Battle battle, IReadOnlyCollection<BattleSquad> squads, BattleSquad target)
    {
        int pace = PaceOf(squads);
        bool isTold = false;
        foreach (BattleSquad squad in squads)
        {
            isTold |= battle.Give(new BattleCommand(squad.Side, squad.Index, SquadOrder.AttackSquad(target.Index), pace));
        }

        return isTold;
    }

    private static void Send(Battle battle, IReadOnlyCollection<BattleSquad> squads, BattlePoint point, Func<BattlePoint, SquadOrder> order, int pace)
    {
        if (squads.Count == 0)
        {
            return;
        }

        BattlePoint middle = MiddleOf(squads);
        foreach (BattleSquad squad in squads)
        {
            BattlePoint place = new(point.X + squad.Centre.X - middle.X, point.Y + squad.Centre.Y - middle.Y);
            battle.Give(new BattleCommand(squad.Side, squad.Index, order(place), pace));
        }
    }

    /// <summary>
    /// The speed of the slowest who fights hand to hand, large creatures with a few shots among them. Without any it is the slowest of all. 0 for a squad that goes alone, which
    /// waits for nobody. The usual speeds count, or everybody would go on crawling after a spell that slowed one of them has ended.
    /// </summary>
    private static int PaceOf(IReadOnlyCollection<BattleSquad> squads)
    {
        BattleSquad[] going = [.. squads.Where(squad => squad.IsActive)];
        int[] speeds = [.. going.Where(squad => !Battle.KeepsItsDistance(squad)).Select(squad => squad.UsualSpeed)];
        return going.Length < 2 ? 0 : speeds.Length > 0 ? speeds.Min() : going.Min(squad => squad.UsualSpeed);
    }

    private static BattlePoint MiddleOf(IReadOnlyCollection<BattleSquad> squads) =>
        new((int)(squads.Sum(squad => (long)squad.Centre.X) / squads.Count), (int)(squads.Sum(squad => (long)squad.Centre.Y) / squads.Count));
}
