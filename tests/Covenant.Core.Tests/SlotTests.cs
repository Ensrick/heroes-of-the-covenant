using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Tests;

/// <summary>Places where only so many squads fight at once.</summary>
public class SlotTests
{
    private const int Slots = 4;

    /// <summary>
    /// Nobody jumps the queue on either side, a free slot stays empty for a moment and no longer, and whoever comes in does so over
    /// their own edge and far away from every enemy.
    /// </summary>
    [Theory]
    [InlineData(FieldLayout.Sides)]
    [InlineData(FieldLayout.Corners)]
    public void Reserves_come_in_over_their_own_edge_in_the_order_of_the_army(FieldLayout layout)
    {
        int arrivals = 0;
        for (int number = 0; number < 40; number++)
        {
            Battle battle = new Encounter(BattleTests.Rules, Army(11), Army(9), layout, Slots).Begin(1, number);
            Assert.Equal((7, 5), (battle.Waiting(Battle.Attacker).Count, battle.Waiting(Battle.Defender).Count));
            List<int>[] left = [[], []];
            PlayOut(battle, happened =>
            {
                foreach (SquadArrived arrived in happened.OfType<SquadArrived>())
                {
                    BattleSquad squad = battle.Squads[arrived.Squad];
                    int[] ways = battle.Arena.DistancesTo(battle.Arena.EdgeOf(squad.Side));
                    Assert.All(squad.Figures, figure => Assert.InRange(ways[battle.Arena.IndexOf(figure.Position.Cell)], 0, 4 * Arena.StraightStep));
                    Assert.All(battle.Squads.Where(enemy => enemy.Side != squad.Side && enemy.IsActive), enemy =>
                        Assert.True(enemy.Centre.SquaredDistanceTo(squad.Centre) > 6L * BattlePoint.Tile * 6 * BattlePoint.Tile, $"battle {number}, tick {battle.Tick}"));
                    arrivals++;
                }

                for (int side = 0; side < 2; side++)
                {
                    Assert.Equal(Enumerable.Range(0, battle.Squads.Count(squad => squad.Side == side)), battle.Squads.Where(squad => squad.Side == side).Select(squad => squad.SquadId));
                    int all = battle.Squads.Count(squad => squad.Side == side);
                    int active = battle.Squads.Count(squad => squad.Side == side && squad.IsActive);
                    left[side].Add(all - active);
                    Assert.InRange(active, 0, Slots);

                    // Everybody who was gone so long ago has somebody in their place, as long as there is anybody.
                    int gone = left[side].Count > Battle.ArrivalTicks + 1 ? left[side][^(Battle.ArrivalTicks + 2)] : 0;
                    Assert.True(all >= Slots + gone || battle.Waiting(side).Count == 0, $"battle {number}, tick {battle.Tick}");
                }
            });
            int loser = battle.HasLost(Battle.Attacker) ? Battle.Attacker : Battle.Defender;
            Assert.NotEqual(BattleOutcome.Stalemate, battle.Outcome);
            Assert.Empty(battle.Waiting(loser));
        }

        Assert.True(arrivals > 200);
    }

    [Fact]
    public void A_free_slot_is_filled_a_moment_later()
    {
        Battle battle = new Encounter(BattleTests.Rules, Army(6), Army(1), slots: Slots).Begin(1, 0);
        battle.Give(new BattleCommand(Battle.Attacker, 1, SquadOrder.Retreat));
        while (!battle.Step().OfType<SquadEscaped>().Any())
        {
        }

        int left = battle.Tick;
        while (!battle.Step().OfType<SquadArrived>().Any())
        {
            Assert.Equal((Slots, 2), (battle.Squads.Count(squad => squad.Side == Battle.Attacker), battle.Waiting(Battle.Attacker).Count));
        }

        Assert.Equal(Battle.ArrivalTicks, battle.Tick - left);
        Assert.Equal((4, 5), (battle.Squads[^1].SquadId, battle.Waiting(Battle.Attacker)[0].SquadId));
    }

