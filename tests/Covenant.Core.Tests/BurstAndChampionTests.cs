using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Tests;

/// <summary>
/// Shots that burst among those who have champions: wards, orders that raise armour, somebody who hides, and heroes who go down. The
/// rules are in docs/design/battles.md. All dice about damage and force are taken out.
/// </summary>
public class BurstAndChampionTests
{
    private static readonly GameRules Rules = BattleTests.Rules with
    {
        RollMinimum = FixedMath.Whole,
        RollMaximum = FixedMath.Whole,
        CriticalChance = 0,
        Poise = BattleTests.Rules.Poise with { Roll = 0 },
        Pricing = BattleTests.Rules.Pricing with { Burst = 20_000 },
    };

    private static readonly AbilityDef Ward = new("test:ward", "Ward", [], AbilityKind.Battle, Radius: 5000, Spared: 3000);
    private static readonly AbilityDef Lead = new("test:lead", "Lead", [], AbilityKind.Battle, Radius: 5000, Change: new SquadChange(Attack: 2000));
    private static readonly AbilityDef Stand = new("test:stand", "Stand", [], AbilityKind.Order, Radius: 5000, DurationMs: 60_000, Change: new SquadChange(Armour: 60), Worst: Stagger.Heavy);
    private static readonly AbilityDef Hide = new("test:hide", "Hide", [], AbilityKind.Order, DurationMs: 30_000, Hide: new HideDef(Clear: 0, UnhurtMs: 0, StrikesHardMs: 2000));

    /// <summary>It always hits whom it is meant for, and has pots until the end of every battle.</summary>
    private static readonly UnitDef Thrower = BattleTests.Unit("pot-thrower", 1, 1_000_000, 0, 1000, 1200) with
    {
        Ranged = new RangedDef(400, 1000, 7000, 1000, 10_000, FixedMath.Whole, 2000, Element: "test:water", Burst: new BurstDef(Radius: 1000, Share: 5000)),
    };

    private static readonly UnitDef SteelThrower = Thrower with { Id = "test:steel-thrower", Ranged = Thrower.Ranged! with { Element = null } };

    private static readonly UnitDef Champion = BattleTests.Unit("champion", 1, 1_000_000, 0, 10, 60_000) with { Role = UnitRole.Champion };
    private static readonly UnitDef Crowd = BattleTests.Unit("crowd", 6, 1_000_000, 0, 10, 60_000);

    /// <summary>A ward helps against all of it, also against what reaches those beside the victim, and captains and forecasts reckon with that.</summary>
    [Theory]
    [InlineData(false, 400, 200)]
    [InlineData(true, 280, 140)]
    public void A_ward_spares_a_part_of_a_burst(bool isWarded, int direct, int beside)
    {
        Battle battle = Start([(Thrower, null)], [(Crowd, null), (Champion, isWarded ? Ward : null)], At(12, 13), At(18, 13), At(18, 16));
        LeadByHandTests.Give(battle, 0, SquadOrder.AttackSquad(1));
        List<BattleEvent> events = Run(battle, 10_000);
        AssertDamage(events, direct, beside);
        Assert.Equal(direct * 2, battle.DamagePerSecond(battle.Figures[0]));
    }

    /// <summary>What an order does for a while: more armour helps against steel and not against an element, and nobody flies any more.</summary>
    [Theory]
    [InlineData(false, false, 400, 200)]
    [InlineData(false, true, 400, 200)]
    [InlineData(true, false, 400, 200)]
    [InlineData(true, true, 250, 125)]
    public void Standing_together_helps_against_a_burst_like_against_every_shot(bool ofSteel, bool standsTogether, int direct, int beside)
    {
        UnitDef heavy = (ofSteel ? SteelThrower : Thrower) with { Mass = 400 };
        heavy = heavy with { Ranged = heavy.Ranged! with { Force = 8000 } };
        Battle battle = Start([(heavy, null)], [(Crowd, null), (Champion, Stand)], At(12, 13), At(18, 13), At(18, 16));
        if (standsTogether)
        {
            Assert.True(battle.Give(new AbilityCall(Battle.Defender, 2, 0)));
        }

        LeadByHandTests.Give(battle, 0, SquadOrder.AttackSquad(1));
        List<BattleEvent> events = Until(battle, happened => happened is ShotBurst);
        AssertDamage(events, direct, beside);
        Assert.Equal(!standsTogether, events.Exists(happened => happened is FigureStaggered { Stagger: >= Stagger.ThrownBack }));
        Assert.Contains(events, happened => happened is FigureStaggered { Stagger: >= Stagger.Heavy });
    }

    /// <summary>Somebody who leads makes all of it stronger, once.</summary>
    [Fact]
    public void Whoever_leads_makes_a_burst_stronger()
    {
        Battle battle = Start([(Thrower, null), (Champion, Lead)], [(Crowd, null)], At(12, 13), At(12, 16), At(18, 13));
        LeadByHandTests.Give(battle, 0, SquadOrder.AttackSquad(2));
        AssertDamage(Run(battle, 10_000), 480, 240);
    }

