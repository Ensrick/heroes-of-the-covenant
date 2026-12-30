using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>
/// What those who protect the land of a castle do, once everybody has had their turn: they ride against whoever they see in it and can beat, win back
/// what its owner has lost there, and go home when there is nothing left to do. Humans and computers have the same.
/// </summary>
internal static class Sallies
{
    /// <summary>How many tiles they go before they look around again.</summary>
    private const int TilesAtATime = 2;

    /// <returns>The next command of any of them, or null when all of them are done. Every step costs movement, so that always comes.</returns>
    public static CampaignCommand? Choose(Campaign campaign) => campaign.State.Sites
        .Where(site => site is { RidersBack: not null, Owner: not Player.Nobody })
        .Select(castle => Choose(campaign, castle)).FirstOrDefault(command => command is not null);

    private static CampaignCommand? Choose(Campaign campaign, Site castle)
    {
        Army? outside = campaign.RidersOutside(castle);
        List<Squad> squads = outside?.Squads ?? castle.Riders;
        if (squads.Count == 0 || CampaignView.MovementLeft(squads) <= 0 || (outside is null && !IsAnybodyWanted(campaign, castle)))
        {
            return null;
        }

        // They know what their owner knows, and that sees all of the land from the castle.
        PlayerView view = campaign.ViewOf(castle.Owner);
        Army riders = outside ?? new Army { Id = 0, Owner = castle.Owner, Position = castle.Position, Castle = castle.Id, Squads = [.. squads] };
        TravelField costs = view.TravelCosts(riders);
        IEnumerable<GridPoint> enemies = view.State.Armies.Where(army => army.Owner != castle.Owner && IsInLand(campaign, castle, army.Position)).Select(army => army.Position);
        IEnumerable<GridPoint> goals = costs.Closest(enemies.Concat(LostTo(campaign, castle).Select(site => site.Position)).Distinct(), goal => goal)
            .Select(goal => goal.Item).Where(goal => CanBeat(view, squads, goal));
        TravelPlan? plan = goals.Concat(outside is null ? [] : [castle.Position]).Select(goal => view.PlanTravel(riders, goal, costs: costs)).FirstOrDefault(plan => plan is { ReachableSteps: > 0 });
        if (plan is null)
        {
            return null;
        }

        List<GridPoint> way = [.. plan.Path.Steps.Take(plan.ReachableSteps).Select(step => step.Point)];
        int stop = way.FindIndex(Math.Min(TilesAtATime, way.Count) - 1, tile => campaign.ArmyAt(tile) is null);
        GridPoint to = stop < 0 ? way[^1] : way[stop];
        return outside is null ? new RideOut(castle.Id, to) : new MoveArmy(outside.Id, to);
    }

    /// <summary>A quick look, because most castles have nothing to do in most turns.</summary>
    private static bool IsAnybodyWanted(Campaign campaign, Site castle) =>
        campaign.State.Armies.Exists(army => army.Owner != castle.Owner && IsInLand(campaign, castle, army.Position)) || LostTo(campaign, castle).Any();

    /// <summary>The places in the land of a castle that its owner has lost, and nobody else since.</summary>
    private static IEnumerable<Site> LostTo(Campaign campaign, Site castle) =>
        campaign.State.Sites.Where(site => site.Castle == castle.Id && site.Owner != castle.Owner && site.TakenFrom == castle.Owner);

    private static bool IsInLand(Campaign campaign, Site castle, GridPoint tile) => campaign.Map.Grid.Distance(castle.Position, tile) <= campaign.PlaceOf(castle).Land;

    /// <summary>They are as careful as creatures that hunt.</summary>
    private static bool CanBeat(PlayerView view, List<Squad> squads, GridPoint goal) =>
        (long)view.StrengthAt(goal, squads) * FixedMath.Whole >= (long)view.StrengthAt(goal, view.DefendersAt(goal)) * view.Content.Rules.Wild.FightOdds;
}
