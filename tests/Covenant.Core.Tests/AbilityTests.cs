using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Tests;

/// <summary>What champions do in a battle beside fighting, as in docs/design/battles.md. The dice are taken out, so that every number can be followed.</summary>
public class AbilityTests
{
    private static readonly GameRules Rules = BattleTests.Rules with
    {
        RollMinimum = FixedMath.Whole,
        RollMaximum = FixedMath.Whole,
        CriticalChance = 0,
        Poise = BattleTests.Rules.Poise with { Roll = 0 },
    };

    private static readonly AbilityDef Stand = new(
        "test:stand", "Stand", [], AbilityKind.Order, Radius: 5000, DurationMs: 3000, Change: new SquadChange(Speed: -5000, Armour: 40), Worst: Stagger.Heavy);

    private static readonly AbilityDef Swing = new("test:swing", "Swing", [], AbilityKind.Order, DurationMs: 20_000, Sweep: new SweepDef(120, 3, 6000), Force: 20_000);
    private static readonly AbilityDef Lead = new("test:lead", "Lead", [], AbilityKind.Battle, Radius: 4000, Change: new SquadChange(Attack: 2000), WhileFightingMs: 3000);
    private static readonly AbilityDef Ward = new("test:ward", "Ward", [], AbilityKind.Battle, Radius: 5000, Spared: 3000);

    private static readonly UnitDef Champion = BattleTests.Unit("champion", 1, 50_000, 0, 1000, 1000) with { Role = UnitRole.Champion };
    private static readonly UnitDef Crowd = BattleTests.Unit("crowd", 4, 50_000, 0, 100, 1000);
    private static readonly UnitDef Shooters = BattleTests.Archers with { Health = 50_000, Ranged = BattleTests.Archers.Ranged! with { Accuracy = FixedMath.Whole } };

