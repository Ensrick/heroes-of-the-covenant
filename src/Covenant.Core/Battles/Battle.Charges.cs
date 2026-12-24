using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <content>
/// Riders gather momentum on a straight run. With enough of it they do not stop for a fight but ride through
/// everyone in the way, until the collisions have used it up. A spear that stands ready ends a charge at once.
/// </content>
public sealed partial class Battle
{
    /// <summary>From this far away a guarding squad sees a charge coming.</summary>
    private const int ChargeWarning = 9 * BattlePoint.Tile;

    /// <summary>Riders whose way leads past the middle of a squad this closely meet it. Two squads next to each other stand farther apart.</summary>
    private const int MeetingWidth = 5 * BattlePoint.Tile / 2;

    /// <summary>Momentum of a rider as a share of a full charge, in basis points. Zero for everyone on foot.</summary>
    public int MomentumShare(BattleFigure figure) =>
        _squadOfFigure[figure.Id].Unit.Charge is { } charge ? FixedMath.MulDiv(figure.Momentum, FixedMath.Whole, charge.RunUp) : 0;

    public bool IsCharging(BattleFigure figure) => MomentumShare(figure) >= _rules.Charge.Least;

    /// <summary>Whether enemy riders are charging towards a squad.</summary>
    public bool IsCharged(BattleSquad squad)
    {
        BattlePoint centre = squad.Centre;
        return _squads.Exists(riders => riders.Unit.Charge is not null && riders.Side != squad.Side && riders.IsActive && riders.FigureList.Exists(rider =>
            rider.IsAlive && IsCharging(rider)
                && rider.Position.SquaredDistanceTo(centre) <= (long)ChargeWarning * ChargeWarning
                && IsAhead(rider, rider.Position, centre)));
    }

    /// <summary>Whether most of a squad would ride into another one if they went straight on, and not only past it.</summary>
    internal static bool IsComingFor(BattleSquad riders, BattleSquad squad)
    {
        BattlePoint centre = squad.Centre;
        return riders.FigureList.Count(rider => rider.IsAlive && WouldMeet(rider)) * 2 > riders.FigureList.Count(rider => rider.IsAlive);

        bool WouldMeet(BattleFigure rider)
        {
            long across = ((centre.X - rider.Position.X) * (long)rider.Heading.Y) - ((centre.Y - rider.Position.Y) * (long)rider.Heading.X);
            long step = FixedMath.Sqrt(((long)rider.Heading.X * rider.Heading.X) + ((long)rider.Heading.Y * rider.Heading.Y));
            return IsAhead(rider, rider.Position, centre) && Math.Abs(across) <= MeetingWidth * step;
        }
    }

    /// <summary>A spearman who has kept his place for a moment and is not busy with anyone else.</summary>
    private bool IsReadyForCharge(BattleFigure figure) =>
        _squadOfFigure[figure.Id].Unit.Braces && !_squadOfFigure[figure.Id].IsHidden && figure.IsAlive && figure.Victim < 0 && figure.StandingMs >= _rules.Charge.BraceMs;

    /// <summary>Within 45 degrees of the direction in which a rider is going.</summary>
    private static bool IsAhead(BattleFigure rider, BattlePoint from, BattlePoint point)
    {
        long x = point.X - from.X;
        long y = point.Y - from.Y;
        long along = (x * rider.Heading.X) + (y * rider.Heading.Y);
        long across = (x * rider.Heading.Y) - (y * rider.Heading.X);
        return along > 0 && Math.Abs(across) <= along;
    }

    /// <summary>
    /// Every step adds to the momentum. A turn keeps the part that points in the new direction, so a wide curve
    /// costs little, and a sharp one almost everything. Without a step nothing is left. A slow ride beside others gives none.
    /// </summary>
    private void GatherMomentum(BattleSquad squad, BattleFigure rider, (int X, int Y) step)
    {
        if (squad.Unit.Charge is not { } charge)
        {
            return;
        }

        (int X, int Y) last = rider.Heading;
        long squared = ((long)step.X * step.X) + ((long)step.Y * step.Y);
        long lastSquared = ((long)last.X * last.X) + ((long)last.Y * last.Y);
        long along = ((long)step.X * last.X) + ((long)step.Y * last.Y);
        int kept = along > 0 ? FixedMath.MulDiv(rider.Momentum, along, FixedMath.Sqrt(squared * lastSquared)) : 0;
        rider.Momentum = IsInStep(squad) ? 0 : Math.Min(charge.RunUp, kept + (int)FixedMath.Sqrt(squared));
        rider.Heading = step;
        if (!IsCharging(rider))
        {
            rider.Trampled.Clear();
        }
    }

