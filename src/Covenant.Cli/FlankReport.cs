using System.Diagnostics;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>
/// Finds out when it pays to send all riders around the wings at the archers of the enemy, see <see cref="Flanking"/>, and when it is better
/// to leave them to the captain. Every battle is fought once in each way, so afterwards any rule that chooses between the ways by what can
/// be seen at the start has its result already.
/// </summary>
internal sealed class FlankReport(GameContent content, IReadOnlyList<UnitDef> troops)
{
    /// <summary>A rule may cost this many of 100 battles in any meeting, not more.</summary>
    private const double MostLost = 3;

    /// <summary>Cells with fewer battles than this say nothing.</summary>
    private const int LeastBattles = 40;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    private const string Wings = "wings";
    private const string Weights = "weights";
    private const string Together = "together";

    /// <summary>With numbers behind it, like "captains=riders=0", the captains of both sides have those.</summary>
    private const string Captains = "captains=";

    /// <summary>All ways to lead some squads that the report knows, and the captain first.</summary>
    /// <param name="Kind">The word with which somebody asks for it.</param>
    /// <param name="Name">What it is called in a table.</param>
    /// <param name="IsMeant">Whether it does anything at all, from what can be seen at the start.</param>
    private sealed record Way(string Kind, string Name, Func<int, Action<Battle>>? Lead, Predicate<Flanking.View> IsMeant);

    private static readonly Way[] AllWays =
    [
        new(string.Empty, "captain", null, _ => true),
        new(Wings, "both wings", Flanking.AroundBothWings, seen => seen is { Shooters: > 0, Riders: > 0 }),
        new(Wings, "one wing", Flanking.AroundOneWing, seen => seen is { Shooters: > 0, Riders: > 0 }),
        new(Together, "wings, x4", Flanking.AroundWithArchers(4), seen => seen is { AllShooters: > 0, Mounted: > 0 }),
        new(Together, "wings, x16", Flanking.AroundWithArchers(16), seen => seen is { AllShooters: > 0, Mounted: > 0 }),
        new(Weights, "riders x4", Flanking.IfShootersCount(4), seen => seen is { AllShooters: > 0, Riders: > 0 }),
        new(Weights, "riders x16", Flanking.IfShootersCount(16), seen => seen is { AllShooters: > 0, Riders: > 0 }),
        new(Weights, "mounted x4", Flanking.IfShootersCount(4, Flanking.IsMounted), seen => seen is { AllShooters: > 0, Mounted: > 0 }),
        new(Weights, "mounted x16", Flanking.IfShootersCount(16, Flanking.IsMounted), seen => seen is { AllShooters: > 0, Mounted: > 0 }),
        new(Weights, "all x4", Flanking.IfShootersCount(4, _ => true), seen => seen.AllShooters > 0),
    ];

    /// <summary>Those whom somebody has asked for, the captain first.</summary>
    private Way[] _ways = AllWays;

    private readonly Muster _muster = new(content, troops);

    /// <summary>What is different about the captains of both sides, see <see cref="CaptainReport.Drawn"/>. Null for those of the game, whose riders go around already.</summary>
    private string? _captains;

    /// <summary>One battle in all ways.</summary>
    /// <param name="Meeting">Who meets whom.</param>
    /// <param name="Seen">What a captain can see at the start.</param>
    /// <param name="Won">In percent, for each way.</param>
    private sealed record Result(string Meeting, int Number, Flanking.View Seen, double[] Won);

    /// <summary>A rule that a captain could follow. All shares are in percent of what a side is worth.</summary>
    private sealed record Condition(int Shooters, int Wall, int Catchers, int Riders, int Speed)
    {
        public bool IsMet(Flanking.View seen) =>
            seen.AllShooters >= Shooters && 100 - seen.AllShooters >= Wall && seen.Catchers <= Catchers && seen.Riders <= Riders && seen.Speed >= Speed;

        public override string ToString() => $"shooters >= {Shooters}, others >= {Wall}, catchers <= {Catchers}, own riders <= {Riders}, speed >= {Speed}";
    }