    /// <summary>It reaches whoever has the middle of the squad within the radius, and works at once, whatever they do.</summary>
    [Fact]
    public void Standing_together_helps_everybody_around_for_a_while()
    {
        Battle battle = Start([(Champion, Stand), (Crowd, null), (Crowd, null)], [Crowd], At(10, 13), At(13, 13), At(10, 20), At(30, 13));
        Assert.True(FixedMath.Sqrt(battle.Squads[0].Centre.SquaredDistanceTo(battle.Squads[1].Centre)) < Stand.Radius);
        Assert.True(FixedMath.Sqrt(battle.Squads[0].Centre.SquaredDistanceTo(battle.Squads[2].Centre)) > Stand.Radius);
        SquadOrder order = SquadOrder.AttackSquad(3);
        LeadByHandTests.Give(battle, 1, order);
        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, 0, 0)));

        Assert.Equal([new AbilityUsed(0, Stand, 2)], battle.Step().OfType<AbilityUsed>());
        foreach ((int squad, int armour) in ((int, int)[])[(0, 40), (1, 40), (2, 0), (3, 0)])
        {
            Assert.Equal((armour, armour > 0 ? 1000 : 2000), (battle.Squads[squad].Armour, battle.Squads[squad].Speed));
            Assert.Equal(armour > 0 ? Stagger.Heavy : Stagger.Flung, battle.Squads[squad].WorstStagger);
        }

        Assert.Equal(order, battle.Squads[1].Order);
        Run(battle, Stand.DurationMs - (2 * Battle.TickMs));
        Assert.Equal(40, battle.Squads[1].Armour);
        Run(battle, 2 * Battle.TickMs);
        Assert.All(battle.Squads, squad => Assert.Equal((0, 2000, Stagger.Flung), (squad.Armour, squad.Speed, squad.WorstStagger)));
    }

    /// <summary>Whoever goes away takes it along, and whoever comes too late gets nothing.</summary>
    [Fact]
    public void It_belongs_to_those_who_were_there()
    {
        Battle battle = Start([(Champion, Stand with { DurationMs = 60_000 }), (Crowd, null), (Crowd, null)], [Crowd], At(10, 13), At(13, 13), At(10, 20), At(35, 13));
        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, 0, 0)));
        LeadByHandTests.Give(battle, 1, SquadOrder.MoveTo(At(22, 13)));
        LeadByHandTests.Give(battle, 2, SquadOrder.MoveTo(At(11, 13)));
        Run(battle, 15_000);
        Assert.Equal((40, 0), (battle.Squads[1].Armour, battle.Squads[2].Armour));
    }

    /// <summary>They would be too slow to get away. Whoever retreats already does not listen, and a champion who does so can still call to the others.</summary>
    [Fact]
    public void Whoever_retreats_does_not_stand_together_any_more()
    {
        AbilityDef stand = Stand with { DurationMs = 60_000 };
        Battle battle = Start([(Champion, stand), (Champion, stand), (Crowd, null), (Crowd, null)], [Crowd], At(10, 13), At(10, 15), At(12, 12), At(12, 14), At(35, 13));
        LeadByHandTests.Give(battle, 3, SquadOrder.Retreat);
        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, 0, 0)));
        Assert.Equal([40, 40, 40, 0], battle.Squads.Take(4).Select(squad => squad.Armour));

        LeadByHandTests.Give(battle, 0, SquadOrder.Retreat);
        LeadByHandTests.Give(battle, 2, SquadOrder.Retreat);
        Assert.Equal([(0, 2000), (40, 1000), (0, 2000), (0, 2000)], battle.Squads.Take(4).Select(squad => (squad.Armour, squad.Speed)));

        LeadByHandTests.Give(battle, 1, SquadOrder.Retreat);
        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, 1, 0)));
        Assert.All(battle.Squads, squad => Assert.Empty(squad.Voices));
    }

    [Fact]
    public void An_ability_is_there_once_in_a_battle()
    {
        Battle battle = Start([(Champion, Stand)], [Crowd], At(10, 13), At(30, 13));
        Assert.False(battle.Give(new AbilityCall(Battle.Defender, 0, 0)));
        Assert.False(battle.Give(new AbilityCall(Battle.Attacker, 0, 1)));
        Assert.False(battle.Give(new AbilityCall(Battle.Attacker, 0, -1)));
        Assert.False(battle.Give(new AbilityCall(Battle.Defender, 1, 0)));
        Assert.Equal(AbilityHurdle.None, battle.HurdleFor(battle.Squads[0], 0));
        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, 0, 0)));
        Assert.False(battle.Give(new AbilityCall(Battle.Attacker, 0, 0)));
        Run(battle, 10_000);
        Assert.True(battle.Squads[0].IsUsed(0));
        Assert.Equal(AbilityHurdle.Used, battle.HurdleFor(battle.Squads[0], 0));
        Assert.False(battle.Give(new AbilityCall(Battle.Attacker, 0, 0)));
    }

    [Fact]
    public void Two_champions_do_not_add_up_but_the_second_one_makes_it_last_longer()
    {
        Battle battle = Start([(Champion, Stand), (Champion, Stand), (Crowd, null)], [Crowd], At(10, 11), At(10, 15), At(12, 13), At(30, 13));
        battle.Give(new AbilityCall(Battle.Attacker, 0, 0));
        Run(battle, 2000);
        battle.Give(new AbilityCall(Battle.Attacker, 1, 0));
        Run(battle, 2000);
        Assert.Equal(40, battle.Squads[2].Armour);
        Assert.Single(battle.Squads[2].Voices);
        Run(battle, 1000 + Battle.TickMs);
        Assert.Equal(0, battle.Squads[2].Armour);
    }

    /// <summary>A giant throws whoever it hits, but not those who stand together.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nobody_who_stands_together_is_thrown(bool standsTogether)
    {
        UnitDef giant = BattleTests.Unit("giant", 1, 1_000_000, 0, 1000, 2000) with { Mass = 700, Radius = 800, Melee = new MeleeDef(1000, 2000, 900, 10_000) };
        Battle battle = Start([(Champion, Stand with { DurationMs = 60_000 })], [giant], At(14, 13), At(18, 13));
        if (standsTogether)
        {
            Assert.True(battle.Give(new AbilityCall(Battle.Attacker, 0, 0)));
        }

        Stagger[] staggers = [.. Run(battle, 20_000).OfType<FigureStaggered>().Where(stagger => stagger.Figure == 0).Select(stagger => stagger.Stagger)];
        Assert.NotEmpty(staggers);
        Assert.Equal(standsTogether, staggers.Max() < Stagger.ThrownBack);
    }

    /// <summary>Whoever lies on the ground does not lead anybody.</summary>
    [Fact]
    public void Nobody_uses_an_ability_on_the_ground()
    {
        UnitDef giant = BattleTests.Unit("giant", 1, 1_000_000, 0, 1000, 2000) with { Mass = 900, Radius = 800, Melee = new MeleeDef(1000, 2000, 900, 10_000) };
        Battle battle = Start([(Champion, Stand)], [giant], At(14, 13), At(18, 13));
        while (!battle.Step().OfType<FigureStaggered>().Any(stagger => stagger is { Figure: 0, Stagger: >= Stagger.KnockedDown }))
        {
            Assert.True(battle.Tick < 60 * Battle.TicksPerSecond);
        }

        Assert.Equal(AbilityHurdle.Down, battle.HurdleFor(battle.Squads[0], 0));
        Assert.False(battle.Give(new AbilityCall(Battle.Attacker, 0, 0)));
        while (battle.Figures[0].IsInterrupted || battle.Figures[0].Thrown != default)
        {
            Assert.True(battle.Tick < 120 * Battle.TicksPerSecond);
            battle.Step();
        }

        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, 0, 0)));
    }

    /// <summary>Three at most, the others for their share, and with twice the force. Before and afterwards it is one, as for everybody.</summary>
    [Fact]
    public void Heavy_blows_hit_those_beside_the_victim()
    {
        UnitDef[] around = [Crowd with { Figures = 6, Melee = new MeleeDef(5, 1000, 700) }];
        Battle battle = Start([(Champion, Swing)], around, At(14, 13), At(17, 13));
        LeadByHandTests.Give(battle, 0, SquadOrder.Hold);
        LeadByHandTests.Give(battle, 1, SquadOrder.AttackSquad(0));
        Run(battle, 6000);
        Assert.All(Blows(battle, 5000), hits => Assert.Equal([1000], hits));

        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, 0, 0)));
        List<int[]> swings = Blows(battle, 15_000);
        Assert.NotEmpty(swings);
        Assert.All(swings, hits => Assert.Equal(hits.Select((_, place) => place == 0 ? 1000 : 600), hits));
        Assert.Equal(3, swings.Max(hits => hits.Length));

        Run(battle, 6000);
        Assert.All(Blows(battle, 5000), hits => Assert.Equal([1000], hits));
    }

    /// <summary>
    /// What a better weapon adds counts in a heavy blow as in every other one: once, also for those beside the victim, and together with
    /// what helps every kind of attack. The bows and arrows of a champion change nothing about it.
    /// </summary>
    [Fact]
    public void Better_weapons_count_once_in_heavy_blows()
    {
        AbilityDef twice = Swing with { Change = new SquadChange(Attack: 10_000) };
        SquadSetup champion = Setups([(Champion, twice)])[0] with { Changes = [new SquadChange(Blows: 4500), new SquadChange(Attack: 1000), new SquadChange(Shots: 4500, Aim: 1000, Supply: 5000)] };
        Battle battle = new(Rules, BattleTests.Open(), [champion], BattleTests.Setups([Crowd with { Figures = 6, Health = 100_000, Melee = new MeleeDef(5, 1000, 700) }]), new Rng(1));
        LeadByHandTests.Send(battle, (0, At(14, 13)), (1, At(17, 13)));
        LeadByHandTests.Give(battle, 0, SquadOrder.Hold);
        LeadByHandTests.Give(battle, 1, SquadOrder.AttackSquad(0));
        Run(battle, 6000);
        Assert.All(Blows(battle, 5000), hits => Assert.Equal([1550], hits));

        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, 0, 0)));
        List<int[]> swings = Blows(battle, 15_000);
        Assert.Equal(3, swings.Max(hits => hits.Length));
        Assert.All(swings, hits => Assert.Equal(hits.Select((_, place) => place == 0 ? 2550 : 1530), hits));
    }

    /// <summary>What the first of them gets beyond a kill goes on to the next one of the squad, as with every blow. That of the others is lost.</summary>
    [Fact]
    public void Only_the_blow_itself_carries_over()
    {
        UnitDef weak = Crowd with { Figures = 12, Health = 700, Melee = new MeleeDef(5, 1000, 700) };
        Battle battle = Start([(Champion with { Melee = Champion.Melee with { Attack = 2000 } }, Swing)], [weak], At(14, 13), At(17, 13));
        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, 0, 0)));
        while (true)
        {
            FigureHit[] hits = [.. battle.Step().OfType<FigureHit>().Where(hit => hit.ByFigure == 0)];
            if (hits.Length == 0)
            {
                Assert.True(battle.Tick < 60 * Battle.TicksPerSecond);
                continue;
            }

            // 2000 of the blow itself fell two and hurt a third one, and 1200 beside it fell only the one whom they hit.
            Assert.Equal([700, 700, 600], hits.Take(3).Select(hit => hit.Damage));
            Assert.All(hits.Skip(3), hit => Assert.InRange(hit.Damage, 100, 700));
            Assert.InRange(hits.Length, 4, 5);
            break;
        }
    }

    [Fact]
    public void Heavy_blows_have_more_force()
    {
        // 80 kilograms with 60% of their mass behind a blow, against 80 with the poise of somebody healthy.
        UnitDef[] foes = [Crowd with { Health = 1000, Figures = 1, Melee = new MeleeDef(5, 1000, 400) }];
        UnitDef champion = Champion with { Melee = Champion.Melee with { Attack = 10, Force = 5000 } };
        Assert.True(WorstOf(uses: true) > WorstOf(uses: false));

        Stagger WorstOf(bool uses)
        {
            Battle battle = Start([(champion, Swing)], foes, At(14, 13), At(16, 13));
            Assert.Equal(uses, uses && battle.Give(new AbilityCall(Battle.Attacker, 0, 0)));
            return Run(battle, 15_000).OfType<FigureStaggered>().Where(stagger => stagger.ByFigure == 0).Select(stagger => stagger.Stagger).DefaultIfEmpty().Max();
        }
    }

    /// <summary>It helps the others and not the champion, as long as he fights and a while after that, and not twice with two of them.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_champion_leads_from_the_front(int champions)
    {
        (UnitDef, AbilityDef?)[] ours = [.. Enumerable.Repeat((Champion, (AbilityDef?)Lead), champions), (Crowd, null), (Crowd, null)];
        BattlePoint[] places = champions == 1 ? [At(14, 13), At(15, 11), At(5, 13), At(19, 13)] : [At(14, 11), At(14, 15), At(15, 13), At(5, 13), At(19, 13)];
        Battle battle = Start(ours, [Crowd], places);
        BattleSquad beside = battle.Squads[champions];
        BattleSquad away = battle.Squads[champions + 1];
        LeadByHandTests.Give(battle, beside.Index, SquadOrder.Hold);
        LeadByHandTests.Give(battle, away.Index, SquadOrder.Hold);

        // Nothing while he only waits.
        battle.Step();
        Assert.Equal((100, 0), (beside.MeleeAttack, beside.Auras.Count));

        for (int champion = 0; champion < champions; champion++)
        {
            LeadByHandTests.Give(battle, champion, SquadOrder.AttackSquad(champions + 2));
        }

        LeadByHandTests.Give(battle, champions + 2, SquadOrder.AttackSquad(0));
        while (beside.Auras.Count == 0 || battle.Squads[0].Auras.Count < champions - 1)
        {
            Assert.True(battle.Tick < 60 * Battle.TicksPerSecond && !battle.IsOver);
            battle.Step();
        }

        Assert.Equal((120, 100), (beside.MeleeAttack, away.MeleeAttack));
        Assert.Equal(champions == 1 ? 1000 : 1200, battle.Squads[0].MeleeAttack);
        Assert.Single(beside.Auras);
    }

    /// <summary>What he adds comes on top of what better weapons and arrows add, and both count once: 45% and 20% are 65% more, not 74%.</summary>
    [Fact]
    public void Whoever_fights_beside_him_has_better_weapons_as_well()
    {
        List<SquadSetup> ours = Setups([(Champion, Lead), (Shooters, null)]);
        ours[1] = ours[1] with { Changes = [new SquadChange(Blows: 4500), new SquadChange(Shots: 3000)] };
        Battle battle = new(Rules, BattleTests.Open(), ours, BattleTests.Setups([Crowd]), new Rng(1));
        LeadByHandTests.Send(battle, (0, At(14, 13)), (1, At(14, 11)), (2, At(17, 13)));
        LeadByHandTests.Give(battle, 1, SquadOrder.Hold);
        LeadByHandTests.Give(battle, 0, SquadOrder.AttackSquad(2));
        LeadByHandTests.Give(battle, 2, SquadOrder.Hold);
        BattleSquad beside = battle.Squads[1];
        Assert.Equal((87, 195), (beside.MeleeAttack, beside.RangedAttack));
        while (beside.Auras.Count == 0)
        {
            Assert.True(battle.Tick < 60 * Battle.TicksPerSecond);
            battle.Step();
        }

        Assert.Equal((99, 225), (beside.MeleeAttack, beside.RangedAttack));
    }

    [Fact]
    public void It_ends_soon_after_the_fight_and_at_once_when_the_champion_falls()
    {
        Battle battle = Start([(Champion, Lead), (Crowd, null)], [Crowd], At(14, 13), At(14, 11), At(17, 13));
        LeadByHandTests.Give(battle, 1, SquadOrder.Hold);
        LeadByHandTests.Give(battle, 0, SquadOrder.AttackSquad(2));
        LeadByHandTests.Give(battle, 2, SquadOrder.Hold);
        while (battle.Squads[1].Auras.Count == 0)
        {
            Assert.True(battle.Tick < 60 * Battle.TicksPerSecond);
            battle.Step();
        }

        // He goes only a few steps, so that the others stay close to him, and waits there.
        int start = battle.Tick;
        LeadByHandTests.Give(battle, 0, SquadOrder.MoveTo(At(14, 13)));
        while (battle.Squads[1].Auras.Count > 0)
        {
            Assert.True(battle.Tick < start + (20 * Battle.TicksPerSecond));
            if (battle.Squads[0].Order.Kind == OrderKind.Guard)
            {
                LeadByHandTests.Give(battle, 0, SquadOrder.Hold);
            }

            battle.Step();
        }

        Assert.InRange((battle.Tick - start) * Battle.TickMs, Lead.WhileFightingMs, Lead.WhileFightingMs + 500);
    }

    /// <summary>It comes after everything else that spares somebody damage, and blows are as hard as ever.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void A_ward_spares_a_part_of_shots_and_spells(int mages)
    {
        (UnitDef, AbilityDef?)[] ours = [(Crowd, null), .. Enumerable.Repeat((Champion, (AbilityDef?)Ward), mages)];
        Battle battle = Start(ours, [Shooters], [At(14, 13), .. Enumerable.Range(0, mages).Select(mage => At(11, 11 + (4 * mage))), At(20, 13)]);
        for (int squad = 0; squad <= mages; squad++)
        {
            LeadByHandTests.Give(battle, squad, SquadOrder.Hold);
        }

        List<BattleEvent> events = Run(battle, 20_000);
        int[] shots = [.. events.OfType<FigureHit>().Where(hit => hit.Kind == HitKind.Shot && battle.SquadOf(hit.Figure).Index == 0).Select(hit => hit.Damage).Distinct()];
        Assert.Equal([mages == 0 ? 150 : 105], shots);
    }

    [Fact]
    public void A_ward_helps_the_mage_as_well_and_ends_with_them()
    {
        UnitDef mage = Champion with { Health = 1000 };
        Battle battle = Start([(mage, Ward), (Crowd, null)], [Shooters], At(14, 13), At(12, 13), At(20, 13));
        LeadByHandTests.Give(battle, 0, SquadOrder.Hold);
        LeadByHandTests.Give(battle, 1, SquadOrder.Hold);
        battle.Step();
        Assert.Equal((3000, 3000, 0), (battle.Squads[0].Spared, battle.Squads[1].Spared, battle.Squads[2].Spared));
        LeadByHandTests.Give(battle, 2, SquadOrder.AttackSquad(0));
        while (battle.Squads[0].IsActive)
        {
            Assert.True(battle.Tick < 60 * Battle.TicksPerSecond);
            battle.Step();
        }

        battle.Step();
        Assert.Equal(0, battle.Squads[1].Spared);
    }

    /// <summary>Two who have the same ability do not add up, whoever of them does more with it, and the better one counts.</summary>
    [Theory]
    [InlineData(0, 0, 3000)]
    [InlineData(2500, 0, 3750)]
    [InlineData(0, 2500, 3750)]
    [InlineData(2500, 2500, 3750)]
    public void The_better_of_two_wards_counts(int first, int second, int spared)
    {
        Battle battle = Start([(Champion, Ward.BetterBy(first)), (Champion, Ward.BetterBy(second)), (Crowd, null)], [Shooters], At(10, 13), At(12, 13), At(11, 11), At(35, 13));
        battle.Step();
        Assert.All(battle.Squads.Take(3), squad => Assert.Equal((spared, 1), (squad.Spared, squad.Auras.Count)));
    }

    /// <summary>The same for what somebody uses: the best of it counts, for as long as the last one says.</summary>
    [Theory]
    [InlineData(0, 0, 40)]
    [InlineData(2500, 0, 50)]
    [InlineData(0, 2500, 50)]
    public void The_better_of_two_who_stand_together_counts(int first, int second, int armour)
    {
        Battle battle = Start([(Champion, Stand.BetterBy(first)), (Champion, Stand.BetterBy(second)), (Crowd, null)], [Crowd], At(10, 13), At(12, 13), At(11, 11), At(35, 13));
        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, 0, 0)));
        Assert.True(battle.Give(new AbilityCall(Battle.Attacker, 1, 0)));
        battle.Step();
        Assert.All(battle.Squads.Take(3), squad => Assert.Equal((armour, 1000, 1), (squad.Armour, squad.Speed, squad.Voices.Count)));
    }

    /// <summary>Whoever does as much as everybody else has the same number as ever, so battles from before there were paths go on.</summary>
    [Fact]
    public void Only_who_does_more_changes_the_number_of_a_battle()
    {
        Assert.Equal(Number(Ward), Number(Ward.BetterBy(0)));
        Assert.NotEqual(Number(Ward), Number(Ward.BetterBy(2500)));
        Assert.Equal(Used(Stand), Used(Stand.BetterBy(0)));
        Assert.NotEqual(Used(Stand), Used(Stand.BetterBy(2500)));

        static ulong Number(AbilityDef ability) => new Encounter(Rules, BattleTests.Open(), Setups([(Champion, ability)]), Setups([(Crowd, null)]), 1).Hash();

        static ulong Used(AbilityDef ability)
        {
            Battle battle = Start([(Champion, ability)], [Crowd], At(10, 13), At(30, 13));
            Assert.True(battle.Give(new AbilityCall(Battle.Attacker, 0, 0)));
            return battle.Hash();
        }
    }

    /// <summary>Whoever lies there injured leads and wards nobody, just like the dead.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(FixedMath.Whole)]
    public void What_a_champion_does_for_the_others_ends_when_they_go_down(int chance)
    {
        UnitDef weak = Champion with { Health = 1500 };
        SquadSetup[] ours = [.. BattleTests.Setups([weak, Crowd])];
        ours[0] = ours[0] with { Abilities = [Lead, Ward] };
        Battle battle = new(Rules with { Injuries = new InjuryRules { Champions = new(chance, 0, chance) } }, BattleTests.Open(), ours, BattleTests.Setups([Crowd]), new Rng(1));
        LeadByHandTests.Send(battle, (0, At(14, 13)), (1, At(14, 11)), (2, At(17, 13)));
        LeadByHandTests.Give(battle, 1, SquadOrder.Hold);
        LeadByHandTests.Give(battle, 0, SquadOrder.AttackSquad(2));
        LeadByHandTests.Give(battle, 2, SquadOrder.AttackSquad(0));
        (int Attack, int Spared) before = default;
        while (battle.Squads[0].IsActive)
        {
            Assert.True(battle.Tick < 60 * Battle.TicksPerSecond);
            before = (battle.Squads[1].MeleeAttack, battle.Squads[1].Spared);
            battle.Step();
        }

        Assert.Equal((120, Ward.Spared, chance > 0), (before.Attack, before.Spared, battle.Squads[0].IsInjured));
        battle.Step();
        Assert.Equal((100, 0, 0), (battle.Squads[1].MeleeAttack, battle.Squads[1].Spared, battle.Squads[1].Auras.Count));
    }

    /// <summary>Nobody has better or worse luck because somebody is warded.</summary>
    [Fact]
    public void A_ward_does_not_change_the_dice()
    {
        ulong[] dice = [.. new AbilityDef?[] { null, Ward with { Spared = 1 } }.Select(ability =>
        {
            Rng rng = new(5);
            Battle battle = new(BattleTests.Rules, BattleTests.Open(), Setups([(Champion, ability), (Crowd, null)]), Setups([(BattleTests.Archers with { Health = 50_000 }, null)]), rng);
            for (int tick = 0; tick < 1000; tick++)
            {
                battle.Step();
            }

            return rng.Save().State;
        })];
        Assert.Equal(dice[0], dice[1]);
    }

    /// <summary>Whatever decides the rest of a battle belongs to its number.</summary>
    [Fact]
    public void What_somebody_has_used_changes_the_number_of_a_battle()
    {
        Assert.Equal(NumberOf(uses: 0), NumberOf(uses: 0));
        Assert.Equal(NumberOf(uses: 1), NumberOf(uses: 1));
        Assert.Equal(3, new[] { NumberOf(uses: 0), NumberOf(uses: 1), NumberOf(uses: 2) }.Distinct().Count());

        ulong NumberOf(int uses)
        {
            Battle battle = Start([(Champion, Stand), (Champion, Stand with { Id = "test:other" })], [Crowd], At(10, 11), At(10, 15), At(30, 13));
            for (int use = 0; use < uses; use++)
            {
                Assert.True(battle.Give(new AbilityCall(Battle.Attacker, use, 0)));
            }

            return battle.Hash();
        }
    }

    private static BattlePoint At(int x, int y) => new(x * BattlePoint.Tile, y * BattlePoint.Tile);

    /// <summary>All blows of the first figure: what each of them did to everybody whom it hit, the one that it aimed at first.</summary>
    private static List<int[]> Blows(Battle battle, int milliseconds)
    {
        List<int[]> blows = [];
        for (int time = 0; time < milliseconds; time += Battle.TickMs)
        {
            int[] hits = [.. battle.Step().OfType<FigureHit>().Where(hit => hit is { ByFigure: 0, Kind: HitKind.Blow }).Select(hit => hit.Damage)];
            if (hits.Length > 0)
            {
                blows.Add(hits);
            }
        }

        return blows;
    }

    private static List<SquadSetup> Setups(IReadOnlyList<(UnitDef Unit, AbilityDef? Ability)> squads) =>
        [.. BattleTests.Setups([.. squads.Select(squad => squad.Unit)]).Zip(squads, (setup, squad) => setup with { Abilities = squad.Ability is null ? null : [squad.Ability] })];

    private static Battle Start((UnitDef Unit, AbilityDef? Ability)[] ours, UnitDef[] theirs, params BattlePoint[] places)
    {
        Battle battle = new(Rules, BattleTests.Open(), Setups(ours), BattleTests.Setups(theirs), new Rng(1));
        LeadByHandTests.Send(battle, [.. places.Select((place, index) => (index, place))]);
        return battle;
    }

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
