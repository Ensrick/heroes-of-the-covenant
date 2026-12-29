using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Tests;

/// <summary>Whoever hides, as in docs/design/battles.md: no enemy sees them, no captain knows more than a player, and the first blow ends it.</summary>
public class HideTests
{
    private const int Hidden = 0;

    private static readonly GameRules Rules = BattleTests.Rules with
    {
        RollMinimum = FixedMath.Whole,
        RollMaximum = FixedMath.Whole,
        CriticalChance = 0,
        CriticalDamage = 30_000,
        Poise = BattleTests.Rules.Poise with { Roll = 0 },
    };

    private static readonly AbilityDef Hide = new("test:hide", "Hide", [], AbilityKind.Order, DurationMs: 6000, Hide: new HideDef(3000, 2000, 5000));
    private static readonly SpellDef Bolt = new("test:bolt", "Bolt", ["test:faith"], "test:element", 10, 1000, 40 * BattlePoint.Tile, SpellTarget.Foe, Damage: 100);

    private static readonly UnitDef Rogue = BattleTests.Unit("rogue", 1, 50_000, 0, 100, 1000) with { Role = UnitRole.Champion, Mana = 100 };
    private static readonly UnitDef Crowd = BattleTests.Unit("crowd", 4, 50_000, 0, 100, 1000);
    private static readonly UnitDef Shooters = BattleTests.Archers with { Health = 50_000, Ranged = BattleTests.Archers.Ranged! with { Accuracy = FixedMath.Whole } };
    private static readonly UnitDef Mage = BattleTests.Unit("mage", 1, 50_000, 0, 100, 1000) with { Mana = 1000 };

