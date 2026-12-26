using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Tests;

/// <summary>What squads do by themselves while a player leads them: champions cast, and nobody runs past somebody who fights them.</summary>
public class LeadByHandTests
{
    private static readonly UnitDef Priest = BattleTests.Unit("priest", 1, 5000, 0, 100, 1000) with { Role = UnitRole.Champion, Mana = 100 };

    /// <summary>They stand a lot, so that a fight lasts as long as a test needs it.</summary>
    private static readonly UnitDef Wall = BattleTests.Unit("wall", 4, 50_000, 0, 50, 1000);
    private static readonly UnitDef Weak = BattleTests.Unit("weak", 4, 200, 0, 50, 1000);
    private static readonly UnitDef Heavy = Wall with { Id = "test:heavy", Speed = 1500 };

    private static readonly SpellDef Bolt = new("test:bolt", "bolt", ["test:faith"], "test:element", 40, 1000, 8 * BattlePoint.Tile, SpellTarget.Foe) { Damage = 90_000 };

    [Fact]
    public void Champions_without_an_order_cast_like_the_captains_do()
    {
        Battle byHand = WithPriest(Bolt, foe: At(14, 13));
        Battle byCaptain = WithPriest(Bolt, foe: At(14, 13));
        new BattleAi(Battle.Attacker).Cast(byHand);
        new BattleAi(Battle.Attacker).Act(byCaptain);
        Assert.Equal(SquadOrder.Cast(0, 1), byHand.Squads[0].Order);
        Assert.Equal(byCaptain.Squads[0].Order, byHand.Squads[0].Order);
        Assert.Equal(SquadOrder.Guard, byHand.Squads[0].Told);
        Assert.Equal(2, Lead(byHand, 20).OfType<SpellCast>().Count());
        Assert.Equal(20, byHand.Squads[0].Mana);
    }

    /// <summary>Everybody else waits for an order of the player.</summary>
    [Fact]
    public void Nobody_but_champions_with_spells_and_mana_does_anything_by_themselves()
    {
        SpellDef dear = Bolt with { Mana = 101 };
        foreach (Battle battle in (Battle[])[WithPriest(dear, foe: At(14, 13)), WithPriest(null, foe: At(14, 13))])
        {
            Assert.Empty(Lead(battle, 5).OfType<SpellCast>());
            Assert.Equal(SquadOrder.Guard, battle.Squads[0].Order);
        }
    }

    [Theory]
    [InlineData(OrderKind.Move)]
    [InlineData(OrderKind.Retreat)]
    public void Whoever_is_told_to_go_away_does_not_stop_for_a_spell(OrderKind told)
    {
        Battle battle = WithPriest(Bolt, foe: At(14, 13));
        Give(battle, 0, told == OrderKind.Move ? SquadOrder.MoveTo(At(4, 4)) : SquadOrder.Retreat);
        while (battle.Squads[0].Order.Kind == told && battle.Squads[0].IsActive)
        {
            Assert.Empty(Lead(battle, seconds: 0).OfType<SpellCast>());
        }
    }

    [Fact]
    public void A_spell_of_the_player_comes_before_every_choice_of_the_champion()
    {
        Battle battle = new(BattleTests.Rules, BattleTests.Open(), [Caster(Bolt)], BattleTests.Setups([Wall, Wall]), new Rng(1));
        Send(battle, (0, At(6, 13)), (1, At(14, 11)), (2, At(15, 16)));
        new BattleAi(Battle.Attacker).Cast(battle);
        int own = battle.Squads[0].Order.TargetSquad;
        Give(battle, 0, SquadOrder.Cast(0, 3 - own));
        List<SpellCast> casts = [.. Lead(battle, 20).OfType<SpellCast>()];
        Assert.Equal(3 - own, casts[0].AtSquad);
    }

