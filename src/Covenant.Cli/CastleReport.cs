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
        List<(double Thinks, double Does, string What)> steps = [];
        List<(double Took, string What)> slow = [];
        double viewing = 0;
        CampaignAi.SkillPoints = new long[8];
        while (campaign.State.Winner is null && campaign.State.Turn <= turns)
        {
            int turn = campaign.State.Turn;
            Stopwatch watch = Stopwatch.StartNew();
            int player = campaign.State.ActivePlayer;
            List<string> orders = [];
            while (campaign.State.Winner is null && campaign.State.ActivePlayer == player)
            {
                double begun = watch.Elapsed.TotalMilliseconds;
                CampaignView view = player == Player.Nobody ? campaign : campaign.ViewOf(player);
                viewing += watch.Elapsed.TotalMilliseconds - begun;
                CampaignCommand command = CampaignAi.Decide(view);
                double decided = watch.Elapsed.TotalMilliseconds;
                Army? marching = command is MoveArmy march ? campaign.FindArmy(march.Army) : null;
                (GridPoint from, int left) = marching is null ? (default, 0) : (marching.Position, CampaignView.MovementLeft(marching.Squads));
                CommandResult result = campaign.Execute(command);
                orders.Add(command is MoveArmy move
                    ? $"MoveArmy {move.Army} ({marching!.Squads.Count} squads, {left} left) {from.X},{from.Y} to {move.To.X},{move.To.Y}, now {marching.Position.X},{marching.Position.Y}{(result.IsDone ? string.Empty : " REFUSED")}" : command.ToString()!);
                IReadOnlyList<CampaignEvent> events = result.IsDone ? result.Events : campaign.Execute(new EndTurn()).Events;
                double done = watch.Elapsed.TotalMilliseconds;
                joined.UnionWith(events.OfType<CastleJoined>().Select(castle => castle.Site));
                string what = events.OfType<BattleResolved>().FirstOrDefault() is { } battle
                    ? $"battle of {battle.Attacking.Squads} squads against {battle.Defending.Squads} at {campaign.SiteAt(battle.Target)?.Place ?? "nowhere"}" : command.GetType().Name;
                steps.Add((decided - begun, done - decided, $"turn {turn}, player {player}: {what}"));
            }

            slow.Add((watch.Elapsed.TotalMilliseconds, $"turn {turn}, player {player}: {orders.Count} orders, {string.Join(", ", orders.CountBy(order => order.Split(' ')[0]).OrderByDescending(same => same.Value).Take(5).Select(same => $"{same.Key} {same.Value}"))}\n        "
                + string.Join("\n        ", orders.Take(12).Concat(["..."]).Concat(orders.Skip(Math.Max(12, orders.Count - 8))))));
            (longest, all, count) = (Math.Max(longest, watch.Elapsed.TotalMilliseconds), all + watch.Elapsed.TotalMilliseconds, count + 1);
            if (campaign.State.Turn > turn && turn % Step == 0)
            {
                days.Add((joined.Count, castles.Except(peaceful).Count(castle => castle.Owner != Player.Nobody), campaign.State.Players.Count(player => !player.IsDefeated)));
            }
        }

        lock (content)
        {
            Console.WriteLine($"{players} players, seed {seed}, up to turn {campaign.State.Turn}: {steps.Count} steps, {steps.Sum(step => step.Thinks) / 1000:F0} s thinking and {steps.Sum(step => step.Does) / 1000:F0} s doing. Over 1 s: {steps.Count(step => step.Thinks + step.Does > 1000)}, over 5 s: {steps.Count(step => step.Thinks + step.Does > 5000)}. Armies: {string.Join(", ", campaign.State.Armies.Where(army => army.Owner != Player.Nobody).Select(army => army.Squads.Count).OrderDescending().Take(6))}");
            foreach ((double thinks, double does, string what) in steps.OrderByDescending(step => step.Thinks + step.Does).Take(5))
            {
                Console.WriteLine($"    {thinks,8:F0} + {does,8:F0} ms  {what}");
            }
        }

        lock (content)
        {
            long[] spent = CampaignAi.SkillPoints!;
            Console.WriteLine($"  seed {seed}: view {viewing / 1000:F1} s, " + string.Join(", ", new[] { "skills", "order", "purchase", "threats", "deeds", "marches" }.Select((name, number) => $"{name} {(double)spent[number] / Stopwatch.Frequency:F1} s"))
                + $"; {spent[6]} armies asked in {spent[7]} decisions about marches");
            foreach ((double took, string what) in slow.OrderByDescending(turn => turn.Took).Take(2))
            {
                Console.WriteLine($"  seed {seed}: {took:F0} ms, {what}");
            }
        }

        return new Game(days, peaceful.Length, castles.Length - peaceful.Length, players, campaign.State.Winner is null ? null : campaign.State.Turn, longest, all / count);
    }
}
