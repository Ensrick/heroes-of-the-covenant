using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <content>
/// How bodies make room for each other. Nobody stands inside of somebody else for long, but it is whoever comes that has to stand
/// elsewhere: walking into somebody of about the same mass who stands and fights does not move them.
/// </content>
public sealed partial class Battle
{
    /// <summary>Somebody is much heavier than another one if they have this many percent of their mass.</summary>
    private const int MuchHeavier = 150;

    /// <summary>
    /// Two who both stand may be this close, in percent of their two radii. Without it a crowd around an enemy would never come to
    /// rest.
    /// </summary>
    private const int Shoulders = 90;

    /// <summary>Whoever waits behind a friend goes one step to the side for so many that the friend holds them back.</summary>
    private const int Aside = 4;

    /// <summary>Nobody is moved closer than this to the end of their own reach, so that an enemy who shifts a little is not lost.</summary>
    private const int SafeReach = 50;

    /// <summary>Somebody gives ground to so many enemies for each of their own side.</summary>
    private const int Swarm = 3;

    /// <summary>How often somebody who is swarmed steps back, and how long such a step takes.</summary>
    private const int GroundMs = 2000;
    private const int StepBackMs = 150;

    /// <summary>Who stood in one place when the tick began, or was not able to go anywhere. Everybody else is on their way.</summary>
    private readonly bool[] _stands;

    /// <summary>Who of them stood and fought hand to hand.</summary>
    private readonly bool[] _fights;

    /// <summary>Everybody who is on the field, and how far the widest of them reaches from their middle.</summary>
    private readonly FigureGrid _grid;
    private int _widest;

    /// <summary>How far the longest spear reaches that can stop a charge, from the middle of whoever holds it.</summary>
    private int _longestSpear;

    /// <summary>Nobody falls or leaves before everybody has acted, so this holds for the whole tick.</summary>
    private void FillGrid(BattlePoint[] before)
    {
        (_widest, _longestSpear) = (0, 0);
        _grid.Clear(before.Length);
        foreach (BattleSquad squad in _squads)
        {
            if (!squad.IsActive)
            {
                continue;
            }

            _widest = Math.Max(_widest, squad.Unit.Radius);
            _longestSpear = squad.Unit.Braces ? Math.Max(_longestSpear, squad.Unit.Radius + squad.Unit.Melee.Reach) : _longestSpear;
            foreach (BattleFigure figure in squad.FigureList)
            {
                if (figure.IsAlive)
                {
                    _grid.Add(figure.Id, squad.Side, before[figure.Id]);
                }
            }
        }
    }

    private static bool Stands(BattleFigure figure) => figure.StandingMs > 0 || figure.IsInterrupted;

    private bool FightsHandToHand(BattleFigure figure)
    {
        if (figure.StandingMs == 0 || figure.Victim < 0)
        {
            return false;
        }

        long reach = ReachOf(_squadOfFigure[figure.Id], _squadOfFigure[figure.Victim]);
        return figure.Position.SquaredDistanceTo(_figures[figure.Victim].Position) <= reach * reach;
    }

    /// <summary>
    /// Where the bodies around a figure push it in this tick, or where it steps back from a swarm. A push is weaker than a step even
    /// along both axes, so it slows whoever walks but does not stop them. Only friends in a fight stop whoever joins it.
    /// </summary>
    /// <param name="isJoining">
    /// Whether it wants to join a fight. Only friends who stand in that fight stop it, so it waits behind them until there is room,
    /// or walks around them. Without that they would end up in one place. This cannot jam, because those in front fight on.
    /// </param>
    private ((int X, int Y) Push, (int X, int Y) Stop) PushFromBodies(BattleSquad squad, BattleFigure figure, BattlePoint[] before, bool isJoining)
    {
        BattlePoint from = before[figure.Id];
        bool isCharging = IsCharging(figure);
        bool stands = _stands[figure.Id];
        (long X, long Y) slows = default;
        (long X, long Y) stops = default;

        // Enemies in the way of a charge use up its momentum instead.
        foreach (int id in _grid.Near(from, squad.Unit.Radius + _widest, isCharging ? squad.Side : null))
        {
            if (id == figure.Id)
            {
                continue;
            }

            BattleSquad other = _squadOfFigure[id];
            long wanted = squad.Unit.Radius + other.Unit.Radius;
            long squared = before[id].SquaredDistanceTo(from);
            if (squared >= wanted * wanted)
            {
                continue;
            }

            long distance = FixedMath.Sqrt(squared);
            bool isInFront = isJoining && _fights[id] && other.Side == squad.Side;
            wanted = isInFront || (stands && _stands[id]) ? wanted * Shoulders / 100 : wanted;
            long strength = Math.Max(0, wanted - distance) * YieldOf(squad, stands, other, _stands[id]) / 4;
            (long X, long Y) away = distance == 0
                ? (0, id < figure.Id ? strength : -strength)
                : ((from.X - before[id].X) * strength / distance, (from.Y - before[id].Y) * strength / distance);
            if (isInFront)
            {
                // A little to one side, too, or somebody exactly behind a friend would wait there and never walk around them.
                int aside = figure.Id % 2 == 0 ? Aside : -Aside;
                stops = (stops.X + away.X - (away.Y / aside), stops.Y + away.Y + (away.X / aside));
            }
            else
            {
                slows = (slows.X + away.X, slows.Y + away.Y);
            }
        }

        int stride = Stride(squad);
        (int X, int Y) push = Limited(slows, stride / 2);
        if (stands)
        {
            return (Withstand(squad, figure, push, before), default);
        }

        return (push, Limited(stops, stride));

        static (int X, int Y) Limited((long X, long Y) push, int limit) => ((int)Math.Clamp(push.X, -limit, limit), (int)Math.Clamp(push.Y, -limit, limit));
    }

