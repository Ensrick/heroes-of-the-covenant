using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>
/// Finds out how far those who stand and fight are moved by the bodies around them, and how close to each other everybody stands.
/// On open ground, with captains on both sides.
/// </summary>
internal sealed class CrowdReport(GameContent content)
{
    /// <summary>What somebody sees of a fight before they give the next order.</summary>
    private const int Watched = 10 * Battle.TicksPerSecond;

    private static readonly (string[] Ours, string[] Theirs)[] Fights =
    [
        (["warrior"], ["light-infantry", "light-infantry"]),
        (["warrior"], ["light-infantry", "light-infantry", "light-infantry"]),
        (["warrior"], ["light-infantry", "light-infantry", "light-infantry", "light-infantry"]),
        (["warrior"], ["heavy-infantry", "heavy-infantry", "heavy-infantry"]),
        (["warrior"], ["goblin", "goblin", "goblin"]),
        (["warrior"], ["bandit", "bandit", "bandit"]),
        (["warrior"], ["goblin", "goblin", "goblin", "goblin", "goblin", "goblin"]),
        (["warrior"], ["light-cavalry", "light-cavalry"]),
        (["warrior"], ["warrior"]),
        (["ogre"], ["light-infantry", "light-infantry", "light-infantry"]),
        (["light-infantry"], ["light-infantry"]),
        (["heavy-infantry"], ["heavy-infantry"]),
        (["light-infantry"], ["light-infantry", "light-infantry", "light-infantry"]),
        (["heavy-infantry", "heavy-infantry", "light-infantry", "light-infantry"], ["heavy-infantry", "heavy-infantry", "light-infantry", "light-infantry"]),
    ];

    /// <param name="Away">How far the middle of the first side is after ten seconds from where it was at the first blow.</param>
    /// <param name="Way">What bodies alone moved each of its fighters, summed up, in milli-tiles.</param>
    /// <param name="Fastest">The most that they moved one of them within a second.</param>
    /// <param name="Fought">For how many ticks each of them stood and fought.</param>
    /// <param name="OthersWay">The same as the way for the other side.</param>
    /// <param name="OthersFought">The same for them.</param>
    /// <param name="Inside">Of the pairs that touch each other, how many stand closer than half of their two radii, in basis points.</param>
    /// <param name="Seconds">From the first blow to the end.</param>
    private readonly record struct Result(long Away, long Way, long Fastest, long Fought, long OthersWay, long OthersFought, long Inside, long Seconds);

    public void Print(int battles)
    {
        Console.WriteLine($"Bodies: how the first side is moved while it stands and fights, from {battles} battles each. In tiles, but for the last two.");
        Console.WriteLine("Away: from the first blow to ten seconds later. Pushed: how fast bodies alone move a fighter, and the most of any second.");
        Console.WriteLine("Others: the same for the second side. Inside: of the pairs that touch, those closer than half of their width. Then how long it lasts.");
        Console.WriteLine($"{"one side",-40}{"the other",-40}{"away",6}{"pushed",9}{"most",7}{"others",9}{"inside",8}{"time",7}");
        foreach ((string[] ours, string[] theirs) in Fights)
        {
            Result[] results = new Result[battles];
            Parallel.For(0, battles, new ParallelOptions { MaxDegreeOfParallelism = 4 }, number => results[number] = Play(ours, theirs, (ulong)number));
            Console.WriteLine($"{Title(ours),-40}{Title(theirs),-40}{results.Average(result => result.Away) / 1000,6:F2}"
                + $"{Speed(result => result.Way, result => result.Fought),7:F2}/s{results.Average(result => result.Fastest) / 1000,7:F2}"
                + $"{Speed(result => result.OthersWay, result => result.OthersFought),7:F2}/s{results.Average(result => result.Inside) / 100,7:F1}%{results.Average(result => result.Seconds),5:F0} s");

            double Speed(Func<Result, long> way, Func<Result, long> ticks) => results.Sum(way) * Battle.TicksPerSecond / 1000.0 / Math.Max(1, results.Sum(ticks));
        }
    }

    private static string Title(string[] units) => string.Join(", ", units.GroupBy(unit => unit).Select(group => group.Count() > 1 ? $"{group.Count()} {group.Key}" : group.Key));

    private List<SquadSetup> Setups(string[] units) => Duels.Setups([.. units.Select(unit => content.Units[$"base:{unit}"])]);

