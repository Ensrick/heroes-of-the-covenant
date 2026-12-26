using System.Diagnostics;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>
/// What a breath changes about a large creature. The Giant of the open set gets one, because nobody there has any, and every creature
/// of a pack that has one loses it, and then costs as much less as the first estimate says. Both of them do the same things then, and
/// the limits at the end say whether the breath is fair.
/// </summary>
/// <param name="changes">Other numbers to try, like "damage=700,pauseMs=25000", see <see cref="Numbers.With"/>, or "price=330" for the Giant with it.</param>
internal sealed class BreathReport(GameContent content, IReadOnlyList<UnitDef> troops, IReadOnlyList<string> changes)
{
    /// <summary>What an army of about seven squads costs.</summary>
    private const int ArmyPrice = 1400;

    private const int HigherLevel = 4;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    /// <summary>The example of docs/procedures/make-a-pack.md.</summary>
    private static readonly BreathDef Example = new("Hot steam", "base:fire", Damage: 800, Range: 4500, Width: 1500, WindUpMs: 600, LastsMs: 1200, PauseMs: 40_000, Enemies: 3);

    private const int PriceOfExample = 340;

    /// <summary>What the breaths of one side did.</summary>
    /// <param name="Drawn">How often somebody drew breath.</param>
    /// <param name="Begun">How often there was fire.</param>
    /// <param name="Stopped">How often it ended too early, before or after the fire came.</param>
    /// <param name="Most">The most that one hurt.</param>
    /// <param name="Killed">Everybody whose last hit it was.</param>
    /// <param name="Unhurt">Whoever had not a scratch before and died of it.</param>
    private record struct Deeds(int Battles, int Won, long Kept, long Drawn, long Begun, long Stopped, long Hurt, long Friends, int Most, long Killed, long Unhurt)
    {
        public static Deeds operator +(Deeds one, Deeds other) => new(
            one.Battles + other.Battles, one.Won + other.Won, one.Kept + other.Kept, one.Drawn + other.Drawn, one.Begun + other.Begun, one.Stopped + other.Stopped, one.Hurt + other.Hurt,
            one.Friends + other.Friends, Math.Max(one.Most, other.Most), one.Killed + other.Killed, one.Unhurt + other.Unhurt);
    }

    public void Print(int battles)
    {
        foreach ((UnitDef plain, UnitDef breathing) in Pairs())
        {
            List<string> limits = [];
            Console.WriteLine($"{breathing.Id} for {breathing.Price} gold with this breath, and for {plain.Price} without: {breathing.Breath}");
            Console.WriteLine();
            PrintWorth(battles, plain, breathing, limits);
            PrintAlone(battles, plain, breathing, limits);
            PrintDeeds(battles, breathing, limits);
            PrintTime(plain, breathing, limits);
            Console.WriteLine("What it must not do:");
            Console.WriteLine(string.Join(Environment.NewLine, limits));
            Console.WriteLine();
        }
    }

    private IEnumerable<(UnitDef Plain, UnitDef Breathing)> Pairs()
    {
        UnitDef giant = content.Units["base:giant"];
        BreathDef breath = changes.Where(change => !change.StartsWith("price=", StringComparison.Ordinal)).Aggregate(Example, Numbers.With);
        int price = changes.Where(change => change.StartsWith("price=", StringComparison.Ordinal)).Select(change => int.Parse(change["price=".Length..])).LastOrDefault(PriceOfExample);
        yield return (giant, giant with { Breath = breath, Price = price });
        foreach (UnitDef unit in content.Units.Values.Where(unit => unit.Breath is not null).OrderBy(unit => unit.Id, StringComparer.Ordinal))
        {
            UnitDef plain = unit with { Breath = null };
            yield return (plain with { Price = (int)((long)unit.Price * PointValue.Of(content.Rules, plain) / PointValue.Of(content.Rules, unit)) }, unit);
        }
    }

    private static string Judge(string what, double value, double limit, bool isMost = true, string unit = "") =>
        $"  {(value <= limit == isMost || value == limit ? "ok    " : "BROKEN")} {what}: {value:F2}{unit}, {(isMost ? "at most" : "at least")} {limit}{unit}";

