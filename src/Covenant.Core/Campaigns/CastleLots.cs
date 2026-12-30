using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>What computer players do with their castles, and with the lords of others: they improve them, and fetch what a lord owes them.</summary>
internal static class CastleLots
{
    /// <summary>
    /// Whoever has a strong army already, and twice the gold that it takes, improves one castle after the other. The cheapest step comes first,
    /// because then the land is protected in more places.
    /// </summary>
    /// <returns>Null for nothing.</returns>
    public static GrowSettlement? ChooseImprovement(CampaignView campaign, int player, Army? leading)
    {
        if (leading is null || leading.Squads.Count < campaign.Content.Rules.Opponent.SquadsFirst)
        {
            return null;
        }

        Site[] castles = [.. campaign.State.Sites.Where(site => site.Owner == player && campaign.PlaceOf(site).Kind == PlaceKind.Castle)];
        return Array.Exists(castles, castle => castle.UnderWay.Count > 0)
            || castles.Where(castle => campaign.GrowthOf(castle) is not null && !castle.IsResting && castle.Siege is null).MinBy(castle => campaign.GrowthOf(castle)!.Price) is not { } next
            || !CampaignAi.CanAfford(campaign, player, 2 * campaign.GrowthOf(next)!.Price, perTurn: 0) ? null : new GrowSettlement(next.Id);
    }

    /// <summary>The closest castle whose lord owes the player something, if an army can be there in a day. Null for none.</summary>
    public static Site? FindLord(CampaignView campaign, Army army, TravelField costs)
    {
        Site[] castles = [.. campaign.RewardsFor(army.Owner).Select(reward => reward.Castle).Distinct().Where(castle => costs.IsWithin(castle.Position, campaign.FullMovement(army.Squads)))];
        return castles.Length == 0 ? null : costs.Closest(castles, castle => castle.Position).First().Item;
    }
}
