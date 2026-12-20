using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <summary>Picks targets for one side. It only issues orders a player could issue.</summary>
public sealed class BattleAi(int side)
{
    private const int ThinkTicks = Battle.TicksPerSecond / 2;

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

            // Spears can only stop a charge while their squad waits for it.
            int target = squad.Unit.Braces && battle.IsCharged(squad) ? -1 : BestTarget(battle, squad);
            SquadOrder order = target < 0 ? SquadOrder.Guard : SquadOrder.AttackSquad(target);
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