    /// <summary>
    /// Most of them hide beside somebody whom everybody sees. A shot at that one would tell where they are, so it goes where most stand
    /// of those whom somebody sees, and captains know no more.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nobody_counts_on_whoever_hides(bool hides)
    {
        const int Lone = 1;
        const int Many = 2;
        const int Pair = 3;
        Battle battle = Start(
            [(Thrower, null)], [(Crowd with { Figures = 1 }, null), (Crowd with { Figures = 4 }, Hide), (Crowd with { Figures = 2 }, null)],
            At(12, 13), At(18, 10), At(18, 11), At(18, 16));
        if (hides)
        {
            Assert.True(battle.Give(new AbilityCall(Battle.Defender, Many, 0)));
        }

        (BattleSquad thrower, BattleSquad lone) = (battle.Squads[0], battle.Squads[Lone]);
        Assert.True(battle.ReachedBy(lone.Centre, Battle.Defender, Thrower.Ranged!.Burst!).Count >= 3);
        Assert.Equal(hides, SwingSense.Weigh(battle, thrower, lone, shoots: true, 1000) == 1000);

        LetThrow(battle);
        ShotFired[] shots = [.. Run(battle, 10_000).OfType<ShotFired>()];
        Assert.True(shots.Length > 5);
        Assert.All(shots, shot => Assert.Contains(battle.SquadOf(shot.AtFigure).Index, hides ? [Pair] : (int[])[Lone, Many]));
        Assert.Equal(hides, battle.Squads[Many].IsHidden);
    }

    [Fact]
    public void Nobody_throws_at_the_last_one_while_they_hide()
    {
        Battle battle = Start([(Thrower, null)], [(Champion, Hide)], At(12, 13), At(18, 13));
        Assert.True(battle.Give(new AbilityCall(Battle.Defender, 1, 0)));
        LetThrow(battle);
        BattleAi captain = new(Battle.Attacker);
        for (int time = 0; time < Hide.DurationMs - (2 * Battle.TickMs); time += Battle.TickMs)
        {
            captain.Act(battle);
            Assert.DoesNotContain(battle.Step(), happened => happened is ShotFired);
        }

        // As soon as somebody sees them again, the next pot flies.
        Assert.True(battle.Squads[1].IsHidden);
        Assert.Contains(Run(battle, 2000), happened => happened is ShotFired);
    }

    /// <summary>It does not ask whom the thrower sees, like a spell that reaches several. The first wound ends the hiding.</summary>
    [Fact]
    public void A_burst_finds_whoever_hides_beside_the_victim()
    {
        Battle battle = Start([(Thrower, null)], [(Crowd, null), (Champion, Hide)], At(12, 13), At(18, 13), At(18, 12));
        Assert.True(battle.Give(new AbilityCall(Battle.Defender, 2, 0)));
        LeadByHandTests.Give(battle, 0, SquadOrder.AttackSquad(1));
        int hidden = battle.Squads[2].Figures[0].Id;
        List<BattleEvent> events = Until(battle, happened => happened is FigureHit hit && hit.Figure == hidden);
        Assert.Contains(new FigureHit(hidden, 0, 200, HitKind.Burst, IsCritical: false), events);
        Assert.Contains(new SquadUncovered(2), events);
        Assert.False(battle.Squads[2].IsHidden);
    }

    /// <summary>It is known in that moment, for the one whom it was meant for as for somebody who stood beside them, and also of somebody who was hidden until then.</summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(FixedMath.Whole, false)]
    [InlineData(FixedMath.Whole, true)]
    public void A_hero_who_goes_down_from_a_burst_is_dead_or_injured_at_once(int chance, bool isBeside)
    {
        const int Hero = 2;
        GameRules rules = Rules with { Injuries = new InjuryRules { Champions = new(chance, 0, chance) } };
        Battle battle = Start([(Thrower, null)], [(Crowd, null), (Champion with { Health = 100 }, Hide)], [At(12, 13), At(18, 13), At(18, 12)], rules);
        if (isBeside)
        {
            Assert.True(battle.Give(new AbilityCall(Battle.Defender, Hero, 0)));
        }

        LeadByHandTests.Give(battle, 0, SquadOrder.AttackSquad(isBeside ? 1 : Hero));
        int figure = battle.Squads[Hero].Figures[0].Id;
        List<BattleEvent> events = Until(battle, happened => happened is FigureDied);
        BattleEvent[] expected =
        [
            .. isBeside ? (BattleEvent[])[new SquadUncovered(Hero)] : [],
            new FigureHit(figure, 0, 100, isBeside ? HitKind.Burst : HitKind.Shot, IsCritical: false), new FigureDied(figure, Hero), new SquadFell(Hero, chance > 0),
        ];
        Assert.Equal(expected, events.Where(happened => happened is SquadUncovered or FigureDied or SquadFell || (happened is FigureHit hit && hit.Figure == figure)));
        Assert.Contains(events, happened => happened is ShotBurst);
        Assert.Equal((true, chance > 0), (battle.Squads[Hero].IsDown, battle.Squads[Hero].IsInjured));

        // Whoever lies there is not hit again, and the others get what they would have got without them.
        Assert.DoesNotContain(Run(battle, 10_000), happened => happened is FigureHit hit && hit.Figure == figure);
    }

