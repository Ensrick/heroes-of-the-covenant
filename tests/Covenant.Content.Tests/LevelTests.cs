using Covenant.Core.Balance;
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

    /// <summary>Those numbers are only there so that nobody can break the game with a damaged file.</summary>
    [Fact]
    public void Even_the_highest_numbers_stay_within_bounds()
    {
        Assert.Equal(Combat.MaximumLevel, Combat.LevelFor(Content.Rules, int.MaxValue));
        Assert.All(Content.Units.Values, unit => Assert.True(Squad.Fresh(Content, 1, unit.Id, Combat.MaximumLevel).FigureHealth.TrueForAll(health => health > unit.Health)));
    }
}
