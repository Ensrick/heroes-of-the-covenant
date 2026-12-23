using System.Diagnostics;
using Covenant.Content;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>
/// Finds out how often the captains are right about a battle, and how long they take for that. The battles are those that armies
/// of computer players could have fought in their campaigns: every turn one against anybody whom they knew of, and one against
/// whoever was closest to them in strength, because there it is hard to say who wins.
/// </summary>
internal sealed class ForecastReport(GameContent content, IReadOnlyList<MapFile> maps)
{
    private const int LastTurn = 40;

    /// <summary>How often each battle is really fought, always with other dice.</summary>
    private const int Real = 8;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    /// <param name="Kind">Who defends the place. It is "grown" if it belongs to nobody, and its guards are stronger by now than the player knows.</param>
    /// <param name="Ratio">Strength of the defenders in percent of the attacker's, as far as the player knows.</param>
    /// <param name="Expected">Forecasts from more and more battles.</param>
    private sealed record Sample(string Kind, int Ratio, Forecast[] Expected, Ending[] Endings);

    public void Print(int games, IReadOnlyList<int> battles)
    {
        Sample[] samples = Collect(games, battles);
        Console.WriteLine($"{samples.Length} battles that armies could have fought in {games} games of the computer, up to turn {LastTurn}, each of them really fought {Real} times.");
        for (int number = 0; number < battles.Count; number++)
        {
            Console.WriteLine();
            Console.WriteLine($"What captains expect who play {battles[number]} battles ahead, from what the player knows");
            PrintTable(samples, sample => sample.Expected[number].Outlook.ToString(), number);
        }

        Console.WriteLine();
        Console.WriteLine("The same by who defends the place");
        PrintTable(samples, sample => $"{sample.Kind}: {sample.Expected[^1].Outlook}", battles.Count - 1);
        Console.WriteLine();
        Console.WriteLine("What the strength alone tells: that of the defenders in percent of the attacker's");
        int[] limits = [33, 50, 66, 80, 95, 110, 150, 200];
        PrintTable(samples, sample => Array.Find(limits, limit => sample.Ratio <= limit) is var limit and > 0 ? $"up to {limit,3}" : "more", battles.Count - 1);
        PrintTime(battles[^1]);
    }

    private static void PrintTable(Sample[] samples, Func<Sample, string> kind, int number)
    {
        Console.WriteLine($"{"",-28}{"battles",9}{"won",8}{"lost",8}{"strength left, expected",25}{"and real",10}{"squads left, expected",23}{"and real",10}{"lord falls, expected",22}{"and real",10}{"worse than the worst",22}");
        foreach (IGrouping<string, Sample> group in samples.GroupBy(kind).OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            Ending[] real = [.. group.SelectMany(sample => sample.Endings)];
            Console.WriteLine(
                $"{group.Key,-28}{group.Count(),9}{Share(real, ending => ending.Result > 0),8}{Share(real, ending => ending.Result < 0),8}"
                + $"{group.Average(sample => sample.Expected[number].Strength) / 100,24:F0}%{real.Average(ending => ending.Strength) / 100,9:F0}%"
                + $"{group.Average(sample => sample.Expected[number].Left / 100.0),23:F1}{real.Average(ending => ending.Left),10:F1}"
                + $"{group.Average(sample => 100.0 * sample.Expected[number].LordFalls / sample.Expected[number].Battles),21:F0}%{Share(real, ending => ending.HasLordFallen),10}"
                + $"{100.0 * group.Sum(sample => sample.Endings.Count(ending => IsWorse(ending, sample.Expected[number]))) / real.Length,21:F1}%");
        }
    }

    /// <summary>Whether a battle cost more squads than any of those that the captains played ahead, or was lost although they won them all.</summary>
    private static bool IsWorse(Ending real, Forecast expected) => real.Left < expected.SquadsLeft.Worst || (real.Result < 0 && expected.Outlook == Outlook.Victory);

    private static string Share(Ending[] endings, Predicate<Ending> what) => $"{100.0 * endings.Count(ending => what(ending)) / endings.Length:F1}%";

    private Sample[] Collect(int games, IReadOnlyList<int> battles)
    {
        List<Sample>[] samples = new List<Sample>[games];
        Parallel.For(0, games, Threads, game => samples[game] = PlayAlong((ulong)game, battles));
        return [.. samples.SelectMany(sample => sample)];
    }

