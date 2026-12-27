using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <summary>Who gets better weapons and armour from workshops and Enchanters in one campaign, and how many wear any later in the game.</summary>
internal sealed class GearRecord(GameContent content, int players)
{
    /// <summary>On this turn it counts who wears something better. Most games still go on then, and armies are full.</summary>
    public const int Late = 40;

    /// <summary>Squads that the workshops of each player have equipped. Whoever comes twice counts twice.</summary>
    public int[] Forged { get; } = new int[players];

    /// <summary>How many steps of each kind the workshops have made better for all players.</summary>
    public Dictionary<GearKind, int> Steps { get; } = Kit.Kinds.ToDictionary(kind => kind, _ => 0);

    /// <summary>
    /// For every workshop, every Enchanter, every tavern, all spies, the larger halls and towers that they ask for, and all buildings of
    /// districts with elite squads: the turn on which each player had it first, or 0.
    /// </summary>
    public Dictionary<string, int[]> Stand { get; } = content.Buildings.Values
        .Where(building => building.WorksForSquads || building.Hosts is not null || building.Spies is not null || (building.After is not null && content.IsMain(content.WayTo(building)[0]) && building.Rebuilds)
            || content.Units.Values.Any(unit => unit is { Elite: true, Building: { } last } && content.Buildings[last].District == building.District))
        .ToDictionary(building => building.Id, _ => new int[players]);

    /// <summary>Squads whose things the Enchanters of each player have enchanted, in the same way.</summary>
    public int[] Enchanted { get; } = new int[players];

    /// <summary>How many steps of each kind the Enchanters have added for all players.</summary>
    public Dictionary<GearKind, int> StepsEnchanted { get; } = Kit.Kinds.ToDictionary(kind => kind, _ => 0);

    /// <summary>Sets for a whole squad that each player has bought from merchants.</summary>
    public int[] Bought { get; } = new int[players];

    /// <summary>For each player on turn <see cref="Late"/>: how many squads wear something better, of all who could. Nobody if the game is over by then.</summary>
    public (int Better, int All)[] Worn { get; } = new (int, int)[players];

    /// <param name="turn">When these events happened.</param>
    /// <param name="mover">Who has just had their turn.</param>
    public void Watch(CampaignState state, int turn, int mover, IEnumerable<CampaignEvent> events)
    {
        foreach (KitImproved improved in events.OfType<KitImproved>())
        {
            Forged[improved.Player]++;
            foreach (GearKind kind in KindsOf(improved.Squad))
            {
                Steps[kind] += improved.Kit.StepsOf(kind) - (improved.Before?.StepsOf(kind) ?? 0);
            }
        }

        // It stands when the turn of its owner begins, which may be the first of the next round.
        foreach (BuildingFinished finished in events.OfType<BuildingFinished>())
        {
            if (Stand.TryGetValue(finished.Building, out int[]? turns) && turns[finished.Player] == 0)
            {
                turns[finished.Player] = state.Turn;
            }
        }

        foreach (KitEnchanted enchanted in events.OfType<KitEnchanted>())
        {
            Enchanted[enchanted.Player]++;
            foreach (GearKind kind in KindsOf(enchanted.Squad))
            {
                StepsEnchanted[kind] += enchanted.Kit.EnchantmentOf(kind) - (enchanted.Before?.EnchantmentOf(kind) ?? 0);
            }
        }

        foreach (SetBought set in events.OfType<SetBought>())
        {
            Bought[set.Player]++;
        }

        if (turn == Late && mover != Player.Nobody)
        {
            Squad[] squads = [.. state.Armies.Where(army => army.Owner == mover).SelectMany(army => army.Squads).Where(squad => content.Units[squad.Unit].Arms is not null)];
            Worn[mover] = (squads.Count(squad => squad.Kit is not null), squads.Length);
        }

        IEnumerable<GearKind> KindsOf(int id) => state.Armies.SelectMany(army => army.Squads).FirstOrDefault(squad => squad.Id == id) is { } squad
            ? Kit.Kinds.Where(kind => GameContent.Uses(content.Units[squad.Unit], kind)) : [];
    }

    /// <summary>How many of all these squads wear something better, like "35%".</summary>
    public static string Share(IEnumerable<(int Better, int All)> worn)
    {
        (int better, int all) = worn.Aggregate((Better: 0, All: 0), (sum, next) => (sum.Better + next.Better, sum.All + next.All));
        return all == 0 ? "-" : $"{better * 100 / all}%";
    }
}
