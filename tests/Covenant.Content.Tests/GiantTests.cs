using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content.Tests;

/// <summary>What docs/design/battles.md promises about how many it takes to bring a giant down.</summary>
public class GiantTests
{
    private const int Battles = 20;

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    [Theory]
    [InlineData("light-infantry", "light-infantry", "light-infantry")]
    [InlineData("goblin", "goblin", "goblin")]
    [InlineData("archer", "archer")]
    [InlineData("light-cavalry")]
    public void A_giant_beats_a_few_squads_of_light_troops(params string[] enemies) =>
        Assert.InRange(Fight(enemies).Wins, Battles * 9 / 10, Battles);

    [Theory]
    [InlineData("heavy-infantry", "heavy-infantry")]
    [InlineData("heavy-cavalry", "heavy-infantry")]
    [InlineData("heavy-cavalry", "light-infantry", "light-infantry")]
    [InlineData("archer", "archer", "archer", "archer", "archer")]
    public void Heavy_troops_riders_with_infantry_or_many_archers_bring_it_down(params string[] enemies) =>
        Assert.InRange(Fight(enemies).Losses, Battles * 9 / 10, Battles);

    /// <summary>
    /// Whoever strikes at a large creature can be struck by it. Light infantry with its spears once stood a little farther away from a
    /// troll that held its place than the troll could reach, and it let them kill it.
    /// </summary>
    [Fact]
    public void Nobody_reaches_a_large_creature_from_where_it_cannot_reach_them()
    {
        int longest = Content.Units.Values.Where(unit => unit.Melee.Sweep is null).Max(unit => unit.Melee.Reach);
        Assert.All(Content.Units.Values.Where(unit => unit.Melee.Sweep is not null), unit => Assert.True(unit.Melee.Reach >= longest, $"{unit.Id} reaches {unit.Melee.Reach} of {longest}"));
    }

    [Theory]
    [InlineData("base:cave-troll")]
    [InlineData("base:marble-guardian")]
    [InlineData("base:ogre")]
    public void A_large_creature_that_holds_its_place_strikes_as_long_as_somebody_strikes_at_it(string creature)
    {
        UnitDef light = Content.Units["base:light-infantry"];
        Battle battle = new(Content.Rules, new Arena(40, 26), Duels.Setups([Content.Units[creature]]), Duels.Setups([light, light, light]), new Rng(1));
        battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.Hold));
        foreach (int squad in (int[])[1, 2, 3])
        {
            battle.Give(new BattleCommand(Battle.Defender, squad, SquadOrder.AttackSquad(0)));
        }

        // Even with bad luck it does not miss everybody four times in a row.
        int longest = 4 * Content.Units[creature].Melee.IntervalMs / Battle.TickMs;
        int last = -1;
        while (!battle.IsOver)
        {
            FigureHit[] hits = [.. battle.Step().OfType<FigureHit>()];
            last = Array.Exists(hits, hit => hit.ByFigure == 0) || (last < 0 && hits.Length > 0) ? battle.Tick : last;
            Assert.True(last < 0 || battle.Tick - last <= longest, $"It hits nobody any more after {last / Battle.TicksPerSecond} s, with {battle.Figures[0].Health} health left.");
        }
    }

    private static DuelResult Fight(string[] enemies) =>
        Duels.Play(Content.Rules, [Content.Units["base:giant"]], [.. enemies.Select(id => Content.Units[$"base:{id}"])], Battles, seed: 1);
}
