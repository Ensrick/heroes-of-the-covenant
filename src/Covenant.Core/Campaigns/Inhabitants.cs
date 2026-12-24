using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>Who lives in a lair, and the gold that they guard.</summary>
public sealed record Inhabitants(IReadOnlyList<SquadSpec> Squads, int Loot)
{
    /// <summary>
    /// Draws new ones. The farther away from everyone a lair is, and the later they come, the more experienced they are. They
    /// guard as much more gold as they are worth more.
    /// </summary>
    /// <param name="distance">From the closest start, in movement points over open ground.</param>
    /// <param name="among">Some of the groups of the place, if nobody else can come, see <see cref="PlaceDef.DrawGuards"/>.</param>
    /// <param name="others">Units who would have joined them by now, one squad after the other, if there is room. They are no more experienced than the rest.</param>
    public static Inhabitants Draw(GameContent content, PlaceDef lair, int distance, int turn, Rng dice, IEnumerable<string>? others = null, IReadOnlyList<IReadOnlyList<SquadSpec>>? among = null)
    {
        WildRules rules = content.Rules.Wild;
        LevelRange levels = rules.Levels.Last(range => range.Distance <= distance);
        int later = turn / rules.TurnsPerLevel;
        IReadOnlyList<SquadSpec> creatures = lair.DrawGuards(dice, among);
        SquadSpec[] squads = [.. creatures.Select(squad =>
            squad with { Level = Math.Min(squad.Level - 1 + dice.Between(levels.Lowest, levels.Highest) + later, Combat.MaximumLevel) })];
        squads = [.. squads, .. (others ?? []).Take(Math.Max(0, rules.RoomIn(lair) - squads.Length)).Select(unit => new SquadSpec(unit, squads.Min(squad => squad.Level)))];
        int loot = dice.Between(lair.LootMinimum, lair.LootMaximum);
        return new Inhabitants(squads, FixedMath.MulDiv(loot, squads.Sum(WorthOf), creatures.Sum(WorthOf)));

        int WorthOf(SquadSpec squad) => Combat.WorthOf(content.Rules, content.Units[squad.Unit], squad.Level);
    }
}
