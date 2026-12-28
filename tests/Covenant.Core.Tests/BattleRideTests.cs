using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Tests;

/// <summary>When captains send riders around the wings at archers, and what the other side does about it.</summary>
public class BattleRideTests
{
    private static readonly UnitDef Foot = BattleTests.Unit("foot", 4, 20_000, 25, 150, 1250);

    private static readonly UnitDef Riders = BattleTests.Riders with { Health = 20_000 };

    private static readonly UnitDef Bows = Foot with
    {
        Id = "test:bows",
        Role = UnitRole.Missile,
        Speed = 1800,
        Melee = new MeleeDef(50, 1250, 400),
        Ranged = new RangedDef(50, 2000, 6500, 100, 14000, FixedMath.Whole),
    };

    private static readonly UnitDef MountedBows = Bows with { Id = "test:mounted-bows", Role = UnitRole.Cavalry, Speed = 3300, Radius = 500, Mass = 500 };

    [Fact]
    public void Riders_go_around_both_wings_at_archers_behind_a_wall()
    {
        Battle battle = Begin([Foot, Foot, Riders, Riders], [Foot, Foot, Bows, Bows]);
        int[] farthest = new int[2];
        PlayUntil(battle, () => AreStruck(battle, 6, 7), () =>
        {
            for (int rider = 0; rider < farthest.Length; rider++)
            {
                int aside = battle.Squads[2 + rider].Centre.Y - battle.Arena.Middle.Y;
                farthest[rider] = Math.Abs(aside) > Math.Abs(farthest[rider]) ? aside : farthest[rider];
                Assert.False(battle.Squads[2 + rider].Figures.Any(figure => figure.Victim >= 0 && battle.SquadOf(figure.Victim).Unit == Foot), "They should not fight the wall.");
            }
        });
        Assert.True((long)farthest[0] * farthest[1] < 0, "Each should take a wing of its own.");
        Assert.All(farthest, aside => Assert.True(Math.Abs(aside) > 5 * BattlePoint.Tile));
    }

    /// <summary>On a field without room at the wings they have to come through all the same, and never stand before a rock.</summary>
    [Fact]
    public void Riders_find_a_way_where_the_wings_are_closed()
    {
        Arena arena = BattleTests.Open(Enumerable.Range(0, 26).Where(y => y is < 7 or > 18).SelectMany(y => new[] { new GridPoint(20, y), new GridPoint(26, y) }));
        Battle battle = new(BattleTests.Rules, arena, BattleTests.Setups([Foot, Foot, Riders, Riders]), BattleTests.Setups([Foot, Foot, Bows, Bows]), new Rng(1));
        PlayUntil(battle, () => AreStruck(battle, 6, 7), () => { });
    }

    public static TheoryData<string, UnitDef[], UnitDef[]> ArmiesThatDoNotRide => new()
    {
        { "Enemy riders can catch them", [Foot, Foot, Riders, Riders], [Foot, Foot, Riders, Bows, Bows] },
        { "Nobody but archers is there", [Foot, Foot, Riders, Riders], [Bows, Bows, Bows, Bows] },
        { "There are no archers", [Foot, Foot, Riders, Riders], [Foot, Foot, Foot, Foot] },
        { "Nobody would keep the wall busy", [Foot, Riders, Riders, Riders, Riders], [Foot, Foot, Bows, Bows] },
        { "Too few of them shoot", [Foot, Foot, Riders, Riders], [Foot, Foot, Foot, Foot, Foot, Bows] },
        { "They win anyway", [Foot, Foot, Foot, Foot, Riders, Riders], [Foot, Bows] },
    };

    [Theory]
    [MemberData(nameof(ArmiesThatDoNotRide))]
    public void Riders_stay_in_line_otherwise(string because, UnitDef[] ours, UnitDef[] theirs)
    {
        Battle battle = Begin(ours, theirs);
        BattleAi captain = new(Battle.Attacker);
        for (int tick = 0; tick < 3 * Battle.TicksPerSecond; tick++)
        {
            captain.Act(battle);
            battle.Step();
            Assert.False(battle.Squads.Any(squad => squad.Side == Battle.Attacker && squad.Unit == Riders && squad.Order.Kind == OrderKind.Move), because);
        }
    }

    /// <summary>
    /// Somebody else can take over at any moment: a player who gives a squad to their captain, or a forecast of a battle that goes on. Who has
    /// fallen until then changes nothing about the plan.
    /// </summary>
    [Fact]
    public void Whoever_takes_over_in_the_middle_goes_on_with_the_ride()
    {
        Battle one = Begin([Foot, Foot, Riders, Riders], [Foot, Foot, Bows, Bows]);
        Battle other = Begin([Foot, Foot, Riders, Riders], [Foot, Foot, Bows, Bows]);
        BattleAi[] captains = [new(Battle.Attacker), new(Battle.Defender)];
        for (int tick = 0; tick < 60 * Battle.TicksPerSecond && !one.IsOver; tick++)
        {
            foreach (BattleAi captain in captains)
            {
                captain.Act(one);
            }

            new BattleAi(Battle.Attacker).Act(other);
            new BattleAi(Battle.Defender).Act(other);
            one.Step();
            other.Step();
            Assert.Equal(one.Squads.Select(squad => (squad.Order, squad.Centre)), other.Squads.Select(squad => (squad.Order, squad.Centre)));
        }
    }

