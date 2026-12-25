using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Tests;

/// <summary>Mounts that outlive their riders, as in docs/design/battles.md. They are only there to be seen, so no battle may change because of them.</summary>
public class MountTests
{
    /// <summary>Nothing is left to chance here, so every "no" in a battle comes from the rule.</summary>
    private static readonly GameRules Always = BattleTests.Rules with { MountsLive = FixedMath.Whole };

    private static readonly UnitDef Riders = BattleTests.Riders with { Id = "test:weak-riders", Health = 300, Armour = 0 };
    private static readonly UnitDef Footmen = BattleTests.Unit("footmen", 6, 3000, 0, 200, 1000);

    /// <summary>It pushes nobody, so that only its size can matter.</summary>
    private static readonly UnitDef Giant = BattleTests.Unit("giant", 1, 100_000, 0, 1000, 1000) with
    {
        Mass = 700,
        Radius = 800,
        Melee = new MeleeDef(1000, 1000, 900, Force: 1),
    };

    private static readonly SweepDef Swing = new(Arc: 180, Targets: 5, Share: 6000);
    private static readonly CrashDef Crash = new(Impact: 1000, Run: 3000, Speed: 5000, LeanMs: 600, PauseMs: 8000, Enemies: 2);

    /// <summary>Whoever falls to blows and shots of people on foot has a mount that lives in half of the cases, whatever became of others in the same squad.</summary>
    [Fact]
    public void About_half_of_the_mounts_outlive_a_rider_whom_people_on_foot_kill()
    {
        List<Death> deaths = [];
        for (int seed = 0; deaths.Count < 2000; seed++)
        {
            deaths.AddRange(Play(Start(BattleTests.Rules, [Riders, Riders, Riders, Riders], [Footmen, BattleTests.Archers, Footmen], seed)).Where(death => death.Unit == Riders));
        }

        Assert.Contains(deaths, death => death.Kind == HitKind.Blow);
        Assert.Contains(deaths, death => death.Kind == HitKind.Shot);
        Assert.InRange(deaths.Count(death => death.MountLives) * 100.0 / deaths.Count, 45, 55);
    }

    /// <summary>The same blows, from somebody who has no wide swing and crashes through nobody, leave every mount alive.</summary>
    [Theory]
    [InlineData("neither", true)]
    [InlineData("swing", false)]
    [InlineData("crash", false)]
    public void No_mount_outlives_a_rider_whom_a_large_creature_kills(string kind, bool lives)
    {
        UnitDef giant = kind switch
        {
            "swing" => Giant with { Melee = Giant.Melee with { Sweep = Swing } },
            "crash" => Giant with { Crash = Crash },
            _ => Giant,
        };
        List<Death> deaths = [];
        for (int seed = 0; seed < 10; seed++)
        {
            deaths.AddRange(Play(Start(Always, [Riders, Riders], [giant], seed)).Where(death => death.Unit == Riders));
        }

        Assert.True(deaths.Count >= 30, $"{deaths.Count} riders");
        Assert.All(deaths, death => Assert.Equal(lives, death.MountLives));
    }

    /// <summary>Somebody heavy throws riders down without hurting them much, and others kill them there. Whoever gets up again in time is a rider like before.</summary>
    [Fact]
    public void No_mount_outlives_a_rider_who_lay_on_the_ground_or_was_in_flight()
    {
        UnitDef heavy = Giant with { Id = "test:heavy", Melee = new MeleeDef(1, 500, 900, Force: 6000) };
        List<Death> deaths = [];
        for (int seed = 0; seed < 80; seed++)
        {
            deaths.AddRange(Play(Start(Always, [Riders, Riders, Riders], [heavy, heavy, Footmen], seed)).Where(death => death.Unit == Riders && death.By == Footmen));
        }

        Assert.True(deaths.Count(death => death.IsDown) >= 20, $"{deaths.Count(death => death.IsDown)} on the ground");
        Assert.True(deaths.Count(death => !death.IsDown) >= 20, $"{deaths.Count(death => !death.IsDown)} on their feet");
        Assert.All(deaths, death => Assert.Equal(!death.IsDown, death.MountLives));
    }

    /// <summary>One blow kills several of a squad. It would throw the first one, and what carries over to the others has no force.</summary>
    [Fact]
    public void No_mount_outlives_a_rider_whom_the_killing_blow_would_have_thrown()
    {
        UnitDef hammer = Giant with { Id = "test:hammer", Melee = new MeleeDef(1000, 1000, 900, Force: 6000) };
        List<Death> deaths = [];
        for (int seed = 0; seed < 20; seed++)
        {
            deaths.AddRange(Play(Start(Always, [Riders, Riders], [hammer], seed)).Where(death => death.Unit == Riders && !death.IsDown));
        }

        Assert.True(deaths.Count(death => death.IsStruck) >= 20, $"{deaths.Count(death => death.IsStruck)} struck");
        Assert.True(deaths.Count(death => !death.IsStruck) >= 20, $"{deaths.Count(death => !death.IsStruck)} others");
        Assert.All(deaths, death => Assert.Equal(!death.IsStruck, death.MountLives));
    }

