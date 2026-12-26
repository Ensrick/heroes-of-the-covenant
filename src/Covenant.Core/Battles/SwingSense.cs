using Covenant.Core.Balance;
using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <summary>
/// What captains know about large creatures whose swings hit several at once. Light troops only feed them, so they go for somebody
/// else while there is anybody. Archers and heavy troops can bring one down, but that takes so long that its friends come first.
/// The own ones do the most where many light enemies stand close together, and shots that burst where anybody does. `giants 1000
/// captains` measures what that is worth: captains who went for such a creature sooner, because it does so much harm, lost more
/// battles.
/// </summary>
internal static class SwingSense
{
    /// <summary>Somebody is worn down by a creature that takes this share of their health with one blow. Heavy troops are not.</summary>
    private const int FewBlows = 4000;

    /// <summary>How much it counts to go for such a creature, for those whom it wears down and for everybody else.</summary>
    private const int ForLightTroops = 2100;
    private const int ForOthers = 7000;

    /// <summary>Enemies who are this close to the middle of a squad stand together with it.</summary>
    private const int Together = 2 * BattlePoint.Tile;

    /// <summary>One in so many of those who stand together with an enemy counts as much as that enemy.</summary>
    private const int Neighbours = 3;

    /// <summary>No burst counts for more of them than this, however many there are.</summary>
    private const int MostInBurst = 8;

    /// <summary>How much good it does to go for an enemy, with the swings of both in mind, and with shots that burst.</summary>
    /// <param name="score">How much it does without them.</param>
    public static long Weigh(Battle battle, BattleSquad squad, BattleSquad enemy, bool shoots, long score)
    {
        if (!shoots && squad.Unit.Melee.Sweep is { } sweep)
        {
            int others = CloseTo(battle, enemy, close => Battle.IsMuchHeavier(squad, close));
            int share = FixedMath.ApplyBasisPoints(sweep.Share, PointValue.ShareOfSwings(squad.Unit.Melee));
            score = score * (FixedMath.Whole + (Math.Clamp(others - 1, 0, sweep.Targets - 1) * share / Neighbours)) / FixedMath.Whole;
        }
        else if (shoots && squad.Unit.Ranged?.Burst is { } burst)
        {
            int others = CloseTo(battle, enemy, _ => true);
            score = score * (FixedMath.Whole + (Math.Clamp(others - 1, 0, MostInBurst) * burst.Share / Neighbours)) / FixedMath.Whole;
        }

        if (enemy.Unit.Melee.Sweep is null)
        {
            return score;
        }

        bool isWornDown = !shoots && Battle.IsMuchHeavier(enemy, squad) && battle.BlowOf(enemy, squad) * (long)FixedMath.Whole >= (long)squad.MaximumHealth * FewBlows;
        return score * (isWornDown ? ForLightTroops : ForOthers) / FixedMath.Whole;
    }

    /// <summary>How many figures stand around the middle of a squad, its own and those of others on its side, as far as its enemies see them.</summary>
    private static int CloseTo(Battle battle, BattleSquad enemy, Predicate<BattleSquad> counts)
    {
        int others = 0;
        foreach (BattleSquad close in battle.Squads)
        {
            if (close.Side == enemy.Side && close.IsActive && Battle.CanSee(1 - enemy.Side, close) && counts(close))
            {
                others += close.FigureList.Count(figure => figure.IsAlive && figure.Position.SquaredDistanceTo(enemy.Centre) <= (long)Together * Together);
            }
        }

        return others;
    }
}
