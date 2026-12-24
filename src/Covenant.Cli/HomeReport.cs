using System.Diagnostics;
using Covenant.Content;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>
/// Who holds the places of random worlds on the first turn, and how often captains take villages, towns and capitals from them with the
/// army that everybody begins with and with larger ones.
/// </summary>
internal sealed class HomeReport(GameContent content)
{
    /// <summary>Weaker places than this are easy for the first army, in percent of its strength.</summary>
    private const int Easy = 35;

    /// <summary>Whatever lies within so many turns counts as close.</summary>
    private const int Close = 3;

    /// <summary>The armies that attack, in percent of the first.</summary>
    private static readonly int[] Sizes = [100, 150, 200, 300];

    /// <summary>Whoever joins the first army to make it larger, in turns.</summary>
    private static readonly string[] Recruits = ["base:light-infantry", "base:archer"];

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    /// <param name="Find">The place in a new game that somebody attacks, and what has to happen there before.</param>
    private sealed record Row(string Name, Func<Campaign, Site?> Find);

    /// <param name="Lost">Of the strength of the army, in percent, in all battles that it won.</param>
    private readonly record struct Result(int Battles, int Won, double Lost);

    /// <param name="turns">How far the game is. Those who defend their homes gain levels as time goes by, and so do creatures.</param>
    public void Print(int worlds, int battles, IReadOnlyList<int> turns)
    {
        Stopwatch watch = Stopwatch.StartNew();
        PrintPlaces(worlds);
        foreach (int turn in turns)
        {
            PrintBattles(Math.Max(1, worlds / 2), battles, turn);
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    private Campaign Begin(int number)
    {
        IReadOnlyList<FactionDef> factions = Factions.ForGame(content, 2, (ulong)number);
        return MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(players: 2), factions), (ulong)number).StartCampaign(content, (ulong)number, humanStart: null);
    }

    private void PrintPlaces(int worlds)
    {
        (string Kind, int Squads, int Share, double Days)[][] places = new (string, int, int, double)[worlds][];
        int[][] easy = new int[worlds][];
        Parallel.For(0, worlds, Threads, number =>
        {
            Campaign campaign = Begin(number);
            List<(string, int, int, double)> found = [];
            easy[number] = [.. Enumerable.Range(0, campaign.State.Players.Count).Select(player => Look(campaign, player, found))];
            places[number] = [.. found];
        });
        int[] counts = [.. easy.SelectMany(count => count).Order()];
        Console.WriteLine($"Who holds the places around a start on the first turn, in {worlds} random worlds for two players. Worth is in percent of the first army, and a day is what it marches in a turn.");
        Console.WriteLine($"Places of nobody within {Close} days that are worth {Easy}% or less: {counts[0]} at the worst start, {counts[counts.Length / 2]} at the one in the middle.");
        Console.WriteLine($"{"place",-32}{"there",7}{"squads",10}{"worth",16}{"days",18}");
        foreach (IGrouping<string, (string Kind, int Squads, int Share, double Days)> kind in places.SelectMany(place => place).GroupBy(place => place.Kind).OrderBy(kind => kind.Key, StringComparer.Ordinal))
        {
            double[] days = [.. kind.Select(place => place.Days).Order()];
            Console.WriteLine($"{kind.Key,-32}{kind.Count(),7}{$"{kind.Min(place => place.Squads)}-{kind.Max(place => place.Squads)}",10}{$"{kind.Average(place => place.Share):F0}% ({kind.Min(place => place.Share)}-{kind.Max(place => place.Share)})",16}"
                + $"{$"{days[days.Length / 10]:F1}, {days[days.Length / 2]:F1}, {days[days.Length * 9 / 10]:F1}",18}");
        }

        Console.WriteLine();
    }

    /// <returns>How many places are easy for this player.</returns>
    private static int Look(Campaign campaign, int player, List<(string, int, int, double)> found)
    {
        CampaignState state = campaign.State;
        Army army = state.Armies.First(army => army.Owner == player);
        int ours = campaign.StrengthOf(army.Squads);
        double march = campaign.FullMovement(army.Squads);
        TravelField ways = campaign.TravelCosts(army);
        Site? closest = ClosestVillage(campaign, player);
        int easy = 0;
        foreach (Site site in state.Sites.Where(site => campaign.Map.Grid.ClosestTo(site.Position, state.Starts) == player && ways.CostOf(site.Position) < Pathfinder.Unreachable))
        {
            PlaceDef place = campaign.PlaceOf(site);
            int share = campaign.StrengthOf(site.Defenders()) * 100 / ours;
            double days = ways.CostOf(site.Position) / march;
            easy += site.Owner == Player.Nobody && days <= Close && share <= Easy ? 1 : 0;
            found.Add(($"{place.Kind} {place.Tier}{(site.Owner == Player.Nobody ? string.Empty : " of a player")}{(site == closest ? ", closest" : string.Empty)}", site.Defenders().Count, share, days));
        }

        return easy;
    }

    private static Site? ClosestVillage(Campaign campaign, int player)
    {
        GridPoint start = campaign.State.Starts[player];
        return campaign.State.Sites.Where(site => campaign.PlaceOf(site).Kind == PlaceKind.Village && campaign.Map.Grid.ClosestTo(site.Position, campaign.State.Starts) == player)
            .MinBy(site => campaign.Map.Grid.Distance(site.Position, start));
    }

