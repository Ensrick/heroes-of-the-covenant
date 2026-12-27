using Covenant.Core.Balance;

namespace Covenant.Core.Tests;

public class MixtureTests
{
    /// <summary>Playing comes ever closer to the right shares, but never quite there.</summary>
    private const int CloseEnough = 100;

    [Fact]
    public void Whoever_plays_rock_paper_and_scissors_takes_a_third_of_each()
    {
        int[][] won = [[5000, 0, 10_000], [10_000, 5000, 0], [0, 10_000, 5000]];

        int[] shares = Mixture.Unbeaten(won);

        Assert.All(shares, share => Assert.InRange(share, 3333 - CloseEnough, 3333 + CloseEnough));
        Assert.All(Mixture.Against(won, shares), wins => Assert.InRange(wins, 5000 - CloseEnough, 5000 + CloseEnough));
    }

    /// <summary>Rock beats scissors by a lot, scissors beat paper by less, and paper beats rock by a little. So paper is what somebody needs most who fears a rock.</summary>
    [Fact]
    public void What_wins_by_more_makes_its_answer_more_common()
    {
        int[] shares = Mixture.Unbeaten([[5000, 4000, 9000], [6000, 5000, 3000], [1000, 7000, 5000]]);

        // Each share follows from what the other two win against each other: 20, 40 and 10.
        Assert.InRange(shares[0], 2857 - CloseEnough, 2857 + CloseEnough);
        Assert.InRange(shares[1], 5714 - CloseEnough, 5714 + CloseEnough);
        Assert.InRange(shares[2], 1429 - CloseEnough, 1429 + CloseEnough);
    }

    [Fact]
    public void Whoever_beats_all_others_leaves_no_choice()
    {
        int[][] won = [[5000, 9000, 1000, 2000], [1000, 5000, 9000, 2500], [9000, 1000, 5000, 3000], [8000, 7500, 7000, 5000]];

        int[] shares = Mixture.Unbeaten(won);

        Assert.InRange(shares[3], 10_000 - CloseEnough, 10_000);
        Assert.All(Mixture.Against(won, shares)[..3], wins => Assert.InRange(wins, 0, 3000 + CloseEnough));
    }

    [Fact]
    public void Nobody_takes_what_loses_to_everybody()
    {
        int[] shares = Mixture.Unbeaten([[5000, 0, 10_000, 5500], [10_000, 5000, 0, 5500], [0, 10_000, 5000, 5500], [4500, 4500, 4500, 5000]]);

        Assert.InRange(shares[3], 0, CloseEnough);
        Assert.Equal(10_000, shares.Sum(), 4.0);
    }

    [Fact]
    public void The_same_table_always_gives_the_same_mixture()
    {
        int[][] won = [[5000, 4100, 6300], [5900, 5000, 4700], [3700, 5300, 5000]];

        Assert.Equal(Mixture.Unbeaten(won), Mixture.Unbeaten(won));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void With_nothing_to_choose_between_everything_is_unbeaten(int choices)
    {
        int[][] won = [.. Enumerable.Range(0, choices).Select(_ => Enumerable.Repeat(5000, choices).ToArray())];

        Assert.All(Mixture.Against(won, Mixture.Unbeaten(won)), wins => Assert.Equal(5000, wins));
    }
}
