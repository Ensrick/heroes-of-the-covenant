using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Tests;

/// <summary>What spells do in a battle. All dice are taken out, so that every number can be followed.</summary>
public class SpellTests
{
    private const int Caster = 0;
    private const int Friend = 1;
    private const int Foe = 2;
    private const int OtherFoe = 3;

    private static readonly GameRules Rules = BattleTests.Rules with
    {
        RollMinimum = FixedMath.Whole,
        RollMaximum = FixedMath.Whole,
        CriticalChance = 0,
        Poise = BattleTests.Rules.Poise with { Roll = 0 },
    };

    private static readonly UnitDef Priest = BattleTests.Unit("priest", 1, 5000, 0, 100, 1000) with { Role = UnitRole.Champion, Mana = 100 };
    private static readonly UnitDef Crowd = BattleTests.Unit("crowd", 4, 1000, 0, 100, 1000);

    private static readonly SpellDef Bolt = Spell("bolt") with { Damage = 2500 };
    private static readonly SpellDef Mend = Spell("mend") with { Target = SpellTarget.Friend, Healing = 1000 };
    private static readonly SpellDef Curse = Spell("curse") with { DurationMs = 4000, Change = new SquadChange(Speed: -5000, Attack: -2500, Armour: -20) };

    [Fact]
    public void A_spell_takes_its_time_and_costs_its_mana_when_it_is_done()
    {
        Battle battle = Start(Bolt);
        Assert.True(Cast(battle, Foe));
        for (int tick = 1; tick < Bolt.CastMs / Battle.TickMs; tick++)
        {
            Assert.Empty(battle.Step().OfType<SpellCast>());
        }

        Assert.Equal(Priest.Mana, battle.Squads[Caster].Mana);
        Assert.Equal([new SpellCast(Caster, Foe, Bolt)], battle.Step().OfType<SpellCast>());
        Assert.Equal(Priest.Mana - Bolt.Mana, battle.Squads[Caster].Mana);
        Assert.Equal(SquadOrder.Guard, battle.Squads[Caster].Order);
    }

    [Fact]
    public void A_new_order_ends_a_spell_without_a_loss()
    {
        Battle battle = Start(Bolt);
        Cast(battle, Foe);
        Run(battle, Bolt.CastMs - Battle.TickMs);
        Give(battle, Caster, SquadOrder.Hold);
        Assert.Empty(Run(battle, 5000).OfType<SpellCast>());
        Assert.Equal(Priest.Mana, battle.Squads[Caster].Mana);

        // Whatever was already done has to be done again.
        Cast(battle, Foe);
        Assert.Empty(Run(battle, Bolt.CastMs - Battle.TickMs).OfType<SpellCast>());
        Assert.Single(Run(battle, Battle.TickMs).OfType<SpellCast>());
    }

    [Fact]
    public void A_caster_walks_until_the_target_is_in_range()
    {
        SpellDef near = Bolt with { Range = 3000 };
        Battle battle = Start(near);
        Give(battle, Foe, SquadOrder.Hold);
        Cast(battle, Foe);
        int distance = 0;
        while (!battle.Step().OfType<SpellCast>().Any())
        {
            Assert.True(battle.Tick < 30 * Battle.TicksPerSecond);
            distance = (int)FixedMath.Sqrt(battle.Squads[Foe].Figures.Where(figure => figure.IsAlive)
                .Min(figure => figure.Position.SquaredDistanceTo(battle.Squads[Caster].Centre)));
        }

        Assert.InRange(distance, near.Range - 500, near.Range + Priest.Radius + Crowd.Radius);
    }

    /// <summary>Armour and defence help against weapons. Against spells only resistance to their element does, and below 0 it hurts.</summary>
    [Theory]
    [InlineData(0, 0, 0, 2500)]
    [InlineData(25, 0, 0, 2500)]
    [InlineData(0, 50, 0, 2500)]
    [InlineData(0, 0, 2000, 2000)]
    [InlineData(0, 0, -2000, 3000)]
    public void Damage_goes_from_one_figure_to_the_next_and_only_resistance_helps_against_it(int armour, int defence, int resistance, int damage)
    {
        Battle battle = Start(
            [Bolt], Crowd with { Armour = armour, Defence = defence }, Crowd, resistance: new Dictionary<string, int> { [Bolt.Element] = resistance, ["test:other"] = 8000 });
        Cast(battle, Foe);
        Run(battle, Bolt.CastMs);
        Assert.Equal((4 * 1000) - damage, HealthOf(battle, Foe));
        Assert.Equal(4 - (damage / 1000), battle.Squads[Foe].Figures.Count(figure => figure.IsAlive));
        Assert.Equal(4 * 1000, HealthOf(battle, OtherFoe));
    }

