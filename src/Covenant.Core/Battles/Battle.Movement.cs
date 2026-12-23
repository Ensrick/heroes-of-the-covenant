using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <content>Where figures go, and how they get there.</content>
public sealed partial class Battle
{
    /// <summary>
    /// Where a moving or retreating figure heads next. It follows the distance field until it can walk
    /// straight to its place in the formation, and from then on only goes there.
    /// </summary>
    private BattlePoint? WalkingGoal(BattleSquad squad, BattleFigure figure, BattlePoint from)
    {
        if (squad.Order.Kind == OrderKind.Retreat)
        {
            BattlePoint? next = NextCell(_fieldsToEdges[squad.Side], from);
            figure.HasArrived = next is null;
            return next;
        }

        int[] field = _fieldsToPoints[squad.Index];
        if (field[Arena.IndexOf(from.Cell)] == int.MaxValue)
        {
            // Walled in. It cannot come any closer.
            figure.HasArrived = true;
            return null;
        }

        figure.Place ??= FindPlace(squad, figure, from, field);
        if (figure.Place is not { } place)
        {
            return NextCell(field, from);
        }

        long stride = Stride(squad);
        figure.HasArrived = from.SquaredDistanceTo(place) <= stride * stride;
        return place;
    }

    /// <summary>The figure's own place at the destination, or null while there is no straight way to it yet.</summary>
    private BattlePoint? FindPlace(BattleSquad squad, BattleFigure figure, BattlePoint from, int[] field)
    {
        BattlePoint destination = squad.Order.Destination;
        int inward = squad.Side == Attacker ? 1 : -1;
        BattlePoint place = Arena.Clamp(FormationPlace(destination, figure.Slot, squad.FigureList.Count, squad.Unit.Radius, inward));

        // Whoever advances may meet somebody at any moment, so they walk side by side all the way, and not one behind the other.
        bool isForming = squad.Order.Kind == OrderKind.Advance || field[Arena.IndexOf(from.Cell)] <= FormingDistance;
        if (!figure.IsCutOff && isForming && Arena.IsClearLine(from, place))
        {
            return place;
        }

        // At the end of the field without a way to the own place, the destination itself has to do.
        return NextCell(field, from) is null ? destination : null;
    }

    private BattlePoint? ChaseGoal(BattleFigure figure, int quarry, BattlePoint[] before)
    {
        BattlePoint from = before[figure.Id];
        int nearest = ClosestIn(_squads[quarry], from, (Arena.Width + Arena.Height) * BattlePoint.Tile, before).Figure;
        if (Arena.IsClearLine(from, before[nearest]))
        {
            return before[nearest];
        }

        if (!_fieldsToSquads.TryGetValue(quarry, out int[]? field))
        {
            field = Arena.DistancesTo(_squads[quarry].FigureList.Where(enemy => enemy.IsAlive).Select(enemy => enemy.Position.Cell));
            _fieldsToSquads[quarry] = field;
        }

        return NextCell(field, from);
    }

    private BattlePoint? NextCell(int[] field, BattlePoint from) =>
        Arena.Downhill(field, from.Cell) is { } next ? BattlePoint.CentreOf(next) : null;

    /// <summary>Distance that every figure of a squad covers in one tick at least.</summary>
    private static int Stride(BattleSquad squad) => (IsInStep(squad) ? squad.Pace : squad.Speed) / TicksPerSecond;

    /// <summary>Whether it walks slower than it could, to stay with others.</summary>
    private static bool IsInStep(BattleSquad squad) => squad.Pace > 0 && squad.Pace < squad.Speed;

    /// <summary>The same with the momentum of a rider.</summary>
    private int Stride(BattleSquad squad, BattleFigure figure)
    {
        int extra = FixedMath.ApplyBasisPoints(_rules.Charge.Speed, MomentumShare(figure));
        return IsInStep(squad) ? Stride(squad) : FixedMath.ApplyBasisPoints(squad.Speed, FixedMath.Whole + extra) / TicksPerSecond;
    }

