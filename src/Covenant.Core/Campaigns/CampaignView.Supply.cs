using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <summary>Who supplies the armies of a player.</summary>
public partial class CampaignView
{
    /// <summary>
    /// Who supplies an army where it stands now. Whatever depends on that asks this. It does not matter since when the army is there, as for
    /// healing.
    /// </summary>
    public Supply SupplyOf(Army army) => SupplyAt(SiteAt(army.Position), army.Owner);

    /// <param name="site">What stands where the army would be, if anything does.</param>
    private Supply SupplyAt(Site? site, int owner) =>
        site is not null && site.Owner == owner && PlaceOf(site).Kind != PlaceKind.Lair ? Supply.AtPlace : Supply.InLands;
}

/// <summary>Who supplies an army.</summary>
public enum Supply
{
    /// <summary>It stays at a place of its owner, so the realm supplies it, and it needs less. Nobody lives in a lair, so that is no such place.</summary>
    AtPlace,

    /// <summary>The realm of its owner, with all that it needs.</summary>
    InLands,

    /// <summary>Only itself, far from home. No army is that yet, because nothing says where the lands of a player end.</summary>
    Abroad,
}
