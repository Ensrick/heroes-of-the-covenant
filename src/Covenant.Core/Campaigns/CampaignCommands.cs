using Covenant.Core.Battles;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>The only way to change a campaign. Players and computer opponents use the same commands.</summary>
public abstract record CampaignCommand;

/// <summary>Walks towards a tile, as far as this turn's movement allows. Entering an enemy tile starts a battle.</summary>
public sealed record MoveArmy(int Army, GridPoint To) : CampaignCommand;

/// <summary>Lets the battle simulation play the pending battle with an AI on both sides.</summary>
public sealed record FightAutomatically : CampaignCommand;

public sealed record EndTurn : CampaignCommand;

public abstract record CampaignEvent;

public sealed record ArmyMoved(int Army, GridPoint From, GridPoint To) : CampaignEvent;

public sealed record ArmiesMerged(int Army, int Into) : CampaignEvent;

public sealed record BattleBegan(int Army, GridPoint Target) : CampaignEvent;

/// <param name="Attacker">Player who attacked.</param>
/// <param name="Defender">Player who was attacked, or <see cref="Player.Nobody"/>.</param>
/// <param name="AttackerExperience">
/// Experience for each surviving squad of the attacker. Ordinary squads keep <see cref="Campaign.ExperienceShareOf"/> of it.
/// </param>
/// <param name="Loot">Gold found by the attacker.</param>
public sealed record BattleResolved(
    int Attacker, int Defender, GridPoint Target, BattleOutcome Outcome, int AttackerExperience, int DefenderExperience, int Loot) : CampaignEvent;

public sealed record SquadLevelled(int Squad, int Level) : CampaignEvent;

public sealed record ArmyDestroyed(int Army) : CampaignEvent;

public sealed record TurnBegan(int Turn, int Player) : CampaignEvent;

public sealed record PlayerDefeated(int Player) : CampaignEvent;

/// <param name="Winner">The last player standing, or <see cref="Player.Nobody"/> when the last rivals fell together.</param>
public sealed record CampaignEnded(int Winner) : CampaignEvent;

/// <param name="Refusal">Why nothing happened, as a text key, or null when the command was carried out.</param>
public sealed record CommandResult(string? Refusal, IReadOnlyList<CampaignEvent> Events)
{
    public bool IsDone => Refusal is null;
}

/// <param name="ReachableSteps">How many of the path's steps fit in this turn.</param>
public sealed record TravelPlan(TravelPath Path, int ReachableSteps, bool EndsInBattle);
