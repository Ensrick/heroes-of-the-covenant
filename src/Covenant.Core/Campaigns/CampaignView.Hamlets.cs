using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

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
    public (int Income, Goods Yields) WorkedUp(Site hamlet, Site? market) => market is null || hamlet.Ruins > 0 ? default : LeftAt(market, WorkedUp(PlaceOf(hamlet).Raw, [.. BuildingsAt(market)]));

    /// <summary>
    /// What becomes of the raw goods of a hamlet every turn for a player who holds it: its owner, or somebody who thinks about taking it. For
    /// that one it comes last, on top of all that they have.
    /// </summary>
    public RawGoods RawGoodsOf(Site hamlet, int player)
    {
        Realm realm = hamlet.Owner == player ? RealmOf(player) : RealmOf(player, TradeRulesOf(player), NeedsOf(player), taken: hamlet);
        return realm.RawGoods.FirstOrDefault(goods => goods.Hamlet == hamlet) ?? new RawGoods(hamlet, null, 0, default, 0);
    }

    /// <summary>What the raw goods of a hamlet bring its owner now that nobody works up.</summary>
    private int SoldRawAt(Site site) => site.Owner == Player.Nobody || PlaceOf(site).Raw is null ? 0 : RawGoodsOf(site, site.Owner).Sold;

    /// <summary>
    /// Sells what nobody has worked up, hamlet by hamlet, after all goods that are left over. So a second hamlet with the same raw goods
    /// brings less than the first one, and all of them together what each of them says.
    /// </summary>
    /// <param name="balance">What is left over of every good, or missing.</param>
    /// <param name="unworked">Every hamlet with the gold and the goods that nobody makes out of it, as much as the difficulty leaves the player.</param>
    private static List<RawGoods> SellRaw(TradeRules rules, Goods balance, List<(RawGoods Goods, int Income, Goods Yields)> unworked)
    {
        Goods left = balance.Each(amount => Math.Max(0, amount));
        List<RawGoods> sold = new(unworked.Count);
        foreach ((RawGoods goods, int income, Goods yields) in unworked)
        {
            sold.Add(goods with { Sold = (int)((((long)income * rules.RawPrice) + Trade.RawWorthOf(rules, left, yields)) / FixedMath.Whole) });
            left += yields;
        }

        return sold;
    }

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

/// <summary>What becomes of the raw goods of a hamlet every turn.</summary>
/// <param name="Market">The settlement that gets them. Null when the player has none.</param>
/// <param name="Income">Gold that it makes out of them.</param>
/// <param name="Yields">Goods that it makes out of them.</param>
/// <param name="Sold">Gold for what nobody can work up, and so is sold as it is.</param>
public sealed record RawGoods(Site Hamlet, Site? Market, int Income, Goods Yields, int Sold);
