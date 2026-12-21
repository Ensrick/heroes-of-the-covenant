using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Tests;

/// <summary>Riders at a charge, whoever is in their way, and the spears that stop them.</summary>
public class ChargeTests
{
    private static readonly UnitDef Riders = BattleTests.Riders;
    private static readonly UnitDef Spears = BattleTests.Spears;
    private static readonly UnitDef Militia = Spears with { Braces = false };
    private static readonly UnitDef Giant = BattleTests.Unit("giant", 1, 40_000, 50, 100, 2000) with { Radius = 700, Mass = 450 };

    [Fact]
    public void A_straight_run_gives_momentum_and_speed_and_turning_back_takes_them()
    {
        Battle battle = Start(Riders with { Figures = 1 }, Giant, SquadOrder.Hold);
        BattleFigure rider = battle.Figures[0];
        Assert.Equal(0, battle.MomentumShare(rider));
        Send(battle, 20 * BattlePoint.Tile, rider.Position.Y);
        Run(battle, 30);
        Assert.Equal(FixedMath.Whole, battle.MomentumShare(rider));
        int from = rider.Position.X;
        battle.Step();
        Assert.InRange(rider.Position.X - from, 220, Riders.Speed * 3 / 2 / Battle.TicksPerSecond);

        Send(battle, 0, rider.Position.Y);
        battle.Step();
        Assert.InRange(battle.MomentumShare(rider), 1, 600);
    }

    [Fact]
    public void A_rider_goes_through_weak_fighters_and_hits_each_of_them_once()
    {
        Battle battle = Start(Riders with { Figures = 1 }, Militia with { Figures = 12, Health = 500 }, SquadOrder.Hold);
        List<int> frontRank = [.. battle.Squads[1].Figures.Take(6).Select(figure => figure.Id)];
        int line = battle.Squads[1].Figures[0].Position.X;
        Send(battle, line, 2 * BattlePoint.Tile);
        Run(battle, 10 * Battle.TicksPerSecond);

        // Along the front of the line, from one end to the other.
        Send(battle, line, 24 * BattlePoint.Tile);
        List<int> victims = [.. Hits(Run(battle, 8 * Battle.TicksPerSecond), HitKind.Impact).Select(hit => hit.Figure)];
        Assert.Empty(frontRank.Except(victims));
        Assert.Equal(victims.Distinct(), victims);
    }

