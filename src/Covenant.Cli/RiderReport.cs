using System.Diagnostics;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>
/// Finds out why riders who are led by a captain do not reach the archers behind a wall: whom they go for, what ends their way, and which
/// of the things that the captain likes would have to be different for them to go. The armies are those of <see cref="ArmyTableReport"/>.
/// </summary>
internal sealed class RiderReport(GameContent content, IReadOnlyList<UnitDef> troops)
{
    private const int ThinkTicks = Battle.TicksPerSecond / 2;

    /// <summary>With this much love for archers a captain takes nobody else, so he says which way there is to them.</summary>
    private const int Nothing = 10_000_000;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    /// <summary>What a captain could see differently, one thing at a time.</summary>
    private static readonly (string Name, Func<BattlePlan, BattlePlan> Change)[] Changes =
    [
        ("nothing (a check)", plan => plan),
        ("archers count all their harm, not 80%", plan => plan with { Shooters = FixedMath.Whole }),
        ("archers count double", plan => plan with { Shooters = 2 * plan.Shooters }),
        ("archers count four times", plan => plan with { Shooters = 4 * plan.Shooters }),
        ("going on with somebody is worth no more", plan => plan with { Stay = FixedMath.Whole }),
        ("going where others go is worth no more", plan => plan with { Together = FixedMath.Whole }),
        ("a long way matters a quarter as much", plan => plan with { Patience = 4 * plan.Patience }),
        ("no whims", plan => plan with { Whim = 0 }),
    ];

    private readonly Muster _muster = new(content, troops);

    private enum Goal
    {
        Archers,
        AroundOthers,
        Wall,
        Riders,
        Other,
    }

    /// <summary>What becomes of a squad that has set out for archers.</summary>
    private enum End
    {
        Arrived,
        TurnedInFight,
        TurnedFree,
        ArchersGone,
        Fell,
        BattleOver,
    }

    /// <summary>All of it is counted in squads or in moments at which the captain decides about one squad.</summary>
    private sealed class Tally
    {
        public int Squads { get; set; }

        public int Started { get; set; }

        public int Reached { get; set; }

        public int Moments { get; set; }

        /// <summary>Moments at which somebody goes for the wall, or for riders, while there are archers.</summary>
        public int Elsewhere { get; set; }

        public int ElsewhereInFight { get; set; }

        /// <summary>Of those who are free: whether the straight way to the archers whom he would take is free, there is a way around, or neither.</summary>
        public int[] Way { get; } = new int[3];

        public int[] First { get; } = new int[Enum.GetValues<Goal>().Length];

        public int[] Goals { get; } = new int[Enum.GetValues<Goal>().Length];

        public int[] Ends { get; } = new int[Enum.GetValues<End>().Length];

        /// <summary>Moments among <see cref="Elsewhere"/> at which the captain would send the squad at archers if he saw one thing differently: in a fight, and free.</summary>
        public int[] InFight { get; } = new int[Changes.Length];

        public int[] Free { get; } = new int[Changes.Length];

        public void Add(Tally other)
        {
            (Squads, Started, Reached, Moments) = (Squads + other.Squads, Started + other.Started, Reached + other.Reached, Moments + other.Moments);
            (Elsewhere, ElsewhereInFight) = (Elsewhere + other.Elsewhere, ElsewhereInFight + other.ElsewhereInFight);
            foreach ((int[] mine, int[] theirs) in (IEnumerable<(int[], int[])>)[(Way, other.Way), (First, other.First), (Goals, other.Goals), (Ends, other.Ends), (InFight, other.InFight), (Free, other.Free)])
            {
                for (int index = 0; index < mine.Length; index++)
                {
                    mine[index] += theirs[index];
                }
            }
        }
    }

