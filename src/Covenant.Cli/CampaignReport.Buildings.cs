using System.Diagnostics;
using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Cli;

internal sealed partial class CampaignReport
{
    /// <summary>What computer players build, when they first have something out of it, and whether whoever is ahead early wins.</summary>
    public void PrintBuildings()
    {
        Stopwatch watch = Stopwatch.StartNew();
        Console.WriteLine($"{games} games between equals on every world, up to turn {LastTurn}. Who moves first changes with every game.");
        Console.WriteLine("Three numbers are the lowest tenth, the middle and the highest tenth. Everything is for one player.");
        foreach (MapFile map in MapFile.LoadAll(_content, packs))
        {
            PrintBuildings(map.Name, Mirrored(map));
        }

        PrintBuildings("Random", RandomWorld);
        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    private void PrintBuildings(string world, Func<int, MapFile> worldOf)
    {
        if (!IsWanted(world))
        {
            return;
        }

        Result[] results = Play(worldOf, new Handicap(), (_, _) => -1);
        BuildRecord[] records = [.. results.Select(result => result.Buildings)];
        double players = records.Sum(record => record.Built.Length);
        Console.WriteLine();
        Console.WriteLine($"{world}: ends on turn {Spread(results.Select(result => result.End), "")}, open {results.Count(result => result.Winner is null)}, "
            + $"whoever moves first won {results.Count(result => result.Winner == 0)}, recruits {results.Average(result => result.Recruits) / 2:F1}, hungry {results.Average(result => result.Hungry):F2}");
        Console.WriteLine($"  buildings in a game {records.Sum(record => record.Built.Sum()) / players:F1}, most under way at once {Spread(records.SelectMany(record => record.MostUnderWay), "")}, "
            + $"gold at the end of a turn {records.Sum(record => record.Unused.Sum(unused => unused.Gold)) / (double)records.Sum(record => record.Unused.Sum(unused => unused.Turns)):F0}");
        foreach (BuildRecord.First first in Enum.GetValues<BuildRecord.First>())
        {
            int[] turns = [.. records.SelectMany(record => record.Firsts[first]).Where(turn => turn > 0)];
            Console.WriteLine($"  first {first,-18}{turns.Length * 100 / players,4:F0}% of players, on turn {Spread(turns, "")}");
        }

        PrintHealers(results);
        PrintWorkshops(results);
        PrintRawGoods(records);
        for (int moment = 0; moment < BuildRecord.Moments.Length; moment++)
        {
            (int Gold, int Built, int UnderWay)[] states = [.. records.SelectMany(record => Enumerable.Range(0, record.Built.Length).Select(player => record.States[moment, player])).OfType<(int, int, int)>()];
            if (states.Length == 0)
            {
                continue;
            }

            // Whoever is ahead then, in games that somebody has won. Equal ones say nothing.
            (int Leader, int Winner)[] strong = [.. Leaders(standing => standing.Strength)];
            (int Leader, int Winner)[] rich = [.. Leaders(standing => standing.Income)];
            (int Leader, int Winner)[] rural = [.. Leaders(standing => standing.Hamlets)];
            Console.WriteLine($"  turn {BuildRecord.Moments[moment],2}: gold {Spread(states.Select(state => state.Gold), ""),-14}built {states.Average(state => state.Built),4:F1}, under way {states.Average(state => state.UnderWay):F2}, "
                + $"whoever is stronger then wins {strong.Count(game => game.Leader == game.Winner)} of {strong.Length}, whoever earns more {rich.Count(game => game.Leader == game.Winner)} of {rich.Length}, "
                + $"whoever has more hamlets {rural.Count(game => game.Leader == game.Winner)} of {rural.Length}");

            IEnumerable<(int Leader, int Winner)> Leaders(Func<(int Strength, int Income, int Hamlets), int> worth) => results
                .Where(result => result.Winner is >= 0 && result.End >= BuildRecord.Moments[moment])
                .Select(result => (One: worth(result.Buildings.Standing[moment, 0]), Other: worth(result.Buildings.Standing[moment, 1]), Winner: result.Winner!.Value))
                .Where(game => game.One != game.Other).Select(game => (game.One > game.Other ? 0 : 1, game.Winner));
        }
    }

    /// <summary>
    /// When players can first work up raw goods of their hamlets, when they begin to build for it, and how long a building has to stand until
    /// it has earned its price. A computer player only begins what pays back soon, so the first of both says more about what it is worth.
    /// </summary>
    private static void PrintRawGoods(BuildRecord[] records)
    {
        Print("could work up more raw goods", record => record.FirstForRawGoods);
        Print("began a building for it", record => record.FirstBegunForRawGoods);

        void Print(string what, Func<BuildRecord, BuildRecord.Investment?[]> firstOf)
        {
            BuildRecord.Investment?[] all = [.. records.SelectMany(firstOf)];
            BuildRecord.Investment[] first = [.. all.OfType<BuildRecord.Investment>()];
            int[] turns = [.. first.Select(building => building.PaysBackIn).OfType<int>()];
            Console.WriteLine($"  {what,-30}{first.Length * 100.0 / Math.Max(1, all.Length),4:F0}% of players, first on turn {Spread(first.Select(building => building.Turn), "")}. "
                + $"Such a building pays back in {Spread(turns, "")} turns, in under 4 for {turns.Count(turn => turn < 4)}, in over 12 for {turns.Count(turn => turn > 12)}, never for {first.Length - turns.Length} of {first.Length}");
        }
    }

    /// <summary>
    /// Which workshops, Enchanters, taverns, spies and buildings for elite squads players have, with the halls and towers for them, and what they pay the first two for.
    /// Large armies need them, so long games say more about them than others.
    /// </summary>
    private void PrintWorkshops(Result[] results)
    {
        Result[] late = [.. results.Where(result => result.End >= GearRecord.Late)];
        foreach (string id in results[0].Gear.Stand.Keys.Select(id => _content.Buildings[id]).OrderBy(building => building.District, StringComparer.Ordinal).ThenBy(building => building.Id, StringComparer.Ordinal).Select(building => building.Id))
        {
            int[] turns = [.. results.SelectMany(result => result.Gear.Stand[id])];
            Console.WriteLine($"  {_content.Buildings[id].Name,-24}{turns.Count(turn => turn > 0) * 100.0 / Math.Max(1, turns.Length),5:F1}% of players, on turn {Spread(turns.Where(turn => turn > 0), "")}, "
                + $"in {late.Count(result => result.Gear.Stand[id].Any(turn => turn > 0))} of {late.Length} games that last {GearRecord.Late} turns");
        }

        Console.WriteLine($"  squads equipped by workshops {results.Average(result => result.Gear.Forged.Average()):F2}, steps {Shares(gear => gear.Steps)}"
            + $", enchanted {results.Average(result => result.Gear.Enchanted.Average()):F2}, steps {Shares(gear => gear.StepsEnchanted)}"
            + $", with better things on turn {GearRecord.Late} {GearRecord.Share(results.SelectMany(result => result.Gear.Worn))}");

        string Shares(Func<GearRecord, Dictionary<GearKind, int>> stepsOf)
        {
            int all = Math.Max(1, results.Sum(result => stepsOf(result.Gear).Values.Sum()));
            return string.Join(", ", Kit.Kinds.Select(kind => $"{kind.ToString().ToLowerInvariant()} {results.Sum(result => stepsOf(result.Gear)[kind]) * 100 / all}%"));
        }
    }

    /// <summary>Whoever loses a battle may need healers more, so who wins with them says less than games in which one of the players never builds any.</summary>
    private static void PrintHealers(Result[] results)
    {
        HealerRecord[] records = [.. results.Select(result => result.Healers)];
        double players = records.Sum(record => record.Stand.Length);
        int[] stand = [.. records.SelectMany(record => record.Stand).Where(turn => turn > 0)];
        int[] fallen = [.. records.SelectMany(record => record.Fallen).SelectMany(levels => levels)];
        int[] returned = [.. records.SelectMany(record => record.Returned).SelectMany(levels => levels)];
        Result[] uneven = [.. results.Where(result => result.Winner is >= 0 && result.Healers.Stand.Count(turn => turn > 0) == 1)];
        Console.WriteLine($"  healers {stand.Length * 100 / players:F0}% of players, on turn {Spread(stand, "")}, armies healed {records.Sum(record => record.Healed.Sum()) / players:F1}, "
            + $"whoever alone has any wins {uneven.Count(result => result.Healers.Stand[result.Winner!.Value] > 0)} of {uneven.Length}");
        Console.WriteLine($"  champions lost {fallen.Length / players:F2}, of level {Spread(fallen, "")}, brought back {returned.Length / players:F2}, of level {Spread(returned, "")}, "
            + $"players who have brought back any {records.Sum(record => record.Returned.Count(levels => levels.Count > 0)) * 100 / players:F0}%");
    }
}
