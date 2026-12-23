using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <content>
/// How bodies make room for each other. Nobody stands inside of somebody else for long, but it is whoever comes that has to stand
/// elsewhere: walking into somebody of about the same mass who stands and fights does not move them. Only the heavy shoulder others aside.
/// </content>
public sealed partial class Battle
{
    /// <summary>Two bodies are about as heavy as each other as long as neither has this many percent of the mass of the other.</summary>
    private const int MuchHeavier = 150;

    /// <summary>
    /// Two who both stand may be this close, in percent of their two radii. Without it a crowd around an enemy would never come to
    /// rest.
    /// </summary>
    private const int Shoulders = 90;

    /// <summary>Nobody is pushed closer than this to the end of their own reach, so that an enemy who shifts a little is not lost.</summary>
    private const int SafeReach = 50;

    /// <summary>Somebody gives ground to so many enemies for each of their own side.</summary>
    private const int Swarm = 3;

    /// <summary>How often somebody who is swarmed steps back, and how long such a step takes.</summary>
    private const int GroundMs = 2000;
    private const int StepBackMs = 200;

    /// <summary>For how long everybody has stood in one place when the tick began. 0 for whoever is on the way somewhere.</summary>
    private readonly int[] _footing;

    private static int FootingOf(BattleFigure figure) => figure.IsInterrupted ? 1 : figure.StandingMs;

    /// <summary>
    /// Where the bodies around a figure push it in this tick, and where it steps back from a swarm. Weaker than a step even when it
    /// pushes along both axes, so it slows a figure but never stops it.
    /// </summary>
    private (int X, int Y) PushFromBodies(BattleSquad squad, BattleFigure figure, BattlePoint[] before)
    {
        BattlePoint from = before[figure.Id];
        bool isCharging = IsCharging(figure);
        int footing = _footing[figure.Id];
        long x = 0;
        long y = 0;
        for (int id = 0; id < before.Length; id++)
        {
            // Enemies in the way of a charge use up its momentum instead.
            BattleSquad other = _squadOfFigure[id];
            if (id == figure.Id || !_figures[id].IsAlive || other.HasEscaped || (isCharging && other.Side != squad.Side))
            {
                continue;
            }

            long wanted = squad.Unit.Radius + other.Unit.Radius;
            long squared = before[id].SquaredDistanceTo(from);
            if (squared >= wanted * wanted)
            {
                continue;
            }

            long distance = FixedMath.Sqrt(squared);
            wanted = footing > 0 && _footing[id] > 0 ? wanted * Shoulders / 100 : wanted;
            long strength = Math.Max(0, wanted - distance) * YieldOf(squad, footing, other, _footing[id]) / 4;
            if (distance == 0)
            {
                y += id < figure.Id ? strength : -strength;
            }
            else
            {
                x += (from.X - before[id].X) * strength / distance;
                y += (from.Y - before[id].Y) * strength / distance;
            }
        }

        int limit = Stride(squad) / 2;
        (int X, int Y) push = ((int)Math.Clamp(x, -limit, limit), (int)Math.Clamp(y, -limit, limit));
        return footing > 0 && FightsHandToHand(squad, figure, before) ? Withstand(squad, figure, push, before) : push;
    }

    /// <summary>
    /// How many quarters of the room that is missing between two bodies one of them makes in a tick. Between two who are about as
    /// heavy, whoever comes makes room for whoever stands, and of two enemies who both stand, whoever got there later. Otherwise each
    /// of them makes half of it.
    /// </summary>
    private static int YieldOf(BattleSquad squad, int footing, BattleSquad other, int otherFooting)
    {
        const int All = 2;
        if (IsMuchHeavier(squad, other) || IsMuchHeavier(other, squad))
        {
            return IsMuchHeavier(other, squad) ? All : 0;
        }

        bool isEven = squad.Side == other.Side ? footing > 0 == otherFooting > 0 : footing == otherFooting;
        return isEven ? All / 2 : footing < otherFooting ? All : 0;
    }

