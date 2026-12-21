using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Tests;

/// <summary>
/// Force and poise, with the four tests that docs/design/battles.md asks for. They count the attacks that are completed and
/// the time in which someone cannot act, not only the damage. Most of the fighters here are hard to kill, so that every
/// fight lasts as long as the test watches it.
/// </summary>
public class PoiseTests
{
    private const int VeteranLevel = 5;

    /// <summary>A veteran dwarf: of human size, but tough, well armoured and good at parrying.</summary>
    private static readonly UnitDef Veteran = BattleTests.Unit("veteran", 1, 3000, 50, 300, 1250) with
    {
        Role = UnitRole.Champion,
        Mass = 90,
        Avoidance = 3000,
    };

    private static readonly UnitDef Goblins = BattleTests.Unit("goblins", 5, 20_000, 0, 10, 1000) with { Mass = 40, Radius = 300 };

    /// <summary>Only for these tests. Its fist hurts little, but it weighs more than a whole dwarf.</summary>
    private static readonly UnitDef Giant = BattleTests.Unit("giant", 1, 30_000, 50, 200, 2000) with
    {
        Mass = 1200,
        Radius = 900,
        Melee = new MeleeDef(200, 2000, 600),
    };

    /// <summary>
    /// A tough dwarf shrugs off the blows of goblins. It parries many of them, but none of them is dangerous, so it never shows a
    /// parry, is never interrupted, and attacks as often as it can, however well it parries.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(3000)]
    [InlineData(6000)]
    public void A_veteran_among_five_goblins_attacks_as_often_as_it_can(int avoidance)
    {
        UnitDef veteran = Veteran with { Avoidance = avoidance };
        Battle battle = Start(BattleTests.Rules, Setup(veteran, VeteranLevel), Setup(Goblins), seed: 1, attackerHolds: true);
        Tally tally = Play(battle, 60, [0])[0];

        Assert.Equal(0, tally.HaltedMs);
        Assert.Empty(tally.Staggers);
        Assert.Equal(0, tally.Seen);
        Assert.Equal(avoidance > 0, tally.Avoided > 0);
        Assert.True(tally.Attacks > 30, $"{tally.Attacks} attacks");
        Assert.InRange(tally.Attacks, tally.Possible(veteran.Melee.IntervalMs) - 1, tally.Possible(veteran.Melee.IntervalMs));
        Assert.Fail($"REPORT veteran avoidance {avoidance}: attacks {tally.Attacks} of {tally.Possible(veteran.Melee.IntervalMs)}, halted {tally.HaltedMs} of {tally.ActiveMs} ms, avoided {tally.Avoided}, seen {tally.Seen}, landed {tally.Landed}");
    }

    /// <summary>Two who are just as massive, tough and well defended rarely stagger each other, and never enough to interrupt.</summary>
    [Fact]
    public void Two_tough_equals_in_a_duel_rarely_stagger_each_other()
    {
        UnitDef equal = BattleTests.Unit("equal", 1, 2700, 60, 260, 1450) with { Mass = 100, Avoidance = 2000 };
        int landed = 0;
        List<Stagger> staggers = [];
        for (int seed = 1; seed <= 10; seed++)
        {
            Battle battle = Start(BattleTests.Rules, Setup(equal), Setup(equal), seed);
            foreach (Tally duelist in Play(battle, 120, [0, 1]))
            {
                Assert.Equal(0, duelist.HaltedMs);
                Assert.Equal(0, duelist.Seen);
                Assert.InRange(duelist.Attacks, duelist.Possible(equal.Melee.IntervalMs) - 1, duelist.Possible(equal.Melee.IntervalMs));
                landed += duelist.Landed;
                staggers.AddRange(duelist.Staggers);
            }
        }

        Assert.All(staggers, stagger => Assert.Equal(Stagger.Light, stagger));
        Assert.InRange(staggers.Count, 1, landed * 15 / 100);
        Assert.Fail($"REPORT equals: landed {landed}, light {staggers.Count}");
    }

