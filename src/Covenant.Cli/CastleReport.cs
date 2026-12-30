using System.Diagnostics;
using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>What becomes of the castles in random worlds when computers play for everybody: when lords join them, and when they beat marauders.</summary>
internal sealed class CastleReport(GameContent content, int games, int turns)
{
    private const int Step = 10;

    private sealed record Game(IReadOnlyList<(int Joined, int Freed, int Alive)> Days, int AtPeace, int Held, int Players, int? End, double LongestTurn, double AverageTurn);

    public void Print(IReadOnlyList<int> sizes)
    {
        Console.WriteLine($"Castles in {games} random worlds each, played by computers up to turn {turns}. Lords who joined are counted in percent of all castles at peace, and castles taken from marauders in percent of those that they held.");
        foreach (int players in sizes)
        {
            Game[] played = [.. Enumerable.Range(0, games).AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(seed => Play(players, (ulong)seed))];
            Console.WriteLine($"{players} players, {MapSettings.SizeFor(players)} tiles. {played.Count(game => game.End is not null)} of {games} games were over by then. A turn took {played.Average(game => game.AverageTurn):F0} ms, and the longest {played.Max(game => game.LongestTurn):F0} ms.");
            Console.WriteLine($"{"turn",6}{"joined",9}{"freed",9}{"left",7}");
            for (int day = 0; day < turns / Step; day++)
            {
                Game[] open = [.. played.Where(game => game.Days.Count > day)];
                if (open.Length > 0)
                {
                    Console.WriteLine($"{(day + 1) * Step,6}{100.0 * open.Sum(game => game.Days[day].Joined) / open.Sum(game => game.AtPeace),8:F0}%{100.0 * open.Sum(game => game.Days[day].Freed) / Math.Max(1, open.Sum(game => game.Held)),8:F0}%{open.Average(game => game.Days[day].Alive),7:F1}");
                }
            }
        }
    }

    private Game Play(int players, ulong seed)
    {
        Campaign campaign = MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(players), Factions.ForGame(content, players, seed)), seed).StartCampaign(content, seed, humanStart: null);
        Site[] castles = [.. campaign.State.Sites.Where(site => campaign.PlaceOf(site).Kind == PlaceKind.Castle)];
        Site[] peaceful = [.. castles.Where(campaign.IsAtPeace)];
        HashSet<string> joined = [];
        List<(int, int, int)> days = [];
        (double longest, double all, int count) = (0, 0, 0);
        while (campaign.State.Winner is null && campaign.State.Turn <= turns)
        {
            int turn = campaign.State.Turn;
            Stopwatch watch = Stopwatch.StartNew();
            joined.UnionWith(CampaignAi.PlayTurn(campaign).OfType<CastleJoined>().Select(castle => castle.Site));
            (longest, all, count) = (Math.Max(longest, watch.Elapsed.TotalMilliseconds), all + watch.Elapsed.TotalMilliseconds, count + 1);
            if (campaign.State.Turn > turn && turn % Step == 0)
            {
                days.Add((joined.Count, castles.Except(peaceful).Count(castle => castle.Owner != Player.Nobody), campaign.State.Players.Count(player => !player.IsDefeated)));
            }
        }

        return new Game(days, peaceful.Length, castles.Length - peaceful.Length, players, campaign.State.Winner is null ? null : campaign.State.Turn, longest, all / count);
    }
}
