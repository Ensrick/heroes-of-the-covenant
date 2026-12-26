using System.Diagnostics;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>
/// Finds out how many enemies a large creature is a match for, what it does to those who surround it, and what it is worth in
/// whole armies. On both sides captains lead.
/// </summary>
internal sealed class GiantReport(GameContent content, IReadOnlyList<UnitDef> troops)
{
    /// <summary>Whoever is at least this heavy and goes on foot counts as large, in kilograms.</summary>
    private const int Large = 300;

    private const int MostSquads = 4;

    /// <summary>Somebody is surrounded by at least this many enemies who can reach them.</summary>
    private const int Crowd = 4;

    /// <summary>What an army of about seven squads costs.</summary>
    private const int ArmyPrice = 1400;

    private static readonly string[] Enemies = ["light-infantry", "goblin", "heavy-infantry", "archer", "light-cavalry", "heavy-cavalry"];

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    private readonly UnitDef[] _large = [.. content.Units.Values.Where(unit => unit.Role == UnitRole.Creature && unit.Mass >= Large && unit.Charge is null)
        .OrderBy(unit => unit.Price).ThenBy(unit => unit.Id, StringComparer.Ordinal)];

    /// <summary>What a creature did while it was surrounded.</summary>
    /// <param name="Hits">How many figures it hit, each once for every swing.</param>
    /// <param name="Thrown">How many of those it threw back, knocked down or flung away.</param>
    /// <param name="Down">How many of those lay on the ground afterwards.</param>
    /// <param name="Most">The most that one swing hit.</param>
    /// <param name="Crashes">How often it broke out of the crowd.</param>
    /// <param name="Run">How many it ran down on the way.</param>
    private record struct Deeds(long Ticks, long Swings, long Hits, long Thrown, long Down, long Killed, int Most, long Crashes, long Run)
    {
        public static Deeds operator +(Deeds one, Deeds other) => new(
            one.Ticks + other.Ticks, one.Swings + other.Swings, one.Hits + other.Hits, one.Thrown + other.Thrown, one.Down + other.Down, one.Killed + other.Killed, Math.Max(one.Most, other.Most),
            one.Crashes + other.Crashes, one.Run + other.Run);
    }