    [Fact]
    public void Whoever_holds_a_place_casts_only_from_there()
    {
        // A little too far away. Without the order it would walk there.
        Battle battle = WithPriest(Bolt, foe: At(16, 13));
        Give(battle, 1, SquadOrder.Hold);
        BattlePoint place = battle.Squads[0].Centre;
        Give(battle, 0, SquadOrder.Hold);
        Assert.Empty(Lead(battle, 5).OfType<SpellCast>());
        Assert.Equal(place, battle.Squads[0].Centre);

        Give(battle, 0, SquadOrder.Guard);
        Assert.NotEmpty(Lead(battle, 5).OfType<SpellCast>());

        battle = WithPriest(Bolt, foe: At(14, 13));
        Give(battle, 1, SquadOrder.Hold);
        place = battle.Squads[0].Centre;
        Give(battle, 0, SquadOrder.Hold);
        Assert.NotEmpty(Lead(battle, 5).OfType<SpellCast>());
        Assert.Equal((place, SquadOrder.Hold), (battle.Squads[0].Centre, battle.Squads[0].Order));
    }

    [Fact]
    public void After_a_spell_champions_go_on_with_what_they_were_told()
    {
        Battle battle = WithPriest(Bolt, foe: At(14, 13));
        SquadOrder[] orders = [SquadOrder.AttackSquad(1), SquadOrder.AdvanceTo(At(30, 13))];
        foreach (SquadOrder order in orders)
        {
            Give(battle, 0, order);
            for (int tick = 0; !Lead(battle, seconds: 0).OfType<SpellCast>().Any(); tick++)
            {
                Assert.True(tick < 5 * Battle.TicksPerSecond);
            }

            Assert.Equal((order, order), (battle.Squads[0].Order, battle.Squads[0].Told));
        }
    }

    [Fact]
    public void The_switch_stops_champions_from_choosing_spells_whoever_leads_them()
    {
        Battle battle = WithPriest(Bolt, foe: At(14, 13));
        Assert.True(battle.Squads[0].CastsAlone);
        Lead(battle, seconds: 0);
        Assert.Equal(OrderKind.Cast, battle.Squads[0].Order.Kind);
        Assert.True(battle.Give(new SpellChoice(Battle.Attacker, 0, CastsAlone: false)));
        Assert.Equal(SquadOrder.Guard, battle.Squads[0].Order);
        Assert.Empty(Lead(battle, 5).OfType<SpellCast>());

        BattleAi captain = new(Battle.Attacker);
        for (int tick = 0; tick < 5 * Battle.TicksPerSecond; tick++)
        {
            captain.Act(battle);
            Assert.NotEqual(OrderKind.Cast, battle.Squads[0].Order.Kind);
            battle.Step();
        }

        // The player still can.
        Give(battle, 0, SquadOrder.Cast(0, 1));
        Assert.Single(Lead(battle, 3).OfType<SpellCast>());

        Assert.True(battle.Give(new SpellChoice(Battle.Attacker, 0, CastsAlone: true)));
        Give(battle, 0, SquadOrder.Guard);
        Assert.Single(Lead(battle, 5).OfType<SpellCast>());
    }

    [Fact]
    public void Only_who_knows_a_spell_and_belongs_to_the_side_can_be_switched()
    {
        Battle battle = WithPriest(Bolt, foe: At(14, 13));
        Assert.False(battle.Give(new SpellChoice(Battle.Defender, 0, CastsAlone: false)));
        Assert.False(battle.Give(new SpellChoice(Battle.Defender, 1, CastsAlone: false)));
        Assert.True(battle.Squads[0].CastsAlone);
    }

    [Fact]
    public void Whoever_advances_fights_those_on_the_way_and_then_goes_on()
    {
        Battle battle = Start([Wall with { Melee = new MeleeDef(2000, 1000, 400) }], [Weak, Weak], At(4, 13), At(14, 15), At(24, 11));
        BattlePoint goal = At(34, 13);
        Give(battle, 0, SquadOrder.AdvanceTo(goal));
        List<int> fought = [];
        RunWhile(battle, 60, () =>
        {
            if (battle.Squads[0].Quarry is >= 0 and var quarry && !fought.Contains(quarry))
            {
                fought.Add(quarry);
            }

            return battle.Squads[0].Order.Kind == OrderKind.Advance && !battle.IsOver;
        });
        Assert.Equal([1, 2], fought);
        Assert.Equal(BattleOutcome.AttackerWins, battle.Outcome);

        // Nobody stops somebody who only walks.
        battle = Start([Wall], [Wall, Weak], At(4, 13), At(14, 14), At(30, 2));
        Give(battle, 0, SquadOrder.MoveTo(goal));
        RunWhile(battle, 40, () => battle.Squads[0].Order.Kind == OrderKind.Move);
        Assert.InRange(battle.Squads[0].Centre.SquaredDistanceTo(goal), 0, 4L * BattlePoint.Tile * BattlePoint.Tile);
    }

