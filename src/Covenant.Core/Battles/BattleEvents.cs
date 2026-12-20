namespace Covenant.Core.Battles;

/// <summary>What happened in a tick, for animation, sound and logs. Events never feed back into the rules.</summary>
public abstract record BattleEvent;

public sealed record FigureHit(int Figure, int ByFigure, int Damage, bool WasShot) : BattleEvent;

public sealed record FigureDied(int Figure, int Squad) : BattleEvent;

public sealed record ShotFired(int ByFigure, int AtFigure, int FlightTicks) : BattleEvent;

public sealed record SquadOutOfShots(int Squad) : BattleEvent;

public sealed record SquadEscaped(int Squad) : BattleEvent;

public sealed record BattleEnded(BattleOutcome Outcome) : BattleEvent;

public enum BattleOutcome
{
    Undecided,
    AttackerWins,
    DefenderWins,

    /// <summary>Neither side could make progress, or nobody is left on the field. The attacker withdraws.</summary>
    Stalemate,
}
