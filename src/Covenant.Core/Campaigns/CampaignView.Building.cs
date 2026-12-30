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

    /// <summary>
    /// What <see cref="NetIncomeOf(int)"/> of a player would be if everything that is under way stood already, and everyone
    /// with nothing to do had gone wherever there is work for them then.
    /// </summary>
    public int NetIncomeOnceBuilt(int player) => NetIncomeOnceManned(player, null, null);

    /// <summary>The same with one more building in a town.</summary>
    public int NetIncomeOnceBuilt(Site town, BuildingDef building) => NetIncomeOnceManned(town.Owner, town, building);

    /// <summary>What <see cref="HungerOf(int)"/> of a player would be if they had already paid a price.</summary>
    public Hunger HungerAfterPaying(int player, int price) => HungerOf(RealmOf(player), GoldOf(player) - price);

    /// <summary>What a player gets and needs every turn when everything stands that is under way.</summary>
    private Realm RealmOnceBuilt(int player) => RealmOf(player, TradeRulesOf(player), NeedsOf(player) + NeedsOfWorks(player), isBuilt: true);

    /// <summary>The same with one more building in a town. The same followers cannot work in all of it.</summary>
    private Realm RealmWith(Site town, BuildingDef building, int coming = 0) =>
        RealmOf(town.Owner, TradeRulesOf(town.Owner), NeedsOf(town.Owner) + NeedsOfWorks(town.Owner) + building.Needs, town, building, leaving: -coming, isBuilt: true);

    /// <summary>
    /// Nobody can work in two places. So this first counts who finds work at home, and then sends each of the others to where
    /// they bring the most. Whoever is on the way somewhere already has come there.
    /// </summary>
    private int NetIncomeOnceManned(int player, Site? town, BuildingDef? building)
    {
        // Nobody can tell a changed copy of a building by its id.
        (ulong places, Goods needs) = BasisOf(player);
        return building is not null && !(Content.Buildings.TryGetValue(building.Id, out BuildingDef? known) && ReferenceEquals(known, building))
            ? CountNetIncome(player, needs, town, building)
            : Findings.IncomeFor(new IncomeQuestion(player, places, needs, town?.Id, building?.Id), () => CountNetIncome(player, needs, town, building));
    }

    /// <summary>All that <see cref="NetIncomeOnceBuilt(int)"/> of a player depends on: their places, see <see cref="CampaignState.HashOfPlaces"/>, and what everybody needs.</summary>
    private protected virtual (ulong Places, Goods Needs) BasisOf(int player) => (State.HashOfPlaces(player), NeedsOf(player) + NeedsOfWorks(player));

    /// <param name="needsBefore">What everybody needs without that building.</param>
    private int CountNetIncome(int player, Goods needsBefore, Site? town, BuildingDef? building)
    {
        (TradeRules rules, Goods needs) = (TradeRulesOf(player), needsBefore + (building?.Needs ?? default));
        Realm atHome = RealmOf(player, rules, needs, town, building, sendTo: _ => null, isBuilt: true);
        int left = State.Sites.Where(site => site.Owner == player)
            .Sum(site => FreeToGoFrom(site, site.Followers + ArrivingAt(site) - atHome.Industries.Where(industry => industry.Site == site).Sum(industry => industry.Workers)));
        return left == 0 ? atHome.Net : RealmOf(player, rules, needs, town, building, sendTo: Choose, isBuilt: true).Net;

        Industry? Choose(IReadOnlyList<WorkOffer> offers) => left-- <= 0 ? null
            : offers.Where(offer => AttitudeAt(offer.Industry.Site, player) != Attitude.Hostile).MaxBy(offer => (offer.Urgency, offer.Gain))?.Industry;
    }

    private Goods NeedsOfWorks(int player) =>
        Goods.Sum(State.Sites.Where(site => site.Owner == player).SelectMany(UnderWayAt).Select(building => building.Needs));
}