    /// <summary>Hits everyone whom a charging rider touches, each of them once.</summary>
    /// <returns>Whether the rider has enough momentum left to ride on.</returns>
    private bool RideDown(BattleSquad squad, BattleFigure rider, BattlePoint[] before)
    {
        if (squad.Unit.Charge is not { } charge || !IsCharging(rider) || RunsIntoSpear(squad, rider, before, MomentumShare(rider)))
        {
            return false;
        }

        // Each of them takes some of the momentum, so it matters who comes first.
        Span<int> close = _grid.Near(before[rider.Id], squad.Unit.Radius + _widest, 1 - squad.Side);
        close.Sort();
        foreach (int victim in close)
        {
            BattleSquad others = _squadOfFigure[victim];
            long touch = squad.Unit.Radius + others.Unit.Radius;
            if (rider.Trampled.Contains(victim) || before[rider.Id].SquaredDistanceTo(before[victim]) > touch * touch)
            {
                continue;
            }

            int share = MomentumShare(rider);
            _hits.Add(new PendingHit(rider.Id, victim, FixedMath.ApplyBasisPoints(squad.Impact, share), HitKind.Impact, share));
            rider.Interruptions = 0;
            rider.Trampled.Add(victim);
            int drained = FixedMath.MulDiv(_rules.Charge.Drain, others.Toughness, squad.Toughness);
            rider.Momentum = Math.Max(0, rider.Momentum - FixedMath.ApplyBasisPoints(charge.RunUp, drained));
            if (!IsCharging(rider))
            {
                rider.Momentum = 0;
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The rider stops at the length of the spear and pays for its own momentum. The spearman is busy with
    /// this rider from then on, so every spear stops only one.
    /// </summary>
    /// <param name="share">Its momentum, as a share of a full charge.</param>
    private bool RunsIntoSpear(BattleSquad squad, BattleFigure rider, BattlePoint[] before, int share)
    {
        // Of several spears it is the first one in the list.
        BattlePoint from = before[rider.Id];
        int found = -1;
        foreach (int id in _grid.Near(from, squad.Unit.Radius + _longestSpear, 1 - squad.Side))
        {
            UnitDef unit = _squadOfFigure[id].Unit;
            long touch = squad.Unit.Radius + unit.Radius + unit.Melee.Reach;
            if (_figures[id].IsBraced && (found < 0 || id < found) && from.SquaredDistanceTo(before[id]) <= touch * touch && IsAhead(rider, from, before[id]))
            {
                found = id;
            }
        }

        if (found < 0)
        {
            return false;
        }

        BattleFigure spearman = _figures[found];
        int strength = FixedMath.ApplyBasisPoints(_rules.Charge.BraceDamage, share);
        _hits.Add(new PendingHit(found, rider.Id, FixedMath.ApplyBasisPoints(_squadOfFigure[found].MeleeAttack, strength), HitKind.Spear));
        spearman.Interruptions = 0;
        spearman.IsBraced = false;
        rider.Momentum = 0;
        return true;
    }

    /// <summary>
    /// Whom a charge goes for: the closest of the quarry, but after the first collision only someone new who
    /// is still ahead. Null when there is nobody left, which ends the charge.
    /// </summary>
    private BattlePoint? ChargeGoal(BattleFigure rider, int quarry, BattlePoint[] before)
    {
        if (rider.Trampled.Count == 0)
        {
            return ChaseGoal(rider, quarry, before);
        }

        BattlePoint from = before[rider.Id];
        BattlePoint? found = null;
        foreach (BattleFigure victim in _squads[quarry].FigureList)
        {
            BattlePoint at = before[victim.Id];
            if (victim.IsAlive && !rider.Trampled.Contains(victim.Id) && IsAhead(rider, from, at)
                && (found is not { } best || from.SquaredDistanceTo(at) < from.SquaredDistanceTo(best)))
            {
                found = at;
            }
        }

        return found;
    }

    /// <summary>Moves a thrown figure on by half of the way that is left, unless something is in between.</summary>
    private BattlePoint Fly(BattleFigure figure, BattlePoint from)
    {
        (int X, int Y) step = (figure.Thrown.X / 2, figure.Thrown.Y / 2);
        if (step == default)
        {
            figure.Thrown = default;
            return from;
        }

        figure.Thrown = (figure.Thrown.X - step.X, figure.Thrown.Y - step.Y);
        BattlePoint to = Arena.Clamp(new BattlePoint(from.X + step.X, from.Y + step.Y));
        return Arena.IsClearLine(from, to) ? to : from;
    }
}