    private void PrintWorth(int battles, UnitDef plain, UnitDef breathing, List<string> limits)
    {
        int edge = Appraiser.EdgeOfTenPercent(content.Rules, troops, battles, seed: 1);
        Console.WriteLine($"What they are worth in mixed armies of the same price, from {battles} battles each. The value is the first estimate from the numbers alone.");
        Console.WriteLine($"{"",-10}{"value",7}{"price",7}{"worth",7}{"off",7}");
        UnitDef[] rows = [plain, breathing];
        int[] worth = new int[rows.Length];
        Parallel.For(0, rows.Length, Threads, row => worth[row] = Appraiser.WorthOf(content.Rules, rows[row], troops, battles, edge, seed: 1));
        foreach ((int row, UnitDef unit) in rows.Index())
        {
            Console.WriteLine($"{NameOf(unit),-10}{PointValue.Of(content.Rules, unit),7}{unit.Price,7}{worth[row],7}{100.0 * (worth[row] - unit.Price) / unit.Price,6:F1}%");
        }

        Console.WriteLine();
        limits.Add(Judge("its worth is off its price by", Math.Abs(100.0 * (worth[1] - breathing.Price) / breathing.Price), 10, unit: "%"));
    }

    private static string NameOf(UnitDef unit) => unit.Breath is null ? "without" : "with";

    /// <summary>
    /// Each of them alone against armies that cost as much as it does itself. Both meet the same squads, and those of the one with a
    /// breath are as much stronger as it costs more. A squad or two are all that so little gold buys, so other armies for a little more
    /// gold would say more about the prices of squads than about a breath.
    /// </summary>
    private void PrintAlone(int battles, UnitDef plain, UnitDef breathing, List<string> limits)
    {
        (string Name, UnitDef[] Units)[] kinds =
        [
            ("infantry", [.. troops.Where(unit => unit.Role == UnitRole.Infantry)]),
            ("shooters", [.. troops.Where(unit => unit.Role == UnitRole.Missile)]),
            ("riders", [.. troops.Where(unit => unit.Role == UnitRole.Cavalry)]),
            ("all kinds", [.. troops]),
        ];
        Console.WriteLine($"Alone against armies of the same price, from {battles} battles each. How many it wins, and by how much more of its health it keeps, both in percent.");
        Console.WriteLine($"{"against",-12}{"level",6} | {"without",16} | {"with",16} | {"better by",10} | {"breaths",8}{"hurt",7}{"most",6}{"stopped",9}{"killed",8}");
        double best = double.MinValue;
        double wins = double.MinValue;
        double fewest = double.MaxValue;
        foreach (int level in (int[])[1, HigherLevel])
        {
            foreach ((string name, UnitDef[] units) in kinds)
            {
                Deeds[] both = [.. ((UnitDef[])[plain, breathing]).Select(unit => Play(battles, name, rng => ([unit], [.. Appraiser.Draw(units, plain.Price, rng).Select(other => Appraiser.For(other, other.Price * unit.Price / plain.Price))]), level))];
                double[] kept = [.. both.Select(deeds => deeds.Kept / 100.0 / deeds.Battles)];
                Deeds with = both[1];
                Console.WriteLine($"{name,-12}{level,6}" + string.Concat(both.Zip(kept, (deeds, more) => $" | {100.0 * deeds.Won / deeds.Battles,6:F1}% {more,8:F1}")) + $" | {kept[1] - kept[0],10:F1}"
                    + $" | {(double)with.Begun / battles,8:F2}{with.Hurt / Math.Max(1.0, with.Begun),7:F2}{with.Most,6}{100.0 * with.Stopped / Math.Max(1, with.Drawn),8:F1}%{with.Killed / Math.Max(1.0, with.Begun),8:F2}");
                best = Math.Max(best, kept[1] - kept[0]);
                wins = Math.Max(wins, 100.0 * (both[1].Won - both[0].Won) / battles);
                fewest = Math.Min(fewest, (double)with.Begun / battles);
            }
        }

        Console.WriteLine();
        limits.Add(Judge("battles of 100 that it wins and would not win without, against the kind of army where it helps most", wins, 10));
        limits.Add(Judge("percent more of its health that it keeps there", best, 10));
        limits.Add(Judge("breaths in a battle alone, where there are the fewest", fewest, 1, isMost: false));
    }

