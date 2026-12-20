using Covenant.Core.Definitions;

namespace Covenant.Core.Battles;

/// <summary>What happened in a tick, for animation, sound and logs. Events never feed back into the rules.</summary>
public abstract record BattleEvent;

public enum HitKind
{
    Blow,
    Shot,

    /// <summary>Ridden down by a charge.</summary>
    Impact,

    /// <summary>A charge that ended on a ready spear.</summary>
    Spear,
    Spell,
}

public sealed record FigureHit(int Figure, int ByFigure, int Damage, HitKind Kind) : BattleEvent;

/// <summary>A blow or a shot that would have landed was parried or dodged.</summary>
public sealed record FigureAvoided(int Figure, int ByFigure, HitKind Kind) : BattleEvent;

public sealed record FigureKnockedDown(int Figure, int ByFigure) : BattleEvent;

public sealed record FigureDied(int Figure, int Squad) : BattleEvent;

public sealed record ShotFired(int ByFigure, int AtFigure, int FlightTicks, bool WillHit) : BattleEvent;

public sealed record SquadOutOfShots(int Squad) : BattleEvent;

public sealed record SquadEscaped(int Squad) : BattleEvent;

public sealed record SpellCast(int BySquad, int AtSquad, SpellDef Spell) : BattleEvent;

public sealed record BattleEnded(BattleOutcome Outcome) : BattleEvent;

public enum BattleOutcome
{
    Undecided,
    AttackerWins,
    DefenderWins,

    /// <summary>Neither side could make progress, or nobody is left on the field. The attacker withdraws.</summary>
    Stalemate,
}
