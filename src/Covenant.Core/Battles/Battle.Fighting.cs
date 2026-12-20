using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <content>Who hits whom, and what that does.</content>
public sealed partial class Battle
{
    /// <summary>
    /// Attacks when someone is in reach. In melee a figure defends itself against anyone near;
    /// a squad ordered to shoot one target closes in on it rather than shooting at others.
    /// </summary>
    private bool TryFight(BattleSquad squad, BattleFigure figure, int quarry, BattlePoint[] before)
    {
        UnitDef unit = squad.Unit;
        figure.Victim = ClosestVictim(squad, figure, quarry, unit.Melee.Reach, quarryOnly: false, before);
        if (figure.Victim >= 0)
        {
            if (figure.Cooldown <= 0)
            {
                figure.Cooldown += unit.Melee.IntervalMs;
                _hits.Add(new PendingHit(figure.Id, figure.Victim, squad.MeleeAttack, HitKind.Blow));
            }

            return true;
        }

        if (unit.Ranged is not { } ranged || figure.ShotsLeft == 0)
        {
            return false;
        }

        bool quarryOnly = squad.Order.Kind == OrderKind.Attack;
        figure.Victim = ClosestVictim(squad, figure, quarry, ranged.Range, quarryOnly, before);
        if (figure.Victim >= 0 && figure.Cooldown <= 0)
        {
            Shoot(squad, figure, ranged, before);
        }

        return figure.Victim >= 0;
    }

    private void Shoot(BattleSquad squad, BattleFigure figure, RangedDef ranged, BattlePoint[] before)
    {
        figure.Cooldown += ranged.IntervalMs;
        figure.ShotsLeft--;
        long distance = FixedMath.Sqrt(before[figure.Id].SquaredDistanceTo(before[figure.Victim]));
        int flight = Math.Max(1, (int)(distance * TicksPerSecond / ranged.ProjectileSpeed));
        bool willHit = _rng.Chance(ranged.Accuracy);
        _projectiles.Add(new Projectile(figure.Id, figure.Victim, squad.RangedAttack, Tick + flight, willHit));
        _events.Add(new ShotFired(figure.Id, figure.Victim, flight, willHit));
        if (squad.FigureList.TrueForAll(member => !member.IsAlive || member.ShotsLeft == 0))
        {
            _events.Add(new SquadOutOfShots(squad.Index));
        }
    }

    /// <summary>The closest enemy figure in reach, taking the quarry first when any of it is in reach.</summary>
    private int ClosestVictim(BattleSquad squad, BattleFigure figure, int quarry, int reach, bool quarryOnly, BattlePoint[] before)
    {
        BattlePoint from = before[figure.Id];
        if (quarry >= 0)
        {
            int preferred = ClosestIn(_squads[quarry], from, reach + squad.Unit.Radius, before).Figure;
            if (preferred >= 0 || quarryOnly)
            {
                return preferred;
            }
        }

        (int Figure, long Distance) best = (-1, long.MaxValue);
        foreach (BattleSquad other in _squads)
        {
            if (other.Side != squad.Side && other.IsActive)
            {
                (int Figure, long Distance) candidate = ClosestIn(other, from, reach + squad.Unit.Radius, before);
                best = candidate.Distance < best.Distance ? candidate : best;
            }
        }

        return best.Figure;
    }

    private static (int Figure, long Distance) ClosestIn(BattleSquad enemies, BattlePoint from, int reach, BattlePoint[] before)
    {
        long limit = reach + enemies.Unit.Radius;
        (int Figure, long Distance) best = (-1, long.MaxValue);
        foreach (BattleFigure enemy in enemies.FigureList)
        {
            long distance = from.SquaredDistanceTo(before[enemy.Id]);
            if (enemy.IsAlive && distance <= limit * limit && distance < best.Distance)
            {
                best = (enemy.Id, distance);
            }
        }

        return best;
    }

    private void FlyProjectiles()
    {
        foreach (Projectile projectile in _projectiles)
        {
            if (projectile.LandsAt > Tick)
            {
                continue;
            }

            // Being missed is alarming enough to look for the shooter.
            _squadOfFigure[projectile.At].LastShooter = _squadOfFigure[projectile.By].Index;
            _squadOfFigure[projectile.At].LastShotTick = Tick;
            if (projectile.WillHit)
            {
                _hits.Add(new PendingHit(projectile.By, projectile.At, projectile.Attack, HitKind.Shot));
            }
        }

        _projectiles.RemoveAll(projectile => projectile.LandsAt <= Tick);
    }

    /// <summary>All hits of a tick land together, so two figures can kill each other.</summary>
    private void ApplyHits()
    {
        foreach (PendingHit hit in _hits)
        {
            BattleSquad target = _squadOfFigure[hit.At];
            if (target.HasEscaped)
            {
                continue;
            }

            int expected = Combat.ExpectedDamage(_rules, hit.Attack, _squadOfFigure[hit.By].Unit, target.Unit);
            int damage = Combat.RollDamage(_rules, expected, _rng);

            // Damage beyond a kill carries over to the squad. Without this, overkill would make
            // single strong figures much weaker than their price against swarms. Riders hit everyone
            // in their way separately, so theirs does not.
            bool isImpact = hit.Kind == HitKind.Impact;
            BattleFigure? victim = _figures[hit.At].IsAlive ? _figures[hit.At] : isImpact ? null : target.FigureList.Find(figure => figure.IsAlive);
            while (victim is not null && damage > 0)
            {
                int dealt = Math.Min(damage, victim.Health);
                victim.Health -= dealt;
                damage -= dealt;
                _lastDamageTick = Tick;
                _events.Add(new FigureHit(victim.Id, hit.By, dealt, hit.Kind));
                if (!victim.IsAlive)
                {
                    _events.Add(new FigureDied(victim.Id, target.Index));
                    victim = isImpact ? null : target.FigureList.Find(figure => figure.IsAlive);
                }
                else if (isImpact)
                {
                    Throw(hit);
                }
            }
        }

        _hits.Clear();
    }

    private readonly record struct Projectile(int By, int At, int Attack, int LandsAt, bool WillHit);

    /// <param name="Momentum">Share of a full charge behind it, for riders only.</param>
    private readonly record struct PendingHit(int By, int At, int Attack, HitKind Kind, int Momentum = 0);
}
