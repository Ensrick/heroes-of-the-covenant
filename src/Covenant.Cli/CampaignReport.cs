using System.Diagnostics;
using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <summary>Plays many whole campaigns without a human and sums up how the computer does in them.</summary>
internal sealed class CampaignReport(string folder, int games)
{
    private const int LastTurn = 60;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    private readonly GameContent _content = ContentLoader.Load(folder);

    private enum Handicap
    {
        None,

        /// <summary>The player only ends the turn.</summary>
        Idle,

        /// <summary>The player's villages pay nothing.</summary>
        PoorVillages,
    }

    /// <param name="FirstBattle">Turn of the first battle between two players, or 0.</param>
    /// <param name="Odds">Strength of the attacker on that turn, in percent of the defender's.</param>
    /// <param name="Winner">Null while nobody has won by the last turn.</param>
    /// <param name="Raids">Attacks of roaming creatures on a player.</param>
    /// <param name="Recruits">Squads that all players recruited.</param>
    /// <param name="End">The turn on which the game ended, or the last one that was played.</param>
    private readonly record struct Result(int FirstBattle, int Odds, int? Winner, int Battles, int Raids, int Recruits, int End);

    public void Print()
    {
        Stopwatch watch = Stopwatch.StartNew();
        Console.WriteLine($"{games} games on every world, up to turn {LastTurn}. One of the players may have a handicap.");
        Console.WriteLine("Three numbers are the lowest tenth, the middle and the highest tenth of the games. \"Recruits\" are squads.");
        Console.WriteLine($"{"world",-14}{"handicap",-25}{"players meet",12}{"on turn",13}{"attacker is",17}{"battles",9}{"raids",7}{"recruits",10}{"ends on turn",14}   won by");
        foreach (MapFile map in MapFile.LoadAll(folder, _content))
        {
            PrintWorld(map.Name, map.Starts, _ => map);
        }

        MapSettings settings = new(64, _content.PlayableFactions());
        PrintWorld("Random", MapGenerator.Generate(_content, settings, 0).Starts, seed => MapGenerator.Generate(_content, settings, seed));
        PrintBuildings(settings);
        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    private void PrintBuildings(MapSettings settings)
    {
        Console.WriteLine($"{games} random worlds for every row, in which one player never builds something. They take turns in that.");
        Console.WriteLine("If they win about half of the games, it is worth its price, but nobody has to have it.");
        PrintGames("anything", _ => false);
        foreach (BuildingDef building in _content.Buildings.Values.OrderBy(building => building.Id, StringComparer.Ordinal))
        {
            PrintGames(building.Name, other => other != building);
        }

        void PrintGames(string name, Predicate<BuildingDef> builds)
        {
            int[] outcomes = new int[games];
            Parallel.For(0, games, Threads, game =>
            {
                int without = game % settings.Factions.Count;
                int? winner = Play(MapGenerator.Generate(_content, settings, (ulong)game), (ulong)game, Handicap.None, without, builds).Winner;
                outcomes[game] = winner is null ? 0 : winner == without ? 1 : -1;
            });
            Console.WriteLine($"without {name,-18}{outcomes.Count(outcome => outcome == 1),4} won,{outcomes.Count(outcome => outcome == -1),4} lost,{outcomes.Count(outcome => outcome == 0),4} open");
        }
    }

    private void PrintWorld(string name, IReadOnlyList<MapStart> starts, Func<ulong, MapFile> mapOf)
    {
        PrintGames("none", Handicap.None, Player.Nobody);
        for (int player = 0; player < starts.Count; player++)
        {
            PrintGames($"{starts[player].Faction.Name} is idle", Handicap.Idle, player);
            PrintGames($"{starts[player].Faction.Name} has poor villages", Handicap.PoorVillages, player);
        }

        void PrintGames(string title, Handicap handicap, int player)
        {
            Result[] results = new Result[games];
            Parallel.For(0, games, Threads, game => results[game] = Play(mapOf((ulong)game), (ulong)game, handicap, player));
            Result[] met = [.. results.Where(result => result.FirstBattle > 0)];
            string winners = string.Join(", ", starts.Select((start, index) => $"{start.Faction.Name} {results.Count(result => result.Winner == index)}"));
            Console.WriteLine(
                $"{name,-14}{title,-25}{$"{met.Length * 100 / games}%",12}{Spread(met.Select(result => result.FirstBattle), ""),13}"
                + $"{Spread(met.Select(result => result.Odds), "%"),17}{results.Average(result => result.Battles),9:F1}{results.Average(result => result.Raids),7:F1}{results.Average(result => result.Recruits),10:F1}"
                + $"{Spread(results.Select(result => result.End), ""),14}   {winners}, open {results.Count(result => result.Winner is null)}");
        }
    }

    /// <param name="builds">What the player with the handicap is willing to build.</param>
    private Result Play(MapFile map, ulong seed, Handicap handicap, int handicapped, Predicate<BuildingDef>? builds = null)
    {
        Campaign campaign = map.StartCampaign(_content, seed, humanStart: null);
        CampaignState state = campaign.State;
        Result result = default;
        while (state.Winner is null && state.Turn <= LastTurn)
        {
            if (state.ActivePlayer == handicapped && handicap == Handicap.Idle)
            {
                campaign.Execute(new EndTurn());
                continue;
            }

            if (state.ActivePlayer == handicapped && handicap == Handicap.PoorVillages && state.Turn > 1)
            {
                Player poor = state.Players[handicapped];
                poor.Gold = Math.Max(0, poor.Gold - state.Sites.Select(site => (site.Owner, Place: campaign.PlaceOf(site)))
                    .Where(site => site.Owner == handicapped && site.Place.Kind == PlaceKind.Village).Sum(site => site.Place.Income));
            }

            int turn = state.Turn;
            int[] strengths = [.. state.Players.Select((_, owner) => state.Armies.Where(army => army.Owner == owner).Sum(army => campaign.StrengthOf(army.Squads)))];
            IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign, state.ActivePlayer == handicapped ? builds : null);
            result = result with
            {
                Recruits = result.Recruits + events.OfType<SquadRecruited>().Count(),
                Raids = result.Raids + events.OfType<BattleResolved>().Count(battle => battle.Attacker == Player.Nobody),
            };
            if (result.FirstBattle == 0
                && events.OfType<BattleResolved>().FirstOrDefault(battle => battle.Attacker != Player.Nobody && battle.Defender != Player.Nobody) is { } battle)
            {
                result = result with { FirstBattle = turn, Odds = strengths[battle.Attacker] * 100 / strengths[battle.Defender] };
            }
        }

        return result with { Winner = state.Winner, Battles = state.BattleCount, End = state.Turn };
    }

    private static string Spread(IEnumerable<int> values, string unit)
    {
        int[] sorted = [.. values.Order()];
        return sorted.Length == 0 ? "-" : $"{sorted[sorted.Length / 10]}, {sorted[sorted.Length / 2]}, {sorted[sorted.Length * 9 / 10]}{unit}";
    }
}
