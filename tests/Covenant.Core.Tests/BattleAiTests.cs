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

    /// <summary>A captain who waits for an attacker. Not all of them do.</summary>
    private static readonly BattlePlan Patient = BattlePlan.All.First(plan => !plan.GoesToMeet);

    [Fact]
    public void Archers_stand_behind_the_others_and_the_fastest_on_the_wings()
    {
        Battle battle = Start([Bows, BattleTests.Riders, Heavy, Heavy, BattleTests.Riders], [Heavy]);
        BattlePoint[] places = [.. battle.Squads.Take(5).Select(squad => squad.Centre)];
        Assert.All(places.Skip(1), place => Assert.True(place.X - places[0].X > 2 * BattlePoint.Tile));

        int middle = battle.Arena.Height * BattlePoint.Tile / 2;
        int[] aside = [.. places.Select(place => Math.Abs(place.Y - middle))];
        Assert.True(Math.Min(aside[1], aside[4]) > Math.Max(aside[2], aside[3]));
    }

    [Fact]
    public void Fast_shooters_keep_away_from_slower_enemies_while_they_can_shoot()
    {
        Battle battle = Start([Bows with { Speed = 3300, Ranged = Bows.Ranged! with { Shots = 4 } }], [Heavy]);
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

    /// <summary>Whoever rides away does not shoot meanwhile, so they turn when somebody no longer comes after them.</summary>
    [Fact]
    public void Fast_shooters_ride_no_further_than_somebody_follows()
    {
        Battle battle = LeadByHandTests.Start([Bows with { Speed = 3300 }], [Heavy], At(12), At(17));
        LeadByHandTests.Give(battle, 1, SquadOrder.AttackSquad(0));
        BattleAi captain = new(Battle.Attacker);
        BattleSquad shooters = battle.Squads[0];
        while (shooters.Order.Kind != OrderKind.Move)
        {
            captain.Act(battle);
            battle.Step();
        }

        LeadByHandTests.Give(battle, 1, SquadOrder.Hold);
        for (int tick = 0; tick < 10 * Battle.TicksPerSecond; tick++)
        {
            captain.Act(battle);
            battle.Step();
            Assert.InRange(shooters.Centre.SquaredDistanceTo(battle.Squads[1].Centre), 0, 64L * BattlePoint.Tile * BattlePoint.Tile);
        }

        Assert.NotEqual(OrderKind.Move, shooters.Order.Kind);
    }

    /// <summary>Somebody who fights others does no harm to shooters beside them, so those go on shooting.</summary>
    [Fact]
    public void Fast_shooters_stay_beside_enemies_who_fight_somebody_else()
    {
        Battle battle = LeadByHandTests.Start([Bows with { Speed = 3300 }, Heavy], [Heavy], At(14), At(18), At(17));
        LeadByHandTests.Give(battle, 2, SquadOrder.AttackSquad(1));
        BattleAi captain = new(Battle.Attacker);
        for (int tick = 0; tick < 5 * Battle.TicksPerSecond; tick++)
        {
            captain.Act(battle);
            battle.Step();
            Assert.NotEqual(OrderKind.Move, battle.Squads[0].Order.Kind);
        }

        Assert.Contains(battle.Squads[0].Figures, figure => figure.ShotsLeft < 10);
    }

    [Fact]
    public void Nobody_rides_away_from_enemies_who_leave()
    {
        Battle battle = new(BattleTests.Rules, BattleTests.Open(), BattleTests.Setups([Bows with { Speed = 3300 }]), Fleeing(Heavy), new Rng(1));
        LeadByHandTests.Send(battle, (0, At(20)), (1, At(16)));
        LeadByHandTests.Give(battle, 1, SquadOrder.Retreat);
        BattleAi captain = new(Battle.Attacker);
        long closest = long.MaxValue;
        while (battle.Squads[1].IsActive)
        {
            captain.Act(battle);
            battle.Step();
            Assert.NotEqual(OrderKind.Move, battle.Squads[0].Order.Kind);
            closest = Math.Min(closest, battle.Squads[0].Centre.SquaredDistanceTo(battle.Squads[1].Centre));
        }

        Assert.InRange(closest, 0, 9L * BattlePoint.Tile * BattlePoint.Tile);
    }

    /// <summary>Whoever ran to meet the enemy one after the other also died one after the other.</summary>
    [Fact]
    public void Riders_wait_for_those_on_foot_until_the_enemy_is_near()
    {
        Battle battle = Start([BattleTests.Riders, Heavy, BattleTests.Riders], [Heavy, Heavy]);
        PlayWhile(battle, () =>
        {
            if (HaveMet(battle))
            {
                return false;
            }

            Assert.All(battle.Squads.Take(3), squad => Assert.InRange(squad.Centre.X - battle.Squads[1].Centre.X, -4000, 4000));
            return true;
        });
        Assert.False(battle.IsOver);
        PlayWhile(battle, () => !battle.Squads.Any(squad => squad.Figures.Any(figure => figure.Victim >= 0)));
        Assert.Equal((OrderKind.Attack, 0), (battle.Squads[1].Order.Kind, battle.Squads[1].Pace));

        // Riders may go around the enemies.
        Assert.All(battle.Squads.Take(3), squad => Assert.True(squad.Order.Kind is OrderKind.Attack or OrderKind.Move && squad.Pace == 0));
    }

    [Fact]
    public void Defenders_let_the_attackers_come()
    {
        Battle battle = Start([Heavy, Heavy], [Heavy, BattleTests.Riders]);
        BattlePoint[] places = [.. battle.Squads.Skip(2).Select(squad => squad.Centre)];
        PlayWhile(battle, () =>
        {
            if (battle.Squads.Take(2).Any(attacker => battle.Squads.Skip(2).Any(squad => squad.Centre.SquaredDistanceTo(attacker.Centre) < 225L * BattlePoint.Tile * BattlePoint.Tile)))
            {
                return false;
            }

            Assert.Equal(places, battle.Squads.Skip(2).Select(squad => squad.Centre));
            return true;
        }, Patient);
        Assert.False(battle.IsOver);

        // They go to meet them before the first blow, and not when it is too late.
        PlayWhile(battle, () => battle.Squads.Skip(2).Any(squad => squad.Order.Kind == OrderKind.Guard), Patient);
        Assert.DoesNotContain(battle.Figures, figure => figure.Victim >= 0);
    }

    /// <summary>
    /// Whoever still marched in step when an equal enemy came for them at full speed lost more often. But whoever is twice as strong loses
    /// less by staying together, and whoever is half as strong has nothing to win by going ahead.
    /// </summary>
    [Theory]
    [InlineData(1, 1, 13, false)]
    [InlineData(1, 1, 11, true)]
    [InlineData(2, 2, 11, true)]
    [InlineData(2, 1, 11, false)]
    [InlineData(1, 2, 11, false)]
    [InlineData(2, 1, 7, true)]
    [InlineData(1, 2, 7, true)]
    public void The_line_ends_sooner_between_equal_sides(int ours, int theirs, int way, bool isOpen)
    {
        foreach (BattlePlan plan in BattlePlan.All)
        {
            Battle battle = Start([.. Enumerable.Repeat(Heavy, ours)], [.. Enumerable.Repeat(Heavy, theirs)]);
            LeadByHandTests.Send(battle, [.. battle.Squads.Select(squad => (squad.Index, new BattlePoint((squad.Side == Battle.Attacker ? 10 : 10 + way) * BattlePoint.Tile, (squad.Index % ours * 4 + 9) * BattlePoint.Tile)))]);
            new BattleAi(Battle.Attacker, plan: plan).Act(battle);
            Assert.All(battle.Squads.Take(ours), squad => Assert.Equal(isOpen, squad.Order.Kind == OrderKind.Attack));
        }
    }

    /// <summary>The player cannot know whether they come.</summary>
    [Fact]
    public void Some_captains_go_to_meet_the_attackers()
    {
        Battle battle = Start([Heavy, Heavy], [Heavy, BattleTests.Riders]);
        new BattleAi(Battle.Defender, plan: BattlePlan.All.First(plan => plan.GoesToMeet)).Act(battle);
        Assert.All(battle.Squads.Skip(2), squad => Assert.Equal(OrderKind.Advance, squad.Order.Kind));
    }

    /// <summary>Whoever waited for somebody who shoots farther or more would only be shot.</summary>
    [Fact]
    public void Defenders_do_not_wait_under_the_arrows_of_others()
    {
        Assert.True(Attacks([Bows], [Heavy]));
        Assert.True(Attacks([Bows, Bows], [Bows, Heavy]));
        Assert.True(Attacks([Bows with { Ranged = Bows.Ranged! with { Range = 7000, Attack = 50 } }], [Bows, Heavy]));
        Assert.False(Attacks([Bows, Heavy], [Bows, Heavy]));
        Assert.False(Attacks([Heavy, Heavy], [Bows, Heavy]));

        static bool Attacks(UnitDef[] attackers, UnitDef[] defenders)
        {
            Battle battle = Start(attackers, defenders);
            new BattleAi(Battle.Defender, plan: Patient).Act(battle);
            return battle.Squads.Any(squad => squad.Side == Battle.Defender && squad.Order.Kind != OrderKind.Guard);
        }
    }

    /// <summary>Alone in front they would have the whole enemy army after them. Once it is near, they keep away from it.</summary>
    [Fact]
    public void Mounted_archers_go_to_battle_with_the_others()
    {
        UnitDef mounted = Bows with { Role = UnitRole.Cavalry, Speed = 3300 };
        Battle battle = Start([mounted, Heavy], [Heavy, Heavy]);
        PlayWhile(battle, () =>
        {
            Assert.True(battle.Squads[0].Centre.X <= battle.Squads[1].Centre.X + BattlePoint.Tile);
            return !HaveMet(battle);
        });
        Assert.False(battle.IsOver);

        // No captain would run after them, but a player may. Nobody gets close enough for a blow while they can shoot.
        BattleAi captain = new(Battle.Attacker);
        while (battle.Squads[0].HasShotsLeft)
        {
            Assert.False(battle.IsOver);
            battle.Give(new BattleCommand(Battle.Defender, 2, SquadOrder.AttackSquad(0)));
            battle.Give(new BattleCommand(Battle.Defender, 3, SquadOrder.AttackSquad(0)));
            captain.Act(battle);
            Assert.DoesNotContain(battle.Step().OfType<FigureHit>(), hit => battle.SquadOf(hit.Figure).Index == 0);
        }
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

    /// <summary>A lost battle need not cost the whole army.</summary>
    [Theory]
    [InlineData(Battle.Attacker)]
    [InlineData(Battle.Defender)]
    public void Captains_give_up_what_they_cannot_win_and_save_who_can_get_away(int weaker)
    {
        SquadSetup[] few = [.. Fleeing(BattleTests.Riders, BattleTests.Riders, BattleTests.Riders, BattleTests.Riders)];
        SquadSetup[] many = [.. BattleTests.Setups([Heavy, Heavy, Heavy, Heavy, Heavy, Heavy, Heavy]).Select(setup => setup with { SquadId = setup.SquadId + 100 })];
        Battle battle = weaker == Battle.Attacker ? Fight(few, many) : Fight(many, few);
        Assert.Equal(weaker == Battle.Attacker ? BattleOutcome.DefenderWins : BattleOutcome.AttackerWins, battle.Outcome);
        Assert.Contains(battle.Squads, squad => squad.Side == weaker && squad.HasEscaped);
        Assert.DoesNotContain(battle.Squads, squad => squad.Side != weaker && squad.Order.Kind == OrderKind.Retreat);
    }

    /// <summary>Whoever leaves would be lost all the same, so they can as well take somebody with them.</summary>
    [Fact]
    public void Captains_fight_to_the_end_if_nobody_can_get_away()
    {
        Battle battle = Fight(BattleTests.Setups([BattleTests.Riders, BattleTests.Riders]), BattleTests.Setups([Heavy, Heavy, Heavy, Heavy, Heavy]));
        Assert.All(battle.Squads.Take(2), squad => Assert.DoesNotContain(squad.Figures, figure => figure.IsAlive));
    }

    /// <summary>An army that ran away from every enemy without a blow could never be caught.</summary>
    [Fact]
    public void Nobody_gives_up_before_the_battle_has_cost_them_a_third()
    {
        Battle battle = new(BattleTests.Rules, BattleTests.Open(), Fleeing(Heavy, Heavy), BattleTests.Setups([Heavy, Heavy, Heavy, Heavy, Heavy, Heavy]), new Rng(1));
        PlayWhile(battle, () => battle.Squads.Take(2).All(squad => squad.Order.Kind != OrderKind.Retreat));
        Assert.False(battle.IsOver);
        Assert.InRange(battle.Squads.Take(2).Sum(squad => squad.Strength), 1, 200 * 2 / 3);
    }

    /// <summary>Everybody goes for them, because they strike as hard as a squad. So they do not wait for the others.</summary>
    [Fact]
    public void Wounded_champions_leave_first()
    {
        UnitDef champion = Heavy with { Id = "champion", Role = UnitRole.Champion, Figures = 1, Price = 50, Melee = Heavy.Melee with { Attack = 4 * Heavy.Melee.Attack } };
        const int Battles = 10;
        int first = 0;
        for (int seed = 1; seed <= Battles; seed++)
        {
            Battle battle = new(BattleTests.Rules, BattleTests.Open(), Fleeing(champion, champion, Heavy, Heavy, Heavy, Heavy), BattleTests.Setups([Heavy, Heavy, Heavy, Heavy, Heavy, Heavy]), new Rng((ulong)seed));
            PlayWhile(battle, () => battle.Squads.Take(6).All(squad => squad.Order.Kind != OrderKind.Retreat));
            BattleSquad[] leaving = [.. battle.Squads.Where(squad => squad.Order.Kind == OrderKind.Retreat)];
            first += leaving.Length > 0 && Array.TrueForAll(leaving, squad => squad.Unit.Role == UnitRole.Champion && squad.Strength * 2 < squad.StrengthAtStart) ? 1 : 0;

            // Those who are left leave together when the battle is lost, and no champion stays behind.
            Assert.All(battle.Squads.Take(2).Where(squad => leaving.Length > 0 && squad.IsActive && squad.Strength * 2 < squad.StrengthAtStart), squad => Assert.Equal(OrderKind.Retreat, squad.Order.Kind));
        }

        Assert.InRange(first, 3, Battles);
    }

    /// <summary>Everybody goes for champions. One who is hurt badly stays behind the others, but not if those would lose without them.</summary>
    [Theory]
    [InlineData(4, true)]
    [InlineData(1, false)]
    public void A_hurt_champion_draws_back_when_the_others_can_win_alone(int others, bool drawsBack)
    {
        UnitDef champion = Heavy with { Id = "champion", Role = UnitRole.Champion, Figures = 1, Price = 50 };
        SquadSetup[] ours = [.. BattleTests.Setups([champion, .. Enumerable.Repeat(Heavy, others)])];
        ours[0] = ours[0] with { FigureHealth = [champion.Health / 4] };
        Battle battle = new(BattleTests.Rules, BattleTests.Open(), ours, BattleTests.Setups([Heavy, Heavy]), new Rng(1));
        BattleSquad hurt = battle.Squads[0];
        bool hasDrawnBack = false;
        bool wasBehind = true;
        PlayWhile(battle, () =>
        {
            hasDrawnBack |= hurt.Order.Kind == OrderKind.Move;
            BattleSquad[] enemies = [.. battle.Squads.Where(squad => squad.Side == Battle.Defender && squad.IsActive)];
            bool isFight = battle.Figures.Any(figure => figure.Victim >= 0);
            wasBehind &= !isFight || enemies.Length < 2 || enemies.Min(enemy => enemy.Centre.SquaredDistanceTo(hurt.Centre)) > battle.Squads.Skip(1).Take(others).Where(squad => squad.IsActive).Select(squad => enemies.Min(enemy => enemy.Centre.SquaredDistanceTo(squad.Centre))).DefaultIfEmpty(long.MaxValue).Min();
            return true;
        });
        Assert.Equal(drawsBack, hasDrawnBack);
        Assert.Equal((drawsBack, drawsBack), (wasBehind, hurt.IsActive));
    }

    /// <summary>Whether an enemy is so close to an attacker that the captain gives up the line.</summary>
    private static bool HaveMet(Battle battle) => battle.Squads.Any(squad => squad.Side == Battle.Attacker
        && battle.Squads.Any(enemy => enemy.Side == Battle.Defender && enemy.Centre.SquaredDistanceTo(squad.Centre) < (long)BattlePlan.All[0].Open * BattlePlan.All[0].Open));

    private static BattlePoint At(int x) => new(x * BattlePoint.Tile, 13 * BattlePoint.Tile);

    private static SquadSetup[] Fleeing(params UnitDef[] units) => [.. BattleTests.Setups(units).Select(setup => setup with { CanFlee = true })];

    private static Battle Fight(IReadOnlyList<SquadSetup> attackers, IReadOnlyList<SquadSetup> defenders)
    {
        Battle battle = new(BattleTests.Rules, BattleTests.Open(), attackers, defenders, new Rng(1));
        BattleAi.PlayOut(battle);
        return battle;
    }

    private static Battle Start(UnitDef[] attackers, UnitDef[] defenders) =>
        new(BattleTests.Rules, BattleTests.Open(), BattleTests.Setups(attackers), BattleTests.Setups(defenders), new Rng(1));

    private static List<BattleEvent> PlayWhile(Battle battle, Func<bool> isGoingOn, BattlePlan? plan = null)
    {
        BattleAi[] players = [new(Battle.Attacker, plan: plan), new(Battle.Defender, plan: plan)];
        List<BattleEvent> events = [];
        while (isGoingOn() && !battle.IsOver)
        {
            Array.ForEach(players, player => player.Act(battle));
            events.AddRange(battle.Step());
        }

        return events;
    }
}
