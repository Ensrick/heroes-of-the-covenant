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

    /// <summary>Every row is measured this many times, in turn with the others, and the fastest one counts. Whatever else the computer does only makes it slower.</summary>
    private const int Rounds = 5;

    private readonly Muster _muster = new(content, troops);

    /// <param name="Size">Squads on each side.</param>
    /// <param name="Pair">Two letters of <see cref="Muster"/>, or null for any troops.</param>
    /// <param name="Change">What is different about the captains, see <see cref="CaptainReport.Drawn"/>.</param>
    private readonly record struct Row(int Size, string? Pair, string? Change);

    /// <param name="Ahead">How many battles a forecast plays.</param>
    private sealed record Sample(int People, long Ticks, TimeSpan All, TimeSpan LongestBattle, TimeSpan Thinking, TimeSpan LongestStep, TimeSpan Forecast, int Ahead, ulong Ending);

    /// <param name="options">
    /// What is different about other captains whose time it takes as well, see <see cref="CaptainReport.Drawn"/>, and two letters of <see cref="Muster"/>
    /// for armies that somebody would think of instead of any troops.
    /// </param>
    public void Print(IReadOnlyList<int> sizes, IReadOnlyList<string> options)
    {
        Console.WriteLine($"{Battles} battles for every row, between two armies of so many squads, on one thread. Both are led by captains. The fastest of {Rounds} times, which the rows took in turn.");
        Console.WriteLine($"The game makes {Battle.TicksPerSecond} steps of a battle in a second. So the longest step says how long the picture stands still at worst.");
        Console.WriteLine("The captains think twice a second, and their part of a step is the average, too.");
        Console.WriteLine("The ending is a fingerprint of all battles of the row. A change that only makes them faster leaves it as it is.");
        Console.WriteLine($"{"squads",6}{"people",8}{"lasts",8}{"a battle",11}{"longest",10}{"a step",11}{"captains",11}{"longest",10}{"a forecast",12}{"of battles",12}{"ending",19}");
        string?[] pairs = [.. options.Where(option => !option.Contains('=')).DefaultIfEmpty(null)];
        string?[] changes = [null, .. options.Where(option => option.Contains('='))];
        Row[] rows = [.. from size in sizes from pair in pairs from change in changes select new Row(size, pair, change)];

        // The first battles also pay for the start of the program.
        Array.ForEach(rows, row => Measure(row with { Size = 6 }));
        Sample[][] rounds = [.. Enumerable.Range(0, Rounds).Select(_ => rows.Select(Measure).ToArray())];
        foreach ((int number, Row row) in rows.Index())
        {
            Sample[] samples = [.. rounds.Select(round => round[number])];
            Sample one = samples[0];
            double all = samples.Min(sample => sample.All).TotalMilliseconds;
            Console.WriteLine($"{row.Size,6}{one.People / Battles,8}{one.Ticks / Battles / Battle.TicksPerSecond,6} s{all / Battles,8:F0} ms{samples.Min(sample => sample.LongestBattle).TotalMilliseconds,7:F0} ms{all / one.Ticks,8:F3} ms"
                + $"{samples.Min(sample => sample.Thinking).TotalMilliseconds / one.Ticks,8:F3} ms{samples.Min(sample => sample.LongestStep).TotalMilliseconds,7:F1} ms{samples.Min(sample => sample.Forecast).TotalSeconds,10:F2} s{one.Ahead,12}{one.Ending,19:x16}"
                + $"  {row.Pair}{(row.Change is null ? string.Empty : $" with {row.Change}")}".TrimEnd());
        }
    }

    private Sample Measure(Row row)
    {
        List<TimeSpan> battles = [];
        TimeSpan longestStep = TimeSpan.Zero;
        TimeSpan thinking = TimeSpan.Zero;
        TimeSpan forecast = TimeSpan.Zero;
        long ticks = 0;
        int people = 0;
        int ahead = Forecast.BattlesFor(2 * row.Size);
        StateHash endings = new();
        for (int number = 0; number < Battles; number++)
        {
            Rng rng = Rng.ForPurpose(7, "armies", (row.Size * 1000) + number);
            Encounter encounter = new(content.Rules, Draw(row.Size, rng, row.Pair?[0]), Draw(row.Size, rng, row.Pair?[1]));
            Battle battle = encounter.Begin(seed: 3, number);
            people += battle.Figures.Count;
            BattleAi[] captains = CaptainsOf(battle, row.Change);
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

            // One forecast says enough, because it is many battles. It is the same as Encounter.Foresee, but with these captains.
            if (number == 0)
            {
                watch.Restart();
                for (int played = 0; played < ahead; played++)
                {
                    Battle one = encounter.Begin(seed: 4, played);
                    BattleAi[] both = CaptainsOf(one, row.Change);
                    Flanking.PlayOut(one, both[Battle.Attacker], both[Battle.Defender]);
                }

                forecast = watch.Elapsed;
            }
        }

        return new Sample(people, ticks, battles.Aggregate((sum, time) => sum + time), battles.Max(), thinking, longestStep, forecast, ahead, endings.Value);
    }

    private static BattleAi[] CaptainsOf(Battle battle, string? change) => [CaptainReport.Drawn(battle, Battle.Attacker, change), CaptainReport.Drawn(battle, Battle.Defender, change)];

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
