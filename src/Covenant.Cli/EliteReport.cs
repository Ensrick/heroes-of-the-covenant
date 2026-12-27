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
    /// <summary>
    /// So many of 100 battles a whole army of nobody else can win for the same gold. For a few of them among others there is no fixed number:
    /// the ordinary types are far apart there themselves, so no elite squad should do better than the best of those.
    /// </summary>
    private const int MostTogether = 58;

    /// <summary>
    /// So many of 100 battles an army with many elite shooters can win for the same gold, or as many as the best one with ordinary shooters.
    /// Shooters stand behind others, so several of them could be worth more than each alone.
    /// </summary>
    private const int MostShooters = 65;

    /// <summary>So much of its price a squad can be off, in percent. The reports about prices and balance have the same limit.</summary>
    private const int Tolerance = 10;

    /// <summary>What the other side has, in percent of the gold of an army of <see cref="Many"/> dear squads.</summary>
    private static readonly int[] MoreGold = [100, 125, 150, 200];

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
        (UnitDef Unit, double Won) best = units.Select((unit, row) => (Unit: unit, Won: Won(results[row * Matches], battles))).Where(entry => !entry.Unit.Elite).MaxBy(entry => entry.Won);
        for (int row = 0; row < units.Length; row++)
        {
            DuelResult[] own = results[(row * Matches)..((row + 1) * Matches)];
            Console.WriteLine($"{units[row].Id,-26}{units[row].Price,7} | {string.Join(" | ", own.Select(result => Line(result, battles, edge)))}");
            if (units[row].Elite && Won(own[0], battles) > best.Won)
            {
                problems.Add($"{units[row].Id} wins {Won(own[0], battles):F0} of 100 battles in armies for the same gold, more than {best.Unit.Id} with {best.Won:F0}, the best of the ordinary ones.");
            }
        }

        int[] worth = new int[_elites.Length];
        Parallel.For(0, _elites.Length, Threads, number => worth[number] = Appraiser.WorthOf(content.Rules, _elites[number], _troops, battles, edge, seed: 1, []));
        Console.WriteLine($"Worth in gold, as in the report about prices: {string.Join(", ", _elites.Select((unit, number) => $"{unit.Id} {worth[number]} for {unit.Price}"))}");
        problems.AddRange(_elites.Select((unit, number) => (Unit: unit, Worth: worth[number])).Where(entry => Math.Abs(entry.Worth - entry.Unit.Price) * 100 > entry.Unit.Price * Tolerance)
            .Select(entry => $"{entry.Unit.Id} is worth {entry.Worth} gold and costs {entry.Unit.Price}, which is more than {Tolerance}% off."));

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

        Console.WriteLine($"{Many} dear squads against ordinary ones for more gold, of which {Many} fight at once on each side:");
        Console.WriteLine($"{"army",-26}{string.Empty,7} | {string.Join(" | ", MoreGold.Select(share => $"{$"{share}% of the gold",-20}"))}");
        foreach ((string name, UnitDef[] kinds) in armies)
        {
            Console.WriteLine($"{name,-26}{string.Empty,7} | {string.Join(" | ", MoreGold.Select(share => Line(
                Measure(1, battles, (_, dice) =>
                {
                    UnitDef[] army = Some(kinds, Many, dice);
                    return (army, ForGold(_troops, army.Sum(unit => unit.Price) * share / 100, dice));
                }, Many)[0],
                battles, edge)))}");
        }

        problems.AddRange(PrintShooters(battles, edge));
        PrintLargest(battles, edge);
        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
        return problems;
    }

    /// <summary>
    /// Armies with many shooters, elite ones first: among others, and behind infantry that keeps everybody away from them. With such a wall in
    /// front they beat most armies that are drawn at random, whoever they are. So they also meet ordinary shooters behind a wall.
    /// </summary>
    /// <returns>Where elite shooters win more than the best ordinary ones, and too much.</returns>
    private List<string> PrintShooters(int battles, int edge)
    {
        const int Gold = Common + Stake;
        List<string> problems = [];
        UnitDef[] elite = [.. _elites.Where(unit => unit.Role == UnitRole.Missile)];
        UnitDef[] ordinary = [.. _troops.Where(unit => unit.Role == UnitRole.Missile)];
        UnitDef wall = _troops.Last(unit => unit.Role == UnitRole.Infantry);
        if (elite.Length == 0 || ordinary.Length == 0 || _elites.FirstOrDefault(unit => unit.Role == UnitRole.Infantry) is not { } eliteWall)
        {
            return problems;
        }

        (string Name, bool IsElite, UnitDef[] Shooters)[] rows =
        [
            ("all elite shooters", true, elite), .. elite.Select(unit => (unit.Id, true, (UnitDef[])[unit])),
            ("all ordinary shooters", false, ordinary), .. ordinary.Select(unit => (unit.Id, false, (UnitDef[])[unit])),
        ];
        Func<UnitDef[], Rng, (UnitDef[], UnitDef[])>[] matches =
        [
            (own, dice) => Among(own, Common, Stake, dice),
            (own, dice) => Among(own, Stake, Common, dice),
            (own, dice) => (Behind(wall, own, dice), ForGold(_troops, Gold, dice)),
            (own, dice) => (Behind(eliteWall, own, dice), ForGold(_troops, Gold, dice)),
            (own, dice) => (Behind(wall, own, dice), Behind(wall, [ordinary[dice.Next(ordinary.Length)]], dice)),
            (own, dice) => (Behind(eliteWall, own, dice), Behind(wall, [ordinary[dice.Next(ordinary.Length)]], dice)),
        ];
        DuelResult[] results = Measure(rows.Length * matches.Length, battles, (index, dice) => matches[index % matches.Length](rows[index / matches.Length].Shooters, dice));

        Console.WriteLine($"Armies with many shooters, {Gold} gold on each side. For a third and two thirds of the gold, with the same ordinary squads on both sides for the rest. Then half of the gold behind a wall of {wall.Id} (w) or {eliteWall.Id} (e), first against armies drawn at random, then against ordinary shooters of one kind behind {wall.Id}:");
        Console.WriteLine($"{"shooters",-26}{string.Empty,7} | {"a third",-20} | {"two thirds",-20} | {"w against any",-20} | {"e against any",-20} | {"w against a wall",-20} | {"e against a wall",-20}");
        DuelResult[][] lines = [.. results.Chunk(matches.Length)];
        double[] most = [.. Enumerable.Range(0, matches.Length).Select(match => rows.Zip(lines).Where(entry => !entry.First.IsElite).Max(entry => Won(entry.Second[match], battles)))];
        foreach (((string name, bool isElite, _), DuelResult[] line) in rows.Zip(lines))
        {
            Console.WriteLine($"{name,-26}{string.Empty,7} | {string.Join(" | ", line.Select(result => Line(result, battles, edge)))}");
            problems.AddRange(line.Select((result, match) => (Won: Won(result, battles), Most: Math.Max(MostShooters, most[match]))).Where(entry => isElite && entry.Won > entry.Most)
                .Select(entry => $"An army with many of {name} wins {entry.Won:F0} of 100 battles for the same gold, and the best with ordinary shooters {entry.Most:F0}."));
        }

        return problems;

        (UnitDef[], UnitDef[]) Among(UnitDef[] own, int common, int rest, Rng dice)
        {
            UnitDef[] both = ForGold(_troops, common, dice);
            return ([.. both, .. ForGold(own, rest, dice)], [.. both, .. ForGold(_troops, rest, dice)]);
        }

        static UnitDef[] Behind(UnitDef front, UnitDef[] shooters, Rng dice) => [.. ForGold([front], Gold / 2, dice), .. ForGold(shooters, Gold / 2, dice)];
    }

    /// <summary>What a single creature throws about are many weak figures or a few strong ones, who may lose much less to it.</summary>
    private void PrintLargest(int battles, int edge)
    {
        if (content.Units.Values.Where(unit => unit is { Role: UnitRole.Creature, Figures: 1 }).OrderByDescending(unit => unit.Price).ThenBy(unit => unit.Id, StringComparer.Ordinal).FirstOrDefault() is not { } largest)
        {
            return;
        }

        int[] squads = [1, 4];
        Console.WriteLine($"Troops of one kind against {largest.Id}, the dearest creature that comes alone, for the same gold:");
        Console.WriteLine($"{"army",-26}{string.Empty,7} | {string.Join(" | ", squads.Select(many => $"{$"against {many}, {many * largest.Price} gold",-20}"))}");
        foreach ((string name, UnitDef[] kinds) in ((string, UnitDef[])[])[
            ("ordinary infantry", [.. _troops.Where(unit => unit.Role == UnitRole.Infantry)]), ("elite infantry", [.. _elites.Where(unit => unit.Role == UnitRole.Infantry)]),
            ("ordinary riders", [.. _troops.Where(unit => unit.Role == UnitRole.Cavalry)]), ("elite riders", [.. _elites.Where(unit => unit.Role == UnitRole.Cavalry)]),
            ("ordinary shooters", [.. _troops.Where(unit => unit.Role == UnitRole.Missile)]), ("elite shooters", [.. _elites.Where(unit => unit.Role == UnitRole.Missile)])])
        {
            Console.WriteLine($"{name,-26}{string.Empty,7} | {string.Join(" | ", squads.Select(many => Line(
                Measure(1, battles, (_, dice) => (ForGold(kinds, many * largest.Price, dice), [.. Enumerable.Repeat(largest, many)]))[0], battles, edge)))}");
        }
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
