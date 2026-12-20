using System.Diagnostics;
using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <summary>Plays many whole campaigns without a human and sums up how the computer does in them.</summary>
internal static class CampaignReport
{
    private const int Games = 100;
    private const int LastTurn = 60;

    /// <param name="FirstBattle">Turn of the first battle between two players, or 0.</param>
    /// <param name="Odds">Strength of the attacker on that turn, in percent of the defender's.</param>
    /// <param name="Winner">Null while nobody has won by the last turn.</param>
    private readonly record struct Result(int FirstBattle, int Odds, int? Winner, int Battles);

    public static void Print(string folder)
    {
        GameContent content = ContentLoader.Load(folder);
        Stopwatch watch = Stopwatch.StartNew();
        Console.WriteLine($"{Games} games on every world, up to turn {LastTurn}. \"Idle\" is a player who only ends the turn.");
        Console.WriteLine("Three numbers are the lowest tenth, the middle and the highest tenth of the games.");
        Console.WriteLine($"{"world",-14}{"idle",-8}{"players meet",14}{"on turn",16}{"attacker is",20}{"battles",9}   won by");
        foreach (MapFile map in MapFile.LoadAll(folder, content))
        {
            PrintWorld(content, map.Name, map.Starts, _ => map);
        }

        MapSettings settings = new(64, content.PlayableFactions());
        PrintWorld(content, "Random", MapGenerator.Generate(content, settings, 0).Starts, seed => MapGenerator.Generate(content, settings, seed));
        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    private static void PrintWorld(GameContent content, string name, IReadOnlyList<MapStart> starts, Func<ulong, MapFile> mapOf)
    {
        foreach (int idle in Enumerable.Range(-1, starts.Count + 1))
        {
            Result[] results = new Result[Games];
            Parallel.For(0, Games, new ParallelOptions { MaxDegreeOfParallelism = 4 }, game => results[game] = Play(content, mapOf((ulong)game), (ulong)game, idle));
            Result[] met = [.. results.Where(result => result.FirstBattle > 0)];
            string winners = string.Join(", ", starts.Select((start, player) => $"{start.Faction.Name} {results.Count(result => result.Winner == player)}"));
            Console.WriteLine(
                $"{name,-14}{(idle < 0 ? "nobody" : starts[idle].Faction.Name),-8}{$"{met.Length * 100 / Games}%",14}"
                + $"{Spread(met.Select(result => result.FirstBattle), ""),16}{Spread(met.Select(result => result.Odds), "%"),20}"
                + $"{results.Average(result => result.Battles),9:F1}   {winners}, open {results.Count(result => result.Winner is null)}");
        }
    }

    private static Result Play(GameContent content, MapFile map, ulong seed, int idle)
    {
        Campaign campaign = map.StartCampaign(content, seed, humanStart: null);
        CampaignState state = campaign.State;
        Result result = default;
        while (state.Winner is null && state.Turn <= LastTurn)
        {
            if (state.ActivePlayer == idle)
            {
                campaign.Execute(new EndTurn());
                continue;
            }

            int turn = state.Turn;
            int[] strengths = [.. state.Players.Select((_, owner) => state.Armies.Where(army => army.Owner == owner).Sum(army => campaign.StrengthOf(army.Squads)))];
            BattleResolved? battle = CampaignAi.PlayTurn(campaign).OfType<BattleResolved>().FirstOrDefault(battle => battle.Defender != Player.Nobody);
            if (battle is not null && result.FirstBattle == 0)
            {
                result = result with { FirstBattle = turn, Odds = strengths[battle.Attacker] * 100 / strengths[battle.Defender] };
            }
        }

        return result with { Winner = state.Winner, Battles = state.BattleCount };
    }

    private static string Spread(IEnumerable<int> values, string unit)
    {
        int[] sorted = [.. values.Order()];
        return sorted.Length == 0 ? "-" : $"{sorted[sorted.Length / 10]}, {sorted[sorted.Length / 2]}, {sorted[sorted.Length * 9 / 10]}{unit}";
    }
}
