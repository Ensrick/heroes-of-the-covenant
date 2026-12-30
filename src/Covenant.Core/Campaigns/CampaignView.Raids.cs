using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <content>What there is to take from a place, for raiders and for whoever has conquered it. The rules are in docs/design/world.md, "Castles".</content>
public partial class CampaignView
{
    /// <summary>
    /// Whether the player whose turn it is can still pillage or raze a place: only in the turn in which they have conquered it. Nobody does so with a
    /// temple, and there is nothing in a lair but what lies there.
    /// </summary>
    public bool CanSack(Site site) => Content.Rules.Raids is not null && site.TakenOn == State.Turn && site.Owner == State.ActivePlayer
        && PlaceOf(site).Kind is PlaceKind.Hamlet or PlaceKind.Village or PlaceKind.Town or PlaceKind.Castle;

    /// <summary>The gold that whoever pillages or razes a place gets for it. Nothing where that has been done lately.</summary>
    public int SpoilsAt(Site site)
    {
        if (Content.Rules.Raids is not { } rules || site.IsDamaged)
        {
            return 0;
        }

        // A hamlet makes nothing itself. Somebody has to work up its goods or buy them.
        RawGoods? raw = PlaceOf(site).Raw is not null && site.Owner != Player.Nobody ? RawGoodsOf(site, site.Owner) : null;
        Goods yields = raw?.Yields ?? YieldsOf(site);
        int gold = raw is null ? IncomeOf(site) : raw.Income + raw.Sold;
        return (rules.TakenTurns * Math.Max(0, gold + yields.Food + yields.Drink + yields.Armaments + yields.Crystal)) + PlaceOf(site).Plunder;
    }
}
