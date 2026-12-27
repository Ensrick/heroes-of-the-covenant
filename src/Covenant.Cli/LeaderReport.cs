using System.Diagnostics;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <summary>
/// Finds out what a champion on both sides changes about who beats whom: that somebody so strong is there at all, what they can do, or what
/// they cast. The armies are those of <see cref="ArmyTableReport"/>, and captains lead both.
/// </summary>
internal sealed class LeaderReport(GameContent content, IReadOnlyList<UnitDef> troops)
{
    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    private static readonly (string Name, Champions Champions)[] Kinds =
        [("nobody", Champions.None), ("strength", Champions.Strength), ("abilities", Champions.WithAbilities), ("spells", Champions.WithSpells), ("both", Champions.WithBoth)];

    private readonly Muster _muster = new(content, troops);

    /// <param name="options">Words for sizes as in the table, and two letters of it for each pair of armies.</param>
    public void Print(int battles, IReadOnlyList<string> options)
    {
        Stopwatch watch = Stopwatch.StartNew();
        battles = Math.Max(2, battles / 2 * 2);
        Console.WriteLine($"What a champion on both sides changes, {battles} battles for each number of the first line. How many of 100 the first army wins, with the same champion on both sides who brings");
        Console.WriteLine("nobody, only their own strength, their abilities on top of it, the first spells of a faith instead of those, or both. Then the same battles by who leads, and by the faith of the spells.");
        foreach (Muster.Size size in Muster.Sizes.Where(size => options.Contains(size.Word)).DefaultIfEmpty(Muster.Sizes[0]))
        {
            foreach (string pair in options.Where(option => option.Length == 2 && option.All(char.IsAsciiLetterUpper)))
            {
                (Muster.Entry ours, Muster.Entry theirs) = (_muster.Armies[pair[0] - Muster.LetterOf(0)], _muster.Armies[pair[1] - Muster.LetterOf(0)]);
                Console.WriteLine();
                Console.WriteLine($"{ours.Name} against {theirs.Name}, {_muster.GoldFor(size)} gold on each side{(size.Slots is { } slots ? $", {slots} squads fight at once" : string.Empty)}");
                Console.WriteLine($"{string.Empty,-34}{"battles",8}{string.Concat(Kinds.Select(kind => $"{kind.Name,11}"))}");
                double[][] points = [.. Kinds.Select(kind => Play(ours, theirs, size, kind.Champions, battles))];
                (UnitDef? Champion, FaithDef? Faith)[] leaders = [.. Enumerable.Range(0, battles / 2).Select(_muster.LeaderOf)];
                PrintRow("all", _ => true);
                foreach (string name in leaders.Select(leader => leader.Champion?.Name).OfType<string>().Distinct().Order(StringComparer.Ordinal))
                {
                    PrintRow(name, leader => leader.Champion?.Name == name);
                }

                foreach (string name in leaders.Select(leader => leader.Faith?.Name).OfType<string>().Distinct().Order(StringComparer.Ordinal))
                {
                    PrintRow(name, leader => leader.Faith?.Name == name);
                }

                // What a single ability does is only seen where the champion has it.
                foreach (AbilityDef ability in content.Abilities.Values.OrderBy(ability => ability.Id, StringComparer.Ordinal))
                {
                    int[] numbers = [.. Enumerable.Range(0, leaders.Length).Where(number => leaders[number].Champion is { } champion && content.AbilitiesOf(champion).Contains(ability))];
                    if (ability.Kind is AbilityKind.Order or AbilityKind.Battle && numbers.Length > 0)
                    {
                        double[] with = Play(ours, theirs, size, Champions.WithAbilities, battles, ability);
                        Console.WriteLine($"{$"only {ability.Name}",-34}{2 * numbers.Length,8}{string.Empty,11}{numbers.Average(number => points[1][number]),11:F1}{numbers.Average(number => with[number]),11:F1}");
                    }
                }

                void PrintRow(string name, Predicate<(UnitDef? Champion, FaithDef? Faith)> isMeant)
                {
                    int[] numbers = [.. Enumerable.Range(0, leaders.Length).Where(number => isMeant(leaders[number]))];
                    Console.WriteLine($"{name,-34}{2 * numbers.Length,8}{string.Concat(points.Select(won => $"{numbers.Average(number => won[number]),11:F1}"))}");
                }
            }
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    /// <summary>What the first army wins in each two battles with the sides swapped, in percent.</summary>
    private double[] Play(Muster.Entry ours, Muster.Entry theirs, Muster.Size size, Champions champions, int battles, AbilityDef? only = null)
    {
        double[] won = new double[battles / 2];
        Parallel.For(0, won.Length, Threads, number =>
        {
            foreach (int side in (int[])[Battle.Attacker, Battle.Defender])
            {
                Battle battle = _muster.Begin(ours, theirs, side, size, champions, number, only);
                BattleAi.PlayOut(battle);
                won[number] += battle.HasLost(1 - side) ? 50 : battle.HasLost(side) ? 0 : 25;
            }
        });
        return won;
    }
}
