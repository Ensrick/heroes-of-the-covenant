using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Covenant.Content;
using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>Plays many whole campaigns without a human and sums up how the computer does in them.</summary>
internal sealed class CampaignReport(string folder, int games)
{
    private const int LastTurn = 60;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    private readonly GameContent _content = ContentLoader.Load(folder);

    /// <summary>What is different for one of the players.</summary>
    /// <param name="IsIdle">The player only ends the turn.</param>
    /// <param name="HasPoorVillages">The player's villages pay nothing.</param>
    /// <param name="Income">What the player's places pay, in basis points.</param>
    /// <param name="Builds">What the player is willing to build, or null for everything.</param>
    /// <param name="HasArtifacts">The player's lord carries all artifacts from the start.</param>
    /// <param name="Content">The player decides by this content, or by the usual one if it is null.</param>
    private sealed record Handicap(
        bool IsIdle = false, bool HasPoorVillages = false, int Income = FixedMath.Whole, Predicate<BuildingDef>? Builds = null, bool HasArtifacts = false,
        GameContent? Content = null);

    /// <param name="FirstBattle">Turn of the first battle between two players, or 0.</param>
    /// <param name="Odds">Strength of the attacker on that turn, in percent of the defender's.</param>
    /// <param name="Winner">Number of the player, in the order in which they move. Null while nobody has won by the last turn.</param>
    /// <param name="Faction">Faction of the winner, if there is one.</param>
    /// <param name="Raids">Attacks of roaming creatures on a player.</param>
    /// <param name="Recruits">Squads that all players recruited.</param>
    /// <param name="End">The turn on which the game ended, or the last one that was played.</param>
    private readonly record struct Result(int FirstBattle, int Odds, int? Winner, string? Faction, int Battles, int Raids, int Recruits, int End);

