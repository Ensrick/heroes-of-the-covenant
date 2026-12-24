using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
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

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    /// <param name="ids">Of the only abilities and units that count. Empty for all of them.</param>
    /// <param name="others">Other numbers to try for each of those abilities, see <see cref="With"/>. One row for each.</param>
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
               select (unit, (AbilityDef[])[With(ability, other)], $"{ability.Name}, {other}"),
            .. from unit in content.Units.Values.OrderBy(unit => unit.Id, StringComparer.Ordinal)
               let own = abilities.Where(ability => ability.Units.Contains(unit.Id)).ToArray()
               where own.Length > 1 && own.Any(ability => IsMeant(ability, unit))
               select (unit, own, string.Join(", ", own.Select(ability => ability.Id))),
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
            int[] golds = [.. Enumerable.Range(0, rows.Count).Where(row => rows[row].Abilities.Length == 1 && rows[row].Abilities[0] == ability).Select(row => worth[row].Gold)];
            int average = golds.Length == 0 ? ability.Worth : golds.Sum() / golds.Length;
            if (Math.Abs(average - ability.Worth) > Math.Max(LeastGold, ability.Worth * Tolerance / 100))
            {
                problems.Add($"{ability.Id} is worth {average} gold and not {ability.Worth}.");
            }
        }

        Console.WriteLine($"Abilities measured in {watch.Elapsed.TotalSeconds:F0} s.");

        bool IsMeant(AbilityDef ability, UnitDef unit) => ids.Count == 0 || ids.Contains(ability.Id) || ids.Contains(unit.Id);
    }

    /// <summary>The same ability with other numbers, to find out which ones it should have.</summary>
    /// <param name="change">Like "durationMs=12000,sweep.share=8000", with the names from abilities.json.</param>
    private static AbilityDef With(AbilityDef ability, string change)
    {
        JsonObject all = JsonSerializer.SerializeToNode(ability, JsonSerializerOptions.Web)!.AsObject();
        foreach (string[] pair in change.Split(',').Select(part => part.Split('=')))
        {
            string[] path = pair[0].Split('.');
            JsonObject numbers = all;
            foreach (string part in path[..^1])
            {
                numbers = (numbers[part] ??= new JsonObject()).AsObject();
            }

            numbers[path[^1]] = int.Parse(pair[1]);
        }

        AbilityDef other = all.Deserialize<AbilityDef>(JsonSerializerOptions.Web)! with { Units = ability.Units };
        return other != ability ? other : throw new ArgumentException($"\"{change}\" changes nothing about {ability.Id}.");
    }
}