    /// <summary>
    /// How many quarters of the room that is missing between two bodies the first of them makes in a tick. Whoever comes makes room
    /// for whoever stands, unless they are much heavier. Friends who stand let them in and make some room, too, or many of them would
    /// end up in one place. If both come or both stand, they make the same room.
    /// </summary>
    private static int YieldOf(BattleSquad squad, bool stands, BattleSquad other, bool otherStands)
    {
        const int Some = 1;
        const int More = 2;
        if (IsMuchHeavier(squad, other) || IsMuchHeavier(other, squad))
        {
            return IsMuchHeavier(other, squad) ? More : 0;
        }

        return stands == otherStands ? Some : !stands ? More : squad.Side == other.Side ? Some : 0;
    }

    internal static bool IsMuchHeavier(BattleSquad squad, BattleSquad other) => squad.Unit.Mass * 100 >= other.Unit.Mass * MuchHeavier;

    /// <summary>
    /// What is left of a push for somebody who stands. Friends behind them do not push them into an enemy, so a crowd cannot push
    /// that enemy either, and nothing takes them out of reach of the one they fight. Whoever is swarmed steps back from time to time.
    /// </summary>
    private (int X, int Y) Withstand(BattleSquad squad, BattleFigure figure, (int X, int Y) push, BattlePoint[] before)
    {
        push = push == default || HasRoom(squad, figure, push, before, besideFriends: false) ? push : default;
        if (figure.Victim < 0 || figure.IsInterrupted)
        {
            return push;
        }

        BattlePoint from = before[figure.Id];
        BattlePoint enemy = before[figure.Victim];
        long reach = ReachOf(squad, _squadOfFigure[figure.Victim]);
        if (from.SquaredDistanceTo(enemy) > reach * reach)
        {
            return push;
        }

        reach -= SafeReach;
        if (figure.StandingMs % GroundMs >= GroundMs - StepBackMs)
        {
            (int X, int Y) back = StepBack(squad, figure, before);
            if (back != default && new BattlePoint(from.X + back.X, from.Y + back.Y).SquaredDistanceTo(enemy) <= reach * reach)
            {
                return back;
            }
        }

        BattlePoint to = new(from.X + push.X, from.Y + push.Y);
        long distance = FixedMath.Sqrt(to.SquaredDistanceTo(enemy));
        return push == default || distance <= reach
            ? push
            : (enemy.X - from.X + (int)((to.X - enemy.X) * reach / distance), enemy.Y - from.Y + (int)((to.Y - enemy.Y) * reach / distance));
    }

    /// <summary>From middle to middle.</summary>
    private static long ReachOf(BattleSquad squad, BattleSquad other) => squad.Unit.Melee.Reach + squad.Unit.Radius + other.Unit.Radius;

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
        foreach (int id in _grid.Near(from, squad.Unit.Melee.Reach + squad.Unit.Radius + _widest, side: null))
        {
            BattleSquad other = _squadOfFigure[id];
            long reach = ReachOf(squad, other);
            long squared = before[id].SquaredDistanceTo(from);
            if (id == figure.Id || squared > reach * reach || IsMuchHeavier(squad, other))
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
        return HasRoom(squad, figure, step, before, besideFriends: true) ? step : default;
    }

    /// <summary>Whether a step brings a figure no closer to anybody who is already as close as two who stand may be.</summary>
    private bool HasRoom(BattleSquad squad, BattleFigure figure, (int X, int Y) step, BattlePoint[] before, bool besideFriends)
    {
        BattlePoint from = before[figure.Id];
        BattlePoint to = new(from.X + step.X, from.Y + step.Y);
        foreach (int id in _grid.Near(to, squad.Unit.Radius + _widest, besideFriends ? null : 1 - squad.Side))
        {
            if (id == figure.Id)
            {
                continue;
            }

            long touch = (squad.Unit.Radius + _squadOfFigure[id].Unit.Radius) * Shoulders / 100;
            long squared = to.SquaredDistanceTo(before[id]);
            if (squared < touch * touch && squared < from.SquaredDistanceTo(before[id]))
            {
                return false;
            }
        }

        return true;
    }
}
