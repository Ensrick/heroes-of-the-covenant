using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>A first computer opponent: each army goes for the closest fight it expects to win, and rests when it is worn out.</summary>
public static class CampaignAi
{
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
        int full = army.Squads.Sum(squad => PointValue.Of(campaign.Content.Rules, campaign.Content.Units[squad.Unit], squad.Level));
        if ((long)strength * FixedMath.Whole < (long)full * campaign.Content.Rules.Opponent.Rested)
        {
            return null;
        }

        int closest = int.MaxValue;
        GridPoint? found = null;
        foreach ((GridPoint position, long needed) in Targets(campaign, army.Owner))
        {
            if ((long)strength * FixedMath.Whole < needed || campaign.PlanTravel(army, position) is not { } plan)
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

    /// <summary>Everything that could be attacked, and the strength an army should have for it, in basis points.</summary>
    private static IEnumerable<(GridPoint Position, long Needed)> Targets(Campaign campaign, int owner)
    {
        OpponentRules rules = campaign.Content.Rules.Opponent;
        foreach (Army army in campaign.State.Armies.Where(army => army.Owner != owner))
        {
            yield return (army.Position, campaign.StrengthOf(army.Squads) * (long)rules.RivalOdds);
        }

        foreach (Site site in campaign.State.Sites.Where(site => site.Owner != owner && campaign.ArmyAt(site.Position) is null))
        {
            yield return (site.Position, campaign.StrengthOf(site.Guards) * (long)rules.SiteOdds);
        }
    }
}