    private static bool IsMuchHeavier(BattleSquad squad, BattleSquad other) => squad.Unit.Mass * 100 >= other.Unit.Mass * MuchHeavier;

    /// <summary>Whether a figure has somebody in reach of its blows, and is able to strike.</summary>
    private bool FightsHandToHand(BattleSquad squad, BattleFigure figure, BattlePoint[] before)
    {
        long reach = figure.Victim < 0 ? 0 : ReachOf(squad, _squadOfFigure[figure.Victim]);
        return reach > 0 && !figure.IsInterrupted && before[figure.Id].SquaredDistanceTo(before[figure.Victim]) <= reach * reach;
    }

    /// <summary>From middle to middle.</summary>
    private static long ReachOf(BattleSquad squad, BattleSquad other) => squad.Unit.Melee.Reach + squad.Unit.Radius + other.Unit.Radius;

    /// <summary>
    /// What is left of a push for somebody who fights: it never takes them out of reach of their enemy. Whoever is swarmed steps back
    /// by themselves from time to time.
    /// </summary>
    private (int X, int Y) Withstand(BattleSquad squad, BattleFigure figure, (int X, int Y) push, BattlePoint[] before)
    {
        BattlePoint from = before[figure.Id];
        BattlePoint enemy = before[figure.Victim];
        (int X, int Y) back = figure.StandingMs % GroundMs >= GroundMs - StepBackMs ? StepBack(squad, figure, before) : default;
        BattlePoint to = new(from.X + push.X + back.X, from.Y + push.Y + back.Y);
        long reach = ReachOf(squad, _squadOfFigure[figure.Victim]) - SafeReach;
        long distance = FixedMath.Sqrt(to.SquaredDistanceTo(enemy));
        return distance <= reach
            ? (to.X - from.X, to.Y - from.Y)
            : (enemy.X - from.X + (int)((to.X - enemy.X) * reach / distance), enemy.Y - from.Y + (int)((to.Y - enemy.Y) * reach / distance));
    }

    /// <summary>
    /// The way back from enemies who are too many, with the face to them. Nobody does that for enemies who are much lighter, and
    /// nobody who is surrounded, or has somebody behind them, can.
    /// </summary>
    private (int X, int Y) StepBack(BattleSquad squad, BattleFigure figure, BattlePoint[] before)
    {
        BattlePoint from = before[figure.Id];
        int friends = 1;
        int enemies = 0;
        long x = 0;
        long y = 0;
        for (int id = 0; id < before.Length; id++)
        {
            BattleSquad other = _squadOfFigure[id];
            long reach = ReachOf(squad, other);
            long squared = before[id].SquaredDistanceTo(from);
            if (id == figure.Id || !_figures[id].IsAlive || other.HasEscaped || squared > reach * reach || IsMuchHeavier(squad, other))
            {
                continue;
            }

            if (other.Side == squad.Side)
            {
                friends++;
                continue;
            }

            enemies++;
            long distance = Math.Max(1, FixedMath.Sqrt(squared));
            x += (from.X - before[id].X) * BattlePoint.Tile / distance;
            y += (from.Y - before[id].Y) * BattlePoint.Tile / distance;
        }

        // Enemies all around cancel each other out.
        long length = FixedMath.Sqrt((x * x) + (y * y));
        if (enemies < Swarm * friends || length < BattlePoint.Tile)
        {
            return default;
        }

        (int X, int Y) step = ((int)(x * Stride(squad) / length), (int)(y * Stride(squad) / length));
        BattlePoint to = new(from.X + step.X, from.Y + step.Y);
        return _figures.Exists(other => other != figure && other.IsAlive && IsInTheWay(other)) ? default : step;

        bool IsInTheWay(BattleFigure other)
        {
            BattleSquad others = _squadOfFigure[other.Id];
            long touch = (squad.Unit.Radius + others.Unit.Radius) * Shoulders / 100;
            long squared = to.SquaredDistanceTo(before[other.Id]);
            return !others.HasEscaped && squared < touch * touch && squared < from.SquaredDistanceTo(before[other.Id]);
        }
    }
}