    [Fact]
    public void Nobody_attacks_or_casts_on_somebody_whom_they_do_not_see()
    {
        Battle battle = Start(Rogue, [Crowd, Shooters, Mage], At(14, 13), At(22, 13), At(24, 10), At(24, 16));
        LeadByHandTests.Give(battle, 1, SquadOrder.AttackSquad(Hidden));
        LeadByHandTests.Give(battle, 2, SquadOrder.AttackSquad(Hidden));
        LeadByHandTests.Give(battle, 3, SquadOrder.Cast(0, Hidden));
        Run(battle, 500);
        Assert.True(Battle.CanSee(Battle.Defender, battle.Squads[Hidden]));

        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, Hidden, 0)));
        Assert.True(Battle.CanSee(Battle.Attacker, battle.Squads[Hidden]));
        Assert.False(Battle.CanSee(Battle.Defender, battle.Squads[Hidden]));
        Assert.False(battle.Give(new BattleCommand(Battle.Defender, 1, SquadOrder.AttackSquad(Hidden))));
        Assert.False(battle.Give(new BattleCommand(Battle.Defender, 3, SquadOrder.Cast(0, Hidden))));

        Assert.Equal([new SquadHidden(Hidden)], battle.Step().OfType<SquadHidden>());
        Assert.All(battle.Squads, squad => Assert.Equal((OrderKind.Guard, -1), (squad.Order.Kind, squad.Quarry)));
        Assert.Equal(1000, battle.Squads[3].Mana);

        // Whatever flew already may still hit, so nobody has shot before.
        List<BattleEvent> events = Run(battle, Hide.DurationMs - (3 * Battle.TickMs));
        Assert.DoesNotContain(events, happened => happened is ShotFired or FigureHit or SpellCast or SquadUncovered);
        Assert.True(battle.Squads[Hidden].IsHidden);
        Assert.Equal([new SquadUncovered(Hidden)], Run(battle, 3 * Battle.TickMs).OfType<SquadUncovered>());
        Assert.False(battle.Squads[Hidden].IsHidden);
        LeadByHandTests.Give(battle, 2, SquadOrder.AttackSquad(Hidden));
    }

    /// <summary>They stay where they are, or go on with somebody whom they see.</summary>
    [Fact]
    public void Captains_do_not_know_where_somebody_hides()
    {
        Battle battle = Start([(Rogue, Hide), (Crowd, null)], [Crowd, Shooters, Mage], At(14, 13), At(8, 13), At(22, 13), At(24, 10), At(24, 16));
        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, Hidden, 0)));
        BattleAi captain = new(Battle.Defender);
        for (int time = 0; time < Hide.DurationMs - (2 * Battle.TickMs); time += Battle.TickMs)
        {
            captain.Act(battle);
            Assert.All(battle.Squads.Where(squad => squad.Side == Battle.Defender), squad => Assert.NotEqual(Hidden, squad.Order.TargetSquad));
            Assert.DoesNotContain(battle.Step(), happened => happened is ShotFired shot && battle.SquadOf(shot.AtFigure).Index == Hidden);
        }

        Assert.True(battle.Squads[Hidden].IsHidden);
    }

    /// <summary>A swing hits everybody beside its victim, but whoever weighs one cannot know of somebody whom they do not see.</summary>
    [Fact]
    public void Nobody_counts_on_a_swing_at_somebody_who_hides()
    {
        SweepDef sweep = new(Arc: 360, Targets: 5, Share: 6000);
        UnitDef alone = Crowd with { Figures = 1 };
        AbilityDef anytime = Hide with { Hide = Hide.Hide! with { Clear = 0, UnhurtMs = 0 } };
        Battle battle = Start([(Rogue, anytime), (alone, null)], [alone with { Melee = new MeleeDef(100, 1000, 5000) }], At(14, 12), At(14, 14), At(16, 13), Bolt);
        Assert.All(battle.Squads, squad => LeadByHandTests.Give(battle, squad.Index, SquadOrder.Hold));
        BattleSquad foe = battle.Squads[2];
        WaitForAVictim();
        Assert.Equal(1, battle.WouldHitBeside(foe, sweep));

        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, Hidden, 0)));
        WaitForAVictim();
        Assert.Equal((true, 0), (battle.Squads[Hidden].IsHidden, battle.WouldHitBeside(foe, sweep)));

        void WaitForAVictim()
        {
            do
            {
                battle.Step();
                Assert.True(battle.Tick < 60 * Battle.TicksPerSecond);
            }
            while (foe.Figures[0].Victim < 0);
        }
    }

    /// <summary>He is still on the field, so nobody has won. Nobody knows what to do either, until they see him again.</summary>
    [Fact]
    public void The_battle_goes_on_when_the_last_one_hides()
    {
        Battle battle = Start(Rogue with { Health = 2000 }, [Crowd, Shooters, Mage], At(14, 13), At(22, 13), At(24, 10), At(24, 16));
        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, Hidden, 0)));
        BattleAi captain = new(Battle.Defender);
        BattlePoint[] places = [.. battle.Figures.Select(figure => figure.Position)];
        while (battle.Squads[Hidden].IsHidden)
        {
            Careless.Act(battle, Battle.Defender);
            captain.Act(battle);
            battle.Step();
        }

        Assert.False(battle.IsOver);
        Assert.Equal(places, battle.Figures.Select(figure => figure.Position));
        Run(battle, 60_000, captain);
        Assert.True(battle.IsOver);
        Assert.Equal(BattleOutcome.DefenderWins, battle.Outcome);
    }

    /// <summary>Five blows in five seconds, each of them critical. After that everything is as always, and the enemy sees him.</summary>
    [Fact]
    public void The_first_blows_out_of_hiding_are_critical()
    {
        UnitDef[] foes = [Crowd with { Melee = Crowd.Melee with { Attack = 1 } }, Crowd];
        Battle battle = Start(Rogue, foes, At(14, 13), At(20, 13), At(17, 9));
        LeadByHandTests.Give(battle, 1, SquadOrder.Hold);
        LeadByHandTests.Give(battle, 2, SquadOrder.Hold);
        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, Hidden, 0)));
        LeadByHandTests.Give(battle, Hidden, SquadOrder.AttackSquad(1));
        List<BattleEvent> events = [];
        while (battle.Squads[Hidden].IsHidden)
        {
            Assert.DoesNotContain(events, happened => happened is FigureHit);
            events = [.. battle.Step()];
        }

        FigureHit first = Assert.Single(events.OfType<FigureHit>(), hit => hit.ByFigure == 0);
        Assert.Contains(new SquadUncovered(Hidden), events);
        Assert.Equal((300, true, 1), (first.Damage, first.IsCritical, battle.SquadOf(first.Figure).Index));
        FigureHit[] hits = [first, .. Run(battle, 9000).OfType<FigureHit>().Where(hit => hit.ByFigure == 0)];
        Assert.Equal([300, 300, 300, 300, 300, 100, 100], hits.Take(7).Select(hit => hit.Damage));
        Assert.All(hits, hit => Assert.Equal(hit.Damage == 300, hit.IsCritical));
    }

    /// <summary>A better weapon counts once in them as well, and as much as in the blows after them.</summary>
    [Fact]
    public void Better_weapons_count_once_out_of_hiding()
    {
        SquadSetup rogue = new(0, Rogue, 1, [Rogue.Health], Changes: [new SquadChange(Blows: 4500), new SquadChange(Shots: 4500, Aim: 1000)], Abilities: [Hide]);
        Battle battle = new(Rules, BattleTests.Open(), [rogue], BattleTests.Setups([Crowd with { Melee = Crowd.Melee with { Attack = 1 } }]), new Rng(1));
        LeadByHandTests.Send(battle, (0, At(14, 13)), (1, At(20, 13)));
        LeadByHandTests.Give(battle, 1, SquadOrder.Hold);
        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, Hidden, 0)));
        LeadByHandTests.Give(battle, Hidden, SquadOrder.AttackSquad(1));
        int[] hits = [.. Run(battle, 20_000).OfType<FigureHit>().Where(hit => hit.ByFigure == 0).Select(hit => hit.Damage)];
        Assert.Equal([435, 435, 435, 435, 435, 145, 145], hits.Take(7));
    }

    /// <summary>He walks right through the others without a blow, and strikes at whom he was told to attack.</summary>
    [Fact]
    public void Whoever_hides_strikes_at_nobody_else()
    {
        Battle battle = Start(Rogue, [Crowd, Mage], At(14, 13), At(18, 14), At(22, 13));
        LeadByHandTests.Give(battle, 1, SquadOrder.Hold);
        LeadByHandTests.Give(battle, 2, SquadOrder.Hold);
        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, Hidden, 0)));
        LeadByHandTests.Give(battle, Hidden, SquadOrder.AttackSquad(2));
        List<BattleEvent> events = [];
        while (battle.Squads[Hidden].IsHidden)
        {
            events.AddRange(battle.Step());
        }

        Assert.Equal(2, battle.SquadOf(Assert.Single(events.OfType<FigureHit>(), hit => hit.ByFigure == 0).Figure).Index);
    }

    /// <summary>What was in the air when he hid still hits him, and with that everybody sees him. His own blows are as always then.</summary>
    [Fact]
    public void A_wound_ends_it_without_hard_blows()
    {
        UnitDef slow = Shooters with { Figures = 1, Ranged = Shooters.Ranged! with { ProjectileSpeed = 2000 } };
        Battle battle = Start([(Rogue, Hide with { Hide = Hide.Hide! with { UnhurtMs = 0 } })], [slow], At(14, 13), At(21, 13));
        LeadByHandTests.Give(battle, 0, SquadOrder.Hold);
        LeadByHandTests.Give(battle, 1, SquadOrder.Hold);
        while (!battle.Step().Any(happened => happened is ShotFired))
        {
            Assert.True(battle.Tick < 60 * Battle.TicksPerSecond);
        }

        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, Hidden, 0)));
        List<BattleEvent> events = [];
        while (battle.Squads[Hidden].IsHidden)
        {
            events = [.. battle.Step()];
        }

        Assert.Contains(events, happened => happened is FigureHit { Figure: 0, Kind: HitKind.Shot });
        Assert.Contains(new SquadUncovered(Hidden), events);
        Assert.Equal(0, battle.Squads[Hidden].StrikesHardMs);
    }

    /// <summary>A spell on somebody beside him does not ask whom its caster sees.</summary>
    [Fact]
    public void A_spell_beside_him_hits_him_too()
    {
        UnitDef[] foes = [Mage];
        Battle battle = Start([(Rogue, Hide), (Crowd, null)], foes, At(10, 13), At(12, 13), At(25, 13), Bolt with { Radius = 5000 });
        LeadByHandTests.Give(battle, 0, SquadOrder.Hold);
        LeadByHandTests.Give(battle, 1, SquadOrder.Hold);
        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, Hidden, 0)));
        LeadByHandTests.Give(battle, 2, SquadOrder.Cast(0, 1));
        Assert.Contains(Run(battle, 3000), happened => happened is FigureHit { Figure: 0, Kind: HitKind.Spell });
        Assert.False(battle.Squads[Hidden].IsHidden);
    }

    /// <summary>Whoever goes down is seen, whether they are dead or only injured. Nobody has to look for somebody who hides there.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(FixedMath.Whole)]
    public void Whoever_goes_down_is_seen(int chance)
    {
        SquadSetup[] ours = [new SquadSetup(0, Rogue, 1, [Bolt.Damage], Abilities: [Hide]), new SquadSetup(1, Crowd, 1, [Crowd.Health])];
        SquadSetup[] foes = [new SquadSetup(100, Mage, 1, [Mage.Health], Mage.Mana, [Bolt with { Radius = 5000 }])];
        Battle battle = new(Rules with { Injuries = new InjuryRules { Champions = new(chance, 0, chance) } }, BattleTests.Open(), ours, foes, new Rng(1));
        LeadByHandTests.Send(battle, (0, At(10, 13)), (1, At(12, 13)), (2, At(25, 13)));
        LeadByHandTests.Give(battle, 0, SquadOrder.Hold);
        LeadByHandTests.Give(battle, 1, SquadOrder.Hold);
        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, Hidden, 0)));
        LeadByHandTests.Give(battle, 2, SquadOrder.Cast(0, 1));
        List<BattleEvent> events = [];
        while (battle.Squads[Hidden].IsActive)
        {
            Assert.True(battle.Tick < 60 * Battle.TicksPerSecond);
            events = [.. battle.Step()];
        }

        Assert.Equal([new SquadUncovered(Hidden), new SquadFell(Hidden, chance > 0)], events.Where(happened => happened is SquadUncovered or SquadFell));
        Assert.Equal((false, true, chance > 0), (battle.Squads[Hidden].IsHidden, battle.Squads[Hidden].IsDown, battle.Squads[Hidden].IsInjured));
        Assert.True(Battle.CanSee(Battle.Defender, battle.Squads[Hidden]));
    }

    [Fact]
    public void Nobody_hides_from_somebody_right_there_or_with_a_fresh_wound()
    {
        Battle battle = Start(Rogue, [Crowd, Shooters], At(14, 13), At(17, 13), At(25, 13));
        LeadByHandTests.Give(battle, 0, SquadOrder.Hold);
        LeadByHandTests.Give(battle, 1, SquadOrder.Hold);
        LeadByHandTests.Give(battle, 2, SquadOrder.Hold);
        Assert.Equal(AbilityHurdle.EnemyNear, battle.HurdleFor(battle.Squads[Hidden], 0));
        Assert.False(battle.Give(new AbilityCall(Battle.Attacker, Hidden, 0)));

        LeadByHandTests.Give(battle, 1, SquadOrder.MoveTo(At(22, 13)));
        while (battle.HurdleFor(battle.Squads[Hidden], 0) == AbilityHurdle.EnemyNear)
        {
            Assert.True(battle.Tick < 60 * Battle.TicksPerSecond);
            battle.Step();
        }

        // Nobody has touched him so far.
        Assert.Equal(AbilityHurdle.None, battle.HurdleFor(battle.Squads[Hidden], 0));
        LeadByHandTests.Give(battle, 2, SquadOrder.AttackSquad(Hidden));
        while (!battle.Step().Any(happened => happened is FigureHit))
        {
            Assert.True(battle.Tick < 60 * Battle.TicksPerSecond);
        }

        LeadByHandTests.Give(battle, 2, SquadOrder.MoveTo(At(38, 13)));
        Assert.Equal(AbilityHurdle.JustHurt, battle.HurdleFor(battle.Squads[Hidden], 0));
        Run(battle, 1500);
        Assert.Equal(AbilityHurdle.JustHurt, battle.HurdleFor(battle.Squads[Hidden], 0));
        Run(battle, 3000);
        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, Hidden, 0)));
    }

    /// <summary>Whom he does not see cannot tell him that they are there.</summary>
    [Fact]
    public void Two_who_hide_do_not_see_each_other()
    {
        List<SquadSetup> Setup() => [new SquadSetup(0, Rogue, 1, [Rogue.Health], Abilities: [Hide with { DurationMs = 60_000 }])];
        Battle battle = new(Rules, BattleTests.Open(), Setup(), Setup(), new Rng(1));
        LeadByHandTests.Send(battle, (0, At(14, 13)), (1, At(18, 13)));
        LeadByHandTests.Give(battle, 0, SquadOrder.Hold);
        LeadByHandTests.Give(battle, 1, SquadOrder.Hold);
        Assert.True(battle.Give(new AbilityCall(Battle.Defender, 1, 0)));
        LeadByHandTests.Give(battle, 1, SquadOrder.MoveTo(At(16, 13)));
        Run(battle, 3000);
        Assert.Equal(AbilityHurdle.None, battle.HurdleFor(battle.Squads[0], 0));
    }

    /// <summary>Whoever could shoot does not while they hide, and the choice of the player counts again afterwards.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nobody_shoots_out_of_hiding(bool handToHand)
    {
        UnitDef archer = Rogue with { Ranged = new RangedDef(50, 500, 12_000, 20, 20_000, FixedMath.Whole) };
        Battle battle = Start(archer, [Crowd], At(10, 13), At(18, 13));
        LeadByHandTests.Give(battle, 1, SquadOrder.Hold);
        Assert.True(battle.Give(new WeaponChoice(Battle.Attacker, Hidden, handToHand)));
        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, Hidden, 0)));
        Assert.Equal((true, handToHand), (battle.Squads[Hidden].FightsHandToHand, battle.Squads[Hidden].ChoosesBlows));
        LeadByHandTests.Give(battle, Hidden, SquadOrder.Hold);
        Assert.DoesNotContain(Run(battle, Hide.DurationMs - Battle.TickMs), happened => happened is ShotFired);
        Run(battle, Battle.TickMs);
        Assert.Equal(handToHand, battle.Squads[Hidden].FightsHandToHand);
    }

    [Fact]
    public void Nobody_casts_out_of_hiding()
    {
        SquadSetup setup = new(0, Rogue, 1, [Rogue.Health], Rogue.Mana, [Bolt], Abilities: [Hide]);
        Battle battle = new(Rules, BattleTests.Open(), [setup], BattleTests.Setups([Crowd]), new Rng(1));
        Assert.True(battle.CanCast(battle.Squads[Hidden], 0, 1));
        LeadByHandTests.Give(battle, Hidden, SquadOrder.Cast(0, 1));
        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, Hidden, 0)));
        Assert.Equal(OrderKind.Guard, battle.Squads[Hidden].Order.Kind);
        Assert.False(battle.CanCast(battle.Squads[Hidden], 0, 1));
        Assert.False(battle.Give(new BattleCommand(Battle.Attacker, Hidden, SquadOrder.Cast(0, 1))));
    }

    /// <summary>
    /// A mage who has learned to hide does no more with it than a rogue: whoever hides neither shoots nor casts. A spell on which they are working
    /// is broken off and costs nothing, and nothing of it happens before they are seen again.
    /// </summary>
    [Fact]
    public void Somebody_who_hides_breaks_off_their_spell()
    {
        SquadSetup setup = new(0, Rogue, 1, [Rogue.Health], Rogue.Mana, [Bolt], Abilities: [Hide]);
        Battle battle = new(Rules, BattleTests.Open(), [setup], BattleTests.Setups([Crowd]), new Rng(1));
        LeadByHandTests.Give(battle, Hidden, SquadOrder.Cast(0, 1));
        Assert.DoesNotContain(Run(battle, Bolt.CastMs / 2), happened => happened is SpellCast);
        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, Hidden, 0)));
        List<BattleEvent> events = Run(battle, Hide.DurationMs / 2);
        Assert.True(battle.Squads[Hidden].IsHidden);
        Assert.DoesNotContain(events, happened => happened is SpellCast);
        Assert.Equal(Rogue.Mana, battle.Squads[Hidden].Mana);
        Run(battle, Hide.DurationMs);
        Assert.False(battle.Squads[Hidden].IsHidden);
        Assert.True(battle.CanCast(battle.Squads[Hidden], 0, 1));
    }

    /// <summary>A mage who has learned to hide casts as long as there is mana for it. Only then do captains send them to an enemy out of hiding.</summary>
    [Theory]
    [InlineData(1000, false)]
    [InlineData(9, true)]
    public void Captains_let_nobody_hide_who_can_still_cast(int mana, bool hides)
    {
        SquadSetup setup = new(0, Rogue, 1, [Rogue.Health], mana, [Bolt], Abilities: [Hide]);
        Battle battle = new(Rules, BattleTests.Open(), [setup], BattleTests.Setups([Crowd with { Health = 500 }]), new Rng(1));
        Assert.Equal(hides, Run(battle, 20_000, new BattleAi(Battle.Attacker)).OfType<SquadHidden>().Any());
    }

    [Fact]
    public void Hiding_belongs_to_the_number_of_a_battle()
    {
        Battle battle = Start(Rogue, [Crowd], At(10, 13), At(30, 13));
        ulong seen = battle.Hash();
        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, Hidden, 0)));
        Assert.NotEqual(seen, battle.Hash());
    }

    private static BattlePoint At(int x, int y) => new(x * BattlePoint.Tile, y * BattlePoint.Tile);

    private static Battle Start(UnitDef rogue, UnitDef[] foes, params BattlePoint[] places) => Start([(rogue, Hide)], foes, places);

    private static Battle Start((UnitDef Unit, AbilityDef? Ability)[] ours, UnitDef[] foes, params BattlePoint[] places) => Start(ours, foes, places, Bolt);

    private static Battle Start((UnitDef Unit, AbilityDef? Ability)[] ours, UnitDef[] foes, BattlePoint first, BattlePoint second, BattlePoint third, SpellDef spell) =>
        Start(ours, foes, [first, second, third], spell);

    /// <summary>Whoever has mana among the foes knows the spell. All go to their places first, without a fight.</summary>
    private static Battle Start((UnitDef Unit, AbilityDef? Ability)[] ours, UnitDef[] foes, BattlePoint[] places, SpellDef spell)
    {
        SquadSetup[] attackers = [.. BattleTests.Setups([.. ours.Select(squad => squad.Unit)]).Zip(ours, (setup, squad) => setup with { Abilities = squad.Ability is null ? null : [squad.Ability] })];
        SquadSetup[] defenders = [.. BattleTests.Setups(foes).Select(setup => setup.Unit.Mana > 0 ? setup with { Mana = setup.Unit.Mana, Spells = [spell] } : setup)];
        Battle battle = new(Rules, BattleTests.Open(), attackers, defenders, new Rng(1));
        LeadByHandTests.Send(battle, [.. places.Select((place, index) => (index, place))]);
        return battle;
    }

    private static List<BattleEvent> Run(Battle battle, int milliseconds, BattleAi? captain = null)
    {
        List<BattleEvent> events = [];
        for (int time = 0; time < milliseconds; time += Battle.TickMs)
        {
            captain?.Act(battle);
            events.AddRange(battle.Step());
        }

        return events;
    }
}
