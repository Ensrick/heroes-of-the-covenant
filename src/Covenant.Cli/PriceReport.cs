using System.Diagnostics;
using Covenant.Content;
using Covenant.Core.Balance;
using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <summary>What single units are worth next to their price, for whoever changes the numbers of a few and does not want to wait for the whole balance report.</summary>
internal static class PriceReport
{
    /// <summary>So much of its price a unit can be off, in percent, before it is marked. The balance report has the same limit.</summary>
    private const int Tolerance = 10;

    /// <summary>With more battles than nine units take in two minutes, it says how to do it in parts.</summary>
    private const int Many = 9 * 400;

    /// <param name="options">How many battles, the ids of units or their beginnings, and the folders of packs.</param>
    /// <returns>What is wrong with them, or null.</returns>
    public static string? Print(string[] options)
    {
        bool hasNumber = options.Length > 0 && int.TryParse(options[0], out _);
        int battles = hasNumber ? int.Parse(options[0]) : 400;
        string[] packs = [.. options.Where(option => File.Exists(Path.Combine(option, "pack.json")))];
        string[] beginnings = [.. options.Skip(hasNumber ? 1 : 0).Except(packs)];
        GameContent content = ContentLoader.Load(packs.Length > 0 ? packs : ContentLoader.PacksIn("content"));
        UnitDef[] all = [.. content.Units.Values.Where(unit => unit.Role != UnitRole.Champion).OrderBy(unit => unit.Id, StringComparer.Ordinal)];
        string[] unknown = [.. beginnings.Where(beginning => !Array.Exists(all, unit => IsMeant(unit, beginning)))];
        if (battles < 2 || beginnings.Length == 0 || unknown.Length > 0)
        {
            return battles < 2 ? "It takes at least two battles, one from each side."
                : beginnings.Length == 0 ? "Name the units: whole ids like base:archer, or how several of them begin, like base:elf-."
                : $"No unit but champions has an id that begins with {string.Join(" or ", unknown)}.";
        }

        UnitDef[] units = [.. all.Where(unit => Array.Exists(beginnings, beginning => IsMeant(unit, beginning)))];
        UnitDef[] troops = [.. all.Where(unit => unit.Conventional && TypeOf(unit) == unit).OrderBy(unit => unit.Price).ThenBy(unit => unit.Id, StringComparer.Ordinal)];
        Stopwatch watch = Stopwatch.StartNew();
        if ((long)units.Length * battles > Many)
        {
            Console.WriteLine($"{units.Length} units with {battles} battles each take a while. Name fewer of them at a time to do it in parts: the numbers stay the same.");
        }

        int edge = Appraiser.EdgeOfTenPercent(content.Rules, troops, battles: 400, seed: 1);
        int[] worth = new int[units.Length];

        // The version of a race has the id of its type here, and so the same battles as in the balance report.
        Parallel.For(0, units.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, number =>
            worth[number] = Appraiser.WorthOf(content.Rules, units[number] with { Id = TypeOf(units[number]).Id }, troops, battles, edge, seed: 1));
        Console.WriteLine($"Worth: gold, from {battles} battles between mixed armies of equal price. The value is a first estimate from the numbers of a unit. It is no gold and only tells units from each other.");
        Console.WriteLine($"{"unit",-34}{"figures",8}{"price",7}{"value",7}{"worth",7}{"off",7}");
        for (int number = 0; number < units.Length; number++)
        {
            UnitDef unit = units[number];
            int off = worth[number] - unit.Price;
            string mark = Math.Abs(off) * 100 <= unit.Price * Tolerance ? string.Empty : off > 0 ? "  too cheap" : "  too expensive";
            Console.WriteLine($"{unit.Id,-34}{unit.Figures,8}{unit.Price,7}{PointValue.Of(content.Rules, unit),7}{worth[number],7}{100m * off / unit.Price,6:+0;-0;0}%{mark}");
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
        return null;

        static bool IsMeant(UnitDef unit, string beginning) => unit.Id.StartsWith(beginning, StringComparison.Ordinal);

        // Itself for everybody who is no version of a type.
        UnitDef TypeOf(UnitDef unit) => unit.Race is null || content.Races[unit.Race].Traits is null ? unit
            : Array.Find(all, type => type.Conventional && type.Race is { } race && content.Races[race].Traits is null && content.Races[unit.Race].VersionOf(type.Id) == unit.Id)!;
    }
}