    /// <summary>It follows from the place alone, so a player knows it before anybody has marched.</summary>
    [Theory]
    [InlineData(FieldLayout.Sides)]
    [InlineData(FieldLayout.Corners)]
    public void The_field_of_a_place_is_as_large_for_a_few_as_for_many(FieldLayout layout)
    {
        foreach (int slots in (int[])[4, 6, 8, 10, 12, 20, 30, 40])
        {
            GridPoint size = Formation.SizeFor(slots, layout);
            foreach ((int attackers, int defenders) in ((int, int)[])[(1, 1), (slots, 2), (3 * slots, slots + 1)])
            {
                Arena arena = new Encounter(BattleTests.Rules, Army(attackers), Army(defenders), layout, slots).Begin(1, 0).Arena;
                Assert.Equal((size.X, size.Y), (arena.Width, arena.Height));
            }
        }
    }

    /// <summary>Whoever orders everybody to leave gives the battle up. Those who never came in go with them if there is a way out.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Nobody_else_comes_in_when_everybody_retreats(bool canFlee)
    {
        Encounter encounter = new(BattleTests.Rules, Army(7, canFlee), Army(2), slots: Slots);
        Battle battle = encounter.Begin(1, 0);
        Assert.Equal((false, true), (battle.IsCalledOff(Battle.Attacker), battle.HasReserve(Battle.Attacker)));
        RetreatWith(battle, 0, 1, 2);
        Assert.Equal((false, true), (battle.IsCalledOff(Battle.Attacker), battle.HasReserve(Battle.Attacker)));
        RetreatWith(battle, 3);
        Assert.Equal((true, false), (battle.IsCalledOff(Battle.Attacker), battle.HasReserve(Battle.Attacker)));
        PlayOut(battle, happened => Assert.Empty(happened.OfType<SquadArrived>()));

        Assert.True(battle.HasLost(Battle.Attacker));
        Assert.Equal((4, 3), (battle.Squads.Count(squad => squad.Side == Battle.Attacker), battle.Waiting(Battle.Attacker).Count));
        int escaped = battle.Squads.Count(squad => squad.Side == Battle.Attacker && squad.HasEscaped);
        Ending ending = encounter.EndingOf(battle, Battle.Attacker, lord: 6);
        Assert.Equal((7, canFlee ? escaped + 3 : 0, !canFlee), (ending.Squads, ending.Left, ending.HasLordFallen));
        Assert.Equal(canFlee, ending.Strength > 3 * FixedMath.Whole / 7);
    }

    [Fact]
    public void They_come_in_after_all_when_somebody_turns_round()
    {
        Battle battle = new Encounter(BattleTests.Rules, Army(6), Army(2), slots: Slots).Begin(1, 0);
        RetreatWith(battle, 0, 1, 2, 3);
        while (!battle.Squads.Any(squad => squad.HasEscaped))
        {
            battle.Step();
        }

        Assert.True(battle.IsCalledOff(Battle.Attacker));
        BattleSquad last = battle.Squads.First(squad => squad.Side == Battle.Attacker && squad.IsActive);
        battle.Give(new BattleCommand(Battle.Attacker, last.Index, SquadOrder.Guard));
        Assert.False(battle.IsCalledOff(Battle.Attacker));
        for (int tick = 0; tick < 2 * Battle.ArrivalTicks; tick++)
        {
            battle.Step();
        }

        Assert.Equal(5, battle.Squads.Where(squad => squad.Side == Battle.Attacker).Max(squad => squad.SquadId));
    }

