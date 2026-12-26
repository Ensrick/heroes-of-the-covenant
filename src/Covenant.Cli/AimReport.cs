using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>
/// Finds out what the captains miss: how much more often somebody wins who leaves a battle to them and corrects a single thing. The
/// same army stands on both sides and each battle is fought twice with the sides swapped, so whoever corrects nothing wins exactly
/// half of them.
/// </summary>
internal sealed class AimReport(GameContent content, IReadOnlyList<UnitDef> troops)
{
    /// <summary>Archers have nobody close when all enemies are farther away than this, and are looked after so often.</summary>
    private const int Close = 6 * BattlePoint.Tile;
    private const int LookTicks = Battle.TicksPerSecond / 2;

    /// <summary>A rogue who is led by hand hides once an enemy is this close.</summary>
    private const int Hiding = 14 * BattlePoint.Tile;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    /// <param name="Correct">What somebody does right after the captains of a side have given their orders. Null for nothing.</param>
    /// <param name="Change">What is different about the captains of that side, see <see cref="Changed"/>.</param>
    private sealed record Way(string Name, Func<int, Action<Battle>>? Correct = null, string? Change = null);

    /// <param name="Slots">See <see cref="Battle.Slots"/>. Null in the open.</param>
    private sealed record Place(string Name, int? Slots, int From, int To);

    /// <param name="Won">In percent. A battle that nobody wins counts half.</param>
    /// <param name="Keeps">How much more of its strength the side has left than the other one, in percent.</param>
    /// <param name="Shoots">Of the time in which living archers of the side have shots left and the battle has come to them, in percent.</param>
    /// <param name="Walks">In how much of it they walk although an enemy is in range.</param>
    private readonly record struct Result(double Won, double Keeps, double Shoots, double Walks, int Seconds);

