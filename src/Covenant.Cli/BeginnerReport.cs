using System.Diagnostics;
using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>
/// How a <see cref="Beginner"/> does against one computer player in random worlds, on every level of difficulty. It also says
/// how often the computer attacks, whether it comes back after a great defeat, and how many battles are about a single squad.
/// </summary>
internal sealed class BeginnerReport(GameContent content, int games)
{
    private const int LastTurn = 60;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    private static readonly Beginner.Habits[] Kinds = [new("careful", Wild: 50, Places: 60, Armies: 60), new("bold", Wild: 62, Places: 88, Armies: 95)];

    /// <param name="Winner">Null while nobody has won by the last turn.</param>
    /// <param name="FirstAttack">The first turn on which the computer attacked the beginner, or null.</param>
    private sealed record Result(int? Winner, int End, int? FirstAttack, IReadOnlyList<Chronicle.Clash> Clashes, Chronicle.Defeat[] Defeats);

    /// <param name="changes">For every row what differs from the normal level, like "income=7000,rivalOdds=14000" or numbers of the computer. Without any, it is every level.</param>
    public void Print(IReadOnlyList<string> changes)
    {
        Stopwatch watch = Stopwatch.StartNew();
        Console.WriteLine($"{games} random worlds for every row, up to turn {LastTurn}. Somebody who plays by simple rules and lets captains lead, against one computer player.");
        Console.WriteLine("Attacks in force are those of armies worth 1000 or more. A great defeat costs a leading army worth 1200 or more at least half of it in one turn, with ten turns left in the game.");
        Console.WriteLine("Single squads are battles between the two in which one squad attacked alone, or was attacked alone outside of any place.");
        (string Name, GameContent Content, DifficultyDef Level)[] rows = changes.Count == 0
            ? [.. content.Rules.Difficulties.Select(level => (level.Name, content, level))]
            : [.. changes.Select(Changed)];
        foreach (Beginner.Habits habits in Kinds)
        {
            Console.WriteLine();
            Console.WriteLine($"{habits.Name}: attacks creatures and free places up to {habits.Wild}% as strong as its army, places of rivals up to {habits.Places}%, and armies up to {habits.Armies}%");
            Console.WriteLine($"{"level",-46}{"won",5}{"lost",6}{"open",6}{"ends on turn",14}{"first attack",14}{"attacks",9}{"in force",10}{"battles",9}{"single squads",15}{"defeats",9}{"came back",11}{"army before, ten turns later",30}");
            foreach ((string name, GameContent rules, DifficultyDef level) in rows)
            {
                Result[] results = new Result[games];
                Parallel.For(0, games, Threads, game => results[game] = Play(rules, level, habits, (ulong)game));
                Print(name, results);
            }
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    private static void Print(string name, Result[] results)
    {
        Chronicle.Clash[] attacks = [.. results.SelectMany(result => result.Clashes.Where(clash => clash.Attacker != 0))];
        Chronicle.Defeat[] defeats = [.. results.SelectMany(result => result.Defeats.Where(defeat => defeat.Player != 0))];
        double games = results.Length;
        Console.WriteLine($"{name,-46}{results.Count(result => result.Winner == 0),5}{results.Count(result => result.Winner == 1),6}{results.Count(result => result.Winner is null),6}"
            + $"{Middle(results.Select(result => result.End)),14}{Middle(results.Select(result => result.FirstAttack).OfType<int>()),14}{attacks.Length / games,9:F1}{attacks.Count(clash => clash.IsInForce) / games,10:F1}"
            + $"{results.Sum(result => result.Clashes.Count) / games,9:F1}{results.Sum(result => result.Clashes.Count(clash => clash.IsAlone)) / games,15:F1}"
            + $"{defeats.Length,9}{defeats.Count(defeat => defeat.HasReturned),11}"
            + (defeats.Length == 0 ? string.Empty : $"{$"{defeats.Average(defeat => defeat.Before):F0}, {defeats.Average(defeat => defeat.Later):F0}",30}"));
    }

    private static string Middle(IEnumerable<int> values)
    {
        int[] sorted = [.. values.Order()];
        return sorted.Length == 0 ? "-" : $"{sorted[sorted.Length / 10]}, {sorted[sorted.Length / 2]}, {sorted[sorted.Length * 9 / 10]}";
    }

    private static Result Play(GameContent content, DifficultyDef level, Beginner.Habits habits, ulong game)
    {
        // Every people that is ready plays a part, against anybody.
        IReadOnlyList<FactionDef> ready = content.ReadyMadeFactions();
        IReadOnlyList<FactionDef> factions = Factions.ForGame(content, [FactionWish.For(content, ready[(int)game % ready.Count]), FactionWish.Any], ready, game);
        Campaign campaign = MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(players: 2), factions), game).StartCampaign(content, game, humanStart: 0, level);
        CampaignState state = campaign.State;
        Chronicle chronicle = new(content, state.Players.Count);
        Beginner beginner = new(campaign, player: 0, habits, Resolve);
        while (state.Winner is null && state.Turn <= LastTurn)
        {
            chronicle.Watch(campaign);
            if (campaign.IsHumanAttacked)
            {
                Resolve();
            }
            else if (campaign.IsHumanTurn)
            {
                beginner.PlayTurn();
            }
            else
            {
                CampaignAi.Step(campaign);
            }
        }

        return new Result(
            state.Winner, state.Turn, chronicle.Clashes.FirstOrDefault(clash => clash.Attacker != 0)?.Turn, chronicle.Clashes, [.. chronicle.Defeats()]);

        void Resolve()
        {
            chronicle.Watch(campaign);
            campaign.Execute(new FightAutomatically());
        }
    }

    /// <summary>"income" is that of the level. All other numbers are those of the computer.</summary>
    private (string Name, GameContent Content, DifficultyDef Level) Changed(string change)
    {
        const string Income = "income=";
        string[] parts = change.Split(',');
        string? income = Array.Find(parts, part => part.StartsWith(Income, StringComparison.Ordinal));
        string others = string.Join(',', parts.Where(part => part != income));
        return (change, others.Length == 0 ? content : Changes.Apply(content, others), new DifficultyDef(change, change, income is null ? FixedMath.Whole : int.Parse(income[Income.Length..])));
    }
}