    /// <summary>Whoever says nothing about looks has those of their role, and there only cavalry rides. Everybody else can say that they do.</summary>
    [Fact]
    public void Only_riders_leave_a_mount()
    {
        LookDef rider = LookDef.Of(UnitRole.Cavalry);
        (UnitDef Unit, bool Leaves)[] all =
        [
            (Riders, true),
            (Riders with { Look = rider with { MountFalls = true } }, false),
            (Riders with { Look = rider with { Joined = true } }, false),
            (Riders with { Look = new LookDef() }, false),
            (Footmen with { Health = 300 }, false),
            (Footmen with { Health = 300, Role = UnitRole.Creature }, false),
            (Footmen with { Health = 300, Role = UnitRole.Creature, Look = new LookDef(Mount: BodyShape.Hound) }, true),
            (Footmen with { Health = 300, Figures = 1, Role = UnitRole.Champion, Look = new LookDef(Mount: BodyShape.Horse) }, true),
        ];
        Assert.All(all, one =>
        {
            Death[] deaths = [.. Play(Start(Always, [one.Unit], [Footmen, Footmen], seed: 1)).Where(death => death.Unit == one.Unit)];
            Assert.Equal(one.Unit.Figures, deaths.Length);
            Assert.All(deaths, death => Assert.Equal(one.Leaves, death.MountLives));
        });
    }

    [Fact]
    public void The_same_battle_has_the_same_mounts()
    {
        Death[] first = [.. Play(Start(BattleTests.Rules, [Riders, Riders, Riders], [Riders, Footmen], seed: 7))];
        Assert.Contains(first, death => death.MountLives);
        Assert.Contains(first, death => death.Unit == Riders && !death.MountLives);
        Assert.Equal(first, Play(Start(BattleTests.Rules, [Riders, Riders, Riders], [Riders, Footmen], seed: 7)));
        Assert.NotEqual(first.Select(death => death.MountLives), Play(Start(BattleTests.Rules, [Riders, Riders, Riders], [Riders, Footmen], seed: 8)).Select(death => death.MountLives));
    }

    /// <summary>Whatever the chance is, everybody strikes, misses and falls at the same moment, and only this one word is another one.</summary>
    [Fact]
    public void Mounts_change_no_battle()
    {
        UnitDef giant = Giant with { Health = 9000, Melee = new MeleeDef(900, 2000, 900, Force: 6000, Sweep: Swing), Crash = Crash };
        for (int seed = 0; seed < 5; seed++)
        {
            Battle[] battles =
            [
                .. ((int[])[0, FixedMath.Whole / 2, FixedMath.Whole])
                    .Select(chance => Start(BattleTests.Rules with { MountsLive = chance }, [Riders, BattleTests.Riders, BattleTests.Archers], [BattleTests.Riders, Footmen, giant], seed)),
            ];
            BattleAi[][] captains = [.. battles.Select(_ => Captains())];
            int[] living = new int[battles.Length];
            while (!battles[0].IsOver)
            {
                BattleEvent[][] events = [.. battles.Select((battle, number) => Step(battle, captains[number]))];
                for (int number = 0; number < battles.Length; number++)
                {
                    living[number] += events[number].OfType<FigureDied>().Count(died => died.MountLives);
                    Assert.Equal(battles[0].Hash(), battles[number].Hash());
                    Assert.Equal(events[0].Select(WithoutMounts), events[number].Select(WithoutMounts));
                }
            }

            Assert.All(battles, battle => Assert.True(battle.IsOver));
            Assert.Equal(0, living[0]);
            Assert.InRange(living[1], 1, living[2] - 1);
        }

        static BattleEvent WithoutMounts(BattleEvent happened) => happened is FigureDied died ? died with { MountLives = false } : happened;
    }

    /// <summary>Somebody who has died.</summary>
    /// <param name="IsStruck">Whether the hit that killed them had struck nobody else before.</param>
    /// <param name="IsDown">Whether they were on the ground or in the air.</param>
    private sealed record Death(int Figure, UnitDef Unit, UnitDef By, HitKind Kind, bool IsStruck, bool IsDown, bool MountLives);

    private static Battle Start(GameRules rules, UnitDef[] attackers, UnitDef[] defenders, int seed) =>
        new(rules, BattleTests.Open(), BattleTests.Setups(attackers), BattleTests.Setups(defenders), new Rng((ulong)seed));

    private static BattleAi[] Captains() => [new BattleAi(Battle.Attacker), new BattleAi(Battle.Defender)];

    private static BattleEvent[] Step(Battle battle, BattleAi[] captains)
    {
        Array.ForEach(captains, captain => captain.Act(battle));
        return [.. battle.Step()];
    }

    /// <summary>Plays a battle to its end, and tells how everybody has died.</summary>
    private static List<Death> Play(Battle battle)
    {
        BattleAi[] captains = Captains();
        List<Death> deaths = [];
        while (!battle.IsOver)
        {
            BattleEvent[] events = Step(battle, captains);
            for (int number = 0; number < events.Length; number++)
            {
                if (events[number] is not FigureDied died)
                {
                    continue;
                }

                // Nobody in these battles strikes twice in one moment. So if somebody else has died of the same attacker just before, the rest of that blow has carried over.
                FigureHit hit = Assert.IsType<FigureHit>(events[number - 1]);
                BattleFigure figure = battle.Figures[died.Figure];
                bool isStruck = !(number >= 2 && events[number - 2] is FigureDied && events[number - 3] is FigureHit before && before.ByFigure == hit.ByFigure);
                deaths.Add(new Death(died.Figure, battle.SquadOf(died.Figure).Unit, battle.SquadOf(hit.ByFigure).Unit, hit.Kind, isStruck, figure.DownMs > 0 || figure.Thrown != default, died.MountLives));
            }
        }

        return deaths;
    }
}
