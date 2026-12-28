using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>
/// Finds out how well captains choose whom they go for. They fight against captains who only go for whoever is closest, as all of
/// them once did, and against riders who only want to be followed.
/// </summary>
internal sealed class CaptainReport(GameContent content, IReadOnlyList<UnitDef> troops)
{
    /// <summary>How often each pair of armies meets: each captain leads each army once as the attacker and once as the defender.</summary>
    private const int Swaps = 4;

    /// <summary>The armies are worth the same but for this many percent.</summary>
    private const int Tolerance = 2;

    /// <summary>What a squad costs on average, for an army of so many squads.</summary>
    private const int UsualPrice = 190;

    /// <summary>Riders who are farther away than this from edge to edge are followed, and not fought.</summary>
    private const int Touch = 3 * BattlePoint.Tile / 2;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    private readonly UnitDef[] _onFoot = [.. troops.Where(unit => unit.Role != UnitRole.Cavalry)];
    private readonly UnitDef[] _mounted = [.. troops.Where(unit => unit.Role == UnitRole.Cavalry)];
    private readonly UnitDef[] _creatures = [.. content.Units.Values.Where(unit => unit.Role == UnitRole.Creature && unit.Follows is not null).OrderBy(unit => unit.Id, StringComparer.Ordinal)];
    private readonly UnitDef _champion = Casters.Of(content);

    /// <param name="Battles">In how many battles the riders were led like this.</param>
    /// <param name="Won">Of the side of the riders, in percent.</param>
    /// <param name="Followed">What the enemies who follow the riders and cannot catch them are worth, in percent of the riders, on average while they live.</param>
    /// <param name="Squads">How many squads that is.</param>
    private readonly record struct Ride(int Won, int Lost, int Followed, double Squads, int Seconds);

    /// <param name="Lead">Leads the riders. Without it the captain does.</param>
    /// <param name="OthersWait">Whether the rest of the army stays where it is until an enemy is near.</param>
    /// <param name="IsThere">Whether there are any riders at all.</param>
    private sealed record Way(string Name, Action<Battle, BattleSquad>? Lead = null, bool OthersWait = false, bool IsThere = true);