    /// <summary>
    /// A war hammer staggers more than a dagger that does as much damage per second. The hammer interrupts, so that the dagger
    /// completes fewer attacks, while the dagger does not even make the one with the hammer flinch.
    /// </summary>
    [Fact]
    public void A_war_hammer_staggers_more_than_a_dagger_that_does_as_much_damage()
    {
        UnitDef hammer = BattleTests.Unit("hammer", 1, 3000, 0, 400, 2000) with { Mass = 85, Melee = new MeleeDef(400, 2000, 400, 10_000) };
        UnitDef dagger = BattleTests.Unit("dagger", 1, 3000, 0, 100, 500) with { Mass = 85, Melee = new MeleeDef(100, 500, 400, 2000) };
        Assert.Equal(hammer.Melee.Attack * dagger.Melee.IntervalMs, dagger.Melee.Attack * hammer.Melee.IntervalMs);
        (int blows, int heavy, int haltedMs, int activeMs, int attacks, int possible) = (0, 0, 0, 0, 0, 0);
        for (int seed = 1; seed <= 10; seed++)
        {
            Tally[] duel = Play(Start(BattleTests.Rules, Setup(hammer), Setup(dagger), seed), 120, [0, 1]);
            Assert.Equal(0, duel[0].HaltedMs);
            Assert.Empty(duel[0].Staggers);
            Assert.InRange(duel[0].Attacks, duel[0].Possible(hammer.Melee.IntervalMs) - 1, duel[0].Possible(hammer.Melee.IntervalMs));

            blows += duel[1].Landed;
            heavy += duel[1].Staggers.Count(stagger => stagger == Stagger.Heavy);
            haltedMs += duel[1].HaltedMs;
            activeMs += duel[1].ActiveMs;
            attacks += duel[1].Attacks;
            possible += duel[1].Possible(dagger.Melee.IntervalMs);
        }

        Assert.InRange(heavy, blows / 2, blows);
        Assert.InRange(haltedMs * 100 / activeMs, 10, 35);
        Assert.InRange(attacks * 100 / possible, 60, 90);
        Assert.Fail($"REPORT hammer: blows {blows}, heavy {heavy}, dagger halted {haltedMs} of {activeMs} ms, dagger attacks {attacks} of {possible}");
    }

    /// <summary>
    /// The same dwarf flies from the fist of a giant. Every blow that lands throws it through the air, or back while it is
    /// still unsteady, however weak the blow. It cannot act for a good part of the fight, and its own blows do nothing.
    /// </summary>
    [Fact]
    public void A_veteran_dwarf_flies_from_the_fist_of_a_giant()
    {
        (int haltedMs, int activeMs, int attacks, int possible) = (0, 0, 0, 0);
        for (int seed = 1; seed <= 5; seed++)
        {
            Tally[] fight = Play(Start(BattleTests.Rules, Setup(Veteran, VeteranLevel), Setup(Giant), seed), 40, [0, 1]);
            Tally dwarf = fight[0];
            Assert.Equal(0, fight[1].HaltedMs);
            Assert.Empty(fight[1].Staggers);

            Assert.Equal(dwarf.Landed, dwarf.Staggers.Count);
            Assert.All(dwarf.Staggers, stagger => Assert.True(stagger >= Stagger.ThrownBack, $"{stagger}"));
            Assert.Contains(Stagger.Flung, dwarf.Staggers);
            haltedMs += dwarf.HaltedMs;
            activeMs += dwarf.ActiveMs;
            attacks += dwarf.Attacks;
            possible += dwarf.Possible(Veteran.Melee.IntervalMs);
        }

        Assert.InRange(haltedMs * 100 / activeMs, 20, 60);
        Assert.InRange(attacks * 100 / possible, 20, 75);
        Assert.Fail($"REPORT giant: dwarf halted {haltedMs} of {activeMs} ms, dwarf attacks {attacks} of {possible}");
    }

    /// <summary>Whoever is immune to something is spared it. This dragon staggers heavily at worst, even from the fist of a giant.</summary>
    [Fact]
    public void Nobody_suffers_more_than_they_can()
    {
        UnitDef dragon = BattleTests.Unit("dragon", 1, 30_000, 50, 100, 2000) with { Mass = 300, Radius = 800, WorstStagger = Stagger.Heavy };
        Tally capped = Play(Start(BattleTests.Rules, Setup(dragon), Setup(Giant), seed: 1, attackerHolds: true), 30, [0])[0];
        Assert.Contains(Stagger.Heavy, capped.Staggers);
        Assert.All(capped.Staggers, stagger => Assert.True(stagger <= Stagger.Heavy, $"{stagger}"));
        Assert.False(capped.WasDown);

        Tally free = Play(Start(BattleTests.Rules, Setup(dragon with { WorstStagger = Stagger.Flung }), Setup(Giant), seed: 1, attackerHolds: true), 30, [0])[0];
        Assert.Contains(free.Staggers, stagger => stagger >= Stagger.KnockedDown);
        Assert.True(free.WasDown);
        Assert.Fail($"REPORT dragon: capped {string.Join(",", capped.Staggers)}; free {string.Join(",", free.Staggers)}");
    }

