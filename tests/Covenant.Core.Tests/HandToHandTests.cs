using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Tests;

/// <summary>Shooters told to fight hand to hand, and to shoot again.</summary>
public class HandToHandTests
{
    private static readonly UnitDef Archers = BattleTests.Archers;
    private static readonly UnitDef Militia = BattleTests.Unit("militia", 4, 1100, 0, 30, 1250);

    /// <summary>Takes long to fall and hardly hurts anyone.</summary>
    private static readonly UnitDef Wall = BattleTests.Unit("wall", 1, 100_000, 0, 10, 10_000) with { Radius = 700 };

    /// <summary>The choice comes first, and the order to attack keeps it.</summary>
    [Fact]
    public void A_shooter_told_to_fight_hand_to_hand_closes_in_with_blows_and_keeps_its_shots()
    {
        Battle battle = Start([Archers], [Wall], SquadOrder.Hold);
        Assert.True(battle.Give(new WeaponChoice(Battle.Attacker, 0, HandToHand: true)));
        battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1)));
        List<BattleEvent> events = Run(battle, 30);
        Assert.DoesNotContain(events, happened => happened is ShotFired);
        Assert.Contains(events, happened => IsBlowOf(battle, happened, 0));
        Assert.All(battle.Squads[0].Figures, figure => Assert.Equal(Archers.Ranged!.Shots, figure.ShotsLeft));
    }

    /// <summary>In ten seconds they come well within range, and only shoot once they are told to.</summary>
    [Fact]
    public void Told_to_shoot_again_it_shoots_while_it_has_shots()
    {
        Battle battle = Start([Archers], [Wall], SquadOrder.Hold);
        battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1)));
        battle.Give(new WeaponChoice(Battle.Attacker, 0, HandToHand: true));
        Assert.DoesNotContain(Run(battle, 10), happened => happened is ShotFired);

        Assert.True(battle.Give(new WeaponChoice(Battle.Attacker, 0, HandToHand: false)));
        List<BattleEvent> events = Run(battle, 30);
        Assert.Equal(Archers.Figures * Archers.Ranged!.Shots, events.OfType<ShotFired>().Count());

        // Then they close in, like all archers whose shots are gone.
        int lastShot = events.FindLastIndex(happened => happened is ShotFired);
        Assert.Contains(events.Skip(lastShot), happened => IsBlowOf(battle, happened, 0));
    }

    [Fact]
    public void A_squad_that_holds_and_fights_hand_to_hand_only_hits_what_comes_into_reach()
    {
        Battle battle = Start([Archers], [Militia], SquadOrder.AttackSquad(0));
        battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.Hold));
        battle.Give(new WeaponChoice(Battle.Attacker, 0, HandToHand: true));
        BattlePoint[] places = [.. battle.Squads[0].Figures.Select(figure => figure.Position)];
        List<BattleEvent> events = Run(battle, 25);
        Assert.DoesNotContain(events, happened => happened is ShotFired);
        Assert.Contains(events, happened => IsBlowOf(battle, happened, 0));
        Assert.Equal(places, battle.Squads[0].Figures.Select(figure => figure.Position));
    }

    [Fact]
    public void Mounted_archers_told_to_fight_hand_to_hand_charge_and_keep_their_shots()
    {
        UnitDef mounted = BattleTests.Riders with { Ranged = new RangedDef(100, 1000, 8000, 3, 14000, 8000) };
        Battle battle = Start([mounted], [Wall], SquadOrder.Hold);
        battle.Give(new WeaponChoice(Battle.Attacker, 0, HandToHand: true));
        battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1)));
        List<BattleEvent> events = Run(battle, 20);
        Assert.DoesNotContain(events, happened => happened is ShotFired);
        Assert.Contains(events, happened => happened is FigureHit { Kind: HitKind.Impact });
        Assert.All(battle.Squads[0].Figures, figure => Assert.Equal(3, figure.ShotsLeft));
    }

    /// <summary>The same orders on the same seed give the same battle. The fingerprint holds the choice from the moment that it is made.</summary>
    [Fact]
    public void The_choice_is_part_of_what_makes_a_battle_replay_the_same()
    {
        Assert.Equal(Played(handToHand: true).Hash(), Played(handToHand: true).Hash());
        Assert.NotEqual(Played(handToHand: true).Hash(), Played(handToHand: false).Hash());

        Battle battle = Start([Archers], [Wall], SquadOrder.Hold);
        ulong before = battle.Hash();
        battle.Give(new WeaponChoice(Battle.Attacker, 0, HandToHand: true));
        Assert.NotEqual(before, battle.Hash());
        battle.Give(new WeaponChoice(Battle.Attacker, 0, HandToHand: false));
        Assert.Equal(before, battle.Hash());
    }

    [Fact]
    public void Only_squads_with_shots_left_can_be_told()
    {
        UnitDef oneShot = Archers with { Ranged = Archers.Ranged! with { Shots = 1 } };
        Battle battle = Start([Militia, oneShot], [Wall], SquadOrder.Hold);
        ulong before = battle.Hash();
        Assert.False(battle.Give(new WeaponChoice(Battle.Attacker, 0, HandToHand: true)));
        Assert.False(battle.Give(new WeaponChoice(Battle.Defender, 1, HandToHand: true)));
        Assert.False(battle.Give(new WeaponChoice(Battle.Attacker, 3, HandToHand: true)));
        Assert.Equal(before, battle.Hash());

        battle.Give(new BattleCommand(Battle.Attacker, 1, SquadOrder.AttackSquad(2)));
        Run(battle, 20);
        Assert.False(battle.Squads[1].HasShotsLeft);
        Assert.False(battle.Give(new WeaponChoice(Battle.Attacker, 1, HandToHand: true)));
        Assert.False(battle.Squads[1].FightsHandToHand);
    }

    /// <summary>
    /// A player hands fast shooters over to the computer after telling them to fight hand to hand. It leads them into the
    /// fight instead of away from slower enemies, whom they would only keep at a distance to shoot.
    /// </summary>
    [Fact]
    public void The_computer_leaves_the_choice_of_the_player_as_it_is()
    {
        UnitDef heavy = BattleTests.Unit("heavy", 4, 3000, 50, 200, 1400) with { Speed = 1500 };
        Battle battle = Start([Archers with { Speed = 3300 }], [heavy], SquadOrder.Guard);
        battle.Give(new WeaponChoice(Battle.Attacker, 0, HandToHand: true));
        BattleAi[] computers = [new(Battle.Attacker), new(Battle.Defender)];
        List<BattleEvent> events = [];
        for (int tick = 0; tick < 30 * Battle.TicksPerSecond && !battle.IsOver; tick++)
        {
            Array.ForEach(computers, computer => computer.Act(battle));
            Assert.NotEqual(OrderKind.Move, battle.Squads[0].Order.Kind);
            events.AddRange(battle.Step());
        }

        Assert.True(battle.Squads[0].FightsHandToHand);
        Assert.DoesNotContain(events, happened => happened is ShotFired);
        Assert.Contains(events, happened => IsBlowOf(battle, happened, 0));
    }

    /// <summary>The computer leads both sides. Two seconds in, the archers of the attacker are told what to do with their shots.</summary>
    private static Battle Played(bool handToHand)
    {
        Battle battle = new(BattleTests.Rules, BattleTests.Open(), BattleTests.Setups([Archers, Militia]), BattleTests.Setups([Militia, Archers]), new Rng(7));
        BattleAi[] computers = [new(Battle.Attacker), new(Battle.Defender)];
        while (!battle.IsOver)
        {
            if (battle.Tick == 2 * Battle.TicksPerSecond)
            {
                battle.Give(new WeaponChoice(Battle.Attacker, 0, handToHand));
            }

            Array.ForEach(computers, computer => computer.Act(battle));
            battle.Step();
        }

        return battle;
    }

    private static bool IsBlowOf(Battle battle, BattleEvent happened, int squad) =>
        happened is FigureHit { Kind: HitKind.Blow } hit && battle.SquadOf(hit.ByFigure).Index == squad;

    /// <param name="order">For the defenders, who are the last squads.</param>
    private static Battle Start(UnitDef[] attackers, UnitDef[] defenders, SquadOrder order)
    {
        Battle battle = new(BattleTests.Rules, BattleTests.Open(), BattleTests.Setups(attackers), BattleTests.Setups(defenders), new Rng(1));
        for (int squad = attackers.Length; squad < battle.Squads.Count; squad++)
        {
            battle.Give(new BattleCommand(Battle.Defender, squad, order));
        }

        return battle;
    }

    private static List<BattleEvent> Run(Battle battle, int seconds)
    {
        List<BattleEvent> events = [];
        for (int tick = 0; tick < seconds * Battle.TicksPerSecond; tick++)
        {
            events.AddRange(battle.Step());
        }

        return events;
    }
}
