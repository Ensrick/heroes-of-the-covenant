using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <summary>How a computer player gets workshops for its leading army. Nothing about it is drawn by lot, because one can work out what they are good for.</summary>
internal static class WorkshopLots
{
    /// <summary>So many turns a player waits for the gold that a workshop still lacks.</summary>
    private const int Patience = 2;

    /// <summary>What a player wants for its army.</summary>
    /// <param name="Order">The next building on the way to a workshop. Null if the gold for it comes in the next turns, and nothing else should use it up.</param>
    public sealed record Wish(CampaignCommand? Order);

    /// <summary>
    /// The next step to the workshop that would help the leading army the most, if it is worth what it costs. One after the other:
    /// while one of them is being built, or anything that it needs, no other begins.
    /// </summary>
    /// <param name="home">The town that gets everything that helps the whole realm only once.</param>
    /// <param name="builds">What the player is willing to build, or null for everything.</param>
    /// <returns>Null if the player does not want any now, or cannot pay for it soon.</returns>
    public static Wish? Choose(CampaignView campaign, int player, Army leading, Site home, Predicate<BuildingDef>? builds)
    {
        OpponentRules rules = campaign.Content.Rules.Opponent;
        if (leading.Squads.Count < rules.WorkshopsAfter || IsBuildingOne(campaign, home))
        {
            return null;
        }

        WorkshopPlan? plan = campaign.WorkshopPlansFor(home, leading.Squads, rules.FullArmy, onlyWorthIt: true).FirstOrDefault(plan => plan.Way.All(step => builds?.Invoke(step) != false));
        if (plan is null)
        {
            return null;
        }

        BuildingDef next = plan.Way[0];
        int perTurn = Math.Min(campaign.NetIncomeOf(player), campaign.NetIncomeOnceBuilt(home, next));
        return CampaignAi.CanAfford(campaign, player, next.Price, perTurn) ? new Wish(new ConstructBuilding(home.Id, next.Id))
            : perTurn > 0 && CampaignAi.CanAfford(campaign, player, next.Price - (Patience * perTurn), perTurn) ? new Wish(Order: null)
            : null;
    }

    /// <summary>Whether a workshop is under way in a town, or a building for which only workshops wait there.</summary>
    private static bool IsBuildingOne(CampaignView campaign, Site home)
    {
        BuildingDef[] underWay = [.. campaign.UnderWayAt(home)];
        return underWay.Length > 0 && (Array.Exists(underWay, building => building.Crafts is not null)
            || campaign.BuildingsFor(home).Where(building => building.Crafts is not null)
                .SelectMany(workshop => campaign.Content.NeededFor(workshop, home.Buildings)).Intersect(underWay).Any());
    }
}