    /// <summary>One squad of those in front for each squad of riders is enough here, because they are worth about as much. The others go on.</summary>
    [Fact]
    public void Some_turn_back_for_their_archers_once_riders_set_out_around_them()
    {
        Battle battle = Begin([Foot, Foot, Foot, Foot, Bows, Bows], [Foot, Foot, Riders, Riders]);
        PlayUntil(battle, () => battle.Squads.Any(squad => squad.Unit == Foot && squad.Side == Battle.Attacker && Fights(battle, squad, Riders)), () => { });
        Assert.InRange(battle.Squads.Count(squad => squad.Unit == Foot && squad.Side == Battle.Attacker && battle.Squads.Any(archers => archers.Unit == Bows && IsClose(squad, archers))), 1, 3);

        static bool IsClose(BattleSquad squad, BattleSquad other) => squad.Centre.SquaredDistanceTo(other.Centre) < 25L * BattlePoint.Tile * BattlePoint.Tile;
    }

    /// <summary>As long as riders keep the line, nobody leaves the own one for them.</summary>
    [Fact]
    public void Nobody_stays_behind_for_riders_who_stay_in_line()
    {
        BattlePlan enemy = BattlePlan.All[0] with { Riders = 0 };
        Battle one = Begin([Foot, Foot, Foot, Foot, Bows, Bows], [Foot, Foot, Riders, Riders]);
        Battle other = Begin([Foot, Foot, Foot, Foot, Bows, Bows], [Foot, Foot, Riders, Riders]);
        for (int tick = 0; tick < 5 * Battle.TicksPerSecond; tick++)
        {
            new BattleAi(Battle.Attacker, plan: BattlePlan.All[0]).Act(one);
            new BattleAi(Battle.Attacker, plan: BattlePlan.All[0] with { Rescue = 0 }).Act(other);
            new BattleAi(Battle.Defender, plan: enemy).Act(one);
            new BattleAi(Battle.Defender, plan: enemy).Act(other);
            one.Step();
            other.Step();
            Assert.Equal(one.Squads.Select(squad => (squad.Order, squad.Centre)), other.Squads.Select(squad => (squad.Order, squad.Centre)));
        }
    }

    [Fact]
    public void Mounted_archers_shoot_at_archers_while_others_ride_around()
    {
        Assert.Equal(1, FirstGoal(Riders));
        Assert.Equal(0, FirstGoal(Foot));

        static int FirstGoal(UnitDef other)
        {
            // The first one is on foot, does more harm than the archers, and is as close. The last one is far away.
            UnitDef archers = Bows with { Ranged = new RangedDef(150, 2000, 6500, 100, 14000, FixedMath.Whole) };
            Battle battle = new(BattleTests.Rules, BattleTests.Open(), BattleTests.Setups([MountedBows, other, Foot, Foot]), BattleTests.Setups([Foot, archers, Foot]), new Rng(1));
            LeadByHandTests.Send(battle, (0, At(12, 13)), (1, At(6, 20)), (2, At(6, 6)), (3, At(6, 10)), (4, At(17, 11)), (5, At(17, 15)), (6, At(36, 13)));
            new BattleAi(Battle.Attacker, plan: BattlePlan.All[0]).Act(battle);
            Assert.Equal(OrderKind.Attack, battle.Squads[0].Order.Kind);
            return battle.Squads[0].Order.TargetSquad - 4;
        }
    }

    private static bool Fights(Battle battle, BattleSquad squad, UnitDef enemy) =>
        squad.Figures.Any(figure => figure.Victim >= 0 && battle.SquadOf(figure.Victim).Unit == enemy);

    private static BattlePoint At(int x, int y) => new(x * BattlePoint.Tile, y * BattlePoint.Tile);

    private static Battle Begin(UnitDef[] attackers, UnitDef[] defenders) =>
        new(BattleTests.Rules, BattleTests.Open(), BattleTests.Setups(attackers), BattleTests.Setups(defenders), new Rng(1));

    /// <summary>Whether riders strike at one of these.</summary>
    private static bool AreStruck(Battle battle, params int[] archers) =>
        battle.Squads.Where(squad => squad.Unit == Riders).All(squad => squad.Figures.Any(figure => figure.Victim >= 0 && archers.Contains(battle.SquadOf(figure.Victim).Index)));

    private static void PlayUntil(Battle battle, Func<bool> isDone, Action look)
    {
        BattleAi[] captains = [new(Battle.Attacker), new(Battle.Defender)];
        while (!isDone())
        {
            Assert.False(battle.IsOver || battle.Tick > 60 * Battle.TicksPerSecond, "It should have happened long ago.");
            foreach (BattleAi captain in captains)
            {
                captain.Act(battle);
            }

            battle.Step();
            look();
        }
    }
}
