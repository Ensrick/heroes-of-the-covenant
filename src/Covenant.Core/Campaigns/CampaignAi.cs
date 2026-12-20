using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>A first computer opponent: each army goes for the closest fight it expects to win.</summary>
public static class CampaignAi
{
    /// <summary>Attack only when at least this many percent as strong as the target.</summary>
    private const int ConfidencePercent = 130;

    /// <summary>Plays the active player's whole turn, including ending it.</summary>
    public static IReadOnlyList<CampaignEvent> PlayTurn(Campaign campaign)
    {
        List<CampaignEvent> events = [];
        int player = campaign.State.ActivePlayer;
        foreach (int id in campaign.State.Armies.Where(army => army.Owner == player).Select(army => army.Id).ToList())
        {
            // Every move either spends movement or ends in a battle, so this stops by itself.
            while (campaign.State.Winner is null && campaign.FindArmy(id) is { } army && ChooseTarget(campaign, army) is { } target)
            {
                CommandResult result = campaign.Execute(new MoveArmy(id, target));
                events.AddRange(result.Events);
                if (campaign.State.Pending is not null)
                {
                    events.AddRange(campaign.Execute(new FightAutomatically()).Events);
                }
                else
                {
                    break;
                }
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
