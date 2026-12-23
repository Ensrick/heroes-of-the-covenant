using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <summary>How a computer player buys better weapons and armour.</summary>
internal static class KitLots
{
    /// <summary>
    /// The squad that the smiths equip next, the dearest first, while the leading army of the player stands at a place where
    /// they work. Everybody goes on fighting as they do. It costs the army the rest of its march, so it only begins with it when
    /// the gold is enough for at least half of those who could get something better. If somebody has to stay anyway, every
    /// single one is worth it.
    /// </summary>
    /// <returns>Null when nobody can be equipped, or it is not worth the time.</returns>
    public static ForgeKit? ChooseGear(CampaignView campaign, int player, Army leading)
    {
        if (campaign.SiteAt(leading.Position) is not { } site || site.Owner != player || campaign.CraftAt(site) == 0)
        {
            return null;
        }

        SmithOffer[] offers = [.. campaign.SmithOffersAt(site).Where(offer => offer.Refusal is null).OrderByDescending(offer => offer.Price).ThenBy(offer => offer.Squad.Id)];
        int perTurn = campaign.NetIncomeOf(player);
        if (Array.Find(offers, offer => CampaignAi.CanAfford(campaign, player, offer.Price, perTurn)) is not { } next)
        {
            return null;
        }

        bool staysAnyway = CampaignView.MovementLeft(leading.Squads) == 0;
        return staysAnyway || 2 * CampaignView.Affordable(offers, campaign.State.Players[player].Gold).Count >= offers.Length ? new ForgeKit(site.Id, next.Squad.Id) : null;
    }
}