    /// <summary>
    /// Six attackers who could each interrupt a figure cannot keep it from acting. After an interruption it resists ordinary ones
    /// for a while, and after several of them its next attack goes through. That is no protection from damage.
    /// </summary>
    [Fact]
    public void Interruptions_cannot_keep_anybody_from_acting_for_good()
    {
        UnitDef victim = BattleTests.Unit("victim", 1, 100_000, 0, 10, 1250) with { Mass = 80 };
        UnitDef bruisers = BattleTests.Unit("bruisers", 6, 5000, 0, 10, 500) with { Mass = 85, Melee = new MeleeDef(10, 500, 400, 12_000) };
        PoiseRules poise = BattleTests.Rules.Poise;

        Tally guarded = Surround(BattleTests.Rules);
        int heavy = guarded.Staggers.Count(stagger => stagger == Stagger.Heavy);
        Assert.InRange(heavy, 5, (guarded.ActiveMs / (poise.ReelMs + poise.ComposureMs)) + 1);
        Assert.InRange(guarded.HaltedMs * 100 / guarded.ActiveMs, 10, 30);
        Assert.InRange(guarded.Attacks * 100 / guarded.Possible(victim.Melee.IntervalMs), 60, 100);
        Assert.True(guarded.Landed > 3 * heavy, $"{guarded.Landed} blows, {heavy} heavy staggers");

        // Without the time in which it resists, only the count protects it: every fourth ordinary interruption is spared.
        Tally counted = Surround(BattleTests.Rules with { Poise = poise with { ComposureMs = 0 } });
        Assert.InRange(counted.Attacks * 100 / counted.Possible(victim.Melee.IntervalMs), 30, 100);
        Assert.InRange(counted.LongestGapMs, victim.Melee.IntervalMs, victim.Melee.IntervalMs + (poise.Interruptions * poise.ReelMs) + 500);

        // Without either, the same attackers hold it up most of the time.
        Tally helpless = Surround(BattleTests.Rules with { Poise = poise with { ComposureMs = 0, Interruptions = 1_000_000 } });
        Assert.True(helpless.HaltedMs * 100 / helpless.ActiveMs > 80, $"{helpless.HaltedMs} of {helpless.ActiveMs} ms");
        Assert.Fail($"REPORT stun: guarded heavy {heavy}, halted {guarded.HaltedMs} of {guarded.ActiveMs}, attacks {guarded.Attacks} of {guarded.Possible(victim.Melee.IntervalMs)}, landed {guarded.Landed}; counted attacks {counted.Attacks} of {counted.Possible(victim.Melee.IntervalMs)}, longest {counted.LongestGapMs}, halted {counted.HaltedMs} of {counted.ActiveMs}; helpless halted {helpless.HaltedMs} of {helpless.ActiveMs}, attacks {helpless.Attacks}");

        Tally Surround(GameRules rules) => Play(Start(rules, Setup(victim), Setup(bruisers), seed: 1, attackerHolds: true), 40, [0])[0];
    }

    /// <summary>
    /// Only a dangerous attack that is narrowly avoided makes the defender parry where it can be seen, and that interrupts it.
    /// Attacks that are easily avoided, and trifles, show nothing.
    /// </summary>
    [Fact]
    public void Only_a_dangerous_attack_that_is_narrowly_avoided_makes_a_parry_that_can_be_seen()
    {
        UnitDef fencer = BattleTests.Unit("fencer", 1, 50_000, 0, 10, 1250) with { Mass = 80, Avoidance = 5000 };
        UnitDef hammer = BattleTests.Unit("hammer", 1, 5000, 0, 10, 2000) with { Mass = 100, Melee = new MeleeDef(10, 2000, 400, 10_000) };
        UnitDef dagger = BattleTests.Unit("dagger", 1, 5000, 0, 10, 500) with { Mass = 85, Melee = new MeleeDef(10, 500, 400, 2000) };
        (int avoided, int seen, int interrupted) = (0, 0, 0);
        for (int seed = 1; seed <= 10; seed++)
        {
            Tally dangerous = Play(Start(BattleTests.Rules, Setup(fencer), Setup(hammer), seed, attackerHolds: true), 60, [0])[0];
            avoided += dangerous.Avoided;
            seen += dangerous.Seen;
            interrupted += dangerous.SeenAndInterrupted;

            Tally trifles = Play(Start(BattleTests.Rules, Setup(fencer), Setup(dagger), seed, attackerHolds: true), 60, [0])[0];
            Assert.True(trifles.Avoided > 0);
            Assert.Equal(0, trifles.Seen);
            Assert.Equal(0, trifles.HaltedMs);
        }

        Assert.InRange(seen, 3, avoided / 4);
        Assert.Equal(seen, interrupted);
        Assert.Fail($"REPORT parry: avoided {avoided}, seen {seen}, interrupted {interrupted}");
    }

