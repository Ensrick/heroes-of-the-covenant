using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <content>
/// The swings of large creatures, which hit everybody in front of them, and how those fly from them. An ability can give a champion
/// such a swing for a while. Nothing here happens to anybody whose enemies have no <see cref="SweepDef"/>.
/// </content>
public sealed partial class Battle
{
    /// <summary>Those whom a swing has killed and thrown, until they lie where they lie.</summary>
    private readonly List<BattleFigure> _hurled = [];

    /// <summary>
    /// Hits everybody else within the arc of a swing whose middle is the victim, the closest first. Friends are not hit: whoever
    /// fights beside a giant knows where to stand.
    /// </summary>
    /// <param name="blow">What the victim gets. The others get their share of it.</param>
    private void SwingAt(BattleSquad squad, BattleFigure figure, PendingHit blow, BattlePoint[] before)
    {
        if (squad.Sweep is not { } sweep)
        {
            return;
        }

        int attack = FixedMath.ApplyBasisPoints(blow.Attack, sweep.Share);
        foreach (int other in BesideVictim(squad, figure, sweep, before))
        {
            _hits.Add(blow with { At = other, Attack = attack, Share = sweep.Share, IsBeside = true });
        }
    }

    /// <summary>Which of its blows a figure strikes now. They come in turn, and one that misses counts as well. Null for whoever has only one.</summary>
    private static BlowDef? NextBlow(BattleSquad squad, BattleFigure figure) =>
        squad.Unit.Melee.Blows is { Count: > 0 } blows ? blows[figure.BlowsStruck++ % blows.Count] : null;

    /// <summary>
    /// How many a blow of a squad would hit beside those whom it strikes now, if it had such a swing, as far as its side can see. A
    /// swing also hits somebody who hides, but nobody can count on that.
    /// </summary>
    internal int WouldHitBeside(BattleSquad squad, SweepDef sweep)
    {
        BattlePoint[] now = [.. _figures.Select(figure => figure.Position)];
        return squad.FigureList.Where(figure => figure.IsAlive && figure.Victim >= 0 && _figures[figure.Victim].IsAlive && IsInReach(figure, _figures[figure.Victim]))
            .Sum(figure => BesideVictim(squad, figure, sweep, now).Count(other => CanSee(squad.Side, _squadOfFigure[other])));
    }

    private IEnumerable<int> BesideVictim(BattleSquad squad, BattleFigure figure, SweepDef sweep, BattlePoint[] before)
    {
        BattlePoint from = before[figure.Id];
        BattlePoint aim = before[figure.Victim];
        int cosine = Angles.Cosine(sweep.Arc / 2);
        List<(long Distance, int Figure)> reached = [];
        foreach (BattleSquad others in _squads)
        {
            if (others.Side == squad.Side || !others.IsActive)
            {
                continue;
            }

            long reach = ReachOf(squad, others);
            foreach (BattleFigure other in others.FigureList)
            {
                BattlePoint at = before[other.Id];
                long distance = from.SquaredDistanceTo(at);
                if (other.IsAlive && other.Id != figure.Victim && distance <= reach * reach
                    && Angles.IsWithin((aim.X - from.X, aim.Y - from.Y), (at.X - from.X, at.Y - from.Y), cosine))
                {
                    reached.Add((distance, other.Id));
                }
            }
        }

        reached.Sort();
        return reached.Take(sweep.Targets - 1).Select(other => other.Figure);
    }

    /// <summary>
    /// Whoever such a creature kills with enough force flies from it like somebody who lives. It changes nothing for anybody else,
    /// because the dead are in nobody's way.
    /// </summary>
    private void Hurl(PendingHit hit, BattleFigure victim)
    {
        (Stagger stagger, long share) = AverageOf(hit, _squadOfFigure[victim.Id]);
        if (stagger >= Stagger.ThrownBack)
        {
            Throw(victim, OriginOf(hit, victim), share);
            _hurled.Add(victim);
        }
    }

    private void FlyTheDead(BattlePoint[] after)
    {
        foreach (BattleFigure figure in _hurled)
        {
            after[figure.Id] = Fly(figure, after[figure.Id]);
        }

        _hurled.RemoveAll(figure => figure.Thrown == default);
    }

    /// <summary>See <see cref="PointValue.WhomASwingHits"/>.</summary>
    private int WhomASwingHits(UnitDef unit) => PointValue.WhomASwingHits(_rules, unit);

    /// <summary>What a blow of one squad that lands does to somebody of another one, after armour and defence.</summary>
    internal int BlowOf(BattleSquad squad, BattleSquad others) => Combat.ExpectedDamage(_rules, squad.MeleeAttack, squad.Unit.Melee.Offence, squad.Unit, others.Unit, others.Armour);

    /// <summary>Large creatures strike everybody whom they reach, so what is left of a blow after a kill hits nobody else.</summary>
    internal static bool StrikesEverybody(UnitDef unit) => unit.Melee.Sweep is not null || unit.Crash is not null;
}
