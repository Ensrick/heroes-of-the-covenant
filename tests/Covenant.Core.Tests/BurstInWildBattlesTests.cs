using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Tests;

/// <summary>
/// Shots that burst where everything happens at once: champions hide, squads leave and others come in for them, the field is small and
/// full of rocks, and some run out of shots early. Nobody asks here who wins. The rules are in docs/design/battles.md.
/// </summary>
public class BurstInWildBattlesTests
{
    private const int Battles = 40;
    private const int Slots = 3;

    private static readonly AbilityDef Hide = new("test:hide", "Hide", [], AbilityKind.Order, DurationMs: 8000, Hide: new HideDef(Clear: 0, UnhurtMs: 0, StrikesHardMs: 2000));

    private static readonly UnitDef Kettle = BattleTests.Unit("kettle-ogre", 1, 9000, 0, 668, 2000) with
    {
        Role = UnitRole.Creature,
        Mass = 300,
        Radius = 700,
        Melee = new MeleeDef(668, 2000, 700, 5000, Sweep: new SweepDef(Arc: 130, Targets: 4, Share: 5000)),
        Ranged = new RangedDef(500, 2500, 7000, 3, 8000, 6000, 2000, Element: "test:water", Burst: new BurstDef(1300, 6000)),
        Crash = new CrashDef(Impact: 310, Run: 3000, Speed: 4500, LeanMs: 600, PauseMs: 15_000, Enemies: 4),
    };

    private static readonly UnitDef Throwers = BattleTests.Unit("throwers", 5, 900, 5, 60, 1200) with { Ranged = new RangedDef(250, 1500, 6000, 12, 7000, 5000, Burst: new BurstDef(1000, 5000)) };
    private static readonly UnitDef Thief = BattleTests.Unit("thief", 1, 4000, 10, 300, 1250) with { Role = UnitRole.Champion };

    /// <summary>
    /// Whatever happens, every shot comes down once and on the field, only enemies who are alive and in reach are hit by it, and a second
    /// battle that begins the same goes the same. All the odd cases have to come up, or this would prove little.
    /// </summary>
    [Fact]
    public void Nothing_goes_wrong_when_everything_happens_at_once()
    {
        Dictionary<string, int> seen = new() { ["hidden"] = 0, ["just came in"] = 0, ["at the edge"] = 0, ["last shot"] = 0, ["last enemy"] = 0, ["thrower has left or fallen"] = 0 };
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
        Dictionary<int, int> thrown = [];
        Dictionary<int, int> inTheAir = [];
        Dictionary<int, int> arrived = [];
        HashSet<int> gone = [];
        while (!battle.IsOver)
        {
            Array.ForEach(captains, captain => captain.Act(battle));
            Array.ForEach(others, captain => captain.Act(twin));
            if (wishes.Next(80) == 0)
            {
                BattleSquad leaves = battle.Squads[wishes.Next(battle.Squads.Count)];
                BattleCommand retreat = new(leaves.Side, leaves.Index, SquadOrder.Retreat);
                Assert.Equal(battle.Give(retreat), twin.Give(retreat));
            }

            BattlePoint[] before = [.. battle.Figures.Select(figure => figure.Position)];
            BattleEvent[] events = [.. battle.Step()];
            twin.Step();
            Assert.Equal(battle.Hash(), twin.Hash());
            foreach (ShotFired shot in events.OfType<ShotFired>().Where(one => BurstOf(one.ByFigure) is not null))
            {
                Assert.InRange(thrown[shot.ByFigure] = thrown.GetValueOrDefault(shot.ByFigure) + 1, 1, battle.SquadOf(shot.ByFigure).Unit.Ranged!.Shots);
                Assert.Equal(shot.WillHit, shot.Place is null);
                inTheAir[shot.ByFigure] = inTheAir.GetValueOrDefault(shot.ByFigure) + 1;
            }

            ShotBurst[] bursts = [.. events.OfType<ShotBurst>()];
            foreach (ShotBurst burst in bursts)
            {
                Assert.InRange(--inTheAir[burst.ByFigure], 0, int.MaxValue);
                Assert.True(battle.Arena.Contains(burst.At.Cell));
                bool isAtTheEdge = burst.At.X < BattlePoint.Tile || burst.At.Y < BattlePoint.Tile
                    || burst.At.X > (battle.Arena.Width - 1) * BattlePoint.Tile || burst.At.Y > (battle.Arena.Height - 1) * BattlePoint.Tile;
                seen["at the edge"] += isAtTheEdge ? 1 : 0;
                seen["last shot"] += thrown[burst.ByFigure] == battle.SquadOf(burst.ByFigure).Unit.Ranged!.Shots ? 1 : 0;
                seen["thrower has left or fallen"] += gone.Contains(burst.ByFigure) ? 1 : 0;
            }

            int lastHit = -1;
            foreach (BattleEvent happened in events)
            {
                switch (happened)
                {
                    case FigureHit hit:
                        lastHit = BurstOf(hit.ByFigure) is not null && hit.Kind is HitKind.Shot or HitKind.Burst ? hit.Figure : -1;
                        Assert.DoesNotContain(hit.Figure, gone);
                        if (hit.Kind == HitKind.Burst)
                        {
                            BattleSquad victims = battle.SquadOf(hit.Figure);
                            Assert.NotEqual(battle.SquadOf(hit.ByFigure).Side, victims.Side);
                            long reach = BurstOf(hit.ByFigure)!.Radius + victims.Unit.Radius;
                            Assert.Contains(bursts, burst => burst.ByFigure == hit.ByFigure && burst.At.SquaredDistanceTo(before[hit.Figure]) <= reach * reach);
                            seen["hidden"] += events.Contains(new SquadUncovered(victims.Index)) ? 1 : 0;
                            seen["just came in"] += arrived.TryGetValue(victims.Index, out int tick) && battle.Tick - tick <= Battle.TicksPerSecond ? 1 : 0;
                        }

                        break;
                    case FigureDied died:
                        Assert.True(gone.Add(died.Figure));
                        seen["last enemy"] += died.Figure == lastHit && events.OfType<BattleEnded>().Any() ? 1 : 0;
                        break;
                    case SquadEscaped escaped:
                        gone.UnionWith(battle.Squads[escaped.Squad].Figures.Select(figure => figure.Id));
                        break;
                    case SquadArrived one:
                        arrived[one.Squad] = battle.Tick;
                        break;
                }
            }
        }

        BurstDef? BurstOf(int figure) => battle.SquadOf(figure).Unit.Ranged?.Burst;
    }

    private static Battle Begin(int seed)
    {
        Arena arena = new(24, 14, [new(12, 3), new(12, 4), new(8, 7), new(16, 7), new(12, 10), new(12, 11)]);
        return new Battle(
            BattleTests.Rules, arena, Army(Throwers, Thief, Kettle, BattleTests.Spears, Throwers, BattleTests.Riders), Army(BattleTests.Spears, Throwers, Thief, Kettle, Throwers, Thief), new Rng((ulong)seed), Slots);
    }

    private static SquadSetup[] Army(params UnitDef[] units) =>
        [.. BattleTests.Setups(units).Select(squad => squad with { CanFlee = true, Abilities = squad.Unit == Thief ? [Hide] : null })];
}
