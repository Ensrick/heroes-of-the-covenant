using System.Diagnostics;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>
/// Finds out how far simple ways to lead by hand get against the computer. Both armies are worth the same, and everybody fights
/// to the end. Each of the two is led by hand twice, once as the attacker and once as the defender, so whoever leads like the
/// captains wins half of the battles.
/// </summary>
internal sealed class OrdersReport(GameContent content, IReadOnlyList<UnitDef> troops)
{
    /// <summary>How often each pair of armies meets.</summary>
    private const int Swaps = 4;

    /// <summary>A large army has a second champion beside the lord.</summary>
    private const int LargeArmy = 8;

    /// <summary>The armies are worth the same but for this many percent.</summary>
    private const int Tolerance = 3;

    /// <summary>Somebody who waits lets the captains take over when an enemy is this close.</summary>
    private const int Close = 6 * BattlePoint.Tile;

    /// <summary>Somebody who leads by hand looks after squads that have nothing to do this often.</summary>
    private const int LookTicks = Battle.TicksPerSecond;

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    private static readonly Way[] Ways =
    [
        new("Automatic", side => new BattleAi(side).Act),
        new("each squad attacks the closest enemy", side => battle => LookAfter(battle, side, idle => AttackClosest(battle, idle))),
        new("all attack the same enemy", side => battle => LookAfter(battle, side, _ => AttackTogether(battle, side))),
        new("all go in among the enemies", side => battle => LookAfter(battle, side, idle => GoIn(battle, side, idle))),
        new("wait, then Automatic", side => WaitForThem(new BattleAi(side), side)),
        new("no order at all", _ => _ => { }),
    ];

    /// <summary>The one of the starting army, like in the report on spells.</summary>
    private readonly UnitDef _champion = content.Rules.StartingArmy.Select(squad => content.Units[squad.Unit]).First(unit => unit.Mana > 0);

    /// <summary>The realms of both have the first building that teaches spells.</summary>
    private readonly BuildingDef _library = content.Spells.Values.Select(spell => spell.Building).OfType<string>().Select(id => content.Buildings[id])
        .OrderBy(building => building.Tier).ThenBy(building => building.Id, StringComparer.Ordinal).First();

    /// <param name="Begin">Starts to lead one side of a battle, and gives back what is done before each of its ticks.</param>
    private sealed record Way(string Name, Func<int, Action<Battle>> Begin);

    /// <param name="Won">Of the side that is led by hand, in percent, as the attacker and as the defender.</param>
    private readonly record struct Result(int Won, int WonAttacking, int WonDefending, int Open, int Seconds);

    public void Print(int battles, IReadOnlyList<int> sizes)
    {
        Stopwatch watch = Stopwatch.StartNew();
        int pairs = Math.Max(1, battles / Swaps);
        Console.WriteLine($"Leading by hand against the computer, from {pairs * Swaps} battles between armies of the same worth. In percent: won in all,");
        Console.WriteLine("won as the attacker and as the defender, and undecided. Then how many seconds a battle takes at normal speed.");
        foreach (bool hasSpells in (bool[])[true, false])
        {
            Console.WriteLine();
            Console.WriteLine($"{(hasSpells ? "Champions cast on their own" : "Champions by hand never cast"),-38}" + string.Concat(sizes.Select(size => $" |{$"{size} squads",10}{"attack",8}{"defend",8}{"open",6}{"time",6}")));
            foreach (Way way in Ways)
            {
                Console.WriteLine($"{way.Name,-38}" + string.Concat(sizes.Select(size => Measure(way, size, pairs, hasSpells))
                    .Select(result => $" |{result.Won,9}%{result.WonAttacking,7}%{result.WonDefending,7}%{result.Open,5}%{result.Seconds,4} s")));
            }
        }

        Console.WriteLine();
        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");
    }

    private Result Measure(Way way, int size, int pairs, bool hasSpells)
    {
        Battle[] battles = new Battle[pairs * Swaps];
        Parallel.For(0, battles.Length, Threads, number =>
        {
            (int pair, int swap) = Math.DivRem(number, Swaps);
            IReadOnlyList<SquadSetup>[] armies = Draw(size, pair);
            int side = swap % 2 == 0 ? Battle.Attacker : Battle.Defender;
            IReadOnlyList<SquadSetup> ours = armies[swap / 2];
            IReadOnlyList<SquadSetup> theirs = armies[1 - (swap / 2)];
            ours = hasSpells ? ours : [.. ours.Select(squad => squad with { Spells = null })];
            battles[number] = Play(way, side, side == Battle.Attacker ? ours : theirs, side == Battle.Attacker ? theirs : ours, pair);
        });
        return new Result(
            Share(battles, (battle, side) => battle.HasLost(1 - side)),
            Share(battles, (battle, side) => side == Battle.Attacker && battle.HasLost(1 - side)) * 2,
            Share(battles, (battle, side) => side == Battle.Defender && battle.HasLost(1 - side)) * 2,
            Share(battles, (battle, _) => battle.Outcome == BattleOutcome.Stalemate),
            (int)battles.Average(battle => battle.Tick / Battle.TicksPerSecond));

        static int Share(Battle[] battles, Func<Battle, int, bool> isCounted) =>
            (battles.Index().Count(battle => isCounted(battle.Item, battle.Index % 2 == 0 ? Battle.Attacker : Battle.Defender)) * 200 + battles.Length) / (2 * battles.Length);
    }