    /// <param name="options">Words for sizes and champions as in the table, and two letters of it for each pair of armies.</param>
    public void Print(int battles, IReadOnlyList<string> options)
    {
        Stopwatch watch = Stopwatch.StartNew();
        battles = Math.Max(2, battles / 2 * 2);
        Champions champions = options.Contains("champions") ? Champions.WithBoth : Champions.None;
        Console.WriteLine($"What captains tell riders who fight hand to hand, once the line is given up and as long as the enemy has archers. {battles} battles for each pair. All numbers are percent.");
        foreach (Muster.Size size in Muster.Sizes.Where(size => options.Contains(size.Word)).DefaultIfEmpty(Muster.Sizes[1]))
        {
            foreach (string pair in options.Where(option => option.Length == 2 && option.All(char.IsAsciiLetterUpper)).DefaultIfEmpty("IA"))
            {
                (Muster.Entry ours, Muster.Entry theirs) = (_muster.Armies[pair[0] - Muster.LetterOf(0)], _muster.Armies[pair[1] - Muster.LetterOf(0)]);
                Tally[] tallies = new Tally[battles];
                Parallel.For(0, battles, Threads, number => tallies[number] = Watch(_muster.Begin(ours, theirs, number % 2, size, champions, number / 2), number % 2));
                Tally sum = new();
                foreach (Tally tally in tallies)
                {
                    sum.Add(tally);
                }

                Console.WriteLine();
                Console.WriteLine($"{ours.Name} against {theirs.Name}, {_muster.GoldFor(size)} gold on each side{(champions != Champions.None ? ", with champions" : string.Empty)}");
                Print(sum);
            }
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    private static void Print(Tally sum)
    {
        int free = sum.Elsewhere - sum.ElsewhereInFight;
        int trips = Math.Max(1, sum.Ends.Sum());
        Console.WriteLine($"  {sum.Squads} squads. Their first goal:       {Goals(sum.First)}");
        Console.WriteLine($"  All {sum.Moments} moments at which he decides:  {Goals(sum.Goals)}");
        Console.WriteLine($"  Sent at archers at least once {Percent(sum.Started, sum.Squads)}, ever struck at one {Percent(sum.Reached, sum.Squads)}.");
        Console.WriteLine($"  {trips} times somebody set out for archers. It ended because they arrived {Percent(sum.Ends[(int)End.Arrived], trips)}, were sent at somebody else in a fight {Percent(sum.Ends[(int)End.TurnedInFight], trips)}, or free {Percent(sum.Ends[(int)End.TurnedFree], trips)}, "
            + $"the archers were gone {Percent(sum.Ends[(int)End.ArchersGone], trips)}, they fell {Percent(sum.Ends[(int)End.Fell], trips)}, the battle was over {Percent(sum.Ends[(int)End.BattleOver], trips)}.");
        Console.WriteLine($"  {sum.Elsewhere} moments at which he sends them at somebody else while there are archers: {Percent(sum.ElsewhereInFight, sum.Elsewhere)} in a fight, {Percent(free, sum.Elsewhere)} free. "
            + $"Of the free ones the straight way to the archers is free {Percent(sum.Way[0], free)}, there is a way around {Percent(sum.Way[1], free)}, neither {Percent(sum.Way[2], free)}.");
        Console.WriteLine($"  {"At those moments he would send them at archers, if only",-60}{"in a fight",12}{"free",8}");
        foreach ((int index, (string name, _)) in Changes.Index())
        {
            Console.WriteLine($"    {name,-58}{Percent(sum.InFight[index], sum.ElsewhereInFight),12}{Percent(sum.Free[index], free),8}");
        }

        static string Percent(int part, int all) => $"{100.0 * part / Math.Max(1, all):F0}%";

        static string Goals(int[] counts) => string.Join(", ", ((string[])["archers straight", "archers around others", "the wall", "enemy riders", "guard, wait or others"]).Zip(counts, (name, count) => $"{name} {Percent(count, counts.Sum())}"));
    }

    private static Tally Watch(Battle battle, int side)
    {
        Tally tally = new();
        (BattleAi ours, BattleAi theirs) = (new(side), new(1 - side));
        HashSet<int> decided = [];
        HashSet<int> started = [];
        HashSet<int> reached = [];
        Dictionary<int, bool> onTheWay = [];
        while (!battle.IsOver)
        {
            bool thinks = battle.Tick % ThinkTicks == 0;
            BattleSquad[] riders = [.. battle.Squads.Where(squad => squad.Side == side && squad.IsActive && squad.Unit is { Ranged: null, Role: UnitRole.Cavalry })];
            bool hasArchers = battle.Squads.Any(squad => squad.Side != side && squad.IsActive && Flanking.IsSoft(squad) && Battle.CanSee(side, squad));
            bool[] isInFight = thinks ? battle.InMelee() : [];
            SquadOrder[][] imagined = thinks && hasArchers && riders.Length > 0 ? [.. Changes.Select(change => Flanking.Imagine(battle, side, change.Change)), Flanking.Imagine(battle, side, plan => plan with { Shooters = Nothing })] : [];
            (side == Battle.Attacker ? ours : theirs).Act(battle);
            (side == Battle.Attacker ? theirs : ours).Act(battle);
            foreach (BattleSquad squad in thinks ? riders : [])
            {
                Goal goal = GoalOf(battle, squad);
                bool goes = goal is Goal.Archers or Goal.AroundOthers;
                if (onTheWay.ContainsKey(squad.Index) && !goes)
                {
                    onTheWay.Remove(squad.Index);
                    tally.Ends[(int)(!hasArchers ? End.ArchersGone : isInFight[squad.Index] ? End.TurnedInFight : End.TurnedFree)]++;
                }

                // As long as they march in line nobody has a goal of their own.
                if (!hasArchers || squad.Order.Kind == OrderKind.Advance || (decided.Count == 0 && goal == Goal.Other))
                {
                    continue;
                }

                tally.Moments++;
                tally.Goals[(int)goal]++;
                if (decided.Add(squad.Index))
                {
                    tally.First[(int)goal]++;
                }

                if (goes && !reached.Contains(squad.Index))
                {
                    started.Add(squad.Index);
                    onTheWay.TryAdd(squad.Index, true);
                }

                if (goal is not (Goal.Wall or Goal.Riders))
                {
                    continue;
                }

                tally.Elsewhere++;
                tally.ElsewhereInFight += isInFight[squad.Index] ? 1 : 0;
                int[] would = isInFight[squad.Index] ? tally.InFight : tally.Free;
                for (int change = 0; change < Changes.Length; change++)
                {
                    would[change] += IsAtArchers(battle, imagined[change][squad.Index]) ? 1 : 0;
                }

                if (!isInFight[squad.Index])
                {
                    SquadOrder wish = imagined[^1][squad.Index];
                    tally.Way[wish.Kind == OrderKind.Move ? 1 : IsBarred(battle, squad, wish) ? 2 : 0]++;
                }
            }

            battle.Step();
            foreach (BattleSquad squad in riders)
            {
                if (Flanking.IsAtArchers(battle, squad))
                {
                    reached.Add(squad.Index);
                    if (onTheWay.Remove(squad.Index))
                    {
                        tally.Ends[(int)End.Arrived]++;
                    }
                }
                else if (!squad.IsActive && onTheWay.Remove(squad.Index))
                {
                    tally.Ends[(int)End.Fell]++;
                }
            }
        }

        tally.Ends[(int)End.BattleOver] += onTheWay.Count;
        tally.Squads = battle.Squads.Count(squad => squad.Side == side && squad.Unit is { Ranged: null, Role: UnitRole.Cavalry });
        (tally.Started, tally.Reached) = (started.Count, reached.Count);
        return tally;
    }

    private static Goal GoalOf(Battle battle, BattleSquad squad)
    {
        SquadOrder order = squad.Order;
        if (order.Kind is not (OrderKind.Attack or OrderKind.Move) || order.TargetSquad < 0)
        {
            return Goal.Other;
        }

        BattleSquad target = battle.Squads[order.TargetSquad];
        return Flanking.IsSoft(target) ? order.Kind == OrderKind.Move ? Goal.AroundOthers : Goal.Archers : target.Unit.Role == UnitRole.Cavalry ? Goal.Riders : Goal.Wall;
    }

    private static bool IsAtArchers(Battle battle, SquadOrder order) => order.Kind is OrderKind.Attack or OrderKind.Move && order.TargetSquad >= 0 && Flanking.IsSoft(battle.Squads[order.TargetSquad]);

    /// <summary>Whether somebody of the wall stands on the straight way to an enemy. It is what the captains ask, too.</summary>
    private static bool IsBarred(Battle battle, BattleSquad squad, SquadOrder order)
    {
        const long InTheWay = 5 * BattlePoint.Tile / 2;
        BattlePoint from = squad.Centre;
        BattlePoint to = battle.Squads[order.TargetSquad].Centre;
        (long wayX, long wayY) = (to.X - from.X, to.Y - from.Y);
        long squared = (wayX * wayX) + (wayY * wayY);
        return squared > 0 && battle.Squads.Any(enemy =>
        {
            (long x, long y) = (enemy.Centre.X - from.X, enemy.Centre.Y - from.Y);
            long along = (x * wayX) + (y * wayY);
            return enemy.Side != squad.Side && enemy.IsActive && !Battle.KeepsItsDistance(enemy) && along > 0 && along < squared
                && Math.Abs((x * wayY) - (y * wayX)) / FixedMath.Sqrt(squared) < InTheWay && enemy.Centre.SquaredDistanceTo(to) > InTheWay * InTheWay;
        });
    }
}
