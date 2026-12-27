using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>An army that somebody would think of, as shares of its gold and not as numbers of squads, so it can be of any size.</summary>
/// <param name="Parts">Kinds of squads, and how much of the gold they get, in any unit.</param>
internal sealed record Recipe(string Name, params IReadOnlyList<(UnitDef Unit, int Share)> Parts)
{
    /// <summary>
    /// Such an army for some gold. Few squads never come out even, so dice decide whether there is one more of a kind or not, and on average
    /// each kind gets its share. The cheapest one comes last and takes what is left. What the prices leave over or lack then makes all
    /// squads that much better or worse, so that each army is worth the same.
    /// </summary>
    public UnitDef[] Draw(int gold, Rng dice)
    {
        List<UnitDef> army = [];
        int left = gold;
        int all = Parts.Sum(part => part.Share);
        (UnitDef Unit, int Share)[] parts = [.. Parts.OrderByDescending(part => part.Unit.Price).ThenBy(part => part.Unit.Id, StringComparer.Ordinal)];
        foreach ((UnitDef unit, int share) in parts[..^1])
        {
            (int squads, int rest) = Math.DivRem(gold * share / all, unit.Price);
            squads = Math.Max(1, squads + (dice.Next(unit.Price) < rest ? 1 : 0));
            army.AddRange(Enumerable.Repeat(unit, squads));
            left -= squads * unit.Price;
        }

        UnitDef cheapest = parts[^1].Unit;
        army.AddRange(Enumerable.Repeat(cheapest, Math.Max(1, (left + (cheapest.Price / 2)) / cheapest.Price)));
        return ForGold(army, gold);
    }

    /// <summary>The same squads, as much better or worse as they have to be to be worth some gold.</summary>
    public static UnitDef[] ForGold(IReadOnlyList<UnitDef> army, int gold)
    {
        int price = army.Sum(unit => unit.Price);
        return [.. army.Select(unit => Appraiser.For(unit, unit.Price * gold / price))];
    }

    /// <summary>
    /// The armies of the table, from the nine kinds of ordinary troops. Whoever is who follows from what they are, so any pack can have
    /// others. An army of whom it has nobody is left out.
    /// </summary>
    public static IReadOnlyList<Recipe> Sensible(IReadOnlyList<UnitDef> troops)
    {
        UnitDef[] foot = [.. troops.Where(unit => unit is { Role: UnitRole.Infantry, Ranged: null })];
        UnitDef[] riders = [.. troops.Where(unit => unit is { Role: UnitRole.Cavalry, Ranged: null })];
        UnitDef? scouts = troops.Where(unit => unit.Role == UnitRole.Missile).MaxBy(unit => unit.Ranged?.Range);
        UnitDef[] archers = [.. troops.Where(unit => unit.Role == UnitRole.Missile && unit != scouts)];
        (UnitDef? light, UnitDef? heavy) = (foot.MinBy(unit => unit.Armour), foot.MaxBy(unit => unit.Armour));
        (UnitDef? fast, UnitDef? knights) = (riders.MinBy(unit => unit.Armour), riders.MaxBy(unit => unit.Armour));
        (UnitDef? bows, UnitDef? armoured) = (archers.MinBy(unit => unit.Armour), archers.MaxBy(unit => unit.Armour));
        UnitDef? throwers = troops.FirstOrDefault(unit => unit is { Role: UnitRole.Infantry, Ranged: not null });
        UnitDef? mounted = troops.FirstOrDefault(unit => unit is { Role: UnitRole.Cavalry, Ranged: not null });
        (UnitDef?, int)[][] armies =
        [
            [(heavy, 50), (armoured, 50)],
            [(heavy, 40), (armoured, 40), (fast, 20)],
            [(light, 50), (armoured, 50)],
            [(light, 50), (bows, 50)],
            [(knights, 100)],
            [(fast, 100)],
            [(heavy, 50), (knights, 50)],
            [(heavy, 34), (armoured, 33), (knights, 33)],
            [(mounted, 50), (fast, 50)],
            [(throwers, 50), (heavy, 50)],
            [(scouts, 100)],
            [(heavy, 100)],
            [(light, 100)],
            [(armoured, 100)],
        ];
        return [.. armies.Where(army => army.All(part => part.Item1 is not null)).Select(army => Of([.. army.Select(part => (part.Item1!, part.Item2))]))];
    }

    /// <summary>All armies whose gold is shared out in parts of one in so many, from one kind of squads to as many as there are parts.</summary>
    public static IEnumerable<Recipe> All(IReadOnlyList<UnitDef> troops, int parts)
    {
        return Shared(0, parts).Select(shares => Of([.. shares.Select((share, kind) => (troops[kind], share * 100 / parts)).Where(part => part.Item2 > 0)]));

        IEnumerable<int[]> Shared(int kind, int left) => kind == troops.Count - 1 ? [[left]]
            : Enumerable.Range(0, left + 1).SelectMany(share => Shared(kind + 1, left - share).Select(others => (int[])[share, .. others]));
    }

    /// <summary>Only where the parts differ, it says how large they are.</summary>
    private static Recipe Of((UnitDef Unit, int Share)[] parts) => new(
        parts.Max(part => part.Share) - parts.Min(part => part.Share) <= 1 ? string.Join(" and ", parts.Select(part => part.Unit.Name)) : string.Join(", ", parts.Select(part => $"{part.Share}% {part.Unit.Name}")),
        parts);
}
