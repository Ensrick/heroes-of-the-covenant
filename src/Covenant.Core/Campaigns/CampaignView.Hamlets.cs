using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <summary>
/// Where the raw goods of hamlets go, and what becomes of them. Nothing of it is written down: it follows from who holds what
/// and what stands there, so it changes at once when somebody takes a place or builds something.
/// </summary>
public partial class CampaignView
{
    /// <summary>
    /// The settlement that gets the raw goods of a hamlet. It belongs to the same side, and the straight way there, divided by
    /// how strongly the settlement draws goods, is the shortest. The first of several.
    /// </summary>
    /// <returns>Null when nobody holds the hamlet, or its owner has no village and no town.</returns>
    public Site? MarketOf(Site hamlet) => hamlet.Owner == Player.Nobody ? null : MarketOf(hamlet, State.Sites.Where(site => site.Owner == hamlet.Owner));

    /// <summary>What a settlement makes out of the raw goods of a hamlet every turn, unless the difficulty changes it for its owner.</summary>
    /// <param name="market">See <see cref="MarketOf(Site)"/>. Without one nothing comes of them.</param>
    public (int Income, Goods Yields) WorkedUp(Site hamlet, Site? market) => market is null ? default : LeftAt(market, WorkedUp(PlaceOf(hamlet).Raw, [.. BuildingsAt(market)]));

    /// <param name="own">All places of the owner.</param>
    private Site? MarketOf(Site hamlet, IEnumerable<Site> own)
    {
        // One movement point more or less has to count, also after the division.
        const long Exactly = 10_000;
        return own.Where(site => PlaceOf(site).Ceiling > 0).MinBy(site => Map.Grid.Distance(hamlet.Position, site.Position) * Exactly / PlaceOf(site).Pull);
    }

    /// <param name="buildings">What stands in the settlement that gets the raw goods.</param>
    private static (int Income, Goods Yields) WorkedUp(RawDef? raw, BuildingDef[] buildings)
    {
        return raw is null ? default : (Made(raw.Income, building => building.IncomePerWorker), new Goods(
            Drink: Made(raw.Yields.Drink, building => building.YieldsPerWorker.Drink),
            Armaments: Made(raw.Yields.Armaments, building => building.YieldsPerWorker.Armaments),
            Crystal: Made(raw.Yields.Crystal, building => building.YieldsPerWorker.Crystal),
            Food: Made(raw.Yields.Food, building => building.YieldsPerWorker.Food)));

        int Made(int amount, Func<BuildingDef, int> perWorker) => amount > 0 && Array.Exists(buildings, building => perWorker(building) > 0) ? amount : 0;
    }
}