    /// <param name="options">Words for sizes and champions as in the table.</param>
    public void Print(int battles, IReadOnlyList<string> options)
    {
        Stopwatch watch = Stopwatch.StartNew();
        battles = Math.Max(4, battles / 4 * 4);
        _ways = [.. AllWays.Where(way => way == AllWays[0] || options.Contains(way.Kind) || !AllWays.Any(other => options.Contains(other.Kind)))];
        _captains = options.FirstOrDefault(option => option.StartsWith(Captains, StringComparison.Ordinal))?[Captains.Length..];
        Champions champions = options.Contains("champions") ? Champions.WithBoth : Champions.None;
        Console.WriteLine($"When does it pay to send the riders around the wings? One side is led by its captain, or somebody leads its riders and the captain the rest: around the wings, around the wings while mounted archers shoot at whom the captain would choose if shooters counted 4 or 16 times as much, or to whom the captain himself would send them if shooters counted 4 or 16 times as much for riders, for all who are mounted or for everybody. The other side has its captain alone. {battles} battles for each meeting and way.");
        foreach (Muster.Size size in Muster.Sizes.Where(size => options.Contains(size.Word)).DefaultIfEmpty(Muster.Sizes[1]))
        {
            Muster.Entry[] ours = [.. _muster.Armies.Where(army => army == _muster.Armies[^1] || army.Draw(2400, new(1)).Any(unit => unit.Role == UnitRole.Cavalry))];
            Muster.Entry[] theirs = [.. _muster.Armies.Where(army => army == _muster.Armies[^1] || army.Draw(2400, new(1)).Any(unit => unit.Ranged is not null))];
            (Muster.Entry Ours, Muster.Entry Theirs)[] meetings = [.. ours.SelectMany(one => theirs.Select(other => (one, other)))];
            Result[] table = Play(meetings.Length * battles, index => meetings[index / battles], index => index % battles, size, champions);

            Muster.Entry[] quarters = [.. Recipe.All(troops, parts: 4).Select(recipe => new Muster.Entry(recipe.Name, recipe.Draw))];
            Muster.Entry[] riding = [.. quarters.Where(army => army.Draw(2400, new(1)).Any(unit => unit.Role == UnitRole.Cavalry))];
            Result[] lot = Play(meetings.Length * battles, index =>
            {
                Rng dice = Rng.ForPurpose(1, "flanks", index);
                return (riding[dice.Next(riding.Length)], quarters[dice.Next(quarters.Length)]);
            }, index => index, size, champions);

            Console.WriteLine();
            Console.WriteLine($"{_muster.GoldFor(size)} gold on each side{(size.Slots is { } slots ? $", {slots} squads fight at once" : string.Empty)}{(champions != Champions.None ? ", with champions" : string.Empty)}");
            PrintMeetings(table);
            PrintMap(lot);
            PrintRules(table, lot);
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    private Result[] Play(int count, Func<int, (Muster.Entry Ours, Muster.Entry Theirs)> meeting, Func<int, int> number, Muster.Size size, Champions champions)
    {
        Result[] results = new Result[count];
        Parallel.For(0, count, Threads, index =>
        {
            (Muster.Entry ours, Muster.Entry theirs) = meeting(index);
            (int pair, int side) = Math.DivRem(number(index), 2);
            Flanking.View? seen = null;
            double[] won = new double[_ways.Length];
            foreach ((int way, Way led) in _ways.Index())
            {
                Battle battle = _muster.Begin(ours, theirs, side, size, champions, pair);
                seen ??= Flanking.Look(battle, side);
                if (way > 0 && !led.IsMeant(seen.Value))
                {
                    won[way] = won[0];
                    continue;
                }

                Flanking.PlayOut(battle, CaptainReport.Drawn(battle, Battle.Attacker, _captains), CaptainReport.Drawn(battle, Battle.Defender, _captains), led.Lead?.Invoke(side));
                won[way] = battle.HasLost(1 - side) ? 100 : battle.HasLost(side) ? 0 : 50;
            }

            results[index] = new Result($"{ours.Name} against {theirs.Name}", number(index), seen!.Value, won);
        });
        return results;
    }

    private void PrintMeetings(Result[] table)
    {
        Console.WriteLine($"{"who against whom",-112}{"shooters",9}{"catchers",9}{"riders",7}{"spears",7}{"speed",6} |{string.Concat(_ways.Select(way => $"{way.Name,12}"))}");
        foreach (IGrouping<string, Result> meeting in table.GroupBy(result => result.Meeting))
        {
            Console.WriteLine($"{meeting.Key,-112}{meeting.Average(result => result.Seen.AllShooters),8:F0}%{meeting.Average(result => result.Seen.Catchers),8:F0}%{meeting.Average(result => result.Seen.Mounted),6:F0}%{meeting.Average(result => result.Seen.Spears),6:F0}%{meeting.Average(result => result.Seen.Speed),6:F0} |"
                + string.Concat(_ways.Index().Select(way => $"{meeting.Average(result => result.Won[way.Index]),12:F1}")));
        }
    }

    /// <summary>Armies whose gold is shared out in quarters, by lot, in groups of what they are.</summary>
    private void PrintMap(Result[] lot)
    {
        Console.WriteLine($"Armies by lot, their gold shared out in quarters, {lot.Length} battles for each way. What the captain wins, and how much more each way does:");
        PrintGroups("all", _ => "all of them");
        PrintGroups("shooters of the enemy", seen => Quarter(seen.AllShooters));
        PrintGroups("own riders who fight hand to hand", seen => Quarter(seen.Riders));
        PrintGroups("own mounted archers", seen => Quarter(seen.Mounted - seen.Riders));
        PrintGroups("enemies who can catch them", seen => Quarter(seen.Catchers));
        PrintGroups("spears of the enemy", seen => Quarter(seen.Spears));
        PrintGroups("own shooters", seen => Quarter(seen.OwnShooters));
        PrintGroups("own others who fight", seen => Quarter(100 - seen.Riders - seen.OwnShooters));
        PrintGroups("room beside the enemy", seen => $"{Math.Min(seen.Room / 4 * 4, 24)} tiles and more");
        PrintGroups("speed of own riders, in percent of the fastest enemy on foot", seen => seen.Speed > 900 ? "nobody on foot who strikes" : seen.Speed >= 200 ? "200 and more" : seen.Speed >= 150 ? "150 to 199" : "under 150");
        PrintGroups("shooters of the enemy, all own riders, where nobody can catch them", seen => seen.Catchers > 0 ? null : $"{Quarter(seen.AllShooters)}, {Quarter(seen.Mounted)}");
        PrintGroups("shooters of the enemy, all own riders, where somebody can", seen => seen.Catchers == 0 ? null : $"{Quarter(seen.AllShooters)}, {Quarter(seen.Mounted)}");

        void PrintGroups(string name, Func<Flanking.View, string?> groupOf)
        {
            Console.WriteLine($"  {name.PadRight(66)}{"battles",8}{string.Concat(_ways.Select(way => $"{way.Name,12}"))}");
            foreach (IGrouping<string?, Result> group in lot.Where(result => result.Seen is { AllShooters: > 0, Mounted: > 0 }).GroupBy(result => groupOf(result.Seen)).Where(group => group.Key is not null && group.Count() >= LeastBattles).OrderBy(group => group.Key!.PadLeft(24), StringComparer.Ordinal))
            {
                double captain = group.Average(result => result.Won[0]);
                Console.WriteLine($"    {group.Key!.PadRight(64)}{group.Count(),8}{captain,12:F1}{string.Concat(_ways.Index().Skip(1).Select(way => $"{More(group.Average(result => result.Won[way.Index]) - captain),12}"))}");
            }
        }

        static string Quarter(int share) => $"about {((share + 12) / 25) * 25}%";
    }

    /// <summary>Half of the battles choose the best rules, and the other half says what those are worth. Otherwise the luckiest would win.</summary>
    private void PrintRules(Result[] table, Result[] lot)
    {
        List<(int Way, Condition Condition)> rules = [.. from way in Enumerable.Range(1, _ways.Length - 1)
                                                         from shooters in (int[])[1, 25, 40]
                                                         from wall in (int[])[0, 10, 30]
                                                         from catchers in (int[])[0, 15, 100]
                                                         from riders in (int[])[30, 60, 85, 100]
                                                         from speed in (int[])[0, 150, 200]
                                                         select (way, new Condition(shooters, wall, catchers, riders, speed))];
        (Result[] chosenBy, Result[] checkedBy) = (Half(table, 0), Half(table, 1));
        (Result[] lotBy, Result[] lotCheck) = (Half(lot, 0), Half(lot, 1));
        var tried = rules.Select(rule => (Rule: rule, Found: Judge(rule.Way, rule.Condition, chosenBy), ByLot: Judge(rule.Way, rule.Condition, lotBy))).DistinctBy(rule => (rule.Found, rule.ByLot)).ToArray();
        Console.WriteLine($"Rules that send the riders off at the start if all of it is true, and leave them to the captain otherwise. In battles of 100 more than the captain alone, from the half of the battles that did not choose them:");
        Console.WriteLine($"  {"rule",-104}{"table",7}{"worst",7}{"best",7}{"used in",9}{"by lot",8}{"used",6}{"where used",11}");
        Console.WriteLine($"  the best that never cost more than {MostLost:F0} of 100 in a meeting:");
        PrintBest(tried.Where(rule => rule.Found.Worst >= -MostLost - 2).OrderByDescending(rule => rule.Found.Average + rule.ByLot.Average).Take(12));
        Console.WriteLine("  the best on average, whatever they cost:");
        PrintBest(tried.OrderByDescending(rule => rule.Found.Average + rule.ByLot.Average).Take(5));

        void PrintBest(IEnumerable<((int Way, Condition Condition) Rule, (double Average, double Worst, double Best, int Used, double Share, double WhereUsed) Found, (double Average, double Worst, double Best, int Used, double Share, double WhereUsed) ByLot)> best)
        {
            foreach (((int way, Condition condition), _, _) in best)
            {
                var found = Judge(way, condition, checkedBy);
                var byLot = Judge(way, condition, lotCheck);
                Console.WriteLine($"  {$"{_ways[way].Name}: {condition}",-104}{More(found.Average),7}{More(found.Worst),7}{More(found.Best),7}{found.Used,9}{More(byLot.Average),8}{byLot.Share,5:F0}%{More(byLot.WhereUsed),11}");
            }
        }

        static Result[] Half(Result[] all, int half) => [.. all.Where(result => result.Number / 2 % 2 == half)];
    }

    private static string More(double gain) => $"{Math.Round(gain, 1) + 0.0:+0.0;-0.0;0.0}";

    /// <summary>What a rule wins more than the captain: on average, in the worst and in the best meeting, and in how many meetings anybody uses it.</summary>
    private (double Average, double Worst, double Best, int Used, double Share, double WhereUsed) Judge(int way, Condition condition, Result[] results)
    {
        double[] gains = [.. results.Select(result => condition.IsMet(result.Seen) ? result.Won[way] - result.Won[0] : 0)];
        bool[] used = [.. results.Select(result => condition.IsMet(result.Seen) && _ways[way].IsMeant(result.Seen))];
        double[] meetings = [.. results.Index().GroupBy(result => result.Item.Meeting).Select(meeting => meeting.Average(result => gains[result.Index]))];
        return (gains.Average(), meetings.Min(), meetings.Max(), results.Index().Where(result => used[result.Index]).Select(result => result.Item.Meeting).Distinct().Count(), 100.0 * used.Count(isUsed => isUsed) / used.Length,
            gains.Where((_, index) => used[index]).DefaultIfEmpty().Average());
    }
}
