using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <summary>How a temple consecrates the weapons and the armour of the army that stands at its place.</summary>
public sealed partial class Campaign
{
    /// <summary>What they are and how well they are made stays the same, and so does the way in which a squad fights.</summary>
    private string? Consecrate(ConsecrateKit order) => Improve(order.Site, order.Squad, TempleOfferFor, (squad, site) =>
    {
        squad.Kit = (squad.Kit ?? new Kit(0)) with { Blessing = BlessingAt(site) };
        return new KitConsecrated(site.Owner, site.Id, squad.Id, squad.Kit);
    });
}
