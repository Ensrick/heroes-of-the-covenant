using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <content>
/// Force and poise. Every hit that lands carries a force, above all from the mass of the attacker, and the figure that it lands
/// on withstands it with its poise. The more the force exceeds the poise, the worse it gets. Damage is worked out apart from
/// this, and nothing here ever blocks it.
/// </content>
public sealed partial class Battle
{
    /// <summary>Force of a hit, in kilograms times basis points like poise. Spells and the breath of a creature have none.</summary>
    private long ForceOf(PendingHit hit)
    {
        BattleSquad squad = _squadOfFigure[hit.By];
        UnitDef unit = squad.Unit;
        PoiseRules rules = _rules.Poise;
        int share = hit.Kind switch
        {
            HitKind.Blow => FixedMath.ApplyBasisPoints(FixedMath.ApplyBasisPoints(hit.Force ?? unit.Melee.Force ?? rules.Blow, hit.Share), squad.ForceShare),
            HitKind.Spear => FixedMath.ApplyBasisPoints(unit.Melee.Force ?? rules.Blow, hit.Share),
            HitKind.Shot or HitKind.Burst => FixedMath.ApplyBasisPoints(unit.Ranged?.Force ?? rules.Shot, hit.Share),
            HitKind.Impact => FixedMath.ApplyBasisPoints(rules.Charge, hit.Share),
            _ => 0,
        };
        return (long)unit.Mass * share;
    }

    /// <summary>Compares the force of a hit with the poise of the living figure that it landed on.</summary>
    private void React(PendingHit hit, BattleFigure victim)
    {
        BattleSquad squad = _squadOfFigure[victim.Id];
        (Stagger stagger, long share) = Weigh(ForceOf(hit), squad.Poise);
        stagger = (Stagger)Math.Min((int)stagger, (int)squad.WorstStagger);
        if (stagger == Stagger.None)
        {
            return;
        }

        // A charge, or a hit that would fling, interrupts whatever protects the victim. Anything else is resisted for a while.
        bool isOverwhelming = hit.Kind == HitKind.Impact || stagger == Stagger.Flung;
        if (stagger >= Stagger.Heavy && !isOverwhelming && !CanBeInterrupted(victim))
        {
            stagger = Stagger.Light;
        }
        else if (stagger >= Stagger.KnockedDown && victim.SteadyMs > 0)
        {
            stagger = Stagger.ThrownBack;
        }

        if (stagger >= Stagger.Heavy)
        {
            Interrupt(victim, stagger, isOverwhelming);
        }

        if (stagger >= Stagger.ThrownBack)
        {
            Throw(victim, OriginOf(hit, victim), share);
        }

        _events.Add(new FigureStaggered(victim.Id, hit.By, stagger));
    }

    /// <summary>
    /// What a force does to a figure with this poise, before immunity and protection, and the force as a share of the poise. Close
    /// to a limit the dice decide. Nobody rolls when the dice could not change anything.
    /// </summary>
    private (Stagger Stagger, long Share) Weigh(long force, long poise)
    {
        int roll = _rules.Poise.Roll;
        long share = ShareOf(force, FixedMath.Whole, poise);
        if (StaggerAt(ShareOf(force, FixedMath.Whole - roll, poise)) != StaggerAt(ShareOf(force, FixedMath.Whole + roll, poise)))
        {
            // One draw for three dice of six. Their sum lies between 3 and 18, close to the middle of 10.5 most of the time.
            int dice = _rng.Next(6 * 6 * 6);
            int sum = 3 + (dice % 6) + (dice / 6 % 6) + (dice / 36);
            share = ShareOf(force, FixedMath.Whole + FixedMath.MulDiv((2 * sum) - 21, roll, 15), poise);
        }

        return (StaggerAt(share), share);
    }

    /// <summary>What a hit does to somebody of a squad with an average roll, and its force as a share of their poise. Nobody rolls for it.</summary>
    private (Stagger Stagger, long Share) AverageOf(PendingHit hit, BattleSquad squad)
    {
        long share = ShareOf(ForceOf(hit), FixedMath.Whole, squad.Poise);
        return ((Stagger)Math.Min((int)StaggerAt(share), (int)squad.WorstStagger), share);
    }

    private static long ShareOf(long force, int factor, long poise) => force * factor / poise;

    private Stagger StaggerAt(long share)
    {
        IReadOnlyList<int> limits = _rules.Poise.Limits;
        int passed = 0;
        while (passed < limits.Count && share >= limits[passed])
        {
            passed++;
        }

        return (Stagger)passed;
    }

    /// <summary>Whether ordinary interruptions get through. Overwhelming force always does.</summary>
    private bool CanBeInterrupted(BattleFigure figure) => figure.ComposedMs == 0 && figure.Interruptions < _rules.Poise.Interruptions;

    /// <summary>
    /// Stops a figure for a while. After that it resists ordinary interruptions for a moment, and after several of them it
    /// finishes its next attack whatever comes.
    /// </summary>
    private void Interrupt(BattleFigure figure, Stagger stagger, bool isOverwhelming)
    {
        PoiseRules rules = _rules.Poise;
        int ms = stagger switch
        {
            Stagger.Heavy => rules.ReelMs,
            Stagger.ThrownBack => rules.ThrowMs,
            _ => rules.DownMs,
        };
        if (stagger >= Stagger.KnockedDown)
        {
            // Whoever falls has to begin a spell again.
            figure.DownMs = ms;
            figure.SteadyMs = ms + rules.SteadyMs;
            _squadOfFigure[figure.Id].CastingMs = 0;
        }
        else
        {
            figure.ReelingMs = Math.Max(figure.ReelingMs, ms);
        }

        figure.ComposedMs = Math.Max(figure.ComposedMs, ms + rules.ComposureMs);
        figure.Interruptions += isOverwhelming ? 0 : 1;
        figure.StandingMs = 0;
    }

    /// <summary>
    /// Only a dangerous attack that is narrowly avoided makes the defender parry or dodge where it can be seen, and that interrupts
    /// it like a heavy stagger. Dangerous means that it would interrupt the defender if it landed, with an average roll.
    /// </summary>
    /// <returns>Whether the defender reacted.</returns>
    private bool Parry(PendingHit hit)
    {
        BattleFigure defender = _figures[hit.At];
        BattleSquad squad = _squadOfFigure[hit.At];
        if (!defender.IsAlive || squad.WorstStagger < Stagger.Heavy || !CanBeInterrupted(defender)
            || StaggerAt(ShareOf(ForceOf(hit), FixedMath.Whole, squad.Poise)) < Stagger.Heavy)
        {
            return false;
        }

        Interrupt(defender, Stagger.Heavy, isOverwhelming: false);
        return true;
    }

    /// <summary>Throws a figure away from whoever hit it. The more the force exceeds its poise, the farther, up to twice as far as at the limit of a flight.</summary>
    /// <param name="share">Force as a share of poise.</param>
    private void Throw(BattleFigure victim, BattlePoint from, long share)
    {
        long flight = _rules.Poise.Limits[^1];
        long way = _rules.Poise.Throw * Math.Min(share, 2 * flight) / flight;
        long x = victim.Position.X - from.X;
        long y = victim.Position.Y - from.Y;
        long distance = Math.Max(1, FixedMath.Sqrt((x * x) + (y * y)));
        victim.Thrown = (victim.Thrown.X + (int)(x * way / distance), victim.Thrown.Y + (int)(y * way / distance));
        victim.StandingMs = 0;
        victim.Place = null;
    }
}
