using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>What is being built, and what comes of it.</summary>
public partial class CampaignView
{
    /// <summary>The buildings that are under way at a place, in the order in which they began.</summary>
    public IEnumerable<BuildingDef> UnderWayAt(Site site) => site.UnderWay.Select(work => work.Building).OfType<string>().Select(building => Content.Buildings[building]);

    /// <summary>What makes something larger of a place, or null while nobody works on that.</summary>
    public static Construction? GrowingAt(Site site) => site.UnderWay.Find(work => work.Building is null);

    /// <summary>
    /// How many turns it still takes. It stands when a turn of its owner begins, so it is never less than one, not even for
    /// somebody who took the place in the turn in which it would have stood for the last owner.
    /// </summary>
    public int TurnsLeft(Construction work) => Math.Max(1, work.Stands - State.Turn);

    /// <summary>Gold that comes back when a player does not go on with something: all of it in the turn in which it began, and later a part of it.</summary>
    public int RefundFor(Construction work) => work.Begun == State.Turn ? work.Paid : FixedMath.ApplyBasisPoints(work.Paid, Content.Rules.Refund);

    /// <summary>What <see cref="NetIncomeOf(int)"/> of a player would be if everything that is under way stood already.</summary>
    public int NetIncomeOnceBuilt(int player) => RealmOnceBuilt(player).Net;

    /// <summary>
    /// The same with one more building in a town, once those have come to work there who have nothing to do at other places of
    /// the owner, as far as there is room.
    /// </summary>
    public int NetIncomeOnceBuilt(Site town, BuildingDef building)
    {
        int player = town.Owner;
        int coming = AttitudeAt(town, player) == Attitude.Hostile ? 0
            : Math.Min(PlaceOf(town).Workplaces, State.Sites.Where(site => site.Owner == player && site != town).Sum(FreeToGoFrom));
        return RealmWith(town, building, coming).Net;
    }

    /// <summary>What <see cref="HungerOf(int)"/> of a player would be if they had already paid a price.</summary>
    public Hunger HungerAfterPaying(int player, int price) => HungerOf(RealmOf(player), State.Players[player].Gold - price);

    /// <summary>What a player gets and needs every turn when everything stands that is under way.</summary>
    private Realm RealmOnceBuilt(int player) => RealmOf(player, TradeRulesOf(player), NeedsOf(player) + NeedsOfWorks(player), isBuilt: true);

    /// <summary>The same with one more building in a town. The same followers cannot work in all of it.</summary>
    private Realm RealmWith(Site town, BuildingDef building, int coming = 0) =>
        RealmOf(town.Owner, TradeRulesOf(town.Owner), NeedsOf(town.Owner) + NeedsOfWorks(town.Owner) + building.Needs, town, building, leaving: -coming, isBuilt: true);

    private Goods NeedsOfWorks(int player) =>
        Goods.Sum(State.Sites.Where(site => site.Owner == player).SelectMany(UnderWayAt).Select(building => building.Needs));
}