    [Fact]
    public void A_wide_spell_reaches_everyone_around_its_target_but_only_on_that_side()
    {
        Battle battle = Start(Bolt with { Radius = 30 * BattlePoint.Tile });
        Cast(battle, Foe);
        Run(battle, Bolt.CastMs);
        Assert.Equal((1500, 1500), (HealthOf(battle, Foe), HealthOf(battle, OtherFoe)));
        Assert.Equal((5000, 4000), (HealthOf(battle, Caster), HealthOf(battle, Friend)));
    }

    [Fact]
    public void Healing_helps_the_living_first_the_one_with_the_worst_wound()
    {
        Battle battle = Start(Mend, wounds: [100, 900, 600]);
        Cast(battle, Friend);
        Run(battle, Mend.CastMs);
        Assert.Equal([1000, 900, 700], battle.Squads[Friend].Figures.Select(figure => figure.Health));

        Cast(battle, Friend);
        Run(battle, Mend.CastMs);
        Assert.Equal([1000, 1000, 1000], battle.Squads[Friend].Figures.Select(figure => figure.Health));
    }

    [Fact]
    public void A_change_ends_and_a_second_one_of_the_same_kind_only_makes_it_longer()
    {
        Battle battle = Start(Curse);
        BattleSquad foe = battle.Squads[Foe];
        (int, int, int) normal = (foe.Speed, foe.MeleeAttack, foe.Armour);
        (int, int, int) cursed = (1000, 75, -20);
        Cast(battle, Foe);
        Run(battle, Curse.CastMs);
        Assert.Equal(cursed, (foe.Speed, foe.MeleeAttack, foe.Armour));

        Run(battle, 2000);
        Cast(battle, Foe);
        Run(battle, Curse.CastMs);
        Assert.Equal(cursed, (foe.Speed, foe.MeleeAttack, foe.Armour));
        Run(battle, Curse.DurationMs - Battle.TickMs);
        Assert.Equal(cursed, (foe.Speed, foe.MeleeAttack, foe.Armour));
        Run(battle, Battle.TickMs);
        Assert.Equal(normal, (foe.Speed, foe.MeleeAttack, foe.Armour));
    }

    /// <summary>Changes add up, but armour never takes away more than half of the damage, and never falls below -50.</summary>
    [Theory]
    [InlineData(60, 80, 100)]
    [InlineData(20, 30, 50)]
    [InlineData(20, -90, -50)]
    public void Armour_stays_between_minus_50_and_100(int armour, int change, int expected)
    {
        Battle battle = new(Rules, BattleTests.Open(), [new SquadSetup(0, Crowd with { Armour = armour }, 1, [1000], Changes: [new SquadChange(Armour: change)])], BattleTests.Setups([Crowd]), new Rng(1));
        Assert.Equal(expected, battle.Squads[0].Armour);
    }

    [Fact]
    public void What_weakens_ends_the_sooner_the_more_its_victim_resists()
    {
        Battle battle = Start([Curse], Crowd, Crowd, resistance: new Dictionary<string, int> { [Curse.Element] = 5000 });
        BattleSquad foe = battle.Squads[Foe];
        int normal = foe.Speed;
        Cast(battle, Foe);
        Run(battle, Curse.CastMs);
        Assert.NotEqual(normal, foe.Speed);
        Run(battle, (Curse.DurationMs / 2) - Battle.TickMs);
        Assert.NotEqual(normal, foe.Speed);
        Run(battle, Battle.TickMs);
        Assert.Equal(normal, foe.Speed);
    }

    [Fact]
    public void Nobody_casts_what_they_do_not_know_or_cannot_pay()
    {
        Battle battle = Start(Bolt with { Mana = 60 });
        Assert.False(battle.Give(new BattleCommand(Battle.Attacker, Caster, SquadOrder.Cast(1, Foe))));
        Assert.False(battle.Give(new BattleCommand(Battle.Attacker, Friend, SquadOrder.Cast(0, Foe))));
        Assert.False(Cast(battle, Friend));
        Assert.False(Cast(battle, 7));
        Assert.True(Cast(battle, Foe));
        Run(battle, Bolt.CastMs);
        Assert.False(Cast(battle, Foe));
        Assert.False(Cast(Start(Mend), Foe));
    }

