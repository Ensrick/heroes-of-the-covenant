using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>
/// Who works, and what they make. Nothing of it is written down but what the player has decided: everything else follows from
/// how many followers a town has, what stands there and what the realm needs. So what the player sees is always what the next
/// turn pays.
/// </summary>
public partial class CampaignView
{
    /// <summary>Every industry in the towns of a player, with those who work there. The oldest of a town comes first.</summary>
    public IReadOnlyList<Industry> WorkOf(int player) => RealmOf(player).Industries;

    /// <summary>The industries of a place, with those who work there. Nobody knows who works for others.</summary>
    public IReadOnlyList<Industry> WorkAt(Site site) => site.Owner == Player.Nobody ? [] : [.. WorkOf(site.Owner).Where(industry => industry.Site == site)];

    /// <summary>Followers of a place who have nothing to do.</summary>
    public int IdleAt(Site site) => site.Followers - WorkAt(site).Sum(industry => industry.Workers);

    /// <summary>What a player gets and needs every turn as everything is now.</summary>
    private protected virtual Realm RealmOf(int player) => RealmOf(player, TradeRulesOf(player), NeedsOf(player));

    /// <param name="needs">What everyone in the realm needs.</param>
    /// <param name="place">Where something would change, if anything would.</param>
    /// <param name="added">A building that would stand there.</param>
    /// <param name="leaving">Followers who would no longer be there.</param>
    private Realm RealmOf(int player, TradeRules rules, Goods needs, Site? place = null, BuildingDef? added = null, int leaving = 0)
    {
        Site[] places = [.. State.Sites.Where(site => site.Owner == player)];
        Industry[] industries = [.. places.SelectMany(site => IndustriesAt(site, site == place ? added : null))];
        Dictionary<string, int> idle = industries.Select(industry => industry.Site).Distinct()
            .ToDictionary(site => site.Id, site => site.Followers - (site == place ? leaving : 0), StringComparer.Ordinal);
        int share = State.Players[player].Income;
        int income = places.Sum(site => PlaceOf(site).Income);
        Goods yields = Goods.Sum(places.Select(site => PlaceOf(site).Yields));
        foreach (Site hamlet in places.Where(site => PlaceOf(site).Raw is not null))
        {
            if (MarketOf(hamlet, places) is { } market)
            {
                (int gold, Goods goods) = WorkedUp(PlaceOf(hamlet).Raw, [.. BuildingsAt(market), .. added is not null && market == place ? [added] : Array.Empty<BuildingDef>()]);
                income += gold;
                yields += goods;
            }
        }

        // Whatever the player has decided stays as it is.
        foreach (Industry industry in industries.Where(industry => industry.Wanted is not null))
        {
            Employ(industry, Math.Min(Math.Min(industry.Wanted!.Value, industry.Places), idle[industry.Site.Id]));
        }

        // Nobody else takes up work while the player sends all followers on their own.
        Industry[] open = State.Players[player].DirectsFollowers ? [] : [.. industries.Where(industry => industry.Wanted is null)];
        while (ChooseWork(rules, share, yields.Each(Shared) - needs, open.Where(industry =>
            industry.Workers < industry.Places && idle[industry.Site.Id] > 0)) is { } next)
        {
            Employ(next, 1);
        }

        return new Realm(Shared(income), yields.Each(Shared), needs, rules, industries);

        // What the difficulty leaves a player of what their places make.
        int Shared(int amount) => FixedMath.ApplyBasisPoints(amount, share);

        void Employ(Industry industry, int workers)
        {
            industry.Workers += workers;
            idle[industry.Site.Id] -= workers;
            income += workers * industry.Income;
            yields += industry.Yields.Each(amount => workers * amount);
        }
    }

    /// <summary>
    /// Where the next follower with nothing to do works: where they end a shortage of food, or else of another good, and then
    /// wherever they bring the most gold. What they could bring elsewhere in their town counts against it, so a shortage is
    /// ended in the town that loses the least by it. The first of several that are as good wins.
    /// </summary>
    /// <param name="share">What the difficulty leaves the player of what is made, in basis points.</param>
    /// <param name="balance">What is left over of every good, or missing.</param>
    /// <returns>Null when nobody is left, there is no room, or nobody would bring at least one gold any more.</returns>
    private static Industry? ChooseWork(TradeRules rules, int share, Goods balance, IEnumerable<Industry> open)
    {
        (Industry Industry, int Urgency, long Gain)[] offers =
        [
            .. open.Select(industry => (Industry: industry, Urgency: UrgencyOf(industry.Yields),
                    Gain: ((long)industry.Income * share) + Trade.GainOf(rules, balance, industry.Yields, share)))
                .Where(offer => offer.Urgency > 0 || offer.Gain >= FixedMath.Whole),
        ];
        return offers.Length == 0 ? null : offers.MaxBy(offer => (offer.Urgency, offer.Gain - ElsewhereOf(offer.Industry))).Industry;

        int UrgencyOf(Goods more) => share == 0 ? 0 : balance.Food < 0 && more.Food > 0 ? 2
            : (balance.Drink < 0 && more.Drink > 0) || (balance.Armaments < 0 && more.Armaments > 0) || (balance.Crystal < 0 && more.Crystal > 0) ? 1 : 0;

        long ElsewhereOf(Industry industry)
        {
            long most = 0;
            foreach ((Industry other, _, long gain) in offers)
            {
                most = other != industry && other.Site == industry.Site ? Math.Max(most, gain) : most;
            }

            return most;
        }
    }

    /// <summary>The districts of a place whose buildings make something, with nobody at work yet.</summary>
    private IEnumerable<Industry> IndustriesAt(Site site, BuildingDef? added) =>
        BuildingsAt(site).Concat(added is null ? [] : [added]).Where(building => building.Pays).GroupBy(building => building.District)
            .Select(district => new Industry(
                site,
                district.Key,
                PlaceOf(site).Workplaces,
                district.Sum(building => building.IncomePerWorker),
                Goods.Sum(district.Select(building => building.YieldsPerWorker)),
                site.Work.Find(order => order.District == district.Key)?.Workers));

    /// <summary>What a player gets and needs every turn, and who works for it.</summary>
    private protected sealed record Realm(int Income, Goods Yields, Goods Needs, TradeRules Rules, IReadOnlyList<Industry> Industries)
    {
        /// <summary>Gold that the player has more or less after every turn, when everything left over or missing has been traded.</summary>
        public int Net => Income + Trade.GoldFor(Rules, Yields - Needs);
    }
}

/// <summary>A district whose buildings make something, as long as followers work there.</summary>
/// <param name="District">Id of the <see cref="DistrictDef"/>.</param>
/// <param name="Places">How many followers find work here.</param>
/// <param name="Income">Gold that each of them makes every turn.</param>
/// <param name="Yields">Goods that each of them makes every turn.</param>
/// <param name="Wanted">How many work here if there are enough of them, as the owner has decided. Null if they go by themselves, which nobody does
/// while the owner sends all of them.</param>
public sealed record Industry(Site Site, string District, int Places, int Income, Goods Yields, int? Wanted)
{
    /// <summary>How many work here.</summary>
    public int Workers { get; internal set; }
}
