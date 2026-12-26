using Covenant.Core.Battles;
using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>What captains do with the abilities of the game, and what champions do by themselves whom a player leads.</summary>
public class AbilityUseTests
{
    private const string Rogue = "base:rogue";
    private const string Captain = "base:captain";

    private static readonly GameContent Content = TestContent.WithoutSkills;

    /// <summary>The bar of a battle has room for two of them beside the other buttons, also with large text.</summary>
    [Fact]
    public void Nobody_has_more_than_two_orders() =>
        Assert.All(Content.Units.Values, unit => Assert.InRange(Content.AbilitiesOf(unit).Count(ability => ability.Kind == AbilityKind.Order), 0, 2));

    /// <summary>
    /// In battles between equal armies captains use everything that champions can do, but nothing before two squads are close to each
    /// other, and nobody is told to go for somebody whom nobody sees. Whoever hides does it a little sooner, to be there in time.
    /// </summary>
    [Fact]
    public void Captains_use_every_ability_once_the_lines_are_close()
    {
        const int Battles = 10;
        const int Close = 9 * BattlePoint.Tile;
        int closeToHide = BattlePlan.All[0].Open;
        string[] army = [Captain, Rogue, "base:mage", "base:heavy-infantry", "base:light-infantry", "base:light-cavalry", "base:archer"];
        Encounter encounter = new(Content.Rules, Setups(army), Setups(army));
        Dictionary<string, int> uses = [];
        for (int number = 0; number < Battles; number++)
        {
            long closest = long.MaxValue;
            Battle battle = encounter.Begin(seed: 1, number);
            BattleAi[] captains = [new(Battle.Attacker), new(Battle.Defender)];
            while (!battle.IsOver)
            {
                closest = Math.Min(closest, battle.Squads.Where(squad => squad.Side == Battle.Attacker).Min(squad => battle.Squads.Where(other => other.Side == Battle.Defender).Min(other => other.Centre.SquaredDistanceTo(squad.Centre))));
                Array.ForEach(captains, captain => captain.Act(battle));
                foreach (BattleEvent happened in battle.Step())
                {
                    if (happened is AbilityUsed used)
                    {
                        long close = used.Ability.Hide is null ? Close : closeToHide;
                        Assert.True(closest < close * close, $"nobody uses {used.Ability.Name} while everybody is far away");
                        uses[used.Ability.Id] = uses.GetValueOrDefault(used.Ability.Id) + 1;
                    }
                }

                Assert.All(battle.Squads.Where(squad => squad.IsActive && squad.Order.Kind is OrderKind.Attack or OrderKind.Cast), squad =>
                    Assert.True(Battle.CanSee(squad.Side, battle.Squads[squad.Order.TargetSquad]), $"{squad.Unit.Id} goes for somebody who hides"));
            }
        }

        Assert.All(Content.Abilities.Values.Where(ability => ability.Kind == AbilityKind.Order), ability => Assert.InRange(uses.GetValueOrDefault(ability.Id), Battles / 2, 2 * Battles));
    }

    /// <summary>
    /// Whoever is hurt badly goes back behind the others when those can win alone. On the way they still do what helps the others, but
    /// they hide for nobody, and nobody has any use for hard blows back there.
    /// </summary>
    [Fact]
    public void Champions_who_draw_back_still_do_what_helps_the_others()
    {
        const int Battles = 10;
        List<SquadSetup> ours = Setups([Captain, Rogue, .. Enumerable.Repeat("base:heavy-infantry", 6)]);
        foreach (int champion in (int[])[0, 1])
        {
            ours[champion] = ours[champion] with { FigureHealth = [ours[champion].Unit.Health / 4] };
        }

        Encounter encounter = new(Content.Rules, ours, Setups([.. Enumerable.Repeat("base:heavy-infantry", 3)]));
        List<string> uses = [];
        for (int number = 0; number < Battles; number++)
        {
            Battle battle = encounter.Begin(seed: 1, number);
            BattleAi[] captains = [new(Battle.Attacker), new(Battle.Defender)];
            bool[] drewBack = new bool[2];
            while (!battle.IsOver)
            {
                Array.ForEach(captains, captain => captain.Act(battle));
                foreach (int champion in (int[])[0, 1])
                {
                    drewBack[champion] |= battle.Squads[champion].Order.Kind == OrderKind.Move;
                }

                uses.AddRange(battle.Step().OfType<AbilityUsed>().Select(used => used.Ability.Id));
            }

            Assert.Equal((BattleOutcome.AttackerWins, true, true), (battle.Outcome, drewBack[0], drewBack[1]));
            Assert.All(battle.Squads.Take(2), champion => Assert.False(champion.IsDown));
        }

        Assert.Equal("base:stand-together", Assert.Single(uses.Distinct()));
        Assert.InRange(uses.Count, Battles / 2, Battles);
    }