    /// <summary>A battle of one squad against another. The defenders attack, and so do the attackers unless they hold.</summary>
    private static Battle Start(GameRules rules, SquadSetup attackers, SquadSetup defenders, int seed, bool attackerHolds = false)
    {
        Battle battle = new(rules, BattleTests.Open(), [attackers], [defenders], new Rng((ulong)seed));
        Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 0, attackerHolds ? SquadOrder.Hold : SquadOrder.AttackSquad(1))));
        Assert.True(battle.Give(new BattleCommand(Battle.Defender, 1, SquadOrder.AttackSquad(0))));
        return battle;
    }

    private static SquadSetup Setup(UnitDef unit, int level = 1) =>
        new(0, unit, level, [.. Enumerable.Repeat(Combat.AtLevel(BattleTests.Rules, unit, unit.Health, level), unit.Figures)]);

    /// <summary>Lets the battle go on for a while, or until it is over, and keeps a tally for each of some figures.</summary>
    private static Tally[] Play(Battle battle, int seconds, IReadOnlyList<int> figures)
    {
        Tally[] tallies = [.. figures.Select(figure => new Tally(figure))];
        for (int tick = 0; tick < seconds * Battle.TicksPerSecond && !battle.IsOver; tick++)
        {
            bool[] alive = [.. figures.Select(figure => battle.Figures[figure].IsAlive)];
            bool[] halted = [.. figures.Select(figure => battle.Figures[figure].IsInterrupted)];
            IReadOnlyList<BattleEvent> events = battle.Step();
            for (int index = 0; index < tallies.Length; index++)
            {
                if (alive[index])
                {
                    tallies[index].Add(tick, battle.Figures[figures[index]], halted[index], events);
                }
            }
        }

        return tallies;
    }

    /// <summary>What one figure did and went through, from tick to tick.</summary>
    private sealed class Tally(int figure)
    {
        private int _firstAttack = -1;
        private int _lastAttack = -1;
        private int _firstContact = -1;
        private int _lastAlive = -1;

        /// <summary>Blows that it completed. A figure completes at most one in a tick.</summary>
        public int Attacks { get; private set; }

        /// <summary>Time in which it could neither move nor get on with its attack.</summary>
        public int HaltedMs { get; private set; }

        /// <summary>Blows that landed on it.</summary>
        public int Landed { get; private set; }

        /// <summary>Blows that it parried or dodged.</summary>
        public int Avoided { get; private set; }

        /// <summary>Parries and dodges that could be seen.</summary>
        public int Seen { get; private set; }

        /// <summary>Parries and dodges that could be seen, after which it was interrupted.</summary>
        public int SeenAndInterrupted { get; private set; }

        public bool WasDown { get; private set; }

        public int LongestGapMs { get; private set; }

        public List<Stagger> Staggers { get; } = [];

        /// <summary>Time from the first blow that it gave or took, for as long as it lived.</summary>
        public int ActiveMs => _firstContact < 0 ? 0 : (_lastAlive - _firstContact + 1) * Battle.TickMs;

        /// <summary>The attacks that it would have completed from its first one on, if nothing had held it up.</summary>
        public int Possible(int intervalMs) => _firstAttack < 0 ? 0 : ((_lastAlive - _firstAttack) * Battle.TickMs / intervalMs) + 1;

        /// <param name="tick">One that the figure began alive.</param>
        /// <param name="wasHalted">Whether it was interrupted when the tick began.</param>
        public void Add(int tick, BattleFigure watched, bool wasHalted, IReadOnlyList<BattleEvent> events)
        {
            _lastAlive = tick;
            HaltedMs += wasHalted ? Battle.TickMs : 0;
            WasDown |= watched.DownMs > 0;
            bool hasAttacked = false;
            bool isTouched = false;
            bool wasSeen = false;
            foreach (BattleEvent happened in events)
            {
                switch (happened)
                {
                    case FigureHit hit when hit.ByFigure == figure && hit.Kind == HitKind.Blow:
                        hasAttacked = true;
                        break;
                    case FigureHit hit when hit.Figure == figure:
                        isTouched = true;
                        Landed += hit.Kind == HitKind.Blow ? 1 : 0;
                        break;
                    case FigureAvoided avoided when avoided.ByFigure == figure:
                        hasAttacked = true;
                        break;
                    case FigureAvoided avoided when avoided.Figure == figure:
                        isTouched = true;
                        Avoided++;
                        Seen += avoided.IsSeen ? 1 : 0;
                        wasSeen |= avoided.IsSeen;
                        break;
                    case FigureStaggered staggered when staggered.Figure == figure:
                        Staggers.Add(staggered.Stagger);
                        break;
                    default:
                        break;
                }
            }

            _firstContact = _firstContact < 0 && (hasAttacked || isTouched) ? tick : _firstContact;
            SeenAndInterrupted += wasSeen && watched.IsInterrupted ? 1 : 0;
            if (hasAttacked)
            {
                LongestGapMs = _lastAttack < 0 ? 0 : Math.Max(LongestGapMs, (tick - _lastAttack) * Battle.TickMs);
                _firstAttack = _firstAttack < 0 ? tick : _firstAttack;
                _lastAttack = tick;
                Attacks++;
            }
        }
    }
}