    [Fact]
    public void An_advance_past_everybody_ends_at_its_goal()
    {
        Battle battle = Start([Wall], [Wall], At(4, 4), At(30, 22));
        Give(battle, 1, SquadOrder.Hold);
        Give(battle, 0, SquadOrder.AdvanceTo(At(12, 4)));
        RunWhile(battle, 20, () => battle.Squads[0].Order.Kind == OrderKind.Advance);
        Assert.Equal(SquadOrder.Guard, battle.Squads[0].Order);
        Assert.InRange(battle.Squads[0].Centre.SquaredDistanceTo(At(12, 4)), 0, 4L * BattlePoint.Tile * BattlePoint.Tile);
    }

    [Fact]
    public void Whoever_advances_always_fights_the_closest()
    {
        Battle battle = Start([Wall], [Wall, Wall with { Speed = 4000 }], At(4, 13), At(16, 13), At(30, 2));
        Give(battle, 0, SquadOrder.AdvanceTo(At(34, 13)));
        Give(battle, 1, SquadOrder.Hold);
        RunWhile(battle, 20, () => battle.Squads[0].Quarry != 1);
        Assert.Equal(1, battle.Squads[0].Quarry);

        // Somebody else comes, while the one that it goes for walks away.
        Give(battle, 2, SquadOrder.AttackSquad(0));
        Give(battle, 1, SquadOrder.MoveTo(At(38, 24)));
        RunWhile(battle, 12, () => battle.Squads[0].Quarry != 2);
        Assert.Equal(2, battle.Squads[0].Quarry);
    }

    /// <summary>With the whole army on one enemy, everybody ran past all others and was struck in the back.</summary>
    [Fact]
    public void Whoever_goes_for_somebody_far_away_first_fights_who_stands_in_the_way()
    {
        Battle battle = Start([Wall with { Melee = new MeleeDef(2000, 1000, 400) }], [Weak, Wall], At(4, 13), At(14, 13), At(30, 13));
        Give(battle, 2, SquadOrder.Hold);
        Give(battle, 0, SquadOrder.AttackSquad(2));
        List<int> fought = [];
        RunWhile(battle, 60, () =>
        {
            if (battle.Squads[0].Figures.Select(figure => figure.Victim).FirstOrDefault(victim => victim >= 0, -1) is >= 0 and var victim && !fought.Contains(battle.SquadOf(victim).Index))
            {
                fought.Add(battle.SquadOf(victim).Index);
            }

            Assert.Equal(SquadOrder.AttackSquad(2), battle.Squads[0].Order);
            return fought.Count < 2;
        });
        Assert.Equal([1, 2], fought);
        Assert.False(battle.Squads[1].IsActive);
    }

    /// <summary>Whoever is there already does not turn away from a target for somebody else who is a little closer.</summary>
    [Fact]
    public void Whoever_has_reached_the_target_stays_with_it()
    {
        Battle battle = Start([Wall], [Wall, Wall], At(4, 13), At(14, 12), At(14, 16));
        Give(battle, 1, SquadOrder.Hold);
        Give(battle, 2, SquadOrder.Hold);
        Give(battle, 0, SquadOrder.AttackSquad(1));
        RunWhile(battle, 20, () => battle.Squads[0].Figures.All(figure => figure.Victim < 0));
        Give(battle, 2, SquadOrder.AttackSquad(0));
        RunWhile(battle, 10, () =>
        {
            Assert.Equal(1, battle.Squads[0].Quarry);
            return true;
        });
    }