    /// <summary>With the switch off champions wait for the player. With it on they use what they have, and keep the orders that they got.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Champions_of_a_player_act_alone_only_if_they_may(bool actAlone)
    {
        Battle battle = new Encounter(Content.Rules, Setups([Captain, "base:heavy-infantry", "base:light-infantry"]), Setups([Captain, "base:heavy-infantry", "base:light-infantry"])).Begin(seed: 1, number: 0);
        Assert.True(battle.Give(new SpellChoice(Battle.Attacker, 0, actAlone)));
        SquadOrder order = SquadOrder.AttackSquad(battle.Squads.First(squad => squad.Side == Battle.Defender).Index);
        BattleSquad[] ours = [.. battle.Squads.Where(squad => squad.Side == Battle.Attacker)];
        Assert.All(ours, squad => Assert.True(battle.Give(new BattleCommand(Battle.Attacker, squad.Index, order))));
        List<AbilityUsed> used = Lead(battle, seconds: 40);
        Assert.Equal(actAlone, used.Exists(use => use.Squad == 0));
        Assert.All(ours.Where(squad => squad.IsActive), squad => Assert.Contains(squad.Order, (SquadOrder[])[order, SquadOrder.Guard]));
    }

    /// <summary>Nobody would like it if their Rogue were gone all of a sudden. So he hides by himself only on the way to somebody whom the player has chosen.</summary>
    [Theory]
    [InlineData(OrderKind.Guard, false)]
    [InlineData(OrderKind.Hold, false)]
    [InlineData(OrderKind.Attack, true)]
    public void A_rogue_of_a_player_hides_by_himself_only_to_attack(OrderKind kind, bool hides)
    {
        // Just the two of them, so that nothing else is worth it.
        Battle battle = new Encounter(Content.Rules, Setups([Rogue]), Setups(["base:mage"])).Begin(seed: 1, number: 0);
        Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 0, kind == OrderKind.Attack ? SquadOrder.AttackSquad(1) : new SquadOrder(kind))));
        Assert.True(battle.Give(new BattleCommand(Battle.Defender, 1, SquadOrder.Hold)));
        Assert.Equal(hides, Lead(battle, seconds: 20, until: used => used.Ability.Hide is not null).Count > 0);
    }

    /// <summary>The first side is led by hand, and captains lead the other one unless they were told to stay.</summary>
    private static List<AbilityUsed> Lead(Battle battle, int seconds, Predicate<AbilityUsed>? until = null)
    {
        BattleAi champions = new(Battle.Attacker);
        BattleAi? captain = until is null ? new(Battle.Defender) : null;
        List<AbilityUsed> used = [];
        for (int tick = 0; tick < seconds * Battle.TicksPerSecond && !battle.IsOver && !(until is not null && used.Exists(until)); tick++)
        {
            champions.Cast(battle);
            captain?.Act(battle);
            used.AddRange(battle.Step().OfType<AbilityUsed>());
        }

        return used;
    }

    private static List<SquadSetup> Setups(string[] units) =>
    [
        .. units.Select(id => Content.Units[id]).Select((unit, place) => new SquadSetup(
            place, unit, 1, [.. Enumerable.Repeat(unit.Health, unit.Figures)], unit.Mana, Abilities: [.. Content.AbilitiesOf(unit)])),
    ];
}
