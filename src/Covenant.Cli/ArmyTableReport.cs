using System.Diagnostics;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>
/// Finds out which armies beat which. Armies that somebody would think of fight each against each for the same gold. If one of them has no
/// answer, there is nothing to think about in the game. Captains lead on both sides.
/// </summary>
internal sealed class ArmyTableReport(GameContent content, IReadOnlyList<UnitDef> troops)
{
    /// <summary>Whoever wins less than this of 100 battles against somebody has met an answer.</summary>
    private const int Answered = 40;

    /// <summary>An army belongs to the mixture once it is more than this many percent of it.</summary>
    private const int Belongs = 5;

    /// <summary>So many tables that differ from the one found only by the luck of the dice say how sure a mixture is.</summary>
    private const int Doubles = 100;

    /// <summary>What wins at least so much against a mixture, in basis points, beats it by more than luck.</summary>
    private const int Beaten = 5300;

    /// <summary>After so many armies the search ends in any case.</summary>
    private const int MostRounds = 12;

    /// <summary>No two parts of the report use the same battles.</summary>
    private const int FarFromOthers = 100_000;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    private readonly UnitDef[] _champions = [.. content.Units.Values.Where(unit => unit.Role == UnitRole.Champion).OrderBy(unit => unit.Id, StringComparer.Ordinal)];
    private readonly FaithDef[] _faiths = [.. content.Faiths.Values.Where(faith => content.SpellsOf(faith.Id).Count > 0).OrderBy(faith => faith.Id, StringComparer.Ordinal)];

    /// <summary>What an ordinary squad costs on average.</summary>
    private readonly int _usualPrice = troops.Sum(unit => unit.Price) / troops.Count;

    /// <param name="Word">With this it is the only one that somebody asks for.</param>
    /// <param name="Squads">The gold is enough for so many ordinary squads.</param>
    /// <param name="Slots">See <see cref="Battle.Slots"/>. Null in the open.</param>
    private sealed record Size(string Word, int Squads, int? Slots);

    /// <summary>In the open, everybody fights. At a place like a hamlet, twice as many as have room come.</summary>
    private static readonly Size[] Sizes = [new("small", 6, null), new("large", 12, null), new("crowded", 12, 6)];

    /// <summary>Spells and abilities change who beats whom, so there is a table without them and one with them.</summary>
    private const string WithChampions = "champions";
    private static readonly string[] Kinds = ["troops", WithChampions];

    /// <summary>These take much longer than a table, so they are only made for whoever asks for them.</summary>
    private const string Answers = "answers";
    private const string Search = "search";

    /// <param name="Name">What it is called in the table.</param>
    /// <param name="Draw">Its squads for some gold.</param>
    private sealed record Entry(string Name, Func<int, Rng, UnitDef[]> Draw);

