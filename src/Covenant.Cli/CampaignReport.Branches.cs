using Covenant.Core.Definitions;

namespace Covenant.Cli;

internal sealed partial class CampaignReport
{
    /// <summary>
    /// How the players do who have chosen each branch. A line is about all of them in all games, so two who have chosen the same meet
    /// each other in some, and about half of the decided games is what an equal choice wins. The last two numbers are the squads that each
    /// of them has recruited from the own branch, and how many of 100 have recruited any.
    /// </summary>
    private void PrintBranches(Result[] results)
    {
        (string? Chosen, bool HasWon, bool IsOpen, int Squads)[] players = [.. results.SelectMany(result => result.Chosen
            .Select((chosen, player) => (chosen, result.Winner == player, result.Winner is null, result.FromChosen[player])))];
        Console.WriteLine($"  {"chosen branch",-22}{"players",8}{"won",6}{"lost",6}{"open",6}{"of 100 decided",16}{"all others",12}{"squads from it",16}{"any, of 100",13}");
        foreach (IGrouping<string?, (string? Chosen, bool HasWon, bool IsOpen, int Squads)> branch in players.GroupBy(player => player.Chosen).OrderBy(branch => branch.Key, StringComparer.Ordinal))
        {
            Console.WriteLine($"  {(branch.Key is { } id ? _content.Buildings[id].Name : "none, all of them"),-22}{branch.Count(),8}{branch.Count(player => player.HasWon),6}"
                + $"{branch.Count(player => !player.HasWon && !player.IsOpen),6}{branch.Count(player => player.IsOpen),6}{Share([.. branch]),16}{Share([.. players.Where(player => player.Chosen != branch.Key)]),12}"
                + $"{(branch.Key is null ? "-" : $"{branch.Average(player => player.Squads):F2}"),16}"
                + $"{(branch.Key is null ? "-" : $"{100.0 * branch.Count(player => player.Squads > 0) / branch.Count():F0}"),13}");
        }

        PrintSecondBranches(results);

        static string Share((string? Chosen, bool HasWon, bool IsOpen, int Squads)[] some) =>
            some.Count(player => !player.IsOpen) is > 0 and int decided ? $"{100.0 * some.Count(player => player.HasWon) / decided:F0}" : "-";
    }

    /// <summary>
    /// In how many branches the players have built something that brings new troops, and when the first and the second one had anything.
    /// Whoever goes for what two guilds have together wants two branches, and everybody else one. "Not chosen" are those who have built in any other.
    /// </summary>
    private static void PrintSecondBranches(Result[] results)
    {
        (IReadOnlyList<string>? Focus, Dictionary<string, int> Begun)[] players = [.. results.SelectMany(result => result.Focus.Zip(result.Begun))];
        Console.WriteLine($"  {"branches they want",-22}{"players",8}{"built in none",15}{"in one",8}{"in two",8}{"in more",9}{"not chosen",12}{"first on turn",16}{"second on turn",16}");
        foreach (IGrouping<int, (IReadOnlyList<string>? Focus, Dictionary<string, int> Begun)> group in players.GroupBy(player => player.Focus?.Count ?? 0).OrderBy(group => group.Key))
        {
            int[][] turns = [.. group.Select(player => player.Begun.Values.Order().ToArray())];
            Console.WriteLine($"  {(group.Key == 0 ? "all" : group.Key),-22}{group.Count(),8}{turns.Count(some => some.Length == 0),15}{turns.Count(some => some.Length == 1),8}{turns.Count(some => some.Length == 2),8}{turns.Count(some => some.Length > 2),9}"
                + $"{(group.Key == 0 ? "-" : $"{group.Count(player => player.Begun.Keys.Except(player.Focus!).Any())}"),12}"
                + $"{Spread(turns.Where(some => some.Length > 0).Select(some => some[0]), ""),16}{Spread(turns.Where(some => some.Length > 1).Select(some => some[1]), ""),16}");
        }
    }
}
