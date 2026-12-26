using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Tests;

/// <summary>
/// Breaths where everything happens at once: both sides have creatures with one, champions hide or step into it, riders charge, squads
/// are ordered away or leave and others come in for them, and the field is small and full of rocks. Nobody asks here who wins. The
/// rules are in docs/design/battles.md.
/// </summary>
public class BreathInWildBattlesTests
{
    private const int Battles = 60;
    private const int Slots = 4;

    private static readonly AbilityDef Hide = new("test:hide", "Hide", [], AbilityKind.Order, DurationMs: 8000, Hide: new HideDef(Clear: 0, UnhurtMs: 0, StrikesHardMs: 2000));
    private static readonly BreathDef Steam = new("Hot steam", "test:water", Damage: 800, Range: 4500, Width: 1500, WindUpMs: 620, LastsMs: 1190, PauseMs: 5000, Enemies: 2);

    /// <summary>The numbers of the time are none that a tick goes into, so this shows as well that nothing is lost by that.</summary>
    private static readonly UnitDef Toad = BattleTests.Unit("steam-toad", 1, 9000, 0, 668, 2000) with
    {
        Role = UnitRole.Creature,
        Mass = 600,
        Radius = 700,
        WorstStagger = Stagger.Heavy,
        Melee = new MeleeDef(668, 2000, 700, 5000, Sweep: new SweepDef(Arc: 130, Targets: 4, Share: 5000), Blows: [new("foot", 8000), new("bite", 12_000, Force: 500, Sweeps: false)]),
        Crash = new CrashDef(Impact: 310, Run: 3000, Speed: 4500, LeanMs: 600, PauseMs: 9000, Enemies: 4),
        Breath = Steam,
    };

    /// <summary>Two in a squad, so each is a friend in the way of the other.</summary>
    private static readonly UnitDef Newts = Toad with { Id = "test:newts", Figures = 2, Health = 3000, Radius = 450, Mass = 300, Crash = null, WorstStagger = Stagger.Flung };

    private static readonly UnitDef Thief = BattleTests.Unit("thief", 1, 4000, 10, 300, 1250) with { Role = UnitRole.Champion };

    /// <summary>
    /// Whatever happens, a breath comes after the creature has drawn it for the whole time, from the same place and in the same direction.
    /// It hurts everybody whom it touches once and nobody else, and never the creature itself. The whole pause lies between two of them, and
    /// a second battle that begins the same goes the same. All the odd cases have to come up, or this would prove little.
    /// </summary>
    [Fact]
    public void Nothing_goes_wrong_when_everything_happens_at_once()
    {
        Dictionary<string, int> seen = new()
        {
            ["a friend"] = 0,
            ["a champion of its own"] = 0,
            ["another of its squad"] = 0,
            ["another that breathes"] = 0,
            ["hidden"] = 0,
            ["came in later"] = 0,
            ["behind a rock"] = 0,
            ["a rider falls"] = 0,
            ["over the edge"] = 0,
            ["stopped"] = 0,
            ["stopped by an order"] = 0,
            ["dies of the breath of a friend"] = 0,
            ["dies meanwhile"] = 0,
            ["last enemy"] = 0,
        };
        for (int seed = 0; seed < Battles; seed++)
        {
            Play(seed, seen);
        }

        Assert.All(seen, one => Assert.True(one.Value > 0, $"Nobody saw: {one.Key}. {string.Join(", ", seen)}"));
    }

