using System.Diagnostics;
using Covenant.Content;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

const string Usage = """
    covenant validate [content folder]           Check every content file and map.
    covenant balance [content folder]            Print prices and one-on-one results for all units.
    covenant play <map file> [seed] [turns]      Let computer players play a whole campaign.
    """;

try
{
    return args switch
    {
        ["validate", .. string[] rest] => Validate(rest.FirstOrDefault() ?? "content/base"),
        ["balance", .. string[] rest] => Balance(rest.FirstOrDefault() ?? "content/base"),
        ["play", string map, .. string[] rest] => Play(map, rest),
        _ => Fail(Usage),
    };
}
catch (ContentException error)
{
    return Fail(error.Message);
}

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 1;
}

static int Validate(string folder)
{
    GameContent content = ContentLoader.Load(folder);
    int maps = 0;
    foreach (string file in Directory.EnumerateFiles(Path.Combine(folder, "maps"), "*.map.json"))
    {
        MapFile.Load(file, content);
        maps++;
    }

    Console.WriteLine($"OK: {content.Faiths.Count} faiths, {content.Terrains.Count} terrains, {content.Units.Count} units, {maps} maps.");
    return 0;
}

static int Balance(string folder)
{
    const int Battles = 40;
    const int Squads = 3;
    GameContent content = ContentLoader.Load(folder);
    List<UnitDef> units = [.. content.Units.Values.OrderBy(unit => PointValue.Of(content.Rules, unit)).ThenBy(unit => unit.Id, StringComparer.Ordinal)];
    Console.WriteLine($"Value, and average margin in percent of {Battles} battles of {Squads} squads each. Positive: the row wins.");
    Console.WriteLine($"{"unit",-26}{"value",7} |" + string.Concat(units.Select(unit => $"{unit.Glyph,5}")));
    Stopwatch watch = Stopwatch.StartNew();
    long ticks = 0;
    string[] lines = new string[units.Count];
    Parallel.For(0, units.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, row =>
    {
        string cells = string.Empty;
        foreach (UnitDef opponent in units)
        {
            DuelResult result = Duels.Play(
                content.Rules, [.. Enumerable.Repeat(units[row], Squads)], [.. Enumerable.Repeat(opponent, Squads)], Battles, seed: 1);
            Interlocked.Add(ref ticks, (long)result.AverageTicks * Battles);
            cells += $"{result.Margin / 100,5}";
        }

        lines[row] = $"{units[row].Id,-26}{PointValue.Of(content.Rules, units[row]),7} |{cells}";
    });
    Array.ForEach(lines, Console.WriteLine);
    int battles = units.Count * units.Count * Battles;
    Console.WriteLine($"{battles} battles, average {ticks / battles / Battle.TicksPerSecond} s long, simulated in {watch.Elapsed.TotalSeconds:F1} s.");
    return 0;
}

static int Play(string file, string[] options)
{
    ulong seed = options.Length > 0 ? ulong.Parse(options[0]) : 1;
    int turns = options.Length > 1 ? int.Parse(options[1]) : 100;
    string folder = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(file)))!;
    GameContent content = ContentLoader.Load(folder);
    Campaign campaign = MapFile.Load(file, content).StartCampaign(content, seed, humanFaith: null);
    while (campaign.State.Winner is null && campaign.State.Turn <= turns)
    {
        int turn = campaign.State.Turn;
        foreach (CampaignEvent happened in CampaignAi.PlayTurn(campaign))
        {
            if (happened is BattleResolved or PlayerDefeated or CampaignWon or ArmyDestroyed)
            {
                Console.WriteLine($"turn {turn}: {happened}");
            }
        }
    }

    Console.WriteLine($"Ended on turn {campaign.State.Turn}, winner {campaign.State.Winner?.ToString() ?? "none"}, state {campaign.State.Hash():x16}.");
    return 0;
}