    /// <summary>With captains and champions on both sides, and with all dice. Nobody has better or worse luck because heroes can live.</summary>
    [Fact]
    public void Whole_battles_go_the_same_whoever_lives_afterwards()
    {
        UnitDef pots = BattleTests.Unit("throwers", 5, 1800, 15, 111, 1200) with { Ranged = new RangedDef(120, 2200, 4500, 4, 10_000, 5000, Element: "test:water", Burst: new BurstDef(800, 5000)) };
        UnitDef hero = Champion with { Health = 4000, Melee = new MeleeDef(300, 1250, 400) };
        int bursts = 0;
        int fallen = 0;
        for (ulong seed = 0; seed < 10; seed++)
        {
            (List<BattleEvent> dead, List<BattleEvent> injured) = (PlayOut(0, seed), PlayOut(FixedMath.Whole, seed));
            Assert.Equal(dead.Where(happened => happened is not SquadFell), injured.Where(happened => happened is not SquadFell));
            Assert.All(dead.OfType<SquadFell>(), one => Assert.False(one.IsInjured));
            Assert.All(injured.OfType<SquadFell>(), one => Assert.True(one.IsInjured));
            bursts += dead.Count(happened => happened is FigureHit { Kind: HitKind.Burst });
            fallen += dead.Count(happened => happened is SquadFell);
        }

        Assert.True(bursts > 50 && fallen > 10, $"{bursts} hits beside a victim, {fallen} squads down");

        List<BattleEvent> PlayOut(int chance, ulong seed)
        {
            InjuryChance everybody = new(chance, 0, chance);
            GameRules rules = BattleTests.Rules with { Injuries = new InjuryRules { Champions = everybody, Squads = everybody } };
            SquadSetup[] ours = Setups([(hero, Ward), (pots, null), (BattleTests.Spears, null)]);
            SquadSetup[] foes = Setups([(hero, Hide), (hero, Stand), (pots, null), (BattleTests.Spears, null)]);
            Battle battle = new(rules, new Arena(40, 26), ours, foes, new Rng(seed));
            List<BattleEvent> events = [];
            BattleAi.PlayOut(battle, events.Add);
            return events;
        }
    }

    private static BattlePoint At(int x, int y) => new(x * BattlePoint.Tile, y * BattlePoint.Tile);

    private static SquadSetup[] Setups((UnitDef Unit, AbilityDef? Ability)[] squads) =>
        [.. BattleTests.Setups([.. squads.Select(squad => squad.Unit)]).Zip(squads, (setup, squad) => squad.Ability is { } ability ? setup with { Abilities = [ability] } : setup)];

    private static Battle Start((UnitDef Unit, AbilityDef? Ability)[] ours, (UnitDef Unit, AbilityDef? Ability)[] foes, params BattlePoint[] places) => Start(ours, foes, places, Rules);

    /// <summary>Everybody stands where they shall, and nobody has thrown yet.</summary>
    private static Battle Start((UnitDef Unit, AbilityDef? Ability)[] ours, (UnitDef Unit, AbilityDef? Ability)[] foes, BattlePoint[] places, GameRules rules)
    {
        Battle battle = new(rules, BattleTests.Open(), Setups(ours), Setups(foes), new Rng(1));
        Assert.True(battle.Give(new WeaponChoice(Battle.Attacker, 0, HandToHand: true)));
        LeadByHandTests.Send(battle, [.. places.Select((place, squad) => (squad, place))]);
        foreach (BattleSquad squad in battle.Squads)
        {
            LeadByHandTests.Give(battle, squad.Index, SquadOrder.Hold);
        }

        Run(battle, 1000);
        LetThrow(battle);
        return battle;
    }

    private static void LetThrow(Battle battle) => battle.Give(new WeaponChoice(Battle.Attacker, 0, HandToHand: false));

    /// <summary>Everybody who is hit directly gets this, and everybody beside them that.</summary>
    private static void AssertDamage(List<BattleEvent> events, int direct, int beside)
    {
        Assert.Equal([direct], events.OfType<FigureHit>().Where(hit => hit.Kind == HitKind.Shot).Select(hit => hit.Damage).Distinct());
        Assert.Equal([beside], events.OfType<FigureHit>().Where(hit => hit.Kind == HitKind.Burst).Select(hit => hit.Damage).Distinct());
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

    /// <summary>All that happens in the first tick with something like that.</summary>
    private static List<BattleEvent> Until(Battle battle, Predicate<BattleEvent> isWanted)
    {
        while (true)
        {
            Assert.True(battle.Tick < 120 * Battle.TicksPerSecond && !battle.IsOver);
            List<BattleEvent> events = [.. battle.Step()];
            if (events.Exists(isWanted))
            {
                return events;
            }
        }
    }
}
