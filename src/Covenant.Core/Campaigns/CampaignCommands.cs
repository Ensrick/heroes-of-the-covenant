using Covenant.Core.Battles;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>The only way to change a campaign. Players, computer opponents and roaming creatures use the same commands.</summary>
public abstract record CampaignCommand;

/// <summary>
/// Walks towards a tile, as far as this turn's movement allows. Entering an enemy tile starts a battle. The army stops on
/// the way when it sees something that its player did not know: an army of others, or stronger guards at its goal.
/// </summary>
/// <param name="Squads">Ids of those who march. The others stay behind. Null when everyone marches.</param>
public sealed record MoveArmy(int Army, GridPoint To, IReadOnlyList<int>? Squads = null) : CampaignCommand;

/// <summary>Lets the battle simulation play the pending battle with an AI on both sides.</summary>
public sealed record FightAutomatically : CampaignCommand;

/// <summary>
/// Pays for a new squad at a place of one's own. It joins the army that stands there, or forms a new one, and can
/// march at once.
/// </summary>
public sealed record RecruitSquad(string Site, string Unit) : CampaignCommand;

/// <summary>Pays for the next level of a building in a town of one's own. It stands at once.</summary>
public sealed record ConstructBuilding(string Site, string Building) : CampaignCommand;

/// <summary>Makes a champion the lord of their faction, which has none at the moment. Nothing else about them matters.</summary>
public sealed record PromoteLord(int Squad) : CampaignCommand;

public sealed record EndTurn : CampaignCommand;

public abstract record CampaignEvent;

public sealed record ArmyMoved(int Army, GridPoint From, GridPoint To) : CampaignEvent;

/// <summary>An army has stopped before its goal, because its player did not know what is on this tile.</summary>
public sealed record ArmyHalted(int Army, GridPoint Sighted) : CampaignEvent;

/// <param name="Part">The new army that marches off. Those who stay keep the old one.</param>
public sealed record ArmySplit(int Army, int Part) : CampaignEvent;

public sealed record ArmiesMerged(int Army, int Into) : CampaignEvent;

public sealed record BattleBegan(int Army, GridPoint Target) : CampaignEvent;

/// <param name="Attacker">Player who attacked, or <see cref="Player.Nobody"/> for roaming creatures.</param>
/// <param name="Defender">Player who was attacked, or <see cref="Player.Nobody"/>.</param>
/// <param name="AttackerExperience">
/// Experience for each surviving squad of the attacker. Ordinary squads keep <see cref="Campaign.ExperienceShareOf"/> of it.
/// </param>
/// <param name="Squad">The champion who carries it now.</param>
public sealed record ArtifactTaken(int Player, string Artifact, int Squad) : CampaignEvent;

/// <param name="Loot">Gold found by the attacker.</param>
public sealed record BattleResolved(
    int Attacker, int Defender, GridPoint Target, BattleOutcome Outcome, int AttackerExperience, int DefenderExperience, int Loot) : CampaignEvent;

public sealed record SquadLevelled(int Squad, int Level) : CampaignEvent;

/// <param name="Army">The army it belongs to, which may be new.</param>
public sealed record SquadRecruited(int Player, string Site, int Army, GridPoint Position, int Squad, string Unit) : CampaignEvent;

public sealed record BuildingFinished(int Player, string Site, string Building, int Level) : CampaignEvent;

/// <summary>A lair has sent out creatures that roam the world.</summary>
public sealed record BandSetOut(int Army, GridPoint Position, IReadOnlyList<string> Units) : CampaignEvent;

/// <summary>New creatures have moved into a lair that had been cleared.</summary>
/// <param name="From">Whoever had cleared it, or <see cref="Player.Nobody"/>.</param>
public sealed record LairFilled(string Site, int From) : CampaignEvent;

/// <param name="From">The last owner, or <see cref="Player.Nobody"/>.</param>
/// <param name="To">The new one. Creatures that take a place stay there as its guards, and it belongs to nobody.</param>
public sealed record SiteTaken(string Site, int From, int To) : CampaignEvent;

public sealed record ArmyDestroyed(int Army) : CampaignEvent;

/// <param name="IsPaid">False when the player's gold did not cover the upkeep, so that nobody healed.</param>
public sealed record TurnBegan(int Turn, int Player, bool IsPaid) : CampaignEvent;

/// <summary>A faction has lost its lord. That is not the end of it.</summary>
public sealed record LordFell(int Player) : CampaignEvent;

public sealed record LordPromoted(int Player, int Squad) : CampaignEvent;

/// <summary>A player has neither an army left nor a town whose people would join them.</summary>
public sealed record PlayerDefeated(int Player) : CampaignEvent;

/// <summary>Something that the maker of the map has planned.</summary>
/// <param name="Event">Id of the <see cref="Definitions.MapEvent"/>.</param>
public sealed record EventHappened(int Player, string Event) : CampaignEvent;

/// <param name="Winner">See <see cref="CampaignState.Winner"/>.</param>
public sealed record CampaignEnded(int Winner) : CampaignEvent;

/// <param name="Refusal">Why nothing happened, as a text key, or null when the command was carried out.</param>
public sealed record CommandResult(string? Refusal, IReadOnlyList<CampaignEvent> Events)
{
    public bool IsDone => Refusal is null;
}

/// <param name="ReachableSteps">How many of the path's steps fit in this turn.</param>
public sealed record TravelPlan(TravelPath Path, int ReachableSteps, bool EndsInBattle);
