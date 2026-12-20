using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Tests;

/// <summary>Where squads start, how the computer leads them, and how that tells what a unit is worth.</summary>
public class BattleAiTests
{
    private static readonly UnitDef Heavy = BattleTests.Unit("heavy", 4, 3000, 50, 200, 1400) with { Speed = 1500 };

    private static readonly UnitDef Bows = BattleTests.Unit("bows", 4, 1000, 0, 50, 1200) with
    {
        Role = UnitRole.Missile,
        Speed = 1800,
        Ranged = new RangedDef(150, 2000, 6500, 10, 14000, FixedMath.Whole),
    };

    [Fact]
    public void Archers_stand_behind_the_others_and_the_fastest_on_the_wings()
    {
        Battle battle = Start([Bows, BattleTests.Riders, Heavy, Heavy, BattleTests.Riders], [Heavy]);
        int[] places = [.. battle.Squads.Take(5).Select(squad => squad.Centre.X)];
        Assert.All(places.Skip(1), place => Assert.Equal(places[1], place));
        Assert.True(places[0] < places[1]);

        int[] fromTheMiddle = [.. battle.Squads.Take(5).Select(squad => Math.Abs(squad.Centre.Y - (battle.Arena.Height * BattlePoint.Tile / 2)))];
        Assert.True(Math.Min(fromTheMiddle[1], fromTheMiddle[4]) > Math.Max(fromTheMiddle[2], fromTheMiddle[3]));
    }

    [Fact]
    public void Fast_shooters_keep_away_from_slower_enemies_while_they_can_shoot()
    {
        Battle battle = Start([Bows with { Speed = 3300 }], [Heavy]);
        List<BattleEvent> events = PlayWhile(battle, () => battle.Squads[0].Figures.Any(figure => figure.ShotsLeft > 0));
        Assert.NotEmpty(events.OfType<FigureHit>());
        Assert.All(events.OfType<FigureHit>(), hit => Assert.Equal((HitKind.Shot, 0), (hit.Kind, battle.SquadOf(hit.ByFigure).Index)));
    }

    /// <summary>Somebody who is hardly faster would only run and never shoot.</summary>
    [Fact]
    public void Slow_shooters_stand_and_shoot()
    {
        Battle battle = Start([Bows], [Heavy]);
        PlayWhile(battle, () =>
        {
            Assert.NotEqual(OrderKind.Move, battle.Squads[0].Order.Kind);
            return !battle.IsOver;
        });
        Assert.Contains(battle.Squads[0].Figures, figure => figure.ShotsLeft < 10);
    }

    [Fact]
    public void Simulated_battles_tell_what_a_unit_is_worth()
    {
        UnitDef[] troops = [.. Enumerable.Range(0, 3).Select(number => BattleTests.Unit($"troops-{number}", 4, 1100, 25, 200, 1250))];
        int edge = Appraiser.EdgeOfTenPercent(BattleTests.Rules, troops, 60, seed: 1);
        Assert.InRange(Worth(troops[0]), 95, 105);
        Assert.InRange(Worth(troops[0] with { Health = 1320, Melee = new MeleeDef(240, 1250, 400) }), 112, 130);

        int Worth(UnitDef unit) => Appraiser.WorthOf(BattleTests.Rules, unit, troops, 60, edge, seed: 1);
    }

    private static Battle Start(UnitDef[] attackers, UnitDef[] defenders) =>
        new(BattleTests.Rules, BattleTests.Open(), BattleTests.Setups(attackers), BattleTests.Setups(defenders), new Rng(1));

    private static List<BattleEvent> PlayWhile(Battle battle, Func<bool> isGoingOn)
    {
        BattleAi[] players = [new(Battle.Attacker), new(Battle.Defender)];
        List<BattleEvent> events = [];
        while (isGoingOn() && !battle.IsOver)
        {
            Array.ForEach(players, player => player.Act(battle));
            events.AddRange(battle.Step());
        }

        return events;
    }
}
