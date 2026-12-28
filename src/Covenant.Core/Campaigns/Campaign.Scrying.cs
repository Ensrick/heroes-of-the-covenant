using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>How a player looks at a spot through the magic of a town.</summary>
public sealed partial class Campaign
{
    /// <summary>It costs nothing but the turns until the next time, and there are no dice. <see cref="LookAround()"/> shows what is there.</summary>
    private string? Look(Scry order)
    {
        if (OwnPlace(order.Site) is not { } site)
        {
            return "refusal.not-your-place";
        }

        if (ScryingAt(site) is not { } offer)
        {
            return "refusal.no-scrying";
        }

        if (offer.Refusal is not null)
        {
            return offer.Refusal;
        }

        GridPoint spot = Map.Grid.Wrap(order.Spot);
        if (!CanScry(site, spot))
        {
            return "refusal.too-far-to-scry";
        }

        site.Vision = new Vision(State.Turn, spot);
        _events.Add(new SpotScried(site.Owner, site.Id, spot));
        return null;
    }
}
