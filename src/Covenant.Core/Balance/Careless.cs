using Covenant.Core.Battles;
using Covenant.Core.Definitions;

namespace Covenant.Core.Balance;

/// <summary>
/// Leads one side of a battle like somebody without any care: the champion runs ahead, every squad attacks whoever is closest and
/// goes on until they are gone, and nobody casts a spell. No player of the game leads like this. It measures what care is worth.
/// </summary>
public static class Careless
{
    private const int LookTicks = Battle.TicksPerSecond;

    /// <summary>Everybody but the champion sets out this much later.</summary>
    private const int LeadTicks = 2 * Battle.TicksPerSecond;

    /// <summary>Gives the orders of one tick.</summary>
    public static void Act(Battle battle, int side)
    {
        if (battle.Tick % LookTicks != 0)
        {
            return;
        }

        foreach (BattleSquad squad in battle.Squads.Where(squad => squad.Side == side && squad.IsActive).ToArray())
        {
            bool isBusy = squad.Told.Kind == OrderKind.Attack && battle.Squads[squad.Told.TargetSquad].IsActive && Battle.CanSee(side, battle.Squads[squad.Told.TargetSquad]);
            if (isBusy || (squad.Unit.Role != UnitRole.Champion && battle.Tick < LeadTicks))
            {
                continue;
            }

            if (battle.Squads.Where(enemy => enemy.Side != side && enemy.IsActive && Battle.CanSee(side, enemy)).MinBy(enemy => enemy.Centre.SquaredDistanceTo(squad.Centre)) is { } closest)
            {
                battle.Give(new BattleCommand(side, squad.Index, SquadOrder.AttackSquad(closest.Index)));
            }
        }
    }
}