    [Fact]
    public void A_charge_lands_even_for_riders_whose_blows_would_all_miss()
    {
        Battle battle = Start(Riders with { Figures = 1, Melee = Riders.Melee with { Accuracy = 1 } }, Giant, SquadOrder.Hold);
        battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1)));
        List<BattleEvent> events = Run(battle, 15 * Battle.TicksPerSecond);
        Assert.Single(events.OfType<FigureHit>(), hit => hit.ByFigure == 0);
        Assert.Contains(events, happened => happened is FigureHit { ByFigure: 0, Kind: HitKind.Impact });
        Assert.True(events.OfType<BlowMissed>().Count(blow => blow.ByFigure == 0) > 3);
    }

    [Fact]
    public void A_charge_ends_at_whoever_is_too_strong_to_ride_down()
    {
        Battle battle = Start(Riders with { Figures = 1 }, Giant, SquadOrder.Hold);
        battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1)));
        List<FigureHit> hits = [.. Run(battle, 15 * Battle.TicksPerSecond).OfType<FigureHit>().Where(hit => hit.ByFigure == 0)];
        Assert.Equal(HitKind.Impact, hits[0].Kind);
        Assert.All(hits.Skip(1), hit => Assert.Equal(HitKind.Blow, hit.Kind));
        Assert.True(hits.Count > 3);
    }

    [Fact]
    public void Fighters_of_human_size_fall_and_get_up_again_but_not_creatures()
    {
        Battle battle = Start(Riders with { Health = 20_000 }, Militia with { Health = 20_000 }, SquadOrder.Guard);
        Dictionary<int, int> fallen = [];
        battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1)));
        for (int tick = 0; tick < 30 * Battle.TicksPerSecond; tick++)
        {
            int[] down = [.. battle.Figures.Where(figure => figure.DownMs > 0).Select(figure => figure.Id)];
            foreach (BattleEvent happened in battle.Step())
            {
                Assert.False(happened is FigureHit { Kind: HitKind.Blow } hit && down.Contains(hit.ByFigure));
                if (happened is FigureStaggered { Figure: int figure, Stagger: >= Stagger.KnockedDown })
                {
                    int pause = (tick - fallen.GetValueOrDefault(figure, -100_000)) * Battle.TickMs;
                    Assert.True(pause >= BattleTests.Rules.Poise.DownMs + BattleTests.Rules.Poise.SteadyMs);
                    fallen[figure] = tick;
                }
            }
        }

        Assert.NotEmpty(fallen);
        Assert.All(battle.Figures, figure => Assert.Equal(0, figure.DownMs));

        (battle, _) = Charge(Giant, SquadOrder.Guard);
        Assert.Equal(0, battle.Squads[1].Figures[0].DownMs);
    }

    /// <summary>They would run at any other enemy who comes that close.</summary>
    [Fact]
    public void Waiting_spearmen_stand_still_and_stop_a_charge()
    {
        BattlePoint start = Start(Riders, Spears, SquadOrder.Guard).Squads[1].Centre;
        (Battle battle, FigureHit end) = Charge(Spears, SquadOrder.Guard);
        Assert.Equal(start, battle.Squads[1].Centre);
        Assert.Equal(HitKind.Spear, end.Kind);

        // Four times the usual blow, with the advantage over riders and their armour.
        const int Expected = 4 * 50 * 125 / 125;
        Assert.InRange(end.Damage, Expected * 8 / 10, Expected * 7 / 4);

        (battle, end) = Charge(Militia, SquadOrder.Guard);
        Assert.NotEqual(start, battle.Squads[1].Centre);
        Assert.Equal(HitKind.Impact, end.Kind);
    }

    [Fact]
    public void Spearmen_on_the_march_are_ridden_down_like_anyone_else()
    {
        (_, FigureHit end) = Charge(Spears, SquadOrder.MoveTo(new BattlePoint(0, 13 * BattlePoint.Tile)));
        Assert.Equal(HitKind.Impact, end.Kind);
    }

    [Fact]
    public void Only_a_charge_moves_a_squad_that_holds_its_place()
    {
        Battle battle = Start(Riders, Militia with { Health = 20_000 }, SquadOrder.Hold);
        BattlePoint place = battle.Squads[1].Centre;
        battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1)));
        bool wasHit = false;
        for (int tick = 0; tick < 20 * Battle.TicksPerSecond; tick++)
        {
            bool wasMoved = battle.Squads[1].Centre != place;
            Assert.True(wasHit || !wasMoved);
            wasHit |= battle.Step().Any(happened => happened is FigureHit { Kind: HitKind.Impact });
        }

        Assert.NotEqual(place, battle.Squads[1].Centre);
    }

    [Fact]
    public void One_spear_stops_only_one_rider()
    {
        Battle battle = Start(Riders, Spears with { Figures = 1, Health = 100_000 }, SquadOrder.Hold);
        battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1)));
        List<BattleEvent> events = Run(battle, 12 * Battle.TicksPerSecond);
        Assert.Single(Hits(events, HitKind.Spear));
        Assert.NotEmpty(Hits(events, HitKind.Impact));
    }

    [Fact]
    public void Mounted_archers_only_charge_when_they_have_no_shots_left()
    {
        Battle battle = Start(Riders with { Ranged = new RangedDef(100, 1000, 8000, 3, 14000, 8000) }, Giant, SquadOrder.Hold);
        battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1)));
        List<BattleEvent> events = Run(battle, 20 * Battle.TicksPerSecond);
        Assert.Equal(9, events.OfType<ShotFired>().Count());
        Assert.True(events.FindIndex(happened => happened is FigureHit { Kind: HitKind.Impact }) > events.FindLastIndex(happened => happened is ShotFired));
    }

    /// <summary>Lets the riders attack, up to the first collision or spear.</summary>
    private static (Battle Battle, FigureHit End) Charge(UnitDef defenders, SquadOrder order)
    {
        Battle battle = Start(Riders, defenders, order);
        battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1)));
        for (int tick = 0; tick < 20 * Battle.TicksPerSecond; tick++)
        {
            if (battle.Step().OfType<FigureHit>().FirstOrDefault(hit => hit.Kind is HitKind.Impact or HitKind.Spear) is { } end)
            {
                return (battle, end);
            }
        }

        throw new InvalidOperationException("The riders never charged.");
    }

    private static Battle Start(UnitDef attackers, UnitDef defenders, SquadOrder order)
    {
        Battle battle = new(BattleTests.Rules, BattleTests.Open(), BattleTests.Setups([attackers]), BattleTests.Setups([defenders]), new Rng(1));
        battle.Give(new BattleCommand(Battle.Defender, 1, order));
        return battle;
    }

    private static void Send(Battle battle, int x, int y) =>
        Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.MoveTo(new BattlePoint(x, y)))));

    private static List<BattleEvent> Run(Battle battle, int ticks)
    {
        List<BattleEvent> events = [];
        for (int tick = 0; tick < ticks; tick++)
        {
            events.AddRange(battle.Step());
        }

        return events;
    }

    private static List<FigureHit> Hits(IEnumerable<BattleEvent> events, HitKind kind) =>
        [.. events.OfType<FigureHit>().Where(hit => hit.Kind == kind)];
}
