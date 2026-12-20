using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <content>Where figures go, and how they get there.</content>
public sealed partial class Battle
{
    /// <summary>
    /// Where a moving or retreating figure heads next. It follows the distance field until it can walk
    /// straight to its place in the formation, and from then on only goes there. A push is always weaker
    /// than a step, so every figure arrives, however closely they crowd.
    /// </summary>
    private BattlePoint? WalkingGoal(BattleSquad squad, BattleFigure figure, BattlePoint from)
    {
        if (squad.Order.Kind == OrderKind.Retreat)
        {
            BattlePoint? next = NextCell(_fieldsToEdges[squad.Side], from);
            figure.HasArrived = next is null;
            return next;
        }

        figure.Place ??= FindPlace(squad, figure, from);
        if (figure.Place is not { } place)
        {
            return NextCell(_fieldsToPoints[squad.Index], from);
        }

        long stride = Stride(squad);
        figure.HasArrived = from.SquaredDistanceTo(place) <= stride * stride || !Arena.IsClearLine(from, place);
        return place;
    }

    /// <summary>The figure's own place at the destination, or null while there is no straight way to it yet.</summary>
    private BattlePoint? FindPlace(BattleSquad squad, BattleFigure figure, BattlePoint from)
    {
        BattlePoint destination = squad.Order.Destination;
        int inward = squad.Side == Attacker ? 1 : -1;
        BattlePoint place = Arena.Clamp(FormationPlace(destination, figure.Slot, squad.FigureList.Count, squad.Unit.Radius, inward));
        int[] field = _fieldsToPoints[squad.Index];
        if (field[Arena.IndexOf(from.Cell)] <= FormingDistance && Arena.IsClearLine(from, place))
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
    private static int Stride(BattleSquad squad) => squad.Unit.Speed / TicksPerSecond;

    /// <summary>The same with the momentum of a rider.</summary>
    private int Stride(BattleSquad squad, BattleFigure figure)
    {
        int extra = FixedMath.ApplyBasisPoints(_rules.Charge.Speed, MomentumShare(figure));
        return FixedMath.ApplyBasisPoints(squad.Unit.Speed, FixedMath.Whole + extra) / TicksPerSecond;
    }

    private BattlePoint Walk(BattleSquad squad, BattleFigure figure, BattlePoint[] before, BattlePoint? goal)
    {
        BattlePoint from = before[figure.Id];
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

        // Bodies only nudge each other. Terrain alone can stop a figure, so squads never jam.
        (int pushX, int pushY) = PushFromNeighbours(squad, figure, before);
        BattlePoint? to = FirstOpen(from, (stepX + pushX, stepY + pushY), (stepX, stepY));
        GatherMomentum(squad, figure, to is null ? default : (stepX, stepY));
        return to ?? FirstOpen(from, (stepX + pushX, 0), (0, stepY + pushY)) ?? from;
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

    private (int X, int Y) PushFromNeighbours(BattleSquad squad, BattleFigure figure, BattlePoint[] before)
    {
        BattlePoint from = before[figure.Id];
        bool isCharging = IsCharging(figure);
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
            long strength = (wanted - distance) / 4;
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

        // Weaker than a step even when it pushes along both axes, so it slows a figure but never stops it.
        int limit = Stride(squad) / 2;
        return ((int)Math.Clamp(x, -limit, limit), (int)Math.Clamp(y, -limit, limit));
    }
}
