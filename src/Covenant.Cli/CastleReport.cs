using System.Diagnostics;
using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>What becomes of the castles in random worlds when computers play for everybody: when lords join them, when they beat marauders, and how often those raid them.</summary>
internal sealed class CastleReport(GameContent content, int games, int turns)
{
    private const int Step = 10;

    private sealed record Game(IReadOnlyList<(int Joined, int Freed, int Pillaged, int Razed, int Gold, int Rides, int Sieges, int Improved, int Thanks, int Alive)> Days, int AtPeace, int Held, int Players, int? End, double LongestTurn, double AverageTurn);

    public void Print(IReadOnlyList<int> sizes)
    {
        Console.WriteLine($"Castles in {games} random worlds each, played by computers up to turn {turns}. Lords who joined are counted in percent of all castles at peace, and castles taken from marauders in percent of those that they held. All others are sums since the first turn for one game: places that marauders have pillaged or razed, the gold that they have taken, fights of riders, sieges, castles that have been improved, and rewards from their lords.");
        foreach (int players in sizes)
        {
            Game[] played = [.. Enumerable.Range(0, games).AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(seed => Play(players, (ulong)seed))];
            Console.WriteLine($"{players} players, {MapSettings.SizeFor(players)} tiles. {played.Count(game => game.End is not null)} of {games} games were over by then. A turn took {played.Average(game => game.AverageTurn):F0} ms, and the longest {played.Max(game => game.LongestTurn):F0} ms.");
            Console.WriteLine($"{"turn",6}{"joined",9}{"freed",9}{"pillaged",10}{"razed",7}{"gold",7}{"fights",8}{"sieges",8}{"larger",8}{"thanks",8}{"left",7}");
            for (int day = 0; day < turns / Step; day++)
            {
                Game[] open = [.. played.Where(game => game.Days.Count > day)];
                if (open.Length > 0)
                {
                    Console.WriteLine($"{(day + 1) * Step,6}{100.0 * open.Sum(game => game.Days[day].Joined) / open.Sum(game => game.AtPeace),8:F0}%{100.0 * open.Sum(game => game.Days[day].Freed) / Math.Max(1, open.Sum(game => game.Held)),8:F0}%{open.Average(game => game.Days[day].Pillaged),10:F1}{open.Average(game => game.Days[day].Razed),7:F1}{open.Average(game => game.Days[day].Gold),7:F0}{open.Average(game => game.Days[day].Rides),8:F1}{open.Average(game => game.Days[day].Sieges),8:F1}{open.Average(game => game.Days[day].Improved),8:F1}{open.Average(game => game.Days[day].Thanks),8:F1}{open.Average(game => game.Days[day].Alive),7:F1}");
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
        List<(int, int, int, int, int, int, int, int, int, int)> days = [];
        (int pillaged, int razed, int gold, int rides, int sieges, int improved, int thanks) = (0, 0, 0, 0, 0, 0, 0);
        (double longest, double all, int count) = (0, 0, 0);
        while (campaign.State.Winner is null && campaign.State.Turn <= turns)
        {
            int turn = campaign.State.Turn;
            Stopwatch watch = Stopwatch.StartNew();
            bool isNight = campaign.State.ActivePlayer == Player.Nobody;
            IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign);
            (longest, all, count) = (Math.Max(longest, watch.Elapsed.TotalMilliseconds), all + watch.Elapsed.TotalMilliseconds, count + 1);
            joined.UnionWith(events.OfType<CastleJoined>().Select(castle => castle.Site));
            PlaceRaided[] raids = [.. events.OfType<PlaceRaided>()];
            pillaged += raids.Count(raid => !raid.IsRazed);
            razed += raids.Count(raid => raid.IsRazed);
            gold += raids.Sum(raid => raid.Gold);
            sieges += events.OfType<SiegeBegan>().Count();
            improved += events.OfType<SettlementGrew>().Count(grown => content.Places[grown.Into].Kind == PlaceKind.Castle);
            thanks += events.OfType<LordRewarded>().Count();
            rides += isNight ? events.OfType<BattleResolved>().Count(battle => battle.Attacker != Player.Nobody) : 0;
            if (campaign.State.Turn > turn && turn % Step == 0)
            {
                days.Add((joined.Count, castles.Except(peaceful).Count(castle => castle.Owner != Player.Nobody), pillaged, razed, gold, rides, sieges, improved, thanks, campaign.State.Players.Count(player => !player.IsDefeated)));
            }
        }

        return new Game(days, peaceful.Length, castles.Length - peaceful.Length, players, campaign.State.Winner is null ? null : campaign.State.Turn, longest, all / count);
    }
}
