using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <summary>
/// What captains know about large creatures whose swings hit several at once: that those do more harm than one blow says, that light
/// troops who come one after the other only feed them, and that their own belong where the enemy stands close together.
/// </summary>
internal static class SwingSense
{
    /// <summary>Somebody is worn down by a creature that takes this share of their health with one blow. Heavy troops and archers are not.</summary>
    private const int FewBlows = 4000;

    /// <summary>Light troops like it this much less to go for such a creature before enough of their side do.</summary>
    private const int Alone = 3000;

    /// <summary>Enemies who are this close to the middle of a squad stand together with it.</summary>
    private const int Together = 2 * BattlePoint.Tile;

    /// <summary>The same as <see cref="Battle.HarmOf"/>, with everybody whom a wide swing hits.</summary>
    public static long HarmOf(Battle battle, BattleSquad squad, bool shoots)
    {
        long harm = Battle.HarmOf(squad, shoots);
        return shoots || squad.Unit.Melee.Sweep is null ? harm : harm * battle.WhomASwingHits(squad.Unit) / FixedMath.Whole;
    }

    /// <summary>How much good it does to go for an enemy, with the swings of both in mind.</summary>
    /// <param name="score">How much it does without them.</param>
    /// <param name="after">What the others of the side who go for that enemy are worth.</param>
    public static long Weigh(Battle battle, BattleSquad squad, BattleSquad enemy, bool shoots, long after, long score, int minds)
    {
        long more = enemy.Unit.Melee.Sweep is null ? score : score * battle.WhomASwingHits(enemy.Unit) / FixedMath.Whole;
        score = enemy.Unit.Melee.Sweep is not null && (minds & 128) != 0 ? score * 7 / 10 : score;
        if (shoots)
        {
            return (minds & 16) != 0 ? more : score;
        }

        if ((minds & (8 | 64)) != 0 && squad.Unit.Melee.Sweep is { } sweep)
        {
            int close = battle.Squads.Where(other => other.Side == enemy.Side && other.IsActive && Battle.IsMuchHeavier(squad, other))
                .Sum(other => other.Figures.Count(figure => figure.IsAlive && figure.Position.SquaredDistanceTo(enemy.Centre) <= (long)Together * Together));
            score = score * (FixedMath.Whole + (Math.Clamp(close - 1, 0, sweep.Targets - 1) * sweep.Share / ((minds & 64) != 0 ? 3 : 1))) / FixedMath.Whole;
        }

        bool isFodder = enemy.Unit.Melee.Sweep is not null && Battle.IsMuchHeavier(enemy, squad)
            && battle.BlowOf(enemy, squad) * (long)FixedMath.Whole >= (long)squad.MaximumHealth * FewBlows;
        score = !isFodder && (minds & 32) != 0 ? more : score;
        return isFodder && (minds & 6) != 0 && ((minds & 4) != 0 || after + squad.Strength < enemy.Strength) ? score * Alone / FixedMath.Whole : score;
    }
}
