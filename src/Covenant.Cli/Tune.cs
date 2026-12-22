using System.Collections.Frozen;
using Covenant.Content;
using Covenant.Core.Balance;
using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <summary>
/// For the time in which the numbers of customs are looked for. It goes away before this is merged. Every row is like
/// "norse|human+human+human|infantry:attack=1000;deep:armour=3", and all rows fight against humans without any of it.
/// </summary>
internal static class Tune
{
    private const int Seeds = 8;

    public static int Run(int battles, IReadOnlyList<string> arguments)
    {
        GameContent open = ContentLoader.Load(ContentLoader.PacksIn("content"));
        bool isMatrix = arguments[0] == "matrix";
        UnitDef[] types = [.. open.Units.Values.Where(unit => unit.Conventional && open.Races[unit.Race!].Traits is null).OrderBy(unit => unit.Price).ThenBy(unit => unit.Id, StringComparer.Ordinal)];
        int edge = Appraiser.EdgeOfTenPercent(open.Rules, types, 2000, 1);
        FactionDef plain = open.Factions.Values.First() with { Culture = "a:plain", Races = ["base:human", "base:human", "base:human"] };
        (string Name, FactionDef Faction, CultureDef Culture, Dictionary<string, SquadChange> Deeper)[] rows = [.. arguments.Where(row => row.Contains('|')).Select(Parse)];
        if (isMatrix)
        {
            (int Row, int Column)[] pairs = [.. from row in Enumerable.Range(0, rows.Length) from column in Enumerable.Range(0, rows.Length) where row < column select (row, column)];
            string[] lines = new string[pairs.Length];
            Parallel.For(0, pairs.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, pair => lines[pair] = Measure(rows[pairs[pair].Row], rows[pairs[pair].Column], types));
            Array.ForEach(lines, Console.WriteLine);
            return 0;
        }

        var none = (Name: "plain", Faction: plain, Culture: new CultureDef("a:plain", "plain", []), Deeper: new Dictionary<string, SquadChange>());
        string[] results = new string[rows.Length];
        Parallel.For(0, rows.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, row => results[row] = Measure(rows[row], none, types)
            + Measure(rows[row], none, [.. types.Where(type => type.Role == UnitRole.Infantry)])[^16..] + Measure(rows[row], none, [.. types.Where(type => type.Role == UnitRole.Cavalry)])[^16..]
            + Measure(rows[row], none, [.. types.Where(type => type.Role == UnitRole.Missile)])[^16..]);
        Console.WriteLine($"Percent better, of nine types, infantry, riders, shooters. Edge {edge}.");
        Array.ForEach(results, Console.WriteLine);
        return 0;

        string Measure((string Name, FactionDef Faction, CultureDef Culture, Dictionary<string, SquadChange> Deeper) one,
            (string Name, FactionDef Faction, CultureDef Culture, Dictionary<string, SquadChange> Deeper) other, UnitDef[] among)
        {
            GameContent content = open with
            {
                Cultures = new[] { one.Culture, other.Culture }.DistinctBy(culture => culture.Id).ToFrozenDictionary(culture => culture.Id),
                Races = one.Name.StartsWith("real", StringComparison.Ordinal) ? open.Races : open.Races.Values.Select(race => race with
                {
                    Deeper = one.Deeper.TryGetValue(race.Id, out SquadChange? change) || other.Deeper.TryGetValue(race.Id, out change) ? [change, change] : null,
                }).Append(new RaceDef("best", "Best", open.Races.Values.First(race => race.Traits is not null).Traits)).ToFrozenDictionary(race => race.Id),
            };

            // "elf@health=9400,shot=9600" is a race with other traits, and "best" has the riders of dwarves and everything else of elves.
            Dictionary<string, UnitDef> units = new(open.Units);
            foreach (UnitDef type in types)
            {
                foreach (RaceDef race in open.Races.Values.Where(race => race.Traits is not null))
                {
                    Dictionary<string, int> instead = one.Name.Contains('@') && one.Faction.Races[0] == race.Id
                        ? one.Name.Split('@')[1].Split(',').Select(number => number.Split('=')).ToDictionary(pair => pair[0], pair => int.Parse(pair[1])) : [];
                    RaceTraits traits = race.Traits! with
                    {
                        Health = instead.GetValueOrDefault("health", race.Traits.Health),
                        Blow = instead.GetValueOrDefault("blow", race.Traits.Blow),
                        Shot = instead.GetValueOrDefault("shot", race.Traits.Shot),
                        Interval = instead.GetValueOrDefault("interval", race.Traits.Interval),
                        Accuracy = instead.GetValueOrDefault("accuracy", race.Traits.Accuracy),
                    };
                    units[race.VersionOf(type.Id)] = (race with { Traits = traits }).VersionOf(type);
                }

                if (content.Races.TryGetValue("best", out RaceDef? best))
                {
                    units[best.VersionOf(type.Id)] = units[open.Races[type.Role == UnitRole.Cavalry ? "base:dwarf" : "base:elf"].VersionOf(type.Id)];
                }
            }

            content = content with { Units = units.ToFrozenDictionary() };
            if (one.Name.StartsWith("types", StringComparison.Ordinal))
            {
                return $"{one.Name,-40}" + string.Concat(types.Select(type =>
                    $"{type.Glyph,4}{Appraiser.WorthOf(open.Rules, units[open.Races[one.Faction.Races[0]].VersionOf(type.Id)] with { Id = type.Id }, types, 400, edge, seed: 1) * 100 / type.Price,4}")) + new string(' ', 16);
            }

            double[] leads = [.. Enumerable.Range(0, Seeds).Select(seed => Lead(content, one.Faction, other.Faction, among, battles / Seeds, edge, (ulong)(1000 * seed) + 7) / 100.0)];
            double mean = leads.Average();
            double error = Math.Sqrt(leads.Sum(lead => (lead - mean) * (lead - mean)) / Seeds / (Seeds - 1));
            return $"{one.Name,-40} {other.Name,-10}{mean,8:F2} +- {error,4:F2}";
        }

        static int Lead(GameContent content, FactionDef one, FactionDef other, UnitDef[] among, int battles, int edge, ulong seed) => other.Culture == "a:plain"
            ? Appraiser.LeadOf(content, one, among, battles, edge, seed)
            : Appraiser.LeadOf(content, one, among, battles, edge, seed) - Appraiser.LeadOf(content, other, among, battles, edge, seed);

        (string, FactionDef, CultureDef, Dictionary<string, SquadChange>) Parse(string row)
        {
            string[] parts = row.Split('|');
            string[] picks = [.. parts[1].Split('+').Select(race => race == "best" ? race : "base:" + race)];
            List<CustomDef> customs = [];
            Dictionary<string, SquadChange> deeper = [];
            foreach (string[] halves in parts[2].Split(';', StringSplitOptions.RemoveEmptyEntries).Select(part => part.Split(':')))
            {
                Dictionary<string, int> numbers = halves[1].Split(',').Select(number => number.Split('=')).ToDictionary(pair => pair[0], pair => int.Parse(pair[1]));
                SquadChange change = new(
                    numbers.GetValueOrDefault("speed"), numbers.GetValueOrDefault("attack"), numbers.GetValueOrDefault("armour"), numbers.GetValueOrDefault("interval"), numbers.GetValueOrDefault("range"));
                if (halves[0] == "deep")
                {
                    deeper[picks[0]] = change;
                }
                else
                {
                    customs.Add(new CustomDef(change, halves[0] == "all" ? null : Enum.Parse<UnitRole>(halves[0], ignoreCase: true)));
                }
            }

            return (parts[0], plain with { Culture = "a:" + parts[0], Races = picks }, new CultureDef("a:" + parts[0], parts[0], [], Customs: customs), deeper);
        }
    }
}
