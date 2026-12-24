using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>How a computer player buys better weapons and armour.</summary>
internal static class KitLots
{
    /// <summary>
    /// A set of a merchant may cost this much more than smiths would ask for the same steps, in basis points. Smiths are not
    /// everywhere, and the army has to stay with them.
    /// </summary>
    private const int DearestSet = 15_000;

    /// <summary>
    /// What the leading army of the player should buy next where it stands, at a place or on the road. Merchants come first,
    /// because whoever takes their sets can march on.
    /// </summary>
    /// <returns>Null for nothing.</returns>
    public static CampaignCommand? Choose(CampaignView campaign, int player, Army leading) =>
        ChooseSet(campaign, player, campaign.SetOffersFor(leading)) is { } met ? new BuySetOnTheRoad(leading.Id, met.Number)
            : campaign.SiteAt(leading.Position) is not { } site || site.Owner != player ? null
            : ChooseSet(campaign, player, campaign.SetOffersAt(site)) is { } found ? new BuySet(site.Id, found.Number)
            : ChooseGear(campaign, player, leading, site);

    /// <summary>
    /// The set of a merchant that makes the most of a squad there. The gold has to last, and smiths must not make the same for
    /// much less.
    /// </summary>
    /// <returns>Null for none.</returns>
    private static SetOffer? ChooseSet(CampaignView campaign, int player, IReadOnlyList<SetOffer> offers)
    {
        if (offers.Count == 0)
        {
            return null;
        }

        int perTurn = campaign.NetIncomeOf(player);
        return offers
            .Where(offer => offer is { Refusal: null, Taker: { } taker } && offer.Price <= FixedMath.ApplyBasisPoints(PriceFor(taker, offer.Set), DearestSet)
                && CampaignAi.CanAfford(campaign, player, offer.Price, perTurn))
            .OrderByDescending(offer => campaign.GainFrom(offer.Set, offer.Taker!)).ThenBy(offer => offer.Price).ThenBy(offer => offer.Number)
            .FirstOrDefault();

        // What smiths and a temple would ask for the same.
        int PriceFor(Squad taker, Kit set)
        {
            Kit[] others = [.. campaign.NewSetsOf(player).Where(other => other.Squad == taker.Id).Select(other => other.Set), .. taker.Kit is { } now ? (Kit[])[now] : []];
            int steps = Kit.Kinds.Max(kind => set.StepsOf(kind) - others.Select(kit => kit.StepsOf(kind)).DefaultIfEmpty().Max());
            return (Math.Max(0, steps) * campaign.StepPriceOf(taker))
                + (Math.Max(0, set.Blessing - others.Select(kit => kit.Blessing).DefaultIfEmpty().Max()) * campaign.BlessingPriceOf(taker));
        }
    }

    /// <summary>
    /// The squad that the smiths equip next, the dearest first, while the leading army of the player stands where they work, and
    /// after all of them the one whose things the temple consecrates next. Everybody goes on fighting as they do. It costs the
    /// army the rest of its march, so it only begins with it when the gold is enough for at least half of those who could get
    /// something better. If somebody has to stay anyway, every single one is worth it.
    /// </summary>
    /// <returns>Null when nobody can be equipped, or it is not worth the time.</returns>
    private static CampaignCommand? ChooseGear(CampaignView campaign, int player, Army leading, Site site)
    {
        bool staysAnyway = CampaignView.MovementLeft(leading.Squads) == 0;
        return campaign.CraftAt(site) > 0 && NextOf(campaign, player, campaign.SmithOffersAt(site), staysAnyway) is { } next ? new ForgeKit(site.Id, next.Squad.Id)
            : campaign.BlessingAt(site) > 0 && NextOf(campaign, player, campaign.TempleOffersAt(site), staysAnyway) is { } blessed ? new ConsecrateKit(site.Id, blessed.Squad.Id)
            : null;
    }

    /// <summary>
    /// The place of the player where smiths could equip most of the leading army today, for gold that is there. Armies that win
    /// are seldom at home, so without this hardly anybody would ever have better weapons. It never goes farther for them than
    /// it can march in this turn, and never for a few newcomers.
    /// </summary>
    /// <param name="costs">What it costs the army to go anywhere.</param>
    /// <returns>Null for none.</returns>
    public static Site? FindSmiths(CampaignView campaign, Army leading, TravelField costs)
    {
        if (leading.Squads.Count < campaign.Content.Rules.Opponent.GearAfter)
        {
            return null;
        }

        // Whoever arrives without any march left could only be equipped in the next turn.
        int march = CampaignView.MovementLeft(leading.Squads);
        int couldWear = leading.Squads.Count(squad => campaign.Content.Units[squad.Unit].Arms is not null);
        return campaign.State.Sites
            .Where(site => site.Owner == leading.Owner && site.Position != leading.Position && campaign.CraftAt(site) > 0 && costs.IsWithin(site.Position, march - 1))
            .Select(site => (Site: site, Offers: (KitOffer[])[.. leading.Squads.Select(squad => campaign.SmithOfferFor(squad, site)).Where(offer => offer.Refusal is null)]))
            .Where(place => 2 * place.Offers.Length >= couldWear && NextOf(campaign, leading.Owner, place.Offers, staysAnyway: false) is not null)
            .OrderByDescending(place => campaign.CraftAt(place.Site)).ThenBy(place => costs.CostOf(place.Site.Position)).ThenBy(place => place.Site.Id, StringComparer.Ordinal)
            .Select(place => place.Site).FirstOrDefault();
    }

    /// <summary>The dearest squad that the gold is enough for, if it is also enough for half of all.</summary>
    /// <param name="staysAnyway">Whether the army cannot go anywhere today, so that every single squad is worth it.</param>
    private static KitOffer? NextOf(CampaignView campaign, int player, IEnumerable<KitOffer> all, bool staysAnyway)
    {
        KitOffer[] offers = [.. all.Where(offer => offer.Refusal is null).OrderByDescending(offer => offer.Price).ThenBy(offer => offer.Squad.Id)];
        int perTurn = campaign.NetIncomeOf(player);
        return staysAnyway || 2 * CampaignView.Affordable(offers, campaign.State.Players[player].Gold).Count >= offers.Length
            ? Array.Find(offers, offer => CampaignAi.CanAfford(campaign, player, offer.Price, perTurn)) : null;
    }
}
