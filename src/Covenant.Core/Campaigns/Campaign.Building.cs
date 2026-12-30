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

        if (!Content.Buildings.TryGetValue(order.Building, out BuildingDef? building))
        {
            return "refusal.nothing-to-build";
        }

        return WhyNot(site, building) is [var lack, ..] ? RefusalFor(lack) : Begin(site, building.Id, building.Price, building.Turns);
    }

    private static string RefusalFor(Lack lack) => lack.Kind switch
    {
        LackKind.Stands or LackKind.UnderWay => "refusal.stands-already",
        LackKind.Damaged => Damaged,
        LackKind.NoRoom => "refusal.no-room-to-build",
        LackKind.Building => "refusal.needs-building",
        _ => "refusal.nothing-to-build",
    };

    /// <summary>Nobody aims at what can never stand there. Other buildings and gold can come, and no damage lasts, so they do not matter.</summary>
    private string? Aim(SetGoal order)
    {
        if (State.ActivePlayer == Player.Nobody)
        {
            return "refusal.not-your-place";
        }

        if (order.Goal is { } goal)
        {
            if (State.Sites.Find(site => site.Id == goal.Site) is not { } site || site.Owner != State.ActivePlayer)
            {
                return "refusal.not-your-place";
            }

            if (!Content.Buildings.TryGetValue(goal.Building, out BuildingDef? building))
            {
                return "refusal.nothing-to-build";
            }

            if (WhyNot(site, building).FirstOrDefault(lack => lack.Kind is not (LackKind.Building or LackKind.Damaged)) is { } lack)
            {
                return RefusalFor(lack);
            }
        }

        State.Players[State.ActivePlayer].Goal = order.Goal;
        return null;
    }

    /// <summary>The owner of a place wants nothing there any more, or this building not any more.</summary>
    private void EndGoal(Site site, string? building = null)
    {
        if (site.Owner != Player.Nobody && State.Players[site.Owner] is { Goal: { } goal } owner && goal.Site == site.Id && (building is null || goal.Building == building))
        {
            owner.Goal = null;
        }
    }

    private string? Grow(GrowSettlement order)
    {
        if (State.Sites.Find(site => site.Id == order.Site) is not { } site || site.Owner != State.ActivePlayer || site.Owner == Player.Nobody)
        {
            return "refusal.not-your-place";
        }

        if (site.IsResting)
        {
            return Damaged;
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
        if (!Pay(site.Owner, price, at: site, by: null))
        {
            return "refusal.no-gold";
        }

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
        Earn(site.Owner, refund, GoldReason.Refund, to: null);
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
                    EndGoal(site, building);
                    _events.Add(new BuildingFinished(player, site.Id, building));
                }
                else
                {
                    BecomeLarger(site);
                }
            }
        }
    }

    /// <summary>
    /// The new town belongs to the people of whoever lets it grow. Its guilds are still to be built. Those who come to defend a larger castle are of
    /// the people of its owner, as before.
    /// </summary>
    private void BecomeLarger(Site site)
    {
        (string before, string into) = (site.Place, GrowthOf(site)!.Into);
        site.Name = site.Name == Content.Places[before].Name ? Content.Places[into].Name : site.Name;
        (site.Place, site.KeepsEveryone) = (into, false);
        site.People ??= PlaceOf(site).Kind == PlaceKind.Castle ? null : State.Players[site.Owner].Faction;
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