    private static void Play(int seed, Dictionary<string, int> seen)
    {
        (Battle battle, Battle twin) = (Begin(seed), Begin(seed));
        BattleAi[] captains = [new(Battle.Attacker), new(Battle.Defender)];
        BattleAi[] others = [new(Battle.Attacker), new(Battle.Defender)];
        Rng wishes = new((ulong)seed);
        Dictionary<int, Breath> breaths = [];
        Dictionary<int, int> ended = [];
        HashSet<int> arrived = [];
        while (!battle.IsOver)
        {
            Array.ForEach(captains, captain => captain.Act(battle));
            Array.ForEach(others, captain => captain.Act(twin));
            if (wishes.Next(40) == 0)
            {
                BattleSquad told = battle.Squads[wishes.Next(battle.Squads.Count)];
                BattlePoint goal = new(wishes.Next(battle.Arena.Width * BattlePoint.Tile), wishes.Next(battle.Arena.Height * BattlePoint.Tile));
                BattleCommand command = new(told.Side, told.Index, wishes.Next(3) == 0 ? SquadOrder.Retreat : SquadOrder.MoveTo(goal));
                Assert.Equal(battle.Give(command), twin.Give(command));
            }

            BattlePoint[] before = [.. battle.Figures.Select(figure => figure.Position)];
            int[] health = [.. battle.Figures.Select(figure => figure.Health)];
            int[] blows = [.. battle.Figures.Select(figure => figure.BlowsStruck)];
            bool[] wasThere = [.. battle.Figures.Select(figure => figure.IsAlive && battle.SquadOf(figure.Id).IsActive)];
            bool[] couldGoOn = [.. battle.Figures.Select(figure => !figure.IsInterrupted && battle.SquadOf(figure.Id).Order.Kind is not (OrderKind.Move or OrderKind.Retreat))];
            BattleEvent[] events = [.. battle.Step()];
            twin.Step();
            Assert.Equal(battle.Hash(), twin.Hash());
            foreach (BreathDrawn drawn in events.OfType<BreathDrawn>())
            {
                BattleFigure figure = battle.Figures[drawn.Figure];
                Assert.True(battle.Tick - ended.GetValueOrDefault(drawn.Figure, -1000) >= Steam.PauseMs / Battle.TickMs, $"{seed}: the pause of {drawn.Figure} was too short");
                Assert.DoesNotContain(breaths, one => one.Key == drawn.Figure);
                breaths[drawn.Figure] = new Breath(battle.Tick, before[drawn.Figure], figure.Heading, []);
            }

            FigureHit[] hits = [.. events.OfType<FigureHit>().Where(hit => hit.Kind == HitKind.Breath)];
            Assert.All(hits, hit => Assert.Contains(hit.ByFigure, breaths));
            foreach ((int id, Breath breath) in breaths.ToArray())
            {
                BattleFigure figure = battle.Figures[id];
                int[] hurt = [.. hits.Where(hit => hit.ByFigure == id).Select(hit => hit.Figure)];
                bool begins = events.Contains(new BreathBegun(id));
                int since = (battle.Tick - breath.Since) * Battle.TickMs;
                Assert.Equal(breath.Heading, figure.Heading);
                Assert.Equal(breath.From, before[id]);
                Assert.Equal(blows[id], figure.BlowsStruck);
                Assert.False(Battle.IsCrashing(figure));
                Assert.False(begins && since < Steam.WindUpMs, $"{seed}: {id} breathes after {since} ms");
                Assert.True(since >= Steam.WindUpMs || hurt.Length == 0, $"{seed}: {id} hurts somebody after {since} ms");

                // Whoever could go on at the beginning of this tick and still lives breathes at everybody in the way.
                if (hurt.Length > 0 || (since >= Steam.WindUpMs && couldGoOn[id] && (Battle.IsBreathing(figure) || since >= Steam.WindUpMs + Steam.LastsMs)))
                {
                    HashSet<int> inIt = [.. battle.Figures.Where(other => other.Id < before.Length && other.Id != id && wasThere[other.Id] && battle.IsInBreath(At(breath, figure, before), before[other.Id], battle.SquadOf(other.Id).Unit.Radius)).Select(other => other.Id)];
                    Assert.Subset(inIt, hurt.ToHashSet());
                    Assert.All(inIt.Except(breath.Hurt).Except(hurt), missed => Assert.False(battle.Figures[missed].IsAlive && battle.SquadOf(missed).IsActive, $"{seed}: {id} does not hurt {missed} at {battle.Tick}"));
                }

                Assert.All(hurt, victim => Assert.True(breath.Hurt.Add(victim), $"{seed}: {id} hurts {victim} twice"));
                Count(seen, battle, id, hurt, events, arrived, health);
                if (Battle.IsBreathing(figure))
                {
                    continue;
                }

                breaths.Remove(id);
                ended[id] = battle.Tick;
                bool isWhole = since >= Steam.WindUpMs + Steam.LastsMs;
                seen["stopped"] += !isWhole && figure.IsAlive && battle.SquadOf(id).Order.Kind is not (OrderKind.Move or OrderKind.Retreat) ? 1 : 0;
                seen["stopped by an order"] += !isWhole && figure.IsAlive && battle.SquadOf(id).Order.Kind is OrderKind.Move or OrderKind.Retreat ? 1 : 0;
                seen["dies meanwhile"] += figure.IsAlive ? 0 : 1;
            }

            seen["last enemy"] += hits.Length > 0 && events.OfType<BattleEnded>().Any() && events.OfType<FigureDied>().Any(died => hits.Any(hit => hit.Figure == died.Figure)) ? 1 : 0;
            foreach (SquadArrived one in events.OfType<SquadArrived>())
            {
                arrived.Add(one.Squad);
            }
        }

        static BattleFigure At(Breath breath, BattleFigure figure, BattlePoint[] before)
        {
            // It stands still, so the place where it is now is the one where it was.
            Assert.True(figure.Position == before[figure.Id] || !figure.IsAlive || figure.IsInterrupted, $"{figure.Id} moves while it breathes since {breath.Since}");
            return figure;
        }
    }