    public void Print(int battles, IReadOnlyList<string> options)
    {
        Stopwatch watch = Stopwatch.StartNew();
        string[] parts = [.. options.Where(option => !option.Contains('='))];
        string[] changes = [.. options.Where(option => option.Contains('='))];
        battles = Math.Max(2, battles / 2 * 2);
        if (parts.Length == 0 || parts.Contains("archers"))
        {
            PrintArchers(battles, changes);
        }

        if (parts.Length == 0 || parts.Contains("rogues"))
        {
            PrintRogues(battles, changes);
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    private void PrintArchers(int battles, string[] changes)
    {
        Place[] places = [new("8 in the open", null, 8, 8), new("4 slots", 4, 6, 12), new("12 slots", 12, 18, 36), new("20 slots", 20, 30, 60), new("40 in the open", null, 40, 40)];
        Way[] ways =
        [
            new("left to the captains"),
            new("free archers at the closest", ShootAtTheClosest),
            new("X whose target is out of range, one is in", side => ShootIf(side, (inRange, closest) => !inRange && closest)),
            new("X nobody is in range", side => ShootIf(side, (inRange, closest) => !closest)),
            new("X whose target is in range", side => ShootIf(side, (inRange, closest) => inRange)),
            .. changes.Select(change => new Way(change, Change: change)),
            .. changes.Select(change => new Way($"corrected, {change}", ShootAtTheClosest, change)),
        ];
        Console.WriteLine($"Somebody leaves a battle to the captains but sends archers without an enemy close by at the closest one. From {battles} battles for each number.");
        Console.WriteLine("In percent: won, how much more of its strength that side keeps, and of the time in which its archers have shots left and somebody could");
        Console.WriteLine("reach somebody, how much of it they shoot and how much they walk with an enemy in range. Then how many seconds a battle takes.");
        Console.WriteLine($"{string.Empty,-44}" + string.Concat(places.Select(place => $" |{place.Name,15}{"keeps",7}{"shoot",6}{"walk",6}{"time",6}")));
        foreach (Way way in ways)
        {
            Console.WriteLine($"{way.Name,-44}" + string.Concat(places.Select(place => Measure(way, battles, place.Slots, pair =>
            {
                Rng rng = Rng.ForPurpose(1, "aims", (place.To * 100_000) + pair);
                return [.. Duels.Setups([.. Enumerable.Range(0, rng.Between(place.From, place.To)).Select(_ => troops[rng.Next(troops.Count)])])];
            })).Select(result => $" |{result.Won,14:F1}%{result.Keeps,6:F1}%{result.Shoots,5:F0}%{result.Walks,5:F0}%{result.Seconds,4} s")));
        }

        Console.WriteLine();
    }

    private void PrintRogues(int battles, string[] changes)
    {
        UnitDef rogue = content.Units.Values.Where(unit => content.AbilitiesOf(unit).Any(ability => ability.Hide is not null)).MinBy(unit => unit.Id, StringComparer.Ordinal)!;
        (string Name, Func<int, UnitDef[]> Draw)[] armies =
        [
            ("4 squads", pair => Lot(4, pair)),
            ("8 squads", pair => Lot(8, pair)),
            ("14 squads", pair => Lot(14, pair)),
            ("two of each", _ => [.. troops.Concat(troops)]),
        ];
        (string Name, Func<BattleSquad, long> Likes)[] aims =
        [
            ("the best armour", enemy => enemy.Armour),
            ("the dearest squad", enemy => enemy.Strength),
            ("the closest squad", _ => 0),
            ("archers", enemy => enemy.Unit.Role == UnitRole.Missile ? 1 : 0),
            ("riders", enemy => enemy.Unit.Role == UnitRole.Cavalry ? 1 : 0),
            ("the champion", enemy => enemy.Unit.Role == UnitRole.Champion ? 1 : 0),
        ];
        Way[] ways =
        [
            new("left to the captains"),
            new("never hides", side => battle => LeadRogue(battle, side, null)),
            .. aims.Select(aim => new Way($"early, into {aim.Name}", side => battle => LeadRogue(battle, side, aim.Likes, isEarly: true))),
            .. aims.Select(aim => new Way($"late, into {aim.Name}", side => battle => LeadRogue(battle, side, aim.Likes))),
            .. changes.Select(change => new Way(change, Change: change)),
        ];
        Console.WriteLine($"The same with a rogue on both sides. Whoever leads the own one by hand lets them hide once an enemy is {Hiding / BattlePoint.Tile} tiles away. From {battles} battles for each number.");
        Console.WriteLine("In percent: won, and how much more of its strength that side keeps.");
        Console.WriteLine($"{string.Empty,-44}" + string.Concat(armies.Select(army => $" |{army.Name,15}{"keeps",7}")));
        foreach (Way way in ways)
        {
            Console.WriteLine($"{way.Name,-44}" + string.Concat(armies.Select(army => Measure(way, battles, null, pair => WithAbilities(Duels.Setups([rogue, .. army.Draw(pair)]))))
                .Select(result => $" |{result.Won,14:F1}%{result.Keeps,6:F1}%")));
        }

        Console.WriteLine();

        UnitDef[] Lot(int size, int pair)
        {
            Rng rng = Rng.ForPurpose(2, "rogues", (size * 100_000) + pair);
            return [.. Enumerable.Range(0, size).Select(_ => troops[rng.Next(troops.Count)])];
        }
    }

    private SquadSetup[] WithAbilities(IEnumerable<SquadSetup> squads) => [.. squads.Select(squad => squad with { Abilities = content.AbilitiesOf(squad.Unit) })];

    private Result Measure(Way way, int battles, int? slots, Func<int, SquadSetup[]> draw)
    {
        double[] won = new double[battles];
        double[] keeps = new double[battles];
        long[] ticks = new long[battles];
        long[] time = new long[battles];
        long[] shoots = new long[battles];
        long[] walks = new long[battles];
        Parallel.For(0, battles, Threads, number =>
        {
            (int pair, int side) = Math.DivRem(number, 2);
            SquadSetup[] army = draw(pair);
            Battle battle = new Encounter(content.Rules, army, army, pair % 2 == 0 ? FieldLayout.Sides : FieldLayout.Corners, slots).Begin(seed: 8, pair);

            // Whoever is different has the same captain otherwise. Without any difference the captains are those of the battle.
            BattlePlan? usual = way.Change is null ? null : BattlePlan.All[pair % BattlePlan.All.Count];
            BattleAi ours = new(side, plan: usual is null ? null : Changed(usual, way.Change!));
            BattleAi theirs = new(1 - side, plan: usual);
            Action<Battle>? correct = way.Correct?.Invoke(side);
            while (!battle.IsOver)
            {
                (side == Battle.Attacker ? ours : theirs).Act(battle);
                (side == Battle.Attacker ? theirs : ours).Act(battle);
                correct?.Invoke(battle);
                battle.Step();
                if (battle.Tick % LookTicks == 0)
                {
                    Watch(battle, side, ref time[number], ref shoots[number], ref walks[number]);
                }
            }

            won[number] = battle.HasLost(1 - side) ? 100 : battle.HasLost(side) ? 0 : 50;
            keeps[number] = StrengthLeft(battle, side) - StrengthLeft(battle, 1 - side);
            ticks[number] = battle.Tick;
        });
        return new Result(won.Average(), keeps.Average(), 100.0 * shoots.Sum() / Math.Max(1, time.Sum()), 100.0 * walks.Sum() / Math.Max(1, time.Sum()), (int)ticks.Average() / Battle.TicksPerSecond);
    }

    /// <summary>What the archers of a side do at the moment, once any of them has an enemy in range.</summary>
    private static void Watch(Battle battle, int side, ref long time, ref long shoots, ref long walks)
    {
        BattleFigure[] enemies = [.. battle.Squads.Where(squad => squad.Side != side && squad.IsActive).SelectMany(squad => squad.Figures).Where(figure => figure.IsAlive)];
        foreach (BattleSquad squad in battle.Squads.Where(squad => squad.Side == side && squad.IsActive && squad.HasShotsLeft))
        {
            foreach (BattleFigure figure in squad.Figures.Where(figure => figure.IsAlive && figure.ShotsLeft > 0))
            {
                long range = squad.Range + squad.Unit.Radius;
                bool isInRange = Array.Exists(enemies, enemy => enemy.Position.SquaredDistanceTo(figure.Position) <= range * range);
                (time, shoots, walks) = (time + 1, shoots + (figure.Victim >= 0 ? 1 : 0), walks + (figure.Victim < 0 && isInRange && !figure.IsInterrupted ? 1 : 0));
            }
        }
    }

    /// <summary>In percent of all who belong to the side, also of those who never came in.</summary>
    private double StrengthLeft(Battle battle, int side)
    {
        BattleSquad[] squads = [.. battle.Squads.Where(squad => squad.Side == side)];
        double reserve = battle.Waiting(side).Sum(squad => Combat.StrengthOf(content.Rules, squad.Unit, squad.Level, squad.FigureHealth.Sum()));
        return 100 * (reserve + squads.Sum(squad => (double)squad.Strength)) / (reserve + squads.Sum(squad => (double)squad.StrengthAtStart));
    }

    /// <summary>A plan with other numbers, like "shooters=9000,together=12000".</summary>
    private static BattlePlan Changed(BattlePlan plan, string change)
    {
        JsonObject numbers = JsonSerializer.SerializeToNode(plan, JsonSerializerOptions.Web)!.AsObject();
        foreach (string[] pair in change.Split(',').Select(part => part.Split('=')))
        {
            numbers[pair[0]] = bool.TryParse(pair[1], out bool isOn) ? isOn : int.Parse(pair[1]);
        }

        return numbers.Deserialize<BattlePlan>(JsonSerializerOptions.Web)!;
    }

    /// <summary>Everybody who still shoots and has nobody close goes for whoever is closest, and shoots at once if they are in range.</summary>
    private static Action<Battle> ShootAtTheClosest(int side) => battle =>
    {
        if (battle.Tick % LookTicks != 0)
        {
            return;
        }

        foreach (BattleSquad squad in battle.Squads.Where(squad => squad.Side == side && squad.IsActive && squad.HasShotsLeft && squad.Order.Kind is not OrderKind.Retreat and not OrderKind.Cast).ToArray())
        {
            if (Closest(battle, squad) is { } enemy && enemy.Centre.SquaredDistanceTo(squad.Centre) >= (long)Close * Close)
            {
                battle.Give(new BattleCommand(side, squad.Index, SquadOrder.AttackSquad(enemy.Index)));
            }
        }
    };

    private static Action<Battle> ShootIf(int side, Func<bool, bool, bool> isMeant) => battle =>
    {
        if (battle.Tick % LookTicks != 0)
        {
            return;
        }

        foreach (BattleSquad squad in battle.Squads.Where(squad => squad.Side == side && squad.IsActive && squad.HasShotsLeft && squad.Order.Kind is not OrderKind.Retreat and not OrderKind.Cast).ToArray())
        {
            if (Closest(battle, squad) is { } enemy && enemy.Centre.SquaredDistanceTo(squad.Centre) >= (long)Close * Close
                && isMeant(squad.Order.Kind == OrderKind.Attack && IsIn(battle.Squads[squad.Order.TargetSquad]), IsIn(enemy)))
            {
                battle.Give(new BattleCommand(side, squad.Index, SquadOrder.AttackSquad(enemy.Index)));
            }

            bool IsIn(BattleSquad other)
            {
                long far = squad.Range + squad.Unit.Radius + other.Unit.Radius;
                return other.Centre.SquaredDistanceTo(squad.Centre) <= far * far;
            }
        }
    };

    /// <param name="likes">Whom the rogue likes best. Of several it is the closest. Without it they never hide.</param>
    /// <param name="isEarly">Whether they hide before the armies meet, or as soon as anybody of the side has an enemy near.</param>
    private static void LeadRogue(Battle battle, int side, Func<BattleSquad, long>? likes, bool isEarly = false)
    {
        BattleSquad rogue = battle.Squads.First(squad => squad.Side == side);
        if (battle.Tick == 0)
        {
            battle.Give(new SpellChoice(side, rogue.Index, CastsAlone: false));
        }

        int hide = rogue.Abilities.ToList().FindIndex(ability => ability.Hide is not null);
        if (likes is null || !rogue.IsActive || rogue.IsUsed(hide) || Closest(battle, rogue) is not { } closest)
        {
            return;
        }

        bool isTime = isEarly ? closest.Centre.SquaredDistanceTo(rogue.Centre) < (long)Hiding * Hiding : battle.Squads.Any(squad => squad.Side == side && squad.IsActive && battle.IsNear(squad));
        if (isTime && battle.Give(new AbilityCall(side, rogue.Index, hide)))
        {
            BattleSquad victim = battle.Squads.Where(enemy => enemy.Side != side && enemy.IsActive && Battle.CanSee(side, enemy))
                .OrderByDescending(likes).ThenBy(enemy => enemy.Centre.SquaredDistanceTo(rogue.Centre)).First();
            battle.Give(new BattleCommand(side, rogue.Index, SquadOrder.AttackSquad(victim.Index)));
        }
    }

    private static BattleSquad? Closest(Battle battle, BattleSquad squad) =>
        battle.Squads.Where(enemy => enemy.Side != squad.Side && enemy.IsActive && Battle.CanSee(squad.Side, enemy)).MinBy(enemy => enemy.Centre.SquaredDistanceTo(squad.Centre));
}