    public void Print(int battles, IReadOnlyList<string> options)
    {
        Stopwatch watch = Stopwatch.StartNew();
        string[] parts = [.. options.Where(option => !option.Contains('='))];
        BattlePlan?[] plans = [.. options.Where(option => option.Contains('=')).Select(change => Changed(new BattlePlan(change), change)).DefaultIfEmpty(null)];
        if (IsWanted("against"))
        {
            foreach (BattlePlan? plan in plans)
            {
                PrintAgainst(battles, plan);
            }
        }

        if (IsWanted("same"))
        {
            PrintSame(battles, plans);
        }

        if (IsWanted("riders"))
        {
            PrintRiders(battles);
        }

        if (IsWanted("habits"))
        {
            PrintHabits(battles, plans);
        }

        if (IsWanted("time"))
        {
            PrintTime();
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");

        bool IsWanted(string part) => parts.Length == 0 || parts.Contains(part);
    }

    /// <summary>A captain who sends every squad at whoever is closest, a little farther at those against whom it is strong.</summary>
    private static BattleAi Former(int side) => new(side, ClosestTarget);

    private static BattleAi Present(int side) => new(side);

    /// <summary>A plan with other numbers, like "risk=0,soft=12000".</summary>
    internal static BattlePlan Changed(BattlePlan plan, string change)
    {
        JsonObject numbers = JsonSerializer.SerializeToNode(plan, JsonSerializerOptions.Web)!.AsObject();
        foreach (string[] pair in change.Split(',').Select(part => part.Split('=')))
        {
            numbers[pair[0]] = bool.TryParse(pair[1], out bool isOn) ? isOn : int.Parse(pair[1]);
        }

        return numbers.Deserialize<BattlePlan>(JsonSerializerOptions.Web)!;
    }

    /// <summary>The captain whom a battle gives to a side, with other numbers for him. Everything else about him stays as it is.</summary>
    /// <param name="change">See <see cref="Changed"/>. Null for the one of the game.</param>
    internal static BattleAi Drawn(Battle battle, int side, string? change) =>
        new(side, plan: change is null ? null : Changed(BattlePlan.All[battle.DiceOfCaptain(side).Next(BattlePlan.All.Count)], change));

    private void PrintAgainst(int battles, BattlePlan? plan)
    {
        int pairs = Math.Max(1, battles / Swaps);
        (string Name, UnitDef[] One, UnitDef[] Other)[] kinds =
        [
            ("drawn by lot", [.. troops], [.. troops]),
            ("infantry and archers against riders", _onFoot, _mounted),
            ("creatures against people", _creatures, [.. troops]),
        ];
        (string Name, int From, int To)[] sizes = [("2 to 4 squads", 2, 4), ("6 to 8 squads", 6, 8), ("12 squads", 12, 12)];
        Console.WriteLine($"Captains against those who only go for whoever is closest, from {pairs * Swaps} battles for each number, with a champion on both sides.");
        Console.WriteLine("In percent: won, lost, and how much more of its health the side of the captains keeps.");
        Console.WriteLine($"{plan?.Name ?? string.Empty,-38}" + string.Concat(sizes.Select(size => $" |{size.Name,14}{"lost",6}{"keeps",7}")));
        List<(double Won, double Lost, double Margin)> all = [];
        foreach ((string name, UnitDef[] one, UnitDef[] other) in kinds)
        {
            (double Won, double Lost, double Margin)[] row = [.. sizes.Select(size => Measure(one, other, size.From, size.To, pairs, plan))];
            all.AddRange(row);
            Console.WriteLine($"{name,-38}" + string.Concat(row.Select(result => $" |{result.Won,13:F1}%{result.Lost,5:F0}%{result.Margin,6:F1}%")));
        }

        Console.WriteLine($"{"all together",-38} |{all.Average(result => result.Won),13:F1}%{all.Average(result => result.Lost),5:F0}%{all.Average(result => result.Margin),6:F1}%");

        Console.WriteLine();
    }

    private (double Won, double Lost, double Margin) Measure(UnitDef[] one, UnitDef[] other, int from, int to, int pairs, BattlePlan? plan)
    {
        int[] results = new int[pairs * Swaps];
        long[] margins = new long[results.Length];
        Parallel.For(0, results.Length, Threads, number =>
        {
            (int pair, int swap) = Math.DivRem(number, Swaps);
            Rng rng = Rng.ForPurpose(2, "captains", (to * 100_000) + pair);
            (SquadSetup[] first, SquadSetup[] second) = Draw(one, other, rng.Between(from, to), rng);
            int side = swap % 2 == 0 ? Battle.Attacker : Battle.Defender;
            (SquadSetup[] ours, SquadSetup[] theirs) = swap / 2 == 0 ? (first, second) : (second, first);
            Battle battle = Begin(side, ours, theirs, pair);
            Play(battle, side, new BattleAi(side, plan: plan), Former(1 - side));
            results[number] = battle.HasLost(1 - side) ? 1 : battle.HasLost(side) ? -1 : 0;
            margins[number] = HealthLeft(battle, side) - HealthLeft(battle, 1 - side);
        });
        return (100.0 * results.Count(result => result > 0) / results.Length, 100.0 * results.Count(result => result < 0) / results.Length, margins.Average() / 100);
    }

    /// <summary>With the same army on both sides only the captains decide, so this shows best which of them is the better one.</summary>
    private void PrintSame(int battles, BattlePlan?[] plans)
    {
        int[] sizes = [3, 8, 12];
        Console.WriteLine($"The same against captains with the same army, from {battles} battles for each number. In percent, and a battle without a winner counts half. Behind it, how many of 100 champions of the side went down in battles that it won, and in the others.");
        Console.WriteLine($"{string.Empty,-38}" + string.Concat(sizes.Select(size => $" |{$"{size} squads",16}{"no spells",16}")));
        foreach (BattlePlan? plan in plans)
        {
            Console.WriteLine($"{plan?.Name ?? "drawn by lot",-38}" + string.Concat(sizes.Select(size => $" |{WithSame(size, battles, plan, hasSpells: true),16}{WithSame(size, battles, plan, hasSpells: false),16}")));
        }

        Console.WriteLine();
    }

    private string WithSame(int size, int battles, BattlePlan? plan, bool hasSpells)
    {
        int[] results = new int[battles];
        int[] down = new int[battles];
        Parallel.For(0, battles, Threads, number =>
        {
            Rng rng = Rng.ForPurpose(9, "same", (size * 100_000) + (number / 2));
            UnitDef[] army = [_champion, .. Enumerable.Range(1, size - 1).Select(_ => troops[rng.Next(troops.Count)])];
            SquadSetup[] setups = hasSpells ? Setups(army) : [.. Duels.Setups(army)];
            int side = number % 2;
            Battle battle = Begin(side, setups, setups, number / 2);
            Play(battle, side, new BattleAi(side, plan: plan), Former(1 - side));
            results[number] = battle.HasLost(1 - side) ? 2 : battle.HasLost(side) ? 0 : 1;
            down[number] = battle.Squads.Count(squad => squad.Side == side && squad.Unit.Role == UnitRole.Champion && squad.IsDown);
        });
        return $"{results.Average() * 50:F1}%, {DownIf(isWon: true):F0} {DownIf(isWon: false):F0}";

        double DownIf(bool isWon) => 100 * down.Where((_, number) => results[number] == 2 == isWon).DefaultIfEmpty().Average();
    }

    /// <summary>One squad of riders is led by hand, or like all others. Both sides have the same kind of captains.</summary>
    private void PrintRiders(int battles)
    {
        int pairs = Math.Max(1, battles / 2);
        Way[] ways =
        [
            new("led by the captain"),
            new("in circles", Riding.Circle),
            new("in circles, others wait", Riding.Circle, OthersWait: true),
            new("strike the weak", Riding.StrikeTheWeak),
            new("others wait", OthersWait: true),
            new("not there", IsThere: false),
        ];
        (string Name, Func<int, BattleAi> Captain)[] captains = [("go for the closest", Former), ("choose", Present)];
        int[] sizes = [4, 8];
        Console.WriteLine($"One squad of riders among 4 or 8 squads against an army that is worth as much as all of them, from {pairs * 2} battles for each number. In percent: won, lost,");
        Console.WriteLine("and what the enemies are worth who follow the riders and cannot catch them, in percent of the riders. Then how many squads that is, and how many seconds a battle takes.");
        Console.WriteLine($"{"Captains of both sides",-24}{"riders",-18}{"",-25}" + string.Concat(sizes.Select(size => $" |{$"{size} squads",10}{"lost",6}{"follow",8}{"squads",8}{"time",6}")));
        foreach ((string captain, Func<int, BattleAi> captainOf) in captains)
        {
            foreach (UnitDef riders in _mounted.Where(unit => unit.Price < 300))
            {
                foreach (Way way in ways)
                {
                    Console.WriteLine($"{captain,-24}{riders.Name,-18}{way.Name,-25}" + string.Concat(sizes.Select(size => Ridden(riders, size, pairs, captainOf, way))
                        .Select(ride => $" |{ride.Won,9}%{ride.Lost,5}%{ride.Followed,7}%{ride.Squads,8:F1}{ride.Seconds,4} s")));
                }
            }
        }

        Console.WriteLine();
    }

    private Ride Ridden(UnitDef riders, int size, int pairs, Func<int, BattleAi> captainOf, Way way)
    {
        Battle[] played = new Battle[pairs * 2];
        long[] followed = new long[played.Length];
        double[] squads = new double[played.Length];
        Parallel.For(0, played.Length, Threads, number =>
        {
            (int pair, int swap) = Math.DivRem(number, 2);
            Rng rng = Rng.ForPurpose(3, riders.Id, (size * 100_000) + pair);
            UnitDef[] rest = [.. Enumerable.Range(0, size - 2).Select(_ => troops[rng.Next(troops.Count)])];
            SquadSetup[] ours = Setups([.. way.IsThere ? [riders] : Array.Empty<UnitDef>(), _champion, .. rest]);
            SquadSetup[] theirs = Setups([_champion, .. DrawWorth(troops, rest.Sum(unit => unit.Price) + riders.Price, rng)]);
            Battle battle = Begin(swap, ours, theirs, pair);
            BattleSquad led = battle.Squads.First(squad => squad.Side == swap);
            long worth = 0;
            int ticks = 0;
            int count = 0;
            bool waits = way.OthersWait;
            Play(battle, swap, captainOf(swap), captainOf(1 - swap), now =>
            {
                waits = waits && !now.Squads.Any(squad => squad.Side == swap && squad != led && now.IsNear(squad));
                foreach (BattleSquad squad in now.Squads.Where(squad => waits && squad.Side == swap && squad.IsActive && squad.Order.Kind != OrderKind.Guard))
                {
                    now.Give(new BattleCommand(swap, squad.Index, SquadOrder.Guard));
                }

                if (way.Lead is not null && led.IsActive)
                {
                    way.Lead(now, led);
                }

                if (way.IsThere && led.IsActive && now.Tick % Battle.TicksPerSecond == 0 && now.Squads.Any(squad => squad.Side == swap && now.IsNear(squad)))
                {
                    BattleSquad[] after = [.. now.Squads.Where(squad => squad.Side != swap && squad.IsActive && squad.Quarry == led.Index && !squad.HasShotsLeft
                        && squad.Speed * 5 / 4 < led.Speed && Riding.GapBetween(squad, led) > Touch)];
                    (worth, count, ticks) = (worth + after.Sum(squad => squad.Strength), count + after.Length, ticks + 1);
                }
            });
            played[number] = battle;
            followed[number] = ticks == 0 ? 0 : worth * 100 / ticks / riders.Price;
            squads[number] = ticks == 0 ? 0 : (double)count / ticks;
        });
        return new Ride(
            Share((battle, side) => battle.HasLost(1 - side)), Share((battle, side) => battle.HasLost(side)),
            (int)followed.Average(), squads.Average(), (int)played.Average(battle => battle.Tick / Battle.TicksPerSecond));

        int Share(Func<Battle, int, bool> isCounted) => (played.Index().Count(battle => isCounted(battle.Item, battle.Index % 2)) * 200 + played.Length) / (2 * played.Length);
    }

    /// <summary>
    /// How often squads turn from one enemy to another, and how much of it is the same when the same armies meet again. Until
    /// somebody strikes, nothing is up to the dice of the fight.
    /// </summary>
    private void PrintHabits(int battles, BattlePlan?[] plans)
    {
        const int Meetings = 4;
        Console.WriteLine($"How captains lead 8 squads against 8, from {battles} battles for each row, with the same kind of captains on both sides");
        Console.WriteLine($"{string.Empty,-38} | changes of target in a minute, for each squad | back to the one before | squads that go for the same enemy first when the armies meet again");
        foreach ((string name, Func<int, BattleAi> captain) in plans.Select(plan => (plan?.Name ?? "choose", (Func<int, BattleAi>)(side => new BattleAi(side, plan: plan)))).Prepend(("go for the closest", Former)))
        {
            long[] changes = new long[battles];
            long[] returns = new long[battles];
            long[] lived = new long[battles];
            int[][] first = new int[battles][];
            Parallel.For(0, battles, Threads, number =>
            {
                (int pair, int meeting) = Math.DivRem(number, Meetings);
                Rng rng = Rng.ForPurpose(5, "habits", pair);
                (SquadSetup[] ours, SquadSetup[] theirs) = Draw([.. troops], [.. troops], 8, rng);
                Battle battle = new Encounter(content.Rules, ours, theirs).Begin(seed: 6, number);
                int[] last = [.. battle.Squads.Select(_ => -1)];
                int[] before = [.. last];
                first[number] = [.. last];
                Play(battle, Battle.Attacker, captain(Battle.Attacker), captain(Battle.Defender), now =>
                {
                    foreach (BattleSquad squad in now.Squads.Where(squad => squad.IsActive))
                    {
                        lived[number]++;
                        if (squad.Order.Kind != OrderKind.Attack || squad.Order.TargetSquad == last[squad.Index])
                        {
                            continue;
                        }

                        changes[number] += last[squad.Index] >= 0 && now.Squads[last[squad.Index]].IsActive ? 1 : 0;
                        returns[number] += before[squad.Index] == squad.Order.TargetSquad ? 1 : 0;
                        (before[squad.Index], last[squad.Index]) = (last[squad.Index], squad.Order.TargetSquad);
                        first[number][squad.Index] = first[number][squad.Index] < 0 ? squad.Order.TargetSquad : first[number][squad.Index];
                    }
                });
            });
            int same = 0;
            int all = 0;
            for (int number = 0; number < battles; number++)
            {
                int[] once = first[number / Meetings * Meetings];
                same += number % Meetings == 0 ? 0 : first[number].Zip(once).Count(squad => squad.First == squad.Second);
                all += number % Meetings == 0 ? 0 : once.Length;
            }

            Console.WriteLine($"{name,-38} | {InAMinute(changes),44:F1} | {InAMinute(returns),22:F1} | {100.0 * same / Math.Max(1, all),63:F0}%");

            double InAMinute(long[] counts) => (double)counts.Sum() * 60 * Battle.TicksPerSecond / lived.Sum();
        }

        Console.WriteLine();
    }

    private void PrintTime()
    {
        const int Repeats = 60;
        Console.WriteLine("Thousandths of a second for a battle on one thread, and for a forecast from nine of them");
        foreach ((string name, Func<int, BattleAi> captain) in ((string, Func<int, BattleAi>)[])[("go for the closest", Former), ("choose", Present)])
        {
            string line = $"{name,-24}";
            foreach (int size in (int[])[3, 8, 12])
            {
                Encounter[] encounters = [.. Enumerable.Range(0, Repeats).Select(number =>
                {
                    Rng rng = Rng.ForPurpose(4, "time", (size * 1000) + number);
                    (SquadSetup[] ours, SquadSetup[] theirs) = Draw([.. troops], [.. troops], size, rng);
                    return new Encounter(content.Rules, ours, theirs);
                })];
                long ticks = 0;
                Stopwatch watch = new();
                foreach (bool isCounted in (bool[])[false, true])
                {
                    ticks = 0;
                    watch.Restart();
                    foreach ((int number, Encounter encounter) in encounters.Index())
                    {
                        Battle battle = encounter.Begin(5, number);
                        Play(battle, Battle.Attacker, captain(Battle.Attacker), captain(Battle.Defender));
                        ticks += battle.Tick;
                    }
                }

                double each = watch.Elapsed.TotalMilliseconds / Repeats;
                line += $" |{size,3} squads{each,7:F1} ms{each * Encounter.UsualForecast,7:F0} ms, {ticks / Repeats / Battle.TicksPerSecond,3} s long, {watch.Elapsed.TotalMicroseconds / ticks,5:F1} us a tick";
            }

            Console.WriteLine(line);
        }

        Console.WriteLine();
    }

    private Battle Begin(int side, SquadSetup[] ours, SquadSetup[] theirs, int number) =>
        new Encounter(content.Rules, side == Battle.Attacker ? ours : theirs, side == Battle.Attacker ? theirs : ours).Begin(seed: 2, number);

    /// <param name="before">Is called before each tick, after both captains have given their orders.</param>
    private static void Play(Battle battle, int side, BattleAi captain, BattleAi other, Action<Battle>? before = null)
    {
        (BattleAi attacker, BattleAi defender) = side == Battle.Attacker ? (captain, other) : (other, captain);
        while (!battle.IsOver)
        {
            attacker.Act(battle);
            defender.Act(battle);
            before?.Invoke(battle);
            battle.Step();
        }
    }

    private static long HealthLeft(Battle battle, int side)
    {
        BattleSquad[] squads = [.. battle.Squads.Where(squad => squad.Side == side)];
        return FixedMath.Whole * squads.Sum(squad => squad.Figures.Sum(figure => (long)Math.Max(0, figure.Health))) / squads.Sum(squad => (long)squad.MaximumHealth * squad.Figures.Count);
    }

    /// <summary>Two armies that are worth the same, each with a champion.</summary>
    private (SquadSetup[] One, SquadSetup[] Other) Draw(UnitDef[] one, UnitDef[] other, int size, Rng rng)
    {
        int gold = (size - 1) * UsualPrice;
        UnitDef[] first = DrawWorth(one, gold, rng);
        return (Setups([_champion, .. first]), Setups([_champion, .. DrawWorth(other, first.Sum(unit => unit.Price), rng)]));
    }

    /// <summary>Random squads for an amount of gold. They come as close to it as the prices allow.</summary>
    private static UnitDef[] DrawWorth(IReadOnlyList<UnitDef> units, int gold, Rng rng)
    {
        for (int tolerance = Math.Max(1, gold * Tolerance / 100); ; tolerance++)
        {
            List<UnitDef> squads = [];
            int left = gold;
            while (left > tolerance)
            {
                squads.Add(units[rng.Next(units.Count)]);
                left -= squads[^1].Price;
            }

            if (left >= -tolerance)
            {
                return [.. squads];
            }
        }
    }

    private SquadSetup[] Setups(UnitDef[] units)
    {
        FaithDef faith = content.Faiths.Values.Where(faith => content.SpellsOf(faith.Id).Count > 0).OrderBy(faith => faith.Id, StringComparer.Ordinal).First();
        return [.. Duels.Setups(units, [.. content.SpellsOf(faith.Id).Where(spell => spell.Building is null)])];
    }

    /// <summary>Whom captains went for before they looked at what somebody is worth, how weak they are, and whether they can be caught.</summary>
    private static int ClosestTarget(Battle battle, BattleSquad squad)
    {
        BattlePoint centre = squad.Centre;
        long best = long.MaxValue;
        int found = -1;
        foreach (BattleSquad enemy in battle.Squads)
        {
            if (enemy.Side == squad.Side || !enemy.IsActive || !Battle.CanSee(squad.Side, enemy))
            {
                continue;
            }

            long score = FixedMath.Sqrt(centre.SquaredDistanceTo(enemy.Centre));
            score = squad.Unit.StrongAgainst.Contains(enemy.Unit.Role) ? score * 2 / 3 : score;
            score = squad.Unit.Charge is not null && enemy.Unit.Braces ? score * 2 : score;
            score = squad.Order == SquadOrder.AttackSquad(enemy.Index) ? score * 3 / 4 : score;
            if (score < best)
            {
                best = score;
                found = enemy.Index;
            }
        }

        return found;
    }
}