    /// <summary>In whole armies, where it has friends, and once more against enemies who are weak to its element.</summary>
    private void PrintDeeds(int battles, UnitDef breathing, List<string> limits)
    {
        Console.WriteLine($"One squad of it in an army for {ArmyPrice} gold against others for as much, from {battles} battles each");
        Console.WriteLine($"{"weak to it by",-14}{"level",6}{"won",8}{"breaths",9}{"hurt",7}{"most",6}{"friends",9}{"stopped",9}{"killed",8}{"unhurt before",15}");
        (double friends, int most, long unhurt, double fewest) = (0, 0, 0, double.MaxValue);
        foreach (int level in (int[])[1, HigherLevel])
        {
            foreach (int weakness in (int[])[0, 1000, 2000])
            {
                Deeds all = Play(battles, "army", rng => ([breathing, .. Appraiser.Draw(troops, ArmyPrice - breathing.Price, rng)], Appraiser.Draw(troops, ArmyPrice, rng)), level, breathing.Breath!.Element, weakness);
                double share = 100.0 * all.Friends / Math.Max(1, all.Hurt);
                Console.WriteLine($"{weakness / 100,-13}%{level,6}{100.0 * all.Won / battles,7:F1}%{(double)all.Begun / battles,9:F2}{all.Hurt / Math.Max(1.0, all.Begun),7:F2}{all.Most,6}{share,8:F1}%"
                    + $"{100.0 * all.Stopped / Math.Max(1, all.Drawn),8:F1}%{all.Killed / Math.Max(1.0, all.Begun),8:F2}{all.Unhurt / Math.Max(1.0, all.Begun),15:F3}");
                (friends, most, fewest) = (Math.Max(friends, share), Math.Max(most, all.Most), Math.Min(fewest, (double)all.Begun / battles));
                unhurt += weakness == 0 ? all.Unhurt : 0;
            }
        }

        Console.WriteLine();
        limits.Add(Judge("breaths in a battle of armies, where there are the fewest", fewest, 1, isMost: false));
        limits.Add(Judge("unhurt people killed by one breath who are not weak to it", unhurt, 0));
        limits.Add(Judge("friends among those who are burnt", friends, 10, unit: "%"));
        limits.Add(Judge("people hurt by one breath", most, 16));
    }

    /// <param name="name">Every kind of battle has its own dice.</param>
    /// <param name="armies">Draws an army for the side that has the creature, and one for the other.</param>
    /// <param name="element">What the breath is made of.</param>
    /// <param name="weakness">By how much more it hurts everybody else, in basis points.</param>
    private Deeds Play(int battles, string name, Func<Rng, (List<UnitDef> Ours, List<UnitDef> Theirs)> armies, int level, string element = "", int weakness = 0)
    {
        Deeds[] all = new Deeds[battles];
        Parallel.For(0, battles, Threads, number =>
        {
            (int pair, int side) = Math.DivRem(number, 2);
            (List<UnitDef> ours, List<UnitDef> theirs) = armies(Rng.ForPurpose(17, name, pair));
            List<SquadSetup> first = Setups(ours, 0);
            List<SquadSetup> second = Setups(theirs, weakness);
            Battle battle = new Encounter(content.Rules, side == Battle.Attacker ? first : second, side == Battle.Attacker ? second : first).Begin(seed: 18, pair);
            all[number] = Watch(battle, side);
        });
        return all.Aggregate((one, other) => one + other);

        List<SquadSetup> Setups(List<UnitDef> units, int weakness) => [.. Duels.Setups([.. units.Select(unit => Appraiser.AtLevel(content.Rules, unit, level))]).Select(setup => weakness == 0 ? setup
            : setup with { Resistance = new Dictionary<string, int>(setup.Resistance ?? new Dictionary<string, int>()) { [element] = -weakness } })];
    }