    public void Print()
    {
        Stopwatch watch = Stopwatch.StartNew();
        Console.WriteLine($"{games} games on every world, up to turn {LastTurn}. One of the players may have a handicap. Who moves first changes with every game.");
        Console.WriteLine("Three numbers are the lowest tenth, the middle and the highest tenth of the games. \"Recruits\" are squads.");
        Console.WriteLine($"{"world",-14}{"handicap",-25}{"players meet",12}{"on turn",13}{"attacker is",17}{"battles",9}{"raids",7}{"recruits",10}{"ends on turn",14}   won by");
        foreach (MapFile map in MapFile.LoadAll(folder, _content))
        {
            PrintWorld(map.Name, [.. map.Starts.Select(start => start.Faction)], Mirrored(map));
        }

        IReadOnlyList<FactionDef> factions = _content.ReadyMadeFactions();
        PrintWorld("Random", factions, RandomWorld);
        PrintHandicaps();
        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    /// <summary>Lets computer players who decide by other numbers play against the usual ones.</summary>
    /// <param name="changes">For every row of the report the numbers that differ, like "patience=20,rivalOdds=8000".</param>
    public void PrintOpponents(IReadOnlyList<string> changes)
    {
        Console.WriteLine($"{games} games for every row, in which one of two computer players decides by other numbers. They take turns in that.");
        foreach (string change in changes)
        {
            Handicap other = new(Content: _content with { Rules = _content.Rules with { Opponent = Changed(_content.Rules.Opponent, change) } });
            foreach (MapFile map in MapFile.LoadAll(folder, _content))
            {
                PrintDuels($"{change}, {map.Name}", Mirrored(map), other);
            }

            PrintDuels($"{change}, random", RandomWorld, other);
        }
    }

    private static OpponentRules Changed(OpponentRules rules, string change)
    {
        JsonObject numbers = JsonSerializer.SerializeToNode(rules, JsonSerializerOptions.Web)!.AsObject();
        foreach (string[] pair in change.Split(',').Select(part => part.Split('=')))
        {
            numbers[pair[0]] = numbers.ContainsKey(pair[0]) ? int.Parse(pair[1])
                : throw new ContentException([$"The computer has no number \"{pair[0]}\", only {string.Join(", ", numbers.Select(number => number.Key))}."]);
        }

        return numbers.Deserialize<OpponentRules>(JsonSerializerOptions.Web)!;
    }

    /// <summary>The same map with another player first in every second game.</summary>
    private static Func<int, MapFile> Mirrored(MapFile map) => game => game % 2 == 0 ? map : map with { Starts = [.. map.Starts.Reverse()] };

    private MapFile RandomWorld(int game)
    {
        IReadOnlyList<FactionDef> factions = _content.ReadyMadeFactions();
        return MapGenerator.Generate(_content, new MapSettings(64, game % 2 == 0 ? factions : [.. factions.Reverse()]), (ulong)game);
    }

    /// <summary>Random worlds for two peoples who differ only in their races. One is of the race without traits, the other of these.</summary>
    private Func<int, MapFile> WorldsFor(IReadOnlyList<RaceDef> races)
    {
        string standard = _content.Races.Values.Single(race => race.Traits is null).Id;
        IReadOnlyList<FactionDef> factions = _content.ReadyMadeFactions();
        return game =>
        {
            FactionDef others = factions[game % factions.Count] with { Races = [.. Enumerable.Repeat(standard, FactionDef.RacePicks)] };
            FactionDef people = others with { Races = [.. races.Select(race => race.Id)] };
            return MapGenerator.Generate(_content, new MapSettings(64, game / 2 % 2 == 0 ? [people, others] : [others, people]), (ulong)game);
        };
    }

    private void PrintHandicaps()
    {
        if (games > 0) { return; }

        Console.WriteLine($"{games} random worlds for every row, in which something is different for one player. They take turns in that.");
        Console.WriteLine("With another income they show how much a level of difficulty changes. It should decide most games, but not all.");
        foreach (DifficultyDef level in _content.Rules.Difficulties.Where(level => !level.IsFair))
        {
            PrintDuels($"income of {level.Name}", RandomWorld, new Handicap(Income: level.Income));
        }

        PrintDuels("all artifacts", RandomWorld, new Handicap(HasArtifacts: true));
        Console.WriteLine("Without a building: if they win about half of the games, it is worth its price, but nobody has to have it.");
        PrintDuels("without any building", RandomWorld, new Handicap(Builds: _ => false));
        foreach (BuildingDef building in _content.Buildings.Values.OrderBy(building => building.Id, StringComparer.Ordinal))
        {
            PrintDuels($"without {building.Name}", RandomWorld, new Handicap(Builds: other => other != building));
        }

        Console.WriteLine("Other races than the rival, who has the one without traits. Everything else is the same. No mix should win or lose most games.");
        RaceDef[] races = [.. _content.Races.Values.OrderBy(race => race.Id, StringComparer.Ordinal)];
        foreach (RaceDef[] mix in (RaceDef[][])[.. races.Where(race => race.Traits is not null).Select(race => (RaceDef[])[race, race, race]), races[..FactionDef.RacePicks]])
        {
            PrintDuels(string.Join(", ", mix.Select(race => race.Name)), WorldsFor(mix), new Handicap());
        }
    }

    private void PrintDuels(string name, Func<int, MapFile> worldOf, Handicap handicap)
    {
        Result[] results = Play(worldOf, handicap, (_, game) => game / 2 % 2);
        int won = results.Where((result, game) => result.Winner == game / 2 % 2).Count();
        int open = results.Count(result => result.Winner is null);
        Console.WriteLine($"{name,-26}{won,4} won,{games - won - open,4} lost,{open,4} open, ends on turn {Spread(results.Select(result => result.End), "")}");
    }

    private void PrintWorld(string name, IReadOnlyList<FactionDef> factions, Func<int, MapFile> worldOf)
    {
        PrintGames("none", new Handicap(), null);
        if (games > 0) { return; }

        foreach (FactionDef faction in factions)
        {
            PrintGames($"{faction.Name} is idle", new Handicap(IsIdle: true), faction);
            PrintGames($"{faction.Name} has poor villages", new Handicap(HasPoorVillages: true), faction);
        }

        void PrintGames(string title, Handicap handicap, FactionDef? handicapped)
        {
            Result[] results = Play(worldOf, handicap, (map, _) => map.Starts.ToList().FindIndex(start => start.Faction == handicapped));
            Result[] met = [.. results.Where(result => result.FirstBattle > 0)];
            string winners = string.Join(", ", factions.Select(faction => $"{faction.Name} {results.Count(result => result.Faction == faction.Name)}"));
            Console.WriteLine(
                $"{name,-14}{title,-25}{$"{met.Length * 100 / games}%",12}{Spread(met.Select(result => result.FirstBattle), ""),13}"
                + $"{Spread(met.Select(result => result.Odds), "%"),17}{results.Average(result => result.Battles),9:F1}{results.Average(result => result.Raids),7:F1}{results.Average(result => result.Recruits),10:F1}"
                + $"{Spread(results.Select(result => result.End), ""),14}   {winners}, open {results.Count(result => result.Winner is null)}, whoever moves first {results.Count(result => result.Winner == 0)}");
        }
    }

    /// <param name="handicapped">Tells the number of the player with the handicap for the world of every game, or -1.</param>
    private Result[] Play(Func<int, MapFile> worldOf, Handicap handicap, Func<MapFile, int, int> handicapped)
    {
        Result[] results = new Result[games];
        Parallel.For(0, games, Threads, game =>
        {
            MapFile map = worldOf(game);
            results[game] = Play(map, (ulong)game, handicap, handicapped(map, game));
        });
        return results;
    }

    private Result Play(MapFile map, ulong seed, Handicap handicap, int handicapped)
    {
        Campaign campaign = map.StartCampaign(_content, seed, humanStart: null);
        CampaignState state = campaign.State;
        if (handicapped >= 0)
        {
            state.Players[handicapped].Income = handicap.Income;
            if (handicap.HasArtifacts)
            {
                state.Artifacts.ForEach(artifact => (artifact.Site, artifact.Bearer) = (null, state.Players[handicapped].Lord));
            }
        }

        // Both see to the same state, but they decide by different numbers.
        Campaign changed = handicap.Content is { } content ? new Campaign(content, campaign.Map, state) : campaign;
        Result result = default;
        List<string> last = [];
        while (state.Winner is null && state.Turn <= LastTurn)
        {
            if (state.Turn >= 40 && state.Turn % 4 == 0 && state.ActivePlayer != Player.Nobody && campaign.ArmyOfLord(state.ActivePlayer) is { } lead)
            {
                int me = state.ActivePlayer;
                Army? foe = campaign.ArmyOfLord(1 - me);
                PlayerView view = campaign.ViewOf(me);
                string Show(Army army) => $"{campaign.StrengthOf(army.Squads)}/{army.Squads.Count} at {army.Position.X},{army.Position.Y}{(campaign.SiteAt(army.Position) is { } here ? $" {here.Name}{(here.Owner == army.Owner ? "*" : "")}" : "")}";
                last.Add($"open {seed,4} turn {state.Turn} player {me} lord {Show(lead)}, others {string.Join(" ", state.Armies.Where(army => army.Owner == me && army != lead).Select(army => campaign.StrengthOf(army.Squads)))}"
                    + $", rival {(foe is null ? "-" : Show(foe) + $" guards {(campaign.SiteAt(foe.Position) is { } den && den.Owner == foe.Owner ? campaign.StrengthOf(den.Guards) : 0)} distance {campaign.Map.Grid.Distance(lead.Position, foe.Position) / 100} {(view.FindArmy(foe.Id) is null ? "unseen" : "seen")}")}"
                    + $", places {state.Sites.Count(site => site.Owner == me && campaign.PlaceOf(site).Kind != PlaceKind.Lair)}, gold {state.Players[me].Gold} {campaign.NetIncomeOf(me):+0;-0;0}");
            }

            if (state.ActivePlayer == handicapped && handicap.IsIdle)
            {
                campaign.Execute(new EndTurn());
                continue;
            }

            if (state.ActivePlayer == handicapped && handicap.HasPoorVillages && state.Turn > 1)
            {
                Player poor = state.Players[handicapped];
                Site[] villages = [.. state.Sites.Where(site => site.Owner == handicapped && campaign.PlaceOf(site).Kind == PlaceKind.Village)];
                Goods balance = campaign.YieldsOf(handicapped) - campaign.NeedsOf(handicapped);
                int traded = Trade.GoldFor(_content.Rules.Trade, balance) - Trade.GoldFor(_content.Rules.Trade, balance - Goods.Sum(villages.Select(campaign.YieldsOf)));
                poor.Gold = Math.Max(0, poor.Gold - traded - villages.Sum(campaign.IncomeOf));
            }

            int turn = state.Turn;
            int[] strengths = [.. state.Players.Select((_, owner) => state.Armies.Where(army => army.Owner == owner).Sum(army => campaign.StrengthOf(army.Squads)))];
            IReadOnlyList<CampaignEvent> events = state.ActivePlayer == handicapped ? CampaignAi.PlayTurn(changed, handicap.Builds) : CampaignAi.PlayTurn(campaign);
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

        if (state.Winner is null)
        {
            Console.WriteLine(string.Join('\n', last));
        }

        string? faction = state.Winner is { } winner and not Player.Nobody ? state.Players[winner].Faction.Name : null;
        return result with { Winner = state.Winner, Faction = faction, Battles = state.BattleCount, End = state.Turn };
    }

    private static string Spread(IEnumerable<int> values, string unit)
    {
        int[] sorted = [.. values.Order()];
        return sorted.Length == 0 ? "-" : $"{sorted[sorted.Length / 10]}, {sorted[sorted.Length / 2]}, {sorted[sorted.Length * 9 / 10]}{unit}";
    }
}
