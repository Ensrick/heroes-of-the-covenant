using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <summary>
/// Buildings, and what makes a town out of a village. Everything takes as many turns as its definition says, and there is no limit
/// to how much is under way at once but the gold, which is paid at the beginning.
/// </summary>
public sealed partial class Campaign
{
    private string? Construct(ConstructBuilding order)
    {
        if (State.Sites.Find(site => site.Id == order.Site) is not { } site || site.Owner != State.ActivePlayer)
        {
            return "refusal.not-your-place";
        }

        if (OffersAt(site).FirstOrDefault(offer => offer.Id == order.Building) is not { } building)
        {
            return "refusal.nothing-to-build";
        }

        return Begin(site, building.Id, building.Price, building.Turns);
    }

    private string? Grow(GrowSettlement order)
    {
        if (State.Sites.Find(site => site.Id == order.Site) is not { } site || site.Owner != State.ActivePlayer || site.Owner == Player.Nobody)
        {
            return "refusal.not-your-place";
        }

        if (GrowthOf(site) is not { } growth || GrowingAt(site) is not null)
        {
            return "refusal.cannot-grow";
        }

        return site.Followers < growth.Followers ? "refusal.not-enough-followers" : Begin(site, null, growth.Price, growth.Turns);
    }

    /// <param name="building">See <see cref="Construction.Building"/>.</param>
    private string? Begin(Site site, string? building, int price, int turns)
    {
        Player player = State.Players[site.Owner];
        if (player.Gold < price)
        {
            return "refusal.no-gold";
        }

        player.Gold -= price;
        Construction work = new(building, State.Turn, State.Turn + turns, price);
        site.UnderWay.Add(work);
        _events.Add(new BuildingBegan(site.Owner, site.Id, building, work.Stands));
        return null;
    }

    private string? CallOff(CallOffBuilding order)
    {
        if (State.Sites.Find(site => site.Id == order.Site) is not { } site || site.Owner != State.ActivePlayer || site.Owner == Player.Nobody)
        {
            return "refusal.not-your-place";
        }

        if (site.UnderWay.Find(work => work.Building == order.Building) is not { } called)
        {
            return "refusal.not-under-way";
        }

        int refund = RefundFor(called);
        State.Players[site.Owner].Gold += refund;
        site.UnderWay.Remove(called);
        _events.Add(new BuildingCalledOff(site.Owner, site.Id, called.Building, refund));
        return null;
    }

    /// <summary>Everything stands whose turn has come. It counts from now on, for whoever has the place now.</summary>
    private void FinishWorks(int player)
    {
        foreach (Site site in State.Sites.Where(site => site.Owner == player))
        {
            foreach (Construction work in site.UnderWay.Where(work => work.Stands <= State.Turn).ToArray())
            {
                site.UnderWay.Remove(work);
                if (work.Building is { } building)
                {
                    site.Buildings.Add(building);
                    _events.Add(new BuildingFinished(player, site.Id, building));
                }
                else
                {
                    BecomeLarger(site);
                }
            }
        }
    }

    /// <summary>The new town belongs to the people of whoever lets it grow. Its guilds are still to be built.</summary>
    private void BecomeLarger(Site site)
    {
        (string before, string into) = (site.Place, GrowthOf(site)!.Into);
        site.Name = site.Name == Content.Places[before].Name ? Content.Places[into].Name : site.Name;
        (site.Place, site.KeepsEveryone) = (into, false);
        site.People ??= State.Players[site.Owner].Faction;
        _events.Add(new SettlementGrew(site.Owner, site.Id, before, into));
    }

    /// <summary>What is being built at a place goes on for whoever has just taken it. But they have not paid for it, so nobody gets anything back.</summary>
    private static void PassOnWorks(Site site)
    {
        for (int work = 0; work < site.UnderWay.Count; work++)
        {
            site.UnderWay[work] = site.UnderWay[work] with { Paid = 0 };
        }
    }
}