    private static void Count(Dictionary<string, int> seen, Battle battle, int id, int[] hurt, BattleEvent[] events, HashSet<int> arrived, int[] health)
    {
        BattleSquad own = battle.SquadOf(id);
        foreach (int victim in hurt)
        {
            BattleSquad squad = battle.SquadOf(victim);
            bool isFriend = squad.Side == own.Side;
            bool falls = events.Contains(new FigureDied(victim, squad.Index)) && health[victim] <= FixedMath.ApplyBasisPoints(Steam.Damage, 12_000);
            seen["a friend"] += isFriend ? 1 : 0;
            seen["a champion of its own"] += isFriend && squad.Unit.Role == UnitRole.Champion ? 1 : 0;
            seen["another of its squad"] += squad == own ? 1 : 0;
            seen["another that breathes"] += Battle.IsBreathing(battle.Figures[victim]) ? 1 : 0;
            seen["hidden"] += events.Contains(new SquadUncovered(squad.Index)) ? 1 : 0;
            seen["came in later"] += arrived.Contains(squad.Index) ? 1 : 0;
            seen["a rider falls"] += falls && squad.Unit.Charge is not null ? 1 : 0;
            seen["dies of the breath of a friend"] += falls && isFriend ? 1 : 0;
        }

        BattleFigure figure = battle.Figures[id];
        if (figure.Breath!.IsBurning)
        {
            BattlePoint end = new(figure.Position.X + (int)((long)figure.Heading.X * Steam.Range / BattlePoint.Tile), figure.Position.Y + (int)((long)figure.Heading.Y * Steam.Range / BattlePoint.Tile));
            seen["over the edge"] += battle.Arena.Clamp(end) != end ? 1 : 0;
            seen["behind a rock"] += battle.Figures.Any(other => other.IsAlive && other.Id != id && !battle.Arena.IsClearLine(figure.Position, other.Position)
                && figure.Position.SquaredDistanceTo(other.Position) < (long)Steam.Range * Steam.Range) ? 1 : 0;
        }
    }

    private static Battle Begin(int seed)
    {
        Arena arena = new(24, 14, [new(12, 3), new(12, 4), new(8, 7), new(16, 7), new(12, 10), new(12, 11)]);
        return new Battle(
            BattleTests.Rules, arena, Army(Toad, BattleTests.Spears, Thief, Newts, BattleTests.Riders, BattleTests.Spears, Toad),
            Army(BattleTests.Spears, Newts, Toad, BattleTests.Riders, Thief, BattleTests.Spears, Thief), new Rng((ulong)seed), Slots);
    }

    private static SquadSetup[] Army(params UnitDef[] units) =>
        [.. BattleTests.Setups(units).Select(squad => squad with { CanFlee = true, Abilities = squad.Unit == Thief ? [Hide] : null })];

    /// <summary>A breath that is not over yet.</summary>
    /// <param name="Since">The tick after the one in which the creature began to draw it.</param>
    /// <param name="Hurt">Everybody whom it has hurt so far.</param>
    private sealed record Breath(int Since, BattlePoint From, (int X, int Y) Heading, HashSet<int> Hurt);
}
