using System.Diagnostics;
using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>
/// Finds out whether the few and dear squads are worth having: for the same gold they should be as good as ordinary ones, and squad for
/// squad much better, because a place lets only so many fight at once. Captains lead on both sides.
/// </summary>
internal sealed class EliteReport(GameContent content)
{
    /// <summary>For the same gold nobody should win more of 100 battles than this, a few squads among others and a whole army of nobody else.</summary>
    private const int MostAmongOthers = 55;
    private const int MostTogether = 58;

    /// <summary>So many squads an army can have in the last part.</summary>
    private const int Many = 12;

    /// <summary>Gold for what the two armies have in common in the first part, and for the squads in which they differ.</summary>
    private const int Common = 1200;
    private const int Stake = 600;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    private readonly UnitDef[] _troops = [.. Troops.Ordinary(content)];
    private readonly UnitDef[] _elites = [.. Troops.Elite(content)];

    /// <returns>What is too strong for its gold.</returns>
    public IReadOnlyList<string> Print(int battles)
    {
        Stopwatch watch = Stopwatch.StartNew();
        List<string> problems = [];
        UnitDef[] units = [.. _elites, .. _troops.Reverse()];
        int edge = Appraiser.EdgeOfTenPercent(content.Rules, _troops, 400, seed: 1);
        Console.WriteLine($"Squads of one kind against ordinary ones, drawn at random from the {_troops.Length} types of troops, {battles} battles for each number. The ordinary types stand below the elite ones, to compare them.");
        Console.WriteLine("Lead: 10% is as much as if all figures of the first army were 10% better. In the first part two thirds of both armies are the same ordinary squads.");
        string head = $"{"won",6}{"lost",6}{"lead",8}";
        Console.WriteLine($"{string.Empty,-26}{string.Empty,7} | {"in armies, same gold",-20} | {"one, same gold",-20} | {"four, same gold",-20} | {"four against four",-20}");
        Console.WriteLine($"{"unit",-26}{"price",7} | {head} | {head} | {head} | {head}");
        const int Matches = 4;
        DuelResult[] results = Measure(units.Length * Matches, battles, (row, dice) =>
        {
            UnitDef unit = units[row / Matches];
            switch (row % Matches)
            {
                case 0:
                    UnitDef[] common = ForGold(_troops, Common, dice);
                    UnitDef[] own = [.. Enumerable.Repeat(unit, Math.Max(1, (Stake + (unit.Price / 2)) / unit.Price))];
                    return ([.. common, .. own], [.. common, .. ForGold(_troops, own.Length * unit.Price, dice)]);
                case 1:
                    return ([unit], ForGold(_troops, unit.Price, dice));
                case 2:
                    return ([unit, unit, unit, unit], ForGold(_troops, 4 * unit.Price, dice));
                default:
                    return ([unit, unit, unit, unit], Some(_troops, 4, dice));
            }
        });
        for (int row = 0; row < units.Length; row++)
        {
            DuelResult[] own = results[(row * Matches)..((row + 1) * Matches)];
            Console.WriteLine($"{units[row].Id,-26}{units[row].Price,7} | {string.Join(" | ", own.Select(result => Line(result, battles, edge)))}");
            if (units[row].Elite && Won(own[0], battles) > MostAmongOthers)
            {
                problems.Add($"{units[row].Id} wins {Won(own[0], battles):F0} of 100 battles against ordinary squads for the same gold, and {MostAmongOthers} are the most.");
            }
        }

        // The last two are how dear squads do that every people has in any case.
        (string Name, UnitDef[] Units)[] armies = [("elite", _elites), .. _troops.TakeLast(2).Select(unit => (unit.Id, (UnitDef[])[unit]))];
        int gold = Many * _troops.Sum(unit => unit.Price) / _troops.Length;
        Console.WriteLine($"Whole armies of nobody else against ordinary ones for the same gold. First {gold} gold each, which is {Many} ordinary squads, and all fight at once. Then {Many} dear squads, of which so many fight at once:");
        int[] places = [Many, 10, 6, 4];
        Console.WriteLine($"{"army",-26}{string.Empty,7} | {$"{gold} gold",-20}{string.Concat(places.Select(slots => $" | {$"{Many} squads, {slots} at once",-20}"))}");
        foreach ((string name, UnitDef[] kinds) in armies)
        {
            DuelResult even = Measure(1, battles, (_, dice) => (ForGold(kinds, gold, dice), ForGold(_troops, gold, dice)))[0];
            DuelResult[] crowded = [.. places.Select(slots => Measure(1, battles, (_, dice) =>
            {
                UnitDef[] army = Some(kinds, Many, dice);
                return (army, ForGold(_troops, army.Sum(unit => unit.Price), dice));
            }, slots)[0])];
            Console.WriteLine($"{name,-26}{string.Empty,7} | {string.Join(" | ", crowded.Prepend(even).Select(result => Line(result, battles, edge)))}");
            if (kinds == _elites && Won(even, battles) > MostTogether)
            {
                problems.Add($"An army of nobody but elites wins {Won(even, battles):F0} of 100 battles for the same gold, and {MostTogether} are the most.");
            }
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
        return problems;
    }

    /// <param name="draw">Two armies for the number of a row, from dice that are the same for every row.</param>
    private DuelResult[] Measure(int rows, int battles, Func<int, Rng, (UnitDef[] Ours, UnitDef[] Theirs)> draw, int? slots = null)
    {
        int pairs = Math.Max(1, battles / 2);
        DuelResult[] results = new DuelResult[rows * pairs];
        Parallel.For(0, results.Length, Threads, index =>
        {
            (int row, int number) = Math.DivRem(index, pairs);
            (UnitDef[] ours, UnitDef[] theirs) = draw(row, Rng.ForPurpose(1, "elites", number));
            results[index] = Duels.Play(content.Rules, Duels.Setups(ours), Duels.Setups(theirs), 2, (ulong)number + 1, slots: slots);
        });
        return [.. results.Chunk(pairs).Select(row => new DuelResult(
            row.Sum(duel => duel.Wins), row.Sum(duel => duel.Losses), row.Sum(duel => duel.Draws), row.Sum(duel => duel.Margin) / pairs, 0, row[0].Casts))];
    }

    /// <summary>Squads for some gold. What the prices leave over or lack makes them that much better or worse, or a single squad could never be compared.</summary>
    private static UnitDef[] ForGold(UnitDef[] units, int gold, Rng dice)
    {
        List<UnitDef> army = Appraiser.Draw(units, gold, dice);
        int price = army.Sum(unit => unit.Price);
        return [.. army.Select(unit => Appraiser.For(unit, unit.Price * gold / price))];
    }

    private static UnitDef[] Some(UnitDef[] units, int squads, Rng dice) => [.. Enumerable.Range(0, squads).Select(_ => units[dice.Next(units.Length)])];

    /// <summary>Of 100 battles. Whatever nobody wins counts half for each.</summary>
    private static double Won(DuelResult result, int battles) => 100.0 * (result.Wins + (result.Draws / 2.0)) / (2 * Math.Max(1, battles / 2));

    private static string Line(DuelResult result, int battles, int edge)
    {
        double all = 2 * Math.Max(1, battles / 2) / 100.0;
        return $"{result.Wins / all,5:F0}%{result.Losses / all,5:F0}%{10.0 * result.Margin / Math.Max(1, edge),7:F1}%";
    }
}