    [Fact]
    public void Squads_that_go_together_stay_with_the_slowest_until_an_enemy_is_near()
    {
        Battle battle = Start([BattleTests.Riders, Heavy], [Wall], At(4, 8), At(4, 16), At(34, 13));
        Give(battle, 2, SquadOrder.Hold);
        BattleSquad[] squads = [battle.Squads[0], battle.Squads[1]];
        GroupOrder.Advance(battle, squads, At(34, 13));
        bool wasTogether = false;
        RunWhile(battle, 60, () =>
        {
            if (!battle.IsNear(squads[0]))
            {
                Assert.InRange(squads[0].Centre.X - squads[1].Centre.X, -1500, 1500);
                Assert.All(squads[0].Figures, rider => Assert.Equal(0, rider.Momentum));
                wasTogether = true;
                return true;
            }

            return squads[0].Pace > 0;
        });
        Assert.True(wasTogether);
        Assert.Equal((OrderKind.Advance, 0), (squads[0].Order.Kind, squads[0].Pace));

        // Whoever only walks goes as fast as they can.
        GroupOrder.Move(battle, squads, At(4, 13));
        Assert.All(squads, squad => Assert.Equal((OrderKind.Move, 0), (squad.Order.Kind, squad.Pace)));
    }

    /// <summary>A spell that slows one of them ends sooner or later, and one squad alone waits for nobody.</summary>
    [Fact]
    public void Spells_do_not_change_how_fast_squads_go_together()
    {
        SpellDef frost = Bolt with { Id = "test:frost", Damage = 0, DurationMs = 5000, Change = new SquadChange(Speed: -8000) };
        SpellDef haste = frost with { Id = "test:haste", Target = SpellTarget.Friend, Change = new SquadChange(Speed: 8000) };
        Battle battle = new(BattleTests.Rules, BattleTests.Open(), BattleTests.Setups([Wall, Heavy]), [Caster(frost)], new Rng(1));
        Send(battle, (0, At(4, 8)), (1, At(4, 16)), (2, At(11, 16)));
        Give(battle, 2, SquadOrder.Cast(0, 1));
        RunWhile(battle, 5, () => battle.Squads[1].Changes.Count == 0);
        Give(battle, 2, SquadOrder.Retreat);
        BattleSquad[] squads = [battle.Squads[0], battle.Squads[1]];
        Assert.Equal((300, 1500), (squads[1].Speed, squads[1].UsualSpeed));
        GroupOrder.Advance(battle, squads, At(30, 13));
        Assert.All(squads, squad => Assert.Equal(1500, squad.Pace));

        battle = new(BattleTests.Rules, BattleTests.Open(), [Caster(haste), .. BattleTests.Setups([Wall])], BattleTests.Setups([Wall]), new Rng(1));
        Send(battle, (0, At(4, 8)), (1, At(4, 13)), (2, At(38, 13)));
        Give(battle, 2, SquadOrder.Hold);
        GroupOrder.Advance(battle, [battle.Squads[1]], At(30, 13));
        Give(battle, 0, SquadOrder.Cast(0, 1));
        RunWhile(battle, 5, () => battle.Squads[1].Changes.Count == 0);
        int before = battle.Squads[1].Centre.X;
        RunWhile(battle, 1, () => true);
        Assert.InRange(battle.Squads[1].Centre.X - before, Wall.Speed * 3 / 2, Wall.Speed * 2);
    }

    /// <summary>
    /// Whoever was close waited for the slowest. That one went on beside them, straight past the enemy and into a corner, and all
    /// stood there until the battle was undecided.
    /// </summary>
    [Fact]
    public void The_computer_finds_somebody_who_only_stands_aside()
    {
        Battle battle = Start([Wall, Heavy], [Wall], At(16, 2), At(4, 24), At(30, 2));
        Give(battle, 2, SquadOrder.Hold);
        BattleAi computer = new(Battle.Attacker);
        RunWhile(battle, 40, () =>
        {
            computer.Act(battle);
            return !battle.Squads.Take(2).All(squad => squad.Quarry == 2 && squad.Figures.Any(figure => figure.Victim >= 0));
        });
        Assert.All(battle.Squads.Take(2), squad => Assert.Equal(2, squad.Quarry));
        Assert.InRange(battle.Squads[1].Centre.Y, 0, 13 * BattlePoint.Tile);
    }

