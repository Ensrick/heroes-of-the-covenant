using System.Diagnostics;
using Covenant.Content;
using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <summary>
/// Lets two peoples of one's choice play against each other, or everybody once. Everything that it counts comes from
/// <see cref="Match"/> and <see cref="EveryPeople"/>.
/// </summary>
internal static class MatchReport
{
    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    /// <param name="games">An odd number becomes the next even one, because every world is played twice.</param>
    /// <param name="first">The number of the first world. So a long report can be played in parts, whose games add up.</param>
    public static void Print(GameContent content, int games, string one, string other, ulong first)
    {
        Stopwatch watch = Stopwatch.StartNew();
        Match match = new(content, one, other);
        int worlds = Math.Max(1, (games + 1) / 2);
        Console.WriteLine($"{2 * worlds} games in {worlds} random worlds, from number {first} on, up to turn {Match.LastTurn}. Both are led by the computer. They meet twice in every world, with the same dice and with swapped places.");
        Console.WriteLine($"A: {match.Peoples[0].Name}, \"{one}\"");
        Console.WriteLine($"B: {match.Peoples[1].Name}, \"{other}\"");
        Match.Game[] played = new Match.Game[2 * worlds];
        Parallel.For(0, played.Length, Threads, game => played[game] = match.Play(first + (ulong)(game / 2), isSwapped: game % 2 == 1));

        Console.WriteLine();
        Console.WriteLine($"{"ends on turn",-14}{"games",7}{"A wins",8}{"B wins",8}   share of A");
        foreach (Match.Row row in Match.Split(played))
        {
            Print($"{row.From} to {row.To}", row);
        }

        Match.Row sum = Match.Sum(played);
        Print("all of these", sum);
        Console.WriteLine($"{"open",-14}{played.Count(game => game.IsWon is null),7}");
        Console.WriteLine();
        int[] ends = [.. played.Select(game => game.End).Order()];
        Console.WriteLine($"Half of all games end by turn {ends[(ends.Length - 1) / 2]}. Whoever moves first wins {played.Count(game => game.IsWonByFirst)} and loses {played.Count(game => game.IsWon is not null && !game.IsWonByFirst)}.");
        Console.WriteLine("The share is that of the games that somebody won. In 19 of 20 cases the true one is no farther from it than the number behind it says.");
        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");

        static void Print(string title, Match.Row row) =>
            Console.WriteLine($"{title,-14}{row.Won + row.Lost,7}{row.Won,8}{row.Lost,8}   {(row.Share is { } share ? $"{share:F1}% +- {row.Margin:F1}" : "-")}");
    }

    /// <param name="words">Only games in which somebody plays whose line has one of these words. Without any it is all of them.</param>
    /// <returns>Everything that is wrong.</returns>
    public static IReadOnlyList<string> PrintEverybody(GameContent content, IReadOnlyList<string> words)
    {
        Stopwatch watch = Stopwatch.StartNew();
        (IReadOnlyList<FactionWish> Peoples, ulong World)[] pairs =
        [
            .. EveryPeople.PairsOf(content).Select((peoples, number) => (peoples, (ulong)number))
                .Where(pair => words.Count == 0 || pair.peoples.Any(people => words.Any(word => people.ToString().Contains(word, StringComparison.OrdinalIgnoreCase)))),
        ];
        Console.WriteLine($"Every faith in every culture once, each against the next one, in random worlds and led by the computer. After turn {EveryPeople.SavedAfter} the game is saved and loaded. Then both go on to turn {EveryPeople.LastTurn}, and have to be the same after every turn. Whoever wins before that plays again in another world.");
        Console.WriteLine("\"Recruits\" are the squads of each race that they picked, in that order. \"Others\" are creatures, champions and the people of captured towns. None of this says who is stronger.");
        EveryPeople.Game[] games = new EveryPeople.Game[pairs.Length];
        Parallel.For(0, pairs.Length, Threads, number => games[number] = EveryPeople.Play(content, pairs[number].Peoples, pairs[number].World));

        int width = pairs.SelectMany(pair => pair.Peoples).Select(people => people.ToString().Length).DefaultIfEmpty().Max() + 2;
        Console.WriteLine($"{"world",5}  {"people".PadRight(width)}{"turns",5}{"",-6}{"recruits",10}{"others",8}{"battles",9}");
        foreach (EveryPeople.Game game in games)
        {
            foreach (EveryPeople.Part part in game.Parts)
            {
                string end = part.HasWon switch { true => " won", false => " lost", null => string.Empty };
                Console.WriteLine($"{game.World,5}  {part.People.ToString().PadRight(width)}{part.Turns,5}{end,-6}{string.Join(' ', part.Recruits.Select(race => race.Squads)),10}{part.Others,8}{part.Battles,9}");
            }
        }

        Console.WriteLine();
        foreach (IGrouping<string, EveryPeople.Part> race in games.SelectMany(game => game.Parts).SelectMany(part => part.Recruits.Select(race => (race.Race, part))).GroupBy(pick => pick.Race, pick => pick.part).OrderBy(race => race.Key, StringComparer.Ordinal))
        {
            Console.WriteLine($"{race.Key}: leads {race.Count(part => part.People.Races[0] == race.Key)} peoples, picked by {race.Count()}, who recruited {race.Sum(part => part.Recruits.Single(pick => pick.Race == race.Key).Squads)} squads of it.");
        }

        // A few games are too few to say that nobody ever recruits somebody.
        string[] problems = [.. games.SelectMany(game => game.Problems), .. words.Count == 0 ? EveryPeople.CheckRaces(games) : []];
        Console.WriteLine($"{games.Length} games in {watch.Elapsed.TotalSeconds:F0} s. {(problems.Length == 0 ? "Nothing is wrong." : "Something is wrong.")}");
        return problems;
    }
}