    public void Print(int battles, IReadOnlyList<string> parts)
    {
        Stopwatch watch = Stopwatch.StartNew();
        battles = Math.Max(2, battles / 2 * 2);
        Entry[] armies = [.. Recipe.Sensible(troops).Select(recipe => new Entry(recipe.Name, recipe.Draw)), new Entry("drawn by lot", (gold, dice) => Recipe.ForGold(Appraiser.Draw(troops, gold, dice), gold))];
        Size[] sizes = [.. Sizes.Where(size => IsWanted(size.Word, Sizes.Select(other => other.Word)))];
        Console.WriteLine($"Armies for the same gold, each against each, {battles} battles for every pair, half of them with the sides swapped. Captains lead both. An army of several kinds has as much gold in each of them unless it says something else.");
        Console.WriteLine($"The numbers are battles won out of 100, and one that nobody wins counts half. Chance moves them by {50 / Math.Sqrt(battles):F1}, in one case of three by more.");
        foreach (Size size in sizes)
        {
            foreach (string kind in Kinds.Where(kind => IsWanted(kind, Kinds)))
            {
                int[][] won = PrintTable(armies, size, hasChampions: kind == WithChampions, battles);
                if (parts.Contains(Answers))
                {
                    PrintAnswers(armies, size, hasChampions: kind == WithChampions, battles);
                }

                if (parts.Contains(Search))
                {
                    PrintSearch(armies, won, size, hasChampions: kind == WithChampions, battles);
                }
            }
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");

        // Without any word of a group it is all of them.
        bool IsWanted(string word, IEnumerable<string> group) => parts.Contains(word) || !group.Any(parts.Contains);
    }

    private int[][] PrintTable(Entry[] armies, Size size, bool hasChampions, int battles)
    {
        int gold = size.Squads * _usualPrice;
        Console.WriteLine();
        Console.WriteLine($"{gold} gold for each army, as much as {size.Squads} ordinary squads cost on average. {(size.Slots is { } slots ? $"{slots} squads of each side fight at once, the strongest first." : "Everybody fights at once.")}"
            + $" {(hasChampions ? "Both sides have the same champion on top, drawn by lot, with abilities and the first spells of the same faith." : "There are no champions.")}");
        int[][] won = Meet(armies, size, hasChampions, battles);
        int[] shares = Mixture.Unbeaten(won);
        int[][] others = [.. Enumerable.Range(0, Doubles).Select(number => Mixture.Unbeaten(ByLuck(won, battles, Rng.ForPurpose(1, "tables", number)), rounds: 20_000))];
        int[] against = Mixture.Against(won, shares);
        int width = armies.Max(army => army.Name.Length) + 2;
        Console.WriteLine($"{string.Empty,2}{"army".PadRight(width)}{"squads",7} |{string.Concat(armies.Select((_, column) => $"{Letter(column),4}"))} |{"average",8}  {"worst meeting",-14} |{"mixture",8} {"by luck",-10}{"against it",10}");
        for (int row = 0; row < armies.Length; row++)
        {
            int[] rest = [.. Enumerable.Range(0, armies.Length).Where(column => column != row)];
            int worst = rest.MinBy(column => won[row][column]);
            int[] byLuck = [.. others.Select(mixture => mixture[row]).Order()];
            Console.WriteLine($"{Letter(row),-2}{armies[row].Name.PadRight(width)}{SquadsOf(armies[row], gold),7:F1} |{string.Concat(won[row].Select((wins, column) => column == row ? "   -" : $"{wins / 100.0,4:F0}"))} |"
                + $"{rest.Average(column => won[row][column]) / 100,8:F1}  {$"{won[row][worst] / 100.0:F0} against {Letter(worst)}",-14} |{shares[row] / 100.0,7:F0}% {$"{byLuck[Doubles / 10] / 100.0:F0} to {byLuck[Doubles * 9 / 10] / 100.0:F0}%",-10}{against[row] / 100.0,10:F1}");
        }

        string[] unanswered = [.. Enumerable.Range(0, armies.Length).Where(row => won[row].All(wins => wins >= Answered * 100)).Select(row => armies[row].Name)];
        Console.WriteLine($"Nobody can beat this mixture: {string.Join(", ", shares.Index().Where(share => share.Item > Belongs * 100).OrderByDescending(share => share.Item).Select(share => $"{share.Item / 100.0:F0}% of {Letter(share.Index)}"))}. "
            + $"{shares.Count(share => share > Belongs * 100)} armies have more than {Belongs}% in it, and {others.Average(mixture => mixture.Count(share => share > Belongs * 100)):F1} on average with other luck.");
        Console.WriteLine(unanswered.Length == 0 ? $"Each army wins less than {Answered} of 100 against at least one other." : $"Without any meeting under {Answered} of 100: {string.Join("; ", unanswered)}.");
        return won;
    }

    /// <summary>Somebody who knows whom they will meet can think of far more armies than a dozen. This finds the best answers of all to each army.</summary>
    private void PrintAnswers(Entry[] armies, Size size, bool hasChampions, int battles)
    {
        Console.WriteLine($"The best answers to each army, out of all whose gold is shared out in quarters. How many of 100 battles they win:");
        foreach (Entry army in armies)
        {
            Console.WriteLine($"  {army.Name}: {string.Join("; ", BestAnswers(_ => army, size, hasChampions, battles).Select(answer => $"{answer.Army.Name} {answer.Won / 100.0:F0}"))}");
        }
    }

    /// <summary>
    /// Whoever knows only which mixture others choose looks for the best answer to that. It joins the table, and then there is another
    /// mixture, until nobody finds an army any more that beats it. So nothing depends on who was in the table at first.
    /// </summary>
    private void PrintSearch(Entry[] armies, int[][] won, Size size, bool hasChampions, int battles)
    {
        Console.WriteLine($"The mixture that no army beats whose gold is shared out in quarters. Whatever wins more than {Beaten / 100.0:F0} of 100 against it joins the table:");
        List<Entry> all = [.. armies];
        int[] shares = Mixture.Unbeaten(won);
        for (int round = 0; round < MostRounds; round++)
        {
            (Entry best, int wins) = BestAnswers(dice => all[Pick(shares, dice)], size, hasChampions, battles)[0];
            Console.WriteLine($"  {best.Name} wins {wins / 100.0:F1}");
            if (wins <= Beaten || all.Exists(army => army.Name == best.Name))
            {
                break;
            }

            all.Add(best);
            won = Meet([.. all], size, hasChampions, battles);
            shares = Mixture.Unbeaten(won);
        }

        Console.WriteLine($"  In the end it is {string.Join(", ", shares.Index().Where(share => share.Item > 0).OrderByDescending(share => share.Item).Select(share => $"{share.Item / 100.0:F1}% {all[share.Index].Name}"))}.");
        int[] members = [.. shares.Index().Where(share => share.Item > Belongs * 100).OrderByDescending(share => share.Item).Select(share => share.Index)];
        foreach (int member in members)
        {
            Console.WriteLine($"  {all[member].Name.PadRight(60)}{string.Concat(members.Select(other => other == member ? "   -" : $"{won[member][other] / 100.0,4:F0}"))}");
        }

        static int Pick(int[] shares, Rng dice)
        {
            int left = dice.Next(shares.Sum());
            return Array.FindIndex(shares, share => (left -= share) < 0);
        }
    }

    /// <summary>The three armies that win most against somebody, the best one first. A few battles each choose who is worth more of them.</summary>
    /// <param name="against">Whom they meet, from dice that are the same for all of them.</param>
    private (Entry Army, int Won)[] BestAnswers(Func<Rng, Entry> against, Size size, bool hasChampions, int battles)
    {
        Entry[] left = [.. Recipe.All(troops, parts: 4).Select(recipe => new Entry(recipe.Name, recipe.Draw))];
        int[] won = [];
        int from = 0;

        // Each time with other battles, or whoever had luck once would keep it.
        foreach ((int each, int best) in ((int, int)[])[(40, 24), (battles, 3), (battles, 3)])
        {
            int pairs = each / 2;
            int begin = from += FarFromOthers;
            int[] points = new int[left.Length * pairs];
            Parallel.For(0, points.Length, Threads, index =>
            {
                (int army, int number) = Math.DivRem(index, pairs);
                points[index] = Fight(left[army], against(Rng.ForPurpose(1, "answers", begin + number)), size, hasChampions, begin + number);
            });
            won = [.. points.Chunk(pairs).Select(some => FixedMath.MulDiv(some.Sum(), FixedMath.Whole, 4 * pairs))];
            int[] order = [.. Enumerable.Range(0, left.Length).OrderByDescending(army => won[army]).Take(best)];
            (left, won) = ([.. order.Select(army => left[army])], [.. order.Select(army => won[army])]);
        }

        return [.. left.Zip(won)];
    }

    /// <summary>How often each army wins against each other one, in basis points.</summary>
    private int[][] Meet(Entry[] armies, Size size, bool hasChampions, int battles)
    {
        (int Row, int Column)[] pairs = [.. Enumerable.Range(0, armies.Length).SelectMany(row => Enumerable.Range(row + 1, armies.Length - row - 1).Select(column => (row, column)))];
        int[] points = new int[pairs.Length * battles / 2];
        Parallel.For(0, points.Length, Threads, index =>
        {
            (int pair, int number) = Math.DivRem(index, battles / 2);
            points[index] = Fight(armies[pairs[pair].Row], armies[pairs[pair].Column], size, hasChampions, number);
        });
        int[][] won = [.. armies.Select(_ => Enumerable.Repeat(FixedMath.Whole / 2, armies.Length).ToArray())];
        foreach (((int row, int column), int number) in pairs.Select((pair, number) => (pair, number)))
        {
            won[row][column] = FixedMath.MulDiv(points.Skip(number * battles / 2).Take(battles / 2).Sum(), FixedMath.Whole, 2 * battles);
            won[column][row] = FixedMath.Whole - won[row][column];
        }

        return won;
    }

    /// <summary>Two battles on the same field with the same dice, with the sides swapped.</summary>
    /// <param name="number">The same number gives an army the same squads, whoever it meets.</param>
    /// <returns>Two points for each battle that the first army wins, and one for each that nobody does.</returns>
    private int Fight(Entry one, Entry other, Size size, bool hasChampions, int number)
    {
        int gold = size.Squads * _usualPrice;
        SquadSetup[] ours = Setups(one, gold, hasChampions, number);
        SquadSetup[] theirs = Setups(other, gold, hasChampions, number);
        int points = 0;
        foreach (int side in (int[])[Battle.Attacker, Battle.Defender])
        {
            Battle battle = new Encounter(content.Rules, side == Battle.Attacker ? ours : theirs, side == Battle.Attacker ? theirs : ours, number % 2 == 0 ? FieldLayout.Sides : FieldLayout.Corners, size.Slots)
                .Begin(seed: 12, number);
            BattleAi.PlayOut(battle);
            points += battle.HasLost(1 - side) ? 2 : battle.HasLost(side) ? 0 : 1;
        }

        return points;
    }

    /// <summary>The strongest stand first, as in the armies of computer players.</summary>
    private SquadSetup[] Setups(Entry army, int gold, bool hasChampions, int number)
    {
        UnitDef[] units = army.Draw(gold, Rng.ForPurpose(1, "table", number));
        SpellDef[] spells = [];
        if (hasChampions && _champions.Length > 0)
        {
            Rng dice = Rng.ForPurpose(1, "champions", number);
            units = [.. units, _champions[dice.Next(_champions.Length)]];
            spells = _faiths.Length == 0 ? [] : [.. content.SpellsOf(_faiths[dice.Next(_faiths.Length)].Id).Where(spell => spell.Building is null)];
        }

        return [.. Duels.Setups([.. units.OrderByDescending(unit => Combat.StrengthOf(content.Rules, unit, 1, unit.Health * unit.Figures))], spells)
            .Select(squad => squad.Unit.Role == UnitRole.Champion ? squad with { Abilities = content.AbilitiesOf(squad.Unit) } : squad)];
    }

    private static double SquadsOf(Entry army, int gold) => Enumerable.Range(0, Doubles).Average(number => army.Draw(gold, Rng.ForPurpose(1, "table", number)).Length);

    /// <summary>What the same battles could have said with other dice.</summary>
    private static int[][] ByLuck(int[][] won, int battles, Rng dice)
    {
        int[][] other = [.. won.Select(row => (int[])[.. row])];
        for (int row = 0; row < won.Length; row++)
        {
            for (int column = row + 1; column < won.Length; column++)
            {
                int chance = won[row][column];
                other[row][column] = FixedMath.MulDiv(Enumerable.Range(0, battles).Count(_ => dice.Chance(chance)), FixedMath.Whole, battles);
                other[column][row] = FixedMath.Whole - other[row][column];
            }
        }

        return other;
    }

    private static char Letter(int army) => (char)('A' + army);
}
