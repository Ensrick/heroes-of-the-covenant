using System.Diagnostics;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>
/// Finds out how soon a battle begins on the fields that armies of different sizes get, and whether the field itself helps one
/// side, or one kind of army, more than another.
/// </summary>
/// <param name="gap">See <see cref="Arena.Gap"/>. With another one than usual one can find out what the distance does.</param>
internal sealed class FieldReport(GameContent content, IReadOnlyList<UnitDef> troops, int gap)
{
    /// <summary>What a squad costs on average, for an army of so many squads.</summary>
    private const int UsualPrice = 190;

    /// <summary>How many squads each side has, about, where kinds of armies are compared.</summary>
    private const int UsualSquads = 8;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    /// <param name="Shot">Tick of the first shot, or null without any.</param>
    /// <param name="Blow">Tick of the first blow or collision, whether it landed or not. Null without any.</param>
    private readonly record struct Course(int? Shot, int? Blow, int End, BattleOutcome Outcome);

    public void Print(int battles, IReadOnlyList<int> sizes)
    {
        Stopwatch watch = Stopwatch.StartNew();
        PrintBeginnings(battles, sizes);
        PrintKinds(battles);
        PrintRetreats(battles);
        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    /// <summary>The same army meets itself, so only the field and the dice decide.</summary>
    private void PrintBeginnings(int battles, IReadOnlyList<int> sizes)
    {
        Console.WriteLine($"How battles begin between two equal armies drawn by lot, {gap / 1000.0} tiles apart, from {battles} battles for each row. Seconds at normal speed: the first");
        Console.WriteLine("shot, the first blow or collision in the middle and in nine battles of ten, and the end. Then how often the attacker wins and how often nobody does, in percent.");
        Console.WriteLine($"{"squads",8}{"",10}{"field",9}{"shot",8}{"blow",8}{"latest",8}{"end",7}{"attacker",10}{"nobody",8}");
        foreach ((int size, FieldLayout layout) in sizes.SelectMany(size => Enum.GetValues<FieldLayout>().Select(layout => (size, layout))))
        {
            Course[] courses = new Course[battles];
            Battle last = null!;
            Parallel.For(0, battles, Threads, number =>
            {
                Rng rng = Rng.ForPurpose(1, "fields", (size * 100_000) + number);
                SquadSetup[] army = [.. Duels.Setups([.. Enumerable.Range(0, size).Select(_ => troops[rng.Next(troops.Count)])])];

                // The same dice as an encounter with this seed.
                Arena arena = ArenaFactory.Create(Rng.ForPurpose(3, "arena", number), size, layout, gap);
                Battle battle = new(content.Rules, arena, army, army, Rng.ForPurpose(3, "battle", number));
                courses[number] = Play(battle);
                last = battle;
            });
            Console.WriteLine($"{size,8}{layout.ToString().ToLowerInvariant(),10}{$"{last.Arena.Width}x{last.Arena.Height}",9}{Usual(courses.Select(course => course.Shot), 50),8}{Usual(courses.Select(course => course.Blow), 50),8}"
                + $"{Usual(courses.Select(course => course.Blow), 90),8}{courses.Average(course => (double)course.End / Battle.TicksPerSecond),7:F0}{Share(courses, BattleOutcome.AttackerWins),9}%{Share(courses, BattleOutcome.Stalemate),7}%");
        }

        Console.WriteLine();

        static int Share(Course[] courses, BattleOutcome outcome) => courses.Count(course => course.Outcome == outcome) * 100 / courses.Length;
    }

    /// <summary>Armies of one kind against armies of everything, at the same price. Whoever wins by far less or far more than before got it from the field.</summary>
    private void PrintKinds(int battles)
    {
        UnitDef[] foot = Of(UnitRole.Infantry);
        UnitDef[] archers = Of(UnitRole.Missile);
        UnitDef[] riders = Of(UnitRole.Cavalry);
        (string Name, UnitDef[][] Kinds)[] armies =
        [
            ("infantry", [foot]),
            ("archers", [archers]),
            ("archers behind infantry", [foot, archers]),
            ("riders", [riders]),
            ("riders and archers", [riders, archers]),
            ("riders and infantry", [riders, foot]),
        ];
        Console.WriteLine($"Armies of one kind against others drawn by lot from all troops at the same price, about {UsualSquads} squads, from {battles} battles for each number, half of them as the attacker.");
        Console.WriteLine("Average margin in percent of health. Positive: that kind of army wins.");
        Console.WriteLine($"{"",-26}{"sides",7}{"corners",9}");
        foreach ((string name, UnitDef[][] kinds) in armies)
        {
            Console.WriteLine($"{name,-26}{MarginOf(kinds, battles, FieldLayout.Sides) / 100.0,7:F1}{MarginOf(kinds, battles, FieldLayout.Corners) / 100.0,9:F1}");
        }

        Console.WriteLine();

        UnitDef[] Of(UnitRole role) => [.. troops.Where(unit => unit.Role == role)];
    }

    /// <summary>Whoever loses can leave the field, if the way back is not too far and the enemy not too close.</summary>
    private void PrintRetreats(int battles)
    {
        Console.WriteLine($"What is left of an army that loses and may flee, about {UsualSquads} squads and a champion against others drawn by lot, from {battles} battles for each number.");
        Console.WriteLine("Its strength in percent, and after that how many of 100 champions live.");
        Console.WriteLine($"{"",-26}{"sides",10}{"corners",12}");
        foreach ((string name, int share) in new[] { ("an equal army", 100), ("half as strong", 50) })
        {
            (int[] sides, int[] corners) = (LeftAfter(share, battles, FieldLayout.Sides), LeftAfter(share, battles, FieldLayout.Corners));
            Console.WriteLine($"{name,-26}{$"{sides[0]} {sides[1]}",10}{$"{corners[0]} {corners[1]}",12}");
        }

        Console.WriteLine();
    }

    /// <param name="share">What the first army costs, as a part of the second one, in percent.</param>
    /// <returns>The health that the losers keep and how many of their champions live, both in percent.</returns>
    private int[] LeftAfter(int share, int battles, FieldLayout layout)
    {
        UnitDef champion = content.Units.Values.Where(unit => unit.Role == UnitRole.Champion).MinBy(unit => unit.Id, StringComparer.Ordinal)!;
        (long Kept, long Full, bool LivesChampion)[] losers = new (long, long, bool)[battles];
        Parallel.For(0, battles, Threads, number =>
        {
            Rng rng = Rng.ForPurpose(3, "retreats", number);
            const int Gold = UsualSquads * UsualPrice;
            SquadSetup[][] armies = [Draw(Gold * share / 100), Draw(Gold)];
            int first = number % 2;
            Arena arena = ArenaFactory.Create(Rng.ForPurpose(4, "arena", number), armies.Max(army => army.Length), layout, gap);
            Battle battle = new(content.Rules, arena, armies[first], armies[1 - first], Rng.ForPurpose(4, "battle", number));
            BattleAi.PlayOut(battle);
            BattleSquad[] lost = [.. battle.Squads.Where(squad => squad.Side == (battle.Outcome == BattleOutcome.AttackerWins ? Battle.Defender : Battle.Attacker))];
            losers[number] = (
                lost.Sum(squad => squad.Figures.Sum(figure => (long)Math.Max(0, figure.Health))), lost.Sum(squad => (long)squad.MaximumHealth * squad.Figures.Count),
                lost.First(squad => squad.Unit == champion).Figures.Any(figure => figure.IsAlive));

            SquadSetup[] Draw(int gold) => [.. Duels.Setups([champion, .. DrawWorth(troops, gold, rng)]).Select(setup => setup with { CanFlee = true })];
        });
        return [(int)(losers.Sum(army => army.Kept) * 100 / losers.Sum(army => army.Full)), losers.Count(army => army.LivesChampion) * 100 / battles];
    }

    private double MarginOf(UnitDef[][] kinds, int battles, FieldLayout layout)
    {
        int[] margins = new int[battles / 2];
        Parallel.For(0, margins.Length, Threads, number =>
        {
            Rng rng = Rng.ForPurpose(2, "kinds", number);
            const int Gold = UsualSquads * UsualPrice;
            UnitDef[] ours = [.. kinds.SelectMany(kind => DrawWorth(kind, Gold / kinds.Length, rng))];
            UnitDef[] theirs = DrawWorth(troops, ours.Sum(unit => unit.Price), rng);
            margins[number] = Duels.Play(content.Rules, Duels.Setups(ours), Duels.Setups(theirs), 2, seed: 100 + (ulong)number, layout, gap).Margin;
        });
        return margins.Average();
    }

    private static Course Play(Battle battle)
    {
        int? shot = null;
        int? blow = null;
        BattleAi.PlayOut(battle, happened =>
        {
            shot ??= happened is ShotFired ? battle.Tick : null;
            blow ??= happened is FigureHit { Kind: not (HitKind.Shot or HitKind.Burst or HitKind.Spell or HitKind.Breath) } or BlowMissed or FigureAvoided { Kind: not HitKind.Shot } ? battle.Tick : null;
        });
        return new Course(shot, blow, battle.Tick, battle.Outcome);
    }

    /// <summary>What so many percent of them are at most, in seconds. Those that never happened count as the latest.</summary>
    private static string Usual(IEnumerable<int?> ticks, int percent)
    {
        int[] sorted = [.. ticks.Select(tick => tick ?? int.MaxValue).Order()];
        int found = sorted[Math.Min(sorted.Length - 1, sorted.Length * percent / 100)];
        return found == int.MaxValue ? "never" : $"{(double)found / Battle.TicksPerSecond:F1}";
    }

    /// <summary>Random squads for an amount of gold. They come as close to it as the prices allow.</summary>
    private static UnitDef[] DrawWorth(IReadOnlyList<UnitDef> units, int gold, Rng rng)
    {
        for (int tolerance = gold / 50; ; tolerance++)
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
}