    private static Deeds Watch(Battle battle, int side)
    {
        Deeds deeds = new() { Battles = 1 };
        BattleFigure[] breathers = [.. battle.Figures.Where(figure => figure.Breath is not null && battle.SquadOf(figure.Id).Side == side)];
        Dictionary<int, int> since = [];
        Dictionary<int, int> hurt = [];
        BattleAi.PlayOut(battle, happened =>
        {
            LookForStops();
            switch (happened)
            {
                case BreathDrawn drawn:
                    deeds.Drawn++;
                    since[drawn.Figure] = battle.Tick;
                    hurt[drawn.Figure] = 0;
                    break;
                case BreathBegun:
                    deeds.Begun++;
                    break;
                case FigureHit { Kind: HitKind.Breath } hit:
                    BattleSquad squad = battle.SquadOf(hit.Figure);
                    deeds.Hurt++;
                    deeds.Friends += squad.Side == side ? 1 : 0;
                    deeds.Killed += battle.Figures[hit.Figure].IsAlive ? 0 : 1;
                    deeds.Unhurt += hit.Damage >= squad.MaximumHealth ? 1 : 0;
                    deeds.Most = Math.Max(deeds.Most, ++hurt[hit.ByFigure]);
                    break;
            }
        });
        deeds.Won = battle.HasLost(1 - side) ? 1 : 0;
        deeds.Kept = Share(battle, side) - Share(battle, 1 - side);
        return deeds;

        // Something happens in nearly every tick of a fight, so this finds out in time that somebody has not finished: they were thrown
        // off balance or killed, or their captain has sent them away.
        void LookForStops()
        {
            foreach (BattleFigure breather in breathers.Where(one => since.ContainsKey(one.Id) && !Battle.IsBreathing(one)))
            {
                BreathDef breath = battle.SquadOf(breather.Id).Unit.Breath!;
                deeds.Stopped += (battle.Tick - since[breather.Id] + 1) * Battle.TickMs < breath.WindUpMs + breath.LastsMs ? 1 : 0;
                since.Remove(breather.Id);
            }
        }
    }

    private static long Share(Battle battle, int side)
    {
        BattleSquad[] squads = [.. battle.Squads.Where(squad => squad.Side == side)];
        return FixedMath.Whole * squads.Sum(squad => squad.Figures.Sum(figure => (long)Math.Max(0, figure.Health))) / squads.Sum(squad => (long)squad.MaximumHealth * squad.Figures.Count);
    }

    /// <summary>The same armies with three of the one and with three of the other. They take turns, and the fastest of several rounds counts, because other work on the machine only ever makes it slower.</summary>
    private void PrintTime(UnitDef plain, UnitDef breathing, List<string> limits)
    {
        const int Repeats = 20;
        const int Rounds = 6;
        const int Creatures = 3;
        double[] fastest = [double.MaxValue, double.MaxValue];
        for (int round = 0; round < Rounds; round++)
        {
            foreach ((int row, UnitDef unit) in ((UnitDef[])[plain, breathing]).Index())
            {
                long ticks = 0;
                Stopwatch watch = new();
                for (int number = 0; number < Repeats; number++)
                {
                    Rng rng = Rng.ForPurpose(19, "time", number);
                    Battle battle = new Encounter(content.Rules, Army(unit, rng), Army(unit, rng)).Begin(20, number);
                    watch.Start();
                    BattleAi.PlayOut(battle);
                    watch.Stop();
                    ticks += battle.Tick;
                }

                fastest[row] = Math.Min(fastest[row], watch.Elapsed.TotalMicroseconds / ticks);
            }
        }

        double slower = 100 * ((fastest[1] / fastest[0]) - 1);
        Console.WriteLine($"Millionths of a second for a tick of a battle on one thread, 12 squads against 12 with {Creatures} of them on each side: {fastest[0]:F1} without a breath, {fastest[1]:F1} with one");
        Console.WriteLine();
        limits.Add(Judge("slower than without", slower, 5, unit: "%"));

        List<SquadSetup> Army(UnitDef unit, Rng rng) => Duels.Setups([.. Enumerable.Range(0, 12).Select(place => place < Creatures ? unit : troops[rng.Next(troops.Count)])]);
    }
}
