using System.Diagnostics;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <summary>
/// Finds out why an army of the table has no answer: because of its numbers, or because the captains of the others lead them badly. The
/// armies are those of <see cref="ArmyTableReport"/>. One side follows its captain, but somebody leads a part of it by a simple rule, see
/// <see cref="Flanking"/>. If such a rule wins clearly more often, the captains miss something that a player will find.
/// </summary>
internal sealed class PlanReport(GameContent content, IReadOnlyList<UnitDef> troops)
{
    private const int LookTicks = Battle.TicksPerSecond / 2;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    private static readonly Way[] Ways =
    [
        new("the captain leads everybody"),
        new("riders straight at the archers", Flanking.Straight),
        new("riders around both wings", Flanking.AroundBothWings),
        new("riders around one wing", Flanking.AroundOneWing),
        new("around both wings, others wait", Flanking.WhileOthersWait(Flanking.AroundBothWings), NeedsOthers: true),
        new("around both, once others fight", Flanking.OnceTheyFight(Flanking.AroundBothWings), NeedsOthers: true),
        new("archers count 2 times for riders", Flanking.IfShootersCount(2)),
        new("archers count 4 times for riders", Flanking.IfShootersCount(4)),
        new("archers count 16 times for riders", Flanking.IfShootersCount(16)),
        new("the same for all who are mounted", Flanking.IfShootersCount(16, Flanking.IsMounted)),
        new("all at the closest, no line", Flanking.Rush),
        new("all at the archers, no line", Flanking.RushAtArchers),
    ];

    private readonly Muster _muster = new(content, troops);

    /// <param name="Lead">What is done right after the captain of the side has given orders. Null for nothing.</param>
    /// <param name="Change">What is different about this captain, see <see cref="CaptainReport.Changed"/>.</param>
    /// <param name="NeedsOthers">Whether it means nothing in an army of nobody but those who are led.</param>
    private sealed record Way(string Name, Func<int, Action<Battle>>? Lead = null, string? Change = null, bool NeedsOthers = false);

    /// <param name="Won">In percent. A battle that nobody wins counts half.</param>
    /// <param name="Led">Whether somebody is there who could be led.</param>
    /// <param name="Reached">Share of those who are led, by what they are worth, who ever strike at archers.</param>
    /// <param name="After">After how many seconds the first of them do.</param>
    /// <param name="LostBefore">What each squad has lost until then, or until it falls, in percent.</param>
    /// <param name="AtArchers">Of the time in which they strike at somebody, in percent.</param>
    /// <param name="ByShots">Of the damage that they take, in percent.</param>
    /// <param name="ArchersLeft">Of the archers of the enemy at the end, in percent.</param>
    private readonly record struct Tale(double Won, bool Led, double Reached, double? After, double LostBefore, double AtArchers, double ByShots, double ArchersLeft, double Seconds);

