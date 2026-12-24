using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Tests;

/// <summary>
/// How captains lead somebody large who has a few shots, and what they think of them on the other side. Small ones who throw the same
/// are shooters like all others.
/// </summary>
public class ThrowerCaptainTests
{
    private static readonly GameRules Rules = BattleTests.Rules with { Pricing = BattleTests.Rules.Pricing with { Swept = 2000, Burst = 20_000 } };

    private static readonly UnitDef Heavy = BattleTests.Unit("heavy", 4, 100_000, 50, 200, 1400) with { Speed = 1500 };

    /// <summary>It is fast enough to keep away from heavy infantry for as long as it likes, but it does not want to.</summary>
    private static readonly UnitDef Large = BattleTests.Unit("large", 1, 100_000, 0, 668, 2000) with
    {
        Role = UnitRole.Creature,
        Mass = 300,
        Radius = 700,
        Melee = new MeleeDef(668, 2000, 700, 5000, Sweep: new SweepDef(Arc: 130, Targets: 4, Share: 5000)),
        Ranged = new RangedDef(400, 3000, 6000, 100, 10_000, 8000, 2000, Element: "test:water", Burst: new BurstDef(1000, 5000)),
    };

    private static readonly UnitDef Small = Large with { Id = "test:small", Melee = Large.Melee with { Sweep = null } };

    [Fact]
    public void Only_small_throwers_run_from_whoever_comes()
    {
        Assert.False(Runs(Large));
        Assert.True(Runs(Small));

        static bool Runs(UnitDef thrower)
        {
            Battle battle = LeadByHandTests.Start([thrower], [Heavy], At(12, 13), At(18, 13));
            LeadByHandTests.Give(battle, 1, SquadOrder.AttackSquad(0));
            BattleAi captain = new(Battle.Attacker);
            for (int tick = 0; tick < 10 * Battle.TicksPerSecond; tick++)
            {
                captain.Act(battle);
                battle.Step();
                if (battle.Squads[0].Order.Kind == OrderKind.Move)
                {
                    return true;
                }
            }

            Assert.True(battle.Squads[0].HasShotsLeft);
            return false;
        }
    }

    /// <summary>Somebody large who stands there and throws can be reached. Of a small one everybody knows that it would run, so they go for somebody else.</summary>
    [Fact]
    public void Slow_troops_go_for_a_large_thrower()
    {
        foreach (BattlePlan plan in BattlePlan.All)
        {
            Assert.Equal(1, GoesFor(Large, plan));
            Assert.Equal(2, GoesFor(Small, plan));
        }

        static int GoesFor(UnitDef thrower, BattlePlan plan)
        {
            Battle battle = LeadByHandTests.Start([Heavy], [thrower, BattleTests.Unit("harmless", 4, 25_000, 0, 2, 1250)], At(10, 13), At(15, 13), At(15, 20));
            Array.ForEach([1, 2], squad => LeadByHandTests.Give(battle, squad, SquadOrder.Hold));
            BattleAi captain = new(Battle.Attacker, plan: plan);
            for (int tick = 0; tick < Battle.TicksPerSecond; tick++)
            {
                captain.Act(battle);
                battle.Step();
            }

            return battle.Squads[0].Order.TargetSquad;
        }
    }

    /// <summary>The archers do more damage than the pots do to one of them, but every pot hits several.</summary>
    [Fact]
    public void Nobody_waits_for_whoever_throws_at_crowds()
    {
        Assert.False(GoesToMeet(Large with { Ranged = Large.Ranged! with { Burst = null } }));
        Assert.True(GoesToMeet(Large));

        static bool GoesToMeet(UnitDef thrower)
        {
            UnitDef archers = BattleTests.Archers with { Ranged = BattleTests.Archers.Ranged! with { Attack = 100 } };
            Battle battle = new(Rules, BattleTests.Open(), BattleTests.Setups([thrower]), BattleTests.Setups([archers]), new Rng(1));
            new BattleAi(Battle.Defender, plan: BattlePlan.All.First(plan => !plan.GoesToMeet)).Act(battle);
            return battle.Squads[1].Order.Kind == OrderKind.Advance;
        }
    }

    /// <summary>On the way to the enemy it is one of those who fight hand to hand, and nobody leaves it behind.</summary>
    [Fact]
    public void Others_wait_for_a_large_thrower_and_not_for_a_small_one()
    {
        Assert.Equal(1500, PaceWith(Large));
        Assert.Equal(BattleTests.Spears.Speed, PaceWith(Small));

        static int PaceWith(UnitDef thrower)
        {
            Battle battle = new(Rules, BattleTests.Open(), BattleTests.Setups([thrower with { Speed = 1500 }, BattleTests.Spears]), BattleTests.Setups([Heavy]), new Rng(1));
            GroupOrder.Advance(battle, [battle.Squads[0], battle.Squads[1]], At(30, 13));
            return battle.Squads[1].Pace;
        }
    }

    /// <summary>A share of 5,000 for each other one, and a third of that counts. Of twelve in two ranks, eight are close to the middle.</summary>
    [Theory]
    [InlineData(1, 1000)]
    [InlineData(6, 1833)]
    [InlineData(12, 2166)]
    public void The_more_of_them_stand_together_the_better_for_a_burst(int figures, int score)
    {
        Battle battle = new(Rules, BattleTests.Open(), BattleTests.Setups([Large]), BattleTests.Setups([Heavy with { Figures = figures }]), new Rng(1));
        (BattleSquad thrower, BattleSquad enemy) = (battle.Squads[0], battle.Squads[1]);
        Assert.Equal(score, SwingSense.Weigh(battle, thrower, enemy, shoots: true, 1000));
        Battle without = new(Rules, BattleTests.Open(), BattleTests.Setups([Large with { Ranged = Large.Ranged! with { Burst = null } }]), BattleTests.Setups([enemy.Unit]), new Rng(1));
        Assert.Equal(1000, SwingSense.Weigh(without, without.Squads[0], without.Squads[1], shoots: true, 1000));
    }

    private static BattlePoint At(int x, int y) => new(x * BattlePoint.Tile, y * BattlePoint.Tile);
}
