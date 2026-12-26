using Covenant.Core.Definitions;

namespace Covenant.Core.Battles;

/// <summary>What happened in a tick, for animation, sound and logs. Events never feed back into the rules.</summary>
public abstract record BattleEvent;

public enum HitKind
{
    Blow,
    Shot,

    /// <summary>Ridden down by a charge, or run down by a large creature.</summary>
    Impact,

    /// <summary>A charge that ended on a ready spear.</summary>
    Spear,
    Spell,

    /// <summary>Hit by a shot that burst beside them. It was meant for somebody else, or for nobody any more.</summary>
    Burst,

    /// <summary>Hurt by the breath of a creature. It is the only kind that hurts friends as well.</summary>
    Breath,
}

/// <param name="IsCritical">Whether it was a critical hit. If some of it carries over to the next figure of the squad, only the first one says so.</param>
public sealed record FigureHit(int Figure, int ByFigure, int Damage, HitKind Kind, bool IsCritical = false) : BattleEvent;

/// <summary>A blow missed. Whether a shot lands is decided when it is shot, see <see cref="ShotFired"/>.</summary>
public sealed record BlowMissed(int Figure, int ByFigure) : BattleEvent;

/// <summary>A blow or a shot that would have landed was parried or dodged.</summary>
/// <param name="IsSeen">
/// Whether it was a dangerous attack that was narrowly avoided. Only then does the figure parry or dodge where it can be seen,
/// and that interrupts it.
/// </param>
public sealed record FigureAvoided(int Figure, int ByFigure, HitKind Kind, bool IsSeen) : BattleEvent;

/// <summary>The force of a hit was too much for the poise of a figure. From a heavy stagger on, that interrupts it.</summary>
public sealed record FigureStaggered(int Figure, int ByFigure, Stagger Stagger) : BattleEvent;

/// <summary>A large creature gathers itself, and will crash through those around it in a moment.</summary>
public sealed record CrashBegun(int Figure) : BattleEvent;

/// <summary>A creature draws breath, and will breathe at those in front of it in a moment. Its heading does not change any more.</summary>
public sealed record BreathDrawn(int Figure) : BattleEvent;

/// <summary>From now on whoever stands in front of a creature is hurt, see <see cref="Battle.IsInBreath"/>.</summary>
public sealed record BreathBegun(int Figure) : BattleEvent;

/// <param name="MountLives">Whether the mount of a rider goes on alone. It is only there to be seen: no rule ever asks for it.</param>
public sealed record FigureDied(int Figure, int Squad, bool MountLives = false) : BattleEvent;

/// <summary>The last figure of a squad has fallen.</summary>
/// <param name="IsInjured">See <see cref="BattleSquad.IsInjured"/>.</param>
public sealed record SquadFell(int Squad, bool IsInjured) : BattleEvent;

/// <param name="Place">Where a shot comes down that bursts and misses. Null for all others.</param>
public sealed record ShotFired(int ByFigure, int AtFigure, int FlightTicks, bool WillHit, BattlePoint? Place = null) : BattleEvent;

/// <summary>A shot of somebody with a <see cref="BurstDef"/> has come down. Whoever it hits is hit in the same tick.</summary>
public sealed record ShotBurst(int ByFigure, BattlePoint At) : BattleEvent;

public sealed record SquadOutOfShots(int Squad) : BattleEvent;

public sealed record SquadEscaped(int Squad) : BattleEvent;

/// <summary>Somebody who waited has come in where a slot was free. Its figures are new, too.</summary>
public sealed record SquadArrived(int Squad) : BattleEvent;

public sealed record SpellCast(int BySquad, int AtSquad, SpellDef Spell) : BattleEvent;

/// <summary>A champion has used an ability.</summary>
/// <param name="Reached">How many squads it helps, with the champion.</param>
public sealed record AbilityUsed(int Squad, AbilityDef Ability, int Reached) : BattleEvent;

/// <summary>No enemy sees a squad any more.</summary>
public sealed record SquadHidden(int Squad) : BattleEvent;

/// <summary>Everybody sees a squad again: it has struck, somebody has hurt it, or its time was over.</summary>
public sealed record SquadUncovered(int Squad) : BattleEvent;

public sealed record BattleEnded(BattleOutcome Outcome) : BattleEvent;

public enum BattleOutcome
{
    Undecided,
    AttackerWins,
    DefenderWins,

    /// <summary>Neither side could make progress, or nobody is left on the field. The attacker withdraws.</summary>
    Stalemate,
}
