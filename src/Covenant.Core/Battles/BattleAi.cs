using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Battles;

/// <summary>Picks targets for one side. It only issues orders a player could issue.</summary>
public sealed class BattleAi(int side)
{
    private const int ThinkTicks = Battle.TicksPerSecond / 2;

    /// <summary>Fast shooters let nobody come closer than this, and get this much farther away at once.</summary>
    private const int Danger = 4 * BattlePoint.Tile;
    private const int Flight = 7 * BattlePoint.Tile;

    public void Act(Battle battle)
    {
        if (battle.Tick % ThinkTicks != 0)
        {
            return;
        }

        foreach (BattleSquad squad in battle.Squads)
        {
            if (squad.Side != side || !squad.IsActive || squad.Order.Kind == OrderKind.Retreat)
            {
                continue;
            }

            SquadOrder order = Decide(battle, squad);
            if (squad.Order != order)
            {
                battle.Give(new BattleCommand(side, squad.Index, order));
            }
        }
    }

    /// <summary>Plays the rest of a battle with an AI on both sides. Automatic battles are exactly this.</summary>
    public static void PlayOut(Battle battle)
    {
        BattleAi attacker = new(Battle.Attacker);
        BattleAi defender = new(Battle.Defender);
        while (!battle.IsOver)
        {
            attacker.Act(battle);
            defender.Act(battle);
            battle.Step();
        }
    }

    private static SquadOrder Decide(Battle battle, BattleSquad squad)
    {
        // Spears can only stop a charge while their squad waits for it.
        if (squad.Unit.Braces && battle.IsCharged(squad))
        {
            return SquadOrder.Guard;
        }

        if (squad.Order.Kind == OrderKind.Move)
        {
            return squad.Order;
        }

        if (Escape(battle, squad) is { } refuge)
        {
            return SquadOrder.MoveTo(refuge);
        }

        int target = BestTarget(battle, squad);
        return target < 0 ? SquadOrder.Guard : SquadOrder.AttackSquad(target);
    }

    /// <summary>
    /// Where shooters go when someone slower comes too close: the open side of the field from which they can
    /// shoot again. Null when there is no need, or no room.
    /// </summary>
    private static BattlePoint? Escape(Battle battle, BattleSquad squad)
    {
        if (!squad.Figures.Any(figure => figure.IsAlive && figure.ShotsLeft > 0))
        {
            return null;
        }

        BattlePoint centre = squad.Centre;
        List<BattleSquad> enemies = [.. battle.Squads.Where(enemy => enemy.Side != squad.Side && enemy.IsActive)];
        BattleSquad nearest = enemies.MinBy(enemy => centre.SquaredDistanceTo(enemy.Centre))!;
        bool canBeCaught = nearest.Unit.Speed * 5 / 4 > squad.Unit.Speed;
        if (canBeCaught || centre.SquaredDistanceTo(nearest.Centre) > (long)Danger * Danger)
        {
            return null;
        }

        BattlePoint refuge = Torus.Directions
            .Select(direction => battle.Arena.Clamp(new BattlePoint(centre.X + (direction.X * Flight), centre.Y + (direction.Y * Flight))))
            .MaxBy(Distance);
        return Distance(refuge) > 4L * Danger * Danger ? refuge : null;

        long Distance(BattlePoint point) => enemies.Min(enemy => point.SquaredDistanceTo(enemy.Centre));
    }

    /// <summary>Near enemies first, with a pull towards favourable fights and the current target.</summary>
    private static int BestTarget(Battle battle, BattleSquad squad)
    {
        BattlePoint centre = squad.Centre;
        long best = long.MaxValue;
        int found = -1;
        foreach (BattleSquad enemy in battle.Squads)
        {
            if (enemy.Side == squad.Side || !enemy.IsActive)
            {
                continue;
            }

            long score = FixedMath.Sqrt(centre.SquaredDistanceTo(enemy.Centre));
            score = squad.Unit.StrongAgainst.Contains(enemy.Unit.Role) ? score * 2 / 3 : score;
            score = squad.Unit.Charge is not null && enemy.Unit.Braces ? score * 2 : score;
            score = squad.Order == SquadOrder.AttackSquad(enemy.Index) ? score * 3 / 4 : score;
            if (score < best)
            {
                best = score;
                found = enemy.Index;
            }
        }

        return found;
    }
}