    public void Print(int battles, IReadOnlyList<string> parts)
    {
        Stopwatch watch = Stopwatch.StartNew();
        if (IsWanted("squads"))
        {
            PrintSquads(battles);
        }

        if (IsWanted("crowd"))
        {
            PrintCrowd(battles);
        }

        if (IsWanted("worth"))
        {
            PrintWorth(battles);
        }

        if (IsWanted("armies"))
        {
            PrintArmies(battles);
        }

        if (IsWanted("captains"))
        {
            PrintCaptains(battles);
        }

        if (IsWanted("lairs"))
        {
            PrintLairs(battles);
        }

        if (IsWanted("breath"))
        {
            new BreathReport(content, troops, [.. parts.Where(part => part.Contains('=', StringComparison.Ordinal))]).Print(battles);
        }

        if (IsWanted("time"))
        {
            PrintTime();
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");

        bool IsWanted(string part) => parts.Count == 0 || parts.Contains(part);
    }

    private void PrintSquads(int battles)
    {
        UnitDef[] enemies = [.. Enemies.Select(id => content.Units[$"base:{id}"])];
        (int Won, int Margin)[] cells = new (int, int)[_large.Length * enemies.Length * MostSquads];
        Parallel.For(0, cells.Length, Threads, cell =>
        {
            (int row, int squads) = Math.DivRem(cell, MostSquads);
            UnitDef[] others = [.. Enumerable.Repeat(enemies[row % enemies.Length], squads + 1)];
            DuelResult result = Duels.Play(content.Rules, [_large[row / enemies.Length]], others, battles, seed: 11);
            cells[cell] = (100 * result.Wins / battles, result.Margin / 100);
        });
        Console.WriteLine($"One squad of a large creature against 1 to {MostSquads} squads, from {battles} battles each. How many it wins, and by how much more of its health it keeps, both in percent.");
        Console.WriteLine($"{"creature",-24}{"price",6}  {"against",-18}{"price",6}" + string.Concat(Enumerable.Range(1, MostSquads).Select(squads => $" |{squads,8}      ")));
        for (int row = 0; row < _large.Length * enemies.Length; row++)
        {
            (UnitDef unit, UnitDef enemy) = (_large[row / enemies.Length], enemies[row % enemies.Length]);
            Console.WriteLine($"{unit.Id,-24}{unit.Price,6}  {enemy.Name,-18}{enemy.Price,6}"
                + string.Concat(cells[(row * MostSquads)..((row + 1) * MostSquads)].Select(cell => $" |{cell.Won,5}% {cell.Margin,6} ")));
        }

        Console.WriteLine();
    }

    private void PrintCrowd(int battles)
    {
        Console.WriteLine($"What one figure does in a minute while {Crowd} or more enemies can reach it, against 3 squads, from {battles} battles each");
        Console.WriteLine($"{"creature",-24}{"against",-18}{"swings",8}{"hits",8}{"a swing",9}{"most",6}{"thrown",8}{"down",7}{"killed",8}{"crashes",9}{"run down",10}{"surrounded",12}");
        foreach (UnitDef unit in _large)
        {
            foreach (UnitDef enemy in Enemies.Take(3).Select(id => content.Units[$"base:{id}"]))
            {
                Deeds[] all = new Deeds[battles];
                Parallel.For(0, battles, Threads, number => all[number] = Watch(unit, enemy, number));
                Deeds sum = all.Aggregate((one, other) => one + other);
                Console.WriteLine($"{unit.Id,-24}{enemy.Name,-18}{InAMinute(sum.Swings),8:F1}{InAMinute(sum.Hits),8:F1}{(double)sum.Hits / Math.Max(1, sum.Swings),9:F2}{sum.Most,6}"
                    + $"{InAMinute(sum.Thrown),8:F1}{InAMinute(sum.Down),7:F1}{InAMinute(sum.Killed),8:F1}{InAMinute(sum.Crashes),9:F1}{InAMinute(sum.Run),10:F1}{(double)sum.Ticks / Battle.TicksPerSecond / battles,10:F0} s");

                double InAMinute(long count) => count * 60.0 * Battle.TicksPerSecond / Math.Max(1, sum.Ticks);
            }
        }

        Console.WriteLine();
    }

    private Deeds Watch(UnitDef unit, UnitDef enemy, int number)
    {
        int side = number % 2;
        List<SquadSetup> ours = Duels.Setups([unit]);
        List<SquadSetup> theirs = Duels.Setups([enemy, enemy, enemy]);
        Battle battle = new(content.Rules, new Arena(40, 26), side == Battle.Attacker ? ours : theirs, side == Battle.Attacker ? theirs : ours, new Rng((ulong)number / 2));
        Deeds deeds = default;
        BattleAi attacker = new(Battle.Attacker);
        BattleAi defender = new(Battle.Defender);
        while (!battle.IsOver)
        {
            attacker.Act(battle);
            defender.Act(battle);
            bool[] isSurrounded = [.. battle.Figures.Select(figure => figure.IsAlive && battle.SquadOf(figure.Id).Side == side && IsSurrounded(battle, figure))];
            IReadOnlyList<BattleEvent> happened = battle.Step();
            deeds.Ticks += isSurrounded.Count(one => one);
            foreach (int figure in battle.Figures.Where(figure => battle.SquadOf(figure.Id).Side == side).Select(figure => figure.Id))
            {
                // It is hardly surrounded any more while it breaks out, but it does that because it was.
                FigureHit[] hits = [.. happened.OfType<FigureHit>().Where(hit => hit.ByFigure == figure)];
                deeds.Run += hits.Count(hit => hit.Kind == HitKind.Impact);
                deeds.Crashes += happened.Count(one => one is CrashBegun crash && crash.Figure == figure);
                if (!isSurrounded[figure])
                {
                    continue;
                }

                int struck = hits.Where(hit => hit.Kind == HitKind.Blow).Select(hit => hit.Figure).Distinct().Count();
                bool swings = struck > 0 || happened.Any(one => one is BlowMissed missed && missed.ByFigure == figure) || happened.Any(one => one is FigureAvoided avoided && avoided.ByFigure == figure);
                Stagger[] staggers = [.. happened.OfType<FigureStaggered>().Where(one => one.ByFigure == figure).Select(one => one.Stagger)];
                deeds += new Deeds(
                    0, swings ? 1 : 0, struck, staggers.Count(stagger => stagger >= Stagger.ThrownBack), staggers.Count(stagger => stagger >= Stagger.KnockedDown), KilledBy(happened, figure), struck, 0, 0);
            }
        }

        return deeds;
    }

    private static bool IsSurrounded(Battle battle, BattleFigure figure)
    {
        UnitDef unit = battle.SquadOf(figure.Id).Unit;
        int close = 0;
        foreach (BattleSquad others in battle.Squads.Where(squad => squad.Side != battle.SquadOf(figure.Id).Side && squad.IsActive))
        {
            long reach = others.Unit.Melee.Reach + others.Unit.Radius + unit.Radius;
            close += others.Figures.Count(other => other.IsAlive && other.Position.SquaredDistanceTo(figure.Position) <= reach * reach);
        }

        return close >= Crowd;
    }

    private static int KilledBy(IReadOnlyList<BattleEvent> happened, int figure)
    {
        int killed = 0;
        int by = -1;
        foreach (BattleEvent one in happened)
        {
            by = one is FigureHit hit ? hit.ByFigure : by;
            killed += one is FigureDied && by == figure ? 1 : 0;
        }

        return killed;
    }

    /// <summary>The same as in the balance report, only for these, so that it takes seconds and not minutes to find a price.</summary>
    private void PrintWorth(int battles)
    {
        int edge = Appraiser.EdgeOfTenPercent(content.Rules, troops, battles, seed: 1);
        int[] worth = new int[_large.Length];
        Parallel.For(0, _large.Length, Threads, row => worth[row] = Appraiser.WorthOf(content.Rules, _large[row], troops, battles, edge, seed: 1));
        Console.WriteLine($"What they are worth in mixed armies of the same price, from {battles} battles each. The value is the first estimate from the numbers alone.");
        Console.WriteLine($"{"creature",-24}{"value",7}{"price",7}{"worth",7}{"off",7}");
        foreach ((int row, UnitDef unit) in _large.Index())
        {
            Console.WriteLine($"{unit.Id,-24}{PointValue.Of(content.Rules, unit),7}{unit.Price,7}{worth[row],7}{100.0 * (worth[row] - unit.Price) / unit.Price,6:F0}%");
        }

        Console.WriteLine();
    }

    /// <summary>Two armies of the same price, and only one of them has the creature.</summary>
    private void PrintArmies(int battles)
    {
        UnitDef?[] rows = [null, .. _large];
        string[] lines = new string[rows.Length];
        Parallel.For(0, rows.Length, Threads, row =>
        {
            (int wins, int losses, long margin, long squares, long ticks) = (0, 0, 0, 0, 0);
            for (int pair = 0; pair < battles / 2; pair++)
            {
                Rng rng = Rng.ForPurpose(12, rows[row]?.Id ?? "none", pair);
                UnitDef[] ours = rows[row] is { } unit ? [unit, .. Appraiser.Draw(troops, ArmyPrice - unit.Price, rng)] : [.. Appraiser.Draw(troops, ArmyPrice, rng)];
                DuelResult result = Duels.Play(content.Rules, ours, Appraiser.Draw(troops, ours.Sum(one => one.Price), rng), 2, seed: 100 + (ulong)pair);
                (wins, losses, ticks) = (wins + result.Wins, losses + result.Losses, ticks + result.AverageTicks);
                (margin, squares) = (margin + result.Margin, squares + ((long)result.Margin * result.Margin));
            }

            double pairs = Math.Max(1, battles / 2);
            double mean = margin / pairs;
            double error = Math.Sqrt(Math.Max(0, (squares / pairs) - (mean * mean)) / pairs);
            lines[row] = $"{rows[row]?.Id ?? "none on either side",-24}{100.0 * wins / battles,7:F1}%{100.0 * losses / battles,7:F1}%{mean / 100,8:F1} +-{error / 100,4:F1}{ticks / pairs / Battle.TicksPerSecond,8:F0} s";
        });
        Console.WriteLine($"Armies for {ArmyPrice} gold against others for as much, of which only the first has one squad of the creature, from {battles} battles each. In percent.");
        Console.WriteLine($"{"creature",-24}{"won",8}{"lost",8}{"keeps more",15}{"time",10}");
        Console.WriteLine(string.Join(Environment.NewLine, lines));
        Console.WriteLine();
    }

    /// <summary>The same battles once with captains who know what wide swings do, and once with captains who do not. The other side always has the usual ones.</summary>
    private void PrintCaptains(int battles)
    {
        Console.WriteLine($"How often the side wins whose captain minds wide swings, and one who does not, and by how much more health it keeps, from {battles} battles each. In percent.");
        Console.WriteLine($"{"who has a large creature",-28} |{"minds",8}{"",8} |{"does not",8}{"",8} |{"difference",12}");
        foreach ((string name, bool ours, bool theirs) in ((string, bool, bool)[])[("only the others", false, true), ("only this side", true, false), ("both", true, true)])
        {
            (int Won, long Kept)[][] results = [.. ((bool[])[true, false]).Select(minds => Play(battles, ours, theirs, minds))];
            double[] differences = [.. results[0].Zip(results[1], (one, other) => (one.Kept - other.Kept) / 100.0)];
            double mean = differences.Average();
            double error = Math.Sqrt(differences.Average(difference => (difference - mean) * (difference - mean)) / battles);
            Console.WriteLine($"{name,-28}" + string.Concat(results.Select(row => $" |{100.0 * row.Sum(one => one.Won) / battles,7:F1}%{row.Average(one => one.Kept) / 100,7:F1} ")) + $" |{mean,6:F1} +-{error,4:F1}");
        }

        Console.WriteLine();
    }

    private (int Won, long Kept)[] Play(int battles, bool haveOurs, bool haveTheirs, bool minds)
    {
        (int, long)[] results = new (int, long)[battles];
        Parallel.For(0, battles, Threads, number =>
        {
            (int pair, int side) = Math.DivRem(number, 2);
            Rng rng = Rng.ForPurpose(14, "captains", pair);
            UnitDef creature = _large[rng.Next(_large.Length)];
            SquadSetup[] ours = Army(haveOurs, creature, rng);
            SquadSetup[] theirs = Army(haveTheirs, creature, rng);
            Battle battle = new Encounter(content.Rules, side == Battle.Attacker ? ours : theirs, side == Battle.Attacker ? theirs : ours).Begin(seed: 15, pair);
            BattlePlan plan = BattlePlan.All[pair % BattlePlan.All.Count] with { MindsSwings = minds };
            BattleAi captain = new(side, plan: plan);
            BattleAi other = new(1 - side);
            while (!battle.IsOver)
            {
                (side == Battle.Attacker ? captain : other).Act(battle);
                (side == Battle.Attacker ? other : captain).Act(battle);
                battle.Step();
            }

            results[number] = (battle.HasLost(1 - side) ? 1 : 0, Share(battle, side) - Share(battle, 1 - side));
        });
        return results;

        SquadSetup[] Army(bool hasCreature, UnitDef creature, Rng rng) =>
            [.. Duels.Setups(hasCreature ? [creature, .. Appraiser.Draw(troops, ArmyPrice - creature.Price, rng)] : Appraiser.Draw(troops, ArmyPrice, rng))];

        static long Share(Battle battle, int side)
        {
            BattleSquad[] squads = [.. battle.Squads.Where(squad => squad.Side == side)];
            return FixedMath.Whole * squads.Sum(squad => squad.Figures.Sum(figure => (long)Math.Max(0, figure.Health))) / squads.Sum(squad => (long)squad.MaximumHealth * squad.Figures.Count);
        }
    }

    /// <summary>The first army of a game against everybody in a lair who has a large creature with them. Nobody casts a spell.</summary>
    private void PrintLairs(int battles)
    {
        UnitDef[] first = [.. content.Rules.StartingArmy.Select(squad => content.Units[squad.Unit])];
        UnitDef[] more = [.. first, .. ((string[])["heavy-infantry", "archer", "archer"]).Select(id => content.Units[$"base:{id}"])];
        (string Name, UnitDef[] Units)[] armies = [("first army", first), ("and 3 more", more), ("two of them", [.. first, .. first])];
        (PlaceDef Place, UnitDef[] Guards)[] lairs = [.. content.Places.Values.OrderBy(place => place.Tier).ThenBy(place => place.Id, StringComparer.Ordinal)
            .SelectMany(place => (place.OtherGuards ?? []).Prepend(place.Guards).Select(guards => (place, guards.Select(guard => content.Units[guard.Unit]).ToArray())))
            .Where(lair => lair.Item2.Any(_large.Contains))];
        string[] lines = new string[lairs.Length];
        Parallel.For(0, lairs.Length, Threads, row =>
        {
            (PlaceDef place, UnitDef[] guards) = lairs[row];
            string names = string.Join(", ", guards.GroupBy(unit => unit.Name).Select(group => $"{group.Count()} {group.Key}"));
            lines[row] = $"{place.Name,-14}{names,-34}{guards.Sum(unit => unit.Price),6}" + string.Concat(armies.Select(army =>
            {
                DuelResult result = Duels.Play(content.Rules, army.Units, guards, battles, seed: 16);
                return $" |{100.0 * result.Wins / battles,5:F0}% {result.Margin / 100,6} ";
            }));
        });
        Console.WriteLine($"Armies against lairs with a large creature, from {battles} battles each. How many they win, and by how much more of its health the army keeps, both in percent.");
        Console.WriteLine($"{"lair",-14}{"guards",-34}{"price",6}" + string.Concat(armies.Select(army => $" | {army.Name,-13}")));
        Console.WriteLine($"{"",-48}{"",6}" + string.Concat(armies.Select(army => $" | {army.Units.Sum(unit => unit.Price),-13}")));
        Console.WriteLine(string.Join(Environment.NewLine, lines));
        Console.WriteLine();
    }

    private void PrintTime()
    {
        const int Repeats = 40;
        Console.WriteLine("Millionths of a second for a tick of a battle on one thread, 12 squads against 12");
        foreach ((string name, int large) in ((string, int)[])[("no large creature", 0), ("one on each side", 1), ("three on each side", 3)])
        {
            List<SquadSetup>[] armies = [.. Enumerable.Range(0, Repeats * 2).Select(number =>
            {
                Rng rng = Rng.ForPurpose(13, "time", number);
                return Duels.Setups([.. Enumerable.Range(0, 12).Select(place => place < large ? _large[rng.Next(_large.Length)] : troops[rng.Next(troops.Count)])]);
            })];
            foreach (bool isCounted in (bool[])[false, true])
            {
                long ticks = 0;
                Stopwatch watch = Stopwatch.StartNew();
                for (int number = 0; number < Repeats; number++)
                {
                    Battle battle = new Encounter(content.Rules, armies[2 * number], armies[(2 * number) + 1]).Begin(5, number);
                    BattleAi.PlayOut(battle);
                    ticks += battle.Tick;
                }

                if (isCounted)
                {
                    Console.WriteLine($"{name,-24}{watch.Elapsed.TotalMicroseconds / ticks,8:F1}");
                }
            }
        }

        Console.WriteLine();
    }
}
