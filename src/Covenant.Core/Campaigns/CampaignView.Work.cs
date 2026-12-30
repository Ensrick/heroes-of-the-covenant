using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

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

    /// <summary>
    /// The followers of a place who go where they are needed without being sent: all with nothing to do but those whom the owner
    /// has sent there. A village keeps a few more, or all of them while it is to grow. Nobody goes from a town whose people join
    /// nobody, nor from a damaged place, where everybody has work again soon.
    /// </summary>
    public int FreeToGoFrom(Site site) => FreeToGoFrom(site, IdleAt(site));

    /// <param name="idle">How many of its followers have nothing to do.</param>
    private int FreeToGoFrom(Site site, int idle)
    {
        PlaceKind kind = PlaceOf(site).Kind;
        return site.Owner == Player.Nobody || kind is not (PlaceKind.Town or PlaceKind.Village) || site.KeepsEveryone || site.IsDamaged
            || (kind == PlaceKind.Town && AttitudeAt(site, site.Owner) == Attitude.Hostile) ? 0
            : Math.Max(0, Math.Min(site.Followers - site.Settled, idle) - (kind == PlaceKind.Village ? Content.Rules.Followers.VillageKeeps : 0));
    }

    /// <summary>
    /// Where followers with nothing to do find work at another place of their side: first where it ends a shortage of food, then
    /// of other goods, and then wherever else there is some, each time at the closest place. Those who are on their way already
    /// come first, and nobody goes where there would be nothing left to do.
    /// </summary>
    /// <param name="places">Where they may come from.</param>
    /// <returns>How many go from where to where, and what the way costs.</returns>
    private protected IReadOnlyList<(Site From, Site To, int Cost, int Followers)> WaysToWork(int player, IEnumerable<Site> places)
    {
        // Most of the time there is nothing to do elsewhere, and then nobody has to know the ways.
        (Site Site, Lazy<TravelField> Way)[] from =
            [.. places.Where(site => FreeToGoFrom(site) > 0).Select(site => (site, new Lazy<TravelField>(() => new TravelField(Map, site.Position))))];
        if (from.Length == 0)
        {
            return [];
        }

        int[] left = [.. from.Select(place => FreeToGoFrom(place.Site))];
        List<(Site From, Site To, int Cost)> ways = [];
        RealmOf(player, TradeRulesOf(player), NeedsOf(player), sendTo: Choose);
        return [.. ways.GroupBy(way => way).Select(way => (way.Key.From, way.Key.To, way.Key.Cost, way.Count()))];

        Industry? Choose(IReadOnlyList<WorkOffer> offers)
        {
            (int From, WorkOffer Offer, int Cost)[] choices =
            [
                .. Enumerable.Range(0, from.Length).Where(place => left[place] > 0)
                    .SelectMany(_ => offers, (place, offer) => (From: place, Offer: offer, Cost: from[place].Way.Value.CostOf(offer.Industry.Site.Position)))
                    .Where(choice => choice.Cost != Pathfinder.Unreachable && choice.Offer.Industry.Site != from[choice.From].Site
                        && AttitudeAt(choice.Offer.Industry.Site, player) != Attitude.Hostile),
            ];
            if (choices.Length == 0)
            {
                return null;
            }

            (int giver, WorkOffer offer, int cost) = choices.MinBy(choice => (-choice.Offer.Urgency, choice.Cost, -choice.Offer.Gain));
            left[giver]--;
            ways.Add((from[giver].Site, offer.Industry.Site, cost));
            return offer.Industry;
        }
    }

    /// <summary>What a player gets and needs every turn as everything is now.</summary>
    private protected virtual Realm RealmOf(int player) => RealmOf(player, TradeRulesOf(player), NeedsOf(player));

    /// <param name="needs">What everyone in the realm needs.</param>
    /// <param name="place">Where something would change, if anything would.</param>
    /// <param name="added">A building that would stand there.</param>
    /// <param name="leaving">Followers who would no longer be there. Below 0 as many more would be there.</param>
    /// <param name="sendTo">
    /// Chooses who gets one more follower from elsewhere, out of all that is still left to do once those have arrived who are on
    /// their way, until it is null.
    /// </param>
    /// <param name="isBuilt">Whether everything that is under way counts as if it stood already.</param>
    /// <param name="taken">A hamlet of somebody else that would belong to the player as well.</param>
    private Realm RealmOf(
        int player, TradeRules rules, Goods needs, Site? place = null, BuildingDef? added = null, int leaving = 0,
        Func<IReadOnlyList<WorkOffer>, Industry?>? sendTo = null, bool isBuilt = false, Site? taken = null)
    {
        Site[] places = [.. State.Sites.Where(site => site.Owner == player), .. taken is null ? [] : new[] { taken }];
        Dictionary<Site, BuildingDef[]> standing = places.ToDictionary(site => site, StandingAt);
        Industry[] industries = [.. places.SelectMany(site => IndustriesAt(site, standing[site]))];
        Dictionary<string, int> idle = industries.Select(industry => industry.Site).Distinct()
            .ToDictionary(site => site.Id, site => site.Followers - (site == place ? leaving : 0) + (sendTo is null ? 0 : ArrivingAt(site)), StringComparer.Ordinal);
        int share = State.Players[player].Income;
        int income = places.Sum(site => MadeBy(site).Income);
        Goods yields = Goods.Sum(places.Select(site => MadeBy(site).Yields));
        List<(RawGoods Goods, int Income, Goods Yields)> unworked = [];
        Goods forSale = default;
        foreach (Site hamlet in places)
        {
            // Nobody gets anything out of the land while the hamlet lies in ruins.
            if (PlaceOf(hamlet).Raw is { } raw && hamlet.Ruins == 0)
            {
                Site? market = MarketOf(hamlet, places);
                (int gold, Goods goods) = market is null ? default : LeftAt(market, WorkedUp(raw, standing[market]));
                income += gold;
                yields += goods;
                (int Income, Goods Yields) left = (Shared(raw.Income - gold), (raw.Yields - goods).Each(Shared));
                forSale += left.Yields;
                unworked.Add((new RawGoods(hamlet, market, gold, goods, Sold: 0), left.Income, left.Yields));
            }
        }

        // Whatever the player has decided stays as it is.
        foreach (Industry industry in industries.Where(industry => industry.Wanted is not null))
        {
            Employ(industry, Math.Min(Math.Min(industry.Wanted!.Value, industry.Places), idle[industry.Site.Id]));
        }

        // Nobody else takes up work while the player sends all followers on their own.
        Industry[] open = State.Players[player].DirectsFollowers ? [] : [.. industries.Where(industry => industry.Wanted is null)];
        GainsOfWork gains = new(rules, share, forSale);
        List<WorkOffer> offers = [];
        while (ChooseWork(gains, yields.Each(Shared) - needs, open.Where(industry =>
            industry.Workers < industry.Places && idle[industry.Site.Id] > 0), offers) is { } next)
        {
            Employ(next, 1);
        }

        while (sendTo?.Invoke(OffersOf(gains, yields.Each(Shared) - needs, open.Where(industry => industry.Workers < industry.Places), offers)) is { } next)
        {
            idle[next.Site.Id]++;
            Employ(next, 1);
        }

        List<RawGoods> rawGoods = SellRaw(rules, yields.Each(Shared) - needs, unworked);
        return new Realm(Shared(income) + rawGoods.Sum(goods => goods.Sold), yields.Each(Shared), needs, rules, industries, rawGoods);

        BuildingDef[] StandingAt(Site site) => [.. BuildingsAt(site), .. isBuilt ? UnderWayAt(site) : [], .. added is not null && site == place ? [added] : Array.Empty<BuildingDef>()];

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
    /// <param name="balance">What is left over of every good, or missing.</param>
    /// <param name="offers">See <see cref="OffersOf"/>.</param>
    /// <returns>Null when nobody is left, there is no room, or nobody would bring at least one gold any more.</returns>
    private static Industry? ChooseWork(GainsOfWork gains, Goods balance, IEnumerable<Industry> open, List<WorkOffer> offers)
    {
        return OffersOf(gains, balance, open, offers).Count == 0 ? null : offers.MaxBy(offer => (offer.Urgency, offer.Gain - ElsewhereOf(offer.Industry)))!.Industry;

        long ElsewhereOf(Industry industry)
        {
            long most = 0;
            foreach ((Industry other, _, long gain) in offers)
            {
                most = gain > most && other.Site == industry.Site && other != industry ? gain : most;
            }

            return most;
        }
    }

    /// <summary>What one more follower would do in each of these industries, wherever that ends a shortage or brings at least one gold.</summary>
    /// <param name="offers">They go in here, instead of what was there before: a new list for every single follower would only be in the way.</param>
    private static List<WorkOffer> OffersOf(GainsOfWork gains, Goods balance, IEnumerable<Industry> open, List<WorkOffer> offers)
    {
        offers.Clear();
        foreach (Industry industry in open)
        {
            (int urgency, long gain) = (UrgencyOf(industry.Yields), gains.Of(industry, balance));
            if (urgency > 0 || gain >= FixedMath.Whole)
            {
                offers.Add(new WorkOffer(industry, urgency, gain));
            }
        }

        return offers;

        int UrgencyOf(Goods more) => gains.Share == 0 ? 0 : balance.Food < 0 && more.Food > 0 ? 2
            : (balance.Drink < 0 && more.Drink > 0) || (balance.Armaments < 0 && more.Armaments > 0) || (balance.Crystal < 0 && more.Crystal > 0) ? 1 : 0;
    }

    /// <summary>The districts of a place whose buildings make something, with nobody at work yet.</summary>
    private IEnumerable<Industry> IndustriesAt(Site site, IEnumerable<BuildingDef> standing) =>
        standing.Where(building => building.Pays).GroupBy(building => building.District)
            .Select(district => (District: district.Key, Made: LeftAt(site, (district.Sum(building => building.IncomePerWorker), Goods.Sum(district.Select(building => building.YieldsPerWorker))))))
            .Select(work => new Industry(
                site,
                work.District,
                PlaceOf(site).Workplaces,
                work.Made.Income,
                work.Made.Yields,
                site.Work.Find(order => order.District == work.District)?.Workers));

    /// <param name="Urgency">2 if it ends a shortage of food, 1 for one of another good, and 0 otherwise.</param>
    /// <param name="Gain">What another follower would bring there, in basis points of a gold piece.</param>
    private sealed record WorkOffer(Industry Industry, int Urgency, long Gain);

    /// <summary>
    /// What one more follower adds in every kind of industry. That only changes with the balance of what they make themselves, so most of it stays
    /// as it is from one follower to the next. Computer players ask for it so often that this saves more time than anything else.
    /// </summary>
    /// <param name="Rules">For trade.</param>
    /// <param name="Share">What the difficulty leaves the player of what is made, in basis points.</param>
    /// <param name="Raw">What is sold raw after everything else, for less if somebody makes more of the same.</param>
    private sealed record GainsOfWork(TradeRules Rules, int Share, Goods Raw)
    {
        private readonly Dictionary<Goods, (Goods Balance, long Gain)> _known = [];

        /// <summary>In basis points of a gold piece.</summary>
        public long Of(Industry industry, Goods balance)
        {
            Goods made = industry.Yields;
            Goods concerned = new(made.Drink == 0 ? 0 : balance.Drink, made.Armaments == 0 ? 0 : balance.Armaments, made.Crystal == 0 ? 0 : balance.Crystal, made.Food == 0 ? 0 : balance.Food);
            if (!_known.TryGetValue(made, out (Goods Balance, long Gain) known) || known.Balance != concerned)
            {
                known = (concerned, Trade.GainOf(Rules, concerned, Raw, made, Share));
                _known[made] = known;
            }

            return ((long)industry.Income * Share) + known.Gain;
        }
    }

    /// <summary>What a player gets and needs every turn, and who works for it.</summary>
    /// <param name="Income">Gold that the places pay, with what raw goods bring that nobody works up.</param>
    /// <param name="RawGoods">What becomes of the raw goods of every hamlet that has any.</param>
    private protected sealed record Realm(int Income, Goods Yields, Goods Needs, TradeRules Rules, IReadOnlyList<Industry> Industries, IReadOnlyList<RawGoods> RawGoods)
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