    /// <param name="isWalking">See <see cref="IsWalking"/>.</param>
    private BattlePoint Walk(BattleSquad squad, BattleFigure figure, bool isWalking, BattlePoint[] before, BattlePoint? goal)
    {
        BattlePoint from = before[figure.Id];
        if (squad.Told.Kind == OrderKind.Hold)
        {
            GatherMomentum(squad, figure, default);
            return from;
        }

        int stepX = 0;
        int stepY = 0;
        if (goal is { } target)
        {
            long distance = FixedMath.Sqrt(from.SquaredDistanceTo(target));
            long stride = Math.Min(distance, Stride(squad, figure));
            if (distance > 0)
            {
                stepX = (int)((target.X - from.X) * stride / distance);
                stepY = (int)((target.Y - from.Y) * stride / distance);
            }
        }

        // Bodies only nudge each other. Terrain alone can stop a figure that was sent somewhere, so squads never jam. Whoever only
        // wants to join a fight waits behind friends who are in it, but nobody in the middle of a charge does.
        bool isJoining = goal is not null && !isWalking && squad.Order.Kind != OrderKind.Cast && !IsCharging(figure);
        ((int pushX, int pushY), (int X, int Y) stop) = PushFromBodies(squad, figure, before, isJoining);
        (pushX, pushY) = (pushX + stop.X, pushY + stop.Y);
        BattlePoint? to = goal is not null && isWalking
            ? March(figure, from, (stepX, stepY), (pushX, pushY))
            : FirstOpen(from, (stepX + pushX, stepY + pushY), (stepX, stepY));
        GatherMomentum(squad, figure, to is null ? default : LeftOf((stepX, stepY), stop));
        return to ?? FirstOpen(from, (stepX + pushX, 0), (0, stepY + pushY)) ?? from;
    }

    /// <summary>How much of a step is left for somebody who waits behind others. Nobody gathers momentum on the spot.</summary>
    private static (int X, int Y) LeftOf((int X, int Y) step, (int X, int Y) stop)
    {
        long whole = ((long)step.X * step.X) + ((long)step.Y * step.Y);
        long left = whole + ((long)step.X * stop.X) + ((long)step.Y * stop.Y);
        return left >= whole ? step : left <= 0 ? default : ((int)(step.X * left / whole), (int)(step.Y * left / whole));
    }

    /// <summary>
    /// One step of a figure that was sent somewhere. Pushes are weaker than steps and never take it off its way:
    /// tile by tile it comes closer to the destination, and a clear line to its place stays clear. So every
    /// figure arrives, however closely they crowd.
    /// </summary>
    /// <returns>Null when its place turns out to be out of reach, which can happen once per order.</returns>
    private BattlePoint? March(BattleFigure figure, BattlePoint from, (int X, int Y) step, (int X, int Y) push)
    {
        BattlePoint own = new(from.X + step.X, from.Y + step.Y);
        BattlePoint pushed = Arena.Clamp(new BattlePoint(own.X + push.X, own.Y + push.Y));
        if (IsOnWay(pushed))
        {
            return pushed;
        }

        if (IsOnWay(own))
        {
            return own;
        }

        // The line was clear by less than a rounded step, right at the corner of a rock.
        figure.Place = null;
        figure.IsCutOff = true;
        return null;

        bool IsOnWay(BattlePoint to) => figure is { Place: { } place, IsCutOff: false }
            ? Arena.IsOpen(to) && Arena.IsClearLine(to, place)
            : to.Cell == own.Cell;
    }

    private BattlePoint? FirstOpen(BattlePoint from, params ReadOnlySpan<(int X, int Y)> steps)
    {
        foreach ((int x, int y) in steps)
        {
            BattlePoint to = Arena.Clamp(new BattlePoint(from.X + x, from.Y + y));
            if (Arena.IsOpen(to))
            {
                return to;
            }
        }

        return null;
    }
}