    private Result Play(string[] ours, string[] theirs, ulong seed)
    {
        bool isAttacker = seed % 2 == 0;
        Battle battle = new(content.Rules, new Arena(40, 26, gap: 27 * BattlePoint.Tile), Setups(isAttacker ? ours : theirs), Setups(isAttacker ? theirs : ours), new Rng(seed / 2));
        int side = isAttacker ? Battle.Attacker : Battle.Defender;
        BattleAi attacker = new(Battle.Attacker);
        BattleAi defender = new(Battle.Defender);
        Queue<(int X, int Y)>[] lastSecond = [.. battle.Figures.Select(_ => new Queue<(int, int)>())];
        long[] way = new long[2];
        long[] fought = new long[2];
        (long fastest, long inside, long touching) = (0, 0, 0);
        (int begun, BattlePoint from, long away) = (-1, default, 0);
        while (!battle.IsOver)
        {
            attacker.Act(battle);
            defender.Act(battle);
            BattlePoint[] before = [.. battle.Figures.Select(figure => figure.Position)];
            bool[] wasInterrupted = [.. battle.Figures.Select(figure => figure.IsInterrupted)];
            if (battle.Step().Any(happened => happened is FigureHit) && begun < 0)
            {
                (begun, from) = (battle.Tick, MiddleOf(battle, side));
            }

            if (begun < 0)
            {
                continue;
            }

            if (battle.Tick <= begun + Watched && battle.Squads.Any(squad => squad.Side == side && squad.IsActive))
            {
                away = FixedMath.Sqrt(MiddleOf(battle, side).SquaredDistanceTo(from));
            }

            foreach (BattleFigure figure in battle.Figures)
            {
                BattleSquad squad = battle.SquadOf(figure.Id);
                (int X, int Y) moved = (0, 0);
                if (figure.IsAlive && figure.Victim >= 0 && !wasInterrupted[figure.Id] && !figure.IsInterrupted && !battle.IsCharging(figure) && IsInReach(battle, squad, figure, before))
                {
                    moved = (figure.Position.X - before[figure.Id].X, figure.Position.Y - before[figure.Id].Y);
                    way[squad.Side] += LengthOf(moved);
                    fought[squad.Side]++;
                }

                Queue<(int X, int Y)> steps = lastSecond[figure.Id];
                steps.Enqueue(moved);
                if (steps.Count > Battle.TicksPerSecond)
                {
                    steps.Dequeue();
                }

                fastest = squad.Side == side ? Math.Max(fastest, LengthOf((steps.Sum(step => step.X), steps.Sum(step => step.Y)))) : fastest;
            }

            CountPairs(battle, ref inside, ref touching);
        }

        return new Result(away, way[side], fastest, fought[side], way[1 - side], fought[1 - side], inside * FixedMath.Whole / Math.Max(1, touching), (battle.Tick - begun) / Battle.TicksPerSecond);
    }

    private static long LengthOf((int X, int Y) step) => FixedMath.Sqrt(((long)step.X * step.X) + ((long)step.Y * step.Y));

    private static bool IsInReach(Battle battle, BattleSquad squad, BattleFigure figure, BattlePoint[] before)
    {
        long reach = squad.Unit.Melee.Reach + squad.Unit.Radius + battle.SquadOf(figure.Victim).Unit.Radius;
        return before[figure.Id].SquaredDistanceTo(before[figure.Victim]) <= reach * reach;
    }

    private static void CountPairs(Battle battle, ref long inside, ref long touching)
    {
        BattleFigure[] alive = [.. battle.Squads.Where(squad => squad.IsActive).SelectMany(squad => squad.Figures).Where(figure => figure.IsAlive)];
        for (int first = 0; first < alive.Length; first++)
        {
            for (int second = first + 1; second < alive.Length; second++)
            {
                long touch = battle.SquadOf(alive[first].Id).Unit.Radius + battle.SquadOf(alive[second].Id).Unit.Radius;
                long squared = alive[first].Position.SquaredDistanceTo(alive[second].Position);
                touching += squared < touch * touch ? 1 : 0;
                inside += squared * 4 < touch * touch ? 1 : 0;
            }
        }
    }

    private static BattlePoint MiddleOf(Battle battle, int side)
    {
        BattleFigure[] alive = [.. battle.Squads.Where(squad => squad.Side == side).SelectMany(squad => squad.Figures).Where(figure => figure.IsAlive)];
        return alive.Length == 0 ? default : new((int)alive.Average(figure => figure.Position.X), (int)alive.Average(figure => figure.Position.Y));
    }
}
