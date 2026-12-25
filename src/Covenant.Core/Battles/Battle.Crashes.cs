using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <content>
/// Large creatures who are hemmed in crash through whoever is much lighter, as riders do, but from where they stand. A spear that
/// stands ready ends that like a charge, and so does a body that is not much lighter. Afterwards they turn and fight on.
/// </content>
public sealed partial class Battle
{
    /// <summary>For so long a creature strikes at those around it before it has had enough of them.</summary>
    private const int EnoughMs = 1500;

    /// <summary>It does not do it for fewer than this, unless somebody has told it to go where they stand.</summary>
    private const int LeastInTheWay = 2;

    /// <summary>After it has found no way out it does not look again for so long.</summary>
    private const int NoWayMs = 1000;

    /// <summary>A direction is a way of this length.</summary>
    private const int Pace = BattlePoint.Tile;

    /// <summary>Whoever is in the way is thrown this much farther to the side than they already stand.</summary>
    private const int SideStep = BattlePoint.Tile / 2;

    /// <summary>The directions in which it can run are 22.5 degrees apart. These are the cosine and the sine of one step, two and so on, in basis points.</summary>
    private static readonly (int Cosine, int Sine)[] Turns = [(10_000, 0), (9239, 3827), (7071, 7071), (3827, 9239), (0, 10_000), (-3827, 9239), (-7071, 7071), (-9239, 3827), (-10_000, 0)];

    /// <summary>Somebody who was sent somewhere breaks out in that direction or one step beside it, and not back.</summary>
    private const int TurnsOfWalkers = 1;

    /// <summary>Whether a large creature is running through a crowd.</summary>
    public static bool IsCrashing(BattleFigure figure) => figure is { IsAlive: true, Crash.IsRunning: true };

    /// <summary>Goes on with breaking out, or begins with it if it is time.</summary>
    /// <returns>Where the figure is after this tick. Null while it does something else.</returns>
    private BattlePoint? BreakOut(BattleSquad squad, BattleFigure figure, int quarry, bool isWalking, bool isInterrupted, BattlePoint[] before)
    {
        if (figure.Crash is not { } crash || squad.Unit.Crash is not { } def)
        {
            return null;
        }

        BattlePoint from = before[figure.Id];
        crash.PauseMs = Math.Max(0, crash.PauseMs - TickMs);
        if (isInterrupted || squad.Told.Kind == OrderKind.Hold)
        {
            // Whatever throws it off its feet stops it, and so does an order to stay.
            crash.HemmedMs = 0;
            if (crash.Left > 0)
            {
                EndCrash(crash, def);
            }

            return null;
        }

        if (crash.IsRunning)
        {
            figure.StandingMs = 0;
            return Fly(figure, RunThrough(squad, figure, crash, def, before));
        }

        if (crash.IsLeaning || BeginsCrash(squad, figure, crash, def, quarry, isWalking, before))
        {
            crash.LeanMs = Math.Max(0, crash.LeanMs - TickMs);
            figure.StandingMs = 0;
            return Fly(figure, from);
        }

        return null;
    }

    /// <summary>However it ends, and even if those in the way have used up all of it, the pause comes afterwards.</summary>
    private static void EndCrash(BattleCrash crash, CrashDef def) => (crash.Left, crash.LeanMs, crash.PauseMs) = (0, 0, def.PauseMs);

    private bool BeginsCrash(BattleSquad squad, BattleFigure figure, BattleCrash crash, CrashDef def, int quarry, bool isWalking, BattlePoint[] before)
    {
        if (crash.PauseMs > 0 || squad.Order.Kind == OrderKind.Cast)
        {
            return false;
        }

        int around = LighterAround(squad, figure, before);
        crash.HemmedMs = around >= def.Enemies ? crash.HemmedMs + TickMs : 0;
        bool isSent = isWalking && !figure.HasArrived;
        if (isSent ? around == 0 : crash.HemmedMs < EnoughMs)
        {
            return false;
        }

        int run = isSent ? RunOf(squad, def, before[figure.Id]) : def.Run;
        if (run == 0 || WayOut(squad, figure, run, quarry, isSent, before) is not { } way)
        {
            (crash.PauseMs, crash.HemmedMs) = (NoWayMs, 0);
            return false;
        }

        (crash.Left, crash.LeanMs, crash.HemmedMs) = (run, def.LeanMs, 0);

        // It draws back as for a blow, and strikes as soon as it is through.
        figure.Cooldown = def.LeanMs;
        figure.Heading = way;
        figure.Trampled.Clear();
        _events.Add(new CrashBegun(figure.Id));
        return true;
    }

