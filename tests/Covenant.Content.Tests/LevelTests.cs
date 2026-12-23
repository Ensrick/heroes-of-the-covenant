using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>There is no highest level, but every level takes longer than the one before.</summary>
public class LevelTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    [Fact]
    public void Every_level_takes_more_experience_than_the_one_before()
    {
        int last = 0;
        for (int level = 2; level <= 200; level++)
        {
            int total = Combat.ExperienceFor(Content.Rules, level);
            int more = total - Combat.ExperienceFor(Content.Rules, level - 1);
            Assert.True(more > last);
            Assert.Equal((level - 1, level), (Combat.LevelFor(Content.Rules, total - 1), Combat.LevelFor(Content.Rules, total)));
            last = more;
        }

        Assert.Equal(1, Combat.LevelFor(Content.Rules, 0));
    }

    /// <summary>The limits that the design sets, however far somebody gets.</summary>
    [Theory]
    [InlineData("base:captain")]
    [InlineData("base:warlord")]
    public void A_champion_beats_a_few_squads_alone_but_never_an_army(string id)
    {
        UnitDef champion = Content.Units[id];
        UnitDef infantry = Content.Units["base:light-infantry"];
        Assert.InRange(Appraiser.SquadsMatchedBy(Content.Rules, champion, level: 10, infantry, most: 7, battles: 20, seed: 1), 300, 600);

        UnitDef[] troops = [.. Content.Units.Values.Where(unit => unit.Conventional && unit.Race == infantry.Race).OrderBy(unit => unit.Id, StringComparer.Ordinal)];
        UnitDef[] army = [.. troops, .. troops[..(Content.Rules.ArmyMaximumSquads - troops.Length)]];
        Assert.Equal(20, Duels.Play(Content.Rules, [Appraiser.AtLevel(Content.Rules, champion, 30)], army, battles: 20, seed: 1).Losses);

        // Not even with everything that Fighting can teach. A level that somebody can reach is enough to say that.
        SquadChange[] fighting = [.. Enumerable.Repeat(Content.Skills["base:fighting"].Bearer!, Content.Rules.Skills.OwnRanks)];
        List<SquadSetup> fighter = Duels.Setups([Appraiser.AtLevel(Content.Rules, champion, 10)], changesOf: _ => fighting);
        Assert.Equal(20, Duels.Play(Content.Rules, fighter, Duels.Setups(army), battles: 20, seed: 1).Losses);
    }

    /// <summary>Those numbers are only there so that nobody can break the game with a damaged file.</summary>
    [Fact]
    public void Even_the_highest_numbers_stay_within_bounds()
    {
        Assert.Equal(Combat.MaximumLevel, Combat.LevelFor(Content.Rules, int.MaxValue));
        Assert.All(Content.Units.Values, unit => Assert.True(Squad.Fresh(Content, 1, unit.Id, Combat.MaximumLevel).FigureHealth.TrueForAll(health => health > unit.Health)));
    }
}
