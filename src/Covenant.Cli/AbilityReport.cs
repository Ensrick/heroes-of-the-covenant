using System.Diagnostics;
using Covenant.Core.Balance;
using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <summary>
/// What the abilities of champions are worth in a battle, in gold. The content says what each of them is worth, because the strength
/// of an army and the captains go by that number.
/// </summary>
/// <param name="edge">See <see cref="Appraiser.EdgeOfTenPercent"/>.</param>
internal sealed class AbilityReport(GameContent content, IReadOnlyList<UnitDef> troops, int edge)
{
    /// <summary>By how much an ability may be worth more or less than the content says, in percent and in gold. The larger one counts.</summary>
    private const int Tolerance = 20;
    private const int LeastGold = 5;

    /// <summary>What an ability may be worth at most to a champion of another class, in percent of what it is worth to those whose own it is.</summary>
    private const int MostForOthers = 150;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    /// <param name="ids">Of the only abilities and units that count. Empty for all of them.</param>
    /// <param name="others">Other numbers to try for each of those abilities, see <see cref="Numbers.With"/>. One row for each.</param>
    public void Print(int battles, IReadOnlyCollection<string> ids, IReadOnlyList<string> others, List<string> problems)
    {
        Stopwatch watch = Stopwatch.StartNew();
        AbilityDef[] abilities = [.. content.Abilities.Values.Where(ability => ability.Kind is AbilityKind.Order or AbilityKind.Battle)
            .OrderBy(ability => ability.Kind).ThenBy(ability => ability.Id, StringComparer.Ordinal)];
        List<(UnitDef Champion, AbilityDef[] Abilities, string Name)> rows =
        [
            .. from ability in abilities from unit in ability.Units.Select(id => content.Units[id]) where IsMeant(ability, unit) select (unit, (AbilityDef[])[ability], ability.Id),
            .. from ability in abilities
               let unit = content.Units[ability.Units[0]]
               where IsMeant(ability, unit)
               from other in others
               select (unit, (AbilityDef[])[Numbers.With(ability, other)], $"{ability.Name}, {other}"),
            .. from unit in content.Units.Values.OrderBy(unit => unit.Id, StringComparer.Ordinal)
               let own = abilities.Where(ability => ability.Units.Contains(unit.Id)).ToArray()
               where own.Length > 1 && own.Any(ability => IsMeant(ability, unit))
               select (unit, own, string.Join(", ", own.Select(ability => ability.Id))),

            // What a champion has from a path should do about as much for them as for the class from which it comes.
            .. from path in content.Paths.Values.OrderBy(path => path.Id, StringComparer.Ordinal)
               from unit in path.Units.Select(id => content.Units[id])
               from ability in path.Steps.SelectMany(step => step.Abilities ?? []).Select(id => content.Abilities[id])
               where abilities.Contains(ability) && IsMeant(ability, unit)
               select (unit, (AbilityDef[])[ability], $"{ability.Id}, {path.Name}"),
            .. from path in content.Paths.Values.OrderBy(path => path.Id, StringComparer.Ordinal)
               from unit in path.Units.Select(id => content.Units[id])
               let all = content.AbilitiesOf(unit, path.Id, path.Steps.Count).Where(ability => ability.Kind is AbilityKind.Order or AbilityKind.Battle).ToArray()
               where all.Length > 0 && all.Any(ability => IsMeant(ability, unit))
               select (unit, all, $"all of {path.Name}"),
        ];
        AbilityWorth[] worth = new AbilityWorth[rows.Count];
        Parallel.For(0, rows.Count, Threads, row => worth[row] = Appraiser.WorthOfAbilities(content.Rules, rows[row].Champion, rows[row].Abilities, troops, battles, edge, seed: 1));

        Console.WriteLine($"Abilities: gold that they are worth to a champion of level 1 in one of {battles} battles, how often one was used in 100 battles,");
        Console.WriteLine("how many squads that helped, with the champion, and after how many seconds.");
        Console.WriteLine($"{"champion",-15}{"abilities",-64}{"worth",7}{"gold",12}{"used",7}{"squads",8}{"after",7}");
        for (int row = 0; row < rows.Count; row++)
        {
            (UnitDef champion, AbilityDef[] own, string name) = rows[row];
            string uses = own.Any(ability => ability.Kind == AbilityKind.Order) ? $"{worth[row].Used,7}{worth[row].Reached / 10.0,8:F1}{worth[row].Second,6}s" : $"{"-",7}{"-",8}{"-",7}";
            Console.WriteLine($"{champion.Id,-15}{name,-64}{own.Sum(ability => ability.Worth),7}{$"{worth[row].Gold} +-{worth[row].Error}",12}{uses}");
        }

        foreach (AbilityDef ability in abilities)
        {
            int[] golds = [.. Enumerable.Range(0, rows.Count).Where(row => rows[row].Abilities.Length == 1 && rows[row].Abilities[0] == ability && ability.Units.Contains(rows[row].Champion.Id)).Select(row => worth[row].Gold)];
            int average = golds.Length == 0 ? ability.Worth : golds.Sum() / golds.Length;
            if (Math.Abs(average - ability.Worth) > Math.Max(LeastGold, ability.Worth * Tolerance / 100))
            {
                problems.Add($"{ability.Id} is worth {average} gold and not {ability.Worth}.");
            }

            foreach (int row in Enumerable.Range(0, rows.Count).Where(row => golds.Length > 0 && rows[row].Abilities.Length == 1 && rows[row].Abilities[0] == ability && !ability.Units.Contains(rows[row].Champion.Id)))
            {
                if (worth[row].Gold * 100L > Math.Max(1, average) * (long)MostForOthers)
                {
                    problems.Add($"{ability.Id} is worth {worth[row].Gold} gold to {rows[row].Champion.Id}, and {average} to those whose own it is.");
                }
            }
        }

        Console.WriteLine($"Abilities measured in {watch.Elapsed.TotalSeconds:F0} s.");

        bool IsMeant(AbilityDef ability, UnitDef unit) => ids.Count == 0 || ids.Contains(ability.Id) || ids.Contains(unit.Id);
    }
}
