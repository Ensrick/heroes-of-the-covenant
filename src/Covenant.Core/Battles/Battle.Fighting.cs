using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <content>Who hits whom, and what that does.</content>
public sealed partial class Battle
{
    /// <summary>
    /// Attacks when someone is in reach. In melee a figure defends itself against anyone near;
    /// a squad ordered to shoot one target closes in on it rather than shooting at others. Whoever hides strikes at nobody but the
    /// quarry, and is seen from then on.
    /// </summary>
    private bool TryFight(BattleSquad squad, BattleFigure figure, int quarry, BattlePoint[] before)
    {
        UnitDef unit = squad.Unit;
        figure.Victim = squad.IsHidden && quarry < 0 ? -1 : ClosestVictim(squad, figure, quarry, unit.Melee.Reach, quarryOnly: squad.IsHidden, before);
        if (figure.Victim >= 0)
        {
            if (figure.Cooldown <= 0)
            {
                StrikeFromHiding(squad);
                figure.Cooldown += squad.MeleeInterval;
                figure.Interruptions = 0;
                BlowDef? blow = NextBlow(squad, figure);
                int attack = blow is null ? squad.MeleeAttack : FixedMath.ApplyBasisPoints(squad.MeleeAttack, blow.Attack);
                PendingHit hit = new(figure.Id, figure.Victim, attack, HitKind.Blow, Force: blow?.Force);
                _hits.Add(hit);
                if (blow?.Sweeps != false)
                {
                    SwingAt(squad, figure, hit, before);
                }
            }

            return true;
        }

        if (unit.Ranged is not { } ranged || !Shoots(squad, figure))
        {
            return false;
        }

        bool quarryOnly = squad.Order.Kind == OrderKind.Attack;
        figure.Victim = ranged.Burst is { } burst ? BestVictim(squad, figure, burst, quarry, quarryOnly, before) : ClosestVictim(squad, figure, quarry, squad.Range, quarryOnly, before);
        if (figure.Victim >= 0 && figure.Cooldown <= 0)
        {
            Shoot(squad, figure, ranged, before);
        }

        return figure.Victim >= 0;
    }

    /// <summary>Whether a figure shoots: it has shots left, and its squad was not told to fight hand to hand.</summary>
    private static bool Shoots(BattleSquad squad, BattleFigure figure) => figure.ShotsLeft > 0 && !squad.FightsHandToHand;