    /// <summary>The rule for a click on the ground, as the game says it: towards an enemy they fight, away from them they walk.</summary>
    [Theory]
    [InlineData(30, 13, true)]
    [InlineData(20, 13, true)]
    [InlineData(36, 13, true)]
    [InlineData(4, 13, false)]
    [InlineData(8, 4, false)]
    public void A_goal_closer_to_an_enemy_means_to_fight(int x, int y, bool isTowards)
    {
        Battle battle = Start([Wall], [Wall], At(10, 13), At(30, 13));
        Assert.Equal(isTowards, GroupOrder.IsTowardsEnemy(battle, [battle.Squads[0]], At(x, y)));
    }

    private static BattlePoint At(int x, int y) => new(x * BattlePoint.Tile, y * BattlePoint.Tile);

    private static SquadSetup Caster(SpellDef? spell) => new(0, Priest, 1, [Priest.Health], Priest.Mana, spell is null ? [] : [spell]);

    /// <summary>A champion at the left side of the field, and one enemy squad.</summary>
    private static Battle WithPriest(SpellDef? spell, BattlePoint foe)
    {
        Battle battle = new(BattleTests.Rules, BattleTests.Open(), [Caster(spell)], BattleTests.Setups([Wall]), new Rng(1));
        Send(battle, (0, At(6, 13)), (1, foe));
        return battle;
    }

    /// <param name="places">Where the squads stand, first those of the attacker.</param>
    internal static Battle Start(UnitDef[] attackers, UnitDef[] defenders, params BattlePoint[] places)
    {
        Battle battle = new(BattleTests.Rules, BattleTests.Open(), BattleTests.Setups(attackers), BattleTests.Setups(defenders), new Rng(1));
        Send(battle, [.. places.Select((place, index) => (index, place))]);
        return battle;
    }

    /// <summary>Everybody walks to their place before the test begins, and nobody fights until then.</summary>
    internal static void Send(Battle battle, params (int Squad, BattlePoint Place)[] places)
    {
        foreach ((int squad, BattlePoint place) in places)
        {
            Give(battle, squad, SquadOrder.MoveTo(place));
        }

        while (battle.Squads.Any(squad => squad.Order.Kind == OrderKind.Move))
        {
            Assert.True(battle.Tick < 60 * Battle.TicksPerSecond);
            foreach (BattleSquad squad in battle.Squads.Where(squad => squad.Order.Kind == OrderKind.Guard))
            {
                Give(battle, squad.Index, SquadOrder.Hold);
            }

            battle.Step();
        }

        // Captains think at every tenth tick.
        while (battle.Tick % (Battle.TicksPerSecond / 2) != 0)
        {
            battle.Step();
        }

        foreach (BattleSquad squad in battle.Squads)
        {
            Give(battle, squad.Index, SquadOrder.Guard);
        }
    }

    internal static void Give(Battle battle, int squad, SquadOrder order) => Assert.True(battle.Give(new BattleCommand(battle.Squads[squad].Side, squad, order)));

    /// <summary>Goes on with a battle in which the first side is led by hand. At least one tick.</summary>
    private static List<BattleEvent> Lead(Battle battle, int seconds)
    {
        BattleAi captain = new(Battle.Attacker);
        List<BattleEvent> events = [];
        int tick = 0;
        do
        {
            captain.Cast(battle);
            events.AddRange(battle.Step());
            tick++;
        }
        while (tick < seconds * Battle.TicksPerSecond);
        return events;
    }

    private static void RunWhile(Battle battle, int seconds, Func<bool> isGoingOn)
    {
        for (int tick = 0; tick < seconds * Battle.TicksPerSecond && isGoingOn(); tick++)
        {
            battle.Step();
        }
    }
}