    /// <summary>
    /// Only the captain gives a battle up, by telling everybody to leave. When the others fall while one squad is on the way out,
    /// nobody has decided that, so the next ones come in.
    /// </summary>
    [Fact]
    public void They_come_in_when_the_others_fall_while_one_leaves()
    {
        UnitDef weak = BattleTests.Spears with { Health = 1 };
        UnitDef slow = BattleTests.Spears with { Health = 9000, Speed = 100 };
        Battle battle = new Encounter(BattleTests.Rules, BattleTests.Setups([slow, weak, BattleTests.Riders, BattleTests.Riders]), Army(3), slots: 2).Begin(1, 0);
        RetreatWith(battle, 0);
        Assert.All((int[])[2, 3], enemy => Assert.True(battle.Give(new BattleCommand(Battle.Defender, enemy, SquadOrder.AttackSquad(1)))));
        while (battle.Squads[1].IsActive)
        {
            Assert.False(battle.IsOver);
            battle.Step();
        }

        Assert.Equal((OrderKind.Retreat, true), (battle.Squads[0].Order.Kind, battle.Squads[0].IsActive));
        Assert.Equal((false, true), (battle.IsCalledOff(Battle.Attacker), battle.HasReserve(Battle.Attacker)));
        for (int tick = 0; tick <= Battle.ArrivalTicks; tick++)
        {
            battle.Step();
        }

        Assert.Equal((2, true), (battle.Squads[^1].SquadId, battle.Squads[^1].IsActive));

        // The one who has just come in has no such order, so it takes one for both of them.
        RetreatWith(battle, 0);
        Assert.False(battle.IsCalledOff(Battle.Attacker));
        RetreatWith(battle, battle.Squads[^1].Index);
        Assert.True(battle.IsCalledOff(Battle.Attacker));
    }

