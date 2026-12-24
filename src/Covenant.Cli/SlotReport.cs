using System.Diagnostics;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>
/// Finds out what it changes that only so many squads fight at once at a place: whether the strength of two armies still tells who
/// wins, and in which order an army fights best.
/// </summary>
internal sealed class SlotReport(GameContent content, IReadOnlyList<UnitDef> troops, int slots)
{
    /// <summary>How often each pair of armies fights, half of the time with the sides swapped.</summary>
    private const int Battles = 4;

    /// <summary>One side is at most this many times as strong as the other, or everybody knows who wins.</summary>
    private const double MostOdds = 2.2;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    /// <param name="Many">Strength of the side with more squads, and how many they are.</param>
    /// <param name="Few">The same for the other side.</param>
    /// <param name="Won">Share of the battles that the side with more squads wins.</param>
    private readonly record struct Pair((int Strength, int Squads) Many, (int Strength, int Squads) Few, double Won);

    public void Print(int pairs)
    {
        Stopwatch watch = Stopwatch.StartNew();
        PrintJudgements(pairs);
        PrintOrders(pairs);
        PrintChampions(pairs);
        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    private void PrintJudgements(int pairs)
    {
        Pair[] found = new Pair[pairs];
        Parallel.For(0, pairs, Threads, number => found[number] = Compare(Rng.ForPurpose(1, "slots", number), (ulong)number));
        Console.WriteLine($"{pairs} pairs of armies drawn by lot, of different levels, where {slots} squads of each side fight at once. Each pair fought {Battles} times.");
        Console.WriteLine("The columns show the side with more squads: how often it wins when it is so strong, in percent of the other side.");
        int[] limits = [70, 85, 100, 115, 135];
        Console.WriteLine($"{"strength counts",-52}{string.Concat(limits.Select(limit => $"{$"up to {limit}%",14}"))}{"more",14}{"the stronger wins",19}");
        foreach ((string name, Func<Pair, bool> isWanted) in ((string, Func<Pair, bool>)[])
            [("all", _ => true), ("half as many squads more", pair => pair.Many.Squads * 2 >= pair.Few.Squads * 3), ("twice as many squads", pair => pair.Many.Squads >= pair.Few.Squads * 2)])
        {
            Pair[] wanted = [.. found.Where(isWanted)];
            PrintRow($"{name}: the sum of all squads", wanted, side => side.Strength);
            PrintRow($"{name}: less for those who wait", wanted, side => Combat.StrengthWithSlots(side.Strength, side.Squads, slots));
        }

        Console.WriteLine();

        void PrintRow(string name, Pair[] wanted, Func<(int Strength, int Squads), int> count)
        {
            (double Odds, double Won)[] battles = [.. wanted.Select(pair => (100.0 * count(pair.Many) / count(pair.Few), pair.Won))];
            string columns = string.Concat(limits.Append(int.MaxValue).Select((limit, column) =>
            {
                double[] won = [.. battles.Where(battle => battle.Odds <= limit && (column == 0 || battle.Odds > limits[column - 1])).Select(battle => battle.Won)];
                return $"{(won.Length == 0 ? "-" : $"{100 * won.Average():F0}% of {won.Length}"),14}";
            }));
            Console.WriteLine($"{name,-52}{columns}{100 * battles.Average(battle => battle.Odds >= 100 ? battle.Won : 1 - battle.Won),18:F1}%");
        }
    }

    private Pair Compare(Rng rng, ulong seed)
    {
        while (true)
        {
            SquadSetup[][] armies = [Draw(rng, rng.Between(slots / 2, 3 * slots), rng.Between(1, 6)), Draw(rng, rng.Between(slots / 2, 3 * slots), rng.Between(1, 6))];
            Array.Sort(armies, (one, other) => other.Length.CompareTo(one.Length));
            (int many, int few) = (armies[0].Sum(StrengthOf), armies[1].Sum(StrengthOf));
            if (armies[0].Length > armies[1].Length && many <= few * MostOdds && few <= many * MostOdds)
            {
                return new Pair((many, armies[0].Length), (few, armies[1].Length), ShareOf(armies[0], armies[1], Battles, seed, out _));
            }
        }
    }

    /// <summary>The same army in two orders, so only the order decides.</summary>
    private void PrintOrders(int pairs)
    {
        (string Name, Func<SquadSetup[], IEnumerable<SquadSetup>> Order)[] orders =
        [
            ("by lot, too", squads => squads.Reverse()),
            ("the strongest first", squads => squads.OrderByDescending(StrengthOf)),
            ("the weakest first", squads => squads.OrderBy(StrengthOf)),
            ("archers last", squads => squads.OrderBy(squad => squad.Unit.Role == UnitRole.Missile)),
            ("archers first", squads => squads.OrderBy(squad => squad.Unit.Role != UnitRole.Missile)),
            ("riders first", squads => squads.OrderBy(squad => squad.Unit.Role != UnitRole.Cavalry)),
            ("the strongest first, one of four an archer", squads => Mixed(squads.OrderByDescending(StrengthOf), 4)),
            ("the strongest first, one of three an archer", squads => Mixed(squads.OrderByDescending(StrengthOf), 3)),
            ("the strongest first, half of them archers", squads => Mixed(squads.OrderByDescending(StrengthOf), 2)),
        ];
        Console.WriteLine($"An army in some order against the same one in an order drawn by lot, {2 * slots} to {3 * slots} squads of levels 1 to 5, a quarter of them wounded, from {pairs * 2} battles for each row.");
        Console.WriteLine($"{"",-46}{"wins",7}");
        foreach ((string name, Func<SquadSetup[], IEnumerable<SquadSetup>> order) in orders)
        {
            double[] won = new double[pairs];
            Parallel.For(0, pairs, Threads, number =>
            {
                SquadSetup[] army = DrawWounded(Rng.ForPurpose(2, "orders", number));
                won[number] = ShareOf([.. order(army)], army, battles: 2, 1000 + (ulong)number, out _);
            });
            Console.WriteLine($"{name,-46}{100 * won.Average(),6:F1}%");
        }

        Console.WriteLine();
    }

    /// <summary>A champion with spells is worth much on the field, but a lord who falls is lost.</summary>
    private void PrintChampions(int pairs)
    {
        UnitDef champion = content.Units.Values.Where(unit => unit is { Role: UnitRole.Champion, Mana: > 0 }).MinBy(unit => unit.Id, StringComparer.Ordinal)!;
        FaithDef faith = content.Faiths.Values.Where(faith => content.SpellsOf(faith.Id).Count > 0).MinBy(faith => faith.Id, StringComparer.Ordinal)!;
        SpellDef[] spells = [.. content.SpellsOf(faith.Id).Where(spell => spell.Building is null)];
        Console.WriteLine($"The same with a champion of level 3 who casts and may flee, the strongest squads first, against the same army with the champion in the middle, from {pairs * 2} battles for each row.");
        Console.WriteLine($"{"",-46}{"wins",7}{"lives",8}");
        foreach ((string name, Func<int, int> place) in ((string, Func<int, int>)[])
            [("first", _ => 0), ("the last who begins", _ => slots - 1), ("the first who waits", _ => slots), ("in the middle", squads => squads / 2), ("last", squads => squads)])
        {
            (double Won, double Lives)[] found = new (double, double)[pairs];
            Parallel.For(0, pairs, Threads, number =>
            {
                List<SquadSetup> army = [.. DrawWounded(Rng.ForPurpose(2, "orders", number)).OrderByDescending(StrengthOf)];
                SquadSetup lord = Healthy(champion, 3, 900) with { Spells = spells, Mana = Combat.ManaOf(content.Rules, champion, 3, lent: 0), CanFlee = true };
                double won = ShareOf(With(army, lord, place(army.Count)), With(army, lord, army.Count / 2), battles: 2, 1000 + (ulong)number, out int lived, lord.SquadId);
                found[number] = (won, lived / 2.0);
            });
            Console.WriteLine($"{name,-46}{100 * found.Average(one => one.Won),6:F1}%{100 * found.Average(one => one.Lives),7:F1}%");
        }

        Console.WriteLine();

        static SquadSetup[] With(List<SquadSetup> army, SquadSetup lord, int place) => [.. army.Take(place), lord, .. army.Skip(place)];
    }

    /// <summary>In every group of so many squads one is an archer, as long as there are any, and the others keep their order.</summary>
    private static IEnumerable<SquadSetup> Mixed(IEnumerable<SquadSetup> squads, int group)
    {
        ILookup<bool, SquadSetup> kinds = squads.ToLookup(squad => squad.Unit.Role == UnitRole.Missile);
        (Queue<SquadSetup> archers, Queue<SquadSetup> others) = (new(kinds[true]), new(kinds[false]));
        for (int place = 1; archers.Count + others.Count > 0; place++)
        {
            yield return others.Count == 0 || (place % group == 0 && archers.Count > 0) ? archers.Dequeue() : others.Dequeue();
        }
    }

    /// <summary>How often the first army wins. A battle that nobody wins counts half.</summary>
    /// <param name="lived">In how many of them somebody of the first army lived.</param>
    /// <param name="watched">Who that is.</param>
    private double ShareOf(SquadSetup[] first, SquadSetup[] second, int battles, ulong seed, out int lived, int watched = -1)
    {
        (double won, lived) = (0, 0);
        for (int number = 0; number < battles; number++)
        {
            int side = number % 2;
            Encounter encounter = new(
                content.Rules, side == Battle.Attacker ? first : second, side == Battle.Attacker ? second : first, number / 2 % 2 == 0 ? FieldLayout.Sides : FieldLayout.Corners, slots);
            Battle battle = encounter.Begin(seed, number / 2);
            BattleAi.PlayOut(battle);
            won += battle.HasLost(1 - side) ? 1 : battle.HasLost(side) ? 0 : 0.5;
            lived += !battle.Squads.Any(squad => squad.Side == side && squad.SquadId == watched) || battle.Squads.Any(squad => squad.Side == side && squad.SquadId == watched && squad.Figures.Any(figure => figure.IsAlive)) ? 1 : 0;
        }

        return won / battles;
    }

    private SquadSetup[] DrawWounded(Rng rng) => [.. Enumerable.Range(0, rng.Between(2 * slots, 3 * slots)).Select(id =>
    {
        SquadSetup squad = Healthy(troops[rng.Next(troops.Count)], rng.Between(1, 5), id);
        return rng.Next(4) > 0 ? squad : squad with { FigureHealth = [.. squad.FigureHealth.Take((squad.FigureHealth.Count + 1) / 2)] };
    })];

    private SquadSetup[] Draw(Rng rng, int squads, int level) => [.. Enumerable.Range(0, squads).Select(id => Healthy(troops[rng.Next(troops.Count)], level, id))];

    private SquadSetup Healthy(UnitDef unit, int level, int id) =>
        Duels.Setups([unit])[0] with { SquadId = id, Level = level, FigureHealth = [.. Enumerable.Repeat(Combat.AtLevel(content.Rules, unit, unit.Health, level), unit.Figures)] };

    private int StrengthOf(SquadSetup squad) => Combat.StrengthOf(content.Rules, squad.Unit, squad.Level, squad.FigureHealth.Sum());
}
