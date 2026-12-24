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
    private void SwingAt(BattleSquad squad, BattleFigure figure, BattlePoint[] before)
    {
        if (squad.Sweep is not { } sweep)
        {
            return;
        }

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
        int attack = FixedMath.ApplyBasisPoints(squad.MeleeAttack, sweep.Share);
        foreach ((_, int other) in reached.Take(sweep.Targets - 1))
        {
            _hits.Add(new PendingHit(figure.Id, other, attack, HitKind.Blow, sweep.Share, IsBeside: true));
        }
    }

    /// <summary>
    /// Whoever such a creature kills with enough force flies from it like somebody who lives. It changes nothing for anybody else,
    /// because the dead are in nobody's way.
    /// </summary>
    private void Hurl(PendingHit hit, BattleFigure victim)
    {
        BattleSquad squad = _squadOfFigure[victim.Id];
        long share = ShareOf(ForceOf(hit), FixedMath.Whole, squad.Poise);
        if ((Stagger)Math.Min((int)StaggerAt(share), (int)squad.WorstStagger) >= Stagger.ThrownBack)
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
    private static bool StrikesEverybody(UnitDef unit) => unit.Melee.Sweep is not null || unit.Crash is not null;
}
