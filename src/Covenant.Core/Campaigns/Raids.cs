using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>
/// How marauders who hold a castle send parties to raid the hamlets and villages of players: the closest one that they can beat, and home again. The
/// garrison stays. What they do there says <see cref="RaidRules"/>.
/// </summary>
internal static class Raids
{
    /// <summary>Once per round chance decides for every castle of marauders whether somebody sets out.</summary>
    public static void SetOut(Campaign campaign, List<CampaignEvent> events)
    {
        CampaignState state = campaign.State;
        if (campaign.Content.Rules.Raids is not { } rules || state.Turn < rules.From)
        {
            return;
        }

        foreach (Site castle in state.Sites.Where(site => site is { Owner: Player.Nobody, Guards.Count: > 0 } && campaign.PlaceOf(site).Kind == PlaceKind.Castle))
        {
            if (castle.Siege is not null || campaign.RidersOutside(castle) is not null || !Rng.ForPurpose(state.Seed, $"raid-{castle.Id}", state.Turn).Chance(rules.Odds)
                || campaign.FreeTileBeside(castle.Position, castle.Position) is not { } tile)
            {
                continue;
            }

            int id = state.TakeId();
            List<Squad> squads = [.. Wild.SquadsOf(campaign, Wild.Draw(campaign, castle, areJoined: false, Themes.KinOf(campaign.Content, castle))).Take(rules.Squads)];
            Army raiders = new() { Id = id, Owner = Player.Nobody, Position = tile, Castle = castle.Id, Folk = Themes.OfBandFrom(campaign.Content, castle, squads[0].Unit), Squads = squads };
            if (GoalOf(campaign, raiders, campaign.TravelCosts(raiders, rules.Range)) is null)
            {
                // Nobody sets out for nothing.
                continue;
            }

            state.Armies.Add(raiders);
            events.Add(new BandSetOut(id, tile, [.. squads.Select(squad => squad.Unit)]));
        }
    }

    /// <returns>The next step of any raiders, or null when all of them are done. Every step costs movement, so that always comes.</returns>
    public static CampaignCommand? Choose(Campaign campaign) => campaign.State.Armies
        .Where(army => army is { Owner: Player.Nobody, Castle: not null } && CampaignView.MovementLeft(army.Squads) > 0)
        .Select(raiders => Choose(campaign, raiders)).FirstOrDefault(command => command is not null);

    private static MoveArmy? Choose(Campaign campaign, Army raiders)
    {
        TravelField costs = campaign.TravelCosts(raiders);
        GridPoint home = campaign.State.Sites.Single(site => site.Id == raiders.Castle).Position;
        GridPoint goal = raiders.IsGoingHome ? home : GoalOf(campaign, raiders, costs) ?? home;
        if (campaign.PlanTravel(raiders, goal, costs: costs) is not { ReachableSteps: > 0 } plan)
        {
            return null;
        }

        List<GridPoint> way = [.. plan.Path.Steps.Take(plan.ReachableSteps).Select(step => step.Point)];
        int stop = way.FindIndex(Math.Min(CampaignAi.TilesAtATime, way.Count) - 1, tile => campaign.ArmyAt(tile) is null);
        return new MoveArmy(raiders.Id, stop < 0 ? way[^1] : way[stop]);
    }

    /// <summary>
    /// The closest hamlet or village of a player where they expect to win, and rather one that nobody has raided lately. Nobody goes to one that has been
    /// razed and is still far from repaired. Null if there is none.
    /// </summary>
    private static GridPoint? GoalOf(Campaign campaign, Army raiders, TravelField costs)
    {
        (int range, int standing) = campaign.Content.Rules.Raids is { } rules ? (rules.Range, rules.PillagedTurns) : (0, 0);
        IEnumerable<Site> prey = campaign.State.Sites.Where(site => site.Owner != Player.Nobody && site.Ruins <= standing && campaign.PlaceOf(site).Kind is PlaceKind.Village or PlaceKind.Hamlet && costs.IsWithin(site.Position, range));
        return costs.Closest(prey, site => site.Position).Select(site => site.Item).OrderBy(site => site.Ruins > 0).Select(site => (GridPoint?)site.Position)
            .FirstOrDefault(goal => (long)campaign.StrengthAt(goal!.Value, raiders.Squads) * FixedMath.Whole
                >= (long)campaign.StrengthAt(goal.Value, campaign.DefendersAt(goal.Value)) * campaign.Content.Rules.Wild.FightOdds);
    }
}
