using System.Diagnostics;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>
/// Finds out how large armies can become before a battle, a forecast or the picture of a battle takes too long. Everything runs on
/// a single thread. The game plays battles ahead in the background, but it moves the battle on the screen between two frames.
/// </summary>
internal sealed class ArmyReport(GameContent content, IReadOnlyList<UnitDef> troops)
{
    private const int Battles = 4;

    private readonly Muster _muster = new(content, troops);

    /// <param name="options">
    /// What is different about other captains whose time it takes as well, see <see cref="CaptainReport.Drawn"/>, and two letters of <see cref="Muster"/>
    /// for armies that somebody would think of instead of any troops.
    /// </param>
    public void Print(IReadOnlyList<int> sizes, IReadOnlyList<string> options)
    {
        Console.WriteLine($"{Battles} battles for every row, between two armies of so many squads, on one thread. Both are led by captains.");
        Console.WriteLine($"The game makes {Battle.TicksPerSecond} steps of a battle in a second. So the longest step says how long the picture stands still at worst.");
        Console.WriteLine("The captains think twice a second, and their part of a step is the average, too.");
        Console.WriteLine("The ending is a fingerprint of all battles of the row. A change that only makes them faster leaves it as it is.");
        Console.WriteLine($"{"squads",6}{"people",8}{"lasts",8}{"a battle",11}{"longest",10}{"a step",10}{"captains",10}{"longest",10}{"a forecast",12}{"of battles",12}{"ending",19}");

        // The first battles also pay for the start of the program.
        Measure(2, null, null);
        foreach (int size in sizes)
        {
            foreach (string? pair in options.Where(option => !option.Contains('=')).DefaultIfEmpty(null))
            {
                Console.WriteLine($"{Measure(size, pair, null)}{(pair is null ? string.Empty : $"  {pair}")}");
                foreach (string other in options.Where(option => option.Contains('=')))
                {
                    Console.WriteLine($"{Measure(size, pair, other)}  {pair} with {other}");
                }
            }
        }
    }

    private string Measure(int size, string? pair, string? change)
    {
        List<TimeSpan> battles = [];
        TimeSpan longestStep = TimeSpan.Zero;
        TimeSpan thinking = TimeSpan.Zero;
        TimeSpan forecasts = TimeSpan.Zero;
        long ticks = 0;
        int people = 0;
        int ahead = 0;
        StateHash endings = new();
        for (int number = 0; number < Battles; number++)
        {
            Rng rng = Rng.ForPurpose(7, "armies", (size * 1000) + number);
            Encounter encounter = new(content.Rules, Draw(size, rng, pair?[0]), Draw(size, rng, pair?[1]));
            Battle battle = encounter.Begin(seed: 3, number);
            people += battle.Figures.Count;
            BattleAi[] captains = [CaptainReport.Drawn(battle, Battle.Attacker, change), CaptainReport.Drawn(battle, Battle.Defender, change)];
            Stopwatch watch = Stopwatch.StartNew();
            while (!battle.IsOver)
            {
                TimeSpan begun = watch.Elapsed;
                Array.ForEach(captains, captain => captain.Act(battle));
                thinking += watch.Elapsed - begun;
                battle.Step();
                longestStep = watch.Elapsed - begun > longestStep ? watch.Elapsed - begun : longestStep;
            }

            battles.Add(watch.Elapsed);
            ticks += battle.Tick;
            endings.Add(unchecked((long)battle.Hash()));

            // One forecast says enough, because it is many battles.
            if (number == 0)
            {
                watch.Restart();
                ahead = encounter.Foresee(Battle.Attacker, lord: null, seed: 4, Forecast.BattlesFor(2 * size)).Battles;
                forecasts = watch.Elapsed;
            }
        }

        double step = battles.Sum(time => time.TotalMilliseconds) / ticks;
        return $"{size,6}{people / Battles,8}{ticks / Battles / Battle.TicksPerSecond,6} s{battles.Average(time => time.TotalMilliseconds),8:F0} ms{battles.Max().TotalMilliseconds,7:F0} ms{step,7:F2} ms"
            + $"{thinking.TotalMilliseconds / ticks,7:F2} ms{longestStep.TotalMilliseconds,7:F1} ms{forecasts.TotalSeconds,10:F1} s{ahead,12}{endings.Value,19:x16}";
    }

    /// <summary>One champion with all that they can do for every ten squads, and any troops. With a letter it is that army of the table, without a champion.</summary>
    private SquadSetup[] Draw(int size, Rng rng, char? letter)
    {
        if (letter is { } army)
        {
            return [.. Duels.Setups([.. _muster.Armies[army - Muster.LetterOf(0)].Draw(_muster.GoldFor(new Muster.Size(string.Empty, size, null)), rng)], [])];
        }

        UnitDef[] champions = [.. content.Units.Values.Where(unit => unit.Role == UnitRole.Champion).OrderBy(unit => unit.Id, StringComparer.Ordinal)];
        FaithDef[] faiths = [.. content.Faiths.Values.Where(faith => content.SpellsOf(faith.Id).Count > 0).OrderBy(faith => faith.Id, StringComparer.Ordinal)];
        return
        [
            .. Duels.Setups(
                [.. Enumerable.Range(0, size).Select(number => number % 10 == 0 ? champions[rng.Next(champions.Length)] : troops[rng.Next(troops.Count)])],
                [.. content.SpellsOf(faiths[rng.Next(faiths.Length)].Id).Where(spell => spell.Building is null)])
                .Select(squad => squad with { Abilities = content.AbilitiesOf(squad.Unit) }),
        ];
    }
}