    /// <summary>
    /// How far somebody runs who was sent somewhere. They do not run past that place and then walk back, and 0 says that they are too
    /// close to it to run at all.
    /// </summary>
    private static int RunOf(BattleSquad squad, CrashDef def, BattlePoint from)
    {
        long left = squad.Order.Kind == OrderKind.Retreat ? def.Run : FixedMath.Sqrt(from.SquaredDistanceTo(squad.Order.Destination));
        return left < def.Run / 2 ? 0 : (int)Math.Min(def.Run, left);
    }

    /// <summary>How many enemies can strike at a figure who are so much lighter that they could not stop it.</summary>
    private int LighterAround(BattleSquad squad, BattleFigure figure, BattlePoint[] before)
    {
        int found = 0;
        foreach (BattleSquad others in _squads)
        {
            if (others.Side == squad.Side || !others.IsActive || others.IsHidden || !IsMuchHeavier(squad, others))
            {
                continue;
            }

            long reach = ReachOf(others, squad);
            foreach (BattleFigure other in others.FigureList)
            {
                found += other.IsAlive && before[other.Id].SquaredDistanceTo(before[figure.Id]) <= reach * reach ? 1 : 0;
            }
        }

        return found;
    }

    /// <summary>
    /// The direction in which it hits the most, comes free, and is closer to the enemy whom it is after. Whoever was sent somewhere
    /// goes there and nowhere else. Null if there is no way at all, or hardly anybody in it.
    /// </summary>
    private (int X, int Y)? WayOut(BattleSquad squad, BattleFigure figure, int run, int quarry, bool isSent, BattlePoint[] before)
    {
        BattlePoint from = before[figure.Id];
        BattlePoint? goal = isSent ? WalkingGoal(squad, figure, from) : quarry >= 0 ? _squads[quarry].Centre : null;
        if (isSent && goal is null)
        {
            return null;
        }

        (int X, int Y) ahead = goal is { } to && to != from ? WayTo(from, to) : (squad.Side == Attacker ? Pace : -Pace, 0);
        (int best, (int X, int Y)? found) = (0, null);

        // The first of two that are just as good wins.
        for (int number = 0; number < (2 * Turns.Length) - 1 && (!isSent || number <= 2 * TurnsOfWalkers); number++)
        {
            (int X, int Y) way = Turned(ahead, figure, number);
            int score = ScoreOf(squad, figure, run, way, before, isSent ? 1 : LeastInTheWay);
            score += score > 0 && quarry >= 0 && number <= 2 ? 1 : 0;
            (best, found) = score > best ? (score, way) : (best, found);
        }

        return found;
    }

    /// <summary>The direction from one place to another.</summary>
    private static (int X, int Y) WayTo(BattlePoint from, BattlePoint to)
    {
        (long x, long y) = (to.X - from.X, to.Y - from.Y);
        long length = FixedMath.Sqrt((x * x) + (y * y));
        return ((int)(x * Pace / length), (int)(y * Pace / length));
    }

    /// <summary>
    /// A direction and those beside it, by their number: 0 for the direction itself, 1 and 2 for one step to either side of it, 3 and 4
    /// for two. Half of all figures look to the left first and half to the right.
    /// </summary>
    private static (int X, int Y) Turned((int X, int Y) ahead, BattleFigure figure, int number)
    {
        (int cosine, int sine) = Turns[(number + 1) / 2];
        sine *= figure.Id % 2 == number % 2 ? 1 : -1;
        return (((ahead.X * cosine) - (ahead.Y * sine)) / FixedMath.Whole, ((ahead.X * sine) + (ahead.Y * cosine)) / FixedMath.Whole);
    }

