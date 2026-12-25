using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <content>
/// Shots that burst where they come down: whom they reach, at whom somebody throws them, and where they land when they miss.
/// Nothing here happens to anybody whose enemies have no <see cref="BurstDef"/>.
/// </content>
public sealed partial class Battle
{
    /// <summary>A shot that misses comes down so far from where the one stood that it was meant for.</summary>
    private const int MissesBy = 3 * BattlePoint.Tile / 2;

    /// <summary>
    /// For whoever has been asked about in this tick: how many of their side a burst on them would reach. Everybody who throws the
    /// same at that side gets the same answer, so nobody has to count twice.
    /// </summary>
    private readonly Dictionary<(int Side, BurstDef Burst), int[]> _crowds = [];
    private readonly List<int> _inRange = [];
    private int _crowdsOfTick = -1;

    /// <summary>
    /// Whether a squad shoots for as long as it can keep the enemy away. Large creatures do not: they throw what they have at
    /// whoever comes, but a fight is what they are there for.
    /// </summary>
    internal static bool KeepsItsDistance(BattleSquad squad) => squad.HasShotsLeft && !squad.FightsHandToHand && !StrikesEverybody(squad.Unit);

    /// <summary>See <see cref="PointValue.WhomABurstHits"/>.</summary>
    internal int WhomABurstHits(UnitDef unit) => PointValue.WhomABurstHits(_rules, unit);

    /// <summary>Whether a hit comes from a shot that bursts. Such a shot reaches everybody by itself, so nothing of it carries over after a kill.</summary>
    private static bool IsOfBurst(PendingHit hit, UnitDef attacker) => hit.Kind == HitKind.Burst || (hit.Kind == HitKind.Shot && attacker.Ranged?.Burst is not null);

    /// <summary>Everybody alive on a side whom a burst reaches, the closest first. It also reaches whoever hides there.</summary>
    internal List<int> ReachedBy(BattlePoint place, int side, BurstDef burst)
    {
        List<(long Distance, int Figure)> reached = [];
        if (Arena.IsOpen(place))
        {
            foreach (int id in _grid.Near(place, (long)burst.Radius + _widest, side))
            {
                if (IsReached(id, place, burst))
                {
                    reached.Add((place.SquaredDistanceTo(_figures[id].Position), id));
                }
            }
        }

        // The grid finds them in any order, and two can be just as far away.
        reached.Sort();
        return [.. reached.Select(one => one.Figure)];
    }

    /// <summary>Whether the body of a figure touches the circle of a burst, and no rock lies between.</summary>
    private bool IsReached(int figure, BattlePoint place, BurstDef burst)
    {
        BattlePoint at = _figures[figure].Position;
        long reach = burst.Radius + _squadOfFigure[figure].Unit.Radius;
        return place.SquaredDistanceTo(at) <= reach * reach && Arena.IsClearLine(place, at);
    }

    /// <summary>
    /// The enemy in range around whom most others stand, of all whom somebody sees. Of those who are as good it is the one whom the
    /// figure has aimed at last, so that nobody turns to and fro between two crowds, and otherwise the closest.
    /// </summary>
    private int BestVictim(BattleSquad squad, BattleFigure figure, BurstDef burst, int quarry, bool quarryOnly, BattlePoint[] before)
    {
        BattlePoint from = before[figure.Id];
        int reach = squad.Range + squad.Unit.Radius;
        _inRange.Clear();
        if (quarryOnly && quarry >= 0)
        {
            _inRange.AddRange(_squads[quarry].FigureList.Where(enemy => enemy.IsAlive).Select(enemy => enemy.Id));
        }
        else
        {
            _inRange.AddRange(_grid.Near(from, (long)reach + _widest, 1 - squad.Side));
        }

        (int Others, bool IsLast, long Closer, int Before)? best = null;
        int found = -1;
        foreach (int id in _inRange)
        {
            long distance = from.SquaredDistanceTo(before[id]);
            long limit = reach + _squadOfFigure[id].Unit.Radius;
            if (distance > limit * limit || _squadOfFigure[id].IsHidden)
            {
                continue;
            }

            (int, bool, long, int) worth = (CrowdAround(id, burst), id == figure.LastVictim, -distance, -id);
            if (best is not { } most || worth.CompareTo(most) > 0)
            {
                (best, found) = (worth, id);
            }
        }

        return found;
    }

    /// <summary>
    /// How many of its side a burst on a figure reaches, with that one. Nobody can count on whoever hides among them, and a shot that
    /// goes there would give them away.
    /// </summary>
    private int CrowdAround(int figure, BurstDef burst)
    {
        if (_crowdsOfTick != Tick)
        {
            _crowds.Clear();
            _crowdsOfTick = Tick;
        }

        int side = _squadOfFigure[figure].Side;
        if (!_crowds.TryGetValue((side, burst), out int[]? crowds))
        {
            _crowds[(side, burst)] = crowds = new int[_figures.Count];
        }

        if (crowds[figure] == 0)
        {
            BattlePoint place = _figures[figure].Position;
            foreach (int id in _grid.Near(place, (long)burst.Radius + _widest, side))
            {
                crowds[figure] += !_squadOfFigure[id].IsHidden && IsReached(id, place, burst) ? 1 : 0;
            }
        }

        return crowds[figure];
    }

    /// <summary>Where a shot comes down that misses somebody who stands there: beside them, in one of 16 directions.</summary>
    private BattlePoint PlaceOfMiss(BattlePoint meant)
    {
        const int Around = 16;
        int turn = _rng.Next(Around);
        (int cosine, int sine) = Turns[Math.Min(turn, Around - turn)];
        int aside = FixedMath.ApplyBasisPoints(MissesBy, sine);
        return Arena.Clamp(new BattlePoint(meant.X + FixedMath.ApplyBasisPoints(MissesBy, cosine), meant.Y + (turn < Turns.Length ? aside : -aside)));
    }

    /// <summary>
    /// A shot that bursts has come down. The one that it was meant for is hit like by any other shot, if it hits, and everybody else
    /// around the place gets their share. Friends know when to keep away.
    /// </summary>
    private void Burst(Projectile projectile, BurstDef burst)
    {
        BattleSquad shooter = _squadOfFigure[projectile.By];
        BattlePoint place = projectile.Place ?? _figures[projectile.At].Position;
        _events.Add(new ShotBurst(projectile.By, place));
        if (projectile.WillHit)
        {
            _hits.Add(new PendingHit(projectile.By, projectile.At, projectile.Attack, HitKind.Shot));
        }

        int attack = FixedMath.ApplyBasisPoints(projectile.Attack, burst.Share);
        foreach (int victim in ReachedBy(place, 1 - shooter.Side, burst))
        {
            if (!projectile.WillHit || victim != projectile.At)
            {
                NoticeShot(_squadOfFigure[victim], shooter.Index);
                _hits.Add(new PendingHit(projectile.By, victim, attack, HitKind.Burst, burst.Share, From: place));
            }
        }
    }
}