    /// <summary>A spell on the way out changes nothing about leaving.</summary>
    [Fact]
    public void Nobody_comes_in_because_somebody_casts_on_the_way_out()
    {
        SpellDef spell = new("test:bolt", "bolt", [], "test:element", 10, 1000, 60 * BattlePoint.Tile, SpellTarget.Foe, Damage: 5);
        SquadSetup[] army = Army(6);
        army[0] = army[0] with { Mana = 100, Spells = [spell] };
        Battle battle = new Encounter(BattleTests.Rules, army, Army(2), slots: Slots).Begin(1, 0);
        RetreatWith(battle, 0, 1, 2, 3);
        Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.Cast(0, 4))));
        Assert.True(battle.IsCalledOff(Battle.Attacker));
        for (int tick = 0; tick <= spell.CastMs / Battle.TickMs; tick++)
        {
            Assert.Empty(battle.Step().OfType<SquadArrived>());
        }

        Assert.Equal((OrderKind.Retreat, true), (battle.Squads[0].Order.Kind, battle.IsCalledOff(Battle.Attacker)));
    }

    /// <summary>A side is not beaten as long as somebody is on the way, even if nobody of it is on the field for a moment.</summary>
    [Fact]
    public void The_last_one_on_the_field_does_not_lose_the_battle()
    {
        UnitDef weak = BattleTests.Spears with { Health = 1 };
        for (int number = 0; number < 40; number++)
        {
            Battle battle = new Encounter(
                BattleTests.Rules, BattleTests.Setups([weak, weak, weak, BattleTests.Riders]), BattleTests.Setups([weak, weak, BattleTests.Archers]), slots: 1).Begin(1, number);
            bool wasEmpty = false;
            PlayOut(battle, _ => wasEmpty |= !battle.IsOver && !battle.Squads.Any(squad => squad.Side == Battle.Defender && squad.IsActive));
            Assert.True(wasEmpty);
            Assert.Equal(battle.HasLost(Battle.Attacker) ? 4 : 3, battle.Squads.Count(squad => squad.Side == (battle.HasLost(Battle.Attacker) ? Battle.Attacker : Battle.Defender)));
        }
    }

    /// <summary>Whoever is busy elsewhere finds their reserve in the fight, not at the edge of the field.</summary>
    [Fact]
    public void A_reserve_without_orders_goes_to_the_fight()
    {
        UnitDef tough = BattleTests.Spears with { Health = 9000 };
        int fought = 0;
        for (int number = 0; number < 20; number++)
        {
            Battle battle = new Encounter(
                BattleTests.Rules, BattleTests.Setups([BattleTests.Archers, tough, tough, BattleTests.Riders]), BattleTests.Setups([tough, tough]), slots: 3).Begin(1, number);
            battle.Give(new BattleCommand(Battle.Attacker, 1, SquadOrder.AttackSquad(3)));
            battle.Give(new BattleCommand(Battle.Attacker, 2, SquadOrder.AttackSquad(4)));
            battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.Retreat));
            bool hasFought = false;
            for (int tick = 0; tick < 45 * Battle.TicksPerSecond && !battle.IsOver; tick++)
            {
                hasFought |= battle.Step().OfType<FigureHit>().Any(hit => battle.SquadOf(hit.ByFigure) == battle.Squads[^1]);
            }

            fought += battle.Squads.Count == 6 && hasFought ? 1 : 0;
        }

        Assert.Equal(20, fought);
    }

    [Fact]
    public void Those_who_wait_are_part_of_the_battle()
    {
        Assert.Equal(Hash(7, 4, 5), Hash(7, 4, 5));
        ulong[] hashes = [Hash(7, 4, 0), Hash(8, 4, 0), Hash(7, 5, 0), Hash(7, null, 0)];
        Assert.Equal(hashes.Length, hashes.Distinct().Count());

        static ulong Hash(int squads, int? slots, int seconds)
        {
            Battle battle = new Encounter(BattleTests.Rules, Army(squads), Army(6), slots: slots).Begin(1, 0);
            for (int tick = 0; tick < seconds * Battle.TicksPerSecond; tick++)
            {
                battle.Step();
            }

            return battle.Hash();
        }
    }

    /// <summary>Whoever only comes in later is worth less than somebody who fights from the start, but more than nobody.</summary>
    [Fact]
    public void Those_who_wait_count_for_less()
    {
        Assert.Equal(1200, Combat.StrengthWithSlots(1200, squads: 12, slots: null));
        Assert.Equal(1200, Combat.StrengthWithSlots(1200, squads: 12, slots: 12));
        int[] strengths = [.. Enumerable.Range(1, 12).Select(slots => Combat.StrengthWithSlots(1200, squads: 12, slots))];
        Assert.Equal(strengths.Order().Distinct(), strengths);
        Assert.All(Enumerable.Range(1, 11), slots => Assert.InRange(strengths[slots - 1], (100 * slots) + 1, 1199));
        Assert.InRange(Combat.StrengthWithSlots(int.MaxValue, squads: 100, slots: 99), int.MaxValue - 1_000_000, int.MaxValue);
    }

    /// <summary>CI runs this on Windows and Linux. See the fixed numbers in <see cref="BattleTests"/>.</summary>
    [Fact]
    public void Every_machine_computes_the_same_battle_with_reserves()
    {
        Battle battle = new Encounter(BattleTests.Rules, Army(9), Army(8), FieldLayout.Corners, Slots).Begin(42, 0);
        BattleAi.PlayOut(battle);
        Assert.Equal(14116345327440612663UL, battle.Hash());
    }

    /// <summary>Those who wait count when captains ask who is winning, so nobody gives up just because the first are hard pressed.</summary>
    [Fact]
    public void Captains_count_on_those_who_wait()
    {
        int gaveUp = 0;
        for (int number = 0; number < 40; number++)
        {
            Battle battle = new Encounter(BattleTests.Rules, Army(12, canFlee: true), Army(5), slots: Slots).Begin(1, number);
            PlayOut(battle, _ => { });
            gaveUp += battle.HasLost(Battle.Attacker) ? 1 : 0;
        }

        Assert.Equal(0, gaveUp);
    }

    /// <summary>Those who wait would stay out if the only one on the field left. So a champion stays, however wounded.</summary>
    [Fact]
    public void A_wounded_champion_does_not_leave_as_the_last_one_while_others_wait()
    {
        UnitDef champion = BattleTests.Unit("champion", 1, 6000, 0, 1, 1000) with { Role = UnitRole.Champion, Price = 400 };
        SquadSetup[] army = [.. BattleTests.Setups([champion, BattleTests.Spears, BattleTests.Spears]).Select(squad => squad with { CanFlee = true })];
        Battle battle = new Encounter(BattleTests.Rules, army, BattleTests.Setups([.. Enumerable.Repeat(BattleTests.Spears, 4)]), slots: 1).Begin(1, 0);
        bool wasInDanger = false;
        PlayOut(battle, _ =>
        {
            BattleSquad first = battle.Squads[0];
            wasInDanger |= first.IsActive && first.Strength * 5 < first.StrengthAtStart;
            Assert.False(battle.IsCalledOff(Battle.Attacker) && battle.Waiting(Battle.Attacker).Count == 2);
        });
        Assert.True(wasInDanger);
    }

    /// <summary>What a champion does by himself helps as well when he comes in later, and nobody else on the field does such a thing.</summary>
    [Fact]
    public void A_champion_who_comes_in_later_helps_those_around()
    {
        AbilityDef ward = new("test:ward", "Ward", [], AbilityKind.Battle, Radius: 100 * BattlePoint.Tile, Spared: 3000);
        SquadSetup[] army = Army(3);
        army[2] = army[2] with { Abilities = [ward] };
        Battle battle = new Encounter(BattleTests.Rules, army, Army(1), slots: 2).Begin(1, 0);
        RetreatWith(battle, 1);
        while (battle.Squads.Count < 4)
        {
            Assert.Equal(0, battle.Squads[0].Spared);
            battle.Step();
        }

        battle.Step();
        Assert.Equal([3000, 3000], ((BattleSquad[])[battle.Squads[0], battle.Squads[^1]]).Select(squad => squad.Spared));
    }

    /// <summary>Whoever comes in keeps away from enemies whom they see. Where they come in must not tell anybody that somebody hides there.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nobody_who_comes_in_knows_of_an_enemy_who_hides_there(bool hides)
    {
        AbilityDef hide = new("test:hide", "Hide", [], AbilityKind.Order, DurationMs: 600_000, Hide: new HideDef(0, 0, 0));
        UnitDef thief = BattleTests.Unit("thief", 1, 1_000_000, 0, 1, 1000) with { Role = UnitRole.Champion };
        BattlePoint alone = PlaceOfTheNew(null);
        Assert.Equal(hides, PlaceOfTheNew(alone) == alone);

        BattlePoint PlaceOfTheNew(BattlePoint? goal)
        {
            SquadSetup[] theirs = [.. BattleTests.Setups([thief]).Select(squad => squad with { Abilities = [hide] })];
            Battle battle = new Encounter(BattleTests.Rules, Army(3), theirs, slots: 2).Begin(1, 0);
            Assert.All(battle.Squads, squad => Assert.True(battle.Give(new BattleCommand(squad.Side, squad.Index, SquadOrder.Hold))));
            BattleSquad enemy = battle.Squads.Single(squad => squad.Side == Battle.Defender);
            Assert.Equal(hides, hides && battle.Give(new AbilityCall(Battle.Defender, enemy.Index, 0)));
            if (goal is { } place)
            {
                Assert.True(battle.Give(new BattleCommand(Battle.Defender, enemy.Index, SquadOrder.MoveTo(place))));
            }

            for (int tick = 0; tick < 30 * Battle.TicksPerSecond; tick++)
            {
                battle.Step();
            }

            RetreatWith(battle, 1);
            while (battle.Squads.Count < 4)
            {
                battle.Step();
            }

            return battle.Squads[^1].Centre;
        }
    }

    private static void RetreatWith(Battle battle, params int[] squads) =>
        Assert.All(squads, squad => Assert.True(battle.Give(new BattleCommand(Battle.Attacker, squad, SquadOrder.Retreat))));

    private static void PlayOut(Battle battle, Action<IReadOnlyList<BattleEvent>> watch)
    {
        BattleAi attacker = new(Battle.Attacker);
        BattleAi defender = new(Battle.Defender);
        while (!battle.IsOver)
        {
            attacker.Act(battle);
            defender.Act(battle);
            watch(battle.Step());
        }
    }

    /// <summary>Spearmen, riders and archers by turns, and each has the number of its place in the army.</summary>
    private static SquadSetup[] Army(int squads, bool canFlee = false) =>
        [.. BattleTests.Setups([.. Enumerable.Range(0, squads).Select(number => (number % 3) switch { 0 => BattleTests.Spears, 1 => BattleTests.Riders, _ => BattleTests.Archers })])
            .Index().Select(squad => squad.Item with { SquadId = squad.Index, CanFlee = canFlee })];
}
