using Covenant.Core.Numerics;

namespace Covenant.Core.Balance;

/// <summary>
/// What to choose when both sides choose at the same time, and neither knows what the other one takes. A game with rock, paper and
/// scissors has no best choice, but a best mixture: a third of each. Whoever chooses like that loses to nobody more often than not. One
/// choice that beats all others is a mixture of its own, and then there is nothing to choose.
/// </summary>
public static class Mixture
{
    private const int UsualRounds = 200_000;

    /// <summary>
    /// The mixture that nobody can beat. It is found by playing: in each round somebody takes what does best against all that has been
    /// taken before, and in the end the choices stand in the right proportion to each other. Of several that are equally good it takes the first.
    /// </summary>
    /// <param name="won">
    /// How often whoever chooses the row wins against whoever chooses the column, in basis points. A game that nobody wins counts half. Both
    /// halves of the table count, so whatever one of two wins the other one should lose.
    /// </param>
    /// <returns>The share of each choice, in basis points.</returns>
    public static int[] Unbeaten(IReadOnlyList<IReadOnlyList<int>> won, int rounds = UsualRounds)
    {
        ArgumentOutOfRangeException.ThrowIfZero(won.Count);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rounds);
        int choices = won.Count;
        int[][] lead = [.. Enumerable.Range(0, choices).Select(row => (int[])[.. Enumerable.Range(0, choices).Select(column => won[row][column] - won[column][row])])];
        long[] against = new long[choices];
        int[] taken = new int[choices];
        for (int round = 0; round < rounds; round++)
        {
            int best = 0;
            for (int choice = 1; choice < choices; choice++)
            {
                best = against[choice] > against[best] ? choice : best;
            }

            taken[best]++;
            for (int choice = 0; choice < choices; choice++)
            {
                against[choice] += lead[choice][best];
            }
        }

        return [.. taken.Select(times => FixedMath.MulDiv(times, FixedMath.Whole, rounds))];
    }

    /// <summary>How often each choice wins against somebody who chooses by a mixture, in basis points. Against the unbeaten one nobody wins more than half.</summary>
    /// <param name="won">See <see cref="Unbeaten"/>.</param>
    /// <param name="shares">Of each choice in the mixture, in any unit.</param>
    public static int[] Against(IReadOnlyList<IReadOnlyList<int>> won, IReadOnlyList<int> shares) =>
        [.. won.Select(row => FixedMath.MulDiv(row.Zip(shares, (wins, share) => (long)wins * share).Sum(), 1, shares.Sum(share => (long)share)))];
}
