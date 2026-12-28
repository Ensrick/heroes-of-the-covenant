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

    private readonly Muster _muster = new(content, troops);

    /// <summary>Spells and abilities change who beats whom, so there is a table without them and one with them.</summary>
    private static readonly (string Word, Champions Champions)[] Kinds = [("troops", Champions.None), ("champions", Champions.WithBoth)];

    /// <summary>These take much longer than a table, so they are only made for whoever asks for them.</summary>
    private const string Answers = "answers";
    private const string Search = "search";

    /// <summary>With numbers of a captain behind it, like "former=riders=0", the report also says what is different from captains with those.</summary>
    private const string Former = "former=";

    /// <summary>The same with "now=saddle=8" for captains of both sides who are different from those of the game.</summary>
    private const string Now = "now=";

    /// <summary>
    /// With "against=I" that comparison is only made for meetings with these armies of the table, with "against=CD:I" only for those of the
    /// first ones with the others, and there is no table. Then there can be several captains of now, one after the other.
    /// </summary>
    private const string Against = "against=";

    /// <summary>What the captains of both sides do differently. Null for those of the game.</summary>
    private Func<int, Action<Battle>>? _captain;
    private string? _now;

    public void Print(int battles, IReadOnlyList<string> parts)
    {
        Stopwatch watch = Stopwatch.StartNew();
        string? captain = parts.FirstOrDefault(part => Flanking.Named(part) is not null);
        _captain = captain is null ? null : Flanking.Named(captain);
        battles = Math.Max(2, battles / 2 * 2);
        Muster.Entry[] armies = [.. _muster.Armies];
        Muster.Size[] sizes = [.. Muster.Sizes.Where(size => IsWanted(size.Word, Muster.Sizes.Select(other => other.Word)))];
        string? former = After(Former);
        _now = After(Now);
        string? against = After(Against);
        Console.WriteLine($"Armies for the same gold, each against each, {battles} battles for every pair, half of them with the sides swapped. Captains lead both{(captain is null ? string.Empty : $", both changed: {captain}")}{(_now is null ? string.Empty : $", both with {_now}")}. An army of several kinds has as much gold in each of them unless it says something else.");
        Console.WriteLine($"The numbers are battles won out of 100, and one that nobody wins counts half. Chance moves them by {50 / Math.Sqrt(battles):F1}, in one case of three by more.");
        foreach (Muster.Size size in sizes)
        {
            foreach (Champions champions in Kinds.Where(kind => IsWanted(kind.Word, Kinds.Select(other => other.Word))).Select(kind => kind.Champions))
            {
                if (against is not null && former is not null)
                {
                    PrintMeetings(armies, size, champions, battles, former, [.. parts.Where(part => part.StartsWith(Now, StringComparison.Ordinal)).Select(part => part[Now.Length..]).DefaultIfEmpty(null)], against);
                    continue;
                }

                int[][] won = PrintTable(armies, size, champions, battles);
                if (former is not null)
                {
                    PrintFormer(armies, won, size, champions, battles, former);
                }

                if (parts.Contains(Answers))
                {
                    PrintAnswers(armies, size, champions, battles);
                }

                if (parts.Contains(Search))
                {
                    PrintSearch(armies, won, size, champions, battles);
                }
            }
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");

        string? After(string word) => parts.FirstOrDefault(part => part.StartsWith(word, StringComparison.Ordinal))?[word.Length..];

        // Without any word of a group it is all of them.
        bool IsWanted(string word, IEnumerable<string> group) => parts.Contains(word) || !group.Any(parts.Contains);
    }

    private int[][] PrintTable(Muster.Entry[] armies, Muster.Size size, Champions champions, int battles)
    {
        int gold = _muster.GoldFor(size);
        Console.WriteLine();
        Console.WriteLine($"{gold} gold for each army, as much as {size.Squads} ordinary squads cost on average. {(size.Slots is { } slots ? $"{slots} squads of each side fight at once, the strongest first." : "Everybody fights at once.")}"
            + $" {(champions != Champions.None ? "Both sides have the same champion on top, drawn by lot, with abilities and the first spells of the same faith." : "There are no champions.")}");
        int[][] won = Meet(armies, size, champions, battles);
        int[] shares = Mixture.Unbeaten(won);
        int[][] others = [.. Enumerable.Range(0, Doubles).Select(number => Mixture.Unbeaten(ByLuck(won, battles, Rng.ForPurpose(1, "tables", number)), rounds: 20_000))];
        int[] against = Mixture.Against(won, shares);
        int width = armies.Max(army => army.Name.Length) + 2;
        Console.WriteLine($"{string.Empty,2}{"army".PadRight(width)}{"squads",7} |{string.Concat(armies.Select((_, column) => $"{Muster.LetterOf(column),4}"))} |{"average",8}  {"worst meeting",-14} |{"mixture",8} {"by luck",-10}{"against it",10}");
        for (int row = 0; row < armies.Length; row++)
        {
            int[] rest = [.. Enumerable.Range(0, armies.Length).Where(column => column != row)];
            int worst = rest.MinBy(column => won[row][column]);
            int[] byLuck = [.. others.Select(mixture => mixture[row]).Order()];
            Console.WriteLine($"{Muster.LetterOf(row),-2}{armies[row].Name.PadRight(width)}{_muster.SquadsOf(armies[row], size),7:F1} |{string.Concat(won[row].Select((wins, column) => column == row ? "   -" : $"{wins / 100.0,4:F0}"))} |"
                + $"{rest.Average(column => won[row][column]) / 100,8:F1}  {$"{won[row][worst] / 100.0:F0} against {Muster.LetterOf(worst)}",-14} |{shares[row] / 100.0,7:F0}% {$"{byLuck[Doubles / 10] / 100.0:F0} to {byLuck[Doubles * 9 / 10] / 100.0:F0}%",-10}{against[row] / 100.0,10:F1}");
        }

        string[] unanswered = [.. Enumerable.Range(0, armies.Length).Where(row => won[row].All(wins => wins >= Answered * 100)).Select(row => armies[row].Name)];
        Console.WriteLine($"Nobody can beat this mixture: {string.Join(", ", shares.Index().Where(share => share.Item > Belongs * 100).OrderByDescending(share => share.Item).Select(share => $"{share.Item / 100.0:F0}% of {Muster.LetterOf(share.Index)}"))}. "
            + $"{shares.Count(share => share > Belongs * 100)} armies have more than {Belongs}% in it, and {others.Average(mixture => mixture.Count(share => share > Belongs * 100)):F1} on average with other luck.");
        Console.WriteLine(unanswered.Length == 0 ? $"Each army wins less than {Answered} of 100 against at least one other." : $"Without any meeting under {Answered} of 100: {string.Join("; ", unanswered)}.");
        return won;
    }

    /// <summary>
    /// What it does to the table that captains lead as they do now: for everybody, if all captains do it, and for the one side that has such
    /// a captain while the other one has a captain of before. Whoever leads better should lose nowhere.
    /// </summary>
    private void PrintFormer(Muster.Entry[] armies, int[][] won, Muster.Size size, Champions champions, int battles, string former)
    {
        (int Row, int Column)[] pairs = [.. from row in Enumerable.Range(0, armies.Length) from column in Enumerable.Range(0, armies.Length) where row != column select (row, column)];
        double[] before = Play(armies, pairs, size, champions, battles, former, former);
        double[] alone = Play(armies, pairs, size, champions, battles, _now, former);
        double[] now = [.. pairs.Select(pair => won[pair.Row][pair.Column] / 100.0)];
        int width = armies.Max(army => army.Name.Length) + 2;
        Console.WriteLine($"Before, all captains had {former}. An army wins on average, and gains most and least, if both captains lead as they do now, and if only its own one does:");
        Console.WriteLine($"  {"army".PadRight(width)}{"before",7}{"both now",9}{"most",16}{"least",16} |{"only its own",13}{"most",16}{"least",16}");
        for (int row = 0; row < armies.Length; row++)
        {
            int[] meetings = [.. Enumerable.Range(0, pairs.Length).Where(pair => pairs[pair].Row == row)];
            Console.WriteLine($"{Muster.LetterOf(row),-2}{armies[row].Name.PadRight(width)}{meetings.Average(pair => before[pair]),7:F1}{meetings.Average(pair => now[pair]),9:F1}{Most(now, 1),16}{Most(now, -1),16} |{meetings.Average(pair => alone[pair]),13:F1}{Most(alone, 1),16}{Most(alone, -1),16}");

            string Most(double[] then, int sign)
            {
                int found = meetings.MaxBy(pair => sign * (then[pair] - before[pair]));
                return $"{before[found]:F0} to {then[found]:F0} vs {Muster.LetterOf(pairs[found].Column)}";
            }
        }

        double[] gains = [.. alone.Zip(before, (then, first) => then - first)];
        Console.WriteLine($"A captain who leads as they do now wins {gains.Average():+0.0;-0.0;0.0} more of 100 against one of before. The worst of {pairs.Length} meetings: "
            + $"{string.Join(", ", gains.Index().OrderBy(gain => gain.Item).Take(6).Select(gain => $"{Muster.LetterOf(pairs[gain.Index].Row)} against {Muster.LetterOf(pairs[gain.Index].Column)} {gain.Item:+0.0;-0.0;0.0}"))}.");
    }

    /// <summary>The same for a few meetings, one line for each: with captains of before, with those of now on one side or the other, and on both.</summary>
    /// <param name="nows">What is different about captains of now, for several of them.</param>
    private void PrintMeetings(Muster.Entry[] armies, Muster.Size size, Champions champions, int battles, string former, string?[] nows, string against)
    {
        string[] sides = against.Split(':');
        (int Row, int Column)[] pairs = [.. from row in Enumerable.Range(0, armies.Length) from column in Enumerable.Range(0, armies.Length)
            where row != column && sides[^1].Contains(Muster.LetterOf(column)) && (sides.Length == 1 || sides[0].Contains(Muster.LetterOf(row)))
            select (row, column)];
        double[] before = Play(armies, pairs, size, champions, battles, former, former);
        (string? Ours, string? Theirs)[] ways = [.. nows.SelectMany(now => ((string?, string?)[])[(now, former), (former, now), (now, now)])];
        double[][] won = [.. ways.Select(way => Play(armies, pairs, size, champions, battles, way.Ours, way.Theirs))];
        Console.WriteLine();
        Console.WriteLine($"{size.Word}, {(champions == Champions.None ? "no champions" : "champions")}: what the first army wins if both captains have {former}. Then for each other captain: if only its own one is like that, if only the other one is, and if both are.");
        foreach ((int number, string? now) in nows.Index())
        {
            Console.WriteLine($"  {number + 1}: {now ?? "as in the game"}");
        }

        Console.WriteLine($"{string.Empty,-15}{"before",8}{string.Concat(nows.Select((_, number) => $" |{$"{number + 1} own",8}{"other",8}{"both",8}"))}");
        foreach ((int number, (int row, int column)) in pairs.Index())
        {
            Console.WriteLine($"  {Muster.LetterOf(row)} against {Muster.LetterOf(column)}{before[number],10:F1}{string.Concat(won.Chunk(3).Select(some => $" |{string.Concat(some.Select(way => $"{way[number],8:F1}"))}"))}");
        }
    }

    private double[] Play(Muster.Entry[] armies, (int Row, int Column)[] pairs, Muster.Size size, Champions champions, int battles, string? ours, string? theirs)
    {
        int[] points = new int[pairs.Length * battles / 2];
        Parallel.For(0, points.Length, Threads, index =>
        {
            (int pair, int number) = Math.DivRem(index, battles / 2);
            points[index] = Fight(armies[pairs[pair].Row], armies[pairs[pair].Column], size, champions, number, ours, theirs);
        });
        return [.. points.Chunk(battles / 2).Select(some => 50.0 * some.Sum() / battles)];
    }

    /// <summary>Somebody who knows whom they will meet can think of far more armies than a dozen. This finds the best answers of all to each army.</summary>
    private void PrintAnswers(Muster.Entry[] armies, Muster.Size size, Champions champions, int battles)
    {
        Console.WriteLine($"The best answers to each army, out of all whose gold is shared out in quarters. How many of 100 battles they win:");
        foreach (Muster.Entry army in armies)
        {
            Console.WriteLine($"  {army.Name}: {string.Join("; ", BestAnswers(_ => army, size, champions, battles).Select(answer => $"{answer.Army.Name} {answer.Won / 100.0:F0}"))}");
        }
    }

    /// <summary>
    /// Whoever knows only which mixture others choose looks for the best answer to that. It joins the table, and then there is another
    /// mixture, until nobody finds an army any more that beats it. So nothing depends on who was in the table at first.
    /// </summary>
    private void PrintSearch(Muster.Entry[] armies, int[][] won, Muster.Size size, Champions champions, int battles)
    {
        Console.WriteLine($"The mixture that no army beats whose gold is shared out in quarters. Whatever wins more than {Beaten / 100.0:F0} of 100 against it joins the table:");
        List<Muster.Entry> all = [.. armies];
        int[] shares = Mixture.Unbeaten(won);
        for (int round = 0; round < MostRounds; round++)
        {
            (Muster.Entry best, int wins) = BestAnswers(dice => all[Pick(shares, dice)], size, champions, battles)[0];
            Console.WriteLine($"  {best.Name} wins {wins / 100.0:F1}");
            if (wins <= Beaten || all.Exists(army => army.Name == best.Name))
            {
                break;
            }

            all.Add(best);
            won = Meet([.. all], size, champions, battles, known: won);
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
    private (Muster.Entry Army, int Won)[] BestAnswers(Func<Rng, Muster.Entry> against, Muster.Size size, Champions champions, int battles)
    {
        Muster.Entry[] left = [.. Recipe.All(troops, parts: 4).Select(recipe => new Muster.Entry(recipe.Name, recipe.Draw))];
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
                points[index] = Fight(left[army], against(Rng.ForPurpose(1, "answers", begin + number)), size, champions, begin + number, _now, _now);
            });
            won = [.. points.Chunk(pairs).Select(some => FixedMath.MulDiv(some.Sum(), FixedMath.Whole, 4 * pairs))];
            int[] order = [.. Enumerable.Range(0, left.Length).OrderByDescending(army => won[army]).Take(best)];
            (left, won) = ([.. order.Select(army => left[army])], [.. order.Select(army => won[army])]);
        }

        return [.. left.Zip(won)];
    }

    /// <summary>How often each army wins against each other one, in basis points.</summary>
    /// <param name="known">What the first of them have done against each other already.</param>
    private int[][] Meet(Muster.Entry[] armies, Muster.Size size, Champions champions, int battles, int[][]? known = null)
    {
        int first = known?.Length ?? 0;
        (int Row, int Column)[] pairs = [.. Enumerable.Range(0, armies.Length).SelectMany(row => Enumerable.Range(row + 1, armies.Length - row - 1).Select(column => (row, column))).Where(pair => pair.column >= first)];
        int[] points = new int[pairs.Length * battles / 2];
        Parallel.For(0, points.Length, Threads, index =>
        {
            (int pair, int number) = Math.DivRem(index, battles / 2);
            points[index] = Fight(armies[pairs[pair].Row], armies[pairs[pair].Column], size, champions, number, _now, _now);
        });
        int[][] won = [.. armies.Select((_, row) => armies.Select((_, column) => row < first && column < first ? known![row][column] : FixedMath.Whole / 2).ToArray())];
        foreach (((int row, int column), int number) in pairs.Select((pair, number) => (pair, number)))
        {
            won[row][column] = FixedMath.MulDiv(points.Skip(number * battles / 2).Take(battles / 2).Sum(), FixedMath.Whole, 2 * battles);
            won[column][row] = FixedMath.Whole - won[row][column];
        }

        return won;
    }

    /// <summary>Two battles on the same field with the same dice, with the sides swapped.</summary>
    /// <returns>Two points for each battle that the first army wins, and one for each that nobody does.</returns>
    /// <param name="ours">What is different about the captain of the first army, see <see cref="CaptainReport.Drawn"/>, and about the other one.</param>
    private int Fight(Muster.Entry one, Muster.Entry other, Muster.Size size, Champions champions, int number, string? ours = null, string? theirs = null)
    {
        int points = 0;
        foreach (int side in (int[])[Battle.Attacker, Battle.Defender])
        {
            Battle battle = _muster.Begin(one, other, side, size, champions, number);
            (string? attacker, string? defender) = side == Battle.Attacker ? (ours, theirs) : (theirs, ours);
            Flanking.PlayOut(battle, CaptainReport.Drawn(battle, Battle.Attacker, attacker), CaptainReport.Drawn(battle, Battle.Defender, defender), _captain?.Invoke(Battle.Attacker), _captain?.Invoke(Battle.Defender));
            points += battle.HasLost(1 - side) ? 2 : battle.HasLost(side) ? 0 : 1;
        }

        return points;
    }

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
}