    private void Shoot(BattleSquad squad, BattleFigure figure, RangedDef ranged, BattlePoint[] before)
    {
        figure.Cooldown += squad.RangedInterval;
        figure.Interruptions = 0;
        figure.ShotsLeft--;
        long distance = FixedMath.Sqrt(before[figure.Id].SquaredDistanceTo(before[figure.Victim]));
        int flight = Math.Max(1, (int)(distance * TicksPerSecond / ranged.ProjectileSpeed));
        bool willHit = _rng.Chance(squad.Accuracy);
        BattlePoint? place = willHit || ranged.Burst is null ? null : PlaceOfMiss(before[figure.Victim]);
        _projectiles.Add(new Projectile(figure.Id, figure.Victim, squad.RangedAttack, Tick + flight, willHit, place));
        _events.Add(new ShotFired(figure.Id, figure.Victim, flight, willHit, place));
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

        // Whoever is found close by needs to look no farther. Otherwise they look twice as far, up to the end of their reach.
        reach += squad.Unit.Radius;
        long most = (long)reach + _widest;
        long within = Math.Min(most, 2 * BattlePoint.Tile);
        while (true)
        {
            (int found, long closest) = (-1, long.MaxValue);
            foreach (int id in _grid.Near(from, within, 1 - squad.Side))
            {
                long distance = from.SquaredDistanceTo(before[id]);
                long limit = reach + _squadOfFigure[id].Unit.Radius;

                // Of two who are equally close, the first one in the list.
                if (!_squadOfFigure[id].IsHidden && distance <= limit * limit && (distance < closest || (distance == closest && id < found)))
                {
                    (found, closest) = (id, distance);
                }
            }

            if (within == most || (found >= 0 && closest <= within * within))
            {
                return found;
            }

            within = Math.Min(most, within * 2);
        }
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

    /// <summary>
    /// Damage per second that a figure does to its victim at the moment, after armour, with critical hits, and with a wide swing or a
    /// shot that bursts to those beside it. 0 if it has nobody to fight.
    /// </summary>
    public long DamagePerSecond(BattleFigure figure)
    {
        if (!figure.IsAlive || figure.Victim < 0)
        {
            return 0;
        }

        BattleSquad squad = _squadOfFigure[figure.Id];
        bool shoots = squad.Unit.Ranged is not null && !squad.FightsHandToHand && !IsInReach(figure, _figures[figure.Victim]);
        return DamageOfOne(squad, _squadOfFigure[figure.Victim], shoots) * (shoots ? WhomABurstHits(squad.Unit) : WhomASwingHits(squad.Unit)) / FixedMath.Whole;
    }

    /// <summary>The same for one figure of a squad, whoever it fights.</summary>
    private long DamageOfOne(BattleSquad squad, BattleSquad others, bool shoots)
    {
        return shoots && squad.Unit.Ranged is not null
            ? DamageOf(squad.RangedAttack, HitKind.Shot) * 1000 * squad.Accuracy / FixedMath.Whole / squad.RangedInterval * (FixedMath.Whole - others.Spared) / FixedMath.Whole
            : DamageOf(squad.MeleeAttack, HitKind.Blow) * 1000 * squad.Unit.Melee.Accuracy / FixedMath.Whole / squad.MeleeInterval;

        long DamageOf(int attack, HitKind kind) =>
            (long)ExpectedOf(squad, others, attack, kind) * (kind == HitKind.Blow ? squad.AverageRollOfBlows : squad.AverageRoll) / FixedMath.Whole
                * Combat.Landing(_rules, others.Unit) / FixedMath.Whole;
    }

    /// <summary>
    /// What a hit does before the roll. Armour and defence help against steel. Against a shot of an element only resistance does, as
    /// against a spell, whose damage has it counted already. Enchanted weapons add their share to both, but not to a breath.
    /// </summary>
    private int ExpectedOf(BattleSquad squad, BattleSquad victims, int attack, HitKind kind) =>
        kind == HitKind.Spell ? Math.Max(1, attack)
        : kind is HitKind.Shot or HitKind.Burst && squad.Unit.Ranged?.Element is { } element
            ? Math.Max(1, FixedMath.ApplyBasisPoints(attack, FixedMath.Whole - victims.ResistanceTo(element) + squad.MagicAgainst(victims, shoots: true)))
        : kind == HitKind.Breath && squad.Unit.Breath is { } breath ? Math.Max(1, FixedMath.ApplyBasisPoints(attack, FixedMath.Whole - victims.ResistanceTo(breath.Element)))
        : Combat.ExpectedDamage(_rules, attack, OffenceOf(squad.Unit, kind), squad.Unit, victims.Unit, victims.Armour, MagicOf(squad, kind, victims));

    /// <summary>How much defence a hit goes through. Riders charge, and spearmen meet them, with the weapon of their blows.</summary>
    private static int OffenceOf(UnitDef unit, HitKind kind) => kind is HitKind.Shot or HitKind.Burst ? unit.Ranged?.Offence ?? 0 : unit.Melee.Offence;

    /// <summary>What enchanted weapons add to a hit, or what somebody shoots with. All of them are part of it but the horse of a rider who charges.</summary>
    private static int MagicOf(BattleSquad squad, HitKind kind, BattleSquad victims) =>
        kind is HitKind.Impact or HitKind.Spell ? 0 : squad.MagicAgainst(victims, shoots: kind is HitKind.Shot or HitKind.Burst);

    private void FlyProjectiles()
    {
        foreach (Projectile projectile in _projectiles)
        {
            if (projectile.LandsAt > Tick)
            {
                continue;
            }

            // Being missed is alarming enough to look for the shooter.
            NoticeShot(_squadOfFigure[projectile.At], _squadOfFigure[projectile.By].Index);
            if (_squadOfFigure[projectile.By].Unit.Ranged?.Burst is { } burst)
            {
                Burst(projectile, burst);
            }
            else if (projectile.WillHit)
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

            // Blows can miss. Whether a shot lands was decided when it was shot. Charges, spears against a charge, spells and a
            // breath always land. Nobody rolls who never misses.
            UnitDef attacker = _squadOfFigure[hit.By].Unit;
            if (hit.Kind == HitKind.Blow && attacker.Melee.Accuracy < FixedMath.Whole && !_rng.Chance(attacker.Melee.Accuracy))
            {
                _events.Add(new BlowMissed(hit.At, hit.By));
                continue;
            }

            // Blows and shots can be parried or dodged, everything else not. Nobody rolls who never avoids anything.
            int landing = Combat.Landing(_rules, target.Unit);
            if (hit.Kind is HitKind.Blow or HitKind.Shot && landing < FixedMath.Whole)
            {
                int roll = _rng.Next(FixedMath.Whole);
                if (roll >= landing)
                {
                    bool isSeen = roll < landing + _rules.Poise.Narrow && Parry(hit);
                    _events.Add(new FigureAvoided(hit.At, hit.By, hit.Kind, isSeen));
                    continue;
                }
            }

            // Only blows and shots can be critical: a charge and a spear against it are strong enough, a spell costs as much mana as
            // it hurts, and whoever stands in a breath or beside a shot that bursts was not aimed at.
            int expected = ExpectedOf(_squadOfFigure[hit.By], target, hit.Attack, hit.Kind);
            int criticalChance = hit.Kind switch
            {
                HitKind.Blow => _squadOfFigure[hit.By].CriticalChanceOfBlows,
                HitKind.Shot => _squadOfFigure[hit.By].CriticalChance,
                _ => 0,
            };
            (int damage, bool isCritical) = Combat.RollDamage(_rules, expected, criticalChance, _rng);
            if (hit.Kind is HitKind.Shot or HitKind.Burst or HitKind.Spell or HitKind.Breath && target.Spared is > 0 and int spared)
            {
                damage = Math.Max(1, FixedMath.ApplyBasisPoints(damage, FixedMath.Whole - spared));
            }

            // Damage beyond a kill carries over to the squad. Without this, overkill would make
            // single strong figures much weaker than their price against swarms. Riders hit everyone
            // in their way separately, and so do large creatures with a swing or a breath and shots that burst, so theirs does not.
            // Neither does what a champion does to those beside his victim.
            bool isForOne = hit.Kind is HitKind.Impact or HitKind.Breath || hit.IsBeside || StrikesEverybody(attacker) || IsOfBurst(hit, attacker);
            BattleFigure? victim = _figures[hit.At].IsAlive ? _figures[hit.At] : isForOne ? null : target.FigureList.Find(figure => figure.IsAlive);
            BattleFigure? struck = victim;
            while (victim is not null && damage > 0)
            {
                int dealt = Math.Min(damage, victim.Health);
                victim.Health -= dealt;
                damage -= dealt;
                _lastDamageTick = Tick;
                target.UnhurtMs = 0;
                Uncover(target);
                _events.Add(new FigureHit(victim.Id, hit.By, dealt, hit.Kind, isCritical && victim == struck));
                if (!victim.IsAlive)
                {
                    target.ForgetCentre();
                    _events.Add(new FigureDied(victim.Id, target.Index, MountLives(hit, victim, isStruck: victim == struck)));
                    if (!target.FigureList.Exists(figure => figure.IsAlive))
                    {
                        Fall(target);
                    }

                    victim = isForOne ? null : target.FigureList.Find(figure => figure.IsAlive);
                }
            }

            // The force goes to the figure that the hit struck. What carries over to the next one has none.
            if (struck is { IsAlive: true })
            {
                React(hit, struck);
            }
            else if (struck is not null && (StrikesEverybody(attacker) || IsOfBurst(hit, attacker)))
            {
                Hurl(hit, struck);
            }
        }

        _hits.Clear();
    }

    /// <param name="Place">Where it comes down if it bursts and misses. Null for every other one, which follows whom it was meant for.</param>
    private readonly record struct Projectile(int By, int At, int Attack, int LandsAt, bool WillHit, BattlePoint? Place = null);

    /// <param name="Share">Share of its full force behind it. It is less for riders without full momentum, and for those whom a wide swing or a burst hits beside its victim.</param>
    /// <param name="IsBeside">Whether a wide swing hits them beside its victim.</param>
    /// <param name="From">Where a shot has burst that throws somebody away from there. Null for all others, who are thrown away from the attacker.</param>
    /// <param name="Force">Share of the mass of the attacker behind this very blow, see <see cref="BlowDef"/>. Null for the usual one.</param>
    private readonly record struct PendingHit(
        int By, int At, int Attack, HitKind Kind, int Share = FixedMath.Whole, bool IsBeside = false, BattlePoint? From = null, int? Force = null);
}
