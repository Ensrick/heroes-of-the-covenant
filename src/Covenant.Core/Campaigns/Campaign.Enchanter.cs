using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <summary>How the Enchanter works for the army that stands at its place.</summary>
public sealed partial class Campaign
{
    /// <summary>What they are and how well they are made stays the same, and so does the way in which a squad fights.</summary>
    private string? Enchant(EnchantKit order) => Improve(order.Site, order.Squad, (squad, site) => EnchantOfferFor(squad, site, order.Kinds), (offer, site) =>
    {
        Kit? before = offer.Squad.Kit;
        offer.Squad.Kit = offer.Then;
        return new KitEnchanted(site.Owner, site.Id, offer.Squad.Id, offer.Squad.Kit!, before);
    });
}
