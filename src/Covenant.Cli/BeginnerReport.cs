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
    private const int UsualLastTurn = 60;

    private const string Until = "until=";

    private const string From = "from=";

    private const string Wild = "wild=";

    private const string NoDeeds = "deeds=off";

    private const string NoLooks = "scrying=off";

    internal const string Never = "never=";

    private const string First = "first=";

    private const string Memory = "memory=";

    private const string Knows = "knows=";

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    internal static readonly Beginner.Habits[] Kinds = [new("careful", Wild: 50, Places: 60, Armies: 60), Beginner.Bold, Beginner.AtHome];

    /// <param name="Winner">Null while nobody has won by the last turn.</param>
    /// <param name="FirstAttack">The first turn on which the computer attacked the beginner, or null.</param>
    private sealed record Result(int? Winner, int End, int? FirstAttack, IReadOnlyList<WarRecord.Clash> Clashes, WarRecord.Defeat[] Defeats, GrowthRecord Growth, VisitorRecord Visitors);

    /// <param name="options">
    /// For every row what differs from the fair level, like "income=7000,home=4000,rivalOdds=14000" or other numbers of the computer. Without any, it
    /// is every level. "from=1000" is no row, but begins with that world, to try a number in worlds in which nobody has chosen it.
    /// "wild=62" is none either: everybody attacks creatures and free places up to that share of their own strength, in percent.
    /// With "deeds=off" nobody steals or damages anything in any row, and with "scrying=off" the beginner never looks at the land through
    /// magic. "never=base:tavern" is what the beginner builds in none of them, and "first=base:tavern" what they build before anything else,
    /// whatever it costs. With "memory=3" travellers only tell in a tavern of what they saw in the last three turns, and with 0 of the same day
    /// alone. With "knows=1" the beginner knows in every turn where the capital of the rival is and who defends it, as if somebody of theirs
    /// always looked there. With "knows=60" they only hear of it on the first turn. "until=90" plays every game up to that turn.
    /// </param>
    public void Print(IReadOnlyList<string> options)
    {
        ulong first = options.FirstOrDefault(IsFrom) is { } from ? ulong.Parse(from[From.Length..]) : 0;
        int lastTurn = options.FirstOrDefault(IsUntil) is { } until ? int.Parse(until[Until.Length..]) : UsualLastTurn;
        int? wild = options.FirstOrDefault(IsWild) is { } share ? int.Parse(share[Wild.Length..]) : null;
        string[] changes = [.. options.Where(option => !IsFrom(option) && !IsWild(option) && !IsNever(option) && !IsFirst(option) && !IsMemory(option) && !IsKnown(option) && !IsUntil(option) && option is not (NoDeeds or NoLooks))];
        string? never = options.FirstOrDefault(IsNever)?[Never.Length..];
        string? early = options.FirstOrDefault(IsFirst)?[First.Length..];
        int? memory = options.FirstOrDefault(IsMemory) is { } days ? int.Parse(days[Memory.Length..]) : null;
        int? knows = options.FirstOrDefault(IsKnown) is { } turns ? int.Parse(turns[Knows.Length..]) : null;
        bool hasDeeds = !options.Contains(NoDeeds);
        Stopwatch watch = Stopwatch.StartNew();
        Console.WriteLine($"{games} random worlds for every row, from number {first} on, up to turn {lastTurn}. Somebody who plays by simple rules and lets captains lead, against one computer player.");
        Console.WriteLine("Attacks in force are those of armies worth 1000 or more. A great defeat costs a leading army worth 1200 or more at least half of it in one turn, with ten turns left in the game.");
        Console.WriteLine("Single squads are battles between the two in which one squad attacked alone, or was attacked alone outside of any place.");
        Console.WriteLine($"Below each row is what both have when turns {string.Join(", ", GrowthRecord.Turns)} begin, and the turn of their first village (tenth, middle and nine tenths of the games).");
        (string Name, GameContent Content, DifficultyDef Level)[] rows = changes.Length == 0
            ? [.. content.Rules.Difficulties.Select(level => (level.Name, content, level))]
            : [.. changes.Select(Changed)];
        foreach (Beginner.Habits habits in Kinds.Select(kind => (kind.StaysHome ? kind : kind with { Wild = wild ?? kind.Wild }) with { Never = never, First = early, Scries = !options.Contains(NoLooks) }))
        {
            Console.WriteLine();
            Console.WriteLine(habits.StaysHome ? $"{habits.Name}: never leaves its capital, and builds what gives that more guards first"
                : $"{habits.Name}: attacks creatures and free places up to {habits.Wild}% as strong as its army, places of rivals up to {habits.Places}%, and armies up to {habits.Armies}%");
            Console.WriteLine($"{"level",-46}{"won",5}{"lost",6}{"open",6}{"ends on turn",14}{"first attack",14}{"attacks",9}{"in force",10}{"battles",9}{"single squads",15}{"defeats",9}{"came back",11}{"army before, ten turns later",30}");
            foreach ((string name, GameContent rules, DifficultyDef level) in rows)
            {
                Result[] results = new Result[games];
                Parallel.For(0, games, Threads, game => results[game] = Play(hasDeeds ? rules : rules with { Rules = rules.Rules with { Deeds = null } }, level, habits, first + (ulong)game, memory, knows, lastTurn));
                Print(name, results);
            }
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");

        static bool IsUntil(string option) => option.StartsWith(Until, StringComparison.Ordinal);

        static bool IsFrom(string option) => option.StartsWith(From, StringComparison.Ordinal);

        static bool IsWild(string option) => option.StartsWith(Wild, StringComparison.Ordinal);

        static bool IsNever(string option) => option.StartsWith(Never, StringComparison.Ordinal);

        static bool IsFirst(string option) => option.StartsWith(First, StringComparison.Ordinal);

        static bool IsMemory(string option) => option.StartsWith(Memory, StringComparison.Ordinal);

        static bool IsKnown(string option) => option.StartsWith(Knows, StringComparison.Ordinal);
    }

    private static void Print(string name, Result[] results)
    {
        WarRecord.Clash[] attacks = [.. results.SelectMany(result => result.Clashes.Where(clash => clash.Attacker != 0))];
        WarRecord.Defeat[] defeats = [.. results.SelectMany(result => result.Defeats.Where(defeat => defeat.Player != 0))];
        double games = results.Length;
        Console.WriteLine($"{name,-46}{results.Count(result => result.Winner == 0),5}{results.Count(result => result.Winner == 1),6}{results.Count(result => result.Winner is null),6}"
            + $"{Middle(results.Select(result => result.End)),14}{Middle(results.Select(result => result.FirstAttack).OfType<int>()),14}{attacks.Length / games,9:F1}{attacks.Count(clash => clash.IsInForce) / games,10:F1}"
            + $"{results.Sum(result => result.Clashes.Count) / games,9:F1}{results.Sum(result => result.Clashes.Count(clash => clash.IsAlone)) / games,15:F1}"
            + $"{defeats.Length,9}{defeats.Count(defeat => defeat.HasReturned),11}"
            + (defeats.Length == 0 ? string.Empty : $"{$"{defeats.Average(defeat => defeat.Before):F0}, {defeats.Average(defeat => defeat.Later):F0}",30}"));
        GrowthRecord[] growth = [.. results.Select(result => result.Growth)];
        Console.WriteLine($"    beginner {GrowthRecord.Sum(growth, player: 0)}");
        Console.WriteLine($"    computer {GrowthRecord.Sum(growth, player: 1)}");
        Console.WriteLine($"    beginner {VisitorRecord.Sum([.. results.Select(result => result.Visitors)])}");
    }

    private static string Middle(IEnumerable<int> values)
    {
        int[] sorted = [.. values.Order()];
        return sorted.Length == 0 ? "-" : $"{sorted[sorted.Length / 10]}, {sorted[sorted.Length / 2]}, {sorted[sorted.Length * 9 / 10]}";
    }

    /// <summary>The campaign of a game, before anybody has done anything. Every people that is ready plays a part, against anybody.</summary>
    internal static Campaign Begin(GameContent content, DifficultyDef level, ulong game)
    {
        IReadOnlyList<FactionDef> ready = content.ReadyMadeFactions();
        IReadOnlyList<FactionDef> factions = Factions.ForGame(content, [FactionWish.For(content, ready[(int)game % ready.Count]), FactionWish.Any], ready, game);
        return MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(players: 2), factions), game).StartCampaign(content, game, humanStart: 0, level);
    }

    private static Result Play(GameContent content, DifficultyDef level, Beginner.Habits habits, ulong game, int? memory, int? knows, int lastTurn)
    {
        Campaign campaign = Begin(content, level, game);
        CampaignState state = campaign.State;
        WarRecord war = new(content, state.Players.Count);
        GrowthRecord growth = new(campaign);
        VisitorRecord visitors = new(campaign);
        Beginner beginner = new(campaign, player: 0, habits, Resolve) { Hired = price => visitors.Hire(campaign.State.Turn, price) };
        Site capital = state.Sites.First(site => site.Owner == 1);
        int told = 0;
        while (state.Winner is null && state.Turn <= lastTurn)
        {
            war.Watch(campaign);
            growth.Watch(campaign);
            if (knows is { } every && campaign.IsHumanTurn && (told == 0 || state.Turn >= told + every) && capital.Owner == 1)
            {
                // By the same road as from travellers, so whoever hides there stays hidden.
                told = state.Turn;
                campaign.Hear(player: 0, new SeenSite(state.Turn, capital.AsSeen()), campaign.ArmyAt(capital.Position) is { Owner: 1 } army && !campaign.Hides(army.Squads) ? army : null);
            }

            visitors.Watch(campaign, memory);
            if (campaign.IsHumanAttacked)
            {
                Resolve();
            }
            else if (campaign.IsHumanTurn)
            {
                beginner.PlayTurn();
                visitors.Watch(campaign, beginner.Events);
                beginner.Events.Clear();
            }
            else
            {
                visitors.Watch(campaign, CampaignAi.Step(campaign));
            }
        }

        return new Result(
            state.Winner, state.Turn, war.Clashes.FirstOrDefault(clash => clash.Attacker != 0)?.Turn, war.Clashes, [.. war.Defeats()], growth, visitors);

        void Resolve()
        {
            war.Watch(campaign);
            campaign.Execute(new FightAutomatically());
        }
    }

    /// <summary>"income" is that of the level. All other numbers are those of the computer.</summary>
    private (string Name, GameContent Content, DifficultyDef Level) Changed(string change)
    {
        const string Income = "income=";
        const string Home = "home=";
        string[] parts = change.Split(',');
        string? income = Array.Find(parts, part => part.StartsWith(Income, StringComparison.Ordinal));
        string? home = Array.Find(parts, part => part.StartsWith(Home, StringComparison.Ordinal));
        string others = string.Join(',', parts.Where(part => part != income && part != home));
        return (change, others.Length == 0 ? content : Changes.Apply(content, others), new DifficultyDef(
            change, change, income is null ? FixedMath.Whole : int.Parse(income[Income.Length..]), Home: home is null ? null : int.Parse(home[Home.Length..])));
    }
}
