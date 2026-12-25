using System.Diagnostics;
using Covenant.Core.Balance;
using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <summary>
/// The mana of a spell is what one cast of it is worth. What a faith knows has to be worth as much as what the others know.
/// </summary>
/// <param name="edge">See <see cref="Appraiser.EdgeOfTenPercent"/>.</param>
internal sealed class SpellReport(GameContent content, IReadOnlyList<UnitDef> troops, int edge)
{
    /// <summary>Percent by which a spell may be worth more or less than its mana, and by which a faith may get less than another one.</summary>
    private const int Tolerance = 20;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    /// <summary>Every faith is measured with the same champion, so that only its spells count.</summary>
    private readonly UnitDef _caster = Casters.Of(content);

    /// <summary>All that teaches spells, and null for those that need no library.</summary>
    private readonly string?[] _libraries =
        [null, .. content.Spells.Values.Select(spell => spell.Building).OfType<string>().Distinct().OrderBy(library => content.Buildings[library].Tier).ThenBy(library => library, StringComparer.Ordinal)];

    /// <param name="battles">For one cast of every spell.</param>
    /// <param name="faithBattles">For all that a faith knows with each library.</param>
    /// <param name="ids">Of the only spells, elements and faiths that count. Empty for all of them.</param>
    /// <param name="others">Other numbers to try for each of those spells, see <see cref="Numbers.With"/>.</param>
    public void Print(int battles, int faithBattles, IReadOnlyCollection<string> ids, IReadOnlyList<string> others, List<string> problems)
    {
        Stopwatch watch = Stopwatch.StartNew();
        ManaWorth[][] books = PrintFaiths(faithBattles, ids, problems, out SpellDef[][][] known);
        PrintSpells(battles, ids, [.. books.SelectMany((row, faith) => row.Select((worth, library) => (known[faith][library], worth)))], faithBattles, problems);
        PrintOthers(battles, ids, others);
        Console.WriteLine($"Spells measured in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    private void PrintSpells(int battles, IReadOnlyCollection<string> ids, IReadOnlyList<(SpellDef[] Known, ManaWorth Worth)> books, int bookBattles, List<string> problems)
    {
        SpellDef[] spells = [.. content.Spells.Values.Where(spell => ids.Count == 0 || ids.Contains(spell.Id) || ids.Contains(spell.Element))
            .OrderBy(spell => spell.Element, StringComparer.Ordinal).ThenBy(spell => Array.IndexOf(_libraries, spell.Building)).ThenBy(spell => spell.Id, StringComparer.Ordinal)];
        ManaWorth[] worth = new ManaWorth[spells.Length];
        Parallel.For(0, spells.Length, Threads, row => worth[row] = Measure(spells[row].Mana, [spells[row]], battles));
        Console.WriteLine($"Spells: gold that one cast is worth to a champion of level 1, from {battles} battles, how often one of them came about,");
        Console.WriteLine("and how often a battle sees the spell from a champion who has all libraries of a faith that knows it.");
        for (int row = 0; row < spells.Length; row++)
        {
            SpellDef spell = spells[row];
            Console.WriteLine($"{spell.Id,-26}{spell.Mana,7} mana{worth[row].Gold,7} gold +-{worth[row].Error,2}{Share(worth[row], spell, battles),7}%{Seen(spell),7}%");
            if (Math.Abs(worth[row].Gold - spell.Mana) * 100 > spell.Mana * Tolerance)
            {
                problems.Add($"{spell.Id} costs {spell.Mana} mana but is worth {worth[row].Gold} gold.");
            }
        }

        string Seen(SpellDef spell)
        {
            int[] shares = [.. books.Where(book => book.Known.Contains(spell) && book.Known.Any(other => other.Building == _libraries[^1])).Select(book => Share(book.Worth, spell, bookBattles))];
            return shares.Length == 0 ? "-" : $"{shares.Sum() / shares.Length}";
        }

        static int Share(ManaWorth worth, SpellDef spell, int battles) => worth.Casts.GetValueOrDefault(spell.Id) * 100 / battles;
    }

    private void PrintOthers(int battles, IReadOnlyCollection<string> ids, IReadOnlyList<string> others)
    {
        (SpellDef Spell, string Name)[] rows = [.. content.Spells.Values.Where(spell => others.Count > 0 && ids.Contains(spell.Id)).OrderBy(spell => spell.Id, StringComparer.Ordinal)
            .SelectMany(spell => others.Select(other => (Numbers.With(spell, other), $"{spell.Name}, {other}")).Prepend((spell, spell.Name)))];
        (ManaWorth Once, ManaWorth All)[] worth = new (ManaWorth, ManaWorth)[rows.Length];
        Parallel.For(0, rows.Length, Threads, row => worth[row] = (Measure(rows[row].Spell.Mana, [rows[row].Spell], battles), Measure(_caster.Mana, [rows[row].Spell], battles)));
        for (int row = 0; row < rows.Length; row++)
        {
            Console.WriteLine($"{rows[row].Name,-70}{worth[row].Once.Gold,5} +-{worth[row].Once.Error}, for all {_caster.Mana} mana{worth[row].All.Gold,5} +-{worth[row].All.Error}");
        }
    }

    private ManaWorth[][] PrintFaiths(int battles, IReadOnlyCollection<string> ids, List<string> problems, out SpellDef[][][] known)
    {
        FaithDef[] faiths = [.. content.Faiths.Values.Where(faith => (ids.Count == 0 || ids.Contains(faith.Id)) && content.SpellsOf(faith.Id).Count > 0).OrderBy(faith => faith.Id, StringComparer.Ordinal)];
        IReadOnlyList<BuildingDef>[] standing = [.. _libraries.Select(library => library is null ? [] : content.NeededFor(content.Buildings[library], []))];
        SpellDef[][][] books = [.. faiths.Select(faith => standing.Select(built => content.SpellsOf(faith.Id)
            .Where(spell => spell.Building is not { } library || built.Contains(content.Buildings[library])).ToArray()).ToArray())];
        ManaWorth[][] worth = [.. faiths.Select(_ => new ManaWorth[_libraries.Length])];
        Parallel.For(0, faiths.Length * _libraries.Length, Threads, cell =>
        {
            (int faith, int library) = Math.DivRem(cell, _libraries.Length);
            if (FirstLike(faith, library) == faith)
            {
                int mana = Combat.ManaOf(content.Rules, _caster, 1, standing[library].Sum(building => building.Mana));
                worth[faith][library] = Measure(mana, books[faith][library], battles);
            }
        });
        for (int cell = 0; cell < faiths.Length * _libraries.Length; cell++)
        {
            (int faith, int library) = Math.DivRem(cell, _libraries.Length);
            worth[faith][library] = worth[FirstLike(faith, library)][library];
        }

        // Many faiths know the same spell without a library. It is measured once for all of them.
        int FirstLike(int faith, int library) => Array.FindIndex(books, book => book[library].SequenceEqual(books[faith][library]));

        known = books;
        if (faiths.Length == 0)
        {
            return worth;
        }

        string[] titles = [.. _libraries.Select(library => library is null ? "No library" : content.Buildings[library].Name)];
        Console.WriteLine($"Faiths: gold that all mana of a champion of level 1 is worth with the spells of each library, from {battles} battles.");
        Console.WriteLine($"{"faith",-26}" + string.Concat(titles.Select(title => $"{title,20}")));
        for (int row = 0; row < faiths.Length; row++)
        {
            Console.WriteLine($"{faiths[row].Id,-26}" + string.Concat(worth[row].Select(cell => $"{$"{cell.Gold} +-{cell.Error}",20}")));
        }

        for (int library = 0; library < _libraries.Length; library++)
        {
            (int least, int most) = (worth.Min(row => row[library].Gold), worth.Max(row => row[library].Gold));
            if ((most - least) * 100 > most * Tolerance)
            {
                problems.Add($"{titles[library]}: {NameOf(least)} gets {least} gold out of its mana, and {NameOf(most)} {most}.");
            }

            string NameOf(int gold) => faiths[Array.FindIndex(worth, row => row[library].Gold == gold)].Name;
        }

        return worth;
    }

    private ManaWorth Measure(int mana, IReadOnlyList<SpellDef> spells, int battles) =>
        Appraiser.WorthOfMana(content.Rules, _caster with { Mana = mana }, spells, troops, battles, edge, seed: 1);
}
