using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>A first computer opponent: each army goes for the closest fight it expects to win.</summary>
public static class CampaignAi
{
    /// <summary>Attack only when at least this many percent as strong as the target.</summary>
    private const int ConfidencePercent = 130;

    /// <summary>
    /// Lets computer players take their turns until a human has something to do: a turn of their own, an
    /// attack to answer, or the end of the game. Their own defeat counts, as the others could go on for ever.
    /// </summary>
    public static IReadOnlyList<CampaignEvent> PlayUntilHumanIsNeeded(Campaign campaign)
    {
        List<CampaignEvent> events = [];
        CampaignState state = campaign.State;
        while (state is { Winner: null, Pending: null }
            && !state.Players[state.ActivePlayer].IsHuman
            && state.Players.Exists(player => player is { IsHuman: true, IsDefeated: false }))
        {
            events.AddRange(PlayTurn(campaign));
        }

        return events;
    }

    /// <summary>
    /// Plays the active player's turn and ends it. When it attacks a human player it stops with that battle
    /// pending, because they may want to lead the defence. Call it again afterwards to go on with the turn.
    /// </summary>
    public static IReadOnlyList<CampaignEvent> PlayTurn(Campaign campaign)
    {
        List<CampaignEvent> events = [];
        int player = campaign.State.ActivePlayer;
        foreach (int id in campaign.State.Armies.Where(army => army.Owner == player).Select(army => army.Id).ToList())
        {
            // Every move either spends movement or ends in a battle, so this stops by itself.
            while (campaign.State.Winner is null && campaign.FindArmy(id) is { } army && ChooseTarget(campaign, army) is { } target)
            {
                events.AddRange(campaign.Execute(new MoveArmy(id, target)).Events);
                if (campaign.State.Pending is not { } battle)
                {
                    break;
                }

                int defender = campaign.OwnerAt(battle.Target);
                if (defender != Player.Nobody && campaign.State.Players[defender].IsHuman)
                {
                    return events;
                }

                events.AddRange(campaign.Execute(new FightAutomatically()).Events);
            }
        }

        if (campaign.State.Winner is null)
        {
            events.AddRange(campaign.Execute(new EndTurn()).Events);
        }

        return events;
    }

    private static GridPoint? ChooseTarget(Campaign campaign, Army army)
    {
        int strength = campaign.StrengthOf(army.Squads);
        int closest = int.MaxValue;
        GridPoint? found = null;
        foreach ((GridPoint position, int resistance) in Targets(campaign, army.Owner))
        {
            if ((long)strength * 100 < (long)resistance * ConfidencePercent || campaign.PlanTravel(army, position) is not { } plan)
            {
                continue;
            }

            if (plan.ReachableSteps > 0 && plan.Path.TotalCost < closest)
            {
                closest = plan.Path.TotalCost;
                found = position;
            }
        }

        return found;
    }

    private static IEnumerable<(GridPoint Position, int Resistance)> Targets(Campaign campaign, int owner)
    {
        foreach (Army army in campaign.State.Armies.Where(army => army.Owner != owner))
        {
            yield return (army.Position, campaign.StrengthOf(army.Squads));
        }

        foreach (Site site in campaign.State.Sites.Where(site => site.Owner != owner && campaign.ArmyAt(site.Position) is null))
        {
            yield return (site.Position, campaign.StrengthOf(site.Guards));
        }
    }
}