    /// <param name="options">Words for sizes and champions as in the table, "ours=EF" and "theirs=A" for the letters of its armies, and plans for captains like "shooters=12000".</param>
    public void Print(int battles, IReadOnlyList<string> options)
    {
        const string Ours = "ours=";
        const string Theirs = "theirs=";
        Stopwatch watch = Stopwatch.StartNew();
        battles = Math.Max(2, battles / 2 * 2);
        string[] letters = [.. options.Where(option => option.StartsWith(Ours, StringComparison.Ordinal) || option.StartsWith(Theirs, StringComparison.Ordinal))];
        Way[] ways = [.. Ways, .. options.Except(letters).Where(option => option.Contains('=')).Select(change => new Way(change, Change: change))];
        Muster.Entry[] ours = Named(Ours) ?? [.. _muster.Armies.SkipLast(1).Where(army => army.Draw(2400, new(1)).Any(unit => unit is { Role: UnitRole.Cavalry, Ranged: null }))];
        Muster.Entry[] theirs = Named(Theirs) ?? [_muster.Armies[0]];
        Muster.Size[] sizes = [.. Muster.Sizes.Where(size => options.Contains(size.Word)).DefaultIfEmpty(Muster.Sizes[1])];
        Champions champions = options.Contains("champions") ? Champions.WithBoth : Champions.None;
        Console.WriteLine($"One side of a battle is led by its captain, but somebody leads its riders by a simple rule, and the other side by its captain alone. An army without riders has everybody led who fights hand to hand. {battles} battles for each row.");
        Console.WriteLine("In percent: battles won, those who are led and reach the archers, after how many seconds the first ones do, what each squad has lost by then, how much of their");
        Console.WriteLine("fighting is against archers, how much of what hurts them are shots, and which part of the archers is left at the end. Then how long a battle takes.");
        foreach (Muster.Size size in sizes)
        {
            foreach (Muster.Entry other in theirs)
            {
                Console.WriteLine();
                Console.WriteLine($"Against {other.Name}, {_muster.GoldFor(size)} gold on each side{(size.Slots is { } slots ? $", {slots} squads fight at once" : string.Empty)}{(champions != Champions.None ? ", with champions" : string.Empty)}");
                Console.WriteLine($"{"army",-60}{"who leads",-34}{"won",6}{"reach",7}{"after",8}{"lost",6}{"at them",9}{"shots",7}{"archers",9}{"time",7}");
                foreach (Muster.Entry army in ours.Where(army => army != other))
                {
                    bool hasOthers = army.Draw(2400, new(1)).DistinctBy(unit => unit.Role).Count() > 1;
                    foreach (Way way in ways.Where(way => hasOthers || !way.NeedsOthers))
                    {
                        Tale[] tales = new Tale[battles];
                        Parallel.For(0, battles, Threads, number => tales[number] = Fight(army, other, way, size, champions, number));
                        Tale[] led = [.. tales.Where(tale => tale.Led)];
                        double? after = tales.Average(tale => tale.After);
                        Console.WriteLine($"{(way == ways[0] ? army.Name : string.Empty),-60}{way.Name,-34}{tales.Average(tale => tale.Won),5:F1}%" + (led.Length == 0 ? string.Empty
                            : $"{led.Average(tale => tale.Reached),6:F0}%{(after is null ? "-" : $"{after:F1} s"),8}{led.Average(tale => tale.LostBefore),5:F0}%{led.Average(tale => tale.AtArchers),8:F0}%{led.Average(tale => tale.ByShots),6:F0}%{tales.Average(tale => tale.ArchersLeft),8:F0}%")
                            + $"{tales.Average(tale => tale.Seconds),5:F0} s");
                    }
                }
            }
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");

        Muster.Entry[]? Named(string name) => letters.FirstOrDefault(option => option.StartsWith(name, StringComparison.Ordinal)) is { } found
            ? [.. found[name.Length..].Select(letter => _muster.Armies[letter - Muster.LetterOf(0)])] : null;
    }

    private Tale Fight(Muster.Entry army, Muster.Entry other, Way way, Muster.Size size, Champions champions, int number)
    {
        (int pair, int side) = Math.DivRem(number, 2);
        Battle battle = _muster.Begin(army, other, side, size, champions, pair);
        BattlePlan? plan = way.Change is null ? null : CaptainReport.Changed(new BattlePlan(way.Change), way.Change);
        (BattleAi ours, BattleAi theirs) = (new(side, plan: plan), new(1 - side));
        Action<Battle>? lead = way.Lead?.Invoke(side);
        Dictionary<BattleSquad, (int Tick, int Strength)> arrived = [];
        (long atArchers, long atAll, long shots, long hurt) = (0, 0, 0, 0);
        while (!battle.IsOver)
        {
            (side == Battle.Attacker ? ours : theirs).Act(battle);
            (side == Battle.Attacker ? theirs : ours).Act(battle);
            lead?.Invoke(battle);
            foreach (FigureHit hit in battle.Step().OfType<FigureHit>().Where(hit => IsOurs(battle.SquadOf(hit.Figure))))
            {
                (shots, hurt) = (shots + (hit.Kind is HitKind.Shot or HitKind.Burst ? hit.Damage : 0), hurt + hit.Damage);
            }

            if (battle.Tick % LookTicks != 0)
            {
                continue;
            }

            foreach (BattleSquad squad in battle.Squads.Where(squad => squad.IsActive && IsOurs(squad)))
            {
                BattleFigure[] fighting = [.. squad.Figures.Where(figure => figure.IsAlive && figure.Victim >= 0)];
                int soft = fighting.Count(figure => Flanking.IsSoft(battle.SquadOf(figure.Victim)));
                (atArchers, atAll) = (atArchers + soft, atAll + fighting.Length);
                if (soft > 0)
                {
                    arrived.TryAdd(squad, (battle.Tick, squad.Strength));
                }
            }
        }

        BattleSquad[] led = [.. battle.Squads.Where(IsOurs)];
        BattleSquad[] archers = [.. battle.Squads.Where(squad => squad.Side != side && Flanking.IsSoft(squad))];
        double worth = Math.Max(1, led.Sum(squad => (double)squad.StrengthAtStart));
        return new Tale(
            battle.HasLost(1 - side) ? 100 : battle.HasLost(side) ? 0 : 50,
            led.Length > 0 && archers.Length > 0,
            100 * arrived.Keys.Sum(squad => squad.StrengthAtStart) / worth,
            arrived.Count == 0 ? null : (double)arrived.Values.Min(found => found.Tick) / Battle.TicksPerSecond,
            100 * led.Sum(squad => squad.StrengthAtStart - (arrived.TryGetValue(squad, out (int Tick, int Strength) found) ? found.Strength : squad.Strength)) / worth,
            100.0 * atArchers / Math.Max(1, atAll),
            100.0 * shots / Math.Max(1, hurt),
            100 * archers.Sum(squad => (double)squad.Strength) / Math.Max(1, archers.Sum(squad => (double)squad.StrengthAtStart)),
            (double)battle.Tick / Battle.TicksPerSecond);

        bool IsOurs(BattleSquad squad) => squad.Side == side && Flanking.IsLed(battle, squad);
    }
}