    [Fact]
    public void Whoever_is_knocked_down_starts_the_spell_again()
    {
        SpellDef slow = Bolt with { CastMs = 20_000 };
        Battle battle = new(Rules, BattleTests.Open(), [Setup(Priest, [5000], slow)], BattleTests.Setups([BattleTests.Riders]), new Rng(1));
        Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.Cast(0, 1))));
        Assert.True(battle.Give(new BattleCommand(Battle.Defender, 1, SquadOrder.AttackSquad(0))));
        bool hasBegun = false;
        while (!battle.Step().OfType<FigureStaggered>().Any(staggered => staggered.Stagger >= Stagger.KnockedDown))
        {
            hasBegun |= battle.Squads[0].CastingMs > 0;
            Assert.True(battle.Tick < 30 * Battle.TicksPerSecond);
        }

        Assert.True(hasBegun);
        Assert.Equal((0, Priest.Mana), (battle.Squads[0].CastingMs, battle.Squads[0].Mana));
        Assert.Equal(OrderKind.Cast, battle.Squads[0].Order.Kind);
    }

    [Fact]
    public void A_waiting_squad_goes_for_a_caster_who_hurts_it_from_afar()
    {
        Battle battle = Start(Bolt with { Damage = 100, Range = 30 * BattlePoint.Tile });
        int before = battle.Squads[Foe].Centre.X;
        Cast(battle, Foe);
        Run(battle, Bolt.CastMs + 2000);
        Assert.True(battle.Squads[Foe].Centre.X < before - 1000);
    }

    [Fact]
    public void The_computer_heals_only_who_needs_it()
    {
        Battle healthy = Start(Mend);
        new BattleAi(Battle.Attacker).Act(healthy);
        Assert.NotEqual(OrderKind.Cast, healthy.Squads[Caster].Order.Kind);

        Battle hurt = Start(Mend with { Healing = 2000 }, wounds: [300, 300, 300]);
        new BattleAi(Battle.Attacker).Act(hurt);
        Assert.Equal(SquadOrder.Cast(0, Friend), hurt.Squads[Caster].Order);
    }

    [Fact]
    public void The_computer_casts_where_it_hurts_most()
    {
        Battle battle = Start([Bolt with { Range = 40 * BattlePoint.Tile }], Crowd, Crowd with { Price = 400 });
        new BattleAi(Battle.Attacker).Act(battle);
        Assert.Equal(SquadOrder.Cast(0, OtherFoe), battle.Squads[Caster].Order);
    }

    /// <summary>
    /// Archers shoot from behind while the crowd before them is being hit. The caster is too slow to get into the fight. Harder
    /// blows are of no use to the archers.
    /// </summary>
    [Theory]
    [InlineData(0, 100, 0, 2)]
    [InlineData(10_000, 0, 0, 1)]
    [InlineData(0, 0, 10_000, 2)]
    public void The_computer_shields_whoever_is_being_hit_and_strengthens_whoever_hits(int attack, int armour, int blows, int expected)
    {
        SpellDef blessing = Spell("blessing") with { Target = SpellTarget.Friend, DurationMs = 20_000, Change = new SquadChange(Attack: attack, Armour: armour, Blows: blows) };
        Battle battle = new(
            Rules,
            BattleTests.Open(),
            [Setup(Priest with { Speed = 100 }, [5000], blessing), Setup(BattleTests.Archers, [700, 700, 700, 700]), Setup(Crowd, [1000, 1000, 1000, 1000])],
            BattleTests.Setups([Crowd, Crowd]),
            new Rng(1));
        BattleAi ours = new(Battle.Attacker);
        BattleAi theirs = new(Battle.Defender);
        SpellCast? cast = null;
        while (cast is null)
        {
            Assert.False(battle.IsOver);
            ours.Act(battle);
            theirs.Act(battle);
            cast = battle.Step().OfType<SpellCast>().FirstOrDefault();
        }

        Assert.Equal(expected, cast.AtSquad);
    }

    /// <summary>Slowing somebody down is only worth something while they come closer.</summary>
    [Fact]
    public void The_computer_slows_whoever_comes_and_nobody_who_stands()
    {
        Battle battle = Start(Spell("mud") with { Mana = 5, DurationMs = 20_000, Change = new SquadChange(Speed: -9000) });
        BattleAi ours = new(Battle.Attacker);
        Run(battle, 1000);
        ours.Act(battle);
        Assert.NotEqual(OrderKind.Cast, battle.Squads[Caster].Order.Kind);

        Give(battle, Caster, SquadOrder.Hold);
        Give(battle, OtherFoe, SquadOrder.AttackSquad(Caster));
        Run(battle, 1000);
        ours.Act(battle);
        Assert.Equal(SquadOrder.Cast(0, OtherFoe), battle.Squads[Caster].Order);
    }

    [Fact]
    public void The_computer_hurries_its_squads_before_they_fight_and_not_afterwards()
    {
        SpellDef haste = Spell("haste") with { Mana = 5, Target = SpellTarget.Friend, DurationMs = 20_000, Change = new SquadChange(Speed: 9000) };
        Battle battle = Start(haste, foe: Crowd with { Health = 100_000 });
        BattleAi ours = new(Battle.Attacker);
        Give(battle, Friend, SquadOrder.AttackSquad(Foe));
        Run(battle, 500);
        ours.Act(battle);
        Assert.Equal(OrderKind.Cast, battle.Squads[Caster].Order.Kind);

        Give(battle, Caster, SquadOrder.Hold);
        while (battle.Squads[Friend].Figures.Any(figure => battle.DamagePerSecond(figure) == 0) || battle.Tick % Battle.TicksPerSecond != 0)
        {
            Assert.True(battle.Tick < 60 * Battle.TicksPerSecond);
            battle.Step();
        }

        ours.Act(battle);
        Assert.NotEqual(SquadOrder.Cast(0, Friend), battle.Squads[Caster].Order);
    }

    /// <summary>A fifth of the speed and of the damage is always left, and armour ends at 100.</summary>
    [Theory]
    [InlineData(-5000, -5000, 20, -5000, -5000, 20)]
    [InlineData(-9000, 10_000, 90, -8000, 10_000, 60)]
    [InlineData(0, 0, -200, 0, 0, -90)]
    public void One_more_change_counts_only_as_far_as_the_limits(int speed, int attack, int armour, int faster, int stronger, int tougher)
    {
        Battle battle = new(Rules, BattleTests.Open(), BattleTests.Setups([Crowd with { Armour = 40 }]), BattleTests.Setups([Crowd]), new Rng(1));
        Assert.Equal(new SquadChange(faster, stronger, tougher), battle.Squads[0].EffectOf(new SquadChange(speed, attack, armour)));
    }

    [Fact]
    public void What_a_squad_already_lost_cannot_be_taken_again()
    {
        SquadChange most = new(Speed: -9000, Attack: -8000);
        Battle battle = new(Rules, BattleTests.Open(), [new SquadSetup(0, Crowd, 1, [1000], Changes: [most])], BattleTests.Setups([Crowd]), new Rng(1));
        Assert.Equal(new SquadChange(), battle.Squads[0].EffectOf(most));

        // Twice as much of what is left is not twice as much of the whole.
        Assert.Equal(new SquadChange(Attack: 40_000), battle.Squads[0].EffectOf(new SquadChange(Attack: 8000)));
    }

    private static SpellDef Spell(string id) => new($"test:{id}", id, ["test:faith"], "test:element", 30, 1000, 40 * BattlePoint.Tile, SpellTarget.Foe);

    private static SquadSetup Setup(UnitDef unit, IReadOnlyList<int> health, params IReadOnlyList<SpellDef> spells) => new(0, unit, 1, health, unit.Mana, spells);

    private static Battle Start(SpellDef spell, UnitDef? foe = null, IReadOnlyList<int>? wounds = null) => Start([spell], foe ?? Crowd, Crowd, wounds);

    /// <summary>A caster with one friend against two squads. All but the caster keep to their places until somebody comes or shoots.</summary>
    /// <param name="resistance">What both foes resist.</param>
    private static Battle Start(IReadOnlyList<SpellDef> spells, UnitDef foe, UnitDef otherFoe, IReadOnlyList<int>? wounds = null, IReadOnlyDictionary<string, int>? resistance = null) => new(
        Rules,
        BattleTests.Open(),
        [Setup(Priest, [5000], spells), Setup(Crowd, wounds ?? [1000, 1000, 1000, 1000])],
        [.. BattleTests.Setups([foe, otherFoe]).Select(setup => setup with { Resistance = resistance })],
        new Rng(1));

    private static bool Cast(Battle battle, int target) => battle.Give(new BattleCommand(Battle.Attacker, Caster, SquadOrder.Cast(0, target)));

    private static void Give(Battle battle, int squad, SquadOrder order) => Assert.True(battle.Give(new BattleCommand(battle.Squads[squad].Side, squad, order)));

    private static int HealthOf(Battle battle, int squad) => battle.Squads[squad].Figures.Sum(figure => Math.Max(0, figure.Health));

    private static List<BattleEvent> Run(Battle battle, int milliseconds)
    {
        List<BattleEvent> events = [];
        for (int time = 0; time < milliseconds; time += Battle.TickMs)
        {
            events.AddRange(battle.Step());
        }

        return events;
    }
}