    private List<Sample> PlayAlong(ulong game, IReadOnlyList<int> battles)
    {
        List<Sample> samples = [];
        Campaign campaign = WorldFor(game).StartCampaign(content, game, humanStart: null);
        Rng rng = Rng.ForPurpose(game, "forecasts");
        while (campaign.State.Winner is null && campaign.State.Turn <= LastTurn)
        {
            int player = campaign.State.ActivePlayer;
            if (player != Player.Nobody && campaign.ArmyOfLord(player) is { } army)
            {
                PlayerView view = campaign.ViewOf(player);
                GridPoint[] targets = [.. view.State.Sites.Select(site => site.Position).Concat(view.State.Armies.Select(other => other.Position)).Distinct()
                    .Where(tile => view.OwnerAt(tile) != player && view.DefendersAt(tile).Count > 0 && campaign.OwnerAt(tile) != player && campaign.DefendersAt(tile).Count > 0)];
                if (targets.Length > 0)
                {
                    int own = view.StrengthOf(army.Squads);
                    GridPoint even = targets.MinBy(tile => Math.Abs(view.StrengthOf(view.DefendersAt(tile)) - own));
                    samples.AddRange(new[] { targets[rng.Next(targets.Length)], even }.Distinct().Select(target => Compare(campaign, view, army, target, battles)));
                }
            }

            CampaignAi.PlayTurn(campaign);
        }

        return samples;
    }

    private static Sample Compare(Campaign campaign, PlayerView view, Army army, GridPoint target, IReadOnlyList<int> battles)
    {
        int? lord = campaign.State.Players[army.Owner].Lord;
        Encounter known = view.EncounterAt(target, army.Squads, army.Owner);
        Encounter real = campaign.EncounterAt(target, army.Squads, army.Owner);
        return new Sample(
            view.OwnerAt(target) != Player.Nobody ? view.ArmyAt(target) is null ? "guards" : "army"
                : view.SiteAt(target) is { } place && view.HaveGrownSince(place, view.SeenOn(place)) ? "grown" : "wild",
            view.StrengthOf(view.DefendersAt(target)) * 100 / Math.Max(1, view.StrengthOf(army.Squads)),
            [.. battles.Select(count => known.Foresee(Battle.Attacker, lord, view.State.Seed, count))],
            [.. Enumerable.Range(campaign.State.BattleCount, Real).Select(number =>
            {
                Battle battle = real.Begin(campaign.State.Seed, number);
                BattleAi.PlayOut(battle);
                return real.EndingOf(battle, Battle.Attacker, lord);
            })]);
    }

    private MapFile WorldFor(ulong game)
    {
        if (game % 2 == 0)
        {
            return maps[(int)(game / 2) % maps.Count];
        }

        int players = game % 4 == 1 ? 2 : 4;
        return MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(players), Factions.ForGame(content, players, game)), game);
    }

    /// <summary>A player in a large world could ask about all places that they know at once. This runs on a single thread.</summary>
    private void PrintTime(int battles)
    {
        const int Players = 16;
        Campaign campaign = MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(Players), Factions.ForGame(content, Players, seed: 1)), 1).StartCampaign(content, 1, humanStart: null);
        Console.WriteLine();
        Console.WriteLine($"How long {battles} battles take for every place that a player knows, in a world of {Players} players, on one thread");
        Console.WriteLine($"{"turn",4}{"places",8}{"squads",8}{"asked in",11}{"all of them",13}{"one place",11}{"longest",9}");
        foreach (int turn in (int[])[1, 10, 20, 30, 40])
        {
            while (campaign.State.Winner is null && campaign.State.Turn < turn)
            {
                CampaignAi.PlayTurn(campaign);
            }

            // Whoever knows the most has the most to ask.
            (PlayerView view, Army army, GridPoint[] places) = Enumerable.Range(0, Players).Where(player => campaign.State.Armies.Exists(army => army.Owner == player))
                .Select(player =>
                {
                    PlayerView view = campaign.ViewOf(player);
                    Army strongest = view.State.Armies.Where(army => army.Owner == player).MaxBy(army => view.StrengthOf(army.Squads))!;
                    return (view, strongest, Places: view.State.Sites.Where(site => site.Owner != player && view.DefendersAt(site.Position).Count > 0).Select(site => site.Position).ToArray());
                }).MaxBy(known => known.Places.Length);

            // The game asks between two frames. Everything else happens in the background.
            Stopwatch asking = Stopwatch.StartNew();
            foreach (GridPoint place in places)
            {
                view.EncounterAt(place, army.Squads, army.Owner).Hash();
            }

            asking.Stop();
            List<double> spent = [];
            foreach (GridPoint place in places)
            {
                Stopwatch watch = Stopwatch.StartNew();
                view.EncounterAt(place, army.Squads, army.Owner).Foresee(Battle.Attacker, null, view.State.Seed, battles);
                spent.Add(watch.Elapsed.TotalSeconds);
            }

            Console.WriteLine($"{turn,4}{places.Length,8}{army.Squads.Count,8}{asking.Elapsed.TotalMilliseconds,8:F1} ms{spent.Sum(),11:F1} s{spent.Average() * 1000,8:F0} ms{spent.Max() * 1000,6:F0} ms");
        }
    }
}