    /// <summary>
    /// How good a direction is: two for everybody in the way, and one less for everybody around the place where the run ends. 0 where it
    /// cannot go: off the field, into a rock, into somebody heavy, or over its own friends.
    /// </summary>
    private int ScoreOf(BattleSquad squad, BattleFigure figure, int run, (int X, int Y) way, BattlePoint[] before, int least)
    {
        BattlePoint from = before[figure.Id];
        BattlePoint to = new(from.X + (int)((long)way.X * run / Pace), from.Y + (int)((long)way.Y * run / Pace));
        if (Arena.Clamp(to) != to || !Arena.IsClearLine(from, to))
        {
            return 0;
        }

        (int met, int around) = (0, 0);
        foreach (BattleSquad others in _squads)
        {
            if (!others.IsActive || !CanSee(squad.Side, others))
            {
                continue;
            }

            bool isFriend = others.Side == squad.Side;
            long touch = squad.Unit.Radius + others.Unit.Radius;
            long reach = ReachOf(others, squad);
            foreach (BattleFigure other in others.FigureList)
            {
                if (!other.IsAlive || other.Id == figure.Id)
                {
                    continue;
                }

                BattlePoint at = before[other.Id];
                (long along, long across) = Along(from, at, way);
                bool isInTheWay = along > 0 && along <= run + touch && Math.Abs(across) <= touch * 3 / 4;
                if (isInTheWay && (isFriend || !IsMuchHeavier(squad, others)))
                {
                    return 0;
                }

                met += isInTheWay ? 1 : 0;
                around += !isInTheWay && !isFriend && at.SquaredDistanceTo(to) <= reach * reach ? 1 : 0;
            }
        }

        return met < least ? 0 : Math.Max(1, (2 * met) - around);
    }

    /// <summary>How far a point lies ahead in a direction, and how far to one side of it.</summary>
    private static (long Along, long Across) Along(BattlePoint from, BattlePoint at, (int X, int Y) way)
    {
        long x = at.X - from.X;
        long y = at.Y - from.Y;
        return (((x * way.X) + (y * way.Y)) / Pace, ((x * way.Y) - (y * way.X)) / Pace);
    }

    /// <summary>One step of the run. Everybody whom it touches is hit once, and takes some of the way that is left, as from the momentum of a rider.</summary>
    private BattlePoint RunThrough(BattleSquad squad, BattleFigure figure, BattleCrash crash, CrashDef def, BattlePoint[] before)
    {
        BattlePoint from = before[figure.Id];
        if (RunsIntoSpear(squad, figure, before, FixedMath.Whole))
        {
            EndCrash(crash, def);
            return from;
        }

        foreach (BattleSquad others in _squads)
        {
            if (others.Side == squad.Side || !others.IsActive)
            {
                continue;
            }

            long touch = squad.Unit.Radius + others.Unit.Radius;
            foreach (BattleFigure victim in others.FigureList)
            {
                if (!victim.IsAlive || figure.Trampled.Contains(victim.Id) || from.SquaredDistanceTo(before[victim.Id]) > touch * touch || !IsAhead(figure, from, before[victim.Id]))
                {
                    continue;
                }

                _hits.Add(new PendingHit(figure.Id, victim.Id, squad.Impact, HitKind.Impact));
                figure.Interruptions = 0;
                figure.Trampled.Add(victim.Id);
                if (!IsMuchHeavier(squad, others))
                {
                    EndCrash(crash, def);
                    return from;
                }

                crash.Left -= FixedMath.ApplyBasisPoints(def.Run, FixedMath.MulDiv(_rules.Charge.Drain, others.Toughness, squad.Toughness));
            }
        }

        // A spell that slows it slows this, too.
        int stride = Math.Min(crash.Left, FixedMath.MulDiv(def.Speed, squad.Speed, squad.Unit.Speed) / TicksPerSecond);
        BattlePoint to = Arena.Clamp(new BattlePoint(from.X + (int)((long)figure.Heading.X * stride / Pace), from.Y + (int)((long)figure.Heading.Y * stride / Pace)));
        if (stride <= 0 || !Arena.IsClearLine(from, to))
        {
            EndCrash(crash, def);
            return from;
        }

        if (crash.Left <= stride)
        {
            EndCrash(crash, def);
            return to;
        }

        crash.Left -= stride;
        return to;
    }

    /// <summary>
    /// From where a hit throws somebody. That is where the attacker stands, but whoever is in the way of a crashing creature goes
    /// more to the side than ahead of it, or it would run into them again and again. In a burst everybody flies outwards.
    /// </summary>
    private BattlePoint OriginOf(PendingHit hit, BattleFigure victim)
    {
        if (hit.From is { } place)
        {
            return place;
        }

        BattleFigure attacker = _figures[hit.By];
        if (hit.Kind != HitKind.Impact || attacker.Crash is null)
        {
            return attacker.Position;
        }

        (long along, long across) = Along(attacker.Position, victim.Position, attacker.Heading);
        across += across > 0 || (across == 0 && victim.Id % 2 == 0) ? SideStep : -SideStep;
        return new BattlePoint(
            victim.Position.X - (int)(((attacker.Heading.X * along / 2) + (attacker.Heading.Y * across)) / Pace),
            victim.Position.Y - (int)(((attacker.Heading.Y * along / 2) - (attacker.Heading.X * across)) / Pace));
    }
}