    private void PrintBattles(int worlds, int battles, int turn)
    {
        Row[] rows =
        [
            new("closest village, nobody's", campaign => ClosestVillage(campaign, player: 1)),
            new("other village, nobody's", campaign => campaign.State.Sites.Find(site => campaign.PlaceOf(site).Kind == PlaceKind.Village && site != ClosestVillage(campaign, 0) && site != ClosestVillage(campaign, 1))),
            new("village of a rival", campaign => TakenBy(campaign, ClosestVillage(campaign, player: 1), player: 1)),
            new("smaller town, nobody's", campaign => campaign.State.Sites.Find(site => site.Owner == Player.Nobody && campaign.PlaceOf(site).Kind == PlaceKind.Town)),
            new("smaller town of a rival", campaign => TakenBy(campaign, campaign.State.Sites.Find(site => site.Owner == Player.Nobody && campaign.PlaceOf(site).Kind == PlaceKind.Town), player: 1)),
            new("capital of a rival", campaign => campaign.State.Sites.Find(site => site.Owner == 1)),
        ];
        Console.WriteLine($"Captains lead both sides on turn {turn}, in {worlds} worlds with {battles} battles each. Nobody has an army there, and rivals have built nothing. How often the army takes the place, and what of its strength it loses then.");
        Console.WriteLine($"{"place",-28}{"squads",7}{"worth",7}{string.Concat(Sizes.Select(size => $"{$"army x {size / 100.0:0.#}",18}"))}");
        foreach (Row row in rows)
        {
            (int Squads, double Share, Result[] Results)?[] all = new (int, double, Result[])?[worlds];
            Parallel.For(0, worlds, Threads, number => all[number] = Play(row, number, battles, turn));
            (int Squads, double Share, Result[] Results)[] played = [.. all.OfType<(int, double, Result[])>()];
            if (played.Length > 0)
            {
                Console.WriteLine($"{row.Name,-28}{played.Average(world => world.Squads),7:F1}{played.Average(world => world.Share),6:F0}%"
                    + string.Concat(Sizes.Select((_, size) => $"{Sum([.. played.Select(world => world.Results[size])]),18}")));
            }
        }

        Console.WriteLine();
    }

    private static string Sum(Result[] results)
    {
        int won = results.Sum(result => result.Won);
        return $"{100.0 * won / results.Sum(result => result.Battles):F0}%{(won == 0 ? string.Empty : $", loses {results.Sum(result => result.Lost) / won:F0}%")}";
    }

    /// <summary>A rival has held the place for so long that everybody who belongs there has come.</summary>
    private Site? TakenBy(Campaign campaign, Site? site, int player)
    {
        if (site is null)
        {
            return null;
        }

        site.Owner = player;
        site.Guards.Clear();
        site.Home.Clear();
        site.Home.AddRange(campaign.HomeOf(site).Select(unit => Squad.Fresh(content, campaign.State.TakeId(), unit, level: 1)));
        return site;
    }

    private (int Squads, double Share, Result[] Results)? Play(Row row, int number, int battles, int turn)
    {
        Campaign campaign = Begin(number);
        CampaignState state = campaign.State;
        state.Armies.RemoveAll(army => army.Owner == 1);
        if (row.Find(campaign) is not { } site)
        {
            return null;
        }

        state.Turn = turn;
        Raise(site.Home, squad => campaign.LevelOfHome(site, content.Units[squad.Unit]));
        if (site.Owner == Player.Nobody)
        {
            Raise(site.Guards, squad => squad.Level + ((turn - 1) / content.Rules.Wild.TurnsPerLevel));
        }

        Army army = state.Armies.First(army => army.Owner == 0);
        int first = campaign.StrengthOf(army.Squads);
        Result[] results = new Result[Sizes.Length];
        for (int size = 0; size < Sizes.Length; size++)
        {
            for (int recruit = 0; campaign.StrengthOf(army.Squads) < first * (long)Sizes[size] / 100; recruit++)
            {
                army.Squads.Add(Squad.Fresh(content, state.TakeId(), content.VersionFor(state.Players[0].Faction, Recruits[recruit % Recruits.Length]), level: 1));
            }

            results[size] = Fight(campaign.EncounterAt(site.Position, army.Squads, army.Owner), (ulong)number, battles);
        }

        return (site.Defenders().Count, 100.0 * campaign.StrengthOf(site.Defenders()) / first, results);
    }

    private void Raise(List<Squad> squads, Func<Squad, int> level)
    {
        for (int squad = 0; squad < squads.Count; squad++)
        {
            squads[squad] = Squad.Fresh(content, squads[squad].Id, squads[squad].Unit, level(squads[squad]), squads[squad].Faith);
        }
    }

    private static Result Fight(Encounter encounter, ulong seed, int battles)
    {
        (int won, double lost) = (0, 0);
        for (int number = 0; number < battles; number++)
        {
            Battle battle = encounter.Begin(seed, number);
            BattleAi.PlayOut(battle);
            Ending end = encounter.EndingOf(battle, Battle.Attacker, lord: null);
            if (end.Result > 0)
            {
                won++;
                lost += 100 - (end.Strength / 100.0);
            }
        }

        return new Result(battles, won, lost);
    }
}
