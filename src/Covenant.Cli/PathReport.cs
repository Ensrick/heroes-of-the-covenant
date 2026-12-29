using System.Diagnostics;
using Covenant.Content;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>
/// What each path is worth to the army that a player leads when somebody takes it, in gold. Two equal armies fight, and the only difference between
/// them is that a champion of one of them is on a path. Beside that stands what a computer player thinks of it, which also counts what no battle shows.
/// </summary>
internal sealed class PathReport(GameContent content, IReadOnlyList<UnitDef> troops)
{
    /// <summary>Squads in each army, with the champions.</summary>
    private const int Squads = 10;

    /// <summary>For what the computer counts. Half of all games end about 20 turns later.</summary>
    private const int Turn = 15;

    private const int Draws = 40;

    private static readonly int[] Levels = [4, 8];

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    /// <summary>One of each class, the one whom players can recruit.</summary>
    private readonly UnitDef[] _champions = [.. content.Paths.Values.Select(path => path.Units[^1]).Distinct().Order(StringComparer.Ordinal).Select(id => content.Units[id])];

    private readonly FaithDef[] _faiths = [.. content.Faiths.Values.Where(faith => content.SpellsOf(faith.Id).Count > 0).OrderBy(faith => faith.Id, StringComparer.Ordinal)];

    private sealed record Row(PathDef Path, int Steps, int Level, bool IsAlone);

    public void Print(int battles)
    {
        Stopwatch watch = Stopwatch.StartNew();
        Row[] rows =
        [
            .. from path in content.Paths.Values.OrderBy(path => path.Id, StringComparer.Ordinal)
               from steps in ((int[])[1, path.Steps.Count]).Distinct()
               from level in Levels
               from isAlone in (bool[])[false, true]
               select new Row(path, steps, level, isAlone),
        ];
        (int Gold, int Error)[] worth = new (int, int)[rows.Length];
        Parallel.For(0, rows.Length, Threads, row => worth[row] = Appraiser.WorthOfDifference(content.Rules, (number, isOnPath) => ArmyFor(rows[row], number, isOnPath), battles, seed: 1));

        Console.WriteLine($"Paths: gold that they are worth in a battle between two armies of {Squads} squads, from {battles} battles each. \"With all\" is an army with a champion of each class,");
        Console.WriteLine("\"alone\" one whose only champion is on the path. Champions have the level of the column, all others level 1. Mages know the first spells of a faith.");
        Console.WriteLine("Then what a computer player counts for a champion in the army with all: in battle, and on the map. It takes a path for as much as both together, twice.");
        Console.WriteLine($"{"path",-20}{"steps",6}" + string.Concat(Levels.Select(level => $"{$"level {level}: with all",22}{"alone",12}{"counted",10}{"map",6}")));
        foreach (IGrouping<(string Name, int Steps), int> line in Enumerable.Range(0, rows.Length).GroupBy(row => (rows[row].Path.Name, rows[row].Steps)))
        {
            Console.Write($"{line.Key.Name,-20}{line.Key.Steps,6}");
            foreach (int[] both in line.Chunk(2))
            {
                (long inBattle, long onTheMap) = CountedFor(rows[both[0]]);
                Console.Write($"{Written(both[0]),22}{Written(both[1]),12}{inBattle,10}{onTheMap,6}");
            }

            Console.WriteLine();
        }

        Console.WriteLine($"Paths measured in {watch.Elapsed.TotalSeconds:F0} s.");

        string Written(int row) => $"{worth[row].Gold} +-{worth[row].Error}";
    }

    /// <summary>The champion comes first. The same number gives the same others, on both sides and for every path of a class.</summary>
    private UnitDef[] UnitsFor(Row row, int number)
    {
        UnitDef champion = content.Units[row.Path.Units[^1]];
        Rng dice = Rng.ForPurpose(1, "path", number);
        UnitDef[] champions = [champion, .. _champions.Where(other => other != champion && !row.IsAlone)];
        return [.. champions, .. Enumerable.Range(0, Squads - champions.Length).Select(_ => troops[dice.Next(troops.Count)])];
    }

    private IReadOnlyList<SquadSetup> ArmyFor(Row row, int number, bool isOnPath)
    {
        SpellDef[] spells = _faiths.Length == 0 ? [] : [.. content.SpellsOf(_faiths[number % _faiths.Length].Id).Where(spell => spell.Building is null)];
        return [.. Duels.Setups(UnitsFor(row, number), spells).Select((squad, index) =>
        {
            if (squad.Unit.Role != UnitRole.Champion)
            {
                return squad;
            }

            bool hasPath = isOnPath && index == 0;
            int mana = squad.Unit.Mana == 0 ? 0 : squad.Unit.Mana + (hasPath ? content.ManaOf(row.Path.Id, row.Steps) : 0);
            return squad with
            {
                Level = row.Level,
                FigureHealth = [.. squad.FigureHealth.Select(health => Combat.AtLevel(content.Rules, squad.Unit, health, row.Level))],
                Mana = Combat.AtLevel(content.Rules, squad.Unit, mana, row.Level),
                Abilities = hasPath ? content.AbilitiesOf(squad.Unit, row.Path.Id, row.Steps) : content.AbilitiesOf(squad.Unit),
            };
        })];
    }

    private (long InBattle, long OnTheMap) CountedFor(Row row)
    {
        Campaign campaign = MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(players: 2), content.ReadyMadeFactions()), 1).StartCampaign(content, 1, humanStart: null);
        campaign.State.Turn = Turn;
        Army army = campaign.State.Armies.First(army => army.Owner == 0);
        long inBattle = 0;
        long onTheMap = 0;
        for (int number = 0; number < Draws; number++)
        {
            army.Squads.Clear();
            army.Squads.AddRange(UnitsFor(row, number).Select((unit, index) => Squad.Fresh(content, 1000 + index, unit.Id, unit.Role == UnitRole.Champion ? row.Level : 1)));
            (long battle, long map) = PathLots.Measure(campaign, army, army.Squads[0], row.Path, row.Steps);
            (inBattle, onTheMap) = (inBattle + battle, onTheMap + map);
        }

        return (inBattle / Draws, onTheMap / Draws);
    }
}