    private Battle Play(Way way, int side, IReadOnlyList<SquadSetup> attackers, IReadOnlyList<SquadSetup> defenders, int pair)
    {
        Battle battle = new Encounter(content.Rules, attackers, defenders).Begin(seed: 1, pair);
        BattleAi computer = new(1 - side);
        BattleAi captains = new(side);
        Action<Battle> lead = way.Begin(side);
        while (!battle.IsOver)
        {
            // The attacker is always the first to give orders, as in a battle between two computers.
            if (side == Battle.Attacker)
            {
                Lead();
                computer.Act(battle);
            }
            else
            {
                computer.Act(battle);
                Lead();
            }

            battle.Step();
        }

        return battle;

        void Lead()
        {
            lead(battle);
            captains.Cast(battle);
        }
    }

    /// <summary>Two armies with the same champions and spells, and otherwise with any troops that are worth the same.</summary>
    private IReadOnlyList<SquadSetup>[] Draw(int size, int pair)
    {
        Rng rng = Rng.ForPurpose(1, "orders", (size * 100_000) + pair);
        FaithDef[] faiths = [.. content.Faiths.Values.Where(faith => content.SpellsOf(faith.Id).Count > 0).OrderBy(faith => faith.Id, StringComparer.Ordinal)];
        IReadOnlyList<SpellDef> spells = [.. content.SpellsOf(faiths[rng.Next(faiths.Length)].Id).Where(spell => spell.Building is null || spell.Building == _library.Id)];
        int lent = content.WayTo(_library).Sum(building => building.Mana);
        UnitDef[] champions = [.. Enumerable.Repeat(_champion with { Mana = Combat.ManaOf(content.Rules, _champion, 1, lent) }, size < LargeArmy ? 1 : 2)];
        UnitDef[] first = Troops();
        UnitDef[] second;
        do
        {
            second = Troops();
        }
        while (Math.Abs(Worth(first) - Worth(second)) * 100 > Tolerance * Worth(first));

        return [Duels.Setups([.. champions, .. first], spells), Duels.Setups([.. champions, .. second], spells)];

        UnitDef[] Troops() => [.. Enumerable.Range(0, size - champions.Length).Select(_ => troops[rng.Next(troops.Count)])];

        static int Worth(UnitDef[] units) => units.Sum(unit => unit.Price);
    }

    /// <summary>Gives orders to those squads that have none, or have carried them out.</summary>
    private static void LookAfter(Battle battle, int side, Action<IReadOnlyList<BattleSquad>> lead)
    {
        BattleSquad[] idle = battle.Tick % LookTicks == 0 ? [.. battle.Squads.Where(squad => squad.Side == side && squad.IsActive && squad.Order.Kind == OrderKind.Guard)] : [];
        if (idle.Length > 0)
        {
            lead(idle);
        }
    }

    private static void AttackClosest(Battle battle, IReadOnlyList<BattleSquad> squads)
    {
        foreach (BattleSquad squad in squads)
        {
            battle.Give(new BattleCommand(squad.Side, squad.Index, SquadOrder.AttackSquad(Enemies(battle, squad.Side).MinBy(enemy => enemy.Centre.SquaredDistanceTo(squad.Centre))!.Index)));
        }
    }

    /// <summary>One right-click on an enemy with everybody selected. The next one comes when that enemy is gone.</summary>
    private static void AttackTogether(Battle battle, int side)
    {
        BattleSquad[] squads = [.. battle.Squads.Where(squad => squad.Side == side && squad.IsActive)];
        BattlePoint middle = MiddleOf(squads);
        BattleSquad target = squads.Where(squad => squad.Order.Kind == OrderKind.Attack).Select(squad => battle.Squads[squad.Order.TargetSquad]).FirstOrDefault(enemy => enemy.IsActive)
            ?? Enemies(battle, side).MinBy(enemy => enemy.Centre.SquaredDistanceTo(middle))!;
        foreach (BattleSquad squad in squads.Where(squad => squad.Order.Kind != OrderKind.Cast && squad.Order != SquadOrder.AttackSquad(target.Index)))
        {
            battle.Give(new BattleCommand(side, squad.Index, SquadOrder.AttackSquad(target.Index)));
        }
    }

    /// <summary>One right-click on the ground in the middle of the enemies.</summary>
    private static void GoIn(Battle battle, int side, IReadOnlyList<BattleSquad> squads)
    {
        BattlePoint goal = MiddleOf([.. Enemies(battle, side)]);
        BattlePoint middle = MiddleOf(squads);
        foreach (BattleSquad squad in squads)
        {
            battle.Give(new BattleCommand(side, squad.Index, SquadOrder.MoveTo(new BattlePoint(goal.X + squad.Centre.X - middle.X, goal.Y + squad.Centre.Y - middle.Y))));
        }
    }

    private static Action<Battle> WaitForThem(BattleAi captains, int side)
    {
        bool isClose = false;
        return battle =>
        {
            isClose = isClose || battle.Squads.Any(squad => squad.Side == side && squad.IsActive && Enemies(battle, side).Any(enemy => enemy.Centre.SquaredDistanceTo(squad.Centre) < (long)Close * Close));
            if (isClose)
            {
                captains.Act(battle);
            }
        };
    }

    private static IEnumerable<BattleSquad> Enemies(Battle battle, int side) => battle.Squads.Where(squad => squad.Side != side && squad.IsActive);

    private static BattlePoint MiddleOf(IReadOnlyCollection<BattleSquad> squads) => new((int)squads.Average(squad => squad.Centre.X), (int)squads.Average(squad => squad.Centre.Y));
}
